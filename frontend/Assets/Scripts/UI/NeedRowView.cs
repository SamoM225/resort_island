using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    public class NeedRowView : MonoBehaviour
    {
        private static readonly Color Done = new Color32(0x10, 0xB9, 0x81, 255);
        private static readonly Color InProgress = new Color32(0xF5, 0x9E, 0x0B, 255);
        private static readonly Color Problem = new Color32(0xEF, 0x44, 0x44, 255);
        private static readonly Color Positive = new Color32(0x38, 0xBD, 0xF8, 255);

        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text queueText;
        [SerializeField] private RectTransform fill;
        [SerializeField] private GameObject warningIcon;
        [SerializeField] private TMP_Text warningText;

        private Image fillImage;

        public void Set(string needName, int served, int total, int queue, bool warning)
        {
            Set(needName, served, total, queue, null, warning);
        }

        public void Set(string needName, int served, int total, int queue, NeedState? state, bool queueWarning)
        {
            ApplyLayout();

            bool bottleneck = state.HasValue ? state.Value == NeedState.Bottleneck : queueWarning;
            bool recovering = state == NeedState.Recovering;
            bool satisfied = state == NeedState.Satisfied;

            if (label != null) label.text = $"{needName}  {served}/{total}";
            if (queueText != null) queueText.text = StatusText(queue, state.HasValue && bottleneck, recovering, satisfied);

            if (fill != null)
            {
                float ratio = satisfied ? 1f : (total > 0 ? Mathf.Clamp01((float)served / total) : 0f);
                fill.anchorMin = new Vector2(0f, 0f);
                fill.anchorMax = new Vector2(ratio, 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;

                if (fillImage == null) fillImage = fill.GetComponent<Image>();
                if (fillImage != null)
                    fillImage.color = FillColor(bottleneck, recovering, satisfied, served, total);
            }

            if (warningIcon != null) warningIcon.SetActive(bottleneck);
            if (warningText != null)
            {
                warningText.gameObject.SetActive(bottleneck);
                if (bottleneck) warningText.text = NeedTexts.QueueWarning(needName);
            }
        }

        private static string StatusText(int queue, bool bottleneck, bool recovering, bool satisfied)
        {
            if (bottleneck) return "BOTTLENECK";
            if (recovering) return "Catching up";
            if (satisfied) return "Done";
            return $"Queue {queue}";
        }

        private static Color FillColor(bool bottleneck, bool recovering, bool satisfied, int served, int total)
        {
            if (bottleneck) return Problem;
            if (recovering) return Positive;
            if (satisfied) return Done;
            return total > 0 && served >= total ? Done : InProgress;
        }

        private void ApplyLayout()
        {
            SetRect(label, 0f, 0.55f, 20f);
            SetRect(queueText, 0.55f, 0.80f, 0f);

            ConfigureText(label, TextAlignmentOptions.MidlineLeft, 14f, 40f);
            ConfigureText(queueText, TextAlignmentOptions.MidlineRight, 14f, 32f);
        }

        private static void SetRect(TMP_Text text, float xMin, float xMax, float left)
        {
            if (text == null) return;

            var r = text.rectTransform;
            r.anchorMin = new Vector2(xMin, 0f);
            r.anchorMax = new Vector2(xMax, 1f);
            r.offsetMin = new Vector2(left, 0f);
            r.offsetMax = Vector2.zero;
        }

        private static void ConfigureText(TMP_Text text, TextAlignmentOptions alignment, float minSize, float maxSize)
        {
            if (text == null) return;

            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = true;
            text.fontSizeMin = minSize;
            text.fontSizeMax = maxSize;
        }
    }
}