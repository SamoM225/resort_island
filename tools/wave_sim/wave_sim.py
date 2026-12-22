import argparse
import heapq
from collections import deque
import itertools
import json
import math
import sys
from dataclasses import dataclass
from pathlib import Path

DEFAULT_CONFIGS = Path(__file__).resolve().parents[2] / "backend" / "database" / "game-configs"
DEFAULT_RATING_CASES = Path(__file__).resolve().parent / "fixtures" / "wave_rating_cases.json"
RATINGS = ("1*", "2*", "3*", "4*", "5*", "Perfect")
FIVE_STARS = RATINGS.index("5*")
WR7_FROM_WAVE = 3
EPSILON = 1e-9


def load_configs(path):
    path = Path(path)
    if path.is_dir():
        return {file.stem: json.loads(file.read_text(encoding="utf-8"))["data"] for file in sorted(path.glob("*.json"))}
    response = json.loads(path.read_text(encoding="utf-8"))
    return {item["key"]: item["data"] for item in response["data"]}


def arrivals(units, start, duration):
    return [start + duration * k / units for k in range(1, units + 1)]


def waits(arrival_times, seats, service_duration):
    free_at = [0.0] * seats
    result = []
    for arrival in sorted(arrival_times):
        start = max(arrival, heapq.heappop(free_at))
        heapq.heappush(free_at, start + service_duration)
        result.append(start - arrival)
    return result


class _Desk:
    """One building of a need during a wave: its seats (when each one frees up) and its own queue."""

    def __init__(self, seats, service_duration):
        self.seats = seats
        self.service_duration = service_duration
        self.free_at = [0.0] * seats
        self.queue = deque()

    def advance(self, time, out):
        """Seats the waiting units, first come first served, on every seat free by this time."""
        while self.queue and self.free_at[0] <= time:
            unit, arrival = self.queue.popleft()
            start = max(arrival, heapq.heappop(self.free_at))
            heapq.heappush(self.free_at, start + self.service_duration)
            out[unit] = start - arrival

    def free_seats(self, time):
        return sum(1 for free in self.free_at if free <= time)


def shared_waits(arrival_times, desks, forced=()):
    """
    Waits of the units of one need served by one or more buildings, like WaveBuildings.Arrive in the game: a unit goes
    to the building with the shortest queue, then the one with the most free seats, then the first one; each building
    seats its own queue in order. desks: (seats, service_duration) per building; forced: (time, building index) units
    that go to one building whatever its queue (the rush). Returns the waits in the order of arrival.
    """
    desks = [_Desk(seats, duration) for seats, duration in desks]
    units = sorted([(time, None) for time in arrival_times] + list(forced), key=lambda unit: unit[0])
    out = {}
    for unit, (time, target) in enumerate(units):
        for desk in desks:
            desk.advance(time, out)
        if target is None:
            target = min(range(len(desks)), key=lambda index: (len(desks[index].queue), -desks[index].free_seats(time), index))
        desks[target].queue.append((unit, time))
        desks[target].advance(time, out)
    for desk in desks:
        desk.advance(math.inf, out)
    return [out[unit] for unit in range(len(units))]


@dataclass(frozen=True)
class Building:
    id: str
    need: str
    unlocked_after_wave: int


@dataclass(frozen=True)
class WaveResult:
    satisfaction: float
    rating: int
    empty_buildings: tuple


@dataclass(frozen=True)
class WaveReport:
    wave: int
    demand: dict
    no_intervention: WaveResult
    fully_upgraded: WaveResult
    wr7_applies: bool

    @property
    def wr7_violated(self):
        return self.wr7_applies and self.no_intervention.rating >= FIVE_STARS

    @property
    def wr8_violated(self):
        return self.fully_upgraded.rating < FIVE_STARS


