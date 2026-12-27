using System;
using ResortIsland.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// The tutorial card: title, text and a button, beside the element the step points at. The element gets a
    /// pulsing frame and an arrow from the card; everything else is dimmed ("dim": false only drops the shade)
    /// and normally takes no taps. Task steps can opt into outside taps for game actions. Taps on the target
    /// go through only on a task step; on an acknowledge step only the card's button works.
    public sealed class TutorialView : MonoBehaviour, ITutorialView
    {
        private const float CardWidth = 300f;
        private const float Padding = 16f;
        private const float Margin = 12f;
        private const float FramePadding = 7f;
        private const float FrameRadius = 11f;
        private const float FrameWidth = 3f;
        private const float ArrowSize = 36f;
        private const float ArrowGap = 56f; // free space between the card and the target, the arrow sits in it
        private const int ShapeDetail = 4; // the shapes are drawn at 4x, like GuestNeedsKit
        private const float TapGuard = 0.35f;
        private static readonly Color Dim = new Color(0.05f, 0.08f, 0.12f, 0.45f);
        private static readonly Color Glow = Hex(0xFFC93C);

        private Canvas canvas;
        private RectTransform full;
        private RectTransform area;
        private readonly RectTransform[] dims = new RectTransform[4];
        private readonly Image[] dimImages = new Image[4];
        private RectTransform holeBlock;
        private RectTransform frame;
        private Image frameImage;
        private RectTransform arrow;
        private RectTransform holeCorners;
        private static Sprite holeSprite;
        private RectTransform card;
        private TextMeshProUGUI title;
        private TextMeshProUGUI body;
        private RectTransform button;
        private Image buttonImage;
        private TextMeshProUGUI buttonText;

        private TutorialStep step;
        private Action acknowledge;
        private float shownAt;

        public static TutorialView Create()
        {
            var go = new GameObject("Tutorial View");
            var view = go.AddComponent<TutorialView>();
            view.Build();
            return view;
        }

        public void Show(TutorialStep shown, Action onAcknowledge)
        {
            step = shown;
            acknowledge = onAcknowledge;
            title.text = shown.Title ?? string.Empty;
            body.text = shown.Body ?? string.Empty;
            button.gameObject.SetActive(shown.HasButton);
            buttonText.text = string.IsNullOrEmpty(shown.Button) ? "OK" : shown.Button;
            // "Next" stays affirmative even when it lets the player skip an optional task.
            bool nextButton = string.Equals(shown.Button, "Next", StringComparison.OrdinalIgnoreCase);
            SetShape(buttonImage, shown.IsAcknowledge || nextButton ? Green : Muted, Ink, 10f, 2.5f);
            // "dim": false only takes the shade away; task steps opt in separately to outside taps
            foreach (Image dim in dimImages) dim.color = shown.Dim ? Dim : Color.clear;
            foreach (Image dim in dimImages) dim.raycastTarget = !shown.AllowOutsideTaps;
            LayoutCard();
            shownAt = Time.unscaledTime;
            canvas.enabled = true;
            Arrange();
        }

        public void Hide()
        {
            step = null;
            acknowledge = null;
            if (canvas != null) canvas.enabled = false;
        }

        public void Dispose()
        {
            if (this != null) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void LateUpdate()
        {
            if (step == null || canvas == null || !canvas.enabled) return;
            Arrange();
            float t = Time.unscaledTime - shownAt;
            frameImage.color = new Color(1f, 1f, 1f, 0.825f + 0.175f * Mathf.Sin(t * 4f));
            float pop = Mathf.Clamp01(t / 0.18f);
            card.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, 1f - (1f - pop) * (1f - pop));
        }

        private void Tapped()
        {
            // a double tap must not skip the next step as well; the card has to be there for a moment first
            if (Time.unscaledTime - shownAt < TapGuard) return;
            Action callback = acknowledge;
            callback?.Invoke();
        }

        // the dim around the target, the frame on it and the card in the free space beside it
        private void Arrange()
        {
            Rect bounds = full.rect;
            float width = bounds.width, height = bounds.height;

            Rect hole = Rect.zero;
            bool hasTarget = false;
            if (TutorialTargets.TryGet(step.Target, out RectTransform[] targets))
            {
                foreach (RectTransform target in targets)
                {
                    if (!target.gameObject.activeInHierarchy) continue;
                    Rect rect = TargetRect(target, full);
                    hole = hasTarget ? Rect.MinMaxRect(Mathf.Min(hole.xMin, rect.xMin), Mathf.Min(hole.yMin, rect.yMin),
                        Mathf.Max(hole.xMax, rect.xMax), Mathf.Max(hole.yMax, rect.yMax)) : rect;
                    hasTarget = true;
                }
            }
            if (hasTarget)
            {
                hole = Rect.MinMaxRect(Mathf.Max(2f, hole.xMin - FramePadding), Mathf.Max(2f, hole.yMin - FramePadding),
                    Mathf.Min(width - 2f, hole.xMax + FramePadding), Mathf.Min(height - 2f, hole.yMax + FramePadding));
            }

            frame.gameObject.SetActive(hasTarget);
            holeCorners.gameObject.SetActive(hasTarget && step.Dim);
            holeBlock.gameObject.SetActive(hasTarget && step.IsAcknowledge);
            if (hasTarget)
            {
                SetTopLeft(frame, hole.xMin, hole.yMin, hole.width, hole.height);
                SetTopLeft(holeCorners, hole.xMin, hole.yMin, hole.width, hole.height);
                SetTopLeft(holeBlock, hole.xMin, hole.yMin, hole.width, hole.height);
                // above, below, left and right of the hole
                SetTopLeft(dims[0], 0f, 0f, width, Mathf.Max(0f, hole.yMin));
                SetTopLeft(dims[1], 0f, hole.yMax, width, Mathf.Max(0f, height - hole.yMax));
                SetTopLeft(dims[2], 0f, hole.yMin, Mathf.Max(0f, hole.xMin), hole.height);
                SetTopLeft(dims[3], hole.xMax, hole.yMin, Mathf.Max(0f, width - hole.xMax), hole.height);
            }
            else
            {
                SetTopLeft(dims[0], 0f, 0f, width, height);
                for (int i = 1; i < dims.Length; i++) SetTopLeft(dims[i], 0f, 0f, 0f, 0f);
            }

            // the card is laid out in the safe area: the hole in the safe area's coordinates
            Rect safe = TargetRect(area, full);
            Rect holeInSafe = new Rect(hole.x - safe.xMin, hole.y - safe.yMin, hole.width, hole.height);
            Vector2 topLeft = CardPlace(hasTarget, holeInSafe, area.rect.width, area.rect.height, card.sizeDelta.y);
            topLeft.y = Mathf.Clamp(topLeft.y + step.CardOffsetY, Margin,
                Mathf.Max(Margin, area.rect.height - card.sizeDelta.y - Margin));
            card.anchoredPosition = new Vector2(topLeft.x + CardWidth * 0.5f, -(topLeft.y + card.sizeDelta.y * 0.5f));

            PlaceArrow(hasTarget, hole, safe);
        }

        // The arrow sits between the card and the target and points at the target. It bobs a little, like the
        // arrow over a free building site. Without room for it (the card is centred) it is hidden.
        private void PlaceArrow(bool hasTarget, Rect hole, Rect safe)
        {
            arrow.gameObject.SetActive(false);
            if (!hasTarget) return;

            // the card in the coordinates of the whole screen (top-left corner, y down)
            float cardCenterX = card.anchoredPosition.x + safe.xMin;
            float cardCenterY = -card.anchoredPosition.y + safe.yMin;
            Rect cardRect = new Rect(cardCenterX - CardWidth * 0.5f, cardCenterY - card.sizeDelta.y * 0.5f,
                CardWidth, card.sizeDelta.y);

            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 4f;
            float half = ArrowSize * 0.5f;
            Vector2 center;
            float angle;
            if (cardRect.yMax <= hole.yMin)
            {
                // the card is above the target: the arrow points down
                center = new Vector2(Mathf.Clamp(hole.center.x, cardRect.xMin + half, cardRect.xMax - half), hole.yMin - 8f - half + bob);
                angle = 180f;
            }
            else if (cardRect.yMin >= hole.yMax)
            {
                // the card is below the target: the arrow points up
                center = new Vector2(Mathf.Clamp(hole.center.x, cardRect.xMin + half, cardRect.xMax - half), hole.yMax + 8f + half - bob);
                angle = 0f;
            }
            else if (cardRect.xMax <= hole.xMin)
            {
                // the card is left of the target: the arrow points right
                center = new Vector2(hole.xMin - 8f - half + bob, Mathf.Clamp(hole.center.y, cardRect.yMin + half, cardRect.yMax - half));
                angle = -90f;
            }
            else if (cardRect.xMin >= hole.xMax)
            {
                // the card is right of the target: the arrow points left
                center = new Vector2(hole.xMax + 8f + half - bob, Mathf.Clamp(hole.center.y, cardRect.yMin + half, cardRect.yMax - half));
                angle = 90f;
            }
            else
            {
                return;
            }

            arrow.anchoredPosition = new Vector2(center.x, -center.y);
            arrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            arrow.gameObject.SetActive(true);
        }

        // The card goes beside the target, never over it, with room for the arrow between them: above a target
        // at the bottom (the bar), below a small one at the top (the stats), else left of it if there is room
        // (the Guest needs panel), else above, below or right; centred without a target.
        private static Vector2 CardPlace(bool hasTarget, Rect hole, float width, float height, float cardHeight)
        {
            float centredX = Mathf.Max(Margin, (width - CardWidth) * 0.5f);
            float centredY = Mathf.Max(Margin, (height - cardHeight) * 0.5f);
            if (!hasTarget) return new Vector2(centredX, centredY);

            float besideX = Mathf.Clamp(hole.center.x - CardWidth * 0.5f, Margin, Mathf.Max(Margin, width - CardWidth - Margin));
            bool fitsAbove = hole.yMin >= cardHeight + Margin + ArrowGap;
            bool fitsBelow = height - hole.yMax >= cardHeight + Margin + ArrowGap;
            // a target at the bottom (the bar) gets the card above it, one at the top (the stats) below it
            if (hole.center.y > height * 2f / 3f && fitsAbove)
                return new Vector2(besideX, hole.yMin - ArrowGap - cardHeight);
            if (hole.center.y < height / 3f && hole.height < height / 3f && fitsBelow)
                return new Vector2(besideX, hole.yMax + ArrowGap);
            if (hole.xMin >= CardWidth + 2f * ArrowGap)
                return new Vector2((hole.xMin - CardWidth) * 0.5f, centredY);
            if (fitsAbove)
                return new Vector2(besideX, hole.yMin - ArrowGap - cardHeight);
            if (fitsBelow)
                return new Vector2(besideX, hole.yMax + ArrowGap);
            if (width - hole.xMax >= CardWidth + 2f * ArrowGap)
                return new Vector2(hole.xMax + (width - hole.xMax - CardWidth) * 0.5f, centredY);
            return new Vector2(centredX, centredY);
        }

        // the target's rectangle in the reference rect (of this canvas), measured from its top-left corner (y down)
        private Rect TargetRect(RectTransform target, RectTransform reference)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Canvas targetCanvas = target.GetComponentInParent<Canvas>();
            Camera cam = targetCanvas != null && targetCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? targetCanvas.worldCamera : null;
            Camera ownCamera = canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            foreach (Vector3 corner in corners)
            {
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corner);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(reference, screen, ownCamera, out Vector2 local);
                // local is from the reference's pivot; turn it into top-left, y down
                float x = local.x + reference.rect.width * reference.pivot.x;
                float y = reference.rect.height * (1f - reference.pivot.y) - local.y;
                xMin = Mathf.Min(xMin, x); xMax = Mathf.Max(xMax, x);
                yMin = Mathf.Min(yMin, y); yMax = Mathf.Max(yMax, y);
            }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        // 9-sliced: white outside a rounded rectangle of this corner radius (px), clear inside. Laid over the
        // hole and tinted with the dim colour it fills the hole's corners, matching the frame's outer edge
        // (UiShapes.Panel draws the frame the same way).
        private static Sprite HoleSprite(int radius)
        {
            if (holeSprite != null) return holeSprite;
            int border = radius + 2;
            int size = border * 2 + 4;
            // the arc sits 2 px further in than the frame's edge (under its line), so the outer texels stay
            // solid and texture filtering leaves no light seam where the hole meets the dim around it
            float half = size * 0.5f, extent = half - 3f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // signed distance to the rounded rectangle, > 0 outside
                    float qx = Mathf.Abs(x + 0.5f - half) - (extent - radius);
                    float qy = Mathf.Abs(y + 0.5f - half) - (extent - radius);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f + d));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "Tutorial Hole"
            };
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            holeSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            holeSprite.name = "Tutorial Hole";
            return holeSprite;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void LayoutCard()
        {
            float textWidth = CardWidth - 2f * Padding;
            float bodyHeight = body.GetPreferredValues(body.text, textWidth, 0f).y;
            body.rectTransform.sizeDelta = new Vector2(textWidth, bodyHeight + 4f);
            float buttonTop = 44f + bodyHeight + 14f;
            button.anchoredPosition = new Vector2(CardWidth - Padding - button.sizeDelta.x, -buttonTop);
            float height = step != null && !step.IsAcknowledge ? buttonTop : buttonTop + button.sizeDelta.y + Padding;
            card.sizeDelta = new Vector2(CardWidth, height);
        }

        private void Build()
        {
            canvas = NewCanvas("Tutorial Canvas", 50);
            // the dim and the blockers cover the whole screen (a notch's strip too); the card stays in the safe area
            full = NewRect("Screen", canvas.transform);
            Stretch(full);
            area = SafeArea(canvas.transform);

            for (int i = 0; i < dims.Length; i++)
            {
                dims[i] = At("Dim " + i, full, 0f, 0f, 0f, 0f);
                dimImages[i] = dims[i].gameObject.AddComponent<Image>();
                dimImages[i].color = Dim;
                dimImages[i].raycastTarget = true; // only the target takes taps, even when nothing is dimmed
            }

            // over the target on a step that only explains it: the target is shown, not pressed
            holeBlock = At("Hole Block", full, 0f, 0f, 0f, 0f);
            holeBlock.gameObject.AddComponent<Image>().color = Color.clear;

            // the dim's rounded corners inside the hole, so the hole has the frame's shape
            holeCorners = At("Hole Corners", full, 0f, 0f, 0f, 0f);
            Image corners = holeCorners.gameObject.AddComponent<Image>();
            corners.sprite = HoleSprite(Mathf.RoundToInt((FrameRadius + FrameWidth) * ShapeDetail));
            corners.type = Image.Type.Sliced;
            corners.fillCenter = false;
            corners.pixelsPerUnitMultiplier = ShapeDetail;
            corners.color = Dim;
            corners.raycastTarget = false; // taps on the target go through

            frame = At("Frame", full, 0f, 0f, 0f, 0f);
            frameImage = Shape(frame, new Color(1f, 1f, 1f, 0f), Glow, FrameRadius, FrameWidth);

            // the arrow from the card to the target (the same glyph as the arrow over a free building site)
            arrow = NewRect("Arrow", full);
            arrow.anchorMin = arrow.anchorMax = new Vector2(0f, 1f);
            arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);
            Image arrowImage = arrow.gameObject.AddComponent<Image>();
            arrowImage.sprite = UiShapes.Glyph(UiGlyph.ArrowUp);
            arrowImage.color = Glow;
            arrowImage.raycastTarget = false;
            arrow.gameObject.SetActive(false);

            card = NewRect("Card", area);
            card.anchorMin = card.anchorMax = new Vector2(0f, 1f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(CardWidth, 120f);
            RectTransform shadow = NewRect("Shadow", card);
            Stretch(shadow, 0f, 4f, 0f, -4f);
            Shape(shadow, Ink, Ink, 14f, 0f);
            RectTransform face = NewRect("Face", card);
            Stretch(face);
            Shape(face, Cream, Ink, 14f, 3f, true);

            title = Label(face, "Title", FontWeight.ExtraBold, 17f, Ink, Padding, 16f, CardWidth - 2f * Padding);
            body = Label(face, "Body", FontWeight.Bold, 12.5f, Ink, Padding, 46f, CardWidth - 2f * Padding);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 6f;
            Place(body.rectTransform, Padding, 44f, CardWidth - 2f * Padding, 40f);

            button = At("Button", face, 0f, 0f, 120f, 34f);
            buttonImage = Shape(button, Green, Ink, 10f, 2.5f, true);
            buttonText = Label(button, "Text", FontWeight.ExtraBold, 14f, White, 0f, 12f, 120f, TextAlignmentOptions.Top);
            Button press = button.gameObject.AddComponent<Button>();
            press.targetGraphic = buttonImage;
            press.transition = Selectable.Transition.None;
            press.onClick.AddListener(Tapped);

            canvas.enabled = false;
        }
    }
}