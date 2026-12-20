using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Resort;

namespace ResortIsland.Tests
{
    public class IslandDecorPlannerTests
    {
        private const int Radius = 18;
        private const int Seed = 4242;

        private List<VegetationGround> ground;
        private HashSet<Vector3Int> land;
        private HashSet<Vector3Int> shallow;
        private HashSet<Vector3Int> paths;
        private HashSet<Vector3Int> lots;
        private Dock built;
        private HashSet<Vector3Int> dock;
        private Func<Vector3Int, bool> isWater;
        private Func<Vector3Int, bool> isLand;

        // A round island: a sand ring by the water, grass inside, a path cross, two lots and a dock at the bottom.
        [SetUp]
        public void SetUp()
        {
            ground = new List<VegetationGround>();
            land = new HashSet<Vector3Int>();
            shallow = new HashSet<Vector3Int>();
            for (int x = -Radius - 8; x <= Radius + 8; x++)
            for (int y = -Radius - 8; y <= Radius + 8; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                float distance = Mathf.Sqrt(x * x + y * y);
                int shore = Mathf.Max(0, Mathf.FloorToInt(Radius - distance) + 1);
                if (shore == 0)
                {
                    if (distance < Radius + 3) shallow.Add(cell);
                    ground.Add(new VegetationGround(cell, TerrainType.Water, 0));
                    continue;
                }
                land.Add(cell);
                ground.Add(new VegetationGround(cell, shore <= 2 ? TerrainType.Sand : TerrainType.Grass, shore));
            }
            isLand = land.Contains;
            isWater = cell => !land.Contains(cell);

            paths = new HashSet<Vector3Int>();
            for (int i = -12; i <= 12; i++)
            {
                paths.Add(new Vector3Int(i, 0, 0));
                paths.Add(new Vector3Int(0, i, 0));
            }

            lots = new HashSet<Vector3Int>();
            for (int x = 2; x < 5; x++)
            for (int y = 2; y < 5; y++)
                lots.Add(new Vector3Int(x, y, 0));

            built = new Dock(new Vector3Int(0, -Radius, 0), Vector3Int.down, Vector3Int.right);
            dock = IslandVegetation.DockCells(built);
        }

        [Test]
        public void Loungers_StandOnTheBeachAndFaceTheWater()
        {
            List<DecorSpot> loungers = IslandDecorPlanner.Loungers(ground, isWater, paths, lots, dock, Seed);

            Assert.Greater(loungers.Count, 8, "The beach should have loungers all around.");
            var sand = new Dictionary<Vector3Int, VegetationGround>();
            foreach (VegetationGround cell in ground)
                if (cell.Terrain == TerrainType.Sand) sand[cell.Cell] = cell;
            foreach (DecorSpot lounger in loungers)
            {
                Assert.AreEqual(DecorKind.Lounger, lounger.Kind);
                Assert.IsTrue(sand.TryGetValue(lounger.Cell, out VegetationGround g), lounger.Cell + " is not on the sand.");
                Assert.LessOrEqual(g.ShoreDistance, 2);
                Assert.IsFalse(paths.Contains(lounger.Cell) || lots.Contains(lounger.Cell));
                Assert.GreaterOrEqual(VegetationPlanner.Distance(lounger.Cell, dock), VegetationPlanner.DockGap);

                Vector3Int facing = IslandDecorPlanner.Facings[lounger.Variant];
                bool seesWater = false;
                for (int steps = 1; steps <= 3 && !seesWater; steps++)
                    seesWater = isWater(lounger.Cell + facing * steps);
                Assert.IsTrue(seesWater, "The lounger at " + lounger.Cell + " turns its back to the sea.");
            }
        }

        [Test]
        public void Loungers_KeepTheirSpacingAndAreDeterministic()
        {
            List<DecorSpot> first = IslandDecorPlanner.Loungers(ground, isWater, paths, lots, dock, Seed);
            List<DecorSpot> again = IslandDecorPlanner.Loungers(ground, isWater, paths, lots, dock, Seed);

            CollectionAssert.AreEqual(Cells(first), Cells(again));
            for (int i = 0; i < first.Count; i++)
            for (int j = i + 1; j < first.Count; j++)
                Assert.GreaterOrEqual((first[i].Position - first[j].Position).magnitude, IslandDecorPlanner.LoungerSpacing - 0.001f);
        }

