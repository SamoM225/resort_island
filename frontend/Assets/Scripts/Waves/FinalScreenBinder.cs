using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Save;
using ResortIsland.UI;

namespace ResortIsland.Waves
{
    public class FinalScreenBinder : MonoBehaviour
    {
        [SerializeField] private WaveController waveController;
        /// The old prefab panel; S8 Game Complete (built in code) replaces it and it stays hidden.
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("view")] private FinalScreenView legacyView;
        [SerializeField] private PlayerEconomy economy;

        private GameCompleteScreen view;
        private WaveHistory history;
        private WaveHistoryRecorder recorder;
        private FinalScreenStep step;

        private void Start()
        {
            if (legacyView != null) legacyView.gameObject.SetActive(false);
            if (waveController == null || economy == null)
            {
                Debug.LogError("[FinalScreenBinder] Priraď Wave Controller a Player Economy v Inspectore.");
                return;
            }

            GameConfigs configs = GameConfigService.Current;
            if (configs?.Waves?.Waves == null || configs.Waves.Waves.Count == 0)
            {
                Debug.LogError("[FinalScreenBinder] Game configs are not loaded, the final screen is off.");
                return;
            }

            int lastWave = configs.Waves.Waves.Max(wave => wave.Wave);

            List<WaveRecordSave> records = null;
            SaveStore store = SaveStore.Shared;
            if (store.IsLoaded)
            {
                if (store.Data.waveHistory == null)
                    store.Data.waveHistory = new List<WaveRecordSave>();
                records = store.Data.waveHistory;
            }
            history = new WaveHistory(records);

            ResortManager resort = FindFirstObjectByType<ResortManager>();
            if (resort != null)
                recorder = new WaveHistoryRecorder(waveController.State, resort, () => waveController.Score, history, SaveHistory);

            view = GameCompleteScreen.Create(gameObject);
            step = new FinalScreenStep(waveController.State, () => lastWave, history, () => economy.ResortValue, view);
            waveController.UpgradeStep.Add(step);

            view.PlayAgain += OnPlayAgain;
            step.ShowIfFinishedAtStart();
        }

        private void OnDestroy()
        {
            if (view != null)
                view.PlayAgain -= OnPlayAgain;
            recorder?.Dispose();
            if (step != null && waveController != null)
                waveController.UpgradeStep.Remove(step);
        }

        private static void SaveHistory()
        {
            SaveStore store = SaveStore.Shared;
            if (!store.IsLoaded)
                return;

            try
            {
                store.Save();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[FinalScreenBinder] Saving the wave history failed: " + e.Message);
            }
        }

        private void OnPlayAgain()
        {
            SaveStore store = SaveStore.Shared;
            ResortManager resort = FindFirstObjectByType<ResortManager>();
            if (!store.IsLoaded || resort == null)
            {
                Debug.LogError("[FinalScreenBinder] Hrať znova: chýba uloženie hry alebo rezort.");
                return;
            }

            var restart = new GameRestart(
                () =>
                {
                    store.Data.wave = new WaveSaveData();
                    store.Data.waveHistory = new List<WaveRecordSave>();
                    store.Data.buildingLayout = null;
                },
                economy.InitializeNewPlayer,
                resort.ResetGame,
                () => SaveNewGame(store),
                () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));

            restart.Run();
        }

        private static void SaveNewGame(SaveStore store)
        {
            try
            {
                store.Save(true);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[FinalScreenBinder] Saving the new game failed: " + e.Message);
            }
        }
    }
}