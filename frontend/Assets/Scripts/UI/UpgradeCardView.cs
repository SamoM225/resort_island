using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Upgrades;

namespace ResortIsland.UI
{
    /// The parts of an upgrade offer (level chips, seats, per-wave numbers, the action) built into any
    /// parent, so the building panel and the S5 screen show the same thing. Each part is optional; Show
    /// refreshes the parts that were built.
    internal class UpgradeCardView
    {
        private const float SeatSize = 54f;
        private const float SeatGap = 10f;

        private readonly Sprite coinIcon;

        private readonly List<Image> levelChips = new List<Image>();
        private readonly List<TMP_Text> levelLabels = new List<TMP_Text>();
        private readonly List<Image> levelBars = new List<Image>();
        private TMP_Text seatsTitle;
        private readonly List<Image> seatImages = new List<Image>();
        private TMP_Text staffedValue;
        private TMP_Text aloneValue;
        private bool stackedStats;
        private RectTransform buyRoot;
        private TMP_Text buyAmount;
        private RectTransform missingRoot;
        private TMP_Text missingTitle;
        private RectTransform maxRoot;

        public event Action UpgradeClicked;

        public UpgradeCardView(Sprite coinIcon)
        {
            this.coinIcon = coinIcon;
        }

        // ---- building ----------------------------------------------------------------------------

        public void BuildLevels(RectTransform parent, float x, float y, int maxLevel)
        {
            RectTransform label = UpgradeUi.TopLeft("Level Label", parent, x, y, 110f, 44f);
            UpgradeUi.Text(label, "LEVEL", 22f, UpgradeUi.Muted);

            float cx = x + 110f;
            for (int level = 1; level <= maxLevel; level++)
            {
                if (level > 1)
                {
                    RectTransform bar = UpgradeUi.TopLeft("Bar", parent, cx, y + 20f, 40f, 6f);
                    levelBars.Add(UpgradeUi.Fill(bar, UpgradeUi.Line, UpgradeUi.Line, 3, 0));
                    cx += 48f;
                }

                RectTransform chip = UpgradeUi.TopLeft("Lv" + level, parent, cx, y, 132f, 44f);
                levelChips.Add(UpgradeUi.Fill(chip, UpgradeUi.Paper, UpgradeUi.Line, 22, 4));
                RectTransform textRect = UpgradeUi.NewRect("Text", chip);
                UpgradeUi.Stretch(textRect);
                levelLabels.Add(UpgradeUi.Text(textRect, "Lv" + level, 24f, UpgradeUi.Muted, TextAlignmentOptions.Center));
                cx += 140f;
            }
        }

        public void BuildSeats(RectTransform parent, float x, float y, float width, float height, int maxSeats)
        {
            RectTransform box = UpgradeUi.TopLeft("Seats", parent, x, y, width, height);
            UpgradeUi.Fill(box, UpgradeUi.Panel, UpgradeUi.Panel, 30, 0);

            RectTransform title = UpgradeUi.TopLeft("Title", box, 26f, 14f, width - 52f, 44f);
            seatsTitle = UpgradeUi.Text(title, "", 30f, UpgradeUi.Ink);

            for (int i = 0; i < maxSeats; i++)
            {
                RectTransform seat = UpgradeUi.TopLeft("Seat " + (i + 1), box, 26f + i * (SeatSize + SeatGap), 66f, SeatSize, SeatSize);
                seatImages.Add(UpgradeUi.Fill(seat, UpgradeUi.Paper, UpgradeUi.Ink, 14, 4));
            }
        }

        /// The per-wave throughput: two cards side by side, or stacked lines when narrow.
        public void BuildStats(RectTransform parent, float x, float y, float width, bool stacked)
        {
            stackedStats = stacked;
            if (stacked)
            {
                RectTransform card = UpgradeUi.TopLeft("Per Wave", parent, x, y, width, 148f);
                UpgradeUi.Fill(card, UpgradeUi.Paper, UpgradeUi.Line, 28, 4);
                UpgradeUi.Text(UpgradeUi.TopLeft("Label", card, 24f, 14f, width - 48f, 32f), "Per wave with a Worker", 22f, UpgradeUi.Muted, bold: false);
                staffedValue = UpgradeUi.Text(UpgradeUi.TopLeft("Value", card, 24f, 46f, width - 48f, 44f), "", 32f, UpgradeUi.Ink);
                aloneValue = UpgradeUi.Text(UpgradeUi.TopLeft("Alone", card, 24f, 96f, width - 48f, 32f), "", 22f, UpgradeUi.Muted, bold: false);
                return;
            }

            float half = (width - 16f) / 2f;
            staffedValue = StatCard(parent, "With Worker", "Per wave with a Worker", x, y, half);
            aloneValue = StatCard(parent, "Alone", "Left on its own", x + half + 16f, y, half);
        }

        private static TMP_Text StatCard(RectTransform parent, string name, string label, float x, float y, float width)
        {
            RectTransform card = UpgradeUi.TopLeft(name, parent, x, y, width, 104f);
            UpgradeUi.Fill(card, UpgradeUi.Paper, UpgradeUi.Line, 28, 4);
            UpgradeUi.Text(UpgradeUi.TopLeft("Label", card, 24f, 12f, width - 48f, 32f), label, 22f, UpgradeUi.Muted, bold: false);
            return UpgradeUi.Text(UpgradeUi.TopLeft("Value", card, 24f, 46f, width - 48f, 44f), "", 34f, UpgradeUi.Ink);
        }

