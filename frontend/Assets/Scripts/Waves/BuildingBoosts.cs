using System;
using System.Collections.Generic;
using ResortIsland.Config;
using ResortIsland.Save;

namespace ResortIsland.Waves
{
    public enum BoostResult
    {
        Boosted,
        /// Only while the wave runs (arrival and drain, WAVE_ACTIVE).
        NotDuringWave,
        /// The building had its boosts in this wave (max_boosts_per_building_per_wave).
        AlreadyUsed,
        /// Too little Energy: nothing happens, the wave goes on without the boost (HR1).
        NotEnoughEnergy,
        UnknownBuilding
    }

    /// <summary>
    /// Energy boost (Speed Up, §4.6 Mode A): for boost_cost Energy a building serves 1 ÷ (1 − speed_reduction_pct)
    /// times faster for speed_duration_s of wave time, at most max_boosts_per_building_per_wave times a wave.
    /// Energy is optional, never a gate: without it the button only says so and the wave goes on.
    /// The boost runs only while the wave ticks, so a paused game keeps its time. The used boosts and the time
    /// left go to the save; a wave killed midway starts again with them (the Energy is not lost).
    /// The rush (mini-event, §4.6) calls TryBoost too.
    /// </summary>
    public sealed class BuildingBoosts : IDisposable
    {
        private readonly IGameState state;
        private readonly WaveBuildings buildings;
        private readonly Func<int, bool> trySpendEnergy;
        private readonly Dictionary<(string Need, int Index), int> uses = new Dictionary<(string, int), int>();
        private readonly Dictionary<(string Need, int Index), double> pending = new Dictionary<(string, int), double>();
        private int wave;

        public BuildingBoosts(IGameState state, WaveBuildings buildings, EnergyConfig rules, Func<int, bool> trySpendEnergy)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.trySpendEnergy = trySpendEnergy ?? throw new ArgumentNullException(nameof(trySpendEnergy));
            if (rules == null)
                throw new ArgumentNullException(nameof(rules));
            if (rules.SpeedReductionPct < 0f || rules.SpeedReductionPct >= 1f)
                throw new ArgumentOutOfRangeException(nameof(rules), "energy.speed_reduction_pct must be from 0 up to (not including) 1.");
            if (rules.SpeedDurationS <= 0f)
                throw new ArgumentOutOfRangeException(nameof(rules), "energy.speed_duration_s must be above 0.");

            Cost = Math.Max(0, rules.BoostCost);
            MaxPerBuilding = Math.Max(0, rules.MaxBoostsPerBuildingPerWave);
            DurationSeconds = Exact(rules.SpeedDurationS);
            SpeedMultiplier = 1.0 / (1.0 - Exact(rules.SpeedReductionPct));
            wave = state.NextWave;

            state.Changed += OnStateChanged;
        }

        /// A building was boosted, or a boost ended because the wave did.
        public event Action Changed;

        public int Cost { get; }
        public int MaxPerBuilding { get; }
        public double DurationSeconds { get; }
        /// How many times faster a boosted building serves (2 = service time halved).
        public double SpeedMultiplier { get; }

        public bool IsWaveRunning => state.Current == GameState.WaveActive;

        public void Dispose() => state.Changed -= OnStateChanged;

        public int UsesLeft(string needId, int index)
            => Math.Max(0, MaxPerBuilding - (uses.TryGetValue((needId, index), out int used) ? used : 0));

        /// The Speed Up button shows: the wave runs and the building has a boost left.
        public bool CanBoost(string needId, int index)
            => IsWaveRunning && Exists(needId, index) && UsesLeft(needId, index) > 0;

        public double SecondsLeft(string needId, int index)
            => Exists(needId, index) ? buildings.ServiceFor(needId, index).BoostSecondsLeft : 0.0;

        public BoostResult TryBoost(BuildingService building)
        {
            int index = buildings.IndexOf(building);
            return index < 0 ? BoostResult.UnknownBuilding : TryBoost(building.NeedId, index);
        }

