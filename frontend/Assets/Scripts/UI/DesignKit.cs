using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortIsland.UI
{
    /// Building blocks for the screens laid out 1:1 from the HTML designs (844 × 390 artboards): the canvas
    /// works in design pixels, shapes are drawn at 2× and shown with pixelsPerUnitMultiplier 2, and
    /// positions are given from the parent's top-left corner, y down, as in the designs.
    public static class DesignKit
    {
        public static readonly Vector2 Artboard = new Vector2(844f, 390f);
        private const int Detail = 2;

        public static readonly Color Ink = UiShapes.Outline;                      // #26303e
        public static readonly Color Paper = new Color32(0xFF, 0xF8, 0xEA, 0xFF);   // #fff8ea
        public static readonly Color Muted = new Color32(0x4D, 0x64, 0x70, 0xFF);   // #4d6470
        public static readonly Color Sand = new Color32(0xEA, 0xD9, 0xB8, 0xFF);    // #ead9b8
        public static readonly Color Go = new Color32(0x3F, 0xB9, 0x4A, 0xFF);      // #3fb94a
        public static readonly Color GoShade = new Color32(0x23, 0x7D, 0x2E, 0xFF); // #237d2e
        public static readonly Color Ribbon = new Color32(0xF0, 0x7B, 0x45, 0xFF);  // #f07b45
        public static readonly Color RibbonShade = new Color32(0xC4, 0x5A, 0x2A, 0xFF);
        public static readonly Color Gold = new Color32(0xFF, 0xD1, 0x66, 0xFF);    // #ffd166
        public static readonly Color GoldText = new Color32(0x8A, 0x4A, 0x0C, 0xFF); // #8a4a0c

        private static readonly Dictionary<string, Sprite> Drawn = new Dictionary<string, Sprite>();

        // ---- canvas -------------------------------------------------------------------------------

        /// An overlay canvas in design pixels; returns the full-screen root (raycast blocker, no colour).
        public static RectTransform Overlay(Transform parent, string name, int sortingOrder)
        {
            var canvasObject = new GameObject(name);
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = Artboard;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            RectTransform root = Rect("Root", canvasObject.transform);
            Stretch(root);
            return root;
        }

        /// The artboard, centred in the safe area; call FitStage every frame to scale it to the screen.
        public static RectTransform Stage(RectTransform root, out RectTransform safeArea)
        {
            safeArea = Rect("Safe Area", root);
            Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform stage = Rect("Artboard", safeArea);
            stage.anchorMin = stage.anchorMax = stage.pivot = new Vector2(0.5f, 0.5f);
            stage.sizeDelta = Artboard;
            return stage;
        }

        public static void FitStage(RectTransform stage, RectTransform safeArea, float maxScale = 1.1f)
        {
            Rect area = safeArea.rect;
            float scale = Mathf.Min(maxScale, area.width / Artboard.x, area.height / Artboard.y);
            stage.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        }

        // ---- layout -------------------------------------------------------------------------------

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// x, y from the parent's top-left corner (y down), like the design's left/top.
        public static RectTransform At(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        // ---- shapes -------------------------------------------------------------------------------

        public static Image Image(RectTransform rect, Sprite sprite, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = raycast;
            image.preserveAspect = sprite != null;
            image.enabled = sprite != null;
            return image;
        }

        public static Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        /// A rounded box with an outline (CSS border + border-radius).
        public static Image Box(RectTransform rect, Color fill, Color border, float radius, float borderWidth, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = UiShapes.Panel(fill, borderWidth > 0f ? border : fill, Mathf.RoundToInt(radius * Detail), Mathf.RoundToInt(borderWidth * Detail));
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Detail;
            image.raycastTarget = raycast;
            return image;
        }

        /// The hard drop shadow of the designs (box-shadow: 0 {drop}px 0 #26303e): a dark copy behind the box.
        public static RectTransform Shadow(RectTransform box, float radius, float drop)
        {
            RectTransform shadow = Rect(box.name + " Shadow", box.parent);
            shadow.SetSiblingIndex(box.GetSiblingIndex());
            shadow.anchorMin = box.anchorMin;
            shadow.anchorMax = box.anchorMax;
            shadow.pivot = box.pivot;
            shadow.offsetMin = box.offsetMin + new Vector2(0f, -drop);
            shadow.offsetMax = box.offsetMax + new Vector2(0f, -drop);
            Box(shadow, Ink, Ink, radius, 0f);
            return shadow;
        }

        /// A button face: outlined box with a darker band at the bottom (box-shadow: inset 0 -{inset}px 0 shade).
        public static void Bevel(RectTransform rect, Color fill, Color shade, float radius, float border, float inset, bool raycast = false)
        {
            Box(rect, shade, Ink, radius, border, raycast);
            RectTransform face = Stretch(Rect("Face", rect), border, border, border, border + inset);
            Box(face, fill, fill, Mathf.Max(0f, radius - border), 0f);
        }

        // ---- text ---------------------------------------------------------------------------------

        public static TMP_Text Text(RectTransform parent, string name, string value, float size, Color color,
            TextAlignmentOptions alignment, FontWeight weight, float letterSpacing = 0f)
        {
            RectTransform rect = Rect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = GameFonts.Get(weight);
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.characterSpacing = letterSpacing;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// text-shadow: 0 {drop}px 0 colour, as a copy of the text behind it. Keep the copy's text in sync.
        public static TMP_Text TextShadow(TMP_Text text, Color color, float drop)
        {
            var rect = (RectTransform)text.transform;
            TMP_Text shadow = Text((RectTransform)rect.parent, text.name + " Shadow", text.text, text.fontSize, color, text.alignment,
                FontWeight.Title, text.characterSpacing);
            shadow.font = text.font;
            var shadowRect = (RectTransform)shadow.transform;
            shadowRect.SetSiblingIndex(rect.GetSiblingIndex());
            shadowRect.anchorMin = rect.anchorMin;
            shadowRect.anchorMax = rect.anchorMax;
            shadowRect.pivot = rect.pivot;
            shadowRect.sizeDelta = rect.sizeDelta;
            shadowRect.offsetMin = rect.offsetMin + new Vector2(0f, -drop);
            shadowRect.offsetMax = rect.offsetMax + new Vector2(0f, -drop);
            return shadow;
        }

        public static float Width(TMP_Text text) => text.GetPreferredValues(text.text, 10000f, 10000f).x;

        // ---- drawn icons --------------------------------------------------------------------------

        /// The green round tick of "Went great" (20 × 20 in the design).
        public static Sprite Tick() => Draw("tick", 80, 20f, (x, y) =>
        {
            float circle = Edge(9f - Distance(x, y, 10f, 10f));
            float stroke = Mathf.Min(Segment(x, y, 5.5f, 10.4f, 8.5f, 13.4f), Segment(x, y, 8.5f, 13.4f, 14.5f, 7f));
            float tick = Edge(1.3f - stroke);
            Color c = Color.Lerp((Color)Go, Color.white, tick);
            c.a = circle;
            return c;
        });

        /// The turning arrow of "Play again" (22 × 22), white.
        public static Sprite Replay() => Draw("replay", 88, 22f, (x, y) =>
        {
            float angle = Mathf.Atan2(y - 11f, x - 11f) * Mathf.Rad2Deg;
            if (angle < 0f) angle += 360f;
            float arc = angle <= 314.4f
                ? Mathf.Abs(Distance(x, y, 11f, 11f) - 7f)
                : Mathf.Min(Distance(x, y, 18f, 11f), Distance(x, y, 15.9f, 6f));
            float arrow = Mathf.Min(Segment(x, y, 16.5f, 1.8f, 16.5f, 6.4f), Segment(x, y, 16.5f, 6.4f, 11.9f, 6.4f));
            float d = Mathf.Min(arc, arrow);
            return new Color(1f, 1f, 1f, Edge(1.6f - d));
        });

        /// The 12 rays behind the stars of a Perfect wave (220 × 220), gold.
        public static Sprite Rays() => Draw("rays", 256, 220f, (x, y) =>
        {
            float dx = x - 110f, dy = y - 110f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r > 110f || r < 0.01f) return Color.clear;
            float a = Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg;          // 0 = up, clockwise
            float local = Mathf.Repeat(a + 15f, 30f) - 15f;           // angle from the nearest ray
            float halfWidth = 7f * r / 110f;                          // the triangle widens to 14 px at the edge
            float side = Mathf.Abs(Mathf.Sin(local * Mathf.Deg2Rad) * r);
            Color c = Gold;
            c.a = Edge(halfWidth - side);
            return c;
        });

        /// A horizontal gradient of one colour, alpha from the stops (position 0–1, alpha).
        public static Sprite Gradient(string key, Color color, params Vector2[] stops)
        {
            if (Drawn.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            const int width = 256;
            var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int i = 0; i < width; i++)
            {
                float t = i / (width - 1f);
                float alpha = stops[stops.Length - 1].y;
                for (int s = 1; s < stops.Length; s++)
                {
                    if (t > stops[s].x) continue;
                    alpha = Mathf.Lerp(stops[s - 1].y, stops[s].y, Mathf.InverseLerp(stops[s - 1].x, stops[s].x, t));
                    break;
                }
                texture.SetPixel(i, 0, new Color(color.r, color.g, color.b, alpha));
            }
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = key;
            Drawn[key] = sprite;
            return sprite;
        }

        /// Draws a sprite of `pixels` size from a shader in design units (0..units, y down).
        private static Sprite Draw(string key, int pixels, float units, Func<float, float, Color> shader)
        {
            if (Drawn.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var colors = new Color[pixels * pixels];
            float step = units / pixels;
            for (int py = 0; py < pixels; py++)
            for (int px = 0; px < pixels; px++)
            {
                // supersample 2×2
                Color sum = Color.clear;
                for (int s = 0; s < 4; s++)
                {
                    float x = (px + 0.25f + 0.5f * (s & 1)) * step;
                    float y = units - (py + 0.25f + 0.5f * (s >> 1)) * step;
                    sum += shader(x, y);
                }
                colors[py * pixels + px] = sum / 4f;
            }
            texture.SetPixels(colors);
            texture.Apply();
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, pixels, pixels), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = key;
            Drawn[key] = sprite;
            return sprite;
        }

        /// Coverage of a signed distance in design units (positive inside), with a third of a unit of softness.
        private static float Edge(float inside) => Mathf.Clamp01(inside * 3f + 0.5f);

        private static float Distance(float x, float y, float cx, float cy)
        {
            float dx = x - cx, dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy));
            return Distance(x, y, ax + vx * t, ay + vy * t);
        }
    }
}