class WaveRules:
    def __init__(self, wave_system):
        self.wave_timer = wave_system["wave_timer_s"]
        self.service_time = wave_system["service_time_s"]
        self.utilization_staffed = wave_system["utilization_staffed"]
        self.utilization_empty = wave_system["utilization_empty"]
        self.patience_grace = wave_system["patience_grace_s"]
        self.patience_floor_after = wave_system["patience_floor_after_s"]
        self.unit_floor = wave_system["unit_floor"]
        self.wave_floor = wave_system["wave_floor"]
        self.rating_thresholds = wave_system["rating_thresholds"]
        rush = wave_system["rush"]
        self.rush_wave = rush["wave"]
        self.rush_time = rush["time_s"]
        self.rush_units = rush["units"]
        self.rush_duration = rush["duration_s"]

    def contribution(self, wait):
        if wait <= self.patience_grace:
            return 1.0
        if wait >= self.patience_floor_after:
            return self.unit_floor
        progress = (wait - self.patience_grace) / (self.patience_floor_after - self.patience_grace)
        return 1.0 - progress * (1.0 - self.unit_floor)

    def service_duration(self, staffed):
        utilization = self.utilization_staffed if staffed else self.utilization_empty
        if utilization <= 0:
            raise ValueError("Utilization must be above 0, otherwise a wave never ends.")
        return self.service_time / utilization

    def rating(self, satisfaction):
        reached = [index for index, threshold in enumerate(self.rating_thresholds) if satisfaction + EPSILON >= threshold]
        return max(reached, default=0)

    def satisfaction(self, waits_by_need, weights):
        weighted = 0.0
        total_weight = 0.0
        for need, need_waits in waits_by_need.items():
            weight = weights[need]
            for wait in need_waits:
                weighted += self.contribution(wait) * weight
                total_weight += weight
        if total_weight == 0:
            return 1.0
        return max(self.wave_floor, weighted / total_weight)


def wave_coins(units, rating, economy):
    """Coins = units of the wave x coins_per_unit x coins_rating_mult[rating], rounded half up (build document 4.8)."""
    return math.floor(units * economy["coins_per_unit"] * economy["coins_rating_mult"][rating] + 0.5)


def wave_energy(rating, energy):
    """Energy for Claim = drop_by_rating of the stars; Perfect gets the 5-star value (drop_by_rating has 1-5 stars)."""
    return energy["drop_by_rating"][min(rating, FIVE_STARS)]


class Resort:
    def __init__(self, configs):
        unlocks = configs["unlocks"]["unlocks"]
        unlock_waves = {unlock["id"]: unlock["after_wave"] for unlock in unlocks}
        definitions = configs["buildings"]["buildings"]
        self.starting_workers = configs["economy"]["starting_workers"]
        # every zone is bought as soon as it opens and brings its workers along (like the game: starting_workers +
        # workers_added of every unlock the player has)
        self.workers_added = [(unlock["after_wave"], unlock["workers_added"]) for unlock in unlocks]
        self.buildings = [
            Building(building["id"], building["need"], unlock_waves[building["unlock"]] if building["unlock"] else 0)
            for building in definitions
        ]
        # A zone that is not the unlock of its building type adds one more building of that type (sunset_bar = a
        # second beach bar, lagoon_pool = a second pool); its id is the zone's, so it can be left empty on its own.
        own_unlocks = {building["unlock"] for building in definitions if building["unlock"]}
        need_of = {building["id"]: building["need"] for building in definitions}
        for unlock in unlocks:
            if unlock["id"] in own_unlocks:
                continue
            if unlock.get("building") not in need_of:
                raise ValueError(f"Unlock {unlock['id']} adds building {unlock.get('building')!r}, which buildings.json does not have.")
            self.buildings.append(Building(unlock["id"], need_of[unlock["building"]], unlock["after_wave"]))
        self.capacities = [level["capacity"] for level in configs["buildings"]["levels"]]
        self.weights = {need["id"]: need["satisfaction_weight"] for need in configs["needs"]["needs"]}
        self.table = {wave["wave"]: wave["demand"] for wave in configs["waves"]["waves"]}

    @property
    def waves(self):
        return sorted(self.table)

    def buildings_in(self, wave):
        return [building for building in self.buildings if building.unlocked_after_wave < wave]

    def workers_in(self, wave):
        """starting_workers plus the workers of the unlocks bought before this wave (like the game)."""
        return self.starting_workers + sum(added for after_wave, added in self.workers_added if after_wave < wave)

    def empty_count(self, wave):
        return max(0, len(self.buildings_in(wave)) - self.workers_in(wave))

    def demand_in(self, wave):
        return {building.need: self.table[wave].get(building.need, 0) for building in self.buildings_in(wave)}

    def debut_waves(self):
        debuts = set()
        seen = set()
        for wave in self.waves:
            needs = {need for need, units in self.demand_in(wave).items() if units > 0}
            if seen and needs - seen:
                debuts.add(wave)
            seen |= needs
        return debuts