        [Test]
        public void Rocks_LieInTheShallowsAwayFromTheDock()
        {
            var keepClear = new HashSet<Vector3Int> { new Vector3Int(-Radius - 1, 0, 0) };
            List<DecorSpot> rocks = IslandDecorPlanner.Rocks(shallow, dock, keepClear, Seed);

            Assert.IsNotEmpty(rocks);
            Assert.LessOrEqual(rocks.Count, IslandDecorPlanner.MostRocks);
            foreach (DecorSpot rock in rocks)
            {
                Assert.IsTrue(shallow.Contains(rock.Cell));
                Assert.IsFalse(keepClear.Contains(rock.Cell));
                foreach (Vector3Int cell in dock)
                    Assert.GreaterOrEqual(Mathf.Max(Mathf.Abs(cell.x - rock.Cell.x), Mathf.Abs(cell.y - rock.Cell.y)),
                        IslandDecorPlanner.RockDockGap, "A rock lies in the ferry's way at " + rock.Cell);
            }
        }

        [Test]
        public void Torches_StandBesideTheirPathCell()
        {
            List<DecorSpot> torches = IslandDecorPlanner.Torches(paths, isLand, lots, dock);

            Assert.Greater(torches.Count, 4);
            var cells = new HashSet<Vector3Int>();
            foreach (DecorSpot torch in torches)
            {
                Assert.IsTrue(paths.Contains(torch.Anchor), "A torch belongs to a path cell.");
                Assert.IsFalse(paths.Contains(torch.Cell), "A torch stands on the path at " + torch.Cell);
                Assert.IsFalse(lots.Contains(torch.Cell));
                Assert.AreEqual(1, Mathf.Abs(torch.Cell.x - torch.Anchor.x) + Mathf.Abs(torch.Cell.y - torch.Anchor.y));
                Assert.IsTrue(cells.Add(torch.Cell), "Two torches share " + torch.Cell);
            }
        }

        [Test]
        public void Helipad_LiesOnGrassClearOfPathsLotsAndTheBeach()
        {
            Assert.IsTrue(IslandDecorPlanner.TryHelipad(ground, paths, lots, dock, built.LandingCell, out Vector3Int origin));

            HashSet<Vector3Int> area = IslandDecorPlanner.HelipadArea(origin);
            Assert.AreEqual((IslandDecorPlanner.HelipadSize.x + 2) * (IslandDecorPlanner.HelipadSize.y + 2), area.Count);
            var grass = new Dictionary<Vector3Int, VegetationGround>();
            foreach (VegetationGround cell in ground)
                if (cell.Terrain == TerrainType.Grass) grass[cell.Cell] = cell;
            for (int y = 0; y < IslandDecorPlanner.HelipadSize.y; y++)
            for (int x = 0; x < IslandDecorPlanner.HelipadSize.x; x++)
            {
                Vector3Int cell = origin + new Vector3Int(x, y, 0);
                Assert.IsTrue(grass.TryGetValue(cell, out VegetationGround g), cell + " is not grass.");
                Assert.GreaterOrEqual(g.ShoreDistance, 3);
                Assert.GreaterOrEqual(VegetationPlanner.Distance(cell, paths), 2);
                Assert.GreaterOrEqual(VegetationPlanner.Distance(cell, lots), 3);
            }
        }

        [Test]
        public void Seaplane_MoorsOnOpenWaterOffThePier()
        {
            Assert.IsTrue(IslandDecorPlanner.TrySeaplane(built, isWater, out DecorSpot seaplane));

            Assert.AreEqual(DecorKind.Seaplane, seaplane.Kind);
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                Vector3Int cell = seaplane.Cell + new Vector3Int(x, y, 0);
                Assert.IsTrue(isWater(cell), "The seaplane touches land at " + cell);
                Assert.IsFalse(dock.Contains(cell), "The seaplane is in the pier's or the ferry's way at " + cell);
            }
        }

        [Test]
        public void Seaplane_NoneWhenThereIsNoOpenWater()
        {
            Assert.IsFalse(IslandDecorPlanner.TrySeaplane(built, cell => false, out _));
        }

        [Test]
        public void VegetationSet_HasEveryPieceOfDecor()
        {
            VegetationSet set = VegetationSet.LoadDefault();
            Assert.IsNotNull(set, "Resources/IslandVegetation is missing.");
            foreach (DecorKind kind in Enum.GetValues(typeof(DecorKind)))
                Assert.IsNotNull(set.DecorSprite(kind, 0), kind + " has no sprite.");
            Assert.IsNotNull(set.Helicopter, "The helipad has no helicopter.");
        }

        private static List<Vector3Int> Cells(List<DecorSpot> spots)
        {
            var cells = new List<Vector3Int>();
            foreach (DecorSpot spot in spots) cells.Add(spot.Cell);
            return cells;
        }
    }
}
