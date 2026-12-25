using System;
using ResortIsland.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    public sealed class RushOfferCard : MonoBehaviour, IRushOfferView
    {
        private const float CardWidth = 380f;
        private const float CardHeight = 112f;
        private const float CardTop = 64f;
        private const float Padding = 14f;
        private const float ButtonTop = 72f;
        private const float ButtonWidth = 112f;
        private const float ButtonHeight = 28f;
        private const float ButtonGap = 8f;

        private Canvas canvas;
        private RectTransform card;
        private TextMeshProUGUI body;
        private TextMeshProUGUI cost;

        public event Action MoveWorkerChosen;
        public event Action UseEnergyChosen;
        public event Action IgnoreChosen;

        public static RushOfferCard Create()
        {
            var go = new GameObject("Rush Offer");
            var view = go.AddComponent<RushOfferCard>();
            view.Build();
            return view;
        }

        public void Show(string buildingName, int guests, int energyCost)
        {
            body.text = $"{guests} more guests are heading to the {buildingName}. It has no worker right now. " +
                        "You can help, or let it be.";
            cost.text = energyCost.ToString();
            card.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (card != null) card.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Build()
        {
            canvas = NewCanvas("Rush Offer Canvas", 40);
            RectTransform safe = SafeArea(canvas.transform);

            card = NewRect("Rush Card", safe);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = new Vector2(0f, -CardTop);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);
            Shape(card, Cream, Ink, 12f, 2f, true);

            Label(card, "Title", FontWeight.ExtraBold, 14f, Ink, Padding, 14f, CardWidth - 2f * Padding).text =
                "More guests are on the way";
            body = Label(card, "Body", FontWeight.Bold, 11f, Muted, Padding, 34f, CardWidth - 2f * Padding);
            body.textWrappingMode = TextWrappingModes.Normal;
            ((RectTransform)body.transform).sizeDelta = new Vector2(CardWidth - 2f * Padding, 34f);

            RectTransform move = AddButton("Move Worker", 0, Green, () => MoveWorkerChosen?.Invoke());
            CenteredLabel(move, "Move a worker", White);

            RectTransform energy = AddButton("Use Energy", 1, DesignKit.Gold, () => UseEnergyChosen?.Invoke());
            Label(energy, "Title", FontWeight.ExtraBold, 12f, Ink, 10f, 9f, 64f).text = "Speed up";
            BuildMenuSkin skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            Picture(At("Energy", energy, 74f, 4f, 16f, 20f), skin != null ? skin.EnergyIcon : null);
            cost = Label(energy, "Cost", FontWeight.Black, 13f, Ink, 92f, 8.5f, 16f);

            RectTransform ignore = AddButton("Ignore", 2, Sand, () => IgnoreChosen?.Invoke());
            CenteredLabel(ignore, "Let it be", Ink);

            Hide();
        }

        private RectTransform AddButton(string name, int slot, Color fill, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rect = At(name, card, Padding + slot * (ButtonWidth + ButtonGap), ButtonTop, ButtonWidth, ButtonHeight);
            Image background = Shape(rect, fill, Ink, 9f, 2f, true);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(onClick);
            rect.gameObject.AddComponent<UiPress>();
            return rect;
        }

        private static void CenteredLabel(RectTransform button, string text, Color color)
        {
            TextMeshProUGUI label = Label(button, "Label", FontWeight.ExtraBold, 12f, color, 0f, 9f, ButtonWidth,
                TextAlignmentOptions.Top);
            label.text = text;
        }
    }
}
