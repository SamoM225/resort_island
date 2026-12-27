import contextlib
import copy
import io
import json
import tempfile
import unittest
from pathlib import Path

import wave_sim

FIXTURE = Path(__file__).resolve().parents[2] / "frontend" / "Assets" / "Tests" / "EditMode" / "Fixtures" / "configs_response.json"


def fixture_configs():
    return wave_sim.load_configs(FIXTURE)


def build_document_configs():
    """The prototype of the build document: two unlocks (pool, bungalows), no zone with a second building."""
    configs = copy.deepcopy(fixture_configs())
    own = {building["unlock"] for building in configs["buildings"]["buildings"] if building["unlock"]}
    configs["unlocks"]["unlocks"] = [unlock for unlock in configs["unlocks"]["unlocks"] if unlock["id"] in own]
    return configs


def write_config_directory(configs, directory):
    for key, data in configs.items():
        (Path(directory) / f"{key}.json").write_text(json.dumps({"version": 1, "data": data}), encoding="utf-8")


def run_cli(configs):
    with tempfile.TemporaryDirectory() as directory:
        write_config_directory(configs, directory)
        with contextlib.redirect_stdout(io.StringIO()):
            return wave_sim.main(["--configs", directory])


class WaveRulesTests(unittest.TestCase):
    def setUp(self):
        self.rules = wave_sim.WaveRules(fixture_configs()["wave_system"])

    def test_contribution_falls_linearly_from_grace_to_unit_floor(self):
        self.assertEqual(1.0, self.rules.contribution(0))
        self.assertEqual(1.0, self.rules.contribution(10))
        self.assertAlmostEqual(0.625, self.rules.contribution(20))
        self.assertEqual(0.25, self.rules.contribution(30))
        self.assertEqual(0.25, self.rules.contribution(90))

    def test_rating_is_highest_reached_threshold(self):
        self.assertEqual("1*", wave_sim.RATINGS[self.rules.rating(0.4)])
        self.assertEqual("3*", wave_sim.RATINGS[self.rules.rating(0.799)])
        self.assertEqual("5*", wave_sim.RATINGS[self.rules.rating(0.9)])
        self.assertEqual("5*", wave_sim.RATINGS[self.rules.rating(0.999)])
        self.assertEqual("Perfect", wave_sim.RATINGS[self.rules.rating(1.0)])

    def test_empty_building_serves_slower(self):
        self.assertEqual(12, self.rules.service_duration(staffed=True))
        self.assertAlmostEqual(12 / 0.33, self.rules.service_duration(staffed=False))


class QueueTests(unittest.TestCase):
    def test_arrivals_are_uniform_until_the_end_of_arrival(self):
        self.assertEqual([22.5, 45.0, 67.5, 90.0], wave_sim.arrivals(4, 0.0, 90.0))

    def test_unit_waits_only_until_a_seat_is_free(self):
        self.assertEqual([0, 0, 0, 10], wave_sim.waits([0, 0, 0, 0], 3, 10))
        self.assertEqual([0, 5], wave_sim.waits([0, 5], 1, 10))

    def test_one_building_shares_nothing(self):
        for times, seats, duration in (([0, 0, 0, 0], 3, 10), ([0, 5], 1, 10), ([1, 2, 2.5, 7, 7, 8, 30], 2, 12 / 0.33)):
            self.assertEqual(wave_sim.waits(times, seats, duration), wave_sim.shared_waits(times, [(seats, duration)]))

    def test_a_unit_goes_to_the_building_with_the_shorter_queue(self):
        # one seat each: the 1st unit takes bar A, the 2nd the free bar B, the 3rd waits at A (tie, the first one)
        self.assertEqual([0, 0, 10], wave_sim.shared_waits([0, 0, 0], [(1, 10), (1, 10)]))
        # a slow bar A: its queue does not matter, only its length (like WaveBuildings.Arrive in the game)
        self.assertEqual([0, 0, 30, 10], wave_sim.shared_waits([0, 0, 0, 0], [(1, 30), (1, 10)]))

    def test_with_equal_queues_a_unit_goes_to_the_building_with_more_free_seats(self):
        # bar A has one seat, bar B three: the 2nd unit takes B (2 seats free) instead of waiting at A
        self.assertEqual([0, 0, 0, 0, 10], wave_sim.shared_waits([0, 0, 0, 0, 0], [(1, 10), (3, 10)]))

    def test_a_seat_free_at_the_arrival_counts_as_free(self):
        self.assertEqual([0, 0, 0], wave_sim.shared_waits([0, 0, 10], [(1, 10), (1, 10)]))

    def test_forced_units_go_to_their_building(self):
        # the rush hits bar B even though bar A is free
        self.assertEqual([0, 10, 20], wave_sim.shared_waits([], [(1, 10), (1, 10)], [(0, 1), (0, 1), (0, 1)]))

    def test_second_buildings_serve_more_units_at_once(self):
        times = wave_sim.arrivals(28, 0.0, 60.0)
        one = sum(wave_sim.shared_waits(times, [(3, 36.4)]))
        two = sum(wave_sim.shared_waits(times, [(3, 36.4), (3, 12)]))
        self.assertLess(two, one)