        public BoostResult TryBoost(string needId, int index)
        {
            if (!IsWaveRunning)
                return BoostResult.NotDuringWave;
            if (!Exists(needId, index))
                return BoostResult.UnknownBuilding;
            if (UsesLeft(needId, index) <= 0)
                return BoostResult.AlreadyUsed;
            if (Cost > 0 && !trySpendEnergy(Cost))
                return BoostResult.NotEnoughEnergy;

            uses[(needId, index)] = (uses.TryGetValue((needId, index), out int used) ? used : 0) + 1;
            buildings.ServiceFor(needId, index).Boost(DurationSeconds, SpeedMultiplier);
            Changed?.Invoke();
            return BoostResult.Boosted;
        }

        /// The boosts for the save while a wave is played, or waits to be played again after it was killed
        /// midway; null when the wave is over (nothing to keep).
        public BoostSaveData Snapshot()
        {
            bool waveAhead = state.Current == GameState.AwaitingWave || state.Current == GameState.WaveIncoming ||
                             state.Current == GameState.WaveActive;
            if (!waveAhead || wave != state.NextWave)
                return null;

            var data = new BoostSaveData { wave = wave };
            var keys = new HashSet<(string Need, int Index)>(uses.Keys);
            keys.UnionWith(pending.Keys);
            foreach ((string need, int index) in keys)
            {
                double left = pending.TryGetValue((need, index), out double waiting) ? waiting : SecondsLeft(need, index);
                data.buildings.Add(new BuildingBoostSave
                {
                    need = need,
                    index = index,
                    uses = uses.TryGetValue((need, index), out int used) ? used : 0,
                    secondsLeft = left
                });
            }
            return data.buildings.Count > 0 ? data : null;
        }

        /// Boosts of a wave that was killed midway and is played again: used ones stay used and the time
        /// left runs again when the wave starts. Boosts of another wave are dropped.
        public void Restore(BoostSaveData saved)
        {
            if (saved?.buildings == null || saved.wave != state.NextWave)
                return;

            wave = saved.wave;
            uses.Clear();
            pending.Clear();
            foreach (BuildingBoostSave building in saved.buildings)
            {
                if (building == null || string.IsNullOrEmpty(building.need) || building.index < 0)
                    continue;
                if (building.uses > 0)
                    uses[(building.need, building.index)] = building.uses;
                if (building.secondsLeft > 0 && !double.IsNaN(building.secondsLeft))
                    pending[(building.need, building.index)] = Math.Min(building.secondsLeft, DurationSeconds);
            }
        }

        /// What the Speed Up button says while the boost runs: "×2 · 12s".
        public static string RunningLabel(double secondsLeft, double multiplier)
            => $"×{multiplier.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} · {Math.Max(0, (int)Math.Ceiling(secondsLeft - 1e-6))}s";

        /// The toast after a tap that did not boost; null when there is nothing to say.
        public static string MessageFor(BoostResult result)
        {
            switch (result)
            {
                case BoostResult.NotEnoughEnergy: return "Not enough energy. Finish waves to earn more.";
                case BoostResult.AlreadyUsed: return "This building had its speed up this wave.";
                case BoostResult.NotDuringWave: return "Speed up works while a wave runs.";
                default: return null;
            }
        }

        private void OnStateChanged(GameState current)
        {
            switch (current)
            {
                case GameState.WaveIncoming:
                    // a new wave: every building gets its boost back (a restarted wave keeps the restored ones)
                    if (state.NextWave != wave)
                    {
                        wave = state.NextWave;
                        uses.Clear();
                        pending.Clear();
                    }
                    break;
                case GameState.WaveActive:
                    foreach (KeyValuePair<(string Need, int Index), double> boost in pending)
                        if (Exists(boost.Key.Need, boost.Key.Index))
                            buildings.ServiceFor(boost.Key.Need, boost.Key.Index).Boost(boost.Value, SpeedMultiplier);
                    pending.Clear();
                    Changed?.Invoke();
                    break;
                default:
                    EndAll();
                    break;
            }
        }

        private void EndAll()
        {
            bool ended = false;
            foreach (IBuildingQueue queue in buildings.Queues)
            {
                if (queue is BuildingService service && service.IsBoosted)
                {
                    service.EndBoost();
                    ended = true;
                }
            }
            if (ended) Changed?.Invoke();
        }

        private bool Exists(string needId, int index) => index >= 0 && index < buildings.CountFor(needId);

        private static double Exact(float value) => (double)(decimal)value;
    }
}
