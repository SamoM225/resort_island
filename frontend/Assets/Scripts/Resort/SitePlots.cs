using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.UI;

namespace ResortIsland.Resort
{
    /// Shows every building site that has no building yet as a prepared construction plot
    /// (ResortEmpire Plot2x2 / Plot3x3), with a marker over it:
    /// - locked: dark pill with a padlock and the wave that opens it,
    /// - available: orange price pill with a bobbing arrow (the player can buy and build it).
    /// A built site shows its building instead. Added by ResortManager at runtime.
    public class SitePlots : MonoBehaviour
    {
        private const float MarkerScale = 0.01f;
        private const float MarkerHeight = 1.25f;

        private static readonly Color Outline = UiShapes.Outline;
        private static readonly Color LockedFill = new Color(0.15f, 0.19f, 0.25f, 0.9f);
        private static readonly Color PriceFill = new Color32(0xFF, 0x7A, 0x3D, 0xFF);
        private static readonly Color LockedPlotTint = new Color(0.78f, 0.78f, 0.78f, 0.75f);

        private sealed class Plot
        {
            public BuildingSite Site;
            public GameObject Root;
            public SpriteRenderer Renderer;
            public RectTransform Marker;
            public Image Pill;
            public Image Icon;
            public TMP_Text Label;
            public RectTransform Arrow;
            public int State = -1;
        }

        private readonly List<Plot> plots = new List<Plot>();
        private ResortManager resort;
        private BuildMenuSkin skin;
        private Canvas canvas;
        private bool dirty = true;
        private float refreshTimer;

        /// The marker shows "available" only while this says the zone can be bought (null = when it is unlocked).
        public System.Func<IslandZone, bool> IsAvailable { get; set; }

        public void Init(ResortManager owner)
        {
            resort = owner;
            resort.SitesChanged += MarkDirty;
        }

        private void OnDestroy()
        {
            if (resort != null) resort.SitesChanged -= MarkDirty;
        }

        public void MarkDirty() => dirty = true;

        private void Update()
        {
            if (resort == null || !resort.IsReady || resort.Layout == null) return;
            if (canvas == null) Build();

            // gates and prices can change with the configs and the wave, so look again now and then
            refreshTimer -= Time.unscaledDeltaTime;
            if (dirty || refreshTimer <= 0f)
            {
                dirty = false;
                refreshTimer = 0.5f;
                Refresh();
            }

            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 6f;
            foreach (Plot plot in plots)
                if (plot.Arrow != null && plot.Arrow.gameObject.activeSelf)
                    plot.Arrow.anchoredPosition = new Vector2(0f, -40f + bob);
        }

        private void Build()
        {
            skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");

            var canvasObject = new GameObject("Site Markers", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingLayerName = ResortSorting.LayerName;
            canvas.sortingOrder = 30000;
            canvasObject.transform.localScale = Vector3.one * MarkerScale;

            foreach (BuildingSite site in resort.Layout.Sites)
            {
                if (site == null || site.Building == null) continue;
                plots.Add(NewPlot(site));
            }
        }

        private Plot NewPlot(BuildingSite site)
        {
            var plot = new Plot { Site = site };
            plot.Root = new GameObject("Plot " + site.Id);
            plot.Root.transform.SetParent(transform, true);
            plot.Root.transform.position = resort.FootprintToWorld(site.Origin, site.Size);
            plot.Renderer = plot.Root.AddComponent<SpriteRenderer>();
            plot.Renderer.sprite = resort.Layout.PlotSprite(site.Building.Footprint, site.Rotation);
            ResortSorting.Apply(plot.Root);

            plot.Marker = NewRect("Marker " + site.Id, canvas.transform);
            plot.Marker.sizeDelta = new Vector2(230f, 64f);
            plot.Marker.position = plot.Root.transform.position + Vector3.up * MarkerHeight;

            plot.Pill = plot.Marker.gameObject.AddComponent<Image>();
            plot.Pill.type = Image.Type.Sliced;
            plot.Pill.raycastTarget = false;

            RectTransform icon = NewRect("Icon", plot.Marker);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.anchoredPosition = new Vector2(10f, 0f);
            icon.sizeDelta = new Vector2(44f, 44f);
            plot.Icon = icon.gameObject.AddComponent<Image>();
            plot.Icon.preserveAspect = true;
            plot.Icon.raycastTarget = false;

            RectTransform label = NewRect("Label", plot.Marker);
            label.anchorMin = Vector2.zero;
            label.anchorMax = Vector2.one;
            label.offsetMin = new Vector2(60f, 4f);
            label.offsetMax = new Vector2(-12f, -4f);
            plot.Label = label.gameObject.AddComponent<TextMeshProUGUI>();
            plot.Label.fontSize = 30f;
            plot.Label.fontStyle = FontStyles.Bold;
            plot.Label.alignment = TextAlignmentOptions.MidlineLeft;
            plot.Label.textWrappingMode = TextWrappingModes.NoWrap;
            plot.Label.color = Color.white;
            plot.Label.outlineWidth = 0.2f;
            plot.Label.outlineColor = Outline;
            plot.Label.raycastTarget = false;

            plot.Arrow = NewRect("Arrow", plot.Marker);
            plot.Arrow.anchorMin = plot.Arrow.anchorMax = new Vector2(0.5f, 0f);
            plot.Arrow.pivot = new Vector2(0.5f, 1f);
            plot.Arrow.sizeDelta = new Vector2(44f, 44f);
            plot.Arrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
            Image arrow = plot.Arrow.gameObject.AddComponent<Image>();
            arrow.sprite = UiShapes.Glyph(UiGlyph.ArrowUp);
            arrow.color = PriceFill;
            arrow.raycastTarget = false;
            return plot;
        }

        private void Refresh()
        {
            GameConfigs configs = GameConfigService.Current;
            foreach (Plot plot in plots)
            {
                IslandZone zone = resort.Layout.ZoneOf(plot.Site);
                bool built = resort.IsSiteBuilt(plot.Site);
                bool available = !built && zone != null &&
                                 (IsAvailable != null ? IsAvailable(zone) : resort.IsZoneUnlocked(zone));
                // 0 built, 1 available, 2 locked
                int state = built ? 0 : available ? 1 : 2;

                plot.Root.SetActive(state != 0);
                plot.Marker.gameObject.SetActive(state != 0 && zone != null && !zone.IsStarting);
                plot.Renderer.color = state == 2 ? LockedPlotTint : Color.white;
                if (state == 0) continue;

                if (state == 1)
                {
                    int cost = ZoneTerms.Cost(zone, configs);
                    plot.Pill.sprite = UiShapes.Panel(PriceFill, Outline, 22, 4);
                    plot.Icon.sprite = skin != null ? skin.CoinIcon : null;
                    plot.Label.text = cost > 0 ? cost.ToString("N0") : "Free";
                }
                else
                {
                    int wave = ZoneTerms.AfterWave(zone, configs);
                    plot.Pill.sprite = UiShapes.Panel(LockedFill, LockedFill, 22, 0);
                    plot.Icon.sprite = skin != null ? skin.PadlockIcon : null;
                    plot.Label.text = wave > 0 ? "After wave " + wave : "Locked";
                }
                plot.Icon.enabled = plot.Icon.sprite != null;
                plot.Arrow.gameObject.SetActive(state == 1);
                plot.State = state;
            }
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }
    }
}
