using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Waves;
using static ResortIsland.UI.DesignKit;

namespace ResortIsland.UI
{
    /// S4 Wave Complete, laid out 1:1 from the HTML design "S4 Wave Complete" (844 × 390 artboard): a card
    /// over the dimmed island with the "Wave n complete!" ribbon; left the stars, satisfaction and guests
    /// served; right what went great, what to fix next time, the rewards and Claim, the only action.
    public class WaveCompleteScreen : MonoBehaviour, IWaveCompleteView, IWaveSummaryView
    {
        /// Over the HUD (30), the Guest needs panel (40), the tutorial (50) and S9 (60).
        private const int SortingOrder = 70;
        private const float TapGuardSeconds = 0.45f;
        private const float CardWidth = 660f;
        private const float ColumnX = 322f;     // the right column, from the card's left edge
        private const float ColumnWidth = 322f;
        private const float LeftCentre = 161f;  // centre of the left column (16 + 290 / 2)

        private static readonly Color Dim = new Color(20f / 255f, 27f / 255f, 36f / 255f, 0.55f);
        private static readonly Color GreatFill = new Color32(0xE9, 0xF5, 0xE6, 0xFF);
        private static readonly Color GreatText = new Color32(0x1C, 0x5A, 0x27, 0xFF);
        private static readonly Color NextFill = new Color32(0xFF, 0xF1, 0xDE, 0xFF);
        private static readonly Color Alert = new Color32(0xF3, 0x9A, 0x3D, 0xFF);
        private static readonly Color Sea = new Color32(0x3A, 0x8F, 0xD8, 0xFF);
        private static readonly Color SeaShade = new Color32(0x22, 0x60, 0x9F, 0xFF);
        private static readonly float[] StarSizes = { 50f, 58f, 68f, 58f, 50f };
        private static readonly float[] StarOffsets = { -117f, -63f, 0f, 63f, 117f };
        private static readonly float[] StarLifts = { 0f, 8f, 14f, 8f, 0f };

        public event Action Claimed;

        private WaveController waves;
        private BuildMenuSkin skin;
        private RectTransform root;
        private RectTransform safeArea;
        private RectTransform stage;
        private RectTransform pop;
        private RectTransform card;

        private RectTransform ribbon, ribbonShadow, tabLeft, tabRight;
        private TMP_Text title, titleShadow;
        private RectTransform rays;
        private readonly Image[] stars = new Image[5];
        private RectTransform perfectPill, perfectShadow;
        private CanvasGroup perfectGroup;
        private TMP_Text satisfaction, satisfactionLabel;
        private Image smile;
        private RectTransform served;
        private TMP_Text servedValue;
        private RectTransform servedFill;

        private RectTransform greatRow;
        private readonly List<Image> greatIcons = new List<Image>();
        private TMP_Text nextLabel;
        private readonly RectTransform[] nextRows = new RectTransform[WaveCompleteTexts.MostNextTimeRows];
        private readonly Image[] nextIcons = new Image[WaveCompleteTexts.MostNextTimeRows];
        private readonly Image[] nextCauseIcons = new Image[WaveCompleteTexts.MostNextTimeRows];
        private readonly TMP_Text[] nextTitles = new TMP_Text[WaveCompleteTexts.MostNextTimeRows];
        private readonly TMP_Text[] nextCauses = new TMP_Text[WaveCompleteTexts.MostNextTimeRows];
        private RectTransform rewards;
        private readonly RectTransform[] rewardTiles = new RectTransform[3];
        private readonly TMP_Text[] rewardValues = new TMP_Text[3];

        private bool perfect;
        private int coins, energy, resortValue;
        private float shownAt;
        private bool pushed;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public static WaveCompleteScreen Create(GameObject host, WaveController waves)
        {
            WaveCompleteScreen screen = host.AddComponent<WaveCompleteScreen>();
            screen.waves = waves;
            return screen;
        }

