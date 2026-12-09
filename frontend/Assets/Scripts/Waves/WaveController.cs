using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ResortIsland.Analytics;
using ResortIsland.Backend;
using ResortIsland.Characters;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.Save;
using ResortIsland.UI;

namespace ResortIsland.Waves
{
    /// Runs before the binders (Wave Complete, needs panel), so they find the wave progress already restored.
    [DefaultExecutionOrder(-50)]
    public class WaveController : MonoBehaviour
    {
        [SerializeField] private StartWaveButton startWaveButton;
        [SerializeField] private WaveForecastPanel waveForecast;
        [SerializeField] private FerryArrival ferryArrival;
        [SerializeField] private GuestSpawner guestSpawner;

        private readonly GameStateMachine stateMachine = new GameStateMachine();
        private readonly Dictionary<string, int> buildingIndexByNeed = new Dictionary<string, int>();
        private readonly Dictionary<string, Queue<GuestAI>> guestsByNeed = new Dictionary<string, Queue<GuestAI>>();
        private readonly HashSet<GuestAI> trackedGuests = new HashSet<GuestAI>();
        private StartWavePresenter startWavePresenter;
        private WaveForecastPresenter waveForecastPresenter;
        private WaveCompletionTracker waveCompletionTracker;
        private GuestArrivalPresenter guestArrivalPresenter;
        private WaveDrain waveDrain;
        private WaveTicker waveTicker;
        private WaveWaits waveWaits;
        private WaveScoreReport waveScoreReport;
        private WaveProgress waveProgress;
        private WaveNeedsProgress needsProgress;
        private WorkerMoveMetric workerMoveMetric;
        private WorkerMovePromptMetric workerMovePromptMetric;
        private DrainDurationMetric drainDurationMetric;
        private ResortManager resort;
        private GameConfigs configs;

        public IGameState State => stateMachine;
        public IWavePlanner Planner { get; private set; }
        public WaveArrivalsPresenter Arrivals { get; private set; }
        public List<IBuildingQueue> BuildingQueues { get; } = new List<IBuildingQueue>();
        public WaveBuildings Buildings { get; private set; }
        public NeedStates NeedStates { get; private set; }
        public INeedsProgress NeedsProgress => needsProgress;
        /// The UPGRADE step after Wave Complete. Screens hook in with UpgradeStep.Add: S5 (suggested
        /// upgrade, Order 100); an area unlock (S9) should add itself after it.
        public UpgradeStep UpgradeStep { get; } = new UpgradeStep();
        public IWaveResult Result => waveWaits;
        public WaveScore Score => waveWaits?.Current;

        private void Start()
        {
            WaveScore unclaimed = RestoreProgress();
            resort = FindFirstObjectByType<ResortManager>();
            configs = GameConfigService.Current;
            BindStartWave();
            BindForecast();
            BindWaveArrivals();
            if (unclaimed != null) waveWaits?.Restore(unclaimed);
            BindAnalytics();
            BindArrival();
            waveProgress = new WaveProgress(stateMachine, () => waveWaits?.Current, SaveProgress);
            BindResort();
        }

        private void Update()
        {
            SyncBuildingStates();
            waveTicker?.Tick(Time.deltaTime);
            NeedStates?.Tick(Time.deltaTime);
            waveDrain?.Check();
        }

