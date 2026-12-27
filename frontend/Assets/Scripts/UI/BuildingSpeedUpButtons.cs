using System.Collections.Generic;
using ResortIsland.Economy;
using ResortIsland.Resort;
using ResortIsland.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// The Speed Up button over every building while a wave runs (Energy boost, §4.6): "Speed Up ⚡3", then
    /// "×2 · 12s" while the boost runs; it goes away when the building had its boost this wave. With too little
    /// Energy the button stays, greyed out: a tap only says so, the wave goes on (Energy is never a gate).
    /// The buttons sit above the seats/queue label of the building and follow the camera; the Guest needs
    /// panel (a higher canvas) covers them.
    public sealed class BuildingSpeedUpButtons : MonoBehaviour
    {
        private const float ButtonWidth = 104f;
        private const float ButtonHeight = 30f;
        private const float IndicatorTop = 0.55f + 0.29f; // BuildingQueueIndicator: centre above the sprite + half its height
        private const float Gap = 4f;

        public static BuildingSpeedUpButtons Instance { get; private set; }

        private readonly Dictionary<PlacedBuilding, ButtonView> views = new Dictionary<PlacedBuilding, ButtonView>();
        private readonly HashSet<PlacedBuilding> shown = new HashSet<PlacedBuilding>();
        private readonly List<PlacedBuilding> gone = new List<PlacedBuilding>();

        private WaveController waves;
        private ResortManager resort;
        private PlayerEconomy economy;
        private BuildMenuSkin skin;
        private Canvas canvas;
        private RectTransform canvasRect;

        public static BuildingSpeedUpButtons Create(WaveController waves, ResortManager resort)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Speed Up Buttons");
            var buttons = go.AddComponent<BuildingSpeedUpButtons>();
            buttons.waves = waves;
            buttons.resort = resort;
            buttons.economy = FindFirstObjectByType<PlayerEconomy>();
            buttons.skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            buttons.canvas = NewCanvas("Speed Up Canvas", 30);
            buttons.canvasRect = (RectTransform)buttons.canvas.transform;
            return buttons;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void LateUpdate()
        {
            shown.Clear();
            BuildingBoosts boosts = waves != null ? waves.Boosts : null;
            Camera cam = Camera.main;
            if (boosts != null && boosts.IsWaveRunning && cam != null && resort != null)
            {
                bool affordable = economy == null || economy.Energy >= boosts.Cost;
                foreach ((PlacedBuilding building, string needId, int index) in waves.IslandBuildings())
                {
                    if (building == null) continue;
                    double left = boosts.SecondsLeft(needId, index);
                    bool canBoost = boosts.CanBoost(needId, index);
                    if (left <= 0 && !canBoost) continue;
                    if (!TryPlace(cam, building, out Vector2 position)) continue;

                    if (!views.TryGetValue(building, out ButtonView view))
                        views[building] = view = new ButtonView(this, building);
                    view.Show(needId, index, position, left, boosts, affordable);
                    shown.Add(building);
                }
            }

            gone.Clear();
            foreach (KeyValuePair<PlacedBuilding, ButtonView> entry in views)
            {
                if (entry.Key == null) { entry.Value.Destroy(); gone.Add(entry.Key); }
                else if (!shown.Contains(entry.Key)) entry.Value.Hide();
            }
            foreach (PlacedBuilding building in gone) views.Remove(building);
        }

        // Above the building's seats/queue label, in canvas units; false when the building is off screen.
        private bool TryPlace(Camera cam, PlacedBuilding building, out Vector2 position)
        {
            position = default;
            SpriteRenderer sprite = building.GetComponentInChildren<SpriteRenderer>();
            Vector3 center = building.transform.position;
            float height = sprite != null ? sprite.bounds.extents.y : 0.7f;
            Vector3 screen = cam.WorldToScreenPoint(new Vector3(center.x, center.y + height + IndicatorTop, center.z));
            if (screen.z < 0f || screen.x < 0f || screen.y < 0f || screen.x > Screen.width || screen.y > Screen.height)
                return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                return false;
            position = local + new Vector2(0f, Gap + ButtonHeight / 2f);
            return true;
        }

        internal void Tapped(string needId, int index)
        {
            BuildingBoosts boosts = waves != null ? waves.Boosts : null;
            if (boosts == null) return;
            string message = BuildingBoosts.MessageFor(boosts.TryBoost(needId, index));
            if (message != null && ToastView.Instance != null) ToastView.Instance.Show(message);
        }

        private sealed class ButtonView
        {
            private readonly BuildingSpeedUpButtons owner;
            private readonly RectTransform root;
            private readonly Image background;
            private readonly TextMeshProUGUI title;
            private readonly Image icon;
            private readonly TextMeshProUGUI cost;
            private readonly TextMeshProUGUI running;
            private readonly SpeedUpTap tap;
            private int boundLook = -1;

            public ButtonView(BuildingSpeedUpButtons owner, PlacedBuilding building)
            {
                this.owner = owner;
                root = NewRect("Speed Up " + building.name, owner.canvas.transform);
                root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
                background = Shape(root, DesignKit.Gold, Ink, 10f, 2f, true);

                title = Label(root, "Title", FontWeight.ExtraBold, 12f, Ink, 8f, 10f, 64f);
                title.text = "Speed Up";
                icon = Picture(At("Energy", root, 70f, 5f, 18f, 20f), owner.skin != null ? owner.skin.EnergyIcon : null);
                cost = Label(root, "Cost", FontWeight.Black, 13f, Ink, 88f, 9.5f, 14f);
                running = Label(root, "Running", FontWeight.Black, 13f, White, 0f, 9.5f, ButtonWidth, TextAlignmentOptions.Top);

                tap = root.gameObject.AddComponent<SpeedUpTap>();
                tap.Owner = owner;
            }

            public void Show(string needId, int index, Vector2 position, double secondsLeft, BuildingBoosts boosts, bool affordable)
            {
                root.gameObject.SetActive(true);
                root.anchoredPosition = position;
                tap.NeedId = needId;
                tap.Index = index;

                bool isRunning = secondsLeft > 0;
                int look = isRunning ? 2 : affordable ? 1 : 0;
                if (look != boundLook)
                {
                    boundLook = look;
                    if (isRunning) SetShape(background, Green, Ink, 10f, 2f);
                    else if (affordable) SetShape(background, DesignKit.Gold, Ink, 10f, 2f);
                    else SetShape(background, Sand, Muted, 10f, 2f);
                    title.gameObject.SetActive(!isRunning);
                    icon.gameObject.SetActive(!isRunning && icon.sprite != null);
                    cost.gameObject.SetActive(!isRunning);
                    running.gameObject.SetActive(isRunning);
                    title.color = cost.color = affordable ? Ink : Muted;
                    background.raycastTarget = !isRunning;
                }

                if (isRunning) running.text = BuildingBoosts.RunningLabel(secondsLeft, boosts.SpeedMultiplier);
                else cost.text = boosts.Cost.ToString();
            }

            public void Hide()
            {
                if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            }

            public void Destroy()
            {
                if (root != null) Object.Destroy(root.gameObject);
            }
        }
    }

    /// A tap on one Speed Up button.
    internal sealed class SpeedUpTap : MonoBehaviour, IPointerClickHandler
    {
        public BuildingSpeedUpButtons Owner;
        public string NeedId;
        public int Index;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Owner != null && !eventData.dragging) Owner.Tapped(NeedId, Index);
        }
    }
}
