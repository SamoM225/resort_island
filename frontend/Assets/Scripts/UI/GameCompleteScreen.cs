using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Save;
using ResortIsland.Waves;
using static ResortIsland.UI.DesignKit;

namespace ResortIsland.UI
{
    /// S8 Game Complete, laid out 1:1 from the HTML design "S8 Game Complete" (844 × 390 artboard): the
    /// finished island under a dark gradient and confetti; left the headline, Resort Value and the totals,
    /// right every wave's rating and Play again, the only action.
    public class GameCompleteScreen : MonoBehaviour, IFinalScreenView
    {
        /// Over the HUD (30), the Guest needs panel (40), the tutorial (50) and S9 (60): the game is over.
        private const int SortingOrder = 70;
        private const float TapGuardSeconds = 0.45f;
        private const float PanelX = 844f - 24f - 430f;
        private const float PanelWidth = 430f;
        private const float PanelHeight = 350f;

        private static readonly Color Shade = new Color(20f / 255f, 27f / 255f, 36f / 255f, 1f);
        private static readonly Color PerfectFill = new Color32(0xFF, 0xF3, 0xCF, 0xFF);
        private static readonly Color PerfectEdge = new Color32(0xE8, 0xB5, 0x3C, 0xFF);

        private static readonly (float x, Color color, float duration, float delay)[] Confetti =
        {
            (60f, new Color32(0xF0, 0x7B, 0x45, 0xFF), 5.2f, 0f),
            (150f, new Color32(0xFF, 0xD1, 0x66, 0xFF), 4.1f, 1.3f),
            (236f, new Color32(0x3F, 0xB9, 0x4A, 0xFF), 6f, 0.6f),
            (320f, new Color32(0x3A, 0x8F, 0xD8, 0xFF), 4.8f, 2.2f),
            (410f, new Color32(0xE2, 0x57, 0x4C, 0xFF), 5.6f, 0.2f),
            (520f, new Color32(0xFF, 0xD1, 0x66, 0xFF), 4.4f, 3f),
            (640f, new Color32(0xF0, 0x7B, 0x45, 0xFF), 5.9f, 1.8f),
            (760f, new Color32(0x3F, 0xB9, 0x4A, 0xFF), 4.6f, 0.9f),
        };

        public event Action PlayAgain;

        private BuildMenuSkin skin;
        private RectTransform root;
        private RectTransform safeArea;
        private RectTransform stage;
        private readonly List<RectTransform> confetti = new List<RectTransform>();

        private RectTransform badge, badgeShadow;
        private TMP_Text badgeText;
        private TMP_Text resortValue;
        private TMP_Text satisfaction, movesBefore, movesIn;
        private TMP_Text perfectCount;
        private RectTransform waveList;
        private readonly List<(RectTransform row, CanvasGroup fade, float x)> rows = new List<(RectTransform, CanvasGroup, float)>();

        private float shownAt;
        private bool pushed;

        public bool IsOpen => root != null && root.gameObject.activeSelf;

        public static GameCompleteScreen Create(GameObject host) => host.AddComponent<GameCompleteScreen>();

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

            // fall: from 30 px above to 430 px below the top, turning 540°, each on its own clock
            for (int i = 0; i < confetti.Count; i++)
            {
                var piece = Confetti[i];
                float t = time - piece.delay;
                bool falling = t >= 0f;
                confetti[i].gameObject.SetActive(falling);
                if (!falling) continue;
                float k = t / piece.duration % 1f;
                confetti[i].anchoredPosition = new Vector2(piece.x, -(-20f + Mathf.Lerp(-30f, 430f, k)));
                confetti[i].localRotation = Quaternion.Euler(0f, 0f, -540f * k);
            }

            // rowIn: 0.35 s each, 0.07 s apart, sliding in 14 px from the right
            for (int i = 0; i < rows.Count; i++)
            {
                float k = Mathf.Clamp01((time - 0.1f - i * 0.07f) / 0.35f);
                k = 1f - (1f - k) * (1f - k);
                rows[i].fade.alpha = k;
                Vector2 position = rows[i].row.anchoredPosition;
                rows[i].row.anchoredPosition = new Vector2(rows[i].x + 14f * (1f - k), position.y);
            }
        }

        public void Show(FinalSummary summary)
        {
            if (summary == null) return;

            bool opening = !IsOpen;
            // TMP measures text only once its object is active
            if (opening) root.gameObject.SetActive(true);

            IReadOnlyList<WaveRecordSave> waves = summary.Waves.Where(wave => wave != null).OrderBy(wave => wave.wave).ToList();
            int waveCount = Math.Max(waves.Count, waves.Count > 0 ? waves.Max(wave => wave.wave) : 0);
            badgeText.text = GameCompleteTexts.WavesDone(waveCount).ToUpperInvariant();
            float badgeWidth = Width(badgeText) + 24f + 6f;
            At(badge, 28f, 22f, badgeWidth, 26f);
            At(badgeShadow, 28f, 25f, badgeWidth, 26f);

            resortValue.text = summary.ResortValue.ToString("N0");
            satisfaction.text = Mathf.RoundToInt((float)summary.AverageSatisfaction) + "%";
            movesBefore.text = summary.MovesBeforeWave.ToString();
            movesIn.text = summary.MovesInWave.ToString();
            perfectCount.text = GameCompleteTexts.PerfectCount(waves) + " × Perfect";
            BuildRows(waves);

            if (opening)
            {
                shownAt = Time.unscaledTime;
                Update();
                if (!pushed) ModalScreens.Push();
                pushed = true;
            }
        }

