using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Tilemaps;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Save;
using ResortIsland.Characters;
using ResortIsland.Waves;

namespace ResortIsland.Resort
{
    public class ResortManager : MonoBehaviour, IWorkerMoves
    {
        [Header("Scene")]
        [SerializeField] private Grid grid;
        [SerializeField] private Tilemap groundTilemap;
        [SerializeField] private IslandGenerator islandGenerator;

        [Header("Config")]
        [SerializeField] private ResortStartConfig startConfig;
        [SerializeField] private BuildingConfig[] catalog;
        [Tooltip("Plaza, zones and building sites. Empty = Resources/IslandLayout.")]
        [SerializeField] private IslandLayout layout;

        [Header("Paths")]
        [Tooltip("Its landing cell is the start of the main path. Found automatically when empty.")]
        [SerializeField] private Pier pier;
        [Tooltip("Path styles: look, price, unlock wave.")]
        [SerializeField] private PathStyleCatalog pathStyles;

        // every cell of a footprint points to its building
        private readonly Dictionary<Vector3Int, PlacedBuilding> occupied = new Dictionary<Vector3Int, PlacedBuilding>();
        private readonly List<PlacedBuilding> buildings = new List<PlacedBuilding>();
        private readonly List<GameObject> workers = new List<GameObject>();
        private readonly List<NeedConfig> activeNeeds = new List<NeedConfig>();
        private readonly List<PathFootprint> footprints = new List<PathFootprint>();
        private WorkerAI tutorialReservedWorker;
        // site id -> the building standing on it
        private readonly Dictionary<string, PlacedBuilding> bySite = new Dictionary<string, PlacedBuilding>();
        // every cell of every lot, built or not: paths, guests and the pier keep off them
        private HashSet<Vector3Int> lotCells = new HashSet<Vector3Int>();
        // plaza and the main path from the pier: the predefined paths start here
        private readonly HashSet<Vector3Int> hubCells = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> routeScratch = new List<Vector3Int>();
        private SiteRoutes siteRoutes;

        private PathNetwork paths;
        // paths are generated once the pier (start of the main path) exists
        private bool pathsReady;
        private bool pathsGenerated;
        // cells before the running path edit; null when no edit is running
        private Dictionary<Vector3Int, PathCell> pathEditSnapshot;

        public bool IsReady { get; private set; }
        public BuildingConfig[] Catalog => catalog;
        public IReadOnlyList<NeedConfig> ActiveNeeds => activeNeeds;
        public PathNetwork Paths => paths;
        public bool PathsReady => pathsReady;
        public PathStyleCatalog PathStyles => pathStyles;
        public IReadOnlyList<GameObject> Workers => workers;
        public IslandLayout Layout => layout;
        public Grid Grid => grid;
        public IslandGenerator Island => islandGenerator;
        /// The pier the main path starts from (null when the scene has none).
        public Pier Pier => pier;
        public event Action<string> Moved;
        /// A building was built on a site, or a zone was unlocked: site markers and menus refresh.
        public event Action SitesChanged;

        /// The highest wave the player has completed (saved): the gates of the zones are checked against it.
        public int WavesCompleted { get; private set; }
        /// Zones whose S9 already opened by itself (saved).
        public IReadOnlyCollection<string> OfferedZones => offeredZones;
        private readonly HashSet<string> offeredZones = new HashSet<string>();
        private readonly HashSet<string> playedNeeds = new HashSet<string>();

        public void RecordWaveCompleted(int wave)
        {
            if (wave <= WavesCompleted) return;
            WavesCompleted = wave;
            SaveGame();
            SitesChanged?.Invoke();
        }

        public void MarkOffered(string zoneId)
        {
            if (!string.IsNullOrEmpty(zoneId) && offeredZones.Add(zoneId)) SaveGame();
        }

        /// The needs a wave just brought were played: from now on they are no new needs.
        public void RecordPlayedNeeds(IEnumerable<string> needIds)
        {
            bool changed = false;
            foreach (string id in needIds)
                if (!string.IsNullOrEmpty(id)) changed |= playedNeeds.Add(id);
            if (changed) SaveGame();
        }

        public bool WasNeedPlayed(string needId) => playedNeeds.Contains(needId);

        /// Needs the resort has a building for: only these spawn in a wave (WR9).
        public IEnumerable<string> ActiveNeedIds()
        {
            var result = new HashSet<string>();
            foreach (PlacedBuilding b in buildings)
                if (b != null && b.Config != null && b.Config.ServedNeed != null) result.Add(b.Config.ServedNeed.Id);
            return result;
        }

        /// How many buildings serve the need (a second bar or pool adds seats to it).
        public int CountServing(string needId)
        {
            int count = 0;
            foreach (PlacedBuilding b in buildings)
                if (b != null && b.Config != null && b.Config.ServedNeed != null && b.Config.ServedNeed.Id == needId) count++;
            return count;
        }

        // The map used to have its own file; it now lives in the shared save (SaveStore). A legacy file is imported once.
        private string LegacySavePath => Path.Combine(Application.persistentDataPath, "resort_save.json");
        // SAVE LAYOUT used to write its own building_layout.json; it is now part of the shared save, imported once.
        private string LegacyLayoutPath => Path.Combine(Application.persistentDataPath, "building_layout.json");
        public bool HasBuildingLayoutSave() => store != null && store.IsLoaded && store.Data.buildingLayout != null;

        private SaveStore store;
        private GameTuning tuning;

        /// Prices, limits, capacity and workers from the game configs; follows a newer download of them.
        public GameTuning Tuning
        {
            get
            {
                GameConfigs current = GameConfigService.Current;
                if (tuning == null || tuning.Configs != current)
                {
                    if (current == null) Debug.LogError("ResortManager: game configs are not loaded, nothing can be built.");
                    tuning = new GameTuning(current);
                }
                return tuning;
            }
        }