        private void Awake()
        {
            skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            Build();
            root.gameObject.SetActive(false);
            ResortIsland.Tutorial.TutorialBlockers.Register(this, () => IsOpen);
        }

        private void OnDestroy()
        {
            if (pushed) ModalScreens.Pop();
            pushed = false;
        }

        private void Update()
        {
            if (!IsOpen) return;
            FitStage(stage, safeArea);

            float time = Time.unscaledTime - shownAt;
            pop.localScale = Vector3.one * Mathf.LerpUnclamped(0.88f, 1f, EaseOutBack(Mathf.Clamp01(time / 0.3f)));

            // starIn: 0.45 s each, 0.12 s apart: pop in from 30 % and -30°, overshoot to 115 % and 6°
            for (int i = 0; i < stars.Length; i++)
            {
                float t = Mathf.Clamp01((time - 0.15f - i * 0.12f) / 0.45f);
                float scale, angle, alpha;
                if (t < 0.7f)
                {
                    float k = EaseOut(t / 0.7f);
                    scale = Mathf.Lerp(0.3f, 1.15f, k);
                    angle = Mathf.Lerp(-30f, 6f, k);
                    alpha = k;
                }
                else
                {
                    float k = EaseOut((t - 0.7f) / 0.3f);
                    scale = Mathf.Lerp(1.15f, 1f, k);
                    angle = Mathf.Lerp(6f, 0f, k);
                    alpha = 1f;
                }
                Transform star = stars[i].transform;
                star.localScale = Vector3.one * scale;
                star.localRotation = Quaternion.Euler(0f, 0f, -angle); // CSS rotates clockwise
                Color c = stars[i].color;
                c.a = alpha;
                stars[i].color = c;
            }

            if (perfect)
            {
                rays.localRotation = Quaternion.Euler(0f, 0f, -360f * (time / 18f % 1f));
                float s = Mathf.Sin(Mathf.PI * time / 1.4f);
                perfectGroup.alpha = 0.55f + 0.45f * s * s;
            }
        }

        // ---- IWaveCompleteView / IWaveSummaryView ---------------------------------------------------

        public void Show(int starCount, bool isPerfect, int satisfactionPercent, int coinReward)
        {
            perfect = isPerfect;
            coins = Mathf.Max(0, coinReward);
            bool opening = !IsOpen;
            // TMP measures text only once its object is active
            if (opening) root.gameObject.SetActive(true);

            int wave = waves != null && waves.State != null ? waves.State.NextWave : 0;
            SetTitle(wave > 0 ? $"Wave {wave} complete!" : "Wave complete!");

            int lit = perfect ? 5 : Mathf.Clamp(starCount, 0, 5);
            for (int i = 0; i < stars.Length; i++)
            {
                Sprite sprite = i < lit ? skin?.StarIcon : skin?.StarEmptyIcon;
                stars[i].sprite = sprite;
                stars[i].enabled = sprite != null;
            }

            rays.gameObject.SetActive(perfect);
            perfectPill.gameObject.SetActive(perfect);
            perfectShadow.gameObject.SetActive(perfect);
            satisfaction.text = Mathf.Clamp(satisfactionPercent, 0, 100) + "%";
            LayoutLeft();
            LayoutRewards();

            if (opening)
            {
                shownAt = Time.unscaledTime;
                FitStage(stage, safeArea);
                Update();
                if (!pushed) ModalScreens.Push();
                pushed = true;
            }
        }

