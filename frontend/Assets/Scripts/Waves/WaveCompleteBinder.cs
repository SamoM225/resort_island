using UnityEngine;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Economy;
using ResortIsland.UI;

namespace ResortIsland.Waves
{
    public class WaveCompleteBinder : MonoBehaviour
    {
        [SerializeField] private WaveController waveController;
        [Tooltip("The old scene panel; hidden, the code-built S4 WaveCompleteScreen shows the result now.")]
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("view")] private WaveCompleteView legacyView;
        [SerializeField] private PlayerEconomy economy;

        private WaveCompleteScreen view;
        private WaveCompletePresenter presenter;
        private WaveSummaryPresenter summaryPresenter;
        private WaveEnergyReward energyReward;

        private void Start()
        {
            if (waveController == null || economy == null)
            {
                Debug.LogError("[WaveCompleteBinder] Priraď Wave Controller, View a Player Economy v Inspectore.");
                return;
            }

            if (legacyView != null) legacyView.gameObject.SetActive(false);
            view = WaveCompleteScreen.Create(gameObject, waveController);

            energyReward = new WaveEnergyReward(waveController.State, () => waveController.Score, economy.RestoreEnergy);

            IGameState state = waveController.State;
            IGameStateTransitions transitions = state as IGameStateTransitions;
            if (transitions == null)
            {
                Debug.LogError("[WaveCompleteBinder] Stav hry nepodporuje prechody.");
                return;
            }

            presenter = new WaveCompletePresenter(state, transitions, FindResult, CalculateCoins, ClaimRewards, view,
                waveController.UpgradeStep);

            GameConfigs configs = GameConfigService.Current;
            if (configs != null)
            {
                GameTuning tuning = new GameTuning(configs);
                summaryPresenter = new WaveSummaryPresenter(state, () => waveController.Score, wave => waveController.Planner?.Plan(wave), () => waveController.NeedStates, view, ratingValue => System.Convert.ToInt32(tuning.RatingValue(ratingValue)));
            }
        }

        private void OnDestroy()
        {
            presenter?.Dispose();
            summaryPresenter?.Dispose();
            energyReward?.Dispose();
        }

        private IWaveResult FindResult() => waveController.Result;

        private int CalculateCoins(IWaveResult result) => waveController.Score?.Coins ?? 0;

        private void ClaimRewards(int coins)
        {
            economy.AddCoins(coins);
            IWaveResult result = waveController.Result;
            if (result != null)
                economy.AddResortValue(new GameTuning(GameConfigService.Current).RatingValue(result.Rating));
        }
    }
}