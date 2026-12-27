using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Resort;

namespace ResortIsland.Tests
{
    public class VegetationPlannerTests
    {
        private const int Radius = 18;
        private const int Seed = 4242;

        private List<VegetationGround> ground;
        private HashSet<Vector3Int> water;
        private HashSet<Vector3Int> paths;
        private HashSet<Vector3Int> lots;
        private HashSet<Vector3Int> dock;

        // A round island: water outside, a sand ring, grass inside; a path cross from the plaza, two lots
        // beside it and a dock at the bottom.
        [SetUp]
        public void SetUp()
        {
            ground = new List<VegetationGround>();
            water = new HashSet<Vector3Int>();
            for (int x = -Radius - 3; x <= Radius + 3; x++)
            for (int y = -Radius - 3; y <= Radius + 3; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                float distance = Mathf.Sqrt(x * x + y * y);
                int shore = Mathf.Max(0, Mathf.FloorToInt(Radius - distance) + 1);
                if (shore == 0)
                {
                    water.Add(cell);
                    // water is passed in too: the planner must skip it
                    ground.Add(new VegetationGround(cell, TerrainType.Water, 0));
                    continue;
                }
                ground.Add(new VegetationGround(cell, shore <= 2 ? TerrainType.Sand : TerrainType.Grass, shore));
            }

            paths = new HashSet<Vector3Int>();
            for (int i = -12; i <= 12; i++)
            {
                paths.Add(new Vector3Int(i, 0, 0));
                paths.Add(new Vector3Int(0, i, 0));
            }

            lots = new HashSet<Vector3Int>();
            AddArea(lots, new Vector3Int(2, 2, 0), 3, 3);
            AddArea(lots, new Vector3Int(-6, -4, 0), 2, 2);

            dock = new HashSet<Vector3Int>();
            AddArea(dock, new Vector3Int(0, -Radius, 0), 1, 1);
            AddArea(dock, new Vector3Int(0, -Radius - 4, 0), 1, 4);
        }

        private static void AddArea(HashSet<Vector3Int> cells, Vector3Int origin, int width, int height)
        {
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                cells.Add(origin + new Vector3Int(x, y, 0));
        }

        private List<VegetationSpot> Plan(int seed = Seed) => VegetationPlanner.Plan(ground, paths, lots, dock, seed);

        [Test]
        public void Plan_PlantsGrovesOfPalmsTreesAndBushes()
        {
            List<VegetationSpot> spots = Plan();

            Assert.Greater(spots.Count, 40, "The island should not stay bare.");
            Assert.IsTrue(spots.Any(s => s.Kind == VegetationKind.Palm), "No palms.");
            Assert.IsTrue(spots.Any(s => s.Kind == VegetationKind.Tree), "No broadleaf trees.");
            Assert.IsTrue(spots.Any(s => s.Kind == VegetationKind.Bush), "No bushes.");
        }

        [Test]
        public void Plan_NothingGrowsOnWaterPathsLotsOrTheDock()
        {
            foreach (VegetationSpot spot in Plan())
            {
                Assert.IsFalse(water.Contains(spot.Cell), "Plant on water at " + spot.Cell);
                Assert.IsFalse(paths.Contains(spot.Cell), "Plant on a path at " + spot.Cell);
                Assert.IsFalse(lots.Contains(spot.Cell), "Plant on a lot at " + spot.Cell);
                Assert.IsFalse(dock.Contains(spot.Cell), "Plant on the dock at " + spot.Cell);
            }
        }

        [Test]
        public void Plan_KeepsTheGapsToPathsLotsAndDock()
        {
            foreach (VegetationSpot spot in Plan())
            {
                Assert.GreaterOrEqual(VegetationPlanner.Distance(spot.Cell, paths), VegetationPlanner.PathGap(spot.Kind),
                    spot.Kind + " too close to a path at " + spot.Cell);
                Assert.GreaterOrEqual(VegetationPlanner.Distance(spot.Cell, lots), VegetationPlanner.LotGap,
                    spot.Kind + " too close to a lot at " + spot.Cell);
                Assert.GreaterOrEqual(VegetationPlanner.Distance(spot.Cell, dock), VegetationPlanner.DockGap,
                    spot.Kind + " too close to the dock at " + spot.Cell);
            }
        }

        [Test]
        public void Plan_TreesDoNotStandNextToAPathButBushesMay()
        {
            Assert.AreEqual(2, VegetationPlanner.PathGap(VegetationKind.Palm));
            Assert.AreEqual(2, VegetationPlanner.PathGap(VegetationKind.Tree));
            Assert.AreEqual(1, VegetationPlanner.PathGap(VegetationKind.Bush));
            Assert.IsFalse(VegetationPlanner.Allows(VegetationKind.Palm, 1, 4, 4));
            Assert.IsTrue(VegetationPlanner.Allows(VegetationKind.Bush, 1, 4, 4));
            Assert.IsFalse(VegetationPlanner.Allows(VegetationKind.Bush, 0, 4, 4));
        }

        [Test]
        public void Plan_NoTreeStandsInFrontOfABuildingLot()
        {
            foreach (VegetationSpot spot in Plan())
                Assert.IsFalse(VegetationPlanner.HidesLot(spot.Cell, spot.Kind, lots),
                    spot.Kind + " at " + spot.Cell + " would cover a building.");
        }