        /// Copies every placed building into the wave model, building by building: its seats (level, §4.8)
        /// and whether a Worker stands there (full speed, otherwise utilization_empty, §4.5). The n-th
        /// building of a need in the resort is the n-th wave building of that need (SetCount keeps the count).
        /// Synced every frame before the tick, so a Worker move changes the speed at once, also for guests
        /// already seated (AC2 / AC2b), and a second bar is staffed on its own, not through the first one.
        private void SyncBuildingStates()
        {
            if (Buildings == null || resort == null || !resort.IsReady || configs?.Buildings == null)
                return;

            buildingIndexByNeed.Clear();
            foreach (PlacedBuilding building in resort.Buildings)
            {
                string needId = building != null && building.Config != null && building.Config.ServedNeed != null
                    ? building.Config.ServedNeed.Id
                    : null;
                if (string.IsNullOrEmpty(needId)) continue;

                buildingIndexByNeed.TryGetValue(needId, out int index);
                buildingIndexByNeed[needId] = index + 1;
                int seats = configs.Buildings.Levels.Any(level => level.Level == building.Level)
                    ? BuildingSeats.For(configs.Buildings, building.Level)
                    : 0;
                Buildings.SetBuildingState(needId, index, seats, resort.HasWorkerAtBuilding(building));

                BuildingQueueIndicator indicator = building.GetComponent<BuildingQueueIndicator>();
                if (indicator == null) indicator = building.gameObject.AddComponent<BuildingQueueIndicator>();
                BuildingService service = index < Buildings.CountFor(needId) ? Buildings.ServiceFor(needId, index) : null;
                bool visible = stateMachine.Current == GameState.WaveActive || stateMachine.Current == GameState.WaveResolving;
                indicator.Bind(service, visible);
                BuildingServiceLink serviceLink = building.GetComponent<BuildingServiceLink>();
                if (serviceLink == null) serviceLink = building.gameObject.AddComponent<BuildingServiceLink>();
                serviceLink.Bind(Buildings, service);
            }
        }

        private void OnDestroy()
        {
            startWavePresenter?.Dispose();
            waveForecastPresenter?.Dispose();
            waveCompletionTracker?.Dispose();
            guestArrivalPresenter?.Dispose();
            if (Arrivals != null) Arrivals.UnitArrived -= OnUnitArrived;
            Arrivals?.Dispose();
            waveWaits?.Dispose();
            waveScoreReport?.Dispose();
              NeedStates?.Dispose();
            needsProgress?.Dispose();
            workerMoveMetric?.Dispose();
            workerMovePromptMetric?.Dispose();
            drainDurationMetric?.Dispose();
            waveProgress?.Dispose();
            stateMachine.Changed -= OnStateChanged;
            if (guestSpawner != null) guestSpawner.GuestSpawned -= OnGuestSpawned;
            ResetGuestServiceLinks();
            if (resort != null)
                foreach (PlacedBuilding building in resort.Buildings)
                {
                    BuildingQueueIndicator indicator = building != null ? building.GetComponent<BuildingQueueIndicator>() : null;
                    if (indicator != null) indicator.Bind(null, false);
                    BuildingServiceLink serviceLink = building != null ? building.GetComponent<BuildingServiceLink>() : null;
                    if (serviceLink != null) serviceLink.Bind(null, null);
                }
            if (resort != null)
            {
                resort.SitesChanged -= RefreshPlan;
                resort.SitesChanged -= UnlockNeeds;
            }
        }
          /// The wave and state from the save, before anything is bound: a wave killed midway starts again,
        /// Wave Complete not claimed yet comes back with its result (returned, rated again from the saved waits).
        private WaveScore RestoreProgress()
        {
            SaveStore store = SaveStore.Shared;
            WaveSaveData saved = store.IsLoaded ? store.Data.wave : null;
            (int nextWave, GameState state) = WaveProgress.Resume(saved);

            WaveScore unclaimed = null;
            if (state == GameState.WaveComplete)
            {
                GameConfigs configs = GameConfigService.Current;
                unclaimed = configs != null ? WaveProgress.RestoreScore(WaveRating.From(configs), saved) : null;
                if (unclaimed == null)
                {
                    Debug.LogWarning("[WaveController] The unclaimed wave could not be restored, it is played again.");
                    state = GameState.AwaitingWave;
                }
            }

            stateMachine.Restore(nextWave, state);
            if (saved != null && (saved.nextWave != nextWave || saved.state != state.ToString()))
                Debug.Log($"[WaveController] The game was closed in wave {saved.nextWave} ({saved.state}); going on with wave {nextWave} ({state}).");
            return unclaimed;
        }

        private static void SaveProgress(WaveSaveData progress)
        {
            SaveStore store = SaveStore.Shared;
            if (!store.IsLoaded)
                return;

            store.Data.wave = progress;
            try
            {
                store.Save();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[WaveController] Saving the wave progress failed: " + e.Message);
            }
        }
        /// The next wave's forecast again: a zone was bought, so a need or a building was added.
        public void RefreshPlan() => waveForecastPresenter?.Refresh();

