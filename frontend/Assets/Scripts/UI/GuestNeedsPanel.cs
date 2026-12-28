using System;
using System.Collections.Generic;
using ResortIsland.Backend;
using ResortIsland.Characters;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.Tutorial;
using ResortIsland.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ResortIsland.UI.GuestNeedsKit;

namespace ResortIsland.UI
{
    /// The Guest needs panel on the right edge: one row per need the player has built a building for
    /// (locked needs are never listed), its state during a wave, the queue, how many guests were served
    /// and the worker of the building. Drag a worker card onto an Empty slot or onto a building on the
    /// island: the worker appears there at once. A tap on a card selects the worker for the old
    /// tap-the-building way. The blue tab slides the panel away and back.
    public class GuestNeedsPanel : MonoBehaviour, INeedsView
    {
        private const float PanelWidth = 426f;
        private const float PanelHeight = 372f;
        private const float RightMargin = 4f;
        private const float TopMargin = 16f;
        private const float RowWidth = 377f;
        private const float RowHeight = 91f;
        private const float RowPitch = 97f;
        private const float SlideSeconds = 0.25f;
        private const float RefreshSeconds = 0.25f;

        public static GuestNeedsPanel Instance { get; private set; }

        private ResortManager resort;
        private WaveController waves;
        private BuildMenuSkin skin;

        private IReadOnlyList<NeedRowState> waveRows = Array.Empty<NeedRowState>();
        private readonly QueueTrend trend = new QueueTrend(5.0);
        private readonly List<PlacedBuilding> rowBuildings = new List<PlacedBuilding>();
        private readonly List<RowView> rows = new List<RowView>();

        private Canvas canvas;
        private RectTransform canvasRect;
        private RectTransform slider;
        private RectTransform content;
        private TextMeshProUGUI subtitle;
        private TextMeshProUGUI badgeText;
        private RectTransform attention;
        private RectTransform chevron;

        private bool open;
        private bool hidden;
        private float slide = 1f; // 0 = open, 1 = only the tab shows
        private float refreshTimer;

        private WorkerAI dragWorker;
        private RectTransform ghost;
        private Image ghostImage;

        public bool IsOpen => open;

        public RectTransform EmptySlotFor(PlacedBuilding building)
        {
            if (building == null || !open || hidden || canvas == null || !canvas.enabled) return null;
            foreach (RowView row in rows)
            {
                RectTransform slot = row.EmptySlotFor(building);
                if (slot != null) return slot;
            }
            return null;
        }

        /// How far the panel covers the screen right now: 0 = only the tab (or hidden), 1 = fully open.
        public float OpenAmount { get; private set; }

        /// Width of the screen the open panel covers from the right edge, in the panel canvas units (mock pixels).
        public float CoveredWidth => OpenAmount * (PanelWidth + RightMargin);

        public static GuestNeedsPanel Create(ResortManager resort, WaveController waves)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Guest Needs Panel");
            var panel = go.AddComponent<GuestNeedsPanel>();
            panel.resort = resort;
            panel.waves = waves;
            panel.Build();
            if (resort != null)
            {
                resort.Moved -= panel.OnWorkerMoved;
                resort.Moved += panel.OnWorkerMoved;
            }
            return panel;
        }

        public void Show(IReadOnlyList<NeedRowState> needs)
        {
            waveRows = needs ?? Array.Empty<NeedRowState>();
            refreshTimer = 0f;
        }

        public void Toggle() => SetOpen(!open);

        public void SetOpen(bool value)
        {
            if (!value && open && TutorialController.Instance?.Current?.Id == TutorialController.WorkerAssignmentStep) return;
            bool opened = value && !open;
            open = value;
            if (!open) CancelDrag();
            if (opened)
            {
                TutorialController.Signal(TutorialController.WorkersOpened);
                if (canvas != null) Refresh();
            }
        }