class ResortTests(unittest.TestCase):
    def setUp(self):
        self.resort = wave_sim.Resort(fixture_configs())

    def test_needs_of_unbought_buildings_are_left_out(self):
        self.assertEqual({"rooms", "food", "drinks"}, set(self.resort.demand_in(3)))
        self.assertEqual({"rooms", "food", "drinks", "relax"}, set(self.resort.demand_in(4)))

    def test_debut_waves_are_waves_with_a_new_need(self):
        self.assertEqual({4, 7}, self.resort.debut_waves())

    def test_workers_are_starting_workers_plus_workers_of_bought_unlocks(self):
        # pool after wave 3, sunset_bar after 5, bungalows after 6, lagoon_pool after 7
        self.assertEqual([2, 2, 2, 3, 3, 4, 5, 6], [self.resort.workers_in(wave) for wave in range(1, 9)])
        self.assertEqual([1] * 8, [self.resort.empty_count(wave) for wave in range(1, 9)], "always one building more than workers")

    def test_zones_with_a_second_building_add_it_with_its_worker(self):
        ids = [building.id for building in self.resort.buildings_in(8)]

        self.assertEqual(["reception", "restaurant", "beachbar", "pool", "bungalows", "sunset_bar", "lagoon_pool"], ids)
        self.assertEqual(["drinks", "relax"], [b.need for b in self.resort.buildings_in(8) if b.id in ("sunset_bar", "lagoon_pool")])
        self.assertNotIn("sunset_bar", [building.id for building in self.resort.buildings_in(5)])
        self.assertIn("sunset_bar", [building.id for building in self.resort.buildings_in(6)])

    def test_a_second_building_shares_the_demand_of_its_need(self):
        simulator = wave_sim.WaveSimulator(self.resort, wave_sim.WaveRules(fixture_configs()["wave_system"]))
        demand = self.resort.demand_in(6)

        waits = simulator.unit_waits(6, self.resort.capacities[0], ("restaurant",))

        self.assertEqual(demand["drinks"], len(waits["drinks"]), "both bars serve the drinks units, each unit once")
        self.assertEqual(set(demand), set(waits))

    def test_a_zone_of_an_unknown_building_fails(self):
        configs = copy.deepcopy(fixture_configs())
        configs["unlocks"]["unlocks"].append({"id": "spa_zone", "after_wave": 1, "cost": 100, "building": "spa", "workers_added": 1})

        with self.assertRaises(ValueError):
            wave_sim.Resort(configs)

    def test_more_starting_workers_leave_no_building_empty(self):
        configs = copy.deepcopy(fixture_configs())
        configs["economy"]["starting_workers"] = 3

        reports = wave_sim.evaluate(configs)
        with_two = wave_sim.evaluate(fixture_configs())

        self.assertTrue(all(report.no_intervention.empty_buildings == () for report in reports))
        for staffed, one_empty in zip(reports, with_two):
            self.assertGreaterEqual(staffed.no_intervention.satisfaction, one_empty.no_intervention.satisfaction)

    def test_fewer_starting_workers_leave_more_buildings_empty(self):
        configs = copy.deepcopy(fixture_configs())
        configs["economy"]["starting_workers"] = 1

        report = wave_sim.evaluate(configs)[0]

        self.assertEqual(2, len(report.no_intervention.empty_buildings))


class SimulationTests(unittest.TestCase):
    def test_matches_results_in_build_document(self):
        reports = wave_sim.evaluate(build_document_configs())

        self.assertEqual(
            ["Perfect", "4*", "4*", "Perfect", "4*", "4*", "5*", "3*"],
            [wave_sim.RATINGS[report.no_intervention.rating] for report in reports],
        )
        self.assertTrue(all(report.fully_upgraded.rating >= wave_sim.FIVE_STARS for report in reports))

    def test_wr7_skips_first_two_waves_and_debut_waves(self):
        reports = {report.wave: report for report in wave_sim.evaluate(fixture_configs())}

        self.assertEqual([3, 5, 6, 8], [wave for wave, report in reports.items() if report.wr7_applies])

    def test_too_fast_empty_building_violates_wr7(self):
        configs = build_document_configs()
        configs["wave_system"]["utilization_empty"] = 0.9

        self.assertTrue(any(report.wr7_violated for report in wave_sim.evaluate(configs)))

    def test_a_too_early_second_bar_violates_wr7(self):
        # a second beach bar after wave 2 with two workers leaves no building empty in wave 3
        configs = wave_sim.load_configs(wave_sim.DEFAULT_CONFIGS)
        sunset_bar = next(unlock for unlock in configs["unlocks"]["unlocks"] if unlock["id"] == "sunset_bar")
        sunset_bar.update(after_wave=2, workers_added=2)

        self.assertIn(3, [report.wave for report in wave_sim.evaluate(configs) if report.wr7_violated])

    def test_too_slow_service_violates_wr8(self):
        configs = copy.deepcopy(fixture_configs())
        configs["wave_system"]["service_time_s"] = 30

        self.assertTrue(any(report.wr8_violated for report in wave_sim.evaluate(configs)))


