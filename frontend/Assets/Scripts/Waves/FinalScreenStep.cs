using System;

namespace ResortIsland.Waves
{
    public sealed class FinalScreenStep : IUpgradeStepScreen
    {
        public const int StepOrder = 1000;

        private readonly IGameState state;
        private readonly Func<int> lastWave;
        private readonly WaveHistory history;
        private readonly Func<int> resortValue;
        private readonly IFinalScreenView view;

        public FinalScreenStep(IGameState state, Func<int> lastWave, WaveHistory history, Func<int> resortValue, IFinalScreenView view)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.lastWave = lastWave ?? throw new ArgumentNullException(nameof(lastWave));
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            this.resortValue = resortValue ?? throw new ArgumentNullException(nameof(resortValue));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
        }

        public int Order => StepOrder;

        public bool TryOpen(Action closed)
        {
            if (state.NextWave < lastWave())
                return false;

            Show();
            return true;
        }

        public void ShowIfFinishedAtStart()
        {
            if (state.Current == GameState.AwaitingWave && state.NextWave > lastWave())
                Show();
        }

        private void Show() => view.Show(FinalSummary.From(history, resortValue()));
    }
}