        public void ShowSummary(WaveSummary summary)
        {
            if (summary == null) return;

            energy = Mathf.Max(0, summary.Energy);
            resortValue = Mathf.Max(0, summary.ResortValue);
            servedValue.text = $"{Mathf.Max(0, summary.Served)} / {Mathf.Max(1, summary.Total)}";
            float share = WaveCompleteTexts.ServedShare(summary);
            servedFill.gameObject.SetActive(share > 0f);
            servedFill.anchorMax = new Vector2(share, 1f);
            servedFill.offsetMax = new Vector2(share < 1f ? 0f : -2f, -2f);

            float y = 34f;
            IReadOnlyList<string> great = WaveCompleteTexts.WentGreat(summary);
            greatRow.gameObject.SetActive(great.Count > 0);
            if (great.Count > 0)
            {
                At(greatRow, ColumnX, y, ColumnWidth, 40f);
                for (int i = 0; i < greatIcons.Count; i++)
                {
                    Sprite icon = i < great.Count && skin != null ? skin.NeedIconFor(great[great.Count - 1 - i]) : null;
                    greatIcons[i].sprite = icon;
                    greatIcons[i].enabled = icon != null;
                }
                y += 46f;
            }

            IReadOnlyList<NextTimeRow> next = WaveCompleteTexts.NextTime(summary);
            nextLabel.gameObject.SetActive(next.Count > 0);
            if (next.Count > 0)
            {
                At((RectTransform)nextLabel.transform, ColumnX, y, ColumnWidth, 16f);
                y += 22f;
            }
            for (int i = 0; i < nextRows.Length; i++)
            {
                bool shown = i < next.Count;
                nextRows[i].gameObject.SetActive(shown);
                if (!shown) continue;
                At(nextRows[i], ColumnX, y, ColumnWidth, 42f);
                y += 48f;
                NextTimeRow row = next[i];
                nextTitles[i].text = row.Title;
                nextCauses[i].text = row.Cause;
                Sprite needIcon = skin?.NeedIconFor(row.NeedId);
                nextIcons[i].sprite = needIcon;
                nextIcons[i].enabled = needIcon != null;
                bool noWorker = row.Reason == ImprovementReason.NoWorker;
                Sprite cause = noWorker ? skin?.WorkersIcon : skin?.HammerIcon;
                nextCauseIcons[i].sprite = cause;
                nextCauseIcons[i].enabled = cause != null;
                nextCauseIcons[i].color = new Color(1f, 1f, 1f, noWorker ? 0.55f : 0.7f);
            }

            LayoutRewards();
        }

        public void Hide()
        {
            if (root != null) root.gameObject.SetActive(false);
            if (pushed) ModalScreens.Pop();
            pushed = false;
        }

        private void OnClaim()
        {
            // a tap that opened nothing should not claim at once (the last tap of the wave lands here)
            if (Time.unscaledTime - shownAt < TapGuardSeconds) return;
            Claimed?.Invoke();
        }

        // ---- layout -----------------------------------------------------------------------------

        private void SetTitle(string text)
        {
            title.text = text;
            titleShadow.text = text;
            float width = Width(title) + 52f + 6f;
            float x = (CardWidth - width) / 2f;
            At(ribbon, x, -24f, width, 46f);
            At(ribbonShadow, x, -20f, width, 46f);
            At(tabLeft, x - 16f, -12f, 22f, 34f);
            At(tabRight, x + width - 6f, -12f, 22f, 34f);
        }

        /// The stars row, then (Perfect) the badge, the satisfaction and the guests served bar.
        private void LayoutLeft()
        {
            float y = 32f + 96f;
            if (perfect)
            {
                y += 2f;
                float width = Width(perfectPill.GetComponentInChildren<TMP_Text>()) + 32f + 6f;
                At(perfectPill, LeftCentre - width / 2f, y, width, 30f);
                At(perfectShadow, LeftCentre - width / 2f, y + 3f, width, 30f);
                y += 30f;
            }

            y += 8f;
            float icon = smile.enabled ? 34f + 6f : 0f;
            float big = Width(satisfaction), small = Width(satisfactionLabel);
            float left = LeftCentre - (icon + big + 6f + small) / 2f;
            At((RectTransform)smile.transform, left, y + 3f, 34f, 34f);
            left += icon;
            // both texts align their baseline to the middle of a box: the baseline sits 32 px below y
            At((RectTransform)satisfaction.transform, left, y, big + 4f, 64f);
            At((RectTransform)satisfactionLabel.transform, left + big + 6f, y, small + 4f, 64f);
            y += 40f + 8f;

            At(served, LeftCentre - 125f, y, 250f, 33f);
        }

