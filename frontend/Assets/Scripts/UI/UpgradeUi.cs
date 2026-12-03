using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ResortIsland.UI
{
    /// Small builders for the code-built upgrade screens (the same look as BuildModeHud: landscape
    /// reference 1688 x 780, procedural UiShapes panels with the dark outline).
    internal static class UpgradeUi
    {
        public static readonly Vector2 ReferenceResolution = new Vector2(1688f, 780f);

        // the palette of the clickable prototype (build doc S1–S9)
        public static readonly Color Ink = new Color32(0x16, 0x30, 0x3A, 0xFF);
        public static readonly Color Muted = new Color32(0x58, 0x73, 0x80, 0xFF);
        public static readonly Color Paper = Color.white;
        public static readonly Color Panel = new Color32(0xD8, 0xF1, 0xFA, 0xFF);
        public static readonly Color Line = new Color32(0xCB, 0xDD, 0xE1, 0xFF);
        public static readonly Color Cta = new Color32(0xFF, 0x7A, 0x3D, 0xFF);
        public static readonly Color CtaInk = new Color32(0x4A, 0x24, 0x10, 0xFF);
        public static readonly Color CtaSoft = new Color32(0xFF, 0xE2, 0xD2, 0xFF);
        public static readonly Color Good = new Color32(0x17, 0xAD, 0x78, 0xFF);
        public static readonly Color GoodSoft = new Color32(0xDF, 0xF5, 0xEC, 0xFF);
        public static readonly Color Warn = new Color32(0xEE, 0xA2, 0x1B, 0xFF);
        public static readonly Color WarnSoft = new Color32(0xFF, 0xF6, 0xE0, 0xFF);
        public static readonly Color Ghost = new Color32(0xF2, 0xF7, 0xF8, 0xFF);
        public static readonly Color Dim = new Color(0.055f, 0.106f, 0.125f, 0.55f);

        public static Canvas NewCanvas(string name, Transform parent, int sortingOrder)
        {
            var canvasObject = new GameObject(name);
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            UiScale.Apply(scaler);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// A rect hung from the top-left corner of its parent at (x, y) going right and down.
        public static RectTransform TopLeft(string name, Transform parent, float x, float y, float width, float height)
        {
            RectTransform rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        public static Image Fill(RectTransform rect, Color fill, Color outline, int radius, int outlineWidth, bool raycast = false)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = UiShapes.Panel(fill, outline, radius, outlineWidth);
            image.type = Image.Type.Sliced;
            image.raycastTarget = raycast;
            return image;
        }

        public static Image Icon(RectTransform rect, Sprite sprite, Color tint)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = tint;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        public static TMP_Text Text(RectTransform rect, string value, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool bold = true, bool wrap = false)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// A beveled button (UiShapes.Button) with a label and an optional icon after it.
        public static Button Button(RectTransform rect, Color fill, Color textColor, string label, float textSize,
            UnityAction onClick, out TMP_Text text)
        {
            Image body = rect.gameObject.AddComponent<Image>();
            body.sprite = UiShapes.Button(fill, 22, 5);
            body.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            rect.gameObject.AddComponent<UiPress>();

            RectTransform labelRect = NewRect("Label", rect);
            Stretch(labelRect, 16f, 6f, 16f, 0f);
            text = Text(labelRect, label, textSize, textColor, TextAlignmentOptions.Center);
            return button;
        }

        /// The close X in the top-right corner of a panel.
        public static Button CloseButton(RectTransform rect, UnityAction onClick)
        {
            Image body = rect.gameObject.AddComponent<Image>();
            body.sprite = UiShapes.Panel(Ghost, Ink, 22, 4);
            body.type = Image.Type.Sliced;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            rect.gameObject.AddComponent<UiPress>();

            RectTransform glyph = NewRect("X", rect);
            Stretch(glyph, 24f, 24f, 24f, 24f);
            Icon(glyph, UiShapes.Glyph(UiGlyph.Close), Ink);
            return button;
        }

        /// Coin amount with thousands separators: 1,200.
        public static string Coins(int amount) => amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
