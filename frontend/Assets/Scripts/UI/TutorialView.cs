using System;
using System.Collections.Generic;
using ResortIsland.Tutorial;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// The tutorial card: title, text and a button, beside the targets the step points at. Each target gets a
    /// pulsing frame and an arrow from the card; everything else is dimmed ("dim": false only drops the shade)
    /// and normally takes no taps. Task steps can opt into outside taps for game actions. Taps on the targets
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
        private RectTransform dimLayer;
        private RectTransform targetLayer;
        private readonly List<RectTransform> dims = new List<RectTransform>();
        private readonly List<Image> dimImages = new List<Image>();
        private readonly List<RectTransform> holeBlocks = new List<RectTransform>();
        private readonly List<RectTransform> frames = new List<RectTransform>();
        private readonly List<Image> frameImages = new List<Image>();
        private readonly List<RectTransform> arrows = new List<RectTransform>();
        private readonly List<RectTransform> holeCorners = new List<RectTransform>();
        private readonly List<Rect> targetHoles = new List<Rect>();
        private readonly List<Rect> dimRects = new List<Rect>();
        private readonly List<float> dimBoundaries = new List<float>();
        private readonly List<Vector2> openRanges = new List<Vector2>();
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
            Color frameColor = new Color(1f, 1f, 1f, 0.825f + 0.175f * Mathf.Sin(t * 4f));
            foreach (Image image in frameImages)
                if (image.gameObject.activeSelf) image.color = frameColor;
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

        // The dim leaves a clear hole around every target; each target gets its own frame and pointer.
        private void Arrange()
        {
            Rect bounds = full.rect;
            float width = bounds.width, height = bounds.height;

            List<Rect> holes = targetHoles;
            holes.Clear();
            if (TutorialTargets.TryGet(step.Target, out RectTransform[] targets))
            {
                foreach (RectTransform target in targets)
                {
                    if (!target.gameObject.activeInHierarchy) continue;
                    holes.Add(TargetRect(target, full));
                }
            }
            if (TutorialTargets.TryGetWorld(step.Target, out Renderer[] renderers))
            {
                foreach (Renderer renderer in renderers)
                {
                    if (renderer == null || !renderer.gameObject.activeInHierarchy) continue;
                    holes.Add(TargetRect(renderer, full));
                }
            }
            for (int i = 0; i < holes.Count; i++)
            {
                holes[i] = ExpandTargetRect(holes[i], width, height);
            }

            EnsureTargetVisuals(holes.Count);
            for (int i = 0; i < holes.Count; i++)
            {
                Rect hole = holes[i];
                frames[i].gameObject.SetActive(true);
                holeCorners[i].gameObject.SetActive(step.Dim);
                holeBlocks[i].gameObject.SetActive(step.IsAcknowledge);
                SetTopLeft(frames[i], hole.xMin, hole.yMin, hole.width, hole.height);
                SetTopLeft(holeCorners[i], hole.xMin, hole.yMin, hole.width, hole.height);
                SetTopLeft(holeBlocks[i], hole.xMin, hole.yMin, hole.width, hole.height);
            }
            for (int i = holes.Count; i < frames.Count; i++)
            {
                frames[i].gameObject.SetActive(false);
                holeCorners[i].gameObject.SetActive(false);
                holeBlocks[i].gameObject.SetActive(false);
                arrows[i].gameObject.SetActive(false);
            }

            BuildDimRects(width, height, holes, dimRects, dimBoundaries, openRanges);
            EnsureDimRects(dimRects.Count);
            for (int i = 0; i < dimRects.Count; i++)
            {
                Rect rect = dimRects[i];
                dims[i].gameObject.SetActive(true);
                dimImages[i].color = step.Dim ? Dim : Color.clear;
                dimImages[i].raycastTarget = !step.AllowOutsideTaps;
                SetTopLeft(dims[i], rect.xMin, rect.yMin, rect.width, rect.height);
            }
            for (int i = dimRects.Count; i < dims.Count; i++)
                dims[i].gameObject.SetActive(false);

            Rect envelope = holes.Count == 0 ? Rect.zero : holes[0];
            for (int i = 1; i < holes.Count; i++)
                envelope = Rect.MinMaxRect(Mathf.Min(envelope.xMin, holes[i].xMin),
                    Mathf.Min(envelope.yMin, holes[i].yMin), Mathf.Max(envelope.xMax, holes[i].xMax),
                    Mathf.Max(envelope.yMax, holes[i].yMax));

            // the card is laid out in the safe area: the envelope in safe-area coordinates
            Rect safe = TargetRect(area, full);
            Rect envelopeInSafe = new Rect(envelope.x - safe.xMin, envelope.y - safe.yMin,
                envelope.width, envelope.height);
            Vector2 topLeft = CardPlace(holes.Count > 0, envelopeInSafe,
                area.rect.width, area.rect.height, card.sizeDelta.y);
            topLeft.x = Mathf.Clamp(topLeft.x + step.CardOffsetX, Margin,
                Mathf.Max(Margin, area.rect.width - CardWidth - Margin));
            topLeft.y = Mathf.Clamp(topLeft.y + step.CardOffsetY, Margin,
                Mathf.Max(Margin, area.rect.height - card.sizeDelta.y - Margin));
            card.anchoredPosition = new Vector2(topLeft.x + CardWidth * 0.5f, -(topLeft.y + card.sizeDelta.y * 0.5f));

            if (TutorialTargets.TryGetPointerTarget(step.Target, out RectTransform pointerUi,
                out Renderer pointerWorld, out bool aboveTarget))
            {
                foreach (RectTransform arrow in arrows)
                    arrow.gameObject.SetActive(false);

                Rect pointerRect = Rect.zero;
                bool hasPointerRect = false;
                if (pointerUi != null && pointerUi.gameObject.activeInHierarchy)
                {
                    pointerRect = TargetRect(pointerUi, full);
                    hasPointerRect = true;
                }
                else if (pointerWorld != null && pointerWorld.gameObject.activeInHierarchy)
                {
                    pointerRect = TargetRect(pointerWorld, full);
                    hasPointerRect = true;
                }
                if (hasPointerRect && arrows.Count > 0)
                {
                    pointerRect = ExpandTargetRect(pointerRect, width, height);
                    if (aboveTarget)
                        PlaceArrowAboveTarget(arrows[0], pointerRect);
                    else
                        PlaceArrow(arrows[0], pointerRect, safe);
                }
            }
            else
            {
                for (int i = 0; i < holes.Count; i++)
                    PlaceArrow(arrows[i], holes[i], safe);
            }
        }

        private static Rect ExpandTargetRect(Rect rect, float width, float height)
            => Rect.MinMaxRect(Mathf.Clamp(rect.xMin - FramePadding, 2f, width - 2f),
                Mathf.Clamp(rect.yMin - FramePadding, 2f, height - 2f),
                Mathf.Clamp(rect.xMax + FramePadding, 2f, width - 2f),
                Mathf.Clamp(rect.yMax + FramePadding, 2f, height - 2f));

        private void PlaceArrowAboveTarget(RectTransform targetArrow, Rect target)
        {
            float half = ArrowSize * 0.5f;
            float y = target.yMin - half - 8f + Mathf.Sin(Time.unscaledTime * 5f) * 4f;
            float angle = 180f;
            if (y < half)
            {
                y = target.yMax + half + 8f;
                angle = 0f;
            }
            targetArrow.anchoredPosition = new Vector2(
                Mathf.Clamp(target.center.x, half, full.rect.width - half),
                -Mathf.Clamp(y, half, full.rect.height - half));
            targetArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            targetArrow.gameObject.SetActive(true);
        }

        // The arrow sits between the card and target when possible, and falls back to the nearest clear edge.
        private void PlaceArrow(RectTransform targetArrow, Rect hole, Rect safe)
        {
            targetArrow.gameObject.SetActive(false);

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
                PlaceArrowBesideTarget(targetArrow, hole, cardRect);
                return;
            }

            targetArrow.anchoredPosition = new Vector2(center.x, -center.y);
            targetArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
            targetArrow.gameObject.SetActive(true);
        }

        private void PlaceArrowBesideTarget(RectTransform targetArrow, Rect hole, Rect cardRect)
        {
            float half = ArrowSize * 0.5f;
            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 4f;
            float width = full.rect.width, height = full.rect.height;
            Vector2[] centers =
            {
                new Vector2(hole.center.x, Mathf.Clamp(hole.yMin - half - 8f + bob, half, height - half)),
                new Vector2(hole.center.x, Mathf.Clamp(hole.yMax + half + 8f - bob, half, height - half)),
                new Vector2(Mathf.Clamp(hole.xMin - half - 8f + bob, half, width - half), hole.center.y),
                new Vector2(Mathf.Clamp(hole.xMax + half + 8f - bob, half, width - half), hole.center.y)
            };
            float[] angles = { 180f, 0f, -90f, 90f };
            float[] room = { hole.yMin, height - hole.yMax, hole.xMin, width - hole.xMax };
            int best = -1;
            float bestRoom = float.NegativeInfinity;
            for (int i = 0; i < centers.Length; i++)
            {
                Rect arrowRect = new Rect(centers[i].x - half, centers[i].y - half, ArrowSize, ArrowSize);
                if (arrowRect.Overlaps(cardRect)) continue;
                if (room[i] > bestRoom)
                {
                    best = i;
                    bestRoom = room[i];
                }
            }
            if (best < 0)
                best = Array.IndexOf(room, Mathf.Max(room));

            targetArrow.anchoredPosition = new Vector2(centers[best].x, -centers[best].y);
            targetArrow.localRotation = Quaternion.Euler(0f, 0f, angles[best]);
            targetArrow.gameObject.SetActive(true);
        }

        private void EnsureDimRects(int count)
        {
            while (dims.Count < count)
            {
                RectTransform rect = At("Dim " + dims.Count, dimLayer, 0f, 0f, 0f, 0f);
                Image image = rect.gameObject.AddComponent<Image>();
                image.color = Dim;
                image.raycastTarget = true;
                dims.Add(rect);
                dimImages.Add(image);
            }
        }

        private void EnsureTargetVisuals(int count)
        {
            while (frames.Count < count)
            {
                int index = frames.Count;
                RectTransform block = At("Hole Block " + index, targetLayer, 0f, 0f, 0f, 0f);
                block.gameObject.AddComponent<Image>().color = Color.clear;
                holeBlocks.Add(block);

                RectTransform corners = At("Hole Corners " + index, targetLayer, 0f, 0f, 0f, 0f);
                Image cornerImage = corners.gameObject.AddComponent<Image>();
                cornerImage.sprite = HoleSprite(Mathf.RoundToInt((FrameRadius + FrameWidth) * ShapeDetail));
                cornerImage.type = Image.Type.Sliced;
                cornerImage.fillCenter = false;
                cornerImage.pixelsPerUnitMultiplier = ShapeDetail;
                cornerImage.color = Dim;
                cornerImage.raycastTarget = false;
                holeCorners.Add(corners);

                RectTransform frame = At("Frame " + index, targetLayer, 0f, 0f, 0f, 0f);
                frameImages.Add(Shape(frame, new Color(1f, 1f, 1f, 0f), Glow, FrameRadius, FrameWidth));
                frames.Add(frame);

                RectTransform arrow = NewRect("Arrow " + index, targetLayer);
                arrow.anchorMin = arrow.anchorMax = new Vector2(0f, 1f);
                arrow.pivot = new Vector2(0.5f, 0.5f);
                arrow.sizeDelta = new Vector2(ArrowSize, ArrowSize);
                Image arrowImage = arrow.gameObject.AddComponent<Image>();
                arrowImage.sprite = UiShapes.Glyph(UiGlyph.ArrowUp);
                arrowImage.color = Glow;
                arrowImage.raycastTarget = false;
                arrow.gameObject.SetActive(false);
                arrows.Add(arrow);
            }
        }

        private static void BuildDimRects(float width, float height, List<Rect> holes,
            List<Rect> result, List<float> boundaries, List<Vector2> openRanges)
        {
            result.Clear();
            boundaries.Clear();
            boundaries.Add(0f);
            boundaries.Add(width);
            foreach (Rect hole in holes)
            {
                boundaries.Add(hole.xMin);
                boundaries.Add(hole.xMax);
            }
            boundaries.Sort();
            for (int i = boundaries.Count - 1; i > 0; i--)
                if (Mathf.Approximately(boundaries[i], boundaries[i - 1]))
                    boundaries.RemoveAt(i);

            for (int column = 0; column < boundaries.Count - 1; column++)
            {
                float xMin = boundaries[column], xMax = boundaries[column + 1];
                if (xMax <= xMin) continue;

                openRanges.Clear();
                foreach (Rect hole in holes)
                    if (hole.xMin <= xMin && hole.xMax >= xMax)
                        openRanges.Add(new Vector2(hole.yMin, hole.yMax));
                openRanges.Sort((a, b) => a.x.CompareTo(b.x));

                float y = 0f;
                foreach (Vector2 range in openRanges)
                {
                    if (range.x > y)
                        result.Add(new Rect(xMin, y, xMax - xMin, range.x - y));
                    y = Mathf.Max(y, range.y);
                }
                if (y < height)
                    result.Add(new Rect(xMin, y, xMax - xMin, height - y));
            }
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

        private Rect TargetRect(Renderer target, RectTransform reference)
        {
            Bounds bounds = target.bounds;
            Camera targetCamera = Camera.main;
            Camera ownCamera = canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
            for (int z = 0; z < 2; z++)
            {
                Vector3 corner = new Vector3(
                    x == 0 ? bounds.min.x : bounds.max.x,
                    y == 0 ? bounds.min.y : bounds.max.y,
                    z == 0 ? bounds.min.z : bounds.max.z);
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(targetCamera, corner);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(reference, screen, ownCamera, out Vector2 local);
                float px = local.x + reference.rect.width * reference.pivot.x;
                float py = reference.rect.height * (1f - reference.pivot.y) - local.y;
                xMin = Mathf.Min(xMin, px);
                xMax = Mathf.Max(xMax, px);
                yMin = Mathf.Min(yMin, py);
                yMax = Mathf.Max(yMax, py);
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
            float height = step != null && step.HasButton
                ? buttonTop + button.sizeDelta.y + Padding
                : buttonTop;
            card.sizeDelta = new Vector2(CardWidth, height);
        }

        private void Build()
        {
            canvas = NewCanvas("Tutorial Canvas", 50);
            // the dim and the blockers cover the whole screen (a notch's strip too); the card stays in the safe area
            full = NewRect("Screen", canvas.transform);
            Stretch(full);
            dimLayer = NewRect("Dim Layer", full);
            Stretch(dimLayer);
            targetLayer = NewRect("Target Layer", full);
            Stretch(targetLayer);
            area = SafeArea(canvas.transform);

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