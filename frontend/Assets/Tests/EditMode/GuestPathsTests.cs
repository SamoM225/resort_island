using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortIsland.Characters;
using UnityEngine;

namespace ResortIsland.Tests
{
    public class GuestPathsTests
    {
        private static readonly HashSet<Vector3Int> UPath = new HashSet<Vector3Int>
        {
            new Vector3Int(0, 0, 0),
            new Vector3Int(0, 1, 0),
            new Vector3Int(0, 2, 0),
            new Vector3Int(1, 2, 0),
            new Vector3Int(2, 2, 0),
            new Vector3Int(2, 1, 0),
            new Vector3Int(2, 0, 0)
        };

        [Test]
        public void RouteKeepsToThePathEvenWhenGrassIsShorter()
        {
            var route = new List<Vector3Int>();

            Assert.IsTrue(GuestPaths.TryRoute(new Vector3Int(0, 0, 0), new Vector3Int(2, 0, 0),
                UPath.Contains, _ => true, route));

            Assert.AreEqual(7, route.Count);
            Assert.IsTrue(route.All(UPath.Contains));
        }

        [Test]
        public void RouteMayEndOnTheGoalNextToThePath()
        {
            var route = new List<Vector3Int>();
            var entrance = new Vector3Int(3, 2, 0);

            Assert.IsTrue(GuestPaths.TryRoute(new Vector3Int(0, 0, 0), entrance, UPath.Contains, _ => true, route));

            Assert.AreEqual(entrance, route.Last());
            Assert.IsTrue(route.Take(route.Count - 1).All(UPath.Contains));
        }

        [Test]
        public void RouteCrossesGrassOnlyWhenNoPathLeadsThere()
        {
            var route = new List<Vector3Int>();
            var goal = new Vector3Int(5, 0, 0);

            Assert.IsTrue(GuestPaths.TryRoute(new Vector3Int(0, 0, 0), goal, UPath.Contains, _ => true, route));

            Assert.AreEqual(goal, route.Last());
            Assert.IsTrue(route.Any(cell => !UPath.Contains(cell)));
        }

        [Test]
        public void RouteFailsWhenNeitherPathNorFreeCellsLeadThere()
        {
            var route = new List<Vector3Int>();

            Assert.IsFalse(GuestPaths.TryRoute(new Vector3Int(0, 0, 0), new Vector3Int(5, 0, 0),
                UPath.Contains, _ => false, route));
        }

        [Test]
        public void ReachableListsOnlyPathCellsWithinTheStepLimit()
        {
            List<Vector3Int> cells = GuestPaths.Reachable(new Vector3Int(0, 0, 0), UPath.Contains, 3);

            CollectionAssert.AreEquivalent(new[]
            {
                new Vector3Int(0, 0, 0),
                new Vector3Int(0, 1, 0),
                new Vector3Int(0, 2, 0),
                new Vector3Int(1, 2, 0)
            }, cells);
        }

        [Test]
        public void ReachableStartsFromAStartOffThePath()
        {
            List<Vector3Int> cells = GuestPaths.Reachable(new Vector3Int(-1, 0, 0), UPath.Contains, 1);

            CollectionAssert.AreEquivalent(new[] { new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 0) }, cells);
        }

        [Test]
        public void StrollTargetsSkipTheCurrentCellAndAvoidedCells()
        {
            var queue = new HashSet<Vector3Int> { new Vector3Int(2, 1, 0), new Vector3Int(2, 0, 0) };

            List<Vector3Int> targets = GuestPaths.StrollTargets(new Vector3Int(0, 0, 0), UPath.Contains, 60, queue.Contains);

            CollectionAssert.AreEquivalent(new[]
            {
                new Vector3Int(0, 1, 0),
                new Vector3Int(0, 2, 0),
                new Vector3Int(1, 2, 0),
                new Vector3Int(2, 2, 0)
            }, targets);
        }

        [Test]
        public void StrollTargetsAreEmptyWhenEveryPathCellIsAvoided()
        {
            CollectionAssert.IsEmpty(GuestPaths.StrollTargets(new Vector3Int(0, 0, 0), UPath.Contains, 60, _ => true));
        }

        [Test]
        public void NullArgumentsThrow()
        {
            var route = new List<Vector3Int>();

            Assert.Throws<ArgumentNullException>(() => GuestPaths.TryRoute(Vector3Int.zero, Vector3Int.one, null, _ => true, route));
            Assert.Throws<ArgumentNullException>(() => GuestPaths.TryRoute(Vector3Int.zero, Vector3Int.one, _ => true, null, route));
            Assert.Throws<ArgumentNullException>(() => GuestPaths.TryRoute(Vector3Int.zero, Vector3Int.one, _ => true, _ => true, null));
            Assert.Throws<ArgumentNullException>(() => GuestPaths.Reachable(Vector3Int.zero, null, 1));
            Assert.Throws<ArgumentNullException>(() => GuestPaths.StrollTargets(Vector3Int.zero, _ => true, 1, null));
        }
    }
}
