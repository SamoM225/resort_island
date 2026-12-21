using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Config;

namespace ResortIsland.Resort
{
    /// Plants palms, trees and bushes on the island (see VegetationPlanner), each with its cast shadow, and dresses
    /// it like the design "Island · fully built" (see IslandDecorPlanner): loungers on the beach, rocks in the
    /// shallows, tiki torches along the paths, a helipad with its helicopter and a seaplane by the pier.
    /// Added by ResortManager at runtime; plants once the paths are planned, since it keeps off the hub and the
    /// planned path of every site (locked zones included), the lots and the dock.
    ///
    /// Trees sort like buildings and characters (ResortSorting: Buildings layer, lower on screen = in front);
    /// shadows lie on the Shadows layer, above the ground and the paths and below every building and character.
    /// Nothing has a collider, so taps and worker drags go through. When a path is laid later (by the player or
    /// a reconnect), trees that would stand on it or too close to it are hidden; removing the path shows them again.
    public sealed class IslandVegetation : MonoBehaviour
    {
        public const string ShadowSortingLayer = "Shadows";

        private sealed class Plant
        {
            public VegetationSpot Spot;
            public GameObject Tree;
            public GameObject Shadow;
        }

        private sealed class Decor
        {
            public DecorSpot Spot;
            public GameObject Body;
        }

        private readonly List<Plant> plants = new List<Plant>();
        private readonly List<Decor> decor = new List<Decor>();
        private readonly HashSet<Vector3Int> pathCells = new HashSet<Vector3Int>();
        private ResortManager resort;
        private VegetationSet set;
        private PathNetwork network;
        private Transform treeRoot;
        private Transform shadowRoot;
        private Transform decorRoot;
        private bool planted;
        private bool dirty;

        public void Init(ResortManager owner, VegetationSet looks = null)
        {
            resort = owner;
            set = looks != null ? looks : VegetationSet.LoadDefault();
            if (set == null)
                Debug.LogWarning("IslandVegetation: Resources/IslandVegetation not found, the island stays without trees.");
        }

        private void OnDestroy()
        {
            if (network != null) network.Changed -= MarkDirty;
        }

        private void MarkDirty() => dirty = true;

        private void LateUpdate()
        {
            if (resort == null || set == null || !resort.IsReady || !resort.PathsReady) return;

            if (!planted)
            {
                planted = true;
                PlantAll();
            }

            if (network != resort.Paths)
            {
                if (network != null) network.Changed -= MarkDirty;
                network = resort.Paths;
                if (network != null) network.Changed += MarkDirty;
                dirty = true;
            }

            if (dirty)
            {
                dirty = false;
                RefreshVisibility();
            }
        }

        private void PlantAll()
        {
            IslandGenerator island = resort.Island;
            IslandLayout layout = resort.Layout;
            if (island == null || resort.Grid == null) return;

            var paths = new HashSet<Vector3Int>(resort.PlannedPathCells());
            if (layout != null) paths.UnionWith(layout.PlazaCells());
            if (resort.Paths != null) paths.UnionWith(resort.Paths.Cells.Keys);
            HashSet<Vector3Int> lots = layout != null ? layout.LotCells() : new HashSet<Vector3Int>();
            Pier pier = resort.Pier;
            HashSet<Vector3Int> dock = pier != null && pier.HasDock ? DockCells(pier.Dock) : new HashSet<Vector3Int>();

            List<VegetationGround> ground = GroundOf(island);
            var reserved = new HashSet<Vector3Int>();
            List<DecorSpot> pieces = PlanDecor(island, ground, paths, lots, dock, pier, reserved);
            List<VegetationSpot> spots = VegetationPlanner.Plan(ground, paths, lots, dock, set.Seed, reserved);
            Spawn(spots, resort.Grid, island);
            SpawnDecor(pieces, resort.Grid, island);
            dirty = true;
        }

        /// The decor of a fully built island; the cells it takes are added to reserved, so nothing grows there.
        private List<DecorSpot> PlanDecor(IslandGenerator island, List<VegetationGround> ground, HashSet<Vector3Int> paths,
            HashSet<Vector3Int> lots, HashSet<Vector3Int> dock, Pier pier, HashSet<Vector3Int> reserved)
        {
            Func<Vector3Int, bool> isWater = cell => !island.TryGetTile(cell, out TileData tile) || !tile.isLand;
            Func<Vector3Int, bool> isLand = cell => island.TryGetTile(cell, out TileData tile) && tile.isLand;
            var pieces = new List<DecorSpot>();
            var clearWater = new HashSet<Vector3Int>();

            if (pier != null && pier.HasDock)
            {
                if (IslandDecorPlanner.TrySeaplane(pier.Dock, isWater, out DecorSpot seaplane))
                {
                    pieces.Add(seaplane);
                    for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++)
                        clearWater.Add(seaplane.Cell + new Vector3Int(x, y, 0));
                    reserved.UnionWith(clearWater);
                }
                if (IslandDecorPlanner.TryHelipad(ground, paths, lots, dock, pier.Dock.LandingCell, out Vector3Int pad))
                {
                    pieces.Add(new DecorSpot(pad, DecorKind.Helipad, 0, Vector2.zero, pad));
                    reserved.UnionWith(IslandDecorPlanner.HelipadArea(pad));
                }
            }

