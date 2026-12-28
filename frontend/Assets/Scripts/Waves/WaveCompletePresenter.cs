using System;
using UnityEngine;

namespace ResortIsland.Waves
{
    public class WaveCompletePresenter : IDisposable
    {
        public const int MaxStars = 5;

        // satisfaction is a double ratio turned into a float percent, so exactly 90 % can come out as 89.99999
        private const double PercentTolerance = 0.0001;

        private readonly IGameState state;
        private readonly IGameStateTransitions transitions;
        private readonly Func<IWaveResult> resultProvider;
        private readonly Func<IWaveResult, int> coinReward;
        private readonly Action<int> addCoins;
        private readonly IWaveCompleteView view;
        private readonly UpgradeStep upgradeStep;

        private bool isShown;
        private int pendingCoins;

        public WaveCompletePresenter(
            IGameState state,
            IGameStateTransitions transitions,
            Func<IWaveResult> resultProvider,
            Func<IWaveResult, int> coinReward,
            Action<int> addCoins,
            IWaveCompleteView view,
            UpgradeStep upgradeStep = null)
        {
            // null = no screens in the UPGRADE step: Claim goes straight on to AWAITING_WAVE
            this.upgradeStep = upgradeStep;
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.transitions = transitions ?? throw new ArgumentNullException(nameof(transitions));
            this.resultProvider = resultProvider ?? throw new ArgumentNullException(nameof(resultProvider));
            this.coinReward = coinReward ?? throw new ArgumentNullException(nameof(coinReward));
            this.addCoins = addCoins ?? throw new ArgumentNullException(nameof(addCoins));
            this.view = view ?? throw new ArgumentNullException(nameof(view));

            view.Claimed += OnClaimed;
            state.Changed += OnStateChanged;

            // the game was closed on Wave Complete before Claim and the save brought it back there
            if (state.Current == GameState.WaveComplete)
                ShowResult();
        }

        public void Dispose()
        {
            view.Claimed -= OnClaimed;
            state.Changed -= OnStateChanged;
        }

        private void OnStateChanged(GameState current)
        {
            if (current == GameState.WaveComplete)
            {
                ShowResult();
            }
            else if (isShown)
            {
                isShown = false;
                view.Hide();
            }
        }

        private void ShowResult()
        {
            IWaveResult result = resultProvider();
            if (result == null)
            {
                Debug.LogWarning("[WaveCompletePresenter] Výsledok vlny (IWaveResult) sa nenašiel, obrazovka sa nezobrazí.");
                return;
            }

            int stars = Math.Clamp(result.Rating, 1, MaxStars);
            bool perfect = result.Rating == WaveRating.Perfect;

            // rounded down: 89.6 % must not look like the 90 % that starts the 5th star
            int percent = (int)Math.Floor(Math.Clamp(result.Satisfaction, 0f, 100f) + PercentTolerance);

            pendingCoins = Math.Max(0, coinReward(result));

            isShown = true;
            view.Show(stars, perfect, percent, pendingCoins);
        }

        private void OnClaimed()
        {
            if (!isShown)
                return;

            isShown = false;
            addCoins(pendingCoins);
            view.Hide();

            if (!transitions.TryTransitionTo(GameState.Upgrade))
                return;

            // S5 (suggested upgrade) and later screens such as S9 run in the UPGRADE step
            if (upgradeStep != null)
                upgradeStep.Run(() => transitions.TryTransitionTo(GameState.AwaitingWave));
            else
                transitions.TryTransitionTo(GameState.AwaitingWave);
        }
    }
}