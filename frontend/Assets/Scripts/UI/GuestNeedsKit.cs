using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortIsland.UI
{
    /// Builders for the Guest needs panel and the wave timer. Their canvases use the reference size of the
    /// design mock (856 x 405, matched by height), so every number here is a pixel of the mock. Rects hang
    /// from the top-left corner of their parent (x right, y down). Shapes are drawn at 4x and shown with
    /// pixelsPerUnitMultiplier 4, so they stay sharp on a phone.
    internal static class GuestNeedsKit
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(856f, 405f);
        private const int Detail = 4;

        // palette of the mock
        public static readonly Color Cream = Hex(0xFFF8EA);
        public static readonly Color Ink = Hex(0x26303E);
        public static readonly Color Muted = Hex(0x4D6470);
        public static readonly Color White = Color.white;
        public static readonly Color Sand = Hex(0xEAD9B8);
        public static readonly Color Green = Hex(0x3FB94A);
        public static readonly Color Orange = Hex(0xF39A3D);
        public static readonly Color OrangeSoft = Hex(0xFFF1DE);
        public static readonly Color OrangeInk = Hex(0x8A4A0C);
        public static readonly Color Red = Hex(0xE2574C);
        public static readonly Color TabBlue = Hex(0x3A8FD8);
        public static readonly Color TabShade = Hex(0x22609F);

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Color Hex(int rgb, float alpha = 1f)
            => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        /// Overlay canvas in mock pixels. It is made after UiScale scaled the scene canvases and does not
        /// call UiScale.Apply: the mock size is the size the player sees.
        public static Canvas NewCanvas(string name, int sortingOrder)
        {
            var canvasObject = new GameObject(name);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// A rect that follows the screen's safe area (notch, rounded corners).
        public static RectTransform SafeArea(Transform canvas)
        {
            RectTransform safe = NewRect("Safe Area", canvas);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            safe.gameObject.AddComponent<SafeAreaFitter>();
            return safe;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform At(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, x, y, width, height);
            return rect;
        }

        public static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void Stretch(RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// Rounded rectangle with an outline, in mock pixels (radius and outline may be fractions).
        public static Image Shape(RectTransform rect, Color fill, Color outline, float radius, float outlineWidth, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            SetShape(image, fill, outline, radius, outlineWidth);
            image.raycastTarget = raycast;
            return image;
        }

        public static void SetShape(Image image, Color fill, Color outline, float radius, float outlineWidth)
        {
            image.sprite = UiShapes.Panel(fill, outline, Mathf.RoundToInt(radius * Detail), Mathf.RoundToInt(outlineWidth * Detail));
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Detail;
            image.color = Color.white;
        }

        /// A sprite kept in its aspect, centred in the rect (Image puts a kept-aspect sprite at the pivot).
        public static Image Picture(RectTransform rect, Sprite sprite, bool raycast = false)
        {
            if (rect.anchorMin == rect.anchorMax)
            {
                Vector2 shift = (new Vector2(0.5f, 0.5f) - rect.pivot) * rect.sizeDelta;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition += shift;
            }
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = raycast;
            image.enabled = sprite != null;
            return image;
        }

        /// Text placed by its cap line: capTop is where the top of a capital letter is in the mock.
        public static TextMeshProUGUI Label(Transform parent, string name, FontWeight weight, float size, Color color,
            float x, float capTop, float width, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            TMP_FontAsset font = GameFonts.Get(weight);
            float above = CapOffset(font) * size;
            RectTransform rect = At(name, parent, x, capTop - above, width, size * 1.6f);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            text.margin = Vector4.zero;
            return text;
        }

        /// Distance from the top of a TMP text box to the cap line, per point of font size.
        private static float CapOffset(TMP_FontAsset font)
        {
            if (font == null || font.faceInfo.pointSize <= 0) return 0.3f;
            var face = font.faceInfo;
            float cap = face.capLine > 0 ? face.capLine : face.ascentLine * 0.7f;
            return Mathf.Max(0f, (face.ascentLine - cap) / face.pointSize);
        }

        /// Width the text needs at its current font and size.
        public static float Width(TextMeshProUGUI text) => text.GetPreferredValues(text.text, 9999f, 9999f).x;

        /// A cropped copy of a character frame, just the figure (see BuildMenuSkin.CharacterFigure).
        public static Sprite Figure(BuildMenuSkin.CharacterFigure figure)
        {
            if (figure == null || figure.sprite == null) return null;
            Sprite source = figure.sprite;
            string key = "fig" + source.GetInstanceID();
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            Sprite result = source;
            Vector4 box = figure.figure;
            if (!source.packed && box.z > box.x && box.w > box.y)
            {
                Rect frame = source.rect;
                float left = Mathf.Clamp(box.x, 0f, frame.width - 1f);
                float right = Mathf.Clamp(box.z, left, frame.width - 1f);
                float top = Mathf.Clamp(box.y, 0f, frame.height - 1f);
                float bottom = Mathf.Clamp(box.w, top, frame.height - 1f);
                var crop = new Rect(frame.x + left, frame.y + frame.height - 1f - bottom, right - left + 1f, bottom - top + 1f);
                result = Sprite.Create(source.texture, crop, new Vector2(0.5f, 0f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                result.name = source.name + " (figure)";
            }
            Cache[key] = result;
            return result;
        }

        /// Rounded rectangle with a dashed outline (the empty worker slot). Not sliced: made for one size.
        public static Sprite DashedBox(int width, int height, float radius, float outlineWidth, float dash, float gap, Color fill, Color outline)
        {
            string key = $"dash{width}x{height}_{radius}_{outlineWidth}_{dash}_{gap}_{ColorUtility.ToHtmlStringRGBA(fill)}{ColorUtility.ToHtmlStringRGBA(outline)}";
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

            int w = width * Detail, h = height * Detail;
            float r = radius * Detail, line = outlineWidth * Detail, dashLength = dash * Detail, gapLength = gap * Detail;
            float hx = w * 0.5f - 0.5f, hy = h * 0.5f - 0.5f;
            float ax = hx - r, ay = hy - r;
            float corner = Mathf.PI * r * 0.5f;
            float perimeter = 4f * ax + 4f * ay + 4f * corner;
            int count = Mathf.Max(1, Mathf.RoundToInt(perimeter / (dashLength + gapLength)));
            float period = perimeter / count;
            float on = period * dashLength / (dashLength + gapLength);

            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f - w * 0.5f, py = y + 0.5f - h * 0.5f;
                float d = RoundedRectDistance(px, py, hx, hy, r);
                float coverage = Mathf.Clamp01(0.5f - d);
                if (coverage <= 0f) { pixels[y * w + x] = Color.clear; continue; }

                float band = Mathf.Clamp01(-d - line + 0.5f); // 0 on the outline, 1 inside
                float along = Mathf.Repeat(PerimeterPosition(px, py, ax, ay, r, corner) + on * 0.5f, period);
                float inDash = Mathf.Clamp01(Mathf.Min(along, on - along) + 0.5f);
                Color edge = Color.Lerp(fill, outline, inDash);
                Color c = Color.Lerp(edge, fill, band);
                c.a *= coverage;
                pixels[y * w + x] = c;
            }

            Sprite sprite = CreateSprite("DashedBox", w, h, pixels);
            Cache[key] = sprite;
            return sprite;
        }

        /// White chevron pointing right (">"); rotate the image for the other directions.
        public static Sprite Chevron() => Strokes("chevron", 64, 64, 9f,
            new[] { new Vector2(22f, 12f), new Vector2(42f, 32f) }, new[] { new Vector2(42f, 32f), new Vector2(22f, 52f) });

        /// White triangle pointing up (the scroll bar arrows).
        public static Sprite Triangle()
        {
            const string key = "triangle";
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            const int size = 32;
            var pixels = new Color[size * size];
            Vector2 a = new Vector2(4f, 8f), b = new Vector2(28f, 8f), c = new Vector2(16f, 24f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Max(Side(a, b, p), Mathf.Max(Side(b, c, p), Side(c, a, p)));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
            Sprite sprite = CreateSprite("Triangle", size, size, pixels);
            Cache[key] = sprite;
            return sprite;
        }

        // ---- geometry ---------------------------------------------------------------------------

        private static Sprite Strokes(string key, int w, int h, float thickness, params Vector2[][] segments)
        {
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x + 0.5f, h - y - 0.5f); // segments are given with y down
                float d = float.MaxValue;
                foreach (Vector2[] segment in segments)
                    d = Mathf.Min(d, SegmentDistance(p, segment[0], segment[1]) - thickness * 0.5f);
                pixels[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
            }
            Sprite sprite = CreateSprite(key, w, h, pixels);
            Cache[key] = sprite;
            return sprite;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        // signed distance to the line a-b, positive on the right side (outside of a counter-clockwise triangle)
        private static float Side(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 edge = (b - a).normalized;
            return -(edge.x * (p.y - a.y) - edge.y * (p.x - a.x));
        }

        private static float RoundedRectDistance(float x, float y, float halfWidth, float halfHeight, float radius)
        {
            float qx = Mathf.Abs(x) - (halfWidth - radius);
            float qy = Mathf.Abs(y) - (halfHeight - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        // distance along the outline, clockwise from the left end of the top edge
        private static float PerimeterPosition(float x, float y, float ax, float ay, float r, float corner)
        {
            float qx = Mathf.Abs(x) - ax, qy = Mathf.Abs(y) - ay;
            float top = 2f * ax, side = 2f * ay;
            if (qx > 0f && qy > 0f)
            {
                float angle = Mathf.Atan2(qy, qx); // 0 = towards the side, pi/2 = towards the top or bottom
                if (x > 0f && y > 0f) return top + r * (Mathf.PI * 0.5f - angle);
                if (x > 0f) return top + corner + side + r * angle;
                if (y < 0f) return 2f * top + 2f * corner + side + r * (Mathf.PI * 0.5f - angle);
                return 2f * top + 3f * corner + 2f * side + r * angle;
            }
            if (qx > qy)
                return x > 0f ? top + corner + (ay - y) : 2f * top + 3f * corner + side + (y + ay);
            return y > 0f ? x + ax : top + 2f * corner + side + (ax - x);
        }

        private static Sprite CreateSprite(string name, int width, int height, Color[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
