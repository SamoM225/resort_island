using ResortIsland.Economy;
using ResortIsland.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// The wave timer at the top while a wave runs: "Wave 3 · arrivals" with the time left until the last
    /// guests land, then "Wave 3 · serving" with the guests still to serve. It sits in the middle of the free
    /// screen: the whole width with the Guest needs panel closed, left of the panel while it is open (it
    /// follows the panel as it slides). "End wave" under it ends the wave early after a second tap.
    /// The Energy label sits at the top left while the timer is on (the stats row is hidden then, and Energy
    /// is only spent during a wave); the timer never slides under it.
    public class WaveTimerHud : MonoBehaviour
    {
        private const float RefreshSeconds = 0.1f;
        private const float GroupWidth = 331f;   // the stopwatch hangs 11 px over the left end of the 320 px pill
        private const float SideMargin = 8f;
        private const float ConfirmSeconds = 3f;
        private const float EnergyWidth = 90f;   // the icon hangs over the left end of the 76 px pill
        private const float EnergyGap = 8f;

        public static WaveTimerHud Instance { get; private set; }

        /// True while the timer is on screen (the game HUD hides its stats row then).
        public static bool Showing => Instance != null && Instance.canvas != null && Instance.canvas.enabled;

        private WaveController waves;
        private PlayerEconomy economy;
        private Canvas canvas;
        private RectTransform area;
        private RectTransform group;
        private TextMeshProUGUI title;
        private TextMeshProUGUI time;
        private TextMeshProUGUI energyText;
        private RectTransform barTrack;
        private RectTransform barFill;
        private RectTransform endButton;
        private Image endImage;
        private TextMeshProUGUI endText;
        private bool hidden;
        private float refreshTimer;
        private float confirmUntil = -1f;
        private bool confirmShown;
        private int shownEnergy = -1;

        public static WaveTimerHud Create(WaveController waves)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Wave Timer Hud");
            var hud = go.AddComponent<WaveTimerHud>();
            hud.waves = waves;
            hud.economy = FindFirstObjectByType<PlayerEconomy>();
            hud.Build();
            return hud;
        }

        /// Hidden while a full-screen mode (the build menu) is on.
        public void SetHidden(bool value) => hidden = value;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Update()
        {
            if (canvas == null) return;
            bool visible = !hidden && Running();
            if (canvas.enabled != visible) canvas.enabled = visible;
            if (!visible)
            {
                confirmUntil = -1f;
                return;
            }

            Center();
            RefreshEnergy();

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = RefreshSeconds;
            Refresh();
        }

        private bool Running()
        {
            if (waves == null || waves.State == null) return false;
            GameState state = waves.State.Current;
            return state == GameState.WaveIncoming || state == GameState.WaveActive || state == GameState.WaveResolving;
        }

        // every frame, so the number drops the moment a Speed Up is paid
        private void RefreshEnergy()
        {
            if (economy == null || energyText == null) return;
            int energy = economy.Energy;
            if (energy == shownEnergy) return;
            shownEnergy = energy;
            energyText.text = energy.ToString("N0");
        }

        // the middle of the screen part the Guest needs panel leaves free, right of the Energy label
        private void Center()
        {
            float width = area.rect.width;
            float covered = GuestNeedsPanel.Instance != null ? GuestNeedsPanel.Instance.CoveredWidth : 0f;
            float left = SideMargin + EnergyWidth + EnergyGap;
            float x = (width - covered - GroupWidth) * 0.5f;
            x = Mathf.Max(left, Mathf.Min(x, width - GroupWidth - SideMargin));
            group.anchoredPosition = new Vector2(Mathf.Round(x), 0f);
        }

        private void Refresh()
        {
            GameState state = waves.State.Current;
            int wave = waves.State.NextWave;
            WaveArrivals arrivals = waves.Arrivals != null ? waves.Arrivals.Current : null;

            float progress;
            if (state == GameState.WaveIncoming || arrivals == null)
            {
                title.text = $"Wave {wave} · docking";
                time.text = string.Empty;
                progress = 0f;
            }
            else if (state == GameState.WaveActive && !arrivals.TimerEnded)
            {
                title.text = $"Wave {wave} · arrivals";
                time.text = GuestNeedsModel.Clock(arrivals.Duration - arrivals.Elapsed);
                progress = (float)(arrivals.Elapsed / arrivals.Duration);
            }
            else
            {
                int total = 0, served = 0;
                WavePlan plan = waves.Planner != null ? waves.Planner.Plan(wave) : null;
                if (plan?.Needs != null)
                    foreach (NeedDemand need in plan.Needs)
                    {
                        if (need == null) continue;
                        total += need.Units;
                        if (waves.NeedsProgress != null) served += Mathf.Min(need.Units, waves.NeedsProgress.Served(need.NeedId));
                    }
                title.text = $"Wave {wave} · serving";
                time.text = $"{Mathf.Max(0, total - served)} left";
                progress = total > 0 ? served / (float)total : 1f;
            }

            float width = barTrack.rect.width * Mathf.Clamp01(progress);
            barFill.sizeDelta = new Vector2(width > 0f ? Mathf.Max(7f, width) : 0f, barFill.sizeDelta.y);
            barFill.gameObject.SetActive(width > 0f);

            bool canEnd = waves.CanEndWaveEarly;
            if (endButton.gameObject.activeSelf != canEnd) endButton.gameObject.SetActive(canEnd);
            ShowConfirm(canEnd && Time.unscaledTime < confirmUntil);
        }

        // the first tap asks, the second (within a few seconds) ends the wave
        private void EndTapped()
        {
            if (waves == null || !waves.CanEndWaveEarly) return;
            if (Time.unscaledTime < confirmUntil)
            {
                confirmUntil = -1f;
                ShowConfirm(false);
                waves.EndWaveEarly();
                return;
            }
            confirmUntil = Time.unscaledTime + ConfirmSeconds;
            ShowConfirm(true);
        }

        private void ShowConfirm(bool confirm)
        {
            if (confirm == confirmShown) return;
            confirmShown = confirm;
            SetShape(endImage, confirm ? Red : Ink, confirm ? Red : Ink, 8f, 0f);
            endText.text = confirm ? "Tap to end" : "End wave";
        }

        private void Build()
        {
            BuildMenuSkin skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            canvas = NewCanvas("Wave Timer Canvas", 35);
            area = SafeArea(canvas.transform);

            group = At("Wave Timer", area, 0f, 0f, GroupWidth, 110f);

            // the mock: a dark pill 320 x 50 at y 17 with a soft dark shadow, the stopwatch over its left end
            Shape(At("Shadow", group, 13f, 19f, 320f, 50f), Hex(0x141B24), Hex(0x141B24), 12f, 0f);
            RectTransform pill = At("Pill", group, 11f, 17f, 320f, 50f);
            Shape(pill, Ink, Ink, 12f, 0f);

            title = Label(pill, "Title", FontWeight.ExtraBold, 15f, White, 55f, 13f, 200f);
            time = Label(pill, "Time", FontWeight.ExtraBold, 15f, White, 205f, 14f, 100f, TextAlignmentOptions.TopRight);

            barTrack = At("Bar", pill, 55f, 35f, 250f, 7f);
            Shape(barTrack, Hex(0x3C4A59), Hex(0x3C4A59), 3.5f, 0f);
            barFill = At("Fill", barTrack, 0f, 0f, 0f, 7f);
            Shape(barFill, Hex(0x45C3D4), Hex(0x45C3D4), 3.5f, 0f);

            Picture(At("Stopwatch", group, 0f, 14f, 52f, 52f), skin != null ? skin.StopwatchIcon : null);

            // "End wave": a small dark pill under the right end of the timer
            endButton = At("End Wave", group, 11f + 320f - 92f, 17f + 50f + 7f, 92f, 26f);
            endImage = Shape(endButton, Ink, Ink, 8f, 0f, true);
            endText = Label(endButton, "Text", FontWeight.ExtraBold, 12f, White, 0f, 8.7f, 92f, TextAlignmentOptions.Top);
            endText.text = "End wave";
            Button button = endButton.gameObject.AddComponent<Button>();
            button.targetGraphic = endImage;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(EndTapped);
            endButton.gameObject.SetActive(false);

            // Energy at the top left, level with the timer: a dark pill with the icon over its left end
            RectTransform energy = At("Energy", area, SideMargin, 25f, EnergyWidth, 34f);
            Shape(At("Pill", energy, 14f, 0f, 76f, 34f), Ink, Ink, 10f, 0f);
            Picture(At("Icon", energy, 0f, -2f, 38f, 38f), skin != null ? skin.EnergyIcon : null);
            energyText = Label(energy, "Value", FontWeight.ExtraBold, 15f, White, 42f, 11.5f, 44f);

            canvas.enabled = false;
        }
    }
}