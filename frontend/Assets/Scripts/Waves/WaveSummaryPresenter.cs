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
        private readonly Func<int, int> resortValueFor;

        public WaveSummaryPresenter(
            IGameState state,
            Func<WaveScore> scoreProvider,
            Func<int, WavePlan> planProvider,
            Func<double, double> contribution,
            IWaveSummaryView view,
            Func<int, int> resortValueFor = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.scoreProvider = scoreProvider ?? throw new ArgumentNullException(nameof(scoreProvider));
            this.planProvider = planProvider ?? throw new ArgumentNullException(nameof(planProvider));
            this.contribution = contribution ?? throw new ArgumentNullException(nameof(contribution));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.resortValueFor = resortValueFor;

            state.Changed += OnStateChanged;

            if (state.Current == GameState.WaveComplete)
                Show();
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
        }

        private void OnStateChanged(GameState current)
        {
            if (current == GameState.WaveComplete)
                Show();
        }

        private void Show()
        {
            WaveScore score = scoreProvider();
            if (score == null)
                return;

            WavePlan plan = planProvider(score.Wave);
            int total = Math.Max(plan?.Needs?.Sum(need => need.Units) ?? score.Units, score.Units);
            int resortValue = resortValueFor?.Invoke(score.Rating) ?? 0;

            view.ShowSummary(WaveSummary.From(score.Waits, score.Units, total, contribution, WaveSummary.GoodThreshold, score.Energy, resortValue));
        }
    }
}