        /// Hidden while a full-screen mode (the build menu) is on.
        public void SetHidden(bool value)
        {
            hidden = value;
            if (hidden) CancelDrag();
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                ResortIsland.Resort.ViewInsets.Right = 0f;
            }
            if (slider != null) TutorialTargets.Unregister(TutorialTargets.GuestNeedsPanel, slider.Find("Body") as RectTransform);
            if (resort != null) resort.Moved -= OnWorkerMoved;
            if (waves != null && waves.State != null) waves.State.Changed -= OnStateChanged;
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Update()
        {
            if (canvas == null) return;

            bool visible = !hidden && !FullScreenState();
            if (canvas.enabled != visible) canvas.enabled = visible;
            if (!visible)
            {
                OpenAmount = 0f;
                ResortIsland.Resort.ViewInsets.Right = 0f;
                return;
            }

            float step = Time.unscaledDeltaTime / SlideSeconds;
            slide = Mathf.MoveTowards(slide, open ? 0f : 1f, step);
            float eased = slide * slide * (3f - 2f * slide);
            OpenAmount = 1f - eased;
            slider.anchoredPosition = new Vector2(-RightMargin + eased * (PanelWidth + RightMargin), -TopMargin);
            chevron.localEulerAngles = new Vector3(0f, 0f, open ? 0f : 180f);
            float canvasWidth = canvasRect != null ? canvasRect.rect.width : 0f;
            ResortIsland.Resort.ViewInsets.Right = canvasWidth > 0f ? Mathf.Clamp01(CoveredWidth / canvasWidth) : 0f;

            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f)
            {
                refreshTimer = RefreshSeconds;
                Refresh();
            }
        }

        // ---- data -------------------------------------------------------------------------------

        private bool WaveRunning
        {
            get
            {
                if (waves == null || waves.State == null) return false;
                GameState state = waves.State.Current;
                return state == GameState.WaveIncoming || state == GameState.WaveActive ||
                       state == GameState.WaveResolving || state == GameState.WaveComplete;
            }
        }

        // the wave summary and the upgrade screens cover the island; the panel waits for the next wave
        private bool FullScreenState()
        {
            if (waves == null || waves.State == null) return false;
            GameState state = waves.State.Current;
            return state == GameState.WaveComplete || state == GameState.Upgrade;
        }

        private void OnStateChanged(GameState state)
        {
            if (state == GameState.WaveIncoming)
            {
                trend.Clear();
                SetOpen(true);
            }
            else if (state == GameState.WaveComplete)
            {
                SetOpen(false);
            }
            refreshTimer = 0f;
        }

        private void OnWorkerMoved(string needId)
        {
            Refresh();
            refreshTimer = RefreshSeconds;
        }

        private void Refresh()
        {
            if (resort == null) return;

            var buildings = new List<NeedBuilding>();
            rowBuildings.Clear();
            foreach (PlacedBuilding building in SortedBuildings())
            {
                BuildingConfig config = building.Config;
                if (config == null || config.ServedNeed == null) continue;
                buildings.Add(new NeedBuilding(config.Id, config.ServedNeed.Id, building.Level, SeatsFor(building.Level),
                    resort.WorkerAt(building) != null));
                rowBuildings.Add(building);
            }

            bool running = WaveRunning;
            float now = Time.time;
            foreach (NeedRowState row in waveRows)
                if (row != null && row.NeedId != null) trend.Sample(row.NeedId, now, row.Queue);

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, waveRows, running, resort.WorkerCount,
                EmptySpeed(), trend.Growth, NextWaveGuests());

            subtitle.text = summary.Subtitle;
            badgeText.text = summary.Badge;
            attention.gameObject.SetActive(summary.Attention);

            while (rows.Count < summary.Rows.Count) rows.Add(new RowView(this, content, rows.Count));
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < summary.Rows.Count;
                rows[i].Root.gameObject.SetActive(used);
                if (used) rows[i].Bind(summary.Rows[i]);
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(0f, summary.Rows.Count * RowPitch - (RowPitch - RowHeight)));
        }

        // buildings in the order of the buildings config (reception, restaurant, bar ...)
        private List<PlacedBuilding> SortedBuildings()
        {
            var list = new List<PlacedBuilding>();
            foreach (PlacedBuilding building in resort.Buildings)
                if (building != null) list.Add(building);

            List<BuildingDefinition> order = GameConfigService.Current?.Buildings?.Buildings;
            if (order == null) return list;
            int Rank(PlacedBuilding building)
            {
                string id = building.Config != null ? building.Config.Id : null;
                int index = order.FindIndex(definition => definition != null && definition.Id == id);
                return index < 0 ? int.MaxValue : index;
            }
            var ranked = new List<(PlacedBuilding Building, int Rank, int Index)>();
            for (int i = 0; i < list.Count; i++) ranked.Add((list[i], Rank(list[i]), i));
            ranked.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Index.CompareTo(b.Index));
            return ranked.ConvertAll(entry => entry.Building);
        }

        private static int SeatsFor(int level)
        {
            BuildingsConfig config = GameConfigService.Current?.Buildings;
            if (config?.Levels == null) return 0;
            try { return BuildingSeats.For(config, level); }
            catch (ArgumentOutOfRangeException) { return 0; }
        }

        private static double EmptySpeed()
        {
            WaveSystemConfig config = GameConfigService.Current?.WaveSystem;
            if (config == null || config.UtilizationStaffed <= 0f) return 1.0 / 3.0;
            return config.UtilizationEmpty / config.UtilizationStaffed;
        }

        private PlacedBuilding BuildingAt(int index) => index >= 0 && index < rowBuildings.Count ? rowBuildings[index] : null;

        // ---- moving workers ---------------------------------------------------------------------

        private void TryMove(WorkerAI worker, PlacedBuilding target)
        {
            if (worker == null || target == null || resort == null) return;
            if (worker.AssignedBuilding == target) return;
            if (resort.MoveWorker(worker, target))
            {
                refreshTimer = 0f;
                return;
            }

            string name = target.Config != null ? GuestNeedsModel.BuildingName(target.Config.Id) : "That building";
            if (worker.IsOnBreak) Toast("The worker is on a break");
            else if (resort.WorkerAt(target) != null) Toast(name + " already has a worker");
            else Toast("The worker cannot go there");
        }

        private static void Toast(string text)
        {
            if (ToastView.Instance != null) ToastView.Instance.Show(text);
        }

        /// Guests of the next wave from its plan, the same number the forecast card shows; -1 when unknown.
        private int NextWaveGuests()
        {
            if (waves == null || waves.Planner == null || waves.State == null) return -1;
            WavePlan plan = waves.Planner.Plan(waves.State.NextWave);
            return plan != null ? plan.Guests : -1;
        }

        internal void SlotTapped(PlacedBuilding building)
        {
            if (resort != null && resort.SelectedWorker != null) TryMove(resort.SelectedWorker, building);
            else Toast("Drag a worker here");
        }

        internal void CardTapped(WorkerAI worker)
        {
            if (resort == null || worker == null) return;
            if (resort.SelectedWorker == worker) resort.ClearWorkerSelection();
            else resort.SelectWorker(worker);
            refreshTimer = 0f;
        }

        internal void BeginDrag(WorkerAI worker, Sprite figure, PointerEventData eventData)
        {
            if (worker == null) return;
            dragWorker = worker;
            ghostImage.sprite = figure;
            ghostImage.enabled = figure != null;
            ghost.gameObject.SetActive(true);
            ghost.SetAsLastSibling();
            Drag(eventData);
        }

        internal void Drag(PointerEventData eventData)
        {
            if (dragWorker == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, eventData.position, null, out Vector2 local))
                ghost.anchoredPosition = local;
            PlacedBuilding target = DropTarget(eventData);
            bool valid = target != null && target != dragWorker.AssignedBuilding && resort.WorkerAt(target) == null;
            ghost.localScale = Vector3.one * (valid ? 1.15f : 1f);
            ghostImage.color = target != null && !valid ? new Color(1f, 0.6f, 0.6f, 0.8f) : Color.white;
        }

        internal void EndDrag(PointerEventData eventData)
        {
            WorkerAI worker = dragWorker;
            CancelDrag();
            if (worker == null) return;
            PlacedBuilding target = DropTarget(eventData);
            if (target != null) TryMove(worker, target);
        }

        internal void CancelDrag()
        {
            dragWorker = null;
            if (ghost != null) ghost.gameObject.SetActive(false);
        }

        /// The building under the pointer: an Empty slot of the panel, or a building on the island.
        private PlacedBuilding DropTarget(PointerEventData eventData)
        {
            if (EventSystem.current != null)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(eventData, hits);
                foreach (RaycastResult hit in hits)
                {
                    if (hit.gameObject == null) continue;
                    var slot = hit.gameObject.GetComponentInParent<GuestNeedsSlot>();
                    if (slot != null) return slot.Building;
                }
                if (hits.Count > 0) return null;
            }

            Camera cam = Camera.main;
            if (cam == null || resort == null) return null;
            Vector3 world = cam.ScreenToWorldPoint(eventData.position);
            world.z = 0f;
            foreach (Collider2D collider in Physics2D.OverlapPointAll(world))
            {
                PlacedBuilding building = collider != null ? collider.GetComponentInParent<PlacedBuilding>() : null;
                if (building != null) return building;
            }
            return resort.TryGetBuilding(resort.WorldToCell(world), out PlacedBuilding onCell) ? onCell : null;
        }

        // ---- building ---------------------------------------------------------------------------

        private void Build()
        {
            skin = Resources.Load<BuildMenuSkin>("BuildMenuSkin");
            canvas = NewCanvas("Guest Needs Canvas", 40);
            canvasRect = (RectTransform)canvas.transform;
            RectTransform safe = SafeArea(canvas.transform);

            slider = NewRect("Panel", safe);
            slider.anchorMin = slider.anchorMax = slider.pivot = new Vector2(1f, 1f);
            slider.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            slider.anchoredPosition = new Vector2(-RightMargin + PanelWidth + RightMargin, -TopMargin);

            BuildTab(slider);

            Shape(At("Shadow", slider, 0f, 4f, PanelWidth, PanelHeight), Ink, Ink, 16f, 0f);
            RectTransform body = At("Body", slider, 0f, 0f, PanelWidth, PanelHeight);
            Shape(body, Cream, Ink, 16f, 3f, true);
            TutorialTargets.Register(TutorialTargets.GuestNeedsPanel, body, () => SetOpen(true));

            Label(body, "Title", FontWeight.ExtraBold, 20f, Ink, 17f, 16f, 300f).text = "Guest needs";
            subtitle = Label(body, "Subtitle", FontWeight.Bold, 12f, Muted, 17f, 40f, 310f);

            RectTransform badge = At("Workers", body, 333f, 17f, 79f, 30f);
            Shape(badge, Ink, Ink, 10f, 0f);
            Picture(At("Icon", badge, 7f, 4f, 26f, 22f), skin != null ? skin.WorkersIcon : null);
            badgeText = Label(badge, "Count", FontWeight.ExtraBold, 15f, White, 33f, 9.7f, 42f, TextAlignmentOptions.Top);

            BuildList(body);

            Label(body, "Hint", FontWeight.Bold, 12f, Muted, 17f, 348f, 395f).text =
                "Drag a worker to the empty building. Moving is free.";

            ghost = NewRect("Dragged Worker", canvas.transform);
            ghost.anchorMin = ghost.anchorMax = new Vector2(0.5f, 0.5f);
            ghost.pivot = new Vector2(0.5f, 0.15f);
            ghost.sizeDelta = new Vector2(40f, 56f);
            ghostImage = ghost.gameObject.AddComponent<Image>();
            ghostImage.preserveAspect = true;
            ghostImage.raycastTarget = false;
            ghost.gameObject.SetActive(false);

            if (waves != null && waves.State != null)
            {
                waves.State.Changed += OnStateChanged;
                OnStateChanged(waves.State.Current);
            }
            slide = open ? 0f : 1f;
            Refresh();
        }

        private void BuildTab(RectTransform parent)
        {
            RectTransform tab = At("Tab", parent, -55f, 109f, 70f, 123f);
            Image outer = Shape(tab, TabShade, Ink, 12f, 3f, true);
            RectTransform face = NewRect("Face", tab);
            Stretch(face, 3f, 3f, 3f, 8f);
            Shape(face, TabBlue, TabBlue, 9f, 0f);
            Button button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = outer;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(Toggle);

            Picture(At("Guests", tab, 9f, 33f, 38f, 34f), skin != null ? skin.WorkersIcon : null);
            chevron = At("Chevron", tab, 14f, 79f, 28f, 28f);
            chevron.pivot = new Vector2(0.5f, 0.5f);
            chevron.anchoredPosition = new Vector2(28f, -83f);
            Picture(chevron, Chevron());

            attention = At("Attention", tab, 2.5f, -4.5f, 25f, 25f);
            Shape(attention, Red, Ink, 12.5f, 2f);
            Label(attention, "!", FontWeight.Black, 15f, White, 0f, 7f, 25f, TextAlignmentOptions.Top).text = "!";
        }

        private void BuildList(RectTransform body)
        {
            RectTransform viewport = At("List", body, 17f, 58f, 395f, 279f);
            Image hitArea = viewport.gameObject.AddComponent<Image>();
            hitArea.color = new Color(1f, 1f, 1f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = At("Rows", viewport, 0f, 0f, RowWidth, 0f);

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 20f;
            scroll.inertia = true;

            // the scroll bar of the mock: a light track, small grey arrows and an 8 px grey thumb
            RectTransform bar = At("Scrollbar", body, 397f, 58f, 15f, 279f);
            Image track = bar.gameObject.AddComponent<Image>();
            track.color = Hex(0xFCFCFC);
            Image up = Picture(At("Up", bar, 3.5f, 4f, 8f, 8f), Triangle());
            up.color = Hex(0xA3A3A3);
            Image down = Picture(At("Down", bar, 3.5f, 267f, 8f, 8f), Triangle());
            down.color = Hex(0xA3A3A3);
            down.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);

            RectTransform slidingArea = NewRect("Sliding Area", bar);
            Stretch(slidingArea, 0f, 15f, 0f, 15f);
            RectTransform handle = NewRect("Thumb", slidingArea);
            Stretch(handle, 3.5f, 0f, 3.5f, 0f);
            Image thumb = Shape(handle, Hex(0x8B8B8B), Hex(0x8B8B8B), 4f, 0f, true);

            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = thumb;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.value = 1f; // 1 = the top of the list (0 would scroll it to the bottom)
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalNormalizedPosition = 1f;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        // ---- one row ----------------------------------------------------------------------------

        private sealed class RowView
        {
            private const int MaxFigures = 5;
            private const float BarRight = 292f;

            private readonly GuestNeedsPanel panel;
            private readonly int index;
            public readonly RectTransform Root;
            private readonly Image background;
            private readonly Image icon;
            private readonly TextMeshProUGUI name;
            private readonly RectTransform chip;
            private readonly Image chipImage;
            private readonly TextMeshProUGUI chipText;
            private readonly TextMeshProUGUI detail;
            private readonly Image[] figures = new Image[MaxFigures];
            private readonly TextMeshProUGUI waiting;
            private readonly TextMeshProUGUI served;
            private readonly RectTransform barTrack;
            private readonly RectTransform barFill;
            private readonly Image barFillImage;
            private readonly RectTransform card;
            private readonly Image cardImage;
            private readonly Image portrait;
            private readonly GuestNeedsWorkerCard cardHandler;
            private readonly RectTransform slot;
            private readonly GuestNeedsSlot slotTarget;

            private string boundNeed;
            private NeedChip boundChip = (NeedChip)(-1);
            private bool boundWarning;
            private bool boundSelected;

            public RectTransform EmptySlotFor(PlacedBuilding building)
                => slot.gameObject.activeInHierarchy && slotTarget.Building == building ? slot : null;

            public RowView(GuestNeedsPanel panel, RectTransform parent, int index)
            {
                this.panel = panel;
                this.index = index;
                Root = At("Need " + (index + 1), parent, 0f, index * RowPitch, RowWidth, RowHeight);
                background = Shape(Root, White, Sand, 12f, 3f);

                icon = Picture(At("Icon", Root, 9f, 25f, 40f, 40f), null);
                name = Label(Root, "Name", FontWeight.ExtraBold, 15f, Ink, 60f, 16f, 160f);

                chip = At("State", Root, 120f, 11f, 60f, 20f);
                chipImage = chip.gameObject.AddComponent<Image>();
                chipImage.raycastTarget = false;
                chipText = Label(chip, "Text", FontWeight.Black, 10f, Muted, 11f, 6.5f, 120f);

                detail = Label(Root, "Detail", FontWeight.Bold, 11f, Muted, 60f, 37f, 235f);

                for (int i = 0; i < MaxFigures; i++)
                    figures[i] = Picture(At("Guest " + (i + 1), Root, 60f + i * 9f, 56f, 12f, 22f), null);
                waiting = Label(Root, "Waiting", FontWeight.ExtraBold, 12f, Ink, 60f, 69f, 140f);
                served = Label(Root, "Served", FontWeight.Bold, 10f, Muted, BarRight - 120f, 61f, 121f, TextAlignmentOptions.TopRight);

                barTrack = At("Bar", Root, 140f, 74f, BarRight - 140f, 6f);
                Shape(barTrack, Sand, Sand, 3f, 0f);
                barFill = At("Fill", barTrack, 0f, 0f, 0f, 6f);
                barFillImage = Shape(barFill, Green, Green, 3f, 0f);

                card = At("Worker", Root, 301f, 8f, 66f, 74f);
                cardImage = Shape(card, Cream, Ink, 9f, 2.5f, true);
                portrait = Picture(At("Portrait", card, 0f, 6f, 66f, 40f), null);
                Label(card, "Move", FontWeight.ExtraBold, 12f, Ink, 0f, 54f, 66f, TextAlignmentOptions.Top).text = "Move";
                cardHandler = card.gameObject.AddComponent<GuestNeedsWorkerCard>();
                cardHandler.Panel = panel;
                card.gameObject.AddComponent<CanvasGroup>();

                slot = At("Empty", Root, 301f, 8f, 66f, 74f);
                Image slotImage = slot.gameObject.AddComponent<Image>();
                slotImage.sprite = DashedBox(66, 74, 9f, 2.5f, 6f, 4f, OrangeSoft, Orange);
                slotImage.raycastTarget = true;
                Label(slot, "Text", FontWeight.ExtraBold, 12f, OrangeInk, 0f, 32f, 66f, TextAlignmentOptions.Top).text = "Empty";
                slotTarget = slot.gameObject.AddComponent<GuestNeedsSlot>();
                slotTarget.Panel = panel;
            }

            public void Bind(GuestNeedRow row)
            {
                ResortManager resort = panel.resort;
                BuildMenuSkin skin = panel.skin;

                if (boundNeed != row.NeedId)
                {
                    boundNeed = row.NeedId;
                    icon.sprite = skin != null ? skin.NeedIconFor(row.NeedId) : null;
                    icon.enabled = icon.sprite != null;
                    int seed = Mathf.Abs((row.NeedId ?? string.Empty).GetHashCode());
                    for (int i = 0; i < MaxFigures; i++)
                        figures[i].sprite = skin != null ? Figure(skin.GuestFigure(seed + i)) : null;
                }

                name.text = row.Name;
                detail.text = row.Detail;

                if (boundChip != row.Chip || boundWarning != row.Warning)
                {
                    boundChip = row.Chip;
                    boundWarning = row.Warning;
                    SetShape(background, White, row.Warning ? Orange : Sand, 12f, 3f);
                    SetShape(barFillImage, row.Warning ? Orange : Green, row.Warning ? Orange : Green, 3f, 0f);
                    waiting.color = row.Warning ? OrangeInk : Ink;
                    StyleChip(row.Chip);
                }
                chip.gameObject.SetActive(row.Chip != NeedChip.None);
                if (row.Chip != NeedChip.None)
                {
                    float chipWidth = Width(chipText) + 23f;
                    chip.anchoredPosition = new Vector2(60f + Width(name) + 9f, -11f);
                    chip.sizeDelta = new Vector2(chipWidth, 20f);
                }

                int shown = Mathf.Min(MaxFigures, row.Waiting);
                for (int i = 0; i < MaxFigures; i++)
                    figures[i].enabled = i < shown && figures[i].sprite != null;
                float waitingX = shown > 0 ? 60f + (shown - 1) * 9f + 12f + 4f : 60f;
                waiting.text = row.WaitingText;
                waiting.rectTransform.anchoredPosition = new Vector2(waitingX, waiting.rectTransform.anchoredPosition.y);

                served.text = row.ServedText;
                float barLeft = Mathf.Min(BarRight - 40f, waitingX + Width(waiting) + 9f);
                barTrack.anchoredPosition = new Vector2(barLeft, -74f);
                float trackWidth = BarRight - barLeft;
                barTrack.sizeDelta = new Vector2(trackWidth, 6f);
                float fill = row.Progress * trackWidth;
                barFill.sizeDelta = new Vector2(fill > 0f ? Mathf.Max(6f, fill) : 0f, 6f);
                barFill.gameObject.SetActive(fill > 0f);

                PlacedBuilding empty = panel.BuildingAt(row.EmptyBuilding);
                PlacedBuilding staffed = panel.BuildingAt(row.StaffedBuilding);
                WorkerAI worker = staffed != null && resort != null ? resort.WorkerAt(staffed) : null;

                slot.gameObject.SetActive(empty != null);
                slotTarget.Building = empty;
                bool showCard = empty == null && worker != null;
                card.gameObject.SetActive(showCard);
                if (showCard)
                {
                    Sprite figure = skin != null ? Figure(skin.WorkerFigureFor(staffed.Config != null ? staffed.Config.Id : null)) : null;
                    portrait.sprite = figure;
                    portrait.enabled = figure != null;
                    cardHandler.Worker = worker;
                    cardHandler.Figure = figure;
                    bool selected = resort.SelectedWorker == worker;
                    if (selected != boundSelected)
                    {
                        boundSelected = selected;
                        SetShape(cardImage, Cream, selected ? Hex(0x1F6FA6) : Ink, 9f, selected ? 3f : 2.5f);
                    }
                }
                else
                {
                    cardHandler.Worker = null;
                }
            }

            private void StyleChip(NeedChip state)
            {
                Color fill, border, text;
                switch (state)
                {
                    case NeedChip.Satisfied: fill = Hex(0xE9F5E6); border = Green; text = Hex(0x1C5A27); break;
                    case NeedChip.Bottleneck: fill = Hex(0xFFF1DE); border = Hex(0xF6B064); text = OrangeInk; break;
                    case NeedChip.Recovering: fill = Hex(0xE7F1F8); border = Hex(0x1F6FA6); text = Hex(0x1F6FA6); break;
                    default: fill = White; border = Hex(0xC9B896); text = Muted; break;
                }
                SetShape(chipImage, fill, border, 10f, 1.5f);
                chipText.color = text;
                chipText.text = GuestNeedsModel.ChipText(state);
            }
        }
    }

    /// A worker card: drag it to move the worker, tap it to select the worker.
    internal sealed class GuestNeedsWorkerCard : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        public GuestNeedsPanel Panel;
        public WorkerAI Worker;
        public Sprite Figure;
        private bool dragging;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (Worker == null || Panel == null) return;
            dragging = true;
            SetFaded(true);
            Panel.BeginDrag(Worker, Figure, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging) Panel.Drag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            SetFaded(false);
            Panel.EndDrag(eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!eventData.dragging && Panel != null) Panel.CardTapped(Worker);
        }

        private void OnDisable()
        {
            if (!dragging) return;
            dragging = false;
            SetFaded(false);
            if (Panel != null) Panel.CancelDrag();
        }

        private void SetFaded(bool faded)
        {
            var group = GetComponent<CanvasGroup>();
            if (group != null) group.alpha = faded ? 0.45f : 1f;
        }
    }

    /// The Empty slot of a building without a worker: drop a worker here, or tap it after selecting one.
    internal sealed class GuestNeedsSlot : MonoBehaviour, IPointerClickHandler
    {
        public GuestNeedsPanel Panel;
        public PlacedBuilding Building;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (Panel != null && Building != null) Panel.SlotTapped(Building);
        }
    }
}
