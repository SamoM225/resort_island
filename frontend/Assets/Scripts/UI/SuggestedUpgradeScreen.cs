using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Analytics;
using ResortIsland.Backend;
using ResortIsland.Config;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Upgrades;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    /// S5 Suggested upgrade: after Claim on Wave Complete it suggests upgrading the building whose need was
    /// in BOTTLENECK the longest this wave (AC6) and says why. Upgrade or Skip; either way the UPGRADE step
    /// goes on (to S9 when an area unlocks, then AWAITING_WAVE). A wave without a bottleneck shows nothing.
    /// It also records the bottlenecks during the wave. Built in code; added at runtime.
    public class SuggestedUpgradeScreen : MonoBehaviour, IUpgradeStepScreen
    {
        public const int StepOrder = 100;

        private const float CardWidth = 1120f;
        private const float CardHeight = 650f;
        private const float Pad = 44f;

        private WaveController waves;
        private BuildingUpgradeService upgrades;
        private PlayerEconomy economy;
        private BottleneckTracker bottlenecks;

        private GameObject root;
        private Image buildingIcon;
        private TMP_Text subtitleText;
        private TMP_Text nameText;
        private TMP_Text reasonText;
        private TMP_Text coinsText;
        private UpgradeCardView card;
        private bool built;

        private PlacedBuilding suggested;
        private UpgradeRecommendation recommendation;
        private Action closed;
        private UpgradeTakeRateTracker takeRate;

        public int Order => StepOrder;
        public bool IsOpen => closed != null;
        public BottleneckTracker Bottlenecks => bottlenecks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInScene()
        {
            if (FindFirstObjectByType<SuggestedUpgradeScreen>() != null) return;
            WaveController sceneWaves = FindFirstObjectByType<WaveController>();
            if (sceneWaves != null) sceneWaves.gameObject.AddComponent<SuggestedUpgradeScreen>();
        }

        private void Start()
        {
            waves = GetComponent<WaveController>();
            if (waves == null) waves = FindFirstObjectByType<WaveController>();
            upgrades = FindFirstObjectByType<BuildingUpgradeService>();
            economy = FindFirstObjectByType<PlayerEconomy>();

            WaveSystemConfig wave = GameConfigService.Current?.WaveSystem;
            if (waves == null || wave == null)
            {
                Debug.LogError("[SuggestedUpgradeScreen] Wave controller or wave configs are missing, S5 will not show.");
                return;
            }

            bottlenecks = new BottleneckTracker(wave.BottleneckThreshold, wave.BottleneckHysteresisS);
            waves.UpgradeStep.Add(this);
            if (waves.State != null) waves.State.Changed += OnStateChanged;
            if (economy != null) economy.OnCoinsChanged += OnCoinsChanged;
        }

        private void OnDestroy()
        {
            if (waves != null)
            {
                waves.UpgradeStep.Remove(this);
                if (waves.State != null) waves.State.Changed -= OnStateChanged;
            }
            if (economy != null) economy.OnCoinsChanged -= OnCoinsChanged;
        }

        private void OnStateChanged(GameState state)
        {
            if (state == GameState.WaveIncoming) bottlenecks.Reset();
        }

        // ---- recording the bottlenecks during the wave ---------------------------------------------

        private void Update()
        {
            if (bottlenecks == null || waves == null || waves.State == null) return;
            // arrival and drain both run in WAVE_ACTIVE; a paused game has deltaTime 0
            if (waves.State.Current != GameState.WaveActive) return;

            Dictionary<string, PlacedBuilding> byNeed = BuildingsByNeed();
            foreach (IBuildingQueue queue in waves.BuildingQueues)
            {
                byNeed.TryGetValue(queue.NeedId, out PlacedBuilding building);
                bool staffed = building != null && upgrades != null && upgrades.HasWorker(building);
                bottlenecks.Tick(queue.NeedId, queue.Waiting, staffed, Time.deltaTime);
            }
        }

        private Dictionary<string, PlacedBuilding> BuildingsByNeed()
        {
            var byNeed = new Dictionary<string, PlacedBuilding>();
            if (upgrades == null) return byNeed;
            foreach (PlacedBuilding building in upgrades.BuildingsInConfigOrder())
            {
                string need = upgrades.NeedOf(building);
                if (need != null && !byNeed.ContainsKey(need)) byNeed.Add(need, building);
            }
            return byNeed;
        }

        // ---- the UPGRADE step ----------------------------------------------------------------------

        public bool TryOpen(Action onClosed)
        {
            if (bottlenecks == null || upgrades == null || !upgrades.IsReady) return false;

            var candidates = new List<UpgradeCandidate>();
            var buildingById = new Dictionary<string, PlacedBuilding>();
            foreach (PlacedBuilding building in upgrades.BuildingsInConfigOrder())
            {
                string need = upgrades.NeedOf(building);
                if (need == null || buildingById.ContainsKey(building.Config.Id)) continue;
                buildingById.Add(building.Config.Id, building);
                candidates.Add(new UpgradeCandidate(building.Config.Id, need, building.Level,
                    bottlenecks.BottleneckSeconds(need), bottlenecks.StaffedBottleneckSeconds(need)));
            }

            recommendation = UpgradeRecommender.Recommend(candidates, upgrades.Rules);
            if (recommendation == null || !buildingById.TryGetValue(recommendation.BuildingId, out suggested))
                return false;

            if (!built) Build();
            closed = onClosed;
            root.SetActive(true);
            Refresh();

            // upgrade_take_rate; the analytics service may start after this screen, so it is looked up now
            IAnalytics analytics = AnalyticsService.Current;
            takeRate = analytics != null ? new UpgradeTakeRateTracker(analytics) : null;
            takeRate?.Offered(suggested.Config.Id, upgrades.Rules.Clamp(suggested.Level) + 1);
            return true;
        }

        private void Close()
        {
            if (root != null) root.SetActive(false);
            suggested = null;
            recommendation = null;
            Action done = closed;
            closed = null;
            done?.Invoke();
        }

        private void OnUpgradeClicked()
        {
            if (suggested == null || upgrades == null) return;
            if (upgrades.TryUpgrade(suggested) == UpgradeStatus.Available)
            {
                takeRate?.Taken(suggested.Config.Id, suggested.Level);
                Close();
            }
            else
                Refresh();
        }

        private void OnCoinsChanged(int _)
        {
            if (IsOpen) Refresh();
        }

        private void Refresh()
        {
            if (!built || suggested == null || recommendation == null) return;

            UpgradeOffer offer = upgrades.Offer(suggested);
            if (offer == null) return;

            string building = suggested.Config.DisplayName;
            string need = suggested.Config.ServedNeed != null ? suggested.Config.ServedNeed.DisplayName : building;
            int seconds = Math.Max(1, recommendation.BottleneckSecondsRounded);

            nameText.text = building + " · Lv" + offer.Level + " → Lv" + offer.NextLevel;
            subtitleText.text = "After Wave " + waves.State.NextWave + " · upgrades happen between waves";
            reasonText.text = recommendation.Reason == UpgradeReason.SeatsFull
                ? need + " had the longest queue this wave — " + seconds + " s, even with a Worker there. " +
                  "Every seat was busy, so more seats fix it."
                : need + " queued for " + seconds + " s, mostly while " + building + " had no Worker. " +
                  "More seats let it cope on its own (Lv" + offer.NextLevel + ": ~" + offer.NextPerWaveAlone + " per wave without a Worker).";
            buildingIcon.sprite = suggested.Config.SpriteFor(suggested.Rotation, suggested.Level);
            coinsText.text = "You have " + UpgradeUi.Coins(upgrades.Coins) + " Coins. You can also tap any building on the island before the next wave.";
            card.Show(offer);
        }

        // ---- building ------------------------------------------------------------------------------

        private void Build()
        {
            built = true;

            BuildMenuSkin skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            Sprite coin = skin != null ? skin.CoinIcon : null;
            int maxSeats = upgrades.Rules.Seats(upgrades.Rules.MaxLevel);

            Canvas canvas = UpgradeUi.NewCanvas("Suggested Upgrade Canvas", transform, 60);
            root = canvas.gameObject;

            // the dim layer also blocks taps on the island while S5 is open
            RectTransform dimRect = UpgradeUi.NewRect("Dim", canvas.transform);
            UpgradeUi.Stretch(dimRect);
            Image dim = dimRect.gameObject.AddComponent<Image>();
            dim.color = UpgradeUi.Dim;
            dim.raycastTarget = true;

            RectTransform safeArea = UpgradeUi.NewRect("Safe Area", canvas.transform);
            UpgradeUi.Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform cardRect = UpgradeUi.NewRect("S5 Card", safeArea);
            cardRect.anchorMin = cardRect.anchorMax = cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(CardWidth, CardHeight);
            UpgradeUi.Fill(cardRect, UpgradeUi.Paper, UpgradeUi.Ink, 44, 6, true);

            float inner = CardWidth - Pad * 2f;
            UpgradeUi.Text(UpgradeUi.TopLeft("Title", cardRect, Pad, 30f, 520f, 56f), "Suggested upgrade", 44f, UpgradeUi.Ink);
            subtitleText = UpgradeUi.Text(UpgradeUi.TopLeft("Subtitle", cardRect, Pad + 520f, 40f, inner - 520f, 40f),
                "", 22f, UpgradeUi.Muted, TextAlignmentOptions.MidlineRight, false);

            RectTransform iconBox = UpgradeUi.TopLeft("Icon", cardRect, Pad, 110f, 112f, 112f);
            UpgradeUi.Fill(iconBox, UpgradeUi.Panel, UpgradeUi.Ink, 28, 4);
            RectTransform iconRect = UpgradeUi.NewRect("Building", iconBox);
            UpgradeUi.Stretch(iconRect, 10f, 10f, 10f, 10f);
            buildingIcon = UpgradeUi.Icon(iconRect, null, Color.white);

            nameText = UpgradeUi.Text(UpgradeUi.TopLeft("Name", cardRect, Pad + 140f, 108f, inner - 140f, 46f), "", 36f, UpgradeUi.Ink);
            reasonText = UpgradeUi.Text(UpgradeUi.TopLeft("Reason", cardRect, Pad + 140f, 158f, inner - 140f, 104f),
                "", 26f, new Color32(0x2B, 0x46, 0x51, 0xFF), TextAlignmentOptions.TopLeft, false, true);

            card = new UpgradeCardView(coin);
            card.UpgradeClicked += OnUpgradeClicked;
            card.BuildSeats(cardRect, Pad, 284f, 520f, 148f, maxSeats);
            card.BuildStats(cardRect, Pad + 540f, 284f, inner - 540f, true);
            card.BuildAction(cardRect, Pad, 456f, inner - 272f, 104f);

            RectTransform skip = UpgradeUi.TopLeft("Skip", cardRect, CardWidth - Pad - 252f, 456f, 252f, 104f);
            UpgradeUi.Button(skip, UpgradeUi.Ghost, UpgradeUi.Ink, "Skip for now", 30f, Close, out _);

            coinsText = UpgradeUi.Text(UpgradeUi.TopLeft("Coins", cardRect, Pad, 578f, inner, 40f), "", 22f, UpgradeUi.Muted, bold: false);

            root.SetActive(false);
        }
    }
}
