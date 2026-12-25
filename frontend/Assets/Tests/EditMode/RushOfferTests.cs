using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class RushOfferTests
    {
        private GameStateMachine machine;
        private WaveArrivalsPresenter arrivals;
        private WaveRush rush;
        private FakeView view;
        private FakeActions actions;
        private List<string> toasts;
        private RushOffer offer;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            machine.Restore(2, GameState.AwaitingWave);
            arrivals = new WaveArrivalsPresenter(machine, new FakePlanner(), 60.0);
            rush = new WaveRush(machine, () => arrivals.Current,
                new RushConfig { Wave = 2, TimeS = 45, Units = 6, DurationS = 10 },
                () => new[] { new RushTarget("food", 0) });
            view = new FakeView();
            actions = new FakeActions();
            toasts = new List<string>();
            offer = new RushOffer(machine, rush, view, actions, toasts.Add);

            Assert.IsTrue(machine.TryStartWave());
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive));
        }

        [TearDown]
        public void TearDown()
        {
            offer.Dispose();
            rush.Dispose();
            arrivals.Dispose();
        }

        [Test]
        public void TheRush_ShowsTheOfferWithoutACountdown()
        {
            StartRush();

            Assert.AreEqual(1, view.Shown.Count);
            Assert.AreEqual(("Restaurant", 6, 3), view.Shown[0]);
            Assert.IsTrue(view.Visible);
        }

        [Test]
        public void BeforeTheRush_NothingIsShown()
        {
            arrivals.Tick(44.0);
            rush.Check();

            CollectionAssert.IsEmpty(view.Shown);
            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void MoveWorker_MovesAWorkerToTheRushedBuilding()
        {
            StartRush();
            view.ChooseMoveWorker();

            CollectionAssert.AreEqual(new[] { new RushTarget("food", 0) }, actions.Moves);
            Assert.IsFalse(view.Visible);
            Assert.IsFalse(rush.IsOffered);
            CollectionAssert.IsEmpty(toasts);
        }

        [Test]
        public void UseEnergy_SpeedsUpTheRushedBuilding()
        {
            StartRush();
            view.ChooseUseEnergy();

            CollectionAssert.AreEqual(new[] { new RushTarget("food", 0) }, actions.Boosts);
            Assert.IsFalse(view.Visible);
            Assert.IsFalse(rush.IsOffered);
        }

        [Test]
        public void UseEnergy_WithoutEnoughEnergy_OnlySaysSoAndTheOfferStays()
        {
            actions.BoostProblem = BuildingBoosts.MessageFor(BoostResult.NotEnoughEnergy);
            StartRush();
            view.ChooseUseEnergy();

            CollectionAssert.AreEqual(new[] { actions.BoostProblem }, toasts);
            Assert.IsTrue(view.Visible);
            Assert.IsTrue(rush.IsOffered);
            Assert.AreEqual(GameState.WaveActive, machine.Current);
        }

        [Test]
        public void MoveWorker_ThatFails_OnlySaysSo()
        {
            actions.MoveProblem = "No worker is free right now";
            StartRush();
            view.ChooseMoveWorker();

            CollectionAssert.AreEqual(new[] { "No worker is free right now" }, toasts);
            Assert.IsTrue(view.Visible);
        }

        [Test]
        public void Ignore_ClosesTheOfferWithoutAnyAction()
        {
            StartRush();
            view.ChooseIgnore();

            Assert.IsFalse(view.Visible);
            Assert.IsFalse(rush.IsOffered);
            CollectionAssert.IsEmpty(actions.Moves);
            CollectionAssert.IsEmpty(actions.Boosts);
            CollectionAssert.IsEmpty(toasts);
        }

        [Test]
        public void TheWaveTimerEnding_ClosesTheOffer()
        {
            StartRush();
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));

            Assert.IsFalse(view.Visible);
        }

        [Test]
        public void ChoicesWithoutAnOffer_DoNothing()
        {
            view.ChooseMoveWorker();
            view.ChooseUseEnergy();
            view.ChooseIgnore();

            CollectionAssert.IsEmpty(actions.Moves);
            CollectionAssert.IsEmpty(actions.Boosts);
        }

        [Test]
        public void WorkerChoice_PrefersAFreeWorker_ThenTheShortestQueue()
        {
            Assert.AreEqual(1, RushWorkerChoice.Best(new[] { (false, 3), (false, RushWorkerChoice.NoBuilding), (false, 0) }));
            Assert.AreEqual(2, RushWorkerChoice.Best(new[] { (false, 3), (true, 0), (false, 1) }));
            Assert.AreEqual(0, RushWorkerChoice.Best(new[] { (false, 2), (false, 2) }));
        }

        [Test]
        public void WorkerChoice_SkipsWorkersOnABreak()
        {
            Assert.AreEqual(-1, RushWorkerChoice.Best(new[] { (true, 0), (true, 1) }));
            Assert.AreEqual(-1, RushWorkerChoice.Best(Array.Empty<(bool, int)>()));
        }

        private void StartRush()
        {
            arrivals.Tick(45.0);
            rush.Check();
        }

        private sealed class FakePlanner : IWavePlanner
        {
            public WavePlan Plan(int wave) => new WavePlan(wave, 2, new[] { new NeedDemand("food", 2) });
        }

        private sealed class FakeView : IRushOfferView
        {
            public readonly List<(string Building, int Guests, int Cost)> Shown = new List<(string, int, int)>();

            public event Action MoveWorkerChosen;
            public event Action UseEnergyChosen;
            public event Action IgnoreChosen;

            public bool Visible { get; private set; }

            public void Show(string buildingName, int guests, int energyCost)
            {
                Shown.Add((buildingName, guests, energyCost));
                Visible = true;
            }

            public void Hide() => Visible = false;

            public void ChooseMoveWorker() => MoveWorkerChosen?.Invoke();
            public void ChooseUseEnergy() => UseEnergyChosen?.Invoke();
            public void ChooseIgnore() => IgnoreChosen?.Invoke();
        }

        private sealed class FakeActions : IRushActions
        {
            public readonly List<RushTarget> Moves = new List<RushTarget>();
            public readonly List<RushTarget> Boosts = new List<RushTarget>();
            public string MoveProblem;
            public string BoostProblem;

            public int EnergyCost => 3;

            public string BuildingName(RushTarget target) => target.NeedId == "food" ? "Restaurant" : target.NeedId;

            public string MoveWorkerTo(RushTarget target)
            {
                Moves.Add(target);
                return MoveProblem;
            }

            public string UseEnergy(RushTarget target)
            {
                Boosts.Add(target);
                return BoostProblem;
            }
        }
    }
}
