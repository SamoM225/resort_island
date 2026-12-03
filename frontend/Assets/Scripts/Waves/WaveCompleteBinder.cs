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
        [SerializeField] private WaveCompleteView view;
        [SerializeField] private PlayerEconomy economy;

        private WaveCompletePresenter presenter;
        private WaveSummaryPresenter summaryPresenter;

        private void Start()
        {
            if (waveController == null || view == null || economy == null)
            {
                Debug.LogError("[WaveCompleteBinder] Priraď Wave Controller, View a Player Economy v Inspectore.");
                return;
            }

            IGameState state = waveController.State;
            IGameStateTransitions transitions = state as IGameStateTransitions;
            if (transitions == null)
            {
                Debug.LogError("[WaveCompleteBinder] Stav hry nepodporuje prechody.");
                return;
            }

            presenter = new WaveCompletePresenter(state, transitions, FindResult, CalculateCoins, economy.AddCoins, view);

            GameConfigs configs = GameConfigService.Current;
            if (configs != null)
            {
                WaveRating rating = WaveRating.From(configs);
                summaryPresenter = new WaveSummaryPresenter(state, () => waveController.Score, wave => waveController.Planner?.Plan(wave), rating.Contribution, view);
            }
        }

        private void OnDestroy()
        {
            presenter?.Dispose();
            summaryPresenter?.Dispose();
        }

        private IWaveResult FindResult() => waveController.Result;

        private int CalculateCoins(IWaveResult result) => waveController.Score?.Coins ?? 0;
    }
}