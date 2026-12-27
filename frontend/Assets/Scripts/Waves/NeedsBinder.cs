using System.Collections;
using UnityEngine;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.Tutorial;
using ResortIsland.UI;

namespace ResortIsland.Waves
{

    public class NeedsBinder : MonoBehaviour
    {
        [SerializeField] private WaveController waveController;
        [Tooltip("The old scene panel; hidden, the code-built GuestNeedsPanel shows the needs now.")]
        [SerializeField] private NeedsPanel panel;

        private NeedsPresenter presenter;
        private NeedToasts needToasts;
        private WorkerMoveToast workerMoveToast;
        private IGameState gameState;

        private IEnumerator Start()
        {

            yield return null;

            if (waveController == null)
            {
                Debug.LogError("[NeedsBinder] Priraď Wave Controller v Inspectore.");
                yield break;
            }

            if (waveController.Planner == null)
            {
                Debug.LogError("[NeedsBinder] Plán vĺn nie je k dispozícii, panel sa nenapojí.");
                yield break;
            }

            GameConfigs configs = GameConfigService.Current;
            if (configs == null || configs.WaveSystem == null)
                Debug.LogError("[NeedsBinder] Game configs are not loaded, seats and the speed of empty buildings are unknown.");

            // the Guest needs panel and the wave timer replace the old scene panel
            if (panel != null) panel.gameObject.SetActive(false);
            ResortManager resortManager = FindFirstObjectByType<ResortManager>();
            GuestNeedsPanel view = GuestNeedsPanel.Create(resortManager, waveController);
            WaveTimerHud.Create(waveController);
            TutorialController.Create(waveController, resortManager);

            INeedStates states = waveController.NeedStates != null ? new NeedStatesSource(waveController.NeedStates) : null;

            presenter = new NeedsPresenter(waveController.State, waveController.Planner, Progress(), view, states);

            if (states != null)
                needToasts = new NeedToasts(states, ShowToast);

            if (resortManager != null)
                workerMoveToast = new WorkerMoveToast(resortManager, ShowToast);

            if (waveController.InterruptedWave is int interrupted)
                ShowToast(WaveProgress.InterruptedToast(interrupted));

            // the Guest needs panel and Wave Complete cover the same part of the screen, so the panel closes first
            gameState = waveController.State;
            if (gameState != null)
                gameState.Changed += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (gameState != null)
                gameState.Changed -= OnGameStateChanged;
            presenter?.Dispose();
            needToasts?.Dispose();
            workerMoveToast?.Dispose();
        }

        private void OnGameStateChanged(GameState current)
        {
            if (current == GameState.WaveComplete && GuestNeedsPanel.Instance != null)
                GuestNeedsPanel.Instance.SetOpen(false);
        }

        private static void ShowToast(string text)
        {
            if (ToastView.Instance != null)
                ToastView.Instance.Show(text);
        }

        private INeedsProgress Progress()
        {
            if (waveController.NeedsProgress != null)
                return waveController.NeedsProgress;

            Debug.LogWarning("[NeedsBinder] Vlna nedodáva počty obslúžených a radov, panel ukazuje 0.");
            return new NoNeedsProgress();
        }
    }
}