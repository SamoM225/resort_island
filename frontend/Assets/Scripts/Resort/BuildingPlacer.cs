using System;
using UnityEngine;
using UnityEngine.EventSystems;
using ResortIsland.Config;
using ResortIsland.UI;
using ResortIsland.Characters;
using System.Collections.Generic;

namespace ResortIsland.Resort
{

    public enum PathTool
    {
        None,
        /// lays new path cells of PathStyle / PathLevel
        Draw,
        /// sets PathLevel on cells of PathStyle
        Upgrade,
        /// turns any path into PathStyle
        Restyle,
        Erase
    }

    /// Mouse / touch input on the island: tapping buildings (select one, send the selected worker there),
    /// tapping building sites, and the path tools. Buildings are not placed or moved by hand any more: they
    /// stand on the building sites of the island layout (ResortManager.TryBuildOnSite).
    public class BuildingPlacer : MonoBehaviour
    {
        private static readonly Color ValidCell = new Color(0.2f, 1f, 0.2f, 0.55f);
        private static readonly Color InvalidCell = new Color(1f, 0.15f, 0.15f, 0.65f);
        private static readonly Color SelectedCell = new Color(0.35f, 0.75f, 1f, 0.45f);
        private static readonly Color EntranceCell = new Color(1f, 0.82f, 0.2f, 0.95f);

        [SerializeField] private Camera cam;
        [SerializeField] private ResortManager resort;

        private readonly List<SpriteRenderer> previewCells = new List<SpriteRenderer>();
        private SpriteRenderer entranceMarker;
        private Sprite previewSprite;
        private Texture2D previewTexture;

        // the current left press started on the island (not on the UI / not on a worker)
        private bool pressOnIsland;

        private PathTool pathTool;
        private bool painting;
        private bool paintChanged;
        private Vector3Int lastPaintCell;

        /// A building on the island was tapped (not picked as a worker's target); opens its upgrade panel.
        public event Action<PlacedBuilding> BuildingTapped;
        /// The player tapped the lot of a building site that has no building yet.
        public event Action<BuildingSite> SiteTapped;

        public PathTool ActivePathTool => pathTool;
        /// Building on the island picked with a tap (shown with its footprint and entrance).
        public PlacedBuilding SelectedPlaced { get; private set; }
        /// The tapped building shows its footprint and entrance only while this is on (the build menu is open).
        public bool HighlightSelection { get; set; }
        /// Style and level the path tools work with.
        public string PathStyle { get; set; }
        public int PathLevel { get; set; } = 1;

        private void Awake()
        {
            if (cam == null) cam = Camera.main;
        }

        private void Update()
        {
            if (resort == null || !resort.IsReady) return;
            if (SelectedPlaced == null) SelectedPlaced = null; // the building was destroyed (new game)

            if (painting && !Input.GetMouseButton(0)) EndPaint();
            if (Input.GetKeyDown(KeyCode.Escape) && resort.SelectedWorker != null)
            {
                resort.ClearWorkerSelection();
                HidePreview();
            }

            if (!TryGetMouseCell(out var cell))
            {
                HidePreview();
                return;
            }

            if (pathTool != PathTool.None)
            {
                UpdatePathTool(cell);
                return;
            }

            ShowSelection();
            UpdateTap(cell);
        }

        /// Drag on the map to use the tool on the cells under the cursor.
        public bool SelectPathTool(PathTool tool)
        {
            if (resort == null || !resort.PathsReady) return false;
            CancelPlacement();
            pathTool = tool;
            return true;
        }

        /// Ends the path tool and clears the selection.
        public void CancelPlacement()
        {
            if (painting) EndPaint();
            pathTool = PathTool.None;
            SelectedPlaced = null;
            HidePreview();
        }

        // ---- tapping buildings and sites ------------------------------------------------------

