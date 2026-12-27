using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Resort;

namespace ResortIsland.UI
{
    /// S9 New Area Available, built in code like BuildModeHud (landscape reference 1688 × 780, the design
    /// "Resort Empire – mapa zón a S9" at 2×). One layout for every zone:
    /// - enough Coins: Later and Build with the price,
    /// - not enough: the price in red with how much is missing, "Saving up" and Got it (closes, the site stays).
    public class AreaUnlockView : MonoBehaviour, IAreaUnlockView
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1688f, 780f);
        private static readonly Color Outline = UiShapes.Outline;
        private static readonly Color Card = new Color32(0xFF, 0xF8, 0xEA, 0xFF);
        private static readonly Color Dim = new Color(0.08f, 0.13f, 0.17f, 0.55f);
        private static readonly Color Orange = new Color32(0xFF, 0x7A, 0x3D, 0xFF);
        private static readonly Color Green = new Color32(0x45, 0xB6, 0x4A, 0xFF);
        private static readonly Color GreenDark = new Color32(0x2F, 0x8C, 0x37, 0xFF);
        private static readonly Color Blue = new Color32(0x3B, 0x8F, 0xDB, 0xFF);
        private static readonly Color Grass = new Color32(0xA9, 0xD7, 0x7B, 0xFF);
        private static readonly Color Muted = new Color32(0x4D, 0x64, 0x70, 0xFF);
        private static readonly Color Red = new Color32(0xC0, 0x39, 0x2B, 0xFF);
        private static readonly Color Dashed = new Color32(0xB9, 0xAD, 0x97, 0xFF);

        public event Action BuildClicked;
        public event Action LaterClicked;

        private BuildMenuSkin skin;
        private RectTransform root;
        private RectTransform card;
        private Image plotImage;
        private Image buildingImage;
        private TMP_Text title;
        private TMP_Text gate;
        private Image needIcon;
        private TMP_Text needText;
        private TMP_Text workerText;
        private TMP_Text note;
        private Image footerCoin;
        private TMP_Text footerCost;
        private TMP_Text footerNote;
        private RectTransform laterButton;
        private RectTransform buildButton;
        private TMP_Text buildPrice;
        private RectTransform savingPill;
        private RectTransform gotItButton;
        private float openAmount;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        private void Awake()
        {
            ResortIsland.Tutorial.TutorialBlockers.Register(this, () => IsOpen);
            skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            Build();
            root.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen || openAmount >= 1f) return;
            openAmount = Mathf.Min(1f, openAmount + Time.unscaledDeltaTime / 0.3f);
            float u = openAmount - 1f;
            float s = 1f + 2.4f * u * u * u + 1.4f * u * u; // ease out back
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, s);
        }

        public void Show(AreaOffer offer)
        {
            if (offer == null) return;

            title.text = offer.ZoneName;
            gate.text = offer.AfterWave > 0 ? "Opened by finishing Wave " + offer.AfterWave : "Open from the start";
            plotImage.sprite = offer.PlotSprite;
            plotImage.enabled = offer.PlotSprite != null;
            buildingImage.sprite = offer.BuildingSprite;
            buildingImage.enabled = offer.BuildingSprite != null;

            needIcon.sprite = skin != null ? skin.NeedIconFor(offer.NeedId) : null;
            needIcon.enabled = needIcon.sprite != null;
            needText.text = offer.NewNeed
                ? offer.BuildingName + " · guests start asking for " + offer.NeedName
                : offer.BuildingName + " · more seats for " + offer.NeedName;
            workerText.text = "+1 Worker comes with it";
            note.text = offer.NewNeed
                ? (offer.NextWaveUnits > 0
                    ? "Next wave: about " + offer.NextWaveUnits + " " + offer.NeedName + " guests, a gentle start."
                    : offer.NeedName + " joins the waves once it is built.")
                : "Guests go where the queue is shorter, so both places share the load.";

            bool afford = offer.CanAfford;
            laterButton.gameObject.SetActive(afford);
            buildButton.gameObject.SetActive(afford);
            savingPill.gameObject.SetActive(!afford);
            gotItButton.gameObject.SetActive(!afford);
            buildPrice.text = offer.Cost.ToString("N0");

            footerCoin.enabled = !afford;
            footerCost.gameObject.SetActive(!afford);
            footerCost.text = "<color=#" + ColorUtility.ToHtmlStringRGB(Red) + ">" + offer.Cost.ToString("N0") + "</color>" +
                              "  <size=80%><color=#" + ColorUtility.ToHtmlStringRGB(Muted) + ">· " +
                              offer.Missing.ToString("N0") + " more needed</color></size>";
            footerNote.text = afford
                ? "Later keeps the site on the map. Tap it any time between waves."
                : "The site stays on the map. Play the next wave and come back.";
            ((RectTransform)footerNote.transform).offsetMax = new Vector2(afford ? -560f : -500f, afford ? 0f : -48f);

            bool wasOpen = IsOpen;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if (!wasOpen)
            {
                openAmount = 0f;
                card.localScale = Vector3.one * 0.85f;
            }
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
        }

        // ---- building the UI ----------------------------------------------------------------

        private void Build()
        {
            var canvasObject = new GameObject("S9 Area Unlock Canvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60; // over the HUD and the build menu
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            UiScale.Apply(scaler);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            root = NewRect("S9", canvasObject.transform);
            Stretch(root);
            Image dim = AddImage(root, null, true); // blocks taps on the island while S9 is open
            dim.color = Dim;

            RectTransform safe = NewRect("Safe Area", root);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            card = NewRect("Card", safe);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(1160f, 660f), new Vector2(0.5f, 0.5f));
            AddImage(card, UiShapes.Panel(Card, Outline, 48, 6), true).type = Image.Type.Sliced;

            // ribbon
            RectTransform ribbon = NewRect("Ribbon", card);
            Place(ribbon, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 36f), new Vector2(470f, 72f), new Vector2(0.5f, 1f));
            AddImage(ribbon, UiShapes.Button(Orange, 26, 6), false).type = Image.Type.Sliced;
            TMP_Text ribbonText = NewText("Label", ribbon, "NEW AREA AVAILABLE", 32f, Color.white, TextAlignmentOptions.Center);
            ribbonText.characterSpacing = 6f;
            Outlined(ribbonText);
            Stretch((RectTransform)ribbonText.transform, 0f, 6f, 0f, 0f);

            // illustration: the prepared plot with the building it will get
            RectTransform art = NewRect("Art", card);
            Place(art, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(52f, -80f), new Vector2(420f, 300f));
            AddImage(art, UiShapes.Panel(Grass, Outline, 36, 6), false).type = Image.Type.Sliced;
            RectTransform plot = NewRect("Plot", art);
            Place(plot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(380f, 220f), new Vector2(0.5f, 0.5f));
            plotImage = AddImage(plot, null, false);
            plotImage.preserveAspect = true;
            RectTransform building = NewRect("Building", art);
            Place(building, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(380f, 250f), new Vector2(0.5f, 0.5f));
            buildingImage = AddImage(building, null, false);
            buildingImage.preserveAspect = true;
            buildingImage.color = new Color(1f, 1f, 1f, 0.6f);

            // text column
            const float textLeft = 512f;
            title = NewText("Title", card, "", 56f, Outline, TextAlignmentOptions.TopLeft);
            Place((RectTransform)title.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -84f), new Vector2(-textLeft - 48f, 68f));
            gate = NewText("Gate", card, "", 26f, Muted, TextAlignmentOptions.TopLeft);
            Place((RectTransform)gate.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -156f), new Vector2(-textLeft - 48f, 34f));

            Row(card, "Need", textLeft, -206f, out needIcon, out needText);
            Row(card, "Worker", textLeft, -270f, out Image workerIcon, out workerText);
            workerIcon.sprite = skin != null ? skin.WorkersIcon : null;
            workerIcon.enabled = workerIcon.sprite != null;

            note = NewText("Note", card, "", 24f, Muted, TextAlignmentOptions.TopLeft);
            note.fontStyle = FontStyles.Normal;
            note.textWrappingMode = TextWrappingModes.Normal;
            Place((RectTransform)note.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(textLeft, -336f), new Vector2(-textLeft - 48f, 64f));

            BuildFooter();
        }

        private RectTransform Row(RectTransform parent, string name, float left, float top, out Image icon, out TMP_Text text)
        {
            RectTransform row = NewRect(name, parent);
            Place(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(left, top), new Vector2(-left - 48f, 54f));
            RectTransform iconRect = NewRect("Icon", row);
            Place(iconRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(52f, 52f), new Vector2(0f, 0.5f));
            icon = AddImage(iconRect, null, false);
            icon.preserveAspect = true;
            text = NewText("Text", row, "", 28f, Outline, TextAlignmentOptions.MidlineLeft);
            text.enableAutoSizing = true;
            text.fontSizeMin = 20f;
            text.fontSizeMax = 28f;
            Stretch((RectTransform)text.transform, 66f, 0f, 0f, 0f);
            return row;
        }

        private void BuildFooter()
        {
            RectTransform footer = NewRect("Footer", card);
            Place(footer, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 40f), new Vector2(-104f, 104f), new Vector2(0.5f, 0f));

            // left: the price that is missing (not enough Coins) and the note
            RectTransform coin = NewRect("Coin", footer);
            Place(coin, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -4f), new Vector2(44f, 44f));
            footerCoin = AddImage(coin, skin != null ? skin.CoinIcon : null, false);
            footerCoin.preserveAspect = true;
            footerCost = NewText("Cost", footer, "", 32f, Outline, TextAlignmentOptions.TopLeft);
            Place((RectTransform)footerCost.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(54f, -2f), new Vector2(-560f, 44f));
            footerCost.richText = true;
            footerNote = NewText("Note", footer, "", 24f, Muted, TextAlignmentOptions.BottomLeft);
            footerNote.fontStyle = FontStyles.Normal;
            footerNote.textWrappingMode = TextWrappingModes.Normal;
            RectTransform noteRect = (RectTransform)footerNote.transform;
            noteRect.anchorMin = Vector2.zero;
            noteRect.anchorMax = Vector2.one;
            noteRect.offsetMin = Vector2.zero;
            noteRect.offsetMax = new Vector2(-560f, 0f);

            // right, enough Coins: Later + Build (price)
            buildButton = NewRect("Build", footer);
            Place(buildButton, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(300f, 104f), new Vector2(1f, 0.5f));
            AddImage(buildButton, UiShapes.Button(Green, 28, 6), true).type = Image.Type.Sliced;
            TMP_Text buildLabel = NewText("Label", buildButton, "Build", 36f, Color.white, TextAlignmentOptions.MidlineLeft);
            Stretch((RectTransform)buildLabel.transform, 30f, 8f, 150f, 0f);
            Outlined(buildLabel);
            RectTransform pricePill = NewRect("Price", buildButton);
            Place(pricePill, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 4f), new Vector2(150f, 62f), new Vector2(1f, 0.5f));
            AddImage(pricePill, UiShapes.Panel(GreenDark, GreenDark, 26, 0), false).type = Image.Type.Sliced;
            RectTransform priceCoin = NewRect("Coin", pricePill);
            Place(priceCoin, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(46f, 46f), new Vector2(0f, 0.5f));
            AddImage(priceCoin, skin != null ? skin.CoinIcon : null, false).preserveAspect = true;
            buildPrice = NewText("Value", pricePill, "", 30f, Color.white, TextAlignmentOptions.Midline);
            Stretch((RectTransform)buildPrice.transform, 52f, 0f, 8f, 0f);
            AddButton(buildButton, () => BuildClicked?.Invoke());

            laterButton = NewRect("Later", footer);
            Place(laterButton, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-324f, 0f), new Vector2(200f, 104f), new Vector2(1f, 0.5f));
            AddImage(laterButton, UiShapes.Button(Color.white, 28, 6), true).type = Image.Type.Sliced;
            TMP_Text laterLabel = NewText("Label", laterButton, "Later", 34f, Outline, TextAlignmentOptions.Center);
            Stretch((RectTransform)laterLabel.transform, 0f, 8f, 0f, 0f);
            AddButton(laterButton, () => LaterClicked?.Invoke());

            // right, not enough Coins: a status (not a dead button) + Got it
            gotItButton = NewRect("Got It", footer);
            Place(gotItButton, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(230f, 104f), new Vector2(1f, 0.5f));
            AddImage(gotItButton, UiShapes.Button(Blue, 28, 6), true).type = Image.Type.Sliced;
            TMP_Text gotItLabel = NewText("Label", gotItButton, "Got it", 34f, Color.white, TextAlignmentOptions.Center);
            Stretch((RectTransform)gotItLabel.transform, 0f, 8f, 0f, 0f);
            Outlined(gotItLabel);
            AddButton(gotItButton, () => LaterClicked?.Invoke());

            savingPill = NewRect("Saving Up", footer);
            Place(savingPill, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-254f, 0f), new Vector2(220f, 88f), new Vector2(1f, 0.5f));
            AddImage(savingPill, UiShapes.Panel(new Color(1f, 1f, 1f, 0f), Dashed, 26, 4), false).type = Image.Type.Sliced;
            TMP_Text savingLabel = NewText("Label", savingPill, "Saving up", 28f, Muted, TextAlignmentOptions.Center);
            Stretch((RectTransform)savingLabel.transform);
        }

        // ---- helpers (the same look as BuildModeHud) ------------------------------------------

        private static Button AddButton(RectTransform rect, UnityEngine.Events.UnityAction onClick)
        {
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            rect.gameObject.AddComponent<UiPress>();
            return button;
        }

        private static Image AddImage(RectTransform rect, Sprite sprite, bool raycast)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = raycast;
            return image;
        }

        private static void Outlined(TMP_Text text)
        {
            text.outlineWidth = 0.22f;
            text.outlineColor = Outline;
        }

        private static TMP_Text NewText(string name, RectTransform parent, string value, float size, Color color, TextAlignmentOptions alignment)
        {
            RectTransform rect = NewRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2? pivot = null)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot ?? anchorMin;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