        // The wave model follows the resort: its buildings serve the needs, the zones the player bought add
        // needs (WR9: no building, no demand) and second buildings of a need add seats.
        private void BindResort()
        {
            stateMachine.Changed += OnStateChanged;
            if (resort != null)
            {
                resort.SitesChanged += RefreshPlan;
                resort.SitesChanged += UnlockNeeds;
            }
        }

        private void UnlockNeeds()
        {
            if (NeedStates == null) return;
            foreach (string needId in ActiveNeeds())
                NeedStates.Unlock(needId);
        }

        private static void LogNeedState(string needId, NeedState from, NeedState to)
            => Debug.Log($"[NeedStates] {needId}: {from} -> {to}");

        private void OnStateChanged(GameState current)
        {
            if (resort == null) return;
            switch (current)
            {
                case GameState.WaveIncoming:
                    ResetGuestServiceLinks();
                    SyncBuildings();
                    break;
                case GameState.WaveActive:
                    WavePlan plan = Planner?.Plan(stateMachine.NextWave);
                    if (plan != null) resort.RecordPlayedNeeds(plan.Needs.Select(need => need.NeedId));
                    break;
                case GameState.WaveComplete:
                    ResetGuestServiceLinks();
                    resort.RecordWaveCompleted(stateMachine.NextWave);
                    break;
            }
        }

        private void SyncBuildings()
        {
            if (Buildings == null || !resort.IsReady) return;
            foreach (string needId in resort.ActiveNeedIds())
                Buildings.SetCount(needId, resort.CountServing(needId));
            BuildingQueues.Clear();
            BuildingQueues.AddRange(Buildings.Queues);
        }

        private void OnGuestSpawned(GuestAI guest, string needId)
        {
            if (guest == null) return;
            trackedGuests.Add(guest);
            if (string.IsNullOrEmpty(needId)) return;
            if (!guestsByNeed.TryGetValue(needId, out Queue<GuestAI> guests))
                guestsByNeed[needId] = guests = new Queue<GuestAI>();
            guests.Enqueue(guest);
        }

        private void OnUnitArrived(string needId)
        {
            GuestAI guest = null;
            if (guestsByNeed.TryGetValue(needId, out Queue<GuestAI> guests))
            {
                while (guests.Count > 0 && guest == null)
                    guest = guests.Dequeue();
            }

            if (guest == null)
            {
                Buildings.Arrive(needId);
                return;
            }

            BuildingService service = Buildings.Arrive(needId, guest);
            guest.BindWaveService(Buildings, service, guest, BuildingForService(service));
        }

        private PlacedBuilding BuildingForService(BuildingService service)
        {
            if (resort == null || service == null) return null;
            foreach (PlacedBuilding building in resort.Buildings)
            {
                BuildingServiceLink link = building != null ? building.GetComponent<BuildingServiceLink>() : null;
                if (link != null && ReferenceEquals(link.Service, service))
                    return building;
            }
            return null;
        }

        private void ResetGuestServiceLinks()
        {
            foreach (GuestAI guest in trackedGuests)
                if (guest != null) guest.BindWaveService(null, null, null, null);
            trackedGuests.Clear();
            guestsByNeed.Clear();
        }

        private IEnumerable<string> ActiveNeeds()
            => resort != null && resort.IsReady ? resort.ActiveNeedIds() : StartingNeeds.From(configs.Buildings);

        private bool IsNewNeed(string needId) => resort != null && resort.IsReady && !resort.WasNeedPlayed(needId);

        /// Moves the Start Wave button and the forecast to other views (the bottom bar of the HUD).
        /// The game rules stay in the presenters; the views assigned in the scene are hidden.
        public void UseViews(IStartWaveView startView, IWaveForecastView forecastView)
        {
            if (startView != null)
            {
                startWavePresenter?.Dispose();
                startWavePresenter = new StartWavePresenter(stateMachine, stateMachine, startView);
                if (startWaveButton != null && !ReferenceEquals(startView, startWaveButton))
                    startWaveButton.gameObject.SetActive(false);
            }

            if (forecastView != null)
            {
                waveForecastPresenter?.Dispose();
                waveForecastPresenter = Planner != null ? new WaveForecastPresenter(stateMachine, Planner, forecastView) : null;
                if (waveForecastPresenter == null) forecastView.Hide();
                if (waveForecast != null && !ReferenceEquals(forecastView, waveForecast))
                    waveForecast.gameObject.SetActive(false);
            }
        }