            var planned = new HashSet<Vector3Int>(resort.PlannedPathCells());
            foreach (DecorSpot torch in IslandDecorPlanner.Torches(planned, isLand, lots, dock))
            {
                if (reserved.Contains(torch.Cell)) continue;
                pieces.Add(torch);
                reserved.Add(torch.Cell);
            }

            foreach (DecorSpot lounger in IslandDecorPlanner.Loungers(ground, isWater, paths, lots, dock, set.Seed))
            {
                if (reserved.Contains(lounger.Cell)) continue;
                pieces.Add(lounger);
                reserved.Add(lounger.Cell);
            }

            var shallow = new List<Vector3Int>();
            foreach (TileData tile in island.Tiles)
                if (!tile.isLand && tile.isShallow)
                    shallow.Add(new Vector3Int(tile.x - island.MapWidth / 2, tile.y - island.MapHeight / 2, 0));
            pieces.AddRange(IslandDecorPlanner.Rocks(shallow, dock, clearWater, set.Seed));
            return pieces;
        }

        /// Creates the decor objects (replacing earlier ones). Everything stands on the Buildings layer and sorts
        /// by its screen height, like the trees; the helipad lies flat on the Shadows layer, under its helicopter.
        public void SpawnDecor(IReadOnlyList<DecorSpot> pieces, Grid grid, IslandGenerator island)
        {
            foreach (Decor piece in decor) DestroyObject(piece.Body);
            decor.Clear();
            if (decorRoot != null) DestroyObject(decorRoot.gameObject);
            if (set == null || grid == null) return;

            decorRoot = new GameObject("Island Decor").transform;
            decorRoot.SetParent(transform, false);
            foreach (DecorSpot spot in pieces)
            {
                Sprite sprite = set.DecorSprite(spot.Kind, spot.Variant);
                if (sprite == null) continue;
                Vector3 position = DecorToWorld(spot, grid, island);
                var body = new GameObject(spot.Kind + " " + spot.Cell.x + "," + spot.Cell.y);
                body.transform.SetParent(decorRoot, false);
                body.transform.position = position;
                var renderer = body.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                int order = -Mathf.RoundToInt(position.y * 100f);
                bool flat = spot.Kind == DecorKind.Helipad;
                renderer.sortingLayerName = flat ? ShadowSortingLayer : ResortSorting.LayerName;
                renderer.sortingOrder = flat ? order + 1000 : order;

                if (spot.Kind == DecorKind.Helipad && set.Helicopter != null)
                {
                    var helicopter = new GameObject("Helicopter");
                    helicopter.transform.SetParent(body.transform, false);
                    helicopter.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                    var heli = helicopter.AddComponent<SpriteRenderer>();
                    heli.sprite = set.Helicopter;
                    heli.sortingLayerName = ResortSorting.LayerName;
                    heli.sortingOrder = order;
                }
                decor.Add(new Decor { Spot = spot, Body = body });
            }
        }

        /// World position of a piece of decor: its spot on the cell's surface; the helipad's is the middle of its pad.
        public static Vector3 DecorToWorld(DecorSpot spot, Grid grid, IslandGenerator island)
        {
            Vector2 at = spot.Kind == DecorKind.Helipad
                ? new Vector2(spot.Cell.x + IslandDecorPlanner.HelipadSize.x * 0.5f, spot.Cell.y + IslandDecorPlanner.HelipadSize.y * 0.5f)
                : new Vector2(spot.Position.x + 0.5f, spot.Position.y + 0.5f);
            Vector3 world = grid.LocalToWorld(grid.CellToLocalInterpolated(new Vector3(at.x, at.y, 0f)));
            if (island != null) world.y += island.GroundHeightAt(spot.Cell);
            return world;
        }

        /// The island's land cells in centered Grid coordinates (the ones ResortManager uses).
        public static List<VegetationGround> GroundOf(IslandGenerator island)
        {
            var ground = new List<VegetationGround>();
            if (island == null) return ground;
            foreach (TileData tile in island.Tiles)
            {
                if (!tile.isLand) continue;
                var cell = new Vector3Int(tile.x - island.MapWidth / 2, tile.y - island.MapHeight / 2, 0);
                ground.Add(new VegetationGround(cell, tile.terrainType, tile.shoreDistance));
            }
            return ground;
        }