        /// The action: the Upgrade button, the "missing Coins" note (never a greyed-out button) or the max note.
        public void BuildAction(RectTransform parent, float x, float y, float width, float height)
        {
            buyRoot = UpgradeUi.TopLeft("Upgrade", parent, x, y, width, height);
            Image body = buyRoot.gameObject.AddComponent<Image>();
            body.sprite = UiShapes.Button(UpgradeUi.Cta, 30, 6);
            body.type = Image.Type.Sliced;
            Button button = buyRoot.gameObject.AddComponent<Button>();
            button.targetGraphic = body;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => UpgradeClicked?.Invoke());
            buyRoot.gameObject.AddComponent<UiPress>();

            RectTransform row = UpgradeUi.NewRect("Row", buyRoot);
            UpgradeUi.Stretch(row, 0f, 8f, 0f, 0f);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 14f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            UpgradeUi.Text(UpgradeUi.NewRect("Label", row), "Upgrade ·", 38f, UpgradeUi.CtaInk, TextAlignmentOptions.Center);
            RectTransform coin = UpgradeUi.NewRect("Coin", row);
            UpgradeUi.Icon(coin, coinIcon, Color.white);
            LayoutElement coinSize = coin.gameObject.AddComponent<LayoutElement>();
            coinSize.preferredWidth = coinSize.preferredHeight = 40f;
            buyAmount = UpgradeUi.Text(UpgradeUi.NewRect("Amount", row), "", 38f, UpgradeUi.CtaInk, TextAlignmentOptions.Center);

            missingRoot = UpgradeUi.TopLeft("Missing Coins", parent, x, y, width, height);
            UpgradeUi.Fill(missingRoot, UpgradeUi.WarnSoft, UpgradeUi.Warn, 30, 4);
            RectTransform missingCoin = UpgradeUi.TopLeft("Coin", missingRoot, 26f, (height - 48f) / 2f, 48f, 48f);
            UpgradeUi.Icon(missingCoin, coinIcon, Color.white);
            missingTitle = UpgradeUi.Text(UpgradeUi.TopLeft("Title", missingRoot, 92f, height / 2f - 44f, width - 112f, 44f),
                "", 30f, UpgradeUi.CtaInk);
            UpgradeUi.Text(UpgradeUi.TopLeft("Hint", missingRoot, 92f, height / 2f + 2f, width - 112f, 34f),
                "The next wave pays for it. Moving Workers is always free.", 22f, new Color32(0x6B, 0x4A, 0x14, 0xFF), bold: false);

            maxRoot = UpgradeUi.TopLeft("Max Level", parent, x, y, width, height);
            UpgradeUi.Text(maxRoot, "This is the top level for now. When its queue grows, move a Worker in during the wave.",
                24f, UpgradeUi.Muted, TextAlignmentOptions.MidlineLeft, false, true);
        }

        // ---- refreshing --------------------------------------------------------------------------

        public void Show(UpgradeOffer offer)
        {
            if (offer == null) return;

            for (int i = 0; i < levelChips.Count; i++)
            {
                int level = i + 1;
                bool current = level == offer.Level;
                bool next = !offer.IsMax && level == offer.NextLevel;
                Color fill = current ? (offer.IsMax ? UpgradeUi.Good : UpgradeUi.Ink) : next ? UpgradeUi.CtaSoft : UpgradeUi.Paper;
                Color outline = current ? UpgradeUi.Ink : next ? UpgradeUi.Cta : UpgradeUi.Line;
                levelChips[i].sprite = UiShapes.Panel(fill, outline, 22, 4);
                levelLabels[i].text = current && offer.IsMax ? "Lv" + level + " · Max" : "Lv" + level;
                levelLabels[i].color = current ? Color.white : next ? UpgradeUi.CtaInk : UpgradeUi.Muted;
            }
            for (int i = 0; i < levelBars.Count; i++)
            {
                int toLevel = i + 2;
                Color bar = toLevel <= offer.Level ? UpgradeUi.Ink : !offer.IsMax && toLevel == offer.NextLevel ? UpgradeUi.Cta : UpgradeUi.Line;
                levelBars[i].sprite = UiShapes.Panel(bar, bar, 3, 0);
            }

            if (seatsTitle != null)
                seatsTitle.text = offer.IsMax ? offer.Seats + " seats — fully built" : "Seats " + offer.Seats + " → " + offer.NextSeats;
            for (int i = 0; i < seatImages.Count; i++)
            {
                bool now = i < offer.Seats;
                bool added = !now && i < offer.NextSeats;
                seatImages[i].gameObject.SetActive(now || added);
                seatImages[i].sprite = UiShapes.Panel(added ? UpgradeUi.CtaSoft : UpgradeUi.Paper, added ? UpgradeUi.Cta : UpgradeUi.Ink, 14, 4);
            }

            if (staffedValue != null)
                staffedValue.text = offer.IsMax ? "~" + offer.PerWaveStaffed : "~" + offer.PerWaveStaffed + " → ~" + offer.NextPerWaveStaffed;
            if (aloneValue != null)
            {
                string alone = offer.IsMax ? "~" + offer.PerWaveAlone : "~" + offer.PerWaveAlone + " → ~" + offer.NextPerWaveAlone;
                // the stacked card has no label of its own for this line
                aloneValue.text = stackedStats ? "on its own " + alone : alone;
            }

            if (buyRoot != null)
            {
                buyRoot.gameObject.SetActive(offer.Status == UpgradeStatus.Available);
                missingRoot.gameObject.SetActive(offer.Status == UpgradeStatus.NotEnoughCoins);
                maxRoot.gameObject.SetActive(offer.Status == UpgradeStatus.MaxLevel);
                buyAmount.text = UpgradeUi.Coins(offer.Cost);
                missingTitle.text = "Costs " + UpgradeUi.Coins(offer.Cost) + " · missing " + UpgradeUi.Coins(offer.MissingCoins) + " Coins";
            }
        }
    }
}
