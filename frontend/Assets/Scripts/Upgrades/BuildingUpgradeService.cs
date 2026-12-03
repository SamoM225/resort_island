using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Backend;
using ResortIsland.Characters;
using ResortIsland.Config;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Upgrades
{
    /// Building upgrades Lv1 → Lv3 between waves: pays the Coins, raises the level of the placed building
    /// (sprite + seats), gives the wave simulation and the guest occupancy the new seats and saves the map.
    /// Added at runtime next to the ResortManager, so the scene needs no change.
    public class BuildingUpgradeService : MonoBehaviour
    {
        private ResortManager resort;
        private PlayerEconomy economy;
        private WaveController waves;
        private readonly Dictionary<string, string> needByBuilding = new Dictionary<string, string>();
        private readonly List<string> buildingOrder = new List<string>();
        private bool applied;

        public BuildingLevelRules Rules { get; private set; }
        public ServiceRules Service { get; private set; }
        public double WaveSeconds { get; private set; }
        public bool IsReady => Rules != null && Service != null && resort != null && resort.IsReady;
        public GameState State => waves != null && waves.State != null ? waves.State.Current : GameState.AwaitingWave;
        public int Coins => economy != null ? economy.Coins : 0;

        /// A building reached a new level (the panels refresh, S5 closes).
        public event Action<PlacedBuilding> Upgraded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInScene()
        {
            if (FindFirstObjectByType<BuildingUpgradeService>() != null) return;
            ResortManager sceneResort = FindFirstObjectByType<ResortManager>();
            if (sceneResort != null) sceneResort.gameObject.AddComponent<BuildingUpgradeService>();
        }

        private void Start()
        {
            resort = GetComponent<ResortManager>();
            if (resort == null) resort = FindFirstObjectByType<ResortManager>();
            economy = FindFirstObjectByType<PlayerEconomy>();
            waves = FindFirstObjectByType<WaveController>();

            GameConfigs configs = GameConfigService.Current;
            if (configs?.Buildings == null || configs.WaveSystem == null)
            {
                Debug.LogError("[BuildingUpgradeService] Game configs are not loaded, buildings cannot be upgraded.");
                return;
            }

            try
            {
                Rules = BuildingLevelRules.From(configs.Buildings);
                Service = ServiceRules.From(configs.WaveSystem);
            }
            catch (ArgumentException e)
            {
                Debug.LogError("[BuildingUpgradeService] Building levels in the configs are broken: " + e.Message);
                return;
            }

            WaveSeconds = configs.WaveSystem.WaveTimerS;
            if (configs.Buildings.Buildings != null)
                foreach (BuildingDefinition building in configs.Buildings.Buildings)
                    if (building != null && !string.IsNullOrEmpty(building.Id) && !needByBuilding.ContainsKey(building.Id))
                    {
                        needByBuilding.Add(building.Id, building.Need);
                        buildingOrder.Add(building.Id);
                    }

            if (waves != null && waves.State != null) waves.State.Changed += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (waves != null && waves.State != null) waves.State.Changed -= OnStateChanged;
        }

        private void Update()
        {
            // the map is loaded in ResortManager.Start; give its buildings their seats once it is there
            if (applied || !IsReady) return;
            applied = true;
            ApplyAll();
        }

        // Buildings placed or loaded since (unlocks, a loaded layout) get their seats before the wave starts.
        private void OnStateChanged(GameState state)
        {
            if (state == GameState.WaveIncoming && IsReady) ApplyAll();
        }

        public bool HasWorker(PlacedBuilding building) => resort != null && resort.HasWorkerAtBuilding(building);

        /// Need id the building serves in waves (buildings config), null when it serves none.
        public string NeedOf(PlacedBuilding building)
            => building != null && building.Config != null && needByBuilding.TryGetValue(building.Config.Id, out string need) ? need : null;

        /// Placed buildings in the order of the buildings config (it breaks ties in S5).
        public IEnumerable<PlacedBuilding> BuildingsInConfigOrder()
        {
            if (resort == null) yield break;
            foreach (string buildingId in buildingOrder)
                foreach (PlacedBuilding building in resort.Buildings)
                    if (building != null && building.Config != null && building.Config.Id == buildingId)
                        yield return building;
        }

        public UpgradeOffer Offer(PlacedBuilding building)
        {
            if (!IsReady || building == null || building.Config == null) return null;
            return UpgradeOffer.For(building.Config.Id, building.Level, Coins, State, Rules, Service, WaveSeconds);
        }

        public UpgradeStatus TryUpgrade(PlacedBuilding building)
        {
            if (!IsReady || building == null || building.Config == null)
                return UpgradeStatus.NotBetweenWaves;

            UpgradeStatus status = BuildingUpgrade.Check(Rules, building.Level, Coins, State);
            if (status != UpgradeStatus.Available)
                return status;

            int cost = Rules.NextCost(building.Level);
            if (cost > 0 && (economy == null || !economy.TrySpendCoins(cost)))
                return UpgradeStatus.NotEnoughCoins;

            building.SetLevel(Rules.Clamp(building.Level) + 1);
            if (economy != null) economy.AddResortValue(Rules.ResortValue(building.Level));
            Apply(building);
            resort.SaveGame();
            Upgraded?.Invoke(building);
            return UpgradeStatus.Available;
        }

        public void ApplyAll()
        {
            if (!IsReady) return;
            foreach (PlacedBuilding building in resort.Buildings)
                Apply(building);
        }

        private void Apply(PlacedBuilding building)
        {
            if (building == null || building.Config == null) return;

            int level = Rules.Clamp(building.Level);
            if (level != building.Level) building.SetLevel(level);
            int seats = Rules.Seats(level);

            BuildingOccupancy occupancy = building.GetComponent<BuildingOccupancy>();
            if (occupancy != null) occupancy.SetCapacity(seats);

            WaveBuildings wave = waves != null ? waves.Buildings : null;
            if (wave != null && needByBuilding.TryGetValue(building.Config.Id, out string need) && wave.Serves(need))
                wave.SetSeats(need, seats);
        }
    }
}