        /// Coins, Energy and Resort Value side by side; a reward of 0 is not shown.
        private void LayoutRewards()
        {
            int[] values = { coins, energy, resortValue };
            int count = 0;
            foreach (int value in values) if (value > 0) count++;
            float width = count > 0 ? (ColumnWidth - 6f * (count - 1)) / count : 0f;
            float x = 0f;
            for (int i = 0; i < rewardTiles.Length; i++)
            {
                bool shown = values[i] > 0;
                rewardTiles[i].gameObject.SetActive(shown);
                if (!shown) continue;
                rewardValues[i].text = "+" + values[i].ToString("N0");
                At(rewardTiles[i], x, 0f, width, 48f);
                x += width + 6f;
            }
        }

        // ---- building -----------------------------------------------------------------------------

        private void Build()
        {
            root = Overlay(transform, "S4 Wave Complete Canvas", SortingOrder);
            Fill(root, Dim, true); // the island keeps showing; taps do not reach it or the HUD
            stage = DesignKit.Stage(root, out safeArea);

            pop = Stretch(Rect("Pop", stage));
            card = At(Rect("Card", pop), 92f, 34f, CardWidth, 340f);
            Box(card, Paper, Ink, 26f, 3f, true);
            DesignKit.Shadow(card, 26f, 6f);

            BuildRays();
            BuildRibbon();
            BuildLeft();
            BuildRight();
        }

        private void BuildRibbon()
        {
            tabLeft = Rect("Ribbon Tab L", card);
            Box(tabLeft, RibbonShade, Ink, 6f, 3f);
            tabRight = Rect("Ribbon Tab R", card);
            Box(tabRight, RibbonShade, Ink, 6f, 3f);
            ribbonShadow = Rect("Ribbon Shadow", card);
            Box(ribbonShadow, Ink, Ink, 14f, 0f);
            ribbon = Rect("Ribbon", card);
            Bevel(ribbon, DesignKit.Ribbon, RibbonShade, 14f, 3f, 6f);

            title = Text(ribbon, "Title", "Wave complete!", 24f, Color.white, TextAlignmentOptions.Center, FontWeight.Title);
            Stretch((RectTransform)title.transform, 0f, 0f, 0f, 5f);
            titleShadow = TextShadow(title, RibbonShade, 2f);
        }

        private void BuildRays()
        {
            rays = Rect("Rays", card);
            rays.anchorMin = rays.anchorMax = new Vector2(0f, 1f);
            rays.pivot = new Vector2(0.5f, 0.5f);
            rays.anchoredPosition = new Vector2(16f + 35f + 110f, -(32f - 64f + 110f));
            rays.sizeDelta = new Vector2(220f, 220f);
            DesignKit.Image(rays, Rays()).color = new Color(1f, 1f, 1f, 0.5f);
        }

