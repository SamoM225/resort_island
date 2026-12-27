using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Resort
{
    public enum VegetationKind
    {
        Palm,
        Tree,
        Bush
    }

    /// A land cell the planner may plant on.
    public readonly struct VegetationGround
    {
        public readonly Vector3Int Cell;
        public readonly TerrainType Terrain;
        /// Steps to the nearest water (1 = the beach edge), see TileData.shoreDistance.
        public readonly int ShoreDistance;

        public VegetationGround(Vector3Int cell, TerrainType terrain, int shoreDistance)
        {
            Cell = cell;
            Terrain = terrain;
            ShoreDistance = shoreDistance;
        }
    }

    /// One planted tree or bush. Offset is in cells (inside the cell), Variant picks a look of the kind.
    public readonly struct VegetationSpot
    {
        public readonly Vector3Int Cell;
        public readonly VegetationKind Kind;
        public readonly int Variant;
        public readonly Vector2 Offset;
        public readonly float Scale;

        public VegetationSpot(Vector3Int cell, VegetationKind kind, int variant, Vector2 offset, float scale)
        {
            Cell = cell;
            Kind = kind;
            Variant = variant;
            Offset = offset;
            Scale = scale;
        }

        public Vector2 Position => new Vector2(Cell.x + Offset.x, Cell.y + Offset.y);
    }

    /// Plans where the island's palms, trees and bushes grow. Pure and deterministic: the same ground,
    /// reserved cells and seed always give the same result, so the island looks the same every launch.
    ///
    /// Nothing grows on water, on a path (laid or planned, the plaza included), on a building lot (built,
    /// buildable or still locked) or by the dock. Trees keep a wider gap than bushes, so the paths, the
    /// entrances and the cells workers stand on stay clear, and no tree stands just in front of a lot on
    /// screen, where it would cover the building. Groves come from a noise field: palms along
    /// the beach, broadleaf trees and palms inland, bushes on the edges of the groves.
    public static class VegetationPlanner
    {
        /// Chebyshev distance (cells) a kind keeps from paths, lots and the dock; 1 = may stand next to it.
        public static int PathGap(VegetationKind kind) => kind == VegetationKind.Bush ? 1 : 2;
        public const int LotGap = 2;
        public const int DockGap = 3;

        private const int MaxGap = 4;
        private const float NoiseScale = 0.13f;
        private const float MaxOffset = 0.28f;
        private const float TreeSpacing = 1.05f;
        private const float BushSpacing = 0.85f;

        /// paths: path cells, laid and planned, with the plaza. lots: every building site's footprint.
        /// dock: the pier landing, the pier and the ferry's berth. reserved: cells other decor stands on (loungers,
        /// torches, the helipad). Cells missing from ground are not planted.
        public static List<VegetationSpot> Plan(IEnumerable<VegetationGround> ground, ICollection<Vector3Int> paths,
            ICollection<Vector3Int> lots, ICollection<Vector3Int> dock, int seed, ICollection<Vector3Int> reserved = null)
        {
            var candidates = new List<Candidate>();
            foreach (VegetationGround cell in ground)
            {
                if (cell.Terrain == TerrainType.Water || cell.ShoreDistance < 1) continue;
                if (reserved != null && reserved.Contains(cell.Cell)) continue;
                int pathDistance = Distance(cell.Cell, paths);
                int lotDistance = Distance(cell.Cell, lots);
                int dockDistance = Distance(cell.Cell, dock);
                if (!Allows(VegetationKind.Bush, pathDistance, lotDistance, dockDistance)) continue;
                candidates.Add(new Candidate(cell, pathDistance, lotDistance, dockDistance,
                    Hash01(seed, cell.Cell, 0)));
            }

            // a fixed but scattered order, so no row or column of the map is favoured
            candidates.Sort((a, b) =>
            {
                int c = a.Priority.CompareTo(b.Priority);
                if (c != 0) return c;
                c = a.Ground.Cell.x.CompareTo(b.Ground.Cell.x);
                return c != 0 ? c : a.Ground.Cell.y.CompareTo(b.Ground.Cell.y);
            });

            var spots = new List<VegetationSpot>();
            foreach (Candidate candidate in candidates)
            {
                if (!TryChoose(candidate, seed, out VegetationKind kind)) continue;

                Vector3Int cell = candidate.Ground.Cell;
                if (HidesLot(cell, kind, lots)) continue;
                var offset = new Vector2((Hash01(seed, cell, 3) * 2f - 1f) * MaxOffset,
                    (Hash01(seed, cell, 4) * 2f - 1f) * MaxOffset);
                var position = new Vector2(cell.x + offset.x, cell.y + offset.y);
                if (Crowded(position, kind, spots)) continue;

                int variant = (int)(Hash01(seed, cell, 5) * 1000f);
                float scale = ScaleOf(kind, Hash01(seed, cell, 6));
                spots.Add(new VegetationSpot(cell, kind, variant, offset, scale));
            }
            return spots;
        }

        /// How many isometric rows (x + y) the sprite of a kind reaches up the screen: a building lot that many
        /// rows behind it (and about as wide) would be covered by it.
        public static int Reach(VegetationKind kind)
        {
            switch (kind)
            {
                case VegetationKind.Palm: return 6;
                case VegetationKind.Tree: return 4;
                default: return 1;
            }
        }

        /// The plant would stand in front of a lot on screen and cover its building: some lot cell lies up to
        /// Reach rows behind it (larger x + y) and at most two columns (x - y) to the side.
        public static bool HidesLot(Vector3Int cell, VegetationKind kind, ICollection<Vector3Int> lots)
        {
            if (lots == null || lots.Count == 0) return false;
            int reach = Reach(kind);
            for (int rows = 1; rows <= reach; rows++)
            for (int columns = -2; columns <= 2; columns++)
            {
                if (((rows + columns) & 1) != 0) continue;
                var step = new Vector3Int((rows + columns) / 2, (rows - columns) / 2, 0);
                if (lots.Contains(cell + step)) return true;
            }
            return false;
        }

        /// A kind may grow this far (Chebyshev cells) from the nearest path, lot and dock cell.
        public static bool Allows(VegetationKind kind, int pathDistance, int lotDistance, int dockDistance)
            => pathDistance >= PathGap(kind) && lotDistance >= LotGap && dockDistance >= DockGap;

        /// Chebyshev distance to the nearest of the cells, capped at MaxGap.
        public static int Distance(Vector3Int cell, ICollection<Vector3Int> cells)
        {
            if (cells == null || cells.Count == 0) return MaxGap;
            if (cells.Contains(cell)) return 0;
            for (int r = 1; r < MaxGap; r++)
            {
                for (int i = -r; i <= r; i++)
                {
                    if (cells.Contains(cell + new Vector3Int(i, r, 0)) || cells.Contains(cell + new Vector3Int(i, -r, 0)) ||
                        cells.Contains(cell + new Vector3Int(r, i, 0)) || cells.Contains(cell + new Vector3Int(-r, i, 0)))
                        return r;
                }
            }
            return MaxGap;
        }

        private readonly struct Candidate
        {
            public readonly VegetationGround Ground;
            public readonly int PathDistance;
            public readonly int LotDistance;
            public readonly int DockDistance;
            public readonly float Priority;

            public Candidate(VegetationGround ground, int pathDistance, int lotDistance, int dockDistance, float priority)
            {
                Ground = ground;
                PathDistance = pathDistance;
                LotDistance = lotDistance;
                DockDistance = dockDistance;
                Priority = priority;
            }
        }

        // Picks what grows on the cell, or nothing. Groves follow the noise but the meadows between them are
        // planted too (design "Island · fully built"); the beach gets palms, land far from paths and buildings
        // grows denser, bushes fill the edges of the groves and the strips by the paths.
        private static bool TryChoose(Candidate c, int seed, out VegetationKind kind)
        {
            kind = VegetationKind.Bush;
            Vector3Int cell = c.Ground.Cell;
            bool beach = c.Ground.Terrain == TerrainType.Sand || c.Ground.ShoreDistance <= 2;
            // the beach has its own field, so its palms gather in coves instead of lining the whole coast
            float grove = Grove(cell, seed + (beach ? 7919 : 0));
            // 0 next to paths and buildings, 1 far from them
            float open = Mathf.Clamp01((Mathf.Min(c.PathDistance, c.LotDistance) - 1) / 2f);
            float roll = Hash01(seed, cell, 1);

            float inGrove = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beach ? 0.4f : 0.44f, beach ? 0.62f : 0.6f, grove));
            float treeChance = beach ? 0.12f + 0.55f * inGrove : 0.2f + 0.72f * inGrove;
            treeChance *= 0.65f + 0.35f * open;

            bool treeAllowed = Allows(VegetationKind.Tree, c.PathDistance, c.LotDistance, c.DockDistance);
            if (treeAllowed && roll < treeChance)
            {
                float palmShare = beach ? 1f : c.Ground.ShoreDistance <= 4 ? 0.65f : 0.45f;
                kind = Hash01(seed, cell, 2) < palmShare ? VegetationKind.Palm : VegetationKind.Tree;
                return true;
            }

            // bushes: undergrowth on the rim of a grove; rare in the open meadows and on the sand
            float rim = beach ? 0f : Mathf.Clamp01(1f - Mathf.Abs(grove - 0.44f) * 22f);
            float bushChance = beach ? 0.015f : 0.1f + 0.35f * rim + 0.06f * inGrove;
            if (roll < treeChance + bushChance)
            {
                kind = VegetationKind.Bush;
                return true;
            }
            return false;
        }

        private static float Grove(Vector3Int cell, int seed)
        {
            float ox = (seed % 1000) * 1.37f + 31.7f;
            float oy = (seed % 997) * 0.91f + 17.3f;
            return Mathf.Clamp01(Mathf.PerlinNoise(cell.x * NoiseScale + ox, cell.y * NoiseScale + oy));
        }

        private static bool Crowded(Vector2 position, VegetationKind kind, List<VegetationSpot> spots)
        {
            foreach (VegetationSpot other in spots)
            {
                bool bothTrees = kind != VegetationKind.Bush && other.Kind != VegetationKind.Bush;
                float spacing = bothTrees ? TreeSpacing : BushSpacing;
                if ((other.Position - position).sqrMagnitude < spacing * spacing) return true;
            }
            return false;
        }

        private static float ScaleOf(VegetationKind kind, float t)
        {
            switch (kind)
            {
                case VegetationKind.Palm: return Mathf.Lerp(0.88f, 1.08f, t);
                case VegetationKind.Tree: return Mathf.Lerp(0.85f, 1.05f, t);
                default: return Mathf.Lerp(0.8f, 1f, t);
            }
        }

        // A stable pseudo-random number in [0, 1) for the cell; salt gives independent numbers per use.
        public static float Hash01(int seed, Vector3Int cell, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u;
                h ^= (uint)cell.x * 0x85EBCA77u;
                h = (h << 13) | (h >> 19);
                h ^= (uint)cell.y * 0xC2B2AE3Du;
                h = (h << 17) | (h >> 15);
                h ^= (uint)salt * 0x27D4EB2Fu;
                h ^= h >> 16;
                h *= 0x7FEB352Du;
                h ^= h >> 15;
                h *= 0x846CA68Bu;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
