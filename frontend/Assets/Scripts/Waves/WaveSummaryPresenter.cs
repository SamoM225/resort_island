using System;
using System.Linq;

namespace ResortIsland.Waves
{
    public class WaveSummaryPresenter : IDisposable
    {
        private readonly IGameState state;
        private readonly Func<WaveScore> scoreProvider;
        private readonly Func<int, WavePlan> planProvider;
        private readonly Func<double, double> contribution;
        private readonly IWaveSummaryView view;

        public WaveSummaryPresenter(
            IGameState state,
            Func<WaveScore> scoreProvider,
            Func<int, WavePlan> planProvider,
            Func<double, double> contribution,
            IWaveSummaryView view)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.scoreProvider = scoreProvider ?? throw new ArgumentNullException(nameof(scoreProvider));
            this.planProvider = planProvider ?? throw new ArgumentNullException(nameof(planProvider));
            this.contribution = contribution ?? throw new ArgumentNullException(nameof(contribution));
            this.view = view ?? throw new ArgumentNullException(nameof(view));

            state.Changed += OnStateChanged;
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
        }

        private void OnStateChanged(GameState current)
        {
            if (current != GameState.WaveComplete)
                return;

            WaveScore score = scoreProvider();
            if (score == null)
                return;

            WavePlan plan = planProvider(score.Wave);
            int total = plan?.Needs?.Sum(need => need.Units) ?? score.Units;

            view.ShowSummary(WaveSummary.From(score.Waits, score.Units, Math.Max(total, score.Units), contribution));
        }
    }
}