class WaveSimulator:
    def __init__(self, resort, rules):
        self.resort = resort
        self.rules = rules

    def unit_waits(self, wave, capacity, empty_buildings):
        """empty_buildings: ids of the buildings without a worker; the rush of the rush wave hits the first one."""
        demand = self.resort.demand_in(wave)
        rushed = empty_buildings[0] if empty_buildings else None
        by_need = {}
        for building in self.resort.buildings_in(wave):
            by_need.setdefault(building.need, []).append(building)
        result = {}
        for need, buildings in by_need.items():
            desks = [(capacity, self.rules.service_duration(staffed=building.id not in empty_buildings)) for building in buildings]
            forced = []
            for index, building in enumerate(buildings):
                if wave == self.rules.rush_wave and building.id == rushed:
                    forced += [(time, index) for time in arrivals(self.rules.rush_units, self.rules.rush_time, self.rules.rush_duration)]
            result[need] = shared_waits(arrivals(demand[need], 0.0, self.rules.wave_timer), desks, forced)
        return result

    def satisfaction(self, wave, capacity, empty_buildings):
        return self.rules.satisfaction(self.unit_waits(wave, capacity, empty_buildings), self.resort.weights)

    def best_static_placement(self, wave, capacity):
        """The best way to leave the buildings the workers cannot cover empty (starting_workers + unlocks)."""
        ids = [building.id for building in self.resort.buildings_in(wave)]
        satisfaction, empty_buildings = max(
            (self.satisfaction(wave, capacity, empty), empty)
            for empty in itertools.combinations(ids, self.resort.empty_count(wave))
        )
        return WaveResult(satisfaction, self.rules.rating(satisfaction), empty_buildings)


def evaluate(configs):
    resort = Resort(configs)
    simulator = WaveSimulator(resort, WaveRules(configs["wave_system"]))
    debuts = resort.debut_waves()
    return [
        WaveReport(
            wave,
            resort.demand_in(wave),
            simulator.best_static_placement(wave, resort.capacities[0]),
            simulator.best_static_placement(wave, resort.capacities[-1]),
            wave >= WR7_FROM_WAVE and wave not in debuts,
        )
        for wave in resort.waves
    ]


SYNTHETIC_RATING_CASES = [
    ("nobody waited", {"rooms": [0.0] * 8, "drinks": [4.5] * 8}),
    ("everyone waited too long", {"rooms": [45.0] * 10, "food": [120.0] * 6}),
    ("waits around the grace and the floor", {"drinks": [10.0, 10.5, 20.0, 29.9, 30.0, 31.0], "ocean_view": [0.0, 25.0]}),
    ("no guests", {}),
]


def rating_case(name, waits_by_need, rules, weights, economy, wave=None):
    satisfaction = rules.satisfaction(waits_by_need, weights)
    rating = rules.rating(satisfaction)
    units = sum(len(need_waits) for need_waits in waits_by_need.values())
    return {
        "name": name,
        "wave": wave,
        "waits": waits_by_need,
        "units": units,
        "satisfaction": satisfaction,
        "rating": rating + 1,
        "coins": wave_coins(units, rating, economy),
    }