        /// The landing cell, the pier and the ferry's berth.
        public static HashSet<Vector3Int> DockCells(Dock dock)
        {
            var cells = new HashSet<Vector3Int> { dock.LandingCell };
            AddArea(cells, dock.PierOrigin, dock.PierSize);
            AddArea(cells, dock.FerryOrigin, dock.FerrySize);
            return cells;
        }

        private static void AddArea(HashSet<Vector3Int> cells, Vector3Int origin, Vector2Int size)
        {
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
                cells.Add(origin + new Vector3Int(x, y, 0));
        }

        /// World position of a spot: the cell centre moved by its offset, on the surface of the cell's slab.
        public static Vector3 SpotToWorld(VegetationSpot spot, Grid grid, IslandGenerator island)
        {
            Vector3 local = grid.CellToLocalInterpolated(new Vector3(spot.Position.x + 0.5f, spot.Position.y + 0.5f, 0f));
            Vector3 world = grid.LocalToWorld(local);
            if (island != null) world.y += island.GroundHeightAt(spot.Cell);
            return world;
        }

        /// Creates the tree and shadow objects of the spots under this object (replacing earlier ones).
        public void Spawn(IReadOnlyList<VegetationSpot> spots, Grid grid, IslandGenerator island, VegetationSet looks = null)
        {
            if (looks != null) set = looks;
            Clear();
            if (set == null || grid == null) return;

            treeRoot = new GameObject("Vegetation").transform;
            treeRoot.SetParent(transform, false);
            shadowRoot = new GameObject("Vegetation Shadows").transform;
            shadowRoot.SetParent(transform, false);

            Color shadowColor = new Color(1f, 1f, 1f, set.ShadowOpacity);
            foreach (VegetationSpot spot in spots)
            {
                if (!set.TryGetLook(spot.Kind, spot.Variant, out VegetationSet.Look look)) continue;
                Vector3 position = SpotToWorld(spot, grid, island);
                Vector3 scale = Vector3.one * spot.Scale;
                string name = spot.Kind + " " + spot.Cell.x + "," + spot.Cell.y;

                var tree = new GameObject(name);
                tree.transform.SetParent(treeRoot, false);
                tree.transform.position = position;
                tree.transform.localScale = scale;
                // one renderer, so no SortingGroup: the same layer and order ResortSorting gives buildings and characters
                var treeRenderer = tree.AddComponent<SpriteRenderer>();
                treeRenderer.sprite = look.tree;
                treeRenderer.sortingLayerName = ResortSorting.LayerName;
                treeRenderer.sortingOrder = -Mathf.RoundToInt(position.y * 100f);

                GameObject shadow = null;
                if (look.shadow != null)
                {
                    shadow = new GameObject(name + " shadow");
                    shadow.transform.SetParent(shadowRoot, false);
                    shadow.transform.position = position;
                    shadow.transform.localScale = scale;
                    var renderer = shadow.AddComponent<SpriteRenderer>();
                    renderer.sprite = look.shadow;
                    renderer.color = shadowColor;
                    renderer.sortingLayerName = ShadowSortingLayer;
                    renderer.sortingOrder = -Mathf.RoundToInt(position.y * 100f);
                }

                plants.Add(new Plant { Spot = spot, Tree = tree, Shadow = shadow });
            }
        }

        // A path laid after planting (manual, or a reconnect) clears the trees on it and next to it.
        private void RefreshVisibility()
        {
            pathCells.Clear();
            if (resort.Paths != null) pathCells.UnionWith(resort.Paths.Cells.Keys);
            foreach (Plant plant in plants)
            {
                int distance = VegetationPlanner.Distance(plant.Spot.Cell, pathCells);
                bool visible = distance >= VegetationPlanner.PathGap(plant.Spot.Kind);
                if (plant.Tree != null && plant.Tree.activeSelf != visible) plant.Tree.SetActive(visible);
                if (plant.Shadow != null && plant.Shadow.activeSelf != visible) plant.Shadow.SetActive(visible);
            }

            // a torch is lit once its path is laid; nothing stands on a path laid later
            foreach (Decor piece in decor)
            {
                if (piece.Body == null) continue;
                bool visible = !pathCells.Contains(piece.Spot.Cell) &&
                               (piece.Spot.Kind != DecorKind.Torch || pathCells.Contains(piece.Spot.Anchor));
                if (piece.Body.activeSelf != visible) piece.Body.SetActive(visible);
            }
        }

        private void Clear()
        {
            foreach (Plant plant in plants)
            {
                DestroyObject(plant.Tree);
                DestroyObject(plant.Shadow);
            }
            plants.Clear();
            if (treeRoot != null) DestroyObject(treeRoot.gameObject);
            if (shadowRoot != null) DestroyObject(shadowRoot.gameObject);
        }

        private static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