class BundledConfigsTests(unittest.TestCase):
    def test_game_bundles_the_backend_configs(self):
        bundled = Path(__file__).resolve().parents[2] / "frontend" / "Assets" / "Resources" / "GameConfigs.json"

        self.assertEqual(
            wave_sim.load_configs(wave_sim.DEFAULT_CONFIGS),
            wave_sim.load_configs(bundled),
            "frontend/Assets/Resources/GameConfigs.json differs from backend/database/game-configs: "
            "update it (admin panel -> Game configs -> Download all, or the same shape by hand).",
        )


class CommandLineTests(unittest.TestCase):
    def test_config_directory_and_api_response_load_the_same(self):
        with tempfile.TemporaryDirectory() as directory:
            write_config_directory(fixture_configs(), directory)

            self.assertEqual(fixture_configs(), wave_sim.load_configs(directory))

    def test_exits_with_success_when_rules_hold(self):
        self.assertEqual(0, run_cli(build_document_configs()))

    def test_the_backend_configs_hold_the_rules_with_every_zone(self):
        reports = wave_sim.evaluate(wave_sim.load_configs(wave_sim.DEFAULT_CONFIGS))

        self.assertEqual([], [r.wave for r in reports if r.wr7_violated or r.wr8_violated])
        self.assertIn("sunset_bar", {b for r in reports for b in r.no_intervention.empty_buildings + r.fully_upgraded.empty_buildings},
                      "the zone buildings are simulated")

    def test_exits_with_failure_on_violation(self):
        configs = copy.deepcopy(fixture_configs())
        configs["wave_system"]["utilization_empty"] = 0.9

        self.assertEqual(1, run_cli(configs))


class WaveRatingCasesTests(unittest.TestCase):
    def test_coins_are_units_times_coins_per_unit_times_rating_multiplier_rounded(self):
        economy = {"coins_per_unit": 16, "coins_rating_mult": [0.4, 0.6, 0.8, 1.0, 1.2, 1.3]}

        self.assertEqual(294, wave_sim.wave_coins(46, 0, economy))
        self.assertEqual(458, wave_sim.wave_coins(22, 5, economy))
        self.assertEqual(3, wave_sim.wave_coins(1, 0, {"coins_per_unit": 6.25, "coins_rating_mult": [0.4]}))

    def test_energy_is_drop_by_rating_and_perfect_gets_the_five_star_drop(self):
        energy = {"drop_by_rating": [0, 1, 2, 3, 5]}

        self.assertEqual([0, 1, 2, 3, 5, 5], [wave_sim.wave_energy(rating, energy) for rating in range(len(wave_sim.RATINGS))])

    def test_every_case_has_the_energy_of_its_rating(self):
        configs = fixture_configs()

        for case in wave_sim.rating_cases(configs)["cases"]:
            self.assertEqual(wave_sim.wave_energy(case["rating"] - 1, configs["energy"]), case["energy"], case["name"])

    def test_wave_cases_give_the_simulated_satisfaction(self):
        configs = fixture_configs()
        reports = {report.wave: report for report in wave_sim.evaluate(configs)}

        for case in wave_sim.rating_cases(configs)["cases"]:
            if case["wave"] is not None and "no intervention" in case["name"]:
                self.assertEqual(reports[case["wave"]].no_intervention.satisfaction, case["satisfaction"])
                self.assertEqual(reports[case["wave"]].no_intervention.rating + 1, case["rating"])

    def test_units_include_the_rush(self):
        configs = fixture_configs()
        rush = configs["wave_system"]["rush"]
        case = next(c for c in wave_sim.rating_cases(configs)["cases"] if c["wave"] == rush["wave"])

        self.assertEqual(sum(configs["waves"]["waves"][rush["wave"] - 1]["demand"].values()) + rush["units"], case["units"])

    def test_committed_cases_match_the_backend_configs(self):
        expected = wave_sim.rating_cases(wave_sim.load_configs(wave_sim.DEFAULT_CONFIGS))
        committed = json.loads(wave_sim.DEFAULT_RATING_CASES.read_text(encoding="utf-8"))

        self.assertEqual(
            expected,
            committed,
            "Regenerate the cases: python3 tools/wave_sim/wave_sim.py --export-rating-cases",
        )


if __name__ == "__main__":
    unittest.main()