def rating_cases(configs):
    """
    Wait times of every wave (no intervention and fully upgraded) plus edge cases, with the satisfaction,
    rating (1-5 stars, 6 = Perfect), coins and energy this model gives. The game (C#) and the backend (PHP)
    compute the same cases and must get the same results.
    """
    resort = Resort(configs)
    rules = WaveRules(configs["wave_system"])
    simulator = WaveSimulator(resort, rules)
    economy = configs["economy"]
    energy = configs["energy"]
    cases = []
    for wave in resort.waves:
        for scenario, capacity in (("no intervention, Lv1", resort.capacities[0]), ("fully upgraded", resort.capacities[-1])):
            best = simulator.best_static_placement(wave, capacity)
            waits_by_need = simulator.unit_waits(wave, capacity, best.empty_buildings)
            cases.append(rating_case(f"wave {wave}, {scenario}, {empty_label(best)}", waits_by_need, rules, resort.weights, economy, wave))
    cases += [rating_case(name, waits_by_need, rules, resort.weights, economy) for name, waits_by_need in SYNTHETIC_RATING_CASES]
    wave_system = configs["wave_system"]
    for case in cases:
        case["energy"] = wave_energy(case["rating"] - 1, energy)
    return {
        "generated_by": "python3 tools/wave_sim/wave_sim.py --export-rating-cases (do not edit by hand)",
        "rules": {
            "wave_system": {key: wave_system[key] for key in ("patience_grace_s", "patience_floor_after_s", "unit_floor", "wave_floor", "rating_thresholds")},
            "economy": {key: economy[key] for key in ("coins_per_unit", "coins_rating_mult")},
            "energy": {"drop_by_rating": energy["drop_by_rating"]},
            "needs": [{"id": need, "satisfaction_weight": weight} for need, weight in resort.weights.items()],
        },
        "cases": cases,
    }


def empty_label(result):
    return " + ".join(result.empty_buildings) + " empty" if result.empty_buildings else "every building staffed"


def describe(result):
    return f"{RATINGS[result.rating]:<8}{result.satisfaction * 100:6.1f} %  ({empty_label(result)})"


def format_report(reports, source):
    demands = [", ".join(f"{need} {units}" for need, units in report.demand.items()) for report in reports]
    width = max(len("Demand"), *(len(demand) for demand in demands)) + 2
    lines = [
        f"Wave simulation, configs: {source}",
        "",
        f"{'Wave':<6}{'Demand':<{width}}{'No intervention, Lv1':<40}{'Fully upgraded':<40}{'WR7':<10}WR8",
    ]
    for report, demand in zip(reports, demands):
        wr7 = ("VIOLATED" if report.wr7_violated else "ok") if report.wr7_applies else "-"
        wr8 = "VIOLATED" if report.wr8_violated else "ok"
        lines.append(f"{report.wave:<6}{demand:<{width}}{describe(report.no_intervention):<40}{describe(report.fully_upgraded):<40}{wr7:<10}{wr8}")
    violations = [f"WR7 in wave {r.wave}" for r in reports if r.wr7_violated] + [f"WR8 in wave {r.wave}" for r in reports if r.wr8_violated]
    lines.append("")
    lines.append("Violations: " + ", ".join(violations) if violations else "WR7 and WR8 hold in every wave.")
    return "\n".join(lines)


def main(argv=None):
    parser = argparse.ArgumentParser(description="Simulates every scripted wave and checks the wave rules WR7 and WR8.")
    parser.add_argument(
        "--configs",
        default=str(DEFAULT_CONFIGS),
        help="directory with {key}.json game configs (default: backend/database/game-configs) or a saved GET /api/v1/configs response",
    )
    parser.add_argument(
        "--export-rating-cases",
        nargs="?",
        const=str(DEFAULT_RATING_CASES),
        metavar="PATH",
        help=f"write wave rating test cases for the game and the backend (default: {DEFAULT_RATING_CASES.relative_to(DEFAULT_CONFIGS.parents[2])})",
    )
    args = parser.parse_args(argv)
    if args.export_rating_cases:
        path = Path(args.export_rating_cases)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(rating_cases(load_configs(args.configs)), indent=2) + "\n", encoding="utf-8")
        print(f"Wave rating cases written to {path}")
        return 0
    reports = evaluate(load_configs(args.configs))
    print(format_report(reports, args.configs))
    return 1 if any(report.wr7_violated or report.wr8_violated for report in reports) else 0


if __name__ == "__main__":
    sys.exit(main())
