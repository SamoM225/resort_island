using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ResortIsland.Analytics;
using ResortIsland.Backend;
using ResortIsland.Characters;
using ResortIsland.Config;
using ResortIsland.Economy;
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
        private readonly HashSet<GuestAI> trackedGuests = new HashSet<GuestAI>();
        private StartWavePresenter startWavePresenter;
        private WaveForecastPresenter waveForecastPresenter;
        private WaveCompletionTracker waveCompletionTracker;
        private GuestArrivalPresenter guestArrivalPresenter;
        private WaveGuests waveGuests;
        private WaveDrain waveDrain;
        private WaveEarlyEnd earlyEnd;
        private WaveTicker waveTicker;
        private WaveAutosave autosave;
        private WaveWaits waveWaits;
        private WaveScoreReport waveScoreReport;
        private WaveProgress waveProgress;
        private WaveNeedsProgress needsProgress;
        private WorkerMoveMetric workerMoveMetric;
        private WorkerMovePromptMetric workerMovePromptMetric;
        private DrainDurationMetric drainDurationMetric;
        private BuildingBoosts boosts;
        private BoostSaveData savedBoosts;
        private WaveRush rush;
        private RushOffer rushOffer;
        private RushSaveData savedRush;
        private SaveStore rushStore;
        private SaveStore boostStore;
        private PlayerEconomy economy;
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
        /// The wave that was interrupted by closing the game and starts again, or null (read after Start).
        public int? InterruptedWave { get; private set; }
        /// Energy boosts (Speed Up) of the wave buildings; the rush uses TryBoost too. Null without configs.
        public BuildingBoosts Boosts => boosts;

        private void Start()
        {
            WaveScore unclaimed = RestoreProgress();
            resort = FindFirstObjectByType<ResortManager>();
            economy = FindFirstObjectByType<PlayerEconomy>();
            configs = GameConfigService.Current;
            BindStartWave();
            BindForecast();
            BindWaveArrivals();
            if (unclaimed != null) waveWaits?.Restore(unclaimed);
            BindAnalytics();
            BindArrival();
            waveProgress = new WaveProgress(stateMachine, () => waveWaits?.Current, SaveProgress);
            BindResort();
            BindBoostSave();
            if (boosts != null) BuildingSpeedUpButtons.Create(this, resort);
            BindRush();
        }

        private void Update()
        {
            SyncBuildingStates();
            waveTicker?.Tick(Time.deltaTime);
            rush?.Check();
            NeedStates?.Tick(Time.deltaTime);
            waveDrain?.Check();
            autosave?.Tick(Time.deltaTime);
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

            foreach ((PlacedBuilding building, string needId, int index) in IslandBuildings())
            {
                int seats = configs.Buildings.Levels.Any(level => level.Level == building.Level)
                    ? BuildingSeats.For(configs.Buildings, building.Level)
                    : 0;
                Buildings.SetBuildingState(needId, index, seats, resort.HasWorkerAtBuilding(building));

                BuildingQueueIndicator indicator = building.GetComponent<BuildingQueueIndicator>();
                if (indicator == null) indicator = building.gameObject.AddComponent<BuildingQueueIndicator>();
                BuildingService service = index < Buildings.CountFor(needId)
                    ? Buildings.ServiceFor(needId, index)
                    : null;
                bool visible = stateMachine.Current == GameState.WaveActive ||
                               stateMachine.Current == GameState.WaveResolving;
                indicator.Bind(service, visible);
            }
        }

        /// Every placed building that serves a need, with which building of that need it is in the wave model
        /// (the n-th building of a need in the resort is the n-th wave building of that need).
        public IEnumerable<(PlacedBuilding Building, string NeedId, int Index)> IslandBuildings()
        {
            if (resort == null || !resort.IsReady)
                yield break;

            var buildingIndexByNeed = new Dictionary<string, int>();
            foreach (PlacedBuilding building in resort.Buildings)
            {
                string needId = building != null && building.Config != null && building.Config.ServedNeed != null
                    ? building.Config.ServedNeed.Id
                    : null;
                if (string.IsNullOrEmpty(needId)) continue;

                buildingIndexByNeed.TryGetValue(needId, out int index);
                buildingIndexByNeed[needId] = index + 1;
                yield return (building, needId, index);
            }
        }

        private void OnDestroy()
        {
            startWavePresenter?.Dispose();
            waveForecastPresenter?.Dispose();
            waveCompletionTracker?.Dispose();
            guestArrivalPresenter?.Dispose();
            waveGuests?.Dispose();
            if (guestSpawner != null) guestSpawner.GuestSpawned -= OnGuestSpawned;
            Arrivals?.Dispose();
            waveWaits?.Dispose();
            waveScoreReport?.Dispose();
            autosave?.Dispose();
            NeedStates?.Dispose();
            needsProgress?.Dispose();
            workerMoveMetric?.Dispose();
            workerMovePromptMetric?.Dispose();
            drainDurationMetric?.Dispose();
            waveProgress?.Dispose();
            boosts?.Dispose();
            if (boostStore != null) boostStore.Saving -= WriteBoosts;
            rushOffer?.Dispose();
            rush?.Dispose();
            if (rushStore != null) rushStore.Saving -= WriteRush;
            stateMachine.Changed -= OnStateChanged;
            if (resort != null)
            {
                foreach (PlacedBuilding building in resort.Buildings)
                {
                    BuildingQueueIndicator indicator = building != null
                        ? building.GetComponent<BuildingQueueIndicator>()
                        : null;
                    if (indicator != null) indicator.Bind(null, false);
                }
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
            savedBoosts = saved?.boosts;
            savedRush = saved?.rush;

            WaveScore unclaimed = null;
            if (state == GameState.WaveComplete)
            {
                GameConfigs configs = GameConfigService.Current;
                unclaimed = configs != null ? WaveProgress.RestoreScore(WaveRating.From(configs), saved) : null;
                if (unclaimed == null)
                {
                    Debug.LogWarning("[WaveController] The unclaimed wave could not be restored, it is played again.");
                    state = GameState.AwaitingWave;
                    InterruptedWave = nextWave;
                }
            }

            InterruptedWave ??= WaveProgress.InterruptedWave(saved);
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

        // The boosts go into every save (the Saving hook), so the Energy paid for them is never lost; going to the
        // background saves at once while a boost runs, the paused game keeps its time left.
        private void BindBoostSave()
        {
            if (boosts == null) return;
            boosts.Restore(savedBoosts);
            boostStore = SaveStore.Shared;
            boostStore.Saving += WriteBoosts;
        }

        private void WriteBoosts(SaveData data)
        {
            if (data?.wave != null && boosts != null)
                data.wave.boosts = boosts.Snapshot();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || (boosts?.Snapshot() == null && rush?.Snapshot() == null))
                return;

            SaveStore store = SaveStore.Shared;
            if (!store.IsLoaded)
                return;
            try
            {
                store.Save(uploadNow: true);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[WaveController] Saving the boosts failed: " + e.Message);
            }
        }

        private void BindRush()
        {
            if (rush == null) return;
            rush.Restore(savedRush);
            rushStore = SaveStore.Shared;
            rushStore.Saving += WriteRush;
            if (resort == null) return;

            var actions = new ResortRushActions(resort, IslandBuildings, Buildings, boosts);
            rushOffer = new RushOffer(stateMachine, rush, RushOfferCard.Create(), actions,
                text => { if (ToastView.Instance != null) ToastView.Instance.Show(text); });
        }

        private void WriteRush(SaveData data)
        {
            if (data?.wave != null && rush != null)
                data.wave.rush = rush.Snapshot();
        }

        private IEnumerable<RushTarget> UnstaffedBuildings()
        {
            if (Buildings == null || resort == null)
                return Enumerable.Empty<RushTarget>();

            List<BuildingDefinition> order = configs?.Buildings?.Buildings;
            int Rank(PlacedBuilding building)
            {
                string id = building.Config != null ? building.Config.Id : null;
                int index = order != null ? order.FindIndex(definition => definition != null && definition.Id == id) : -1;
                return index < 0 ? int.MaxValue : index;
            }

            return IslandBuildings()
                .Where(entry => entry.Index < Buildings.CountFor(entry.NeedId) && !resort.HasWorkerAtBuilding(entry.Building))
                .OrderBy(entry => Rank(entry.Building))
                .Select(entry => new RushTarget(entry.NeedId, entry.Index))
                .ToList();
        }

        private bool TrySpendEnergy(int amount) => economy != null && economy.TrySpendEnergy(amount);

        /// The next wave's forecast again: a zone was bought, so a need or a building was added.
        public void RefreshPlan() => waveForecastPresenter?.Refresh();

        /// A wave is running and the player may end it now (the button on the wave timer).
        public bool CanEndWaveEarly => earlyEnd != null && earlyEnd.CanEnd;

        /// Ends the running wave at once; guests that were not served count against the rating (WaveEarlyEnd).
        public bool EndWaveEarly() => earlyEnd != null && earlyEnd.End();

        /// The periodic save while a wave is played (WaveAutosave): everything that persists writes its current
        /// values through SaveStore.Saving. A failed save is logged and tried again at the next interval.
        private static void Autosave()
        {
            SaveStore store = SaveStore.Shared;
            if (!store.IsLoaded)
                return;

            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                store.Save();
            }
            catch (System.Exception e)
            {
                Debug.LogError("[WaveController] Autosave failed: " + e.Message);
                return;
            }

            // one frame at 30 fps is 33 ms: a slower save would be a visible hitch
            if (watch.ElapsedMilliseconds > 16)
                Debug.LogWarning($"[WaveController] Autosave took {watch.ElapsedMilliseconds} ms.");
        }

        private void DismissGuests()
        {
            foreach (GuestAI guest in trackedGuests)
                if (guest != null) guest.Leave();
        }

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
                    trackedGuests.Clear();
                    SyncBuildings();
                    break;
                case GameState.WaveActive:
                    WavePlan plan = Planner?.Plan(stateMachine.NextWave);
                    if (plan != null) resort.RecordPlayedNeeds(plan.Needs.Select(need => need.NeedId));
                    break;
                case GameState.WaveComplete:
                    trackedGuests.Clear();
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

        private void OnGuestSpawned(GuestAI guest)
        {
            if (guest != null)
                trackedGuests.Add(guest);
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

            if (guestSpawner == null)
            {
                Debug.LogError("[WaveController] Guest spawner is not assigned! Please assign it in the inspector.");
            }
            else if (Arrivals != null && Buildings != null)
            {
                guestSpawner.GuestSpawned += OnGuestSpawned;
                waveGuests = new WaveGuests(Arrivals, Buildings, guestSpawner,
                    message => Debug.LogWarning("[WaveController] " + message));
            }

            if (ferryArrival == null)
            {
                Debug.LogError("[WaveController] Ferry arrival is not assigned! Please assign it in the inspector.");
                return;
            }
            guestArrivalPresenter = new GuestArrivalPresenter(stateMachine, stateMachine, ferryArrival);
        }

        private void BindWaveArrivals()
        {
            if (Planner == null || configs?.WaveSystem == null)
                return;

            Arrivals = new WaveArrivalsPresenter(stateMachine, Planner, configs.WaveSystem.WaveTimerS);
            Buildings = WaveBuildings.From(configs);
            BuildingQueues.AddRange(Buildings.Queues);
            if (configs.Energy != null)
                boosts = new BuildingBoosts(stateMachine, Buildings, configs.Energy, TrySpendEnergy);
            waveTicker = new WaveTicker(Arrivals, Buildings);
            NeedStates = new NeedStates(stateMachine, Buildings,
                () => Arrivals.Current != null && Arrivals.Current.AllArrived,
                () => configs.Buildings.Buildings.Select(building => building.Need),
                needId => ActiveNeeds().Contains(needId),
                configs.WaveSystem.BottleneckThreshold, configs.WaveSystem.BottleneckHysteresisS);
            NeedStates.Changed += LogNeedState;
            if (configs.WaveSystem.Rush != null)
                rush = new WaveRush(stateMachine, () => Arrivals.Current, configs.WaveSystem.Rush, UnstaffedBuildings);
            needsProgress = new WaveNeedsProgress(stateMachine, Buildings, needId => rush != null ? rush.Added(needId) : 0);
            waveWaits = new WaveWaits(stateMachine, WaveRating.From(configs), Buildings);
            IBackendClient client = new UnityBackendClient();
            waveScoreReport = new WaveScoreReport(stateMachine, waveWaits, new WaveResultReporter(client, new AnonymousPlayerAuth(client, new PlayerPrefsTokenStore())));
            waveDrain = new WaveDrain(stateMachine, stateMachine, Arrivals, () => BuildingQueues,
                () => trackedGuests.All(guest => guest == null || guest.State == GuestState.Leaving));
            earlyEnd = new WaveEarlyEnd(stateMachine, stateMachine, () => Arrivals.Current, () => waveWaits.Current,
                Buildings, DismissGuests);
            if (configs.WaveSystem.AutosaveIntervalS > 0f)
                autosave = new WaveAutosave(stateMachine, configs.WaveSystem.AutosaveIntervalS, Autosave);
            else
                Debug.LogWarning("[WaveController] wave_system.autosave_interval_s is not above 0, the wave is saved only on changes.");
        }
    }
}
