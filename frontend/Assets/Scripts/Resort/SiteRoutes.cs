using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Resort
{
    /// The predefined paths from the plaza (hub) to the entrance of every building site.
    ///
    /// The routes are planned once for the whole layout, in the layout's order: each site's route leads to
    /// the hub or to a route planned before it, so routes share trunks and form a tree. A site's path is
    /// always the same, whatever order the buildings are built in: laying it walks its branch all the way
    /// to the hub (shared trunk included).
    public sealed class SiteRoutes
    {
        // next cell towards the hub for every routed cell; hub cells have none
        private readonly Dictionary<Vector3Int, Vector3Int> next = new Dictionary<Vector3Int, Vector3Int>();
        private readonly Dictionary<string, Vector3Int> entrances = new Dictionary<string, Vector3Int>();
        private readonly HashSet<Vector3Int> hub;

        private SiteRoutes(HashSet<Vector3Int> hub)
        {
            this.hub = hub;
        }

        public int Count => entrances.Count;

        /// sites: (site id, entrance cell) in layout order. hub: cells the paths start from (plaza and the
        /// main path from the pier). isWalkable: land a path may lie on (not water, not a lot).
        /// Sites whose entrance cannot reach the hub get no route (TryGetRoute returns false).
        public static SiteRoutes Plan(IEnumerable<KeyValuePair<string, Vector3Int>> sites, IEnumerable<Vector3Int> hub,
            Func<Vector3Int, bool> isWalkable)
        {
            if (sites == null) throw new ArgumentNullException(nameof(sites));
            if (hub == null) throw new ArgumentNullException(nameof(hub));
            if (isWalkable == null) throw new ArgumentNullException(nameof(isWalkable));

            var routes = new SiteRoutes(new HashSet<Vector3Int>(hub));
            var tree = new HashSet<Vector3Int>(routes.hub);
            var route = new List<Vector3Int>();

            foreach (var site in sites)
            {
                if (string.IsNullOrEmpty(site.Key) || routes.entrances.ContainsKey(site.Key)) continue;
                Vector3Int entrance = site.Value;

                bool Passable(Vector3Int cell) => tree.Contains(cell) || isWalkable(cell);
                if (!PathFinder.TryFind(new[] { entrance }, Passable, tree.Contains, route, tree.Contains))
                {
                    Debug.LogWarning("Chodník: k stavenisku " + site.Key + " nevedie cesta od námestia.");
                    continue;
                }

                for (int i = 0; i < route.Count - 1; i++)
                    if (!tree.Contains(route[i]) && !routes.next.ContainsKey(route[i]))
                        routes.next[route[i]] = route[i + 1];
                foreach (Vector3Int cell in route) tree.Add(cell);
                routes.entrances[site.Key] = entrance;
            }
            return routes;
        }

        /// Cells of the site's path from its entrance (first) towards the hub, the hub itself left out.
        /// When the entrance lies on the hub, the result is just the entrance.
        public bool TryGetRoute(string siteId, List<Vector3Int> result)
        {
            result.Clear();
            if (siteId == null || !entrances.TryGetValue(siteId, out Vector3Int cell)) return false;

            result.Add(cell);
            var seen = new HashSet<Vector3Int> { cell };
            while (next.TryGetValue(cell, out Vector3Int step) && !hub.Contains(step) && seen.Add(step))
            {
                result.Add(step);
                cell = step;
            }
            return true;
        }

        /// Every cell some planned route uses (the hub left out).
        public IEnumerable<Vector3Int> AllCells() => next.Keys;
    }
}
