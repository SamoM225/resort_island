using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Waves;

namespace ResortIsland.Characters
{
    [DisallowMultipleComponent]
    public sealed class GuestServiceFeedback : MonoBehaviour
    {
        private static readonly string[] WaitingQuotes =
        {
            "Is anyone there?",
            "This is taking a while…",
            "I could use a little help!"
        };

        private static Sprite progressSprite;

        private GuestAI guest;
        private BuildingService service;
        private object identity;
        private Canvas canvas;
        private Image progressRing;
        private GameObject bubble;
        private TMP_Text bubbleText;
        private bool completed;
        private float completionUntil;

        public void Bind(GuestAI guestAi, BuildingService buildingService, object unitIdentity)
        {
            guest = guestAi;
            service = buildingService;
            identity = unitIdentity;
            if (service != null || Time.unscaledTime >= completionUntil)
                completed = false;
            if (service != null) EnsureView();
            Refresh();
        }

        public void ShowCompletion()
        {
            if (service == null || guest == null || identity == null) return;
            EnsureView();
            completed = true;
            completionUntil = Time.unscaledTime + 0.35f;
            canvas.gameObject.SetActive(true);
            progressRing.gameObject.SetActive(true);
            progressRing.fillAmount = 1f;
            bubble.SetActive(false);
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (completed)
            {
                if (guest != null && guest.isActiveAndEnabled && Time.unscaledTime < completionUntil)
                {
                    if (canvas != null) canvas.gameObject.SetActive(true);
                    progressRing.gameObject.SetActive(true);
                    progressRing.fillAmount = 1f;
                    bubble.SetActive(false);
                }
                else
                {
                    completed = false;
                    if (canvas != null) canvas.gameObject.SetActive(false);
                }
                return;
            }

            if (service == null || guest == null || !guest.isActiveAndEnabled)
            {
                if (canvas != null) canvas.gameObject.SetActive(false);
                return;
            }

            EnsureView();
            canvas.gameObject.SetActive(true);

            if (service.IsServed(identity))
            {
                ShowCompletion();
                return;
            }

            bool seated = service.TryGetProgress(identity, out double progress);
            bool showProgress = GuestServiceVisualState.ShowProgressRing(
                guest.State == GuestState.ReceivingService, seated);
            progressRing.gameObject.SetActive(showProgress);
            if (showProgress)
                progressRing.fillAmount = GuestServiceVisualState.ProgressFill(progress);

            double waited = 0;
            bool actuallyWaiting = guest.State == GuestState.WaitingForService &&
                                   service.TryGetWaitSeconds(identity, out waited);
            bool waiting = GuestServiceVisualState.ShowWaitingBubble(waited, actuallyWaiting);
            bubble.SetActive(waiting);
        }

        private void EnsureView()
        {
            if (canvas != null) return;

            var canvasObject = new GameObject("Guest Service Feedback", typeof(RectTransform), typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 25;
            RectTransform root = (RectTransform)canvas.transform;
            root.sizeDelta = new Vector2(112f, 90f);
            root.localScale = Vector3.one * 0.01f;
            root.localPosition = new Vector3(0f, 0.95f, 0f);

            var ringObject = new GameObject("Service Progress Ring", typeof(RectTransform), typeof(Image));
            ringObject.transform.SetParent(root, false);
            RectTransform ringRect = (RectTransform)ringObject.transform;
            ringRect.sizeDelta = new Vector2(34f, 34f);
            ringRect.anchoredPosition = new Vector2(0f, -24f);
            progressRing = ringObject.GetComponent<Image>();
            progressRing.sprite = ProgressSprite();
            progressRing.type = Image.Type.Filled;
            progressRing.fillMethod = Image.FillMethod.Radial360;
            progressRing.fillOrigin = (int)Image.Origin360.Bottom;
            progressRing.fillClockwise = true;
            progressRing.color = new Color32(0xFF, 0xD1, 0x5C, 0xFF);
            progressRing.raycastTarget = false;

            bubble = new GameObject("Waiting Speech Bubble", typeof(RectTransform), typeof(Image));
            bubble.transform.SetParent(root, false);
            RectTransform bubbleRect = (RectTransform)bubble.transform;
            bubbleRect.sizeDelta = new Vector2(108f, 34f);
            bubbleRect.anchoredPosition = new Vector2(0f, 24f);
            Image bubbleBackground = bubble.GetComponent<Image>();
            bubbleBackground.color = new Color(1f, 1f, 1f, 0.95f);
            bubbleBackground.raycastTarget = false;
            bubbleText = AddText(bubbleRect);
            bubble.SetActive(false);
            int quote = (GetInstanceID() % WaitingQuotes.Length + WaitingQuotes.Length) % WaitingQuotes.Length;
            bubbleText.text = WaitingQuotes[quote];
        }

        private static TMP_Text AddText(RectTransform parent)
        {
            var textObject = new GameObject("Quote", typeof(RectTransform));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(4f, 2f);
            rect.offsetMax = new Vector2(-4f, -2f);
            TMP_Text text = textObject.AddComponent<TextMeshProUGUI>();
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 12f;
            text.color = new Color32(0x16, 0x30, 0x3A, 0xFF);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.raycastTarget = false;
            return text;
        }

        private static Sprite ProgressSprite()
        {
            if (progressSprite != null) return progressSprite;

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Guest Service Progress Ring",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size * 0.5f) / size;
                float dy = (y + 0.5f - size * 0.5f) / size;
                float radius = Mathf.Sqrt(dx * dx + dy * dy);
                pixels[y * size + x] = radius >= 0.34f && radius <= 0.48f ? Color.white : Color.clear;
            }
            texture.SetPixels(pixels);
            texture.Apply();
            progressSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            progressSprite.name = "Guest Service Progress Ring";
            return progressSprite;
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }
    }
}
