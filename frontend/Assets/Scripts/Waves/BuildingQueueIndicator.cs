using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ResortIsland.Waves
{
    [DisallowMultipleComponent]
    public sealed class BuildingQueueIndicator : MonoBehaviour
    {
        private BuildingService service;
        private Canvas canvas;
        private TMP_Text seatsText;
        private TMP_Text queueText;

        public void Bind(BuildingService buildingService, bool visible)
        {
            service = buildingService;
            if (service == null || !visible)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                return;
            }

            EnsureView();
            canvas.gameObject.SetActive(true);
            BuildingQueueVisualState state = new BuildingQueueVisualState(service.Seated, service.Seats, service.Waiting);
            seatsText.text = state.SeatsLabel + " seated";
            queueText.text = state.QueueLabel;
        }

        private void EnsureView()
        {
            if (canvas != null) return;

            var canvasObject = new GameObject("Building Queue Indicator", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 20;
            RectTransform root = (RectTransform)canvas.transform;
            root.sizeDelta = new Vector2(150f, 58f);
            root.localScale = Vector3.one * 0.01f;
            SpriteRenderer renderer = GetComponentInChildren<SpriteRenderer>();
            float height = renderer != null ? renderer.bounds.extents.y : 0.7f;
            root.localPosition = new Vector3(0f, height + 0.55f, 0f);

            Image background = canvasObject.AddComponent<Image>();
            background.color = new Color(0.06f, 0.13f, 0.16f, 0.88f);
            background.raycastTarget = false;

            seatsText = AddText("Seats", root, new Vector2(150f, 29f), new Vector2(0f, 12f), 18f);
            queueText = AddText("Queue", root, new Vector2(150f, 24f), new Vector2(0f, -13f), 16f);
        }

        private static TMP_Text AddText(string name, RectTransform parent, Vector2 size, Vector2 position, float fontSize)
        {
            var textObject = new GameObject(name, typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            TMP_Text text = textObject.AddComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = fontSize;
            text.fontStyle = FontStyles.Bold;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }
    }
}
