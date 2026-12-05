using System.Collections;
using UnityEngine;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.UI;

namespace ResortIsland.Waves
{

    public class NeedsBinder : MonoBehaviour
    {
        [SerializeField] private WaveController waveController;
        [SerializeField] private NeedsPanel panel;

        private NeedsPresenter presenter;
        private NeedToasts needToasts;
        private WorkerMoveToast workerMoveToast;

        private IEnumerator Start()
        {

            yield return null;

            if (waveController == null || panel == null)
            {
                Debug.LogError("[NeedsBinder] Priraď Wave Controller a Needs Panel v Inspectore.");
                yield break;
            }

            if (waveController.Planner == null)
            {
                Debug.LogError("[NeedsBinder] Plán vĺn nie je k dispozícii, panel sa nenapojí.");
                yield break;
            }

            GameConfigs configs = GameConfigService.Current;
            if (configs != null && configs.WaveSystem != null)
                panel.SetWarningThreshold(configs.WaveSystem.BottleneckThreshold);
            else
                Debug.LogError("[NeedsBinder] Game configs are not loaded, the panel will not warn about long queues (bottleneck_threshold).");

            INeedStates states = waveController.NeedStates != null ? new NeedStatesSource(waveController.NeedStates) : null;

            presenter = new NeedsPresenter(waveController.State, waveController.Planner, Progress(), panel, states);

            if (states != null)
                needToasts = new NeedToasts(states, ShowToast);

            ResortManager resort = FindFirstObjectByType<ResortManager>();
            if (resort != null)
                workerMoveToast = new WorkerMoveToast(resort, ShowToast);
        }

        private void OnDestroy()
        {
            presenter?.Dispose();
            needToasts?.Dispose();
            workerMoveToast?.Dispose();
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