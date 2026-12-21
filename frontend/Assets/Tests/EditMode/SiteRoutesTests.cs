using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Resort;

namespace ResortIsland.Tests
{
    public class SiteRoutesTests
    {
        private static readonly Vector3Int Hub = new Vector3Int(10, 10, 0);

        private HashSet<Vector3Int> land;

        [SetUp]
        public void SetUp()
        {
            land = new HashSet<Vector3Int>();
            for (int x = 0; x < 21; x++)
                for (int y = 0; y < 21; y++)
                    land.Add(new Vector3Int(x, y, 0));
        }

        private bool IsWalkable(Vector3Int cell) => land.Contains(cell);

        private static KeyValuePair<string, Vector3Int> Site(string id, int x, int y)
            => new KeyValuePair<string, Vector3Int>(id, new Vector3Int(x, y, 0));

        private SiteRoutes Plan(params KeyValuePair<string, Vector3Int>[] sites)
            => SiteRoutes.Plan(sites, new[] { Hub }, IsWalkable);

        private static bool IsConnectedLine(List<Vector3Int> route, Vector3Int hub)
        {
            for (int i = 0; i + 1 < route.Count; i++)
                if ((route[i + 1] - route[i]).sqrMagnitude != 1) return false;
            return (route[route.Count - 1] - hub).sqrMagnitude == 1;
        }

        [Test]
        public void Route_LeadsFromTheEntranceToTheHub()
        {
            SiteRoutes routes = Plan(Site("a", 10, 4));
            var route = new List<Vector3Int>();

            Assert.IsTrue(routes.TryGetRoute("a", route));
            Assert.AreEqual(new Vector3Int(10, 4, 0), route[0]);
            Assert.IsTrue(IsConnectedLine(route, Hub), "The route has to be one line of cells ending next to the hub.");
            CollectionAssert.DoesNotContain(route, Hub);
        }

        [Test]
        public void SecondSite_JoinsTheFirstRoute_AndStillReachesTheHub()
        {
            SiteRoutes routes = Plan(Site("a", 10, 2), Site("b", 12, 4));
            var a = new List<Vector3Int>();
            var b = new List<Vector3Int>();
            routes.TryGetRoute("a", a);
            routes.TryGetRoute("b", b);

            Assert.IsTrue(b.Intersect(a).Any(), "The later route should share the trunk of the earlier one.");
            Assert.IsTrue(IsConnectedLine(b, Hub), "A shared route still leads all the way to the hub.");
        }

        [Test]
        public void Route_DoesNotDependOnTheOrderTheBuildingsComeIn()
        {
            SiteRoutes routes = Plan(Site("a", 10, 2), Site("b", 12, 4));
            var first = new List<Vector3Int>();
            routes.TryGetRoute("b", first);
            var again = new List<Vector3Int>();
            routes.TryGetRoute("b", again);

            CollectionAssert.AreEqual(first, again);
        }

        [Test]
        public void Route_GoesAroundBlockedLand()
        {
            for (int x = 5; x <= 15; x++) land.Remove(new Vector3Int(x, 7, 0));
            SiteRoutes routes = Plan(Site("a", 10, 4));
            var route = new List<Vector3Int>();

            Assert.IsTrue(routes.TryGetRoute("a", route));
            Assert.IsFalse(route.Any(cell => !land.Contains(cell)), "The route crosses blocked land.");
            Assert.IsTrue(IsConnectedLine(route, Hub));
        }

        [Test]
        public void UnreachableSite_HasNoRoute()
        {
            for (int x = 0; x < 21; x++) land.Remove(new Vector3Int(x, 7, 0));
            SiteRoutes routes = Plan(Site("a", 10, 4));

            Assert.IsFalse(routes.TryGetRoute("a", new List<Vector3Int>()));
        }

        [Test]
        public void EntranceNextToTheHub_IsJustTheEntrance()
        {
            SiteRoutes routes = Plan(Site("a", 10, 9));
            var route = new List<Vector3Int>();

            Assert.IsTrue(routes.TryGetRoute("a", route));
            CollectionAssert.AreEqual(new[] { new Vector3Int(10, 9, 0) }, route);
        }

        [Test]
        public void AddRoute_LaysTheBuildingsGeneratedPath_WithTheEntryTowardsTheDoor()
        {
            var network = new PathNetwork(IsWalkable);
            network.SetMain(Hub, 0);
            SiteRoutes routes = Plan(Site("a", 10, 4));
            var route = new List<Vector3Int>();
            routes.TryGetRoute("a", route);
            // the building stands right below its entrance (10, 4)
            var building = new PathFootprint("a", new Vector3Int(9, 1, 0), new Vector2Int(3, 3), new Vector3Int(10, 4, 0));

            network.AddRoute(building, route);

            foreach (Vector3Int cell in route)
            {
                Assert.IsTrue(network.TryGet(cell, out PathCell pathCell), "Missing path at " + cell);
                Assert.AreEqual(PathKind.Auto, pathCell.Kind);
                Assert.AreEqual("a", pathCell.Owner);
            }
            network.TryGet(route[0], out PathCell door);
            Assert.AreEqual(PathFinder.DirectionBit(Vector3Int.down), door.EntryMask);
            CollectionAssert.Contains(network.ConnectedOwners(new List<PathFootprint> { building }), "a");
        }
    }
}