        [Test]
        public void HidesLot_OnlyForTreesBelowTheLotOnScreen()
        {
            var lot = new HashSet<Vector3Int> { Vector3Int.zero };

            // in front (lower on screen): x + y smaller
            Assert.IsTrue(VegetationPlanner.HidesLot(new Vector3Int(-2, -2, 0), VegetationKind.Tree, lot));
            Assert.IsTrue(VegetationPlanner.HidesLot(new Vector3Int(-3, -3, 0), VegetationKind.Palm, lot));
            Assert.IsFalse(VegetationPlanner.HidesLot(new Vector3Int(-3, -3, 0), VegetationKind.Tree, lot), "A broadleaf tree is lower than a palm.");
            // behind the lot, or far to the side
            Assert.IsFalse(VegetationPlanner.HidesLot(new Vector3Int(2, 2, 0), VegetationKind.Palm, lot));
            Assert.IsFalse(VegetationPlanner.HidesLot(new Vector3Int(3, -3, 0), VegetationKind.Palm, lot));
        }

        [Test]
        public void Plan_IsDeterministic()
        {
            List<VegetationSpot> first = Plan();
            List<VegetationSpot> second = Plan();

            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].Cell, second[i].Cell);
                Assert.AreEqual(first[i].Kind, second[i].Kind);
                Assert.AreEqual(first[i].Variant, second[i].Variant);
                Assert.AreEqual(first[i].Offset, second[i].Offset);
                Assert.AreEqual(first[i].Scale, second[i].Scale);
            }
        }

        [Test]
        public void Plan_DoesNotDependOnTheOrderOfTheGround()
        {
            List<VegetationSpot> forward = Plan();
            ground.Reverse();
            List<VegetationSpot> reversed = Plan();

            CollectionAssert.AreEquivalent(forward.Select(s => s.Cell).ToList(), reversed.Select(s => s.Cell).ToList());
        }

        [Test]
        public void Plan_AnotherSeedGrowsAnotherIsland()
        {
            var first = new HashSet<Vector3Int>(Plan(1).Select(s => s.Cell));
            var second = new HashSet<Vector3Int>(Plan(2).Select(s => s.Cell));

            Assert.IsFalse(first.SetEquals(second));
        }

        [Test]
        public void Plan_TreesAreNotCrammedTogether()
        {
            List<VegetationSpot> trees = Plan().Where(s => s.Kind != VegetationKind.Bush).ToList();
            for (int i = 0; i < trees.Count; i++)
            for (int j = i + 1; j < trees.Count; j++)
                Assert.GreaterOrEqual((trees[i].Position - trees[j].Position).magnitude, 1.04f,
                    "Trees at " + trees[i].Cell + " and " + trees[j].Cell + " overlap.");
        }

        [Test]
        public void Plan_KeepsOffEveryLotOfTheRealLayout_LockedZonesIncluded()
        {
            IslandLayout layout = IslandLayout.LoadDefault();
            Assert.IsNotNull(layout, "Resources/IslandLayout is missing.");
            HashSet<Vector3Int> layoutLots = layout.LotCells();
            var land = new List<VegetationGround>();
            for (int x = -24; x < 24; x++)
            for (int y = -24; y < 24; y++)
                land.Add(new VegetationGround(new Vector3Int(x, y, 0), TerrainType.Grass, 10));

            List<VegetationSpot> spots = VegetationPlanner.Plan(land, new HashSet<Vector3Int>(layout.PlazaCells()),
                layoutLots, new HashSet<Vector3Int>(), Seed);

            Assert.IsNotEmpty(spots);
            foreach (VegetationSpot spot in spots)
                Assert.GreaterOrEqual(VegetationPlanner.Distance(spot.Cell, layoutLots), VegetationPlanner.LotGap,
                    "Plant at " + spot.Cell + " is on or next to a building site.");
        }

        [Test]
        public void DockCells_CoverTheLandingThePierAndTheFerry()
        {
            var built = new Dock(new Vector3Int(3, -10, 0), Vector3Int.down, Vector3Int.right);
            HashSet<Vector3Int> cells = IslandVegetation.DockCells(built);

            Assert.IsTrue(cells.Contains(built.LandingCell));
            Assert.IsTrue(cells.Contains(built.LandingCell + Vector3Int.down * Dock.PierLength));
            Assert.IsTrue(cells.Contains(built.LandingCell + Vector3Int.down + Vector3Int.right * Dock.FerryWidth));
        }

        [Test]
        public void VegetationSet_EveryLookHasATreeAndItsShadow()
        {
            VegetationSet set = VegetationSet.LoadDefault();
            Assert.IsNotNull(set, "Resources/IslandVegetation is missing.");
            foreach (VegetationKind kind in new[] { VegetationKind.Palm, VegetationKind.Tree, VegetationKind.Bush })
            {
                Assert.Greater(set.Count(kind), 0, kind + " has no looks.");
                for (int i = 0; i < set.Count(kind); i++)
                {
                    Assert.IsTrue(set.TryGetLook(kind, i, out VegetationSet.Look look), kind + " look " + i + " has no tree.");
                    Assert.IsNotNull(look.shadow, kind + " look " + i + " has no shadow.");
                    Assert.AreEqual(look.tree.pivot, look.shadow.pivot, kind + " look " + i + ": shadow is not aligned.");
                }
            }
        }

        [Test]
        public void ShadowSortingLayer_LiesBetweenTheGroundAndTheBuildings()
        {
            int Value(string layer) => SortingLayer.GetLayerValueFromName(layer);
            Assert.IsTrue(SortingLayer.layers.Any(l => l.name == IslandVegetation.ShadowSortingLayer), "No Shadows sorting layer.");
            Assert.Greater(Value(IslandVegetation.ShadowSortingLayer), Value("Ground"));
            Assert.Less(Value(IslandVegetation.ShadowSortingLayer), Value(ResortSorting.LayerName));
        }
    }
}