        private void Awake()
        {
            if (layout == null) layout = IslandLayout.LoadDefault();
            if (layout == null)
                Debug.LogError("ResortManager: island layout not found (Resources/IslandLayout), there are no building sites.");
            else
            {
                lotCells = layout.LotCells();
                foreach (string error in layout.Validate()) Debug.LogError("IslandLayout: " + error);
            }
            paths = new PathNetwork(IsPathGround);
            // works without the scene reference too (Assets/Resources/PathStyles.asset)
            if (pathStyles == null) pathStyles = Resources.Load<PathStyleCatalog>("PathStyles");
            if (pathStyles != null) paths.DefaultStyle = pathStyles.DefaultStyleId;
            else Debug.LogError("ResortManager: path styles not found (Resources/PathStyles), paths will be invisible.");
        }

        private void Start()
        {
            if (grid == null || startConfig == null)
            {
                Debug.LogError("ResortManager: v Inspectore treba vyplniť Grid a Start Config.");
                return;
            }

            store = SaveStore.Shared;
            if (!store.IsLoaded)
                Debug.LogError("ResortManager: uloženie nie je načítané (načíta ho PlayerEconomy), mapa sa nebude ukladať.");

            if (pier == null) pier = FindFirstObjectByType<Pier>();

            ImportLegacyLayout();
            if (!LoadGame()) StartNewGame();

            Unlocks.OnUnlocked += OnUnlocked;
            if (layout != null)
            {
                SitePlots plots = GetComponent<SitePlots>();
                if (plots == null) plots = gameObject.AddComponent<SitePlots>();
                plots.Init(this);
            }
            IslandVegetation vegetation = GetComponent<IslandVegetation>();
            if (vegetation == null) vegetation = gameObject.AddComponent<IslandVegetation>();
            vegetation.Init(this);
            IsReady = true;
        }

        private void OnDestroy() => Unlocks.OnUnlocked -= OnUnlocked;

        private void OnApplicationQuit()
        {
            if (IsReady) SaveGame();
        }

        private void OnUnlocked(string id)
        {
            // a zone brings its worker along (workers_added)
            SyncWorkers();
            SaveGame();
            SitesChanged?.Invoke();
        }

        private void Update()
        {
            if (!IsReady) return;
            if (!pathsReady && (pier == null || pier.IsBuilt)) InitPaths();
            if (Input.GetKeyDown(KeyCode.F9)) ResetGame();
        }

        // Sand and grass slabs stand above the water level, so objects on them are lifted by that height.
        public Vector3 CellToWorld(Vector3Int cell)
        {
            Vector3 world = grid.GetCellCenterWorld(cell);
            if (islandGenerator != null) world.y += islandGenerator.GroundHeightAt(cell);
            return world;
        }

        /// World position of the footprint centre; the ResortEmpire sprites have their pivot there.
        public Vector3 FootprintToWorld(Vector3Int origin, Vector2Int size)
        {
            Vector3 local = grid.CellToLocalInterpolated(
                new Vector3(origin.x + size.x * 0.5f, origin.y + size.y * 0.5f, 0f));
            Vector3 world = grid.LocalToWorld(local);
            if (islandGenerator != null)
                world.y += islandGenerator.GroundHeightAt(origin + new Vector3Int(size.x / 2, size.y / 2, 0));
            return world;
        }

        public Vector3Int WorldToCell(Vector3 world) => grid.WorldToCell(world);

        public bool IsFree(Vector3Int cell) => IsAreaFree(cell, Vector2Int.one);

        /// Every cell of the footprint is on buildable land and not used by another building. The lots of
        /// building sites count as used unless allowLots is set: they are kept for their building.
        public bool IsAreaFree(Vector3Int origin, Vector2Int size, PlacedBuilding ignore = null, bool allowLots = false)
        {
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                var cell = new Vector3Int(origin.x + x, origin.y + y, 0);
                if (occupied.TryGetValue(cell, out var other) && other != ignore) return false;
                if (!allowLots && lotCells.Contains(cell)) return false;
                if (groundTilemap != null && !groundTilemap.HasTile(cell)) return false;
                if (islandGenerator != null &&
                    (!islandGenerator.TryGetTile(cell, out var tile) || !tile.isBuildable)) return false;
            }
            return true;
        }

        /// A guest can stand there: free buildable land (a path may lie on it).
        public bool IsUsableEntrance(Vector3Int cell, PlacedBuilding ignore = null) => IsAreaFree(cell, Vector2Int.one, ignore);

        // ---- building sites ---------------------------------------------------------------------

        /// The cell belongs to the lot of a building site (built or not).
        public bool IsLot(Vector3Int cell) => lotCells.Contains(cell);

        /// The site whose lot covers the cell, or null.
        public BuildingSite SiteAt(Vector3Int cell)
        {
            if (layout == null || !lotCells.Contains(cell)) return null;
            foreach (BuildingSite site in layout.Sites)
                if (site != null && site.Contains(cell)) return site;
            return null;
        }

        public PlacedBuilding BuildingOn(string siteId)
            => siteId != null && bySite.TryGetValue(siteId, out var building) && building != null ? building : null;

        public bool IsSiteBuilt(BuildingSite site) => site != null && BuildingOn(site.Id) != null;

        /// The zone is open: a starting zone, or one whose unlock the player has.
        public bool IsZoneUnlocked(IslandZone zone) => zone != null && Unlocks.Has(zone.UnlockId);

