using System;
using System.Collections.Generic;
using ResortIsland.Resort;
using UnityEngine;

namespace ResortIsland.Characters
{
    public static class GuestPaths
    {
        public const int OffPathCost = 60;
        public const int OnPathCost = 10;
        public const int TurnCost = 2;

        public static bool TryRoute(Vector3Int from, Vector3Int goal, Func<Vector3Int, bool> onPath,
            Func<Vector3Int, bool> isFree, List<Vector3Int> route)
        {
            if (onPath == null) throw new ArgumentNullException(nameof(onPath));
            if (isFree == null) throw new ArgumentNullException(nameof(isFree));
            if (route == null) throw new ArgumentNullException(nameof(route));

            bool PathOnly(Vector3Int cell) => cell == from || cell == goal || onPath(cell);
            if (PathFinder.TryFind(new[] { from }, PathOnly, cell => cell == goal, route,
                    onPath, OnPathCost, OnPathCost, TurnCost))
                return true;

            bool Anywhere(Vector3Int cell) => PathOnly(cell) || isFree(cell);
            return PathFinder.TryFind(new[] { from }, Anywhere, cell => cell == goal, route,
                onPath, OffPathCost, OnPathCost, TurnCost);
        }

        public static List<Vector3Int> StrollTargets(Vector3Int from, Func<Vector3Int, bool> onPath, int maxSteps,
            Func<Vector3Int, bool> avoid)
        {
            if (avoid == null) throw new ArgumentNullException(nameof(avoid));

            List<Vector3Int> cells = Reachable(from, onPath, maxSteps);
            cells.RemoveAll(cell => cell == from || avoid(cell));
            return cells;
        }

        public static List<Vector3Int> Reachable(Vector3Int from, Func<Vector3Int, bool> onPath, int maxSteps)
        {
            if (onPath == null) throw new ArgumentNullException(nameof(onPath));

            var result = new List<Vector3Int> { from };
            var steps = new Dictionary<Vector3Int, int> { { from, 0 } };
            for (int i = 0; i < result.Count; i++)
            {
                Vector3Int cell = result[i];
                int step = steps[cell];
                if (step >= maxSteps) continue;
                foreach (Vector3Int direction in PathFinder.Directions)
                {
                    Vector3Int next = cell + direction;
                    if (steps.ContainsKey(next) || !onPath(next)) continue;
                    steps[next] = step + 1;
                    result.Add(next);
                }
            }
            return result;
        }
    }
}
