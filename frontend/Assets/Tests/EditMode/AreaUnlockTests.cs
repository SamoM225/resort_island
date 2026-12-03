using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Characters;
using ResortIsland.Config;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class AreaUnlockTests
    {
        private sealed class FakeState : IGameState
        {
            public GameState Current { get; private set; } = GameState.AwaitingWave;
            public int NextWave { get; set; } = 1;
            public event Action<GameState> Changed;

            public void Go(GameState next)
            {
                Current = next;
                Changed?.Invoke(next);
            }
        }

        private sealed class FakeView : IAreaUnlockView
        {
            public event Action BuildClicked;
            public event Action LaterClicked;
            public bool IsOpen { get; private set; }
            public AreaOffer Offer { get; private set; }
            public int Shows { get; private set; }

            public void Show(AreaOffer offer)
            {
                Offer = offer;
                IsOpen = true;
                Shows++;
            }

            public void Hide()
            {
                IsOpen = false;
                Offer = null;
            }

            public void Build() => BuildClicked?.Invoke();
            public void Later() => LaterClicked?.Invoke();
        }

        private sealed class FakeHost : IAreaUnlockHost
        {
            public readonly HashSet<string> Bought = new HashSet<string>();
            public readonly HashSet<string> Offered = new HashSet<string>();
            public readonly List<string> Built = new List<string>();
            public readonly List<string> Notes = new List<string>();

            public int Coins { get; set; }
            public int WavesCompleted { get; set; }
            public IReadOnlyCollection<string> OfferedZones => Offered;

            public bool TrySpendCoins(int amount)
            {
                if (amount > Coins) return false;
                Coins -= amount;
                return true;
            }

            public bool BuildZone(IslandZone zone)
            {
                Bought.Add(zone.UnlockId);
                Built.Add(zone.Id);
                return true;
            }

            public void MarkOffered(string zoneId) => Offered.Add(zoneId);
            public AreaOffer Describe(IslandZone zone) => new AreaOffer { ZoneName = zone.DisplayName };
            public void Notify(string text) => Notes.Add(text);
        }

        private IslandLayout layout;
        private FakeState state;
        private FakeView view;
        private FakeHost host;
        private ZoneProgress progress;
        private AreaUnlockPresenter presenter;

        [SetUp]
        public void SetUp()
        {
            layout = IslandLayout.LoadDefault();
            Assert.IsNotNull(layout, "Resources/IslandLayout is missing.");
            state = new FakeState();
            view = new FakeView();
            host = new FakeHost();
            // no game configs: the gates and prices of the layout (pool 3 / 1 200, bungalows 6 / 2 500 ...)
            progress = new ZoneProgress(layout, id => host.Bought.Contains(id));
            presenter = new AreaUnlockPresenter(state, progress, view, host);
        }

        [TearDown]
        public void TearDown() => presenter.Dispose();

        private IslandZone Zone(string id) => layout.FindZone(id);

        private void FinishWave(int wave)
        {
            state.NextWave = wave;
            state.Go(GameState.WaveIncoming);
            state.Go(GameState.WaveActive);
            state.Go(GameState.WaveResolving);
            state.Go(GameState.WaveComplete);
            host.WavesCompleted = wave;
            state.Go(GameState.Upgrade);
            // like WaveCompletePresenter: the UPGRADE step runs its screens (S9 among them),
            // then the game goes back to AWAITING_WAVE
            var step = new UpgradeStep();
            step.Add(presenter);
            step.Run(() => state.Go(GameState.AwaitingWave));
        }

        // ---- ZoneProgress ------------------------------------------------------------------------

        [Test]
        public void Zone_IsLockedUntilItsWave_ThenAvailable_ThenPurchased()
        {
            IslandZone pool = Zone("pool_terrace");

            progress.WavesCompleted = 2;
            Assert.AreEqual(ZoneState.Locked, progress.StateOf(pool));
            progress.WavesCompleted = 3;
            Assert.AreEqual(ZoneState.Available, progress.StateOf(pool));
            host.Bought.Add("pool");
            Assert.AreEqual(ZoneState.Purchased, progress.StateOf(pool));
            Assert.AreEqual(ZoneState.Purchased, progress.StateOf(Zone("lobby")), "A starting zone is always open.");
        }

        [Test]
        public void Purchase_NeedsTheGateAndTheCoins()
        {
            IslandZone pool = Zone("pool_terrace");

            progress.WavesCompleted = 2;
            Assert.AreEqual(ZonePurchase.NotAvailable, progress.CheckPurchase(pool, 10000));
            progress.WavesCompleted = 3;
            Assert.AreEqual(ZonePurchase.NotEnoughCoins, progress.CheckPurchase(pool, 1199));
            Assert.AreEqual(ZonePurchase.Bought, progress.CheckPurchase(pool, 1200));
        }

        [Test]
        public void EveryZone_KeepsTheWorkerDeficitAtOne()
        {
            // workers = economy.starting_workers + workers_added of every bought zone (unlocks config)
            GameTuning tuning = new GameTuning(GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json"))));
            var bought = new HashSet<string>();
            int buildings = layout.Sites.Count(site => layout.ZoneOf(site).IsStarting);
            Assert.AreEqual(2, WorkerAssignment.RequiredWorkerCount(buildings, tuning.Workers(bought.Contains)), "Start: 3 buildings, 2 workers.");

            foreach (IslandZone zone in layout.Zones.Where(zone => !zone.IsStarting))
            {
                bought.Add(zone.UnlockId);
                buildings += layout.SitesIn(zone.Id).Count();
                Assert.AreEqual(buildings - 1, WorkerAssignment.RequiredWorkerCount(buildings, tuning.Workers(bought.Contains)),
                    zone.Id + " has to bring its worker along.");
            }
        }

        [Test]
        public void ResortValue_ComesFromTheUnlocksConfig_ElseThePrice()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));

            Assert.AreEqual(1200, ZoneTerms.ResortValue(Zone("pool_terrace"), configs));
            Assert.AreEqual(0, ZoneTerms.ResortValue(Zone("lobby"), configs), "A starting zone adds nothing.");
            Assert.AreEqual(Zone("pool_terrace").Cost, ZoneTerms.ResortValue(Zone("pool_terrace"), null));
        }

        // ---- S9 ------------------------------------------------------------------------------

        [Test]
        public void S9_OpensByItself_AfterTheGateWaveIsClaimed()
        {
            FinishWave(2);
            Assert.IsFalse(view.IsOpen);

            FinishWave(3);

            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual("pool_terrace", view.Offer.Zone.Id);
            Assert.AreEqual(1200, view.Offer.Cost);
            Assert.AreEqual(3, view.Offer.AfterWave);
        }

        [Test]
        public void S9_KeepsTheUpgradeStep_UntilTheLastZoneIsClosed()
        {
            FinishWave(3);

            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual(GameState.Upgrade, state.Current, "S9 is part of the UPGRADE step.");
            view.Later();
            Assert.AreEqual(GameState.AwaitingWave, state.Current);
        }

        [Test]
        public void S9_ComesAfterS5_InTheUpgradeStep()
        {
            Assert.Greater(presenter.Order, 100, "S5 (Order 100) shows first.");
        }

        [Test]
        public void Build_SpendsTheCoins_AndBuildsTheZone()
        {
            host.Coins = 1930;
            FinishWave(3);

            view.Build();

            Assert.AreEqual(730, host.Coins);
            CollectionAssert.AreEqual(new[] { "pool_terrace" }, host.Built);
            Assert.AreEqual(ZoneState.Purchased, presenter.StateOf(Zone("pool_terrace")));
            Assert.IsFalse(view.IsOpen);
        }

        [Test]
        public void NotEnoughCoins_ShowsTheShortfall_AndBuildsNothing()
        {
            host.Coins = 900;
            FinishWave(3);

            Assert.IsFalse(view.Offer.CanAfford);
            Assert.AreEqual(300, view.Offer.Missing);
            view.Build();

            Assert.AreEqual(900, host.Coins);
            CollectionAssert.IsEmpty(host.Built);
        }

        [Test]
        public void Later_KeepsTheSiteAvailable_AndATapOpensS9Again()
        {
            FinishWave(3);
            view.Later();

            Assert.IsFalse(view.IsOpen);
            Assert.AreEqual(ZoneState.Available, presenter.StateOf(Zone("pool_terrace")));

            FinishWave(4);
            Assert.IsFalse(view.IsOpen, "A zone the player put off does not open by itself again.");

            Assert.IsTrue(presenter.Open(Zone("pool_terrace")));
            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual("pool_terrace", view.Offer.Zone.Id);
        }

        [Test]
        public void Tap_DuringAWave_DoesNotOpenS9()
        {
            host.WavesCompleted = 3;
            state.Go(GameState.WaveIncoming);
            state.Go(GameState.WaveActive);

            Assert.IsFalse(presenter.Open(Zone("pool_terrace")));
            Assert.IsFalse(view.IsOpen);
        }

        [Test]
        public void Tap_OnALockedZone_SaysWhenItOpens()
        {
            Assert.IsFalse(presenter.Open(Zone("ocean_cove")));

            Assert.IsFalse(view.IsOpen);
            Assert.IsTrue(host.Notes.Any(note => note.Contains("after wave 6")), string.Join("\n", host.Notes));
        }

        [Test]
        public void TwoZonesOpeningTogether_AreShownOneAfterTheOther()
        {
            host.Coins = 100000;
            // a returning player who skipped zones: pool (wave 3) and sunset bar (wave 5) open at once
            FinishWave(5);

            Assert.AreEqual("pool_terrace", view.Offer.Zone.Id);
            view.Later();
            Assert.IsTrue(view.IsOpen);
            Assert.AreEqual("sunset_bar", view.Offer.Zone.Id);
            view.Build();
            Assert.IsFalse(view.IsOpen);
            CollectionAssert.AreEqual(new[] { "sunset_bar" }, host.Built);
        }

        [Test]
        public void ResortSave_KeepsTheZoneProgress()
        {
            var save = new ResortSave { wavesCompleted = 6 };
            save.offeredZones.Add("pool_terrace");
            save.playedNeeds.Add("relax");

            ResortSave loaded = JsonUtility.FromJson<ResortSave>(JsonUtility.ToJson(save));

            Assert.AreEqual(6, loaded.wavesCompleted);
            CollectionAssert.AreEqual(new[] { "pool_terrace" }, loaded.offeredZones);
            CollectionAssert.AreEqual(new[] { "relax" }, loaded.playedNeeds);
        }
    }
}
