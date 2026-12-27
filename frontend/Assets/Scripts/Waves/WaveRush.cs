using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Config;
using ResortIsland.Save;

namespace ResortIsland.Waves
{
    public sealed class WaveRush : IDisposable
    {
        private const double Tolerance = 1e-9;

        private readonly IGameState state;
        private readonly Func<WaveArrivals> arrivals;
        private readonly RushConfig rules;
        private readonly Func<IEnumerable<RushTarget>> unstaffed;
        private readonly Dictionary<string, int> added = new Dictionary<string, int>();
        private RushTarget kept;
        private bool fired;
        private bool answered;
        private int wave;

        public WaveRush(IGameState state, Func<WaveArrivals> arrivals, RushConfig rules, Func<IEnumerable<RushTarget>> unstaffed)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.arrivals = arrivals ?? throw new ArgumentNullException(nameof(arrivals));
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            this.unstaffed = unstaffed ?? throw new ArgumentNullException(nameof(unstaffed));
            if (rules.Units < 0)
                throw new ArgumentOutOfRangeException(nameof(rules), "wave_system.rush.units cannot be below 0.");
            if (rules.TimeS < 0f || rules.DurationS < 0f)
                throw new ArgumentOutOfRangeException(nameof(rules), "wave_system.rush.time_s and duration_s cannot be below 0.");

            wave = state.NextWave;
            state.Changed += OnStateChanged;
        }

        public event Action<RushTarget> Started;

        public RushTarget Target { get; private set; }

        public int Units => rules.Units;

        public bool IsOffered => Target != null && !answered && state.Current == GameState.WaveActive;

        public void Dispose() => state.Changed -= OnStateChanged;

        public int Added(string needId) => needId != null && added.TryGetValue(needId, out int units) ? units : 0;

        public void Check()
        {
            if (fired || rules.Units <= 0 || state.Current != GameState.WaveActive || state.NextWave != rules.Wave)
                return;

            WaveArrivals current = arrivals();
            if (current == null || current.Elapsed + Tolerance < rules.TimeS)
                return;

            fired = true;
            RushTarget target = kept ?? unstaffed()?.FirstOrDefault(candidate => candidate != null);
            if (target == null)
                return;

            kept = target;
            Target = target;
            int unitIndex = current.Units.Count == 0 ? 0 : current.Units.Max(unit => unit.UnitIndex) + 1;
            for (int k = 1; k <= rules.Units; k++)
                current.Add(rules.TimeS + (double)rules.DurationS * k / rules.Units,
                    new WaveArrivalUnit(rules.Wave, unitIndex++, target.NeedId, target.Index));
            added[target.NeedId] = Added(target.NeedId) + rules.Units;

            if (!answered)
                Started?.Invoke(target);
        }

        public void Answer()
        {
            if (Target != null)
                answered = true;
        }

        public RushSaveData Snapshot()
        {
            bool waveAhead = state.Current == GameState.AwaitingWave || state.Current == GameState.WaveIncoming ||
                             state.Current == GameState.WaveActive || state.Current == GameState.WaveResolving;
            if (!waveAhead || kept == null || wave != state.NextWave)
                return null;

            return new RushSaveData { wave = wave, need = kept.NeedId, index = kept.Index, answered = answered };
        }

        public void Restore(RushSaveData saved)
        {
            if (saved == null || saved.wave != state.NextWave || string.IsNullOrEmpty(saved.need) || saved.index < 0)
                return;

            wave = saved.wave;
            kept = new RushTarget(saved.need, saved.index);
            answered = saved.answered;
        }

        private void OnStateChanged(GameState current)
        {
            if (current != GameState.WaveIncoming)
                return;

            fired = false;
            Target = null;
            added.Clear();
            if (wave == state.NextWave)
                return;

            wave = state.NextWave;
            kept = null;
            answered = false;
        }
    }
}
