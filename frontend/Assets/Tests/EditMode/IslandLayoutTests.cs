using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using ResortIsland.Config;
using ResortIsland.Resort;

namespace ResortIsland.Tests
{
    public class IslandLayoutTests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
                if (go != null) Object.DestroyImmediate(go);
            created.Clear();
        }

        private static IslandLayout Layout
        {
            get
            {
                IslandLayout layout = IslandLayout.LoadDefault();
                Assert.IsNotNull(layout, "Resources/IslandLayout is missing.");
                return layout;
            }
        }

        // An island as the scene makes it (48 × 48, seed 1337); radius < 0 keeps the default shape.
        private IslandGenerator GenerateIsland(float radius = -1f)
        {
            var gridObject = new GameObject("Test Grid", typeof(Grid));
            gridObject.GetComponent<Grid>().cellLayout = GridLayout.CellLayout.Isometric;
            gridObject.GetComponent<Grid>().cellSize = new Vector3(1f, 0.5f, 1f);
            created.Add(gridObject);

            var islandObject = new GameObject("Test Island");
            islandObject.SetActive(false);
            created.Add(islandObject);
            IslandGenerator island = islandObject.AddComponent<IslandGenerator>();
            var serialized = new SerializedObject(island);
            serialized.FindProperty("grid").objectReferenceValue = gridObject.GetComponent<Grid>();
            serialized.FindProperty("generateOnStart").boolValue = false;
            if (radius > 0f) serialized.FindProperty("islandRadius").floatValue = radius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            // the test island has no terrain sprites; only its tiles matter here
            LogAssert.ignoreFailingMessages = true;
            island.Generate();
            return island;
        }

        private static bool IsBuildable(IslandGenerator island, Vector3Int cell)
            => island.TryGetTile(cell, out TileData tile) && tile.isBuildable;

        [Test]
        public void DefaultLayout_IsValid()
        {
            CollectionAssert.IsEmpty(Layout.Validate());
        }

        [Test]
        public void DefaultLayout_StartsWithThreeBuildings_OneForEveryStartingNeed()
        {
            List<BuildingSite> starting = Layout.Sites.Where(site => Layout.ZoneOf(site).IsStarting).ToList();

            Assert.AreEqual(3, starting.Count);
            CollectionAssert.AreEquivalent(new[] { "rooms", "food", "drinks" },
                starting.Select(site => site.Building.ServedNeed.Id));
        }

        [Test]
        public void DefaultLayout_HasMoreUnlockableZonesThanThePrototypeMinimum()
        {
            List<IslandZone> unlockable = Layout.Zones.Where(zone => !zone.IsStarting).ToList();

            Assert.GreaterOrEqual(unlockable.Count, 3);
            CollectionAssert.IsSubsetOf(new[] { "pool", "bungalows" }, unlockable.Select(zone => zone.UnlockId));
            foreach (IslandZone zone in unlockable)
            {
                Assert.IsTrue(Layout.SitesIn(zone.Id).Any(), zone.Id + " has no building site.");
                Assert.Greater(zone.AfterWave, 0, zone.Id + " needs a wave gate.");
                Assert.Greater(zone.Cost, 0, zone.Id + " needs a price.");
            }
        }

        [Test]
        public void Sites_StandOnBuildableLand_AndTheirEntrancesAreNotInTheWater()
        {
            IslandGenerator island = GenerateIsland();

            foreach (BuildingSite site in Layout.Sites)
            {
                foreach (Vector3Int cell in site.Cells())
                    Assert.IsTrue(IsBuildable(island, cell), site.Id + ": " + cell + " is not buildable land.");
                Assert.IsTrue(IsBuildable(island, site.Entrance), site.Id + ": the entrance " + site.Entrance + " is not on land.");
            }
        }

        [Test]
        public void Sites_StayOnLand_EvenOnAMuchSmallerIsland()
        {
            IslandGenerator island = GenerateIsland(0.2f);

            foreach (BuildingSite site in Layout.Sites)
            {
                foreach (Vector3Int cell in site.Cells())
                    Assert.IsTrue(IsBuildable(island, cell), site.Id + ": " + cell + " is in the water.");
                Assert.IsTrue(IsBuildable(island, site.Entrance), site.Id + ": the entrance is in the water.");
            }
            foreach (Vector3Int cell in Layout.PlazaCells())
                Assert.IsTrue(IsBuildable(island, cell), "The plaza " + cell + " is in the water.");
        }

        [Test]
        public void EverySite_HasAPathFromThePlaza()
        {
            IslandGenerator island = GenerateIsland();
            HashSet<Vector3Int> lots = Layout.LotCells();
            var entrances = Layout.Sites.Select(site => new KeyValuePair<string, Vector3Int>(site.Id, site.Entrance));

            SiteRoutes routes = SiteRoutes.Plan(entrances, Layout.PlazaCells(),
                cell => !lots.Contains(cell) && IsBuildable(island, cell));

            var route = new List<Vector3Int>();
            foreach (BuildingSite site in Layout.Sites)
            {
                Assert.IsTrue(routes.TryGetRoute(site.Id, route), site.Id + " cannot be reached from the plaza.");
                Assert.IsFalse(route.Any(lots.Contains), site.Id + ": its path crosses a building lot.");
            }
        }

        [Test]
        public void Validate_FindsOverlappingSitesAndBlockedEntrances()
        {
            BuildingConfig pool = Layout.FindSite("pool_terrace").Building;
            var layout = ScriptableObject.CreateInstance<IslandLayout>();
            layout.Configure(Vector3Int.zero, 1,
                new[] { new IslandZone("z", "Zone", null, 0, 0) },
                new[]
                {
                    new BuildingSite("a", "z", pool, new Vector3Int(5, 5, 0), 0),
                    new BuildingSite("b", "z", pool, new Vector3Int(6, 6, 0), 0),
                    // its R0 entrance (-1, 1) lies in site a
                    new BuildingSite("c", "z", pool, new Vector3Int(8, 5, 0), 0)
                });

            List<string> errors = layout.Validate();
            Object.DestroyImmediate(layout);

            Assert.IsTrue(errors.Any(e => e.Contains("overlap")), string.Join("\n", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("entrance of c")), string.Join("\n", errors));
        }

        [Test]
        public void ZoneTerms_TakeTheUnlocksConfig_AndFallBackToTheLayout()
        {
            var configs = new GameConfigs
            {
                Unlocks = new UnlocksConfig
                {
                    Unlocks = new List<UnlockConfig> { new UnlockConfig { Id = "pool", AfterWave = 4, Cost = 999 } }
                }
            };
            IslandZone pool = new IslandZone("pool_terrace", "Pool Terrace", "pool", 3, 1200);
            IslandZone extra = new IslandZone("lagoon_pool", "Lagoon Pool", "lagoon_pool", 7, 3000);
            IslandZone start = new IslandZone("lobby", "Lobby", "", 5, 50);

            Assert.AreEqual(4, ZoneTerms.AfterWave(pool, configs));
            Assert.AreEqual(999, ZoneTerms.Cost(pool, configs));
            Assert.AreEqual(7, ZoneTerms.AfterWave(extra, configs));
            Assert.AreEqual(3000, ZoneTerms.Cost(extra, null));
            Assert.AreEqual(0, ZoneTerms.AfterWave(start, configs));
            Assert.AreEqual(0, ZoneTerms.Cost(start, configs));
        }

        [Test]
        public void ResortSave_KeepsTheSiteOfEveryBuilding()
        {
            var save = new ResortSave { siteLayoutVersion = 1 };
            save.buildings.Add(new BuildingSave { buildingId = "pool", siteId = "pool_terrace", cellX = -9, cellY = -3, rotation = 2 });

            ResortSave loaded = JsonUtility.FromJson<ResortSave>(JsonUtility.ToJson(save));

            Assert.AreEqual(1, loaded.siteLayoutVersion);
            Assert.AreEqual("pool_terrace", loaded.buildings[0].siteId);
        }

        [Test]
        public void OldResortSave_LoadsWithoutSites()
        {
            ResortSave loaded = JsonUtility.FromJson<ResortSave>(
                "{\"buildings\":[{\"buildingId\":\"reception\",\"cellX\":3,\"cellY\":4}],\"buildingVersion\":1}");

            Assert.AreEqual(0, loaded.siteLayoutVersion, "A save from before the sites has to be moved onto the sites.");
            Assert.IsTrue(string.IsNullOrEmpty(loaded.buildings[0].siteId));
        }
    }
}
