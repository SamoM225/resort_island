using System;
using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Resort
{
    public enum DecorKind
    {
        /// Two loungers under a parasol, on the beach, facing the sea.
        Lounger,
        /// A rock in the shallow water around the island.
        Rock,
        /// A tiki torch beside a path; lit (shown) once its path is laid.
        Torch,
        /// The helipad, a 2 × 2 cell pad on the grass, with its helicopter.
        Helipad,
        /// The seaplane moored beside the pier.
        Seaplane
    }

    /// One piece of decor. Cell is where it stands (the helipad's origin cell), Variant its look or facing
    /// (0–3 = the sprite sheet's R0–R3), Anchor the path cell a torch belongs to.
    public readonly struct DecorSpot
    {
        public readonly Vector3Int Cell;
        public readonly DecorKind Kind;
        public readonly int Variant;
        public readonly Vector2 Offset;
        public readonly Vector3Int Anchor;

        public DecorSpot(Vector3Int cell, DecorKind kind, int variant, Vector2 offset, Vector3Int anchor)
        {
            Cell = cell;
            Kind = kind;
            Variant = variant;
            Offset = offset;
            Anchor = anchor;
        }

        public Vector2 Position => new Vector2(Cell.x + Offset.x, Cell.y + Offset.y);
    }

    /// Plans the decor of a fully built resort (design "Island · fully built"): loungers along the beach,
    /// rocks in the shallows, tiki torches along the paths, a helipad near the arrival and a seaplane by the
    /// pier. Pure and deterministic, like VegetationPlanner; the pier itself is not moved.
    public static class IslandDecorPlanner
    {
        /// Facing of the sprite sheets' R0–R3, as a step on the grid: R0 looks to -x, R1 to +y, R2 to +x, R3 to -y.
        public static readonly Vector3Int[] Facings =
        {
            new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(1, 0, 0), new Vector3Int(0, -1, 0)
        };

        public const float LoungerSpacing = 2.2f;
        public const int TorchEvery = 3;
        public const int RockSpacing = 4;
        public const int RockDockGap = 6;
        public const int MostRocks = 18;

        // ---- beach ----------------------------------------------------------------------------------

        /// Loungers on the sand by the water, a few cells apart, each facing the nearest water. They keep off
        /// paths, lots and the dock.
        public static List<DecorSpot> Loungers(IEnumerable<VegetationGround> ground, Func<Vector3Int, bool> isWater,
            ICollection<Vector3Int> paths, ICollection<Vector3Int> lots, ICollection<Vector3Int> dock, int seed)
        {
            var candidates = new List<(VegetationGround ground, float priority)>();
            foreach (VegetationGround cell in ground)
            {
                if (cell.Terrain != TerrainType.Sand || cell.ShoreDistance < 1 || cell.ShoreDistance > 2) continue;
                if (VegetationPlanner.Distance(cell.Cell, paths) < 1 || VegetationPlanner.Distance(cell.Cell, lots) < 2 ||
                    VegetationPlanner.Distance(cell.Cell, dock) < VegetationPlanner.DockGap) continue;
                candidates.Add((cell, VegetationPlanner.Hash01(seed, cell.Cell, 21)));
            }
            candidates.Sort((a, b) =>
            {
                int c = a.priority.CompareTo(b.priority);
                if (c != 0) return c;
                c = a.ground.Cell.x.CompareTo(b.ground.Cell.x);
                return c != 0 ? c : a.ground.Cell.y.CompareTo(b.ground.Cell.y);
            });

            var spots = new List<DecorSpot>();
            foreach (var (cell, _) in candidates)
            {
                // most of the beach edge, not all of it
                if (VegetationPlanner.Hash01(seed, cell.Cell, 22) > (cell.ShoreDistance == 1 ? 0.75f : 0.3f)) continue;
                int facing = FacingToWater(cell.Cell, isWater, seed);
                if (facing < 0) continue;
                var offset = new Vector2((VegetationPlanner.Hash01(seed, cell.Cell, 23) - 0.5f) * 0.3f,
                    (VegetationPlanner.Hash01(seed, cell.Cell, 24) - 0.5f) * 0.3f);
                var spot = new DecorSpot(cell.Cell, DecorKind.Lounger, facing, offset, cell.Cell);
                if (TooClose(spot.Position, spots, LoungerSpacing)) continue;
                spots.Add(spot);
            }
            return spots;
        }

        /// The facing (0–3) towards the nearest water within 3 cells, or -1 when there is none.
        public static int FacingToWater(Vector3Int cell, Func<Vector3Int, bool> isWater, int seed = 0)
        {
            int best = -1, bestSteps = int.MaxValue;
            float bestTie = 0f;
            for (int i = 0; i < Facings.Length; i++)
            for (int steps = 1; steps <= 3; steps++)
            {
                if (!isWater(cell + Facings[i] * steps)) continue;
                float tie = VegetationPlanner.Hash01(seed, cell, 30 + i);
                if (steps < bestSteps || steps == bestSteps && tie > bestTie)
                {
                    best = i;
                    bestSteps = steps;
                    bestTie = tie;
                }
                break;
            }
            return best;
        }

        // ---- shallows ---------------------------------------------------------------------------------

        /// A few rocks in the shallow water, apart from each other and well away from the dock, where the ferry
        /// comes in.
        public static List<DecorSpot> Rocks(IEnumerable<Vector3Int> shallowWater, ICollection<Vector3Int> dock,
            ICollection<Vector3Int> keepClear, int seed)
        {
            var candidates = new List<(Vector3Int cell, float priority)>();
            foreach (Vector3Int cell in shallowWater)
            {
                if (VegetationPlanner.Hash01(seed, cell, 40) > 0.16f) continue;
                if (dock != null && dock.Count > 0 && ChebyshevTo(cell, dock) < RockDockGap) continue;
                if (keepClear != null && keepClear.Contains(cell)) continue;
                candidates.Add((cell, VegetationPlanner.Hash01(seed, cell, 41)));
            }
            candidates.Sort((a, b) =>
            {
                int c = a.priority.CompareTo(b.priority);
                if (c != 0) return c;
                c = a.cell.x.CompareTo(b.cell.x);
                return c != 0 ? c : a.cell.y.CompareTo(b.cell.y);
            });

            var spots = new List<DecorSpot>();
            foreach (var (cell, _) in candidates)
            {
                if (spots.Count >= MostRocks) break;
                bool near = false;
                foreach (DecorSpot other in spots)
                    if (Mathf.Max(Mathf.Abs(other.Cell.x - cell.x), Mathf.Abs(other.Cell.y - cell.y)) < RockSpacing) { near = true; break; }
                if (near) continue;
                int variant = (int)(VegetationPlanner.Hash01(seed, cell, 42) * 4f) % 4;
                var offset = new Vector2((VegetationPlanner.Hash01(seed, cell, 43) - 0.5f) * 0.4f,
                    (VegetationPlanner.Hash01(seed, cell, 44) - 0.5f) * 0.4f);
                spots.Add(new DecorSpot(cell, DecorKind.Rock, variant, offset, cell));
            }
            return spots;
        }

        // ---- paths ------------------------------------------------------------------------------------

        /// Tiki torches along the straight stretches of the planned paths: every third cell, on alternate
        /// sides. A torch belongs to its path cell (Anchor) and is shown only once that cell is laid.
        public static List<DecorSpot> Torches(ICollection<Vector3Int> plannedPaths, Func<Vector3Int, bool> isLand,
            ICollection<Vector3Int> lots, ICollection<Vector3Int> dock)
        {
            var spots = new List<DecorSpot>();
            var used = new HashSet<Vector3Int>();
            if (plannedPaths == null) return spots;

            var ordered = new List<Vector3Int>(plannedPaths);
            ordered.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (Vector3Int path in ordered)
            {
                int along = path.x + path.y;
                if (Mod(along, TorchEvery) != 0) continue;

                bool alongX = plannedPaths.Contains(path + Vector3Int.right) || plannedPaths.Contains(path + Vector3Int.left);
                bool alongY = plannedPaths.Contains(path + Vector3Int.up) || plannedPaths.Contains(path + Vector3Int.down);
                if (alongX == alongY) continue; // a crossing, a bend's corner or a lone cell

                Vector3Int side = alongX ? Vector3Int.up : Vector3Int.right;
                if (Mod(Mathf.FloorToInt(along / (float)TorchEvery), 2) == 1) side = -side;
                Vector3Int cell = path + side;
                if (plannedPaths.Contains(cell) || !isLand(cell) || used.Contains(cell)) continue;
                if (lots != null && lots.Contains(cell)) continue;
                if (dock != null && dock.Contains(cell)) continue;
                // a little to the outer edge of its cell, away from the path
                var offset = new Vector2(side.x * 0.2f, side.y * 0.2f);
                spots.Add(new DecorSpot(cell, DecorKind.Torch, Mod(along / TorchEvery, 4), offset, path));
                used.Add(cell);
            }
            return spots;
        }

        // ---- transport --------------------------------------------------------------------------------

        public static readonly Vector2Int HelipadSize = new Vector2Int(2, 2);

        /// The helipad's origin: a 2 × 2 patch of grass near the arrival (the dock's landing cell, but not on top
        /// of it), clear of paths, lots and the beach. False when the island has no such patch.
        public static bool TryHelipad(IEnumerable<VegetationGround> ground, ICollection<Vector3Int> paths,
            ICollection<Vector3Int> lots, ICollection<Vector3Int> dock, Vector3Int landing, out Vector3Int origin)
        {
            var grass = new Dictionary<Vector3Int, VegetationGround>();
            foreach (VegetationGround cell in ground)
                if (cell.Terrain == TerrainType.Grass) grass[cell.Cell] = cell;

            origin = default;
            bool found = false;
            int bestScore = int.MaxValue;
            var ordered = new List<Vector3Int>(grass.Keys);
            ordered.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (Vector3Int start in ordered)
            {
                if (!Fits(start)) continue;
                int dx = start.x - landing.x, dy = start.y - landing.y;
                int score = dx * dx + dy * dy;
                if (score < 36 || score >= bestScore) continue;
                bestScore = score;
                origin = start;
                found = true;
            }
            return found;

            bool Fits(Vector3Int start)
            {
                for (int y = 0; y < HelipadSize.y; y++)
                for (int x = 0; x < HelipadSize.x; x++)
                {
                    Vector3Int cell = start + new Vector3Int(x, y, 0);
                    if (!grass.TryGetValue(cell, out VegetationGround g) || g.ShoreDistance < 3) return false;
                    if (VegetationPlanner.Distance(cell, paths) < 2 || VegetationPlanner.Distance(cell, lots) < 3 ||
                        VegetationPlanner.Distance(cell, dock) < 4) return false;
                }
                return true;
            }
        }

        /// The cells of the helipad and a one-cell ring around it, where nothing else may grow.
        public static HashSet<Vector3Int> HelipadArea(Vector3Int origin)
        {
            var cells = new HashSet<Vector3Int>();
            for (int y = -1; y <= HelipadSize.y; y++)
            for (int x = -1; x <= HelipadSize.x; x++)
                cells.Add(origin + new Vector3Int(x, y, 0));
            return cells;
        }

        /// Where the seaplane moors: two cells out along the pier, on the side away from the ferry's berth,
        /// on open water. Variant: R0 lies along x, R3 along y.
        public static bool TrySeaplane(Dock dock, Func<Vector3Int, bool> isWater, out DecorSpot spot)
        {
            spot = default;
            Vector3Int along = dock.Seaward;
            foreach (Vector3Int away in new[] { -dock.Side, dock.Side })
            for (int out_ = 2; out_ <= Dock.PierLength + 1; out_++)
            for (int off = 2; off <= 3; off++)
            {
                Vector3Int cell = dock.LandingCell + along * out_ + away * off;
                if (!OpenWater(cell, isWater)) continue;
                int variant = along.x != 0 ? 0 : 3;
                spot = new DecorSpot(cell, DecorKind.Seaplane, variant, Vector2.zero, cell);
                return true;
            }
            return false;
        }

        /// The cell and its 8 neighbours are water: the seaplane's wings and floats stay off the beach.
        private static bool OpenWater(Vector3Int cell, Func<Vector3Int, bool> isWater)
        {
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                if (!isWater(cell + new Vector3Int(x, y, 0))) return false;
            return true;
        }

        // ---- helpers ----------------------------------------------------------------------------------

        private static bool TooClose(Vector2 position, List<DecorSpot> spots, float spacing)
        {
            foreach (DecorSpot other in spots)
                if ((other.Position - position).sqrMagnitude < spacing * spacing) return true;
            return false;
        }

        private static int ChebyshevTo(Vector3Int cell, ICollection<Vector3Int> cells)
        {
            int best = int.MaxValue;
            foreach (Vector3Int other in cells)
                best = Mathf.Min(best, Mathf.Max(Mathf.Abs(other.x - cell.x), Mathf.Abs(other.y - cell.y)));
            return best;
        }

        private static int Mod(int value, int by) => ((value % by) + by) % by;
    }
}