        private void BuildLeft()
        {
            for (int i = 0; i < stars.Length; i++)
            {
                RectTransform star = Rect("Star " + (i + 1), card);
                star.anchorMin = star.anchorMax = new Vector2(0f, 1f);
                star.pivot = new Vector2(0.5f, 0.5f);
                star.anchoredPosition = new Vector2(LeftCentre + StarOffsets[i], -(32f + 96f - StarLifts[i] - StarSizes[i] / 2f));
                star.sizeDelta = new Vector2(StarSizes[i], StarSizes[i]);
                stars[i] = DesignKit.Image(star, skin?.StarEmptyIcon);
            }

            perfectShadow = Rect("Perfect Shadow", card);
            Box(perfectShadow, Ink, Ink, 15f, 0f);
            perfectPill = Rect("Perfect", card);
            Box(perfectPill, Gold, Ink, 15f, 3f);
            perfectGroup = perfectPill.gameObject.AddComponent<CanvasGroup>();
            TMP_Text perfectText = Text(perfectPill, "Label", "PERFECT", 17f, GoldText, TextAlignmentOptions.Center, FontWeight.Title, 2f / 17f * 100f);
            Stretch((RectTransform)perfectText.transform, 0f, 0f, 0f, 2f);

            satisfaction = Text(card, "Satisfaction", "0%", 40f, Ink, TextAlignmentOptions.BaselineLeft, FontWeight.Title);
            satisfactionLabel = Text(card, "Satisfaction Label", "guest satisfaction", 13f, Muted, TextAlignmentOptions.BaselineLeft, FontWeight.ExtraBold);
            smile = DesignKit.Image(Rect("Smile", card), skin?.SmileIcon);

            served = Rect("Guests Served", card);
            Image guests = DesignKit.Image(At(Rect("Guests", served), 0f, -3f, 20f, 20f), skin?.GuestsIcon);
            TMP_Text servedLabel = Text(served, "Label", "Guests served", 12f, Muted, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold);
            float labelX = guests.enabled ? 24f : 0f;
            At((RectTransform)servedLabel.transform, labelX, 0f, 250f - labelX, 16f);
            servedValue = Text(served, "Value", "0 / 0", 12f, Ink, TextAlignmentOptions.MidlineRight, FontWeight.ExtraBold);
            At((RectTransform)servedValue.transform, 0f, 0f, 250f, 16f);
            RectTransform bar = At(Rect("Bar", served), 0f, 19f, 250f, 14f);
            Box(bar, Sand, Ink, 7f, 2f);
            servedFill = Rect("Fill", bar);
            servedFill.anchorMin = Vector2.zero;
            servedFill.anchorMax = new Vector2(1f, 1f);
            servedFill.offsetMin = new Vector2(2f, 2f);
            servedFill.offsetMax = new Vector2(-2f, -2f);
            Box(servedFill, SeaShade, SeaShade, 5f, 0f);
            Box(Stretch(Rect("Face", servedFill), 0f, 0f, 0f, 3f), Sea, Sea, 5f, 0f);
        }