        /// The site is empty, its zone is open and it has a building to put there.
        public bool CanBuildOnSite(BuildingSite site)
            => site != null && site.Building != null && site.Building.Prefab != null && !IsSiteBuilt(site) &&
               IsZoneUnlocked(layout != null ? layout.ZoneOf(site) : null);

        /// Builds the site's building on its lot, lays its path from the plaza and adds the worker that comes
        /// with it (there is always one worker less than buildings). The caller pays for it.
        public bool TryBuildOnSite(BuildingSite site)
        {
            if (!CanBuildOnSite(site))
            {
                Debug.Log("Na stavenisko " + (site != null ? site.Id : "?") + " sa nedá stavať: je zamknuté alebo už postavené.");
                return false;
            }

            PlacedBuilding placed = PlaceOnSite(site);
            if (placed == null) return false;

            if (pathsReady)
            {
                LaySiteRoute(placed);
                paths.Reconnect(Footprints(), new HashSet<object> { placed });
            }
            SyncWorkers();
            SaveGame();
            SitesChanged?.Invoke();
            return true;
        }

        private PlacedBuilding PlaceOnSite(BuildingSite site)
            => PlaceBuilding(site.Building, site.Origin, site.Rotation, false, site.Id);

        /// Open zones are always built: the starting zones and the zones the player bought (buying a zone builds
        /// it). Runs for a new game and for a save that lacks one of their buildings.
        private void BuildStartingSites()
        {
            if (layout == null) return;
            foreach (BuildingSite site in layout.Sites)
            {
                if (site == null || site.Building == null || IsSiteBuilt(site)) continue;
                if (IsZoneUnlocked(layout.ZoneOf(site))) PlaceOnSite(site);
            }
        }

        public IReadOnlyList<PlacedBuilding> Buildings => buildings;

        public bool TryGetBuilding(Vector3Int cell, out PlacedBuilding building)
            => occupied.TryGetValue(cell, out building);

        public int CountOf(BuildingConfig config)
        {
            int count = 0;
            foreach (var b in buildings)
                if (b.Config == config) count++;
            return count;
        }

        /// origin = lowest x/y cell of the building footprint. Buildings go on sites: use TryBuildOnSite.
        public PlacedBuilding PlaceBuilding(BuildingConfig config, Vector3Int origin, int rotation = 0, bool save = true, string siteId = null)
        {
            if (config == null || config.Prefab == null)
            {
                Debug.LogError("PlaceBuilding: budova nemá priradený prefab.");
                return null;
            }
            if (!IsAreaFree(origin, BuildingRotation.Size(config.Footprint, rotation), null, true))
                Debug.LogWarning("PlaceBuilding: oblasť od bunky " + origin + " je obsadená.");

            var go = Instantiate(config.Prefab);
            var placed = go.GetComponent<PlacedBuilding>();
            if (placed == null) placed = go.AddComponent<PlacedBuilding>();

            placed.Init(config);
            placed.SetRotation(rotation);
            placed.SiteId = siteId;
            if (placed.GetComponent<WorkerBuildingOccupancy>() == null)
                placed.gameObject.AddComponent<WorkerBuildingOccupancy>();
            Register(placed, origin);
            buildings.Add(placed);
            if (siteId != null) bySite[siteId] = placed;

            if (save) SaveGame();
            return placed;
        }

        private void Register(PlacedBuilding building, Vector3Int origin)
        {
            Vector2Int size = building.Footprint;
            building.SetCell(origin, FootprintToWorld(origin, size));
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
                occupied[new Vector3Int(origin.x + x, origin.y + y, 0)] = building;
            if (islandGenerator != null) islandGenerator.TrySetOccupied(origin, size, true);
        }

