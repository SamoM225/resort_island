using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Upgrades;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    /// The building upgrade panel: tap a building while the resort waits for the next wave and a sheet
    /// slides in from the right with its level, seats 3 → 5 → 7, the per-wave numbers and the price.
    /// During a wave it never opens and closes itself as soon as the wave starts (WR6).
    /// Built in code like BuildModeHud; added at runtime, so the scene needs no change.
    public class BuildingUpgradePanel : MonoBehaviour
    {
        private const float SheetWidth = 744f;
        private const float Pad = 36f;
        private const float OpenSeconds = 0.25f;

        private BuildingUpgradeService upgrades;
        private BuildingPlacer placer;
        private BuildModeHud buildHud;
        private PlayerEconomy economy;
        private WaveController waves;

        private RectTransform sheet;
        private Image buildingIcon;
        private TMP_Text titleText;
        private TMP_Text subtitleText;
        private UpgradeCardView card;
        private PlacedBuilding shown;
        private float openAmount;
        private bool open;
        private bool built;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInScene()
        {
            if (FindFirstObjectByType<BuildingUpgradePanel>() != null) return;
            BuildingPlacer scenePlacer = FindFirstObjectByType<BuildingPlacer>();
            if (scenePlacer != null) scenePlacer.gameObject.AddComponent<BuildingUpgradePanel>();
        }

        private void Start()
        {
            ResortIsland.Tutorial.TutorialBlockers.Register(this, () => open);
            upgrades = FindFirstObjectByType<BuildingUpgradeService>();
            placer = FindFirstObjectByType<BuildingPlacer>();
            buildHud = FindFirstObjectByType<BuildModeHud>();
            economy = FindFirstObjectByType<PlayerEconomy>();
            waves = FindFirstObjectByType<WaveController>();

            if (placer != null) placer.BuildingTapped += OnBuildingTapped;
            if (economy != null) economy.OnCoinsChanged += OnCoinsChanged;
            if (waves != null && waves.State != null) waves.State.Changed += OnStateChanged;
        }

        private void OnDestroy()
        {
            if (placer != null) placer.BuildingTapped -= OnBuildingTapped;
            if (economy != null) economy.OnCoinsChanged -= OnCoinsChanged;
            if (waves != null && waves.State != null) waves.State.Changed -= OnStateChanged;
            if (upgrades != null) upgrades.Upgraded -= OnUpgraded;
        }

        private void Update()
        {
            if (open && (shown == null || (buildHud != null && buildHud.IsOpen))) Close();

            float target = open ? 1f : 0f;
            if (Mathf.Approximately(openAmount, target)) return;
            openAmount = Mathf.MoveTowards(openAmount, target, Time.unscaledDeltaTime / OpenSeconds);
            float eased = 1f - Mathf.Pow(1f - openAmount, 3f);
            sheet.anchoredPosition = new Vector2(Mathf.Lerp(SheetWidth + 60f, -24f, eased), sheet.anchoredPosition.y);
            if (!open && openAmount <= 0f) sheet.gameObject.SetActive(false);
        }

        private void OnBuildingTapped(PlacedBuilding building)
        {
            if (upgrades == null || !upgrades.IsReady || building == null) return;
            // only while the resort waits for guests: never during a wave, and not over the build menu
            if (upgrades.State != GameState.AwaitingWave) return;
            if (buildHud != null && buildHud.IsOpen) return;

            Show(building);
        }

        public void Show(PlacedBuilding building)
        {
            if (!built) Build();
            shown = building;
            open = true;
            sheet.gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            open = false;
            shown = null;
        }

        private void OnStateChanged(GameState state)
        {
            if (state != GameState.AwaitingWave && open) Close();
        }

        private void OnCoinsChanged(int _)
        {
            if (open) Refresh();
        }

        private void OnUpgraded(PlacedBuilding building)
        {
            if (open && building == shown) Refresh();
        }

        private void OnUpgradeClicked()
        {
            if (shown == null || upgrades == null) return;
            upgrades.TryUpgrade(shown);
            Refresh();
        }

        private void Refresh()
        {
            if (!built || shown == null || upgrades == null) return;

            UpgradeOffer offer = upgrades.Offer(shown);
            if (offer == null || offer.Status == UpgradeStatus.NotBetweenWaves)
            {
                Close();
                return;
            }

            titleText.text = shown.Config.DisplayName;
            string need = shown.Config.ServedNeed != null ? shown.Config.ServedNeed.DisplayName : null;
            string staff = upgrades.HasWorker(shown) ? "has a Worker" : "no Worker right now";
            subtitleText.text = string.IsNullOrEmpty(need) ? staff : "Serves " + need + " · " + staff;
            buildingIcon.sprite = shown.Config.SpriteFor(shown.Rotation, shown.Level);
            card.Show(offer);
        }

        // ---- building ----------------------------------------------------------------------------

        private void Build()
        {
            built = true;
            upgrades.Upgraded += OnUpgraded;

            BuildMenuSkin skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            Sprite coin = skin != null ? skin.CoinIcon : null;
            int maxLevel = upgrades.Rules.MaxLevel;
            int maxSeats = upgrades.Rules.Seats(maxLevel);

            Canvas canvas = UpgradeUi.NewCanvas("Building Upgrade Canvas", transform, 45);
            RectTransform safeArea = UpgradeUi.NewRect("Safe Area", canvas.transform);
            UpgradeUi.Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            sheet = UpgradeUi.NewRect("Upgrade Sheet", safeArea);
            sheet.anchorMin = new Vector2(1f, 0f);
            sheet.anchorMax = new Vector2(1f, 1f);
            sheet.pivot = new Vector2(1f, 0.5f);
            sheet.sizeDelta = new Vector2(SheetWidth, -48f);
            sheet.anchoredPosition = new Vector2(SheetWidth + 60f, 0f);
            UpgradeUi.Fill(sheet, UpgradeUi.Paper, UpgradeUi.Ink, 40, 6, true);

            float inner = SheetWidth - Pad * 2f;

            RectTransform iconBox = UpgradeUi.TopLeft("Icon", sheet, Pad, 30f, 88f, 88f);
            UpgradeUi.Fill(iconBox, UpgradeUi.Panel, UpgradeUi.Ink, 24, 4);
            RectTransform iconRect = UpgradeUi.NewRect("Building", iconBox);
            UpgradeUi.Stretch(iconRect, 8f, 8f, 8f, 8f);
            buildingIcon = UpgradeUi.Icon(iconRect, null, Color.white);

            titleText = UpgradeUi.Text(UpgradeUi.TopLeft("Title", sheet, Pad + 108f, 30f, inner - 220f, 50f), "", 40f, UpgradeUi.Ink);
            subtitleText = UpgradeUi.Text(UpgradeUi.TopLeft("Subtitle", sheet, Pad + 108f, 82f, inner - 220f, 34f), "", 24f, UpgradeUi.Muted, bold: false);
            UpgradeUi.CloseButton(UpgradeUi.TopLeft("Close", sheet, SheetWidth - Pad - 88f, 30f, 88f, 88f), Close);

            card = new UpgradeCardView(coin);
            card.UpgradeClicked += OnUpgradeClicked;
            card.BuildLevels(sheet, Pad, 144f, maxLevel);
            card.BuildSeats(sheet, Pad, 208f, inner, 140f, maxSeats);
            card.BuildStats(sheet, Pad, 364f, inner, false);
            UpgradeUi.Text(UpgradeUi.TopLeft("Note", sheet, Pad, 480f, inner, 60f),
                "More seats, same service speed. Worth it when the queue grows even with a Worker here.",
                22f, UpgradeUi.Muted, TextAlignmentOptions.TopLeft, false, true);
            card.BuildAction(sheet, Pad, 556f, inner, 104f);

            sheet.gameObject.SetActive(false);
        }
    }
}