        private void UpdateTap(Vector3Int cell)
        {
            if (IsPointerOverUi())
            {
                if (Input.GetMouseButtonDown(0)) pressOnIsland = false;
                return;
            }
            if (Input.GetMouseButtonDown(0))
            {
                Vector3 world = cam.ScreenToWorldPoint(Input.mousePosition);
                world.z = 0f;
                Collider2D hit = Physics2D.OverlapPoint(world);
                // a press on a worker belongs to the worker (selecting it)
                pressOnIsland = hit == null || hit.GetComponentInParent<WorkerAI>() == null;
            }

            bool onBuilding = resort.TryGetBuilding(cell, out var building);
            if (onBuilding && resort.SelectedWorker != null)
            {
                bool unavailable = resort.HasWorkerAtBuilding(building) || resort.SelectedWorker.IsOnBreak;
                ShowPreview(building.Cell, building.Footprint, _ => !unavailable,
                    unavailable ? InvalidCell : SelectedCell);
                ShowEntrance(building.EntranceCell, !unavailable);
            }

            // a tap (press and release without dragging the view)
            if (!Input.GetMouseButtonUp(0) || !pressOnIsland || CameraController.DraggedThisPress) return;
            pressOnIsland = false;

            if (onBuilding)
            {
                // assignment starts only after the worker avatar itself was clicked
                bool workerTarget = resort.SelectedWorker != null;
                if (workerTarget && !resort.ReassignSelectedWorker(building))
                    ShowWorkerError();
                SelectedPlaced = building;
                if (!workerTarget) BuildingTapped?.Invoke(building);
                return;
            }

            resort.ClearWorkerSelection();
            SelectedPlaced = null;
            BuildingSite site = resort.SiteAt(cell);
            if (site != null && !resort.IsSiteBuilt(site)) SiteTapped?.Invoke(site);
        }

        private void ShowSelection()
        {
            if (SelectedPlaced == null || !HighlightSelection)
            {
                if (resort.SelectedWorker == null) HidePreview();
                return;
            }
            ShowPreview(SelectedPlaced.Cell, SelectedPlaced.Footprint, _ => true, SelectedCell);
            ShowEntrance(SelectedPlaced.EntranceCell, resort.IsUsableEntrance(SelectedPlaced.EntranceCell, SelectedPlaced));
        }

        // ---- path tools ------------------------------------------------------------------------

        private void UpdatePathTool(Vector3Int cell)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
            {
                CancelPlacement();
                return;
            }

            ShowPreview(cell, Vector2Int.one, CanPaint);

            if (Input.GetMouseButtonDown(0) && !IsPointerOverUi())
            {
                painting = true;
                paintChanged = false;
                lastPaintCell = cell;
                Paint(cell);
                return;
            }

            if (!painting || !Input.GetMouseButton(0)) return;

            // walk cell by cell, so a fast drag does not leave gaps in the path
            while (lastPaintCell != cell)
            {
                Vector3Int d = cell - lastPaintCell;
                lastPaintCell += Mathf.Abs(d.x) >= Mathf.Abs(d.y)
                    ? new Vector3Int(Math.Sign(d.x), 0, 0)
                    : new Vector3Int(0, Math.Sign(d.y), 0);
                Paint(lastPaintCell);
            }
        }

        private bool CanPaint(Vector3Int cell)
        {
            switch (pathTool)
            {
                case PathTool.Draw: return resort.CanBuildPath(cell);
                case PathTool.Upgrade: return resort.CanUpgradePath(cell, PathStyle, PathLevel);
                case PathTool.Restyle: return resort.CanRestylePath(cell, PathStyle);
                case PathTool.Erase: return resort.CanRemovePath(cell);
                default: return false;
            }
        }