        private void Unregister(PlacedBuilding building)
        {
            Vector2Int size = building.Footprint;
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                var cell = new Vector3Int(building.Cell.x + x, building.Cell.y + y, 0);
                if (occupied.TryGetValue(cell, out var other) && other == building) occupied.Remove(cell);
            }
            if (islandGenerator != null) islandGenerator.TrySetOccupied(building.Cell, size, false);
        }

        // ---- paths ------------------------------------------------------------------------------

        public bool CanBuildPath(Vector3Int cell) => pathsReady && paths.CanAdd(cell);
        public bool CanRemovePath(Vector3Int cell) => pathsReady && paths.CanRemove(cell);

        /// Lays a manual path cell. The caller saves the game when the stroke ends.
        public bool TryBuildPath(Vector3Int cell, string style = null, int level = 1)
            => pathsReady && paths.AddManual(cell, style, ClampLevel(style, level));

        /// Removes a generated or manual path cell; it is not generated again on its own.
        public bool TryRemovePath(Vector3Int cell) => pathsReady && paths.Remove(cell);

        public bool CanRestylePath(Vector3Int cell, string style)
            => pathsReady && paths.TryGet(cell, out var c) && c.Style != style;

        /// Gives an existing path another style; its level is kept where the new style has it.
        public bool TryRestylePath(Vector3Int cell, string style)
            => CanRestylePath(cell, style) && paths.TryGet(cell, out var c) &&
               paths.SetLook(cell, style, ClampLevel(style, c.Level));

        public bool CanUpgradePath(Vector3Int cell, string style, int level)
            => pathsReady && paths.TryGet(cell, out var c) && c.Style == style && c.Level != ClampLevel(style, level);

        /// Sets the level of a path of the given style.
        public bool TryUpgradePath(Vector3Int cell, string style, int level)
            => CanUpgradePath(cell, style, level) && paths.SetLook(cell, style, ClampLevel(style, level));

        private int ClampLevel(string style, int level)
        {
            PathStyle found = pathStyles != null ? pathStyles.Find(style) : null;
            return found != null ? found.ClampLevel(level) : Mathf.Max(1, level);
        }

        // ---- path edit session (the path editor's X / Done) ---------------------------------

        public bool IsEditingPaths => pathEditSnapshot != null;

        /// Coins the changes made since BeginPathEdit cost.
        public int PendingPathCost => pathEditSnapshot == null ? 0
            : PathNetwork.ChangeCost(pathEditSnapshot, paths.Cells, PathCostPerTile);

        /// Resort value the changes made since BeginPathEdit give (every new or changed tile, like the price).
        public int PendingPathValue => pathEditSnapshot == null ? 0
            : PathNetwork.ChangeCost(pathEditSnapshot, paths.Cells, PathValuePerTile);

        public int PathCostPerTile(string style, int level) => Tuning.PathCost(StyleId(style), level);

        public int PathValuePerTile(string style, int level) => Tuning.PathValue(StyleId(style), level);

        public bool IsPathStyleUnlocked(string style, int reachedWave) => Tuning.IsPathUnlocked(StyleId(style), reachedWave);

        // an empty or unknown style is drawn as the default one, so it is priced as the default one too
        private string StyleId(string style) => pathStyles != null ? pathStyles.FindOrDefault(style)?.Id ?? style : style;

        public void BeginPathEdit()
        {
            if (!IsEditingPaths) pathEditSnapshot = paths.Snapshot();
        }

        /// Keeps the changes (the caller has paid PendingPathCost).
        public void CommitPathEdit()
        {
            if (!IsEditingPaths) return;
            pathEditSnapshot = null;
            SaveGame();
        }

        /// Throws the changes away.
        public void CancelPathEdit()
        {
            if (!IsEditingPaths) return;
            var snapshot = pathEditSnapshot;
            pathEditSnapshot = null;
            paths.RestoreSnapshot(snapshot);
        }

        // free buildable land without a building
        private bool IsPathGround(Vector3Int cell) => IsAreaFree(cell, Vector2Int.one);

        private void InitPaths()
        {
            pathsReady = true;
            BuildHub();
            PlanSiteRoutes();

            if (!pathsGenerated)
            {
                GenerateAllPaths();
                SaveGame();
            }
        }

        /// The hub the predefined paths start from: the plaza and the main path from the pier landing to it.
        /// Both are main path (they cannot be erased) and come from the layout and the pier, so they are not saved.
        private void BuildHub()
        {
            hubCells.Clear();
            if (layout != null)
                foreach (Vector3Int cell in layout.PlazaCells())
                    if (IsPathGround(cell) || paths.IsMain(cell))
                    {
                        paths.SetMain(cell, 0);
                        hubCells.Add(cell);
                    }

            if (pier == null || !pier.HasDock) return;
            Vector3Int landing = pier.Dock.LandingCell;
            paths.SetMain(landing, PathFinder.DirectionBit(pier.Dock.Seaward));
            hubCells.Add(landing);
            if (layout == null || hubCells.Count <= 1) return;

            var plaza = new HashSet<Vector3Int>(layout.PlazaCells());
            if (!PathFinder.TryFind(new[] { landing }, c => IsPathGround(c) || paths.IsMain(c), plaza.Contains, routeScratch))
            {
                Debug.LogWarning("Chodník: od mola k námestiu nevedie cesta.");
                return;
            }
            foreach (Vector3Int cell in routeScratch)
            {
                if (hubCells.Contains(cell)) continue;
                paths.SetMain(cell, 0);
                hubCells.Add(cell);
            }
        }

        // Plans the path of every site, built or not, in the layout's order: the same site always gets the
        // same path, whatever order its buildings come in.
        private void PlanSiteRoutes()
        {
            siteRoutes = null;
            if (layout == null || hubCells.Count == 0) return;
            var entrances = new List<KeyValuePair<string, Vector3Int>>();
            foreach (BuildingSite site in layout.Sites)
                if (site != null && site.Building != null)
                    entrances.Add(new KeyValuePair<string, Vector3Int>(site.Id, site.Entrance));
            siteRoutes = SiteRoutes.Plan(entrances, hubCells, IsRouteGround);
        }

        /// Cells the predefined paths use now or later: the hub (plaza and main path from the pier) and the planned
        /// path of every site, built or not. Empty until the paths are ready.
        public IEnumerable<Vector3Int> PlannedPathCells()
        {
            foreach (Vector3Int cell in hubCells) yield return cell;
            if (siteRoutes == null) yield break;
            foreach (Vector3Int cell in siteRoutes.AllCells()) yield return cell;
        }

        // land a planned path may cross: free land outside the lots (built buildings stand on lots)
        private bool IsRouteGround(Vector3Int cell)
            => !lotCells.Contains(cell) && islandGenerator != null &&
               islandGenerator.TryGetTile(cell, out var tile) && tile.isBuildable;

        private void LaySiteRoute(PlacedBuilding building)
        {
            if (siteRoutes == null || building == null || !siteRoutes.TryGetRoute(building.SiteId, routeScratch)) return;
            paths.AddRoute(new PathFootprint(building, building.Cell, building.Footprint, building.EntranceCell), routeScratch);
        }

        private void GenerateAllPaths()
        {
            var all = new HashSet<object>();
            foreach (var b in buildings)
            {
                all.Add(b);
                LaySiteRoute(b);
            }
            // a building without a planned path (or whose path is cut) is connected the old way
            paths.Reconnect(Footprints(), all);
            pathsGenerated = true;
        }

        private HashSet<object> ConnectedBuildings()
            => pathsReady ? paths.ConnectedOwners(Footprints()) : null;

        private List<PathFootprint> Footprints()
        {
            footprints.Clear();
            foreach (var b in buildings)
                footprints.Add(new PathFootprint(b, b.Cell, b.Footprint, b.EntranceCell));
            return footprints;
        }

        public void StartNewGame()
        {
            ClearWorld();
            Unlocks.Reset();
            WavesCompleted = 0;
            offeredZones.Clear();
            playedNeeds.Clear();

            // the starting zones of the island layout (ResortStartConfig.StartingBuildings are not used any more)
            BuildStartingSites();

            SetupNeedsAndWorkers();
            if (pathsReady) GenerateAllPaths();
            SaveGame();

            Debug.Log($"Nová hra: {buildings.Count} budovy, {activeNeeds.Count} potreby, {workers.Count} pracovníci");
        }

        public void ResetGame()
        {
            if (File.Exists(LegacySavePath)) File.Delete(LegacySavePath);
            if (store != null && store.IsLoaded) store.Data.resort = new ResortSave();
            StartNewGame();
        }

        public void SaveGame()
        {
            if (store == null || !store.IsLoaded) return;

            var save = new ResortSave();
            foreach (var b in buildings)
            {
                save.buildings.Add(new BuildingSave
                {
                    buildingId = b.Config.Id,
                    siteId = b.SiteId,
                    cellX = b.Cell.x,
                    cellY = b.Cell.y,
                    rotation = b.Rotation,
                    level = b.Level
                });
            }
            save.buildingVersion = BuildingVersion;
            save.siteLayoutVersion = SiteLayoutVersion;
            save.wavesCompleted = WavesCompleted;
            save.offeredZones.AddRange(offeredZones);
            save.playedNeeds.AddRange(playedNeeds);
            save.unlocks.AddRange(Unlocks.All);

            save.pathsGenerated = pathsGenerated;
            save.pathMaskVersion = PathMaskVersion;
            save.pathStyleVersion = PathStyleVersion;
            // an unfinished (unpaid) path edit is not saved
            foreach (var pair in pathEditSnapshot ?? paths.Cells)
            {
                if (pair.Value.Kind == PathKind.Main) continue;
                save.paths.Add(new PathSave
                {
                    cellX = pair.Key.x,
                    cellY = pair.Key.y,
                    kind = (int)pair.Value.Kind,
                    owner = pair.Value.Owner is PlacedBuilding owner ? buildings.IndexOf(owner) : -1,
                    entry = pair.Value.EntryMask,
                    style = pair.Value.Style,
                    level = pair.Value.Level
                });
            }

            store.Data.resort = save;
            try { store.Save(); }
            catch (System.Exception e) { Debug.LogError("Uloženie mapy zlyhalo: " + e.Message); }

        }

        /// Keeps a copy of the building layout in the save (SAVE LAYOUT); LOAD LAYOUT puts the buildings back there.
        public bool SaveBuildingLayout(out string error)
        {
            error = null;
            if (store == null || !store.IsLoaded)
            {
                error = "The save is not loaded.";
                return false;
            }
            try
            {
                var layout = new BuildingLayoutSave
                {
                    saveVersion = 1,
                    savedAtUtc = DateTime.UtcNow.ToString("o")
                };
                for (int i = 0; i < buildings.Count; i++)
                {
                    PlacedBuilding building = buildings[i];
                    if (building == null || building.Config == null)
                    {
                        error = "Layout contains an invalid building.";
                        return false;
                    }
                    layout.buildings.Add(new BuildingSave
                    {
                        instanceId = "building_" + i.ToString("D3"),
                        buildingId = building.Config.Id,
                        siteId = building.SiteId,
                        cellX = building.Cell.x,
                        cellY = building.Cell.y,
                        rotation = building.Rotation,
                        level = building.Level
                    });
                }

                store.Data.buildingLayout = layout;
                store.Save();
                return true;
            }
            catch (Exception e)
            {
                error = e.Message;
                return false;
            }
        }

        /// Validates a complete building layout before clearing or creating anything.
        public bool LoadBuildingLayout(out string error)
        {
            error = null;
            if (!HasBuildingLayoutSave())
            {
                error = "No saved layout found.";
                return false;
            }

            BuildingLayoutSave layout = store.Data.buildingLayout;
            if (layout == null)
            {
                error = "Saved layout is empty.";
                return false;
            }
            if (layout.saveVersion != 1)
            {
                error = "Unsupported layout save version: " + layout.saveVersion + ".";
                return false;
            }
            if (layout.buildings == null)
            {
                error = "Saved layout has no building list.";
                return false;
            }

            var usedSites = new HashSet<string>();
            var instanceIds = new HashSet<string>(System.StringComparer.Ordinal);
            var sitesToBuild = new List<BuildingSite>();
            foreach (BuildingSave buildingSave in layout.buildings)
            {
                if (buildingSave == null)
                {
                    error = "Saved layout contains an invalid building entry.";
                    return false;
                }
                if (!string.IsNullOrEmpty(buildingSave.instanceId) &&
                    !instanceIds.Add(buildingSave.instanceId))
                {
                    error = "Saved layout contains duplicate building IDs.";
                    return false;
                }

                BuildingConfig config = FindConfig(buildingSave.buildingId);
                if (config == null)
                {
                    error = "Unknown building type: " + buildingSave.buildingId + ".";
                    return false;
                }
                if (config.Prefab == null)
                {
                    error = "Building type has no prefab: " + buildingSave.buildingId + ".";
                    return false;
                }

                BuildingSite site = FindSiteFor(buildingSave);
                if (site == null)
                {
                    error = "A saved " + buildingSave.buildingId + " does not stand on a building site of this island.";
                    return false;
                }
                if (!usedSites.Add(site.Id))
                {
                    error = "Saved buildings overlap on site " + site.Id + ".";
                    return false;
                }
                sitesToBuild.Add(site);
            }

            ClearWorld();
            // sitesToBuild[i] is the site of layout.buildings[i]
            for (int i = 0; i < sitesToBuild.Count; i++)
            {
                PlacedBuilding placed = PlaceOnSite(sitesToBuild[i]);
                if (placed != null) placed.SetLevel(layout.buildings[i].level);
            }
            BuildStartingSites();

            if (pathsReady)
            {
                pathsGenerated = false;
                GenerateAllPaths();
            }
            SetupNeedsAndWorkers();
            SaveGame();
            return true;
        }

        /// The site a saved building stands on: by its site id, else (saves from before sites) the site of
        /// that building type at the same cell.
        private BuildingSite FindSiteFor(BuildingSave save)
        {
            if (layout == null || save == null) return null;
            BuildingSite site = layout.FindSite(save.siteId);
            if (site != null)
                return site.Building != null && site.Building.Id == save.buildingId ? site : null;
            foreach (BuildingSite candidate in layout.Sites)
                if (candidate != null && candidate.Building != null && candidate.Building.Id == save.buildingId &&
                    candidate.Origin == new Vector3Int(save.cellX, save.cellY, 0))
                    return candidate;
            return null;
        }

        private bool LoadGame()
        {
            ResortSave save = store != null && store.IsLoaded ? store.Data.resort : null;
            bool fromLegacyFile = false;
            if ((save == null || save.buildings.Count == 0) && TryReadLegacySave(out var legacy))
            {
                save = legacy;
                fromLegacyFile = true;
            }

            if (save == null || save.buildings == null || save.buildings.Count == 0) return false;

            ClearWorld();
            Unlocks.Load(save.unlocks);
            WavesCompleted = Mathf.Max(0, save.wavesCompleted);
            offeredZones.Clear();
            if (save.offeredZones != null) offeredZones.UnionWith(save.offeredZones);
            playedNeeds.Clear();
            if (save.playedNeeds != null) playedNeeds.UnionWith(save.playedNeeds);

            // index = position in save.buildings (path owners refer to it), null = skipped
            var loaded = new List<PlacedBuilding>();
            bool onSites = save.siteLayoutVersion >= SiteLayoutVersion;
            foreach (var b in save.buildings)
            {
                BuildingSite site = onSites ? FindSiteFor(b) : FirstFreeSiteFor(b.buildingId, save.unlocks);
                if (site == null || IsSiteBuilt(site))
                {
                    // a building type that is not in the catalog any more, or more of one than the island has sites for
                    Debug.LogWarning("Uložená budova " + b.buildingId + " nemá stavenisko na ostrove, vynechá sa.");
                    loaded.Add(null);
                    continue;
                }
                PlacedBuilding placed = PlaceOnSite(site);
                if (placed != null) placed.SetLevel(b.level);
                loaded.Add(placed);
            }
            BuildStartingSites();

            // a save from the free-placement days keeps its buildings and unlocks; its paths led to the old
            // spots, so they are generated again from the plaza
            if (onSites) LoadPaths(save, loaded);
            else Debug.Log("Uloženie z obdobia voľného stavania: budovy presunuté na staveniská, chodníky sa vygenerujú znova.");
            SetupNeedsAndWorkers();
            if (!onSites) SaveGame();
            Debug.Log($"Načítaná hra: {buildings.Count} budov");

            if (fromLegacyFile && store != null && store.IsLoaded)
            {
                SaveGame();
                RetireLegacySave();
                Debug.Log("Mapa prenesená zo starého resort_save.json do spoločného uloženia.");
            }
            return true;
        }

        /// A building_layout.json from before v2 of the save moves into it (unless the save already has a layout)
        /// and is kept as .imported, so there is one save only.
        private void ImportLegacyLayout()
        {
            if (!File.Exists(LegacyLayoutPath) || store == null || !store.IsLoaded) return;

            if (store.Data.buildingLayout == null)
            {
                try
                {
                    BuildingLayoutSave layout = JsonUtility.FromJson<BuildingLayoutSave>(File.ReadAllText(LegacyLayoutPath));
                    if (layout != null && layout.buildings != null)
                    {
                        store.Data.buildingLayout = layout;
                        store.Save();
                        Debug.Log("Rozloženie budov prenesené z building_layout.json do spoločného uloženia.");
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("building_layout.json sa nepodarilo preniesť: " + e.Message);
                    return;
                }
            }

            string imported = LegacyLayoutPath + ".imported";
            try
            {
                if (File.Exists(imported)) File.Delete(imported);
                File.Move(LegacyLayoutPath, imported);
            }
            catch (IOException e) { Debug.LogWarning("Starý building_layout.json sa nepodarilo premenovať: " + e.Message); }
        }

        private bool TryReadLegacySave(out ResortSave legacy)
        {
            legacy = null;
            if (!File.Exists(LegacySavePath)) return false;

            try { legacy = JsonUtility.FromJson<ResortSave>(File.ReadAllText(LegacySavePath)); }
            catch { return false; }

            return legacy != null;
        }

        // Kept as .imported instead of deleted, in case the import has to be checked.
        private void RetireLegacySave()
        {
            string imported = LegacySavePath + ".imported";
            try
            {
                if (File.Exists(imported)) File.Delete(imported);
                File.Move(LegacySavePath, imported);
            }
            catch (IOException e) { Debug.LogWarning("Starý resort_save.json sa nepodarilo premenovať: " + e.Message); }
        }
        
        /// For saves from before the building sites: the first site of that building type that is still empty,
        /// in a starting zone or in a zone the save had unlocked.
        private BuildingSite FirstFreeSiteFor(string buildingId, List<string> unlocks)
        {
            if (layout == null) return null;
            foreach (BuildingSite site in layout.Sites)
            {
                if (site == null || site.Building == null || site.Building.Id != buildingId || IsSiteBuilt(site)) continue;
                IslandZone zone = layout.ZoneOf(site);
                if (zone != null && (zone.IsStarting || (unlocks != null && unlocks.Contains(zone.UnlockId))))
                    return site;
            }
            return null;
        }

        private void LoadPaths(ResortSave save, List<PlacedBuilding> loaded)
        {
            pathsGenerated = save.pathsGenerated;
            if (save.paths == null) return;

            // generated paths of saves from before entrances led to any side: build them again to the doors
            bool regenerate = save.buildingVersion < BuildingVersion;
            if (regenerate) pathsGenerated = false;

            foreach (var p in save.paths)
            {
                var kind = (PathKind)p.kind;
                if (regenerate && kind == PathKind.Auto) continue;
                PlacedBuilding owner = p.owner >= 0 && p.owner < loaded.Count ? loaded[p.owner] : null;
                // a generated path whose building is gone stays as an ordinary path
                if (kind == PathKind.Auto && owner == null) kind = PathKind.Manual;
                int entry = save.pathMaskVersion >= PathMaskVersion ? p.entry : ConvertOldMask(p.entry);
                string style = kind == PathKind.Auto && save.pathStyleVersion < PathStyleVersion ? null : p.style;
                paths.Restore(new Vector3Int(p.cellX, p.cellY, 0), kind, owner, entry, style, p.level);
            }
        }

        private const int PathMaskVersion = 1;
        private const int PathStyleVersion = 1;
        // 1 = buildings have a rotation and an entrance
        private const int BuildingVersion = 1;
        // 1 = buildings stand on IslandLayout sites
        private const int SiteLayoutVersion = 1;

        // version 0 stored 1 = -x, 2 = +x, 4 = -y, 8 = +y
        private static int ConvertOldMask(int old)
        {
            int mask = 0;
            if ((old & 1) != 0) mask |= PathFinder.DirectionBit(Vector3Int.left);
            if ((old & 2) != 0) mask |= PathFinder.DirectionBit(Vector3Int.right);
            if ((old & 4) != 0) mask |= PathFinder.DirectionBit(Vector3Int.down);
            if ((old & 8) != 0) mask |= PathFinder.DirectionBit(Vector3Int.up);
            return mask;
        }

        private BuildingConfig FindConfig(string id)
        {
            foreach (var c in catalog)
                if (c != null && c.Id == id) return c;
            return null;
        }

        private void SetupNeedsAndWorkers()
        {
            activeNeeds.Clear();
            activeNeeds.AddRange(startConfig.ActiveNeeds);
            SyncWorkers();
        }

        public IReadOnlyList<PlacedBuilding> BuildingList => buildings;
        public WorkerAI SelectedWorker { get; private set; }

        /// Creates/removes workers and repairs assignments whenever the building list changes.
        public void SyncWorkers()
        {
            for (int i = workers.Count - 1; i >= 0; i--)
                if (workers[i] == null) workers.RemoveAt(i);

            int required = WorkerAssignment.RequiredWorkerCount(buildings.Count, Tuning.Workers(Unlocks.Has));
            while (workers.Count > required)
            {
                GameObject extra = workers[workers.Count - 1];
                workers.RemoveAt(workers.Count - 1);
                if (extra != null) Destroy(extra);
            }
            if (tutorialReservedWorker != null && !workers.Contains(tutorialReservedWorker.gameObject))
                tutorialReservedWorker = null;
            if (SelectedWorker != null && !workers.Contains(SelectedWorker.gameObject))
                ClearWorkerSelection();

            if (required > 0 && startConfig != null && startConfig.WorkerPrefab != null)
            {
                while (workers.Count < required)
                {
                    Vector3Int spawn = startConfig.WorkerStartCell;
                    if (islandGenerator != null)
                    {
                        var free = new List<Vector3Int>();
                        islandGenerator.TryFindFreeCells(required - workers.Count + 4, free);
                        if (free.Count > workers.Count)
                            spawn = free[workers.Count];
                    }
                    GameObject worker = Instantiate(startConfig.WorkerPrefab, CellToWorld(spawn), Quaternion.identity);
                    ResortSorting.Apply(worker);
                    WorkerAI ai = worker.GetComponent<WorkerAI>();
                    if (ai == null) ai = worker.AddComponent<WorkerAI>();
                    ai.Initialize(this);
                    workers.Add(worker);
                }
            }

            var assigned = new HashSet<PlacedBuilding>();
            foreach (GameObject workerObject in workers)
            {
                if (workerObject == null) continue;
                WorkerAI ai = workerObject.GetComponent<WorkerAI>();
                if (ai == null) continue;
                if (ai.AssignedBuilding == null || !buildings.Contains(ai.AssignedBuilding) ||
                    assigned.Contains(ai.AssignedBuilding))
                {
                    ai.Assign(null, Vector3Int.zero);
                    continue;
                }
                ai.Assign(ai.AssignedBuilding, ai.AssignedSlot);
                assigned.Add(ai.AssignedBuilding);
            }

            foreach (PlacedBuilding building in buildings)
            {
                if (assigned.Contains(building)) continue;
                foreach (GameObject workerObject in workers)
                {
                    if (workerObject == null) continue;
                    WorkerAI ai = workerObject.GetComponent<WorkerAI>();
                    if (ai == null || ai == tutorialReservedWorker || ai.AssignedBuilding != null) continue;
                    ai.Assign(building, FindWorkerSlot(building, ai));
                    assigned.Add(building);
                    break;
                }
            }
        }

        /// Keeps the first available worker unassigned while the assignment tutorial is active.
        public WorkerAI ReserveFirstWorkerForTutorial()
        {
            if (tutorialReservedWorker != null && workers.Contains(tutorialReservedWorker.gameObject) &&
                !tutorialReservedWorker.IsOnBreak)
                return tutorialReservedWorker;

            tutorialReservedWorker = null;
            foreach (GameObject workerObject in workers)
            {
                WorkerAI worker = workerObject != null ? workerObject.GetComponent<WorkerAI>() : null;
                if (worker == null || worker.IsOnBreak) continue;
                tutorialReservedWorker = worker;
                ClearWorkerSelection();
                if (worker.AssignedBuilding != null)
                    worker.Assign(null, Vector3Int.zero);
                return worker;
            }
            return null;
        }

        /// Returns the reserved tutorial worker to normal automatic assignment if the step is skipped.
        public void ReleaseTutorialWorker(WorkerAI worker)
        {
            if (worker == null || tutorialReservedWorker != worker) return;
            tutorialReservedWorker = null;
            ClearWorkerSelection();
            if (IsReady && worker.AssignedBuilding == null)
                SyncWorkers();
        }

        public void SelectWorker(WorkerAI worker)
        {
            ClearWorkerSelection();
            if (worker == null) return;
            SelectedWorker = worker;
            worker.SetSelected(true);
        }

        public bool HasWorkerAtBuilding(PlacedBuilding building)
        {
            if (building == null) return false;
            WorkerBuildingOccupancy occupancy = building.GetComponent<WorkerBuildingOccupancy>();
            if (occupancy != null && occupancy.IsOccupied) return true;
            foreach (GameObject workerObject in workers)
            {
                if (workerObject == null) continue;
                WorkerAI worker = workerObject.GetComponent<WorkerAI>();
                if (worker != null && worker.AssignedBuilding == building)
                    return true;
            }
            return false;
        }

        /// The worker assigned to the building, null when it has none.
        public WorkerAI WorkerAt(PlacedBuilding building)
        {
            if (building == null) return null;
            foreach (GameObject workerObject in workers)
            {
                if (workerObject == null) continue;
                WorkerAI worker = workerObject.GetComponent<WorkerAI>();
                if (worker != null && worker.AssignedBuilding == building) return worker;
            }
            return null;
        }

        public int WorkerCount
        {
            get
            {
                int count = 0;
                foreach (GameObject workerObject in workers)
                    if (workerObject != null) count++;
                return count;
            }
        }

        /// A tap on a free building moves the currently selected worker there.
        public bool ReassignSelectedWorker(PlacedBuilding target) => MoveWorker(SelectedWorker, target);

        /// Moves the worker to a building without a worker. The worker appears next to it at once
        /// (no walk), so the building is staffed from this moment.
        public bool MoveWorker(WorkerAI worker, PlacedBuilding target)
        {
            if (worker == null || target == null || !buildings.Contains(target) || worker.IsOnBreak ||
                worker.AssignedBuilding == target || WorkerAt(target) != null)
                return false;

            Vector3Int slot = FindWorkerSlot(target, worker);
            if (!worker.Assign(target, slot))
                return false;
            worker.PlaceAt(slot);
            if (SelectedWorker == worker)
            {
                worker.SetSelected(false);
                SelectedWorker = null;
            }
            if (tutorialReservedWorker == worker)
                tutorialReservedWorker = null;
            Moved?.Invoke(target.Config != null && target.Config.ServedNeed != null ? target.Config.ServedNeed.Id : null);
            return true;
        }

        public void ClearWorkerSelection()
        {
            if (SelectedWorker != null)
                SelectedWorker.SetSelected(false);
            SelectedWorker = null;
        }

        public Vector3Int FindWorkerSlot(PlacedBuilding building, WorkerAI ignoreWorker)
        {
            if (building == null) return Vector3Int.zero;
            Vector3Int entrance = building.EntranceCell;
            Vector3Int[] offsets =
            {
                Vector3Int.up, Vector3Int.down, Vector3Int.right, Vector3Int.left,
                new Vector3Int(1, 1, 0), new Vector3Int(1, -1, 0),
                new Vector3Int(-1, 1, 0), new Vector3Int(-1, -1, 0)
            };

            foreach (Vector3Int offset in offsets)
            {
                Vector3Int candidate = entrance + offset;
                if (!IsFree(candidate) || candidate == entrance) continue;
                bool used = false;
                foreach (GameObject workerObject in workers)
                {
                    if (workerObject == null) continue;
                    WorkerAI other = workerObject.GetComponent<WorkerAI>();
                    if (other == null || other == ignoreWorker) continue;
                    if (other.AssignedSlot == candidate ||
                        WorldToCell(workerObject.transform.position) == candidate)
                    {
                        used = true;
                        break;
                    }
                }
                if (!used) return candidate;
            }
            return IsUsableEntrance(entrance) ? entrance : building.Cell;
        }

        public bool RemoveBuilding(PlacedBuilding building)
        {
            if (building == null || !buildings.Contains(building)) return false;
            var connected = ConnectedBuildings();
            Unregister(building);
            buildings.Remove(building);
            if (building.SiteId != null) bySite.Remove(building.SiteId);
            Destroy(building.gameObject);
            if (pathsReady) paths.Reconnect(Footprints(), connected);
            SyncWorkers();
            SaveGame();
            return true;
        }

        private void ClearWorld()
        {
            tutorialReservedWorker = null;
            foreach (var b in buildings)
            {
                if (b == null) continue;
                Unregister(b);
                Destroy(b.gameObject);
            }
            buildings.Clear();
            bySite.Clear();
            occupied.Clear();
            pathEditSnapshot = null;
            paths.Clear();
            pathsGenerated = false;

            foreach (var w in workers)
                if (w != null) Destroy(w);
            workers.Clear();
        }
    }
}