        private void BindStartWave()
        {
            if (startWaveButton == null)
            {
                Debug.LogError("[WaveController] Start Wave button is not assigned! Please assign it in the inspector.");
                return;
            }

            startWavePresenter = new StartWavePresenter(stateMachine, stateMachine, startWaveButton);
        }

        private void BindForecast()
        {
            if (configs == null)
            {
                Debug.LogError("[WaveController] Game configs are not loaded, the next wave cannot be planned.");
                return;
            }

            Planner = new ScriptedWavePlanner(configs.Waves, ActiveNeeds, IsNewNeed,
                configs.WaveSystem != null ? configs.WaveSystem.NewNeedDebutRatio : 1f);

            if (waveForecast == null)
            {
                Debug.LogError("[WaveController] Wave forecast is not assigned! Please assign it in the inspector.");
                return;
            }

            waveForecastPresenter = new WaveForecastPresenter(stateMachine, Planner, waveForecast);
        }

        private void BindAnalytics()
        {
            IAnalytics analytics = AnalyticsService.Current;
            if (analytics == null)
            {
                Debug.LogWarning("[WaveController] Analytics service is not running, waves will not be logged.");
                return;
            }

            var metrics = new List<IWaveMetric>();
            if (waveWaits != null) metrics.Add(new WaveRatingMetric(waveWaits));
            drainDurationMetric = new DrainDurationMetric(stateMachine, () => Time.timeAsDouble);
            metrics.Add(drainDurationMetric);
            if (resort != null)
            {
                workerMoveMetric = new WorkerMoveMetric(stateMachine, resort);
                metrics.Add(workerMoveMetric);
                workerMovePromptMetric = new WorkerMovePromptMetric(stateMachine, resort, NeedStateOf, needId => Buildings != null ? Buildings.WaitingFor(needId) : 0);
                metrics.Add(workerMovePromptMetric);
            }
            waveCompletionTracker = new WaveCompletionTracker(stateMachine, analytics, metrics.ToArray());
        }

        private NeedState? NeedStateOf(string needId) =>
            NeedStates != null && NeedStates.Needs.Contains(needId) ? NeedStates.StateOf(needId) : (NeedState?)null;

        private void BindArrival()
        {
            if (Planner == null)
                return;

            if (ferryArrival == null || guestSpawner == null)
            {
                Debug.LogError("[WaveController] Ferry arrival or guest spawner is not assigned! Please assign them in the inspector.");
                return;
            }

            guestArrivalPresenter = new GuestArrivalPresenter(stateMachine, stateMachine, Planner, ferryArrival, guestSpawner);
        }

        private void BindWaveArrivals()
        {
            if (Planner == null || configs?.WaveSystem == null)
                return;

            Arrivals = new WaveArrivalsPresenter(stateMachine, Planner, configs.WaveSystem.WaveTimerS);
            Buildings = WaveBuildings.From(configs);
            BuildingQueues.AddRange(Buildings.Queues);
            if (guestSpawner != null) guestSpawner.GuestSpawned += OnGuestSpawned;
            Arrivals.UnitArrived += OnUnitArrived;
            waveTicker = new WaveTicker(Arrivals, Buildings);
            NeedStates = new NeedStates(stateMachine, Buildings,
                () => Arrivals.Current != null && Arrivals.Current.AllArrived,
                () => configs.Buildings.Buildings.Select(building => building.Need),
                needId => ActiveNeeds().Contains(needId),
                configs.WaveSystem.BottleneckThreshold, configs.WaveSystem.BottleneckHysteresisS);
            NeedStates.Changed += LogNeedState;
            needsProgress = new WaveNeedsProgress(stateMachine, Buildings);
            waveWaits = new WaveWaits(stateMachine, WaveRating.From(configs), Buildings);
            IBackendClient client = new UnityBackendClient();
            waveScoreReport = new WaveScoreReport(stateMachine, waveWaits, new WaveResultReporter(client, new AnonymousPlayerAuth(client, new PlayerPrefsTokenStore())));
            waveDrain = new WaveDrain(stateMachine, stateMachine, Arrivals, () => BuildingQueues,
                () => trackedGuests.All(guest => guest == null || guest.State == GuestState.Leaving));
        }
    }
}
