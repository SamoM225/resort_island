using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortIsland.Config;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveRushTests
    {
        private const double Timer = 60.0;

        private GameStateMachine machine;
        private WaveArrivalsPresenter arrivals;
        private List<RushTarget> unstaffed;
        private WaveRush rush;
        private List<RushTarget> started;
        private List<(double At, WaveArrivalUnit Unit)> arrived;
        private double clock;

        [SetUp]
        public void SetUp()
        {
            unstaffed = new List<RushTarget> { new RushTarget("food", 0), new RushTarget("drinks", 0) };
            Build(2);
        }

        [TearDown]
        public void TearDown()
        {
            rush.Dispose();
            arrivals.Dispose();
        }

        [Test]
        public void TheRushComesAtItsTime_ToTheFirstBuildingWithoutAWorker()
        {
            StartWave();

            Run(44.9);
            Assert.IsNull(rush.Target);
            CollectionAssert.IsEmpty(started);

            Run(0.2);
            Assert.AreEqual(new RushTarget("food", 0), rush.Target);
            CollectionAssert.AreEqual(new[] { new RushTarget("food", 0) }, started);
            Assert.IsTrue(rush.IsOffered);
        }

        [Test]
        public void TheRushGuestsArriveLikeInTheWaveSim()
        {
            StartWave();
            Run(Timer);

            List<double> times = arrived.Where(arrival => arrival.Unit.BuildingIndex == 0 && arrival.Unit.NeedId == "food"
                                                          && arrival.Unit.UnitIndex >= 4)
                .Select(arrival => arrival.At).ToList();
            double[] expected = Enumerable.Range(1, 6).Select(k => 45.0 + 10.0 * k / 6).ToArray();
            Assert.AreEqual(expected.Length, times.Count);
            for (int i = 0; i < expected.Length; i++)
                Assert.AreEqual(expected[i], times[i], 0.011);
            Assert.AreEqual(10, arrivals.Current.Total);
            Assert.IsTrue(arrivals.Current.AllArrived);
        }

        [Test]
        public void TheRushGuestsGoToTheRushedBuilding()
        {
            StartWave();
            Run(Timer);

            List<WaveArrivalUnit> rushed = arrived.Select(arrival => arrival.Unit).Where(unit => unit.UnitIndex >= 4).ToList();
            Assert.AreEqual(6, rushed.Count);
            Assert.IsTrue(rushed.All(unit => unit.NeedId == "food" && unit.BuildingIndex == 0 && unit.Wave == 2));
            CollectionAssert.AllItemsAreUnique(arrived.Select(arrival => arrival.Unit.Id));
        }

        [Test]
        public void TheRushAddsItsGuestsToTheNeed()
        {
            StartWave();
            Run(46.0);

            Assert.AreEqual(6, rush.Added("food"));
            Assert.AreEqual(0, rush.Added("drinks"));
        }

        [Test]
        public void TheRushComesOnce()
        {
            StartWave();
            Run(50.0);
            rush.Check();
            Run(Timer - 50.0);

            Assert.AreEqual(1, started.Count);
            Assert.AreEqual(10, arrivals.Current.Total);
        }

        [Test]
        public void OtherWaves_HaveNoRush()
        {
            TearDown();
            Build(3);
            StartWave();
            Run(Timer);

            Assert.IsNull(rush.Target);
            CollectionAssert.IsEmpty(started);
            Assert.AreEqual(4, arrivals.Current.Total);
        }

        [Test]
        public void EveryBuildingHasAWorker_NoRush()
        {
            unstaffed.Clear();
            StartWave();
            Run(Timer);

            Assert.IsNull(rush.Target);
            CollectionAssert.IsEmpty(started);
            Assert.AreEqual(4, arrivals.Current.Total);
            Assert.IsNull(rush.Snapshot());
        }

        [Test]
        public void IgnoringTheRush_HasNoPenalty()
        {
            StartWave();
            Run(46.0);
            rush.Answer();
            Run(Timer - 46.0);

            Assert.IsFalse(rush.IsOffered);
            Assert.IsTrue(arrivals.Current.AllArrived);
            Assert.AreEqual(GameState.WaveActive, machine.Current);
        }

        [Test]
        public void TheOfferEndsWithTheWaveTimer()
        {
            StartWave();
            Run(46.0);
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));

            Assert.IsFalse(rush.IsOffered);
        }

        [Test]
        public void AKilledWave_GetsTheSameRushBack_AndAnAnsweredOfferStaysAnswered()
        {
            StartWave();
            Run(46.0);
            rush.Answer();
            RushSaveData saved = rush.Snapshot();
            Assert.AreEqual(2, saved.wave);
            Assert.AreEqual("food", saved.need);
            Assert.AreEqual(0, saved.index);
            Assert.IsTrue(saved.answered);

            TearDown();
            Build(2);
            unstaffed.Clear();
            unstaffed.Add(new RushTarget("drinks", 0));
            rush.Restore(saved);
            StartWave();
            Run(46.0);

            Assert.AreEqual(new RushTarget("food", 0), rush.Target);
            CollectionAssert.IsEmpty(started);
            Assert.IsFalse(rush.IsOffered);
        }

        [Test]
        public void AKilledWave_OffersTheRushAgain_WhenItWasNotAnswered()
        {
            StartWave();
            Run(46.0);
            RushSaveData saved = rush.Snapshot();

            TearDown();
            Build(2);
            rush.Restore(saved);
            StartWave();
            Run(46.0);

            CollectionAssert.AreEqual(new[] { new RushTarget("food", 0) }, started);
            Assert.IsTrue(rush.IsOffered);
        }

        [Test]
        public void ARushOfAnotherWave_IsNotRestored()
        {
            TearDown();
            Build(3);
            rush.Restore(new RushSaveData { wave = 2, need = "food", index = 0, answered = true });

            Assert.IsNull(rush.Snapshot());
        }

        [Test]
        public void AfterTheWave_NothingIsSaved()
        {
            StartWave();
            Run(Timer);
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));
            Assert.IsNotNull(rush.Snapshot());
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveComplete));

            Assert.IsNull(rush.Snapshot());
            Assert.AreEqual(6, rush.Added("food"));
        }

        [Test]
        public void TheNextWave_StartsWithoutTheRush()
        {
            StartWave();
            Run(Timer);
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveComplete));
            Assert.IsTrue(machine.TryTransitionTo(GameState.Upgrade));
            Assert.IsTrue(machine.TryTransitionTo(GameState.AwaitingWave));
            StartWave();

            Assert.IsNull(rush.Target);
            Assert.AreEqual(0, rush.Added("food"));
        }

        [Test]
        public void InvalidRules_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new WaveRush(machine, () => null, null, () => unstaffed));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveRush(machine, () => null,
                new RushConfig { Wave = 2, TimeS = 45, Units = -1, DurationS = 10 }, () => unstaffed));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveRush(machine, () => null,
                new RushConfig { Wave = 2, TimeS = -1, Units = 6, DurationS = 10 }, () => unstaffed));
        }

        private void Build(int wave)
        {
            machine = new GameStateMachine();
            machine.Restore(wave, GameState.AwaitingWave);
            arrivals = new WaveArrivalsPresenter(machine, new FakePlanner(), Timer);
            rush = new WaveRush(machine, () => arrivals.Current,
                new RushConfig { Wave = 2, TimeS = 45, Units = 6, DurationS = 10 }, () => unstaffed);
            started = new List<RushTarget>();
            arrived = new List<(double, WaveArrivalUnit)>();
            clock = 0.0;
            rush.Started += started.Add;
            arrivals.UnitArrived += unit => arrived.Add((clock, unit));
        }

        private void StartWave()
        {
            Assert.IsTrue(machine.TryStartWave());
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive));
        }

        private void Run(double seconds)
        {
            const double frame = 0.01;
            double end = clock + seconds;
            while (clock < end - 1e-9)
            {
                double step = Math.Min(frame, end - clock);
                clock += step;
                arrivals.Tick(step);
                rush.Check();
            }
        }

        private sealed class FakePlanner : IWavePlanner
        {
            public WavePlan Plan(int wave)
                => new WavePlan(wave, 4, new[] { new NeedDemand("food", 2), new NeedDemand("drinks", 2) });
        }
    }
}
