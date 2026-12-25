using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public class NeedsPresenter : IDisposable
    {
        private readonly IGameState state;
        private readonly IWavePlanner planner;
        private readonly INeedsProgress progress;
        private readonly INeedsView view;
        private readonly INeedStates states;

        public NeedsPresenter(IGameState state, IWavePlanner planner, INeedsProgress progress, INeedsView view, INeedStates states = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.planner = planner ?? throw new ArgumentNullException(nameof(planner));
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.states = states;

            state.Changed += OnStateChanged;
            progress.Changed += Refresh;
            if (states != null)
                states.Changed += OnNeedStateChanged;
            Refresh();
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            progress.Changed -= Refresh;
            if (states != null)
                states.Changed -= OnNeedStateChanged;
        }

        private bool WaveRunning => state.Current == GameState.WaveIncoming
            || state.Current == GameState.WaveActive
            || state.Current == GameState.WaveResolving
            || state.Current == GameState.WaveComplete;

        private void OnStateChanged(GameState _) => Refresh();

        private void OnNeedStateChanged(string needId, NeedState from, NeedState to) => Refresh();

        private void Refresh()
        {
            var rows = new List<NeedRowState>();
            WavePlan plan = planner.Plan(state.NextWave);

            if (plan != null && plan.Needs != null)
            {
                foreach (NeedDemand need in plan.Needs)
                {
                    NeedState? needState = WaveRunning ? states?.StateOf(need.NeedId) : (NeedState?)null;

                    if (needState == NeedState.Locked)
                        continue;

                    rows.Add(new NeedRowState(
                        DisplayName(need.NeedId),
                        progress.Served(need.NeedId),
                        need.Units + progress.Added(need.NeedId),
                        progress.Queue(need.NeedId),
                        needState,
                        need.NeedId));
                }
            }
            view.Show(rows);
        }

        private static string DisplayName(string needId)
        {
            if (string.IsNullOrEmpty(needId))
                return string.Empty;

            return char.ToUpperInvariant(needId[0]) + needId.Substring(1);
        }
    }
}