        private void Paint(Vector3Int cell)
        {
            bool changed;
            switch (pathTool)
            {
                case PathTool.Draw: changed = resort.TryBuildPath(cell, PathStyle, PathLevel); break;
                case PathTool.Upgrade: changed = resort.TryUpgradePath(cell, PathStyle, PathLevel); break;
                case PathTool.Restyle: changed = resort.TryRestylePath(cell, PathStyle); break;
                case PathTool.Erase: changed = resort.TryRemovePath(cell); break;
                default: changed = false; break;
            }
            paintChanged |= changed;
        }

        private void EndPaint()
        {
            painting = false;
            // inside the path editor the game is saved when the edit is confirmed
            if (paintChanged && !resort.IsEditingPaths) resort.SaveGame();
            paintChanged = false;
        }

        // ---- preview ---------------------------------------------------------------------------

        private static bool IsPointerOverUi()
            => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private void ShowPreview(Vector3Int origin, Vector2Int size, Func<Vector3Int, bool> isValid, Color? validColor = null)
        {
            EnsurePreviewSprite();

            int required = size.x * size.y;
            while (previewCells.Count < required)
                previewCells.Add(NewMarker("Building Placement Cell", 1000));

            int index = 0;
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                Vector3Int previewCell = origin + new Vector3Int(x, y, 0);
                var renderer = previewCells[index++];
                renderer.transform.position = resort.CellToWorld(previewCell);
                renderer.color = isValid(previewCell) ? validColor ?? ValidCell : InvalidCell;
                renderer.enabled = true;
            }

            for (; index < previewCells.Count; index++)
                previewCells[index].enabled = false;
            if (entranceMarker != null) entranceMarker.enabled = false;
        }

        // the cell in front of the door: yellow when guests can stand there, red when not
        private void ShowEntrance(Vector3Int cell, bool valid)
        {
            EnsurePreviewSprite();
            if (entranceMarker == null) entranceMarker = NewMarker("Building Entrance", 1001);
            entranceMarker.transform.position = resort.CellToWorld(cell);
            entranceMarker.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
            entranceMarker.color = valid ? EntranceCell : InvalidCell;
            entranceMarker.enabled = true;
        }

        private void HidePreview()
        {
            foreach (var renderer in previewCells)
                renderer.enabled = false;
            if (entranceMarker != null) entranceMarker.enabled = false;
        }

        private SpriteRenderer NewMarker(string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, true);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = previewSprite;
            renderer.sortingLayerName = "Ground";
            // above the paths (PathRenderer)
            renderer.sortingOrder = order;
            return renderer;
        }

        private void EnsurePreviewSprite()
        {
            if (previewSprite != null) return;

            const int width = 32;
            const int height = 16;
            previewTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Building Placement Cell Texture"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float nx = Mathf.Abs((x + 0.5f - width * 0.5f) / (width * 0.5f));
                float ny = Mathf.Abs((y + 0.5f - height * 0.5f) / (height * 0.5f));
                pixels[y * width + x] = nx + ny <= 1f ? Color.white : Color.clear;
            }

            previewTexture.SetPixels(pixels);
            previewTexture.Apply();
            previewSprite = Sprite.Create(previewTexture, new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f), width);
            previewSprite.name = "Building Placement Cell";
        }

        private void ShowWorkerError()
        {
            var hud = FindFirstObjectByType<BuildModeHud>();
            if (hud != null)
                hud.ShowMessage("There is already a worker on this building. ");
            else
                Debug.LogWarning("There is already a worker on this building. ");
        }

        private void OnDestroy()
        {
            if (previewSprite != null) Destroy(previewSprite);
            if (previewTexture != null) Destroy(previewTexture);
        }

        private bool TryGetMouseCell(out Vector3Int cell)
        {
            cell = default;

            Vector3 mouse = Input.mousePosition;
            if (!new Rect(0f, 0f, Screen.width, Screen.height).Contains(mouse)) return false;

            Vector3 world = cam.ScreenToWorldPoint(mouse);
            world.z = 0f;
            cell = resort.WorldToCell(world);
            return true;
        }
    }
}
