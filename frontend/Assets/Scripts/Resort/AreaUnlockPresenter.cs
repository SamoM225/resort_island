using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Resort
{
    /// What S9 (New Area Available) shows for one zone.
    public sealed class AreaOffer
    {
        public IslandZone Zone;
        public string ZoneName;
        public int AfterWave;
        public string BuildingName;
        public string NeedId;
        public string NeedName;
        /// The zone brings a need the resort does not serve yet (else it adds seats to one it has).
        public bool NewNeed;
        /// Volume of the need in the next wave (0 = not in the next wave).
        public int NextWaveUnits;
        public Sprite BuildingSprite;
        public Sprite PlotSprite;
        public int Cost;
        public int Coins;

        public bool CanAfford => Coins >= Cost;
        public int Missing => Math.Max(0, Cost - Coins);
    }

    public interface IAreaUnlockView
    {
        event Action BuildClicked;
        event Action LaterClicked;
        bool IsOpen { get; }
        void Show(AreaOffer offer);
        void Hide();
    }

    /// What S9 needs from the game around it.
    public interface IAreaUnlockHost
    {
        int Coins { get; }
        int WavesCompleted { get; }
        IReadOnlyCollection<string> OfferedZones { get; }
        bool TrySpendCoins(int amount);
        /// Unlocks the zone and builds its sites (with the worker that comes with each building).
        bool BuildZone(IslandZone zone);
        void MarkOffered(string zoneId);
        /// Fills the zone's description (names, sprites, next wave volume); the presenter adds cost and coins.
        AreaOffer Describe(IslandZone zone);
        void Notify(string text);
    }

    /// S9 New Area Available.
    /// - Opens by itself once for every zone whose gate the last wave passed, in the UPGRADE step after
    ///   Wave Complete is claimed, after S5 (IUpgradeStepScreen, Order 200). Several zones are shown one
    ///   after another; the game goes on to AWAITING_WAVE when the last one is closed.
    /// - Later closes it; the site stays available on the map and a tap on it (or on its card in the build
    ///   menu) between waves opens S9 again.
    /// - Build spends the Coins and builds the zone; its need joins the next wave (until then it does not
    ///   spawn, WR9) and the worker that comes with the building keeps the deficit at one.
    public class AreaUnlockPresenter : IDisposable, IUpgradeStepScreen
    {
        /// After S5 (Order 100) in the UPGRADE step.
        public const int StepOrder = 200;

        private readonly IGameState state;
        private readonly ZoneProgress progress;
        private readonly IAreaUnlockView view;
        private readonly IAreaUnlockHost host;
        private readonly Queue<IslandZone> queue = new Queue<IslandZone>();
        private IslandZone shown;
        // set while S9 runs as part of the UPGRADE step; called when its last zone is closed
        private Action stepClosed;

        public AreaUnlockPresenter(IGameState state, ZoneProgress progress, IAreaUnlockView view, IAreaUnlockHost host)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.progress = progress ?? throw new ArgumentNullException(nameof(progress));
            this.view = view ?? throw new ArgumentNullException(nameof(view));
            this.host = host ?? throw new ArgumentNullException(nameof(host));

            state.Changed += OnStateChanged;
            view.BuildClicked += OnBuild;
            view.LaterClicked += OnLater;
        }

        public IslandZone Shown => shown;

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            view.BuildClicked -= OnBuild;
            view.LaterClicked -= OnLater;
        }

        public ZoneState StateOf(IslandZone zone)
        {
            progress.WavesCompleted = host.WavesCompleted;
            return progress.StateOf(zone);
        }

        public int Order => StepOrder;

        // S9 TRIGGER: the UPGRADE step (WaveController.UpgradeStep) opens S9 after S5 for the zones the
        // claimed wave made available. False = nothing new, the step goes on at once.
        public bool TryOpen(Action closed)
        {
            if (!ShowNewlyAvailable()) return false;
            stepClosed = closed;
            return true;
        }

        private void OnStateChanged(GameState current)
        {
            if (IsBetweenWaves(current) || !view.IsOpen) return;
            // a wave started: S9 belongs between waves only
            queue.Clear();
            shown = null;
            view.Hide();
            FinishStep();
        }

        private static bool IsBetweenWaves(GameState current)
            => current == GameState.AwaitingWave || current == GameState.Upgrade;

        private void FinishStep()
        {
            Action closed = stepClosed;
            stepClosed = null;
            closed?.Invoke();
        }

        /// Opens S9 for every available zone that has not been shown by itself yet; true when one opened.
        public bool ShowNewlyAvailable()
        {
            if (!IsBetweenWaves(state.Current)) return false;
            progress.WavesCompleted = host.WavesCompleted;
            foreach (IslandZone zone in progress.NewlyAvailable(host.OfferedZones))
                if (zone != shown && !queue.Contains(zone)) queue.Enqueue(zone);
            if (shown == null) ShowNext();
            return shown != null;
        }

        /// A tap on the zone's site or card. Only between waves; a locked zone says when it opens.
        public bool Open(IslandZone zone)
        {
            if (zone == null) return false;
            if (state.Current != GameState.AwaitingWave)
            {
                host.Notify("New areas open between waves");
                return false;
            }

            switch (StateOf(zone))
            {
                case ZoneState.Locked:
                    host.Notify(zone.DisplayName + " opens after wave " + progress.AfterWave(zone));
                    return false;
                case ZoneState.Purchased:
                    return false;
            }

            if (shown != null && shown != zone) queue.Enqueue(shown);
            Show(zone);
            return true;
        }

        private void ShowNext()
        {
            shown = null;
            while (queue.Count > 0)
            {
                IslandZone next = queue.Dequeue();
                if (StateOf(next) != ZoneState.Available) continue;
                Show(next);
                return;
            }
            view.Hide();
            FinishStep();
        }

        private void Show(IslandZone zone)
        {
            shown = zone;
            AreaOffer offer = host.Describe(zone) ?? new AreaOffer();
            offer.Zone = zone;
            if (string.IsNullOrEmpty(offer.ZoneName)) offer.ZoneName = zone.DisplayName;
            offer.AfterWave = progress.AfterWave(zone);
            offer.Cost = progress.Cost(zone);
            offer.Coins = host.Coins;
            view.Show(offer);
        }

        private void OnBuild()
        {
            IslandZone zone = shown;
            if (zone == null) return;

            switch (progress.CheckPurchase(zone, host.Coins))
            {
                case ZonePurchase.NotEnoughCoins:
                    Show(zone);
                    return;
                case ZonePurchase.NotAvailable:
                    ShowNext();
                    return;
            }

            int cost = progress.Cost(zone);
            if (!host.TrySpendCoins(cost))
            {
                Show(zone);
                return;
            }
            host.MarkOffered(zone.Id);
            if (host.BuildZone(zone))
                host.Notify(zone.DisplayName + " is open · +1 Worker");
            ShowNext();
        }

        private void OnLater()
        {
            if (shown != null) host.MarkOffered(shown.Id);
            ShowNext();
        }
    }
}
