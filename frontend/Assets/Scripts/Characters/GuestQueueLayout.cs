using System;
using System.Collections.Generic;
using ResortIsland.Resort;
using UnityEngine;

namespace ResortIsland.Characters
{
    /// Maps each current ticket spot to a stable, distinct cell extending out from the building entrance.
    public sealed class GuestQueueLayout
    {
        private const int DenseTail = 3;

        private readonly List<Vector3Int> cells = new List<Vector3Int>();
        private readonly HashSet<Vector3Int> used = new HashSet<Vector3Int>();
        private readonly Func<Vector3Int, bool> canStand;
        private Vector3Int outward;

        public GuestQueueLayout(IReadOnlyList<Vector3Int> approachRoute, Func<Vector3Int, bool> canStand, Vector3Int outwardFallback)
        {
            if (approachRoute == null)
                throw new ArgumentNullException(nameof(approachRoute));
            this.canStand = canStand ?? throw new ArgumentNullException(nameof(canStand));

            for (int i = approachRoute.Count - 1; i >= 0; i--)
                Add(approachRoute[i]);

            outward = cells.Count > 1 ? Direction(cells[1] - cells[0]) : Direction(outwardFallback);
            if (outward == Vector3Int.zero)
                outward = Vector3Int.left;
        }

        public bool TryGetCell(int spot, out Vector3Int cell)
        {
            cell = default;
            if (spot < 0 || cells.Count == 0)
                return false;

            while (cells.Count <= spot)
                if (!TryAddNext())
                {
                    int tail = Math.Min(cells.Count, DenseTail);
                    cell = cells[cells.Count - 1 - (spot - cells.Count) % tail];
                    return true;
                }

            cell = cells[spot];
            return true;
        }

        public IEnumerable<Vector3Int> Cells(int count)
        {
            for (int spot = 0; spot < count; spot++)
                if (TryGetCell(spot, out Vector3Int cell))
                    yield return cell;
        }

        private bool TryAddNext()
        {
            Vector3Int last = cells[cells.Count - 1];
            foreach (Vector3Int direction in DirectionsFrom(outward))
            {
                Vector3Int candidate = last + direction;
                if (used.Contains(candidate) || !canStand(candidate))
                    continue;

                Add(candidate);
                outward = direction;
                return true;
            }
            return false;
        }

        private IEnumerable<Vector3Int> DirectionsFrom(Vector3Int preferred)
        {
            yield return preferred;
            foreach (Vector3Int direction in PathFinder.Directions)
                if (direction != preferred && direction != -preferred)
                    yield return direction;
            yield return -preferred;
        }

        private void Add(Vector3Int cell)
        {
            if (used.Add(cell))
                cells.Add(cell);
        }

        private static Vector3Int Direction(Vector3Int vector)
        {
            if (Math.Abs(vector.x) >= Math.Abs(vector.y) && vector.x != 0)
                return new Vector3Int(Math.Sign(vector.x), 0, 0);
            if (vector.y != 0)
                return new Vector3Int(0, Math.Sign(vector.y), 0);
            return Vector3Int.zero;
        }
    }
}
