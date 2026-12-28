using UnityEngine;
using ResortIsland.Config;

namespace ResortIsland.Resort
{
    public class PlacedBuilding : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private SpriteRenderer tutorialHighlightRenderer;
        private Sprite prefabSprite;

        public BuildingConfig Config { get; private set; }
        /// Id of the building site (IslandLayout) the building stands on; null for none.
        public string SiteId { get; set; }
        /// Origin (lowest x/y cell) of the footprint.
        public Vector3Int Cell { get; private set; }
        /// 0…3, see BuildingRotation.
        public int Rotation { get; private set; }
        /// Upgrade level, 1 = as built. It changes only the seats and the sprite (see BuildingUpgradeService).
        public int Level { get; private set; } = 1;
        /// Footprint in the current rotation.
        public Vector2Int Footprint => Config != null ? BuildingRotation.Size(Config.Footprint, Rotation) : Vector2Int.one;
        /// Cell in front of the door: paths end here and guests go in here.
        public Vector3Int EntranceCell => EntranceFor(Cell, Rotation);

        public Vector3Int EntranceFor(Vector3Int origin, int rotation)
            => Config != null ? BuildingRotation.EntranceCell(origin, Config.Footprint, Config.Entrance, rotation) : origin;

        public void Init(BuildingConfig config)
        {
            Config = config;
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) prefabSprite = spriteRenderer.sprite;
            RefreshTutorialHighlight();
        }

        public void SetCell(Vector3Int cell, Vector3 worldPosition)
        {
            Cell = cell;
            transform.position = worldPosition;
            ResortSorting.Apply(gameObject);
        }

        public void SetRotation(int rotation)
        {
            Rotation = BuildingRotation.Normalize(rotation);
            ShowRotation(Rotation);
        }

        public void SetLevel(int level)
        {
            Level = Mathf.Max(1, level);
            ShowRotation(Rotation);
        }

        /// Shows the sprite of a rotation without changing the building (e.g. while dragging).
        public void ShowRotation(int rotation)
        {
            if (spriteRenderer == null) return;
            Sprite sprite = Config != null ? Config.SpriteFor(rotation, Level) : null;
            spriteRenderer.sprite = sprite != null ? sprite : prefabSprite;
            RefreshTutorialHighlight();
        }

        public void SetTutorialHighlighted(bool value)
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer == null) return;
            if (!value && tutorialHighlightRenderer == null) return;

            if (tutorialHighlightRenderer == null)
            {
                Transform highlight = spriteRenderer.transform.Find("BuildingTutorialHighlight");
                if (highlight != null)
                    tutorialHighlightRenderer = highlight.GetComponent<SpriteRenderer>();
                if (tutorialHighlightRenderer == null)
                {
                    var go = new GameObject("BuildingTutorialHighlight");
                    go.transform.SetParent(spriteRenderer.transform, false);
                    tutorialHighlightRenderer = go.AddComponent<SpriteRenderer>();
                    tutorialHighlightRenderer.color = new Color(1f, 0.75f, 0.2f, 0.9f);
                    tutorialHighlightRenderer.transform.localScale = Vector3.one * 1.08f;
                }
            }

            tutorialHighlightRenderer.enabled = value;
            RefreshTutorialHighlight();
        }

        private void RefreshTutorialHighlight()
        {
            if (tutorialHighlightRenderer == null || spriteRenderer == null) return;
            tutorialHighlightRenderer.sprite = spriteRenderer.sprite;
            tutorialHighlightRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
            tutorialHighlightRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
        }
    }
}