        private void OnPlayAgain()
        {
            if (Time.unscaledTime - shownAt < TapGuardSeconds) return;
            PlayAgain?.Invoke();
        }

        // ---- wave rows ------------------------------------------------------------------------------

        /// Two columns, top to bottom then right; rows shrink when there are more than 8 waves.
        private void BuildRows(IReadOnlyList<WaveRecordSave> waves)
        {
            foreach (var row in rows) Destroy(row.row.gameObject);
            rows.Clear();

            int lines = Mathf.Max(1, Mathf.CeilToInt(waves.Count / 2f));
            float available = waveList.rect.height;
            float height = Mathf.Min(38f, (available - 6f * (lines - 1)) / lines);
            float width = (waveList.rect.width - 6f) / 2f;

            for (int i = 0; i < waves.Count; i++)
            {
                WaveRecordSave wave = waves[i];
                bool perfect = wave.rating >= WaveRating.Perfect;
                float x = (i % 2) * (width + 6f);
                RectTransform row = At(Rect("Wave " + wave.wave, waveList), x, (i / 2) * (height + 6f), width, height);
                Box(row, perfect ? PerfectFill : Color.white, perfect ? PerfectEdge : Sand, 12f, 2f);
                CanvasGroup fade = row.gameObject.AddComponent<CanvasGroup>();
                fade.alpha = 0f;

                RectTransform number = Rect("Number", row);
                number.anchorMin = number.anchorMax = number.pivot = new Vector2(0f, 0.5f);
                number.anchoredPosition = new Vector2(8f, 0f);
                number.sizeDelta = new Vector2(22f, 22f);
                Box(number, Ink, Ink, 7f, 0f);
                TMP_Text n = Text(number, "Value", wave.wave.ToString(), 13f, Color.white, TextAlignmentOptions.Center, FontWeight.Title);
                Stretch((RectTransform)n.transform, 0f, 0f, 0f, 1f);

                if (perfect)
                {
                    TMP_Text label = Text(row, "Perfect Label", "PERFECT", 11f, GoldText, TextAlignmentOptions.Center, FontWeight.Title, 1f / 11f * 100f);
                    float w = Width(label) + 14f + 4f;
                    RectTransform pill = Rect("Perfect", row);
                    pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0f, 0.5f);
                    pill.anchoredPosition = new Vector2(38f, 0f);
                    pill.sizeDelta = new Vector2(w, 19f);
                    Box(pill, Gold, Ink, 9.5f, 2f);
                    label.transform.SetParent(pill, false);
                    Stretch((RectTransform)label.transform, 0f, 0f, 0f, 1f);
                }
                else
                {
                    int lit = GameCompleteTexts.Stars(wave.rating);
                    for (int s = 0; s < 5; s++)
                    {
                        RectTransform star = Rect("Star " + (s + 1), row);
                        star.anchorMin = star.anchorMax = star.pivot = new Vector2(0f, 0.5f);
                        star.anchoredPosition = new Vector2(38f + s * 17f, 0f);
                        star.sizeDelta = new Vector2(17f, 17f);
                        DesignKit.Image(star, s < lit ? skin?.StarIcon : skin?.StarEmptyIcon);
                    }
                }

                TMP_Text sat = Text(row, "Satisfaction", Mathf.RoundToInt(wave.satisfaction) + "%", 15f, Ink, TextAlignmentOptions.MidlineRight, FontWeight.Title);
                Stretch((RectTransform)sat.transform, 100f, 0f, 12f, 0f);
                rows.Add((row, fade, x));
            }
        }

        // ---- building -----------------------------------------------------------------------------

        private void Build()
        {
            root = Overlay(transform, "S8 Game Complete Canvas", SortingOrder);
            // the finished island, darker towards the panel
            DesignKit.Image(root, Gradient("s8-shade", Shade, new Vector2(0f, 0.35f), new Vector2(0.55f, 0.7f), new Vector2(1f, 0.8f)), true)
                .preserveAspect = false;
            stage = DesignKit.Stage(root, out safeArea);

            foreach (var piece in Confetti)
            {
                RectTransform bit = Rect("Confetti", stage);
                bit.anchorMin = bit.anchorMax = new Vector2(0f, 1f);
                bit.pivot = new Vector2(0.5f, 0.5f);
                bit.sizeDelta = new Vector2(12f, 16f);
                Box(bit, piece.color, Ink, 2f, 2f);
                confetti.Add(bit);
            }

            BuildLeft();
            BuildPanel();
        }

        private void BuildLeft()
        {
            badgeShadow = Rect("Badge Shadow", stage);
            Box(badgeShadow, Ink, Ink, 13f, 0f);
            badge = Rect("Badge", stage);
            Box(badge, DesignKit.Ribbon, Ink, 13f, 3f);
            badgeText = Text(badge, "Label", "ALL WAVES DONE", 13f, Color.white, TextAlignmentOptions.Center, FontWeight.Title, 2f / 13f * 100f);
            Stretch((RectTransform)badgeText.transform, 0f, 0f, 0f, 1f);

            TMP_Text headline = Text(stage, "Headline", "Your resort\nis complete!", 44f, Paper, TextAlignmentOptions.TopLeft, FontWeight.Title);
            headline.lineSpacing = -14f;
            headline.outlineWidth = 0.16f;
            headline.outlineColor = (Color32)Ink;
            At((RectTransform)headline.transform, 28f, 58f, 330f, 92f);
            TMP_Text headlineShadow = TextShadow(headline, Ink, 5f);
            headlineShadow.lineSpacing = headline.lineSpacing;
            headlineShadow.outlineWidth = headline.outlineWidth;
            headlineShadow.outlineColor = (Color32)Ink;

            RectTransform value = At(Rect("Resort Value", stage), 28f, 164f, 330f, 78f);
            Box(value, Paper, Ink, 20f, 3f);
            DesignKit.Shadow(value, 20f, 5f);
            RectTransform crown = At(Rect("Crown", value), 7f, 7f, 64f, 64f);
            DesignKit.Image(crown, skin?.CrownIcon);
            TMP_Text valueLabel = Text(value, "Label", "RESORT VALUE", 11f, Muted, TextAlignmentOptions.MidlineLeft, FontWeight.ExtraBold, 1f / 11f * 100f);
            At((RectTransform)valueLabel.transform, 75f, 15f, 240f, 15f);
            resortValue = Text(value, "Value", "0", 34f, Ink, TextAlignmentOptions.MidlineLeft, FontWeight.Title);
            At((RectTransform)resortValue.transform, 75f, 30f, 240f, 36f);

            float tileWidth = (330f - 16f) / 3f;
            satisfaction = StatTile(0, tileWidth, "avg. satisfaction");
            movesBefore = StatTile(1, tileWidth, "moves before waves");
            movesIn = StatTile(2, tileWidth, "moves during waves");
        }

        private TMP_Text StatTile(int index, float width, string caption)
        {
            RectTransform tile = At(Rect(caption, stage), 28f + index * (width + 8f), 252f, width, 62f);
            Box(tile, Paper, Ink, 14f, 3f);
            TMP_Text value = Text(tile, "Value", "0", 22f, Ink, TextAlignmentOptions.Center, FontWeight.Title);
            At((RectTransform)value.transform, 0f, 8f, width, 28f);
            TMP_Text label = Text(tile, "Label", caption, 10f, Muted, TextAlignmentOptions.Center, FontWeight.ExtraBold);
            At((RectTransform)label.transform, 0f, 37f, width, 14f);
            return value;
        }

        private void BuildPanel()
        {
            RectTransform panel = At(Rect("Every Wave", stage), PanelX, 20f, PanelWidth, PanelHeight);
            Box(panel, Paper, Ink, 24f, 3f, true);
            DesignKit.Shadow(panel, 24f, 6f);

            TMP_Text heading = Text(panel, "Heading", "Every wave", 20f, Ink, TextAlignmentOptions.MidlineLeft, FontWeight.Title);
            At((RectTransform)heading.transform, 17f, 15f, 250f, 26f);
            perfectCount = Text(panel, "Perfect Count", "0 × Perfect", 12f, Muted, TextAlignmentOptions.MidlineRight, FontWeight.ExtraBold);
            At((RectTransform)perfectCount.transform, PanelWidth - 17f - 200f, 18f, 200f, 22f);

            // between the heading and Play again
            waveList = At(Rect("Waves", panel), 17f, 50f, PanelWidth - 34f, 279f - 8f - 50f);

            RectTransform button = At(Rect("Play Again", panel), 17f, PanelHeight - 17f - 54f, PanelWidth - 34f, 54f);
            Bevel(button, Go, GoShade, 16f, 3f, 6f, true);
            DesignKit.Shadow(button, 16f, 3f);
            TMP_Text label = Text(button, "Label", "Play again", 22f, Color.white, TextAlignmentOptions.Center, FontWeight.Title);
            float labelWidth = Width(label);
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = labelRect.anchorMax = labelRect.pivot = new Vector2(0.5f, 0.5f);
            labelRect.sizeDelta = new Vector2(labelWidth + 4f, 40f);
            labelRect.anchoredPosition = new Vector2(15f, 2.5f);
            TextShadow(label, GoShade, 2f);
            RectTransform icon = Rect("Icon", button);
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(22f, 22f);
            icon.anchoredPosition = new Vector2(15f - labelWidth / 2f - 8f - 11f, 2.5f);
            DesignKit.Image(icon, Replay());

            Button tap = button.gameObject.AddComponent<Button>();
            tap.targetGraphic = button.GetComponent<Image>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(OnPlayAgain);
            button.gameObject.AddComponent<UiPress>();
        }
    }
}