        private void BuildRight()
        {
            greatRow = Rect("Went Great", card);
            Box(greatRow, GreatFill, Go, 12f, 2f);
            RectTransform tick = Rect("Tick", greatRow);
            tick.anchorMin = tick.anchorMax = new Vector2(0f, 0.5f);
            tick.pivot = new Vector2(0f, 0.5f);
            tick.anchoredPosition = new Vector2(10f, 0f);
            tick.sizeDelta = new Vector2(20f, 20f);
            DesignKit.Image(tick, Tick());
            TMP_Text great = Text(greatRow, "Label", "Went great", 13f, GreatText, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold);
            Stretch((RectTransform)great.transform, 36f, 0f, 10f, 0f);
            for (int i = 0; i < 5; i++)
            {
                RectTransform icon = Rect("Need " + (i + 1), greatRow);
                icon.anchorMin = icon.anchorMax = new Vector2(1f, 0.5f);
                icon.pivot = new Vector2(1f, 0.5f);
                icon.anchoredPosition = new Vector2(-10f - i * 34f, 0f);
                icon.sizeDelta = new Vector2(28f, 28f);
                greatIcons.Add(DesignKit.Image(icon, null));
            }

            nextLabel = Text(card, "Next Time", "NEXT TIME", 12f, Muted, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold, 1f / 12f * 100f);

            for (int i = 0; i < nextRows.Length; i++)
            {
                RectTransform row = Rect("Next " + (i + 1), card);
                Box(row, NextFill, Alert, 12f, 2f);
                RectTransform icon = Rect("Need", row);
                icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
                icon.pivot = new Vector2(0f, 0.5f);
                icon.anchoredPosition = new Vector2(5f, 0f);
                icon.sizeDelta = new Vector2(32f, 32f);
                nextIcons[i] = DesignKit.Image(icon, null);

                nextTitles[i] = Text(row, "Title", "", 13f, Ink, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold);
                At((RectTransform)nextTitles[i].transform, 45f, 4f, ColumnWidth - 45f - 44f, 18f);
                nextCauses[i] = Text(row, "Cause", "", 11f, GoldText, TextAlignmentOptions.MidlineLeft, FontWeight.Bold);
                At((RectTransform)nextCauses[i].transform, 45f, 21f, ColumnWidth - 45f - 44f, 15f);

                RectTransform cause = Rect("Cause Icon", row);
                cause.anchorMin = cause.anchorMax = new Vector2(1f, 0.5f);
                cause.pivot = new Vector2(1f, 0.5f);
                cause.anchoredPosition = new Vector2(-10f, 0f);
                cause.sizeDelta = new Vector2(28f, 28f);
                nextCauseIcons[i] = DesignKit.Image(cause, null);
                nextRows[i] = row;
            }

            rewards = At(Rect("Rewards", card), ColumnX, 218f, ColumnWidth, 48f);
            Sprite[] icons = { skin?.CoinIcon, skin?.EnergyIcon, skin?.CrownIcon };
            string[] labels = { "Coins", "Energy", "Resort Value" };
            for (int i = 0; i < rewardTiles.Length; i++)
            {
                RectTransform tile = Rect(labels[i], rewards);
                Box(tile, Color.white, Sand, 14f, 3f);
                RectTransform icon = Rect("Icon", tile);
                icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
                icon.pivot = new Vector2(0f, 0.5f);
                icon.anchoredPosition = new Vector2(5f, 0f);
                icon.sizeDelta = new Vector2(38f, 38f);
                DesignKit.Image(icon, icons[i]);
                rewardValues[i] = Text(tile, "Value", "+0", 18f, Ink, TextAlignmentOptions.MidlineLeft, FontWeight.Title);
                At((RectTransform)rewardValues[i].transform, 45f, 6f, 120f, 21f);
                TMP_Text label = Text(tile, "Label", labels[i], 10f, Muted, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold);
                RectTransform labelRect = At((RectTransform)label.transform, 45f, 27f, 0f, 13f);
                labelRect.anchorMax = new Vector2(1f, 1f);
                labelRect.offsetMin = new Vector2(45f, labelRect.offsetMin.y);
                labelRect.offsetMax = new Vector2(-5f, labelRect.offsetMax.y);
                // three tiles on a narrow card: "Resort Value" shrinks instead of running over the edge
                label.enableAutoSizing = true;
                label.fontSizeMin = 7f;
                label.fontSizeMax = 10f;
                rewardTiles[i] = tile;
            }

            RectTransform claim = At(Rect("Claim", card), ColumnX, 272f, ColumnWidth, 52f);
            Bevel(claim, Go, GoShade, 16f, 3f, 6f, true);
            DesignKit.Shadow(claim, 16f, 3f);
            TMP_Text label2 = Text(claim, "Label", "Claim", 22f, Color.white, TextAlignmentOptions.Center, FontWeight.Title);
            Stretch((RectTransform)label2.transform, 0f, 0f, 0f, 5f);
            TextShadow(label2, GoShade, 2f);
            Button button = claim.gameObject.AddComponent<Button>();
            button.targetGraphic = claim.GetComponent<Image>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(OnClaim);
            claim.gameObject.AddComponent<UiPress>();
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

        private static float EaseOutBack(float t)
        {
            float u = t - 1f;
            return 1f + 2.70158f * u * u * u + 1.70158f * u * u;
        }
    }
}
