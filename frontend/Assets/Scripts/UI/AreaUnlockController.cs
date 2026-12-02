using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    /// Joins S9 (AreaUnlockPresenter + AreaUnlockView) to the game: the economy pays, ResortManager builds
    /// the zone, the wave controller plans the next wave with the new need, taps on a site or on a zone card
    /// open S9 again. Added to the ResortManager object at runtime.
    public class AreaUnlockController : MonoBehaviour, IAreaUnlockHost
    {
        private ResortManager resort;
        private WaveController waves;
        private PlayerEconomy economy;
        private BuildingPlacer placer;
        private BuildModeHud hud;
        private AreaUnlockView view;
        private AreaUnlockPresenter presenter;
        private ZoneProgress progress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInScene()
        {
            if (FindFirstObjectByType<AreaUnlockController>() != null) return;
            ResortManager sceneResort = FindFirstObjectByType<ResortManager>();
            if (sceneResort != null) sceneResort.gameObject.AddComponent<AreaUnlockController>();
        }

        private void Start()
        {
            resort = GetComponent<ResortManager>();
            if (resort == null) resort = FindFirstObjectByType<ResortManager>();
            waves = FindFirstObjectByType<WaveController>();
            economy = FindFirstObjectByType<PlayerEconomy>();
            placer = FindFirstObjectByType<BuildingPlacer>();
            hud = FindFirstObjectByType<BuildModeHud>();
        }

        private void OnDestroy()
        {
            if (presenter != null && waves != null) waves.UpgradeStep.Remove(presenter);
            presenter?.Dispose();
            if (placer != null) placer.SiteTapped -= OnSiteTapped;
        }

        private void Update()
        {
            if (presenter != null) return;
            // the zones need the layout, the saved progress and the wave state
            if (resort == null || !resort.IsReady || resort.Layout == null || waves == null || waves.State == null) return;
            Bind();
        }

        private void Bind()
        {
            progress = new ZoneProgress(resort.Layout, Unlocks.Has, () => GameConfigService.Current);
            view = gameObject.AddComponent<AreaUnlockView>();
            presenter = new AreaUnlockPresenter(waves.State, progress, view, this);
            // S9 opens in the UPGRADE step after Wave Complete, after S5
            waves.UpgradeStep.Add(presenter);
            if (placer != null) placer.SiteTapped += OnSiteTapped;

            SitePlots plots = GetComponent<SitePlots>();
            if (plots != null)
            {
                plots.IsAvailable = zone => presenter.StateOf(zone) == ZoneState.Available;
                plots.MarkDirty();
            }

            // a zone the player passed the gate of in an earlier session and never saw
            presenter.ShowNewlyAvailable();
        }

        /// The zone's state for menus (null before the game is ready).
        public ZoneState? StateOf(IslandZone zone) => presenter?.StateOf(zone);

        /// A zone card in the build menu: S9 for an available zone, a note for a locked one.
        public bool Open(IslandZone zone) => presenter != null && presenter.Open(zone);

        private void OnSiteTapped(BuildingSite site)
        {
            if (presenter == null || site == null || resort.Layout == null) return;
            presenter.Open(resort.Layout.ZoneOf(site));
        }

        // ---- IAreaUnlockHost ---------------------------------------------------------------------

        public int Coins => economy != null ? economy.Coins : 0;
        public int WavesCompleted => resort.WavesCompleted;
        public IReadOnlyCollection<string> OfferedZones => resort.OfferedZones;

        public bool TrySpendCoins(int amount) => amount <= 0 || (economy != null && economy.TrySpendCoins(amount));

        public bool BuildZone(IslandZone zone)
        {
            Unlocks.Unlock(zone.UnlockId);
            bool built = false;
            foreach (BuildingSite site in resort.Layout.SitesIn(zone.Id))
                built |= resort.TryBuildOnSite(site);
            if (built && economy != null) economy.AddResortValue(ZoneTerms.ResortValue(zone, GameConfigService.Current));
            if (waves != null) waves.RefreshPlan();
            return built;
        }

        public void MarkOffered(string zoneId) => resort.MarkOffered(zoneId);

        public AreaOffer Describe(IslandZone zone)
        {
            var offer = new AreaOffer { ZoneName = zone.DisplayName };
            foreach (BuildingSite site in resort.Layout.SitesIn(zone.Id))
            {
                if (site.Building == null) continue;
                BuildingConfig building = site.Building;
                offer.BuildingName = BuildingName(building);
                offer.PlotSprite = resort.Layout.PlotSprite(building.Footprint, site.Rotation);
                Sprite turned = building.SpriteFor(site.Rotation);
                offer.BuildingSprite = turned != null ? turned : PrefabSprite(building);
                if (building.ServedNeed != null)
                {
                    offer.NeedId = building.ServedNeed.Id;
                    offer.NeedName = NeedName(building.ServedNeed);
                    offer.NewNeed = resort.CountServing(offer.NeedId) == 0;
                    offer.NextWaveUnits = NextWaveUnits(offer.NeedId);
                }
                break;
            }
            return offer;
        }

        public void Notify(string text)
        {
            if (hud != null) hud.ShowMessage(text);
            else Debug.Log(text);
        }

        // Volume of the need in the next wave once it is bought (the late-debut rule included).
        private int NextWaveUnits(string needId)
        {
            if (waves == null || waves.Planner == null || waves.State == null) return 0;
            GameConfigs configs = GameConfigService.Current;
            if (configs?.Waves == null) return 0;
            var withNeed = new List<string>(resort.ActiveNeedIds()) { needId };
            var planner = new ScriptedWavePlanner(configs.Waves, () => withNeed, id => !resort.WasNeedPlayed(id),
                configs.WaveSystem != null ? configs.WaveSystem.NewNeedDebutRatio : 1f);
            WavePlan plan = planner.Plan(waves.State.NextWave);
            if (plan == null) return 0;
            foreach (NeedDemand need in plan.Needs)
                if (need.NeedId == needId) return need.Units;
            return 0;
        }

        // the HUD is in English; the configs carry Slovak names
        private static string NeedName(NeedConfig need)
        {
            switch (need.Id)
            {
                case "rooms": return "Rooms";
                case "food": return "Food";
                case "drinks": return "Drinks";
                case "relax": return "Relax";
                case "ocean_view": return "Ocean View";
                default: return need.DisplayName;
            }
        }

        private static string BuildingName(BuildingConfig building)
        {
            switch (building.Id)
            {
                case "reception": return "Reception";
                case "restaurant": return "Restaurant";
                case "beachbar": return "Beach Bar";
                case "pool": return "Pool";
                case "bungalows": return "Bungalows";
                default: return building.DisplayName;
            }
        }

        private static Sprite PrefabSprite(BuildingConfig building)
        {
            if (building.Prefab == null) return null;
            SpriteRenderer renderer = building.Prefab.GetComponentInChildren<SpriteRenderer>(true);
            return renderer != null ? renderer.sprite : null;
        }
    }
}
