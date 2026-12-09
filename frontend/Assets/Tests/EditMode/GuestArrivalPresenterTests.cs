using System;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class GuestArrivalPresenterTests
    {
        private GameStateMachine machine;
        private FakeArrival arrival;
        private GuestArrivalPresenter presenter;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            arrival = new FakeArrival();
            presenter = new GuestArrivalPresenter(machine, machine, arrival);
        }

        [TearDown]
        public void TearDown()
        {
            presenter.Dispose();
        }

        [Test]
        public void StartWave_PlaysArrivalAndWaitsForIt()
        {
            machine.TryStartWave();

            Assert.AreEqual(1, arrival.Played);
            Assert.AreEqual(GameState.WaveIncoming, machine.Current);
        }

        [Test]
        public void AfterArrival_WaveStarts()
        {
            machine.TryStartWave();

            arrival.Dock();

            Assert.AreEqual(GameState.WaveActive, machine.Current);
        }

        [Test]
        public void ArrivalFinishedAfterWaveMovedOn_IsIgnored()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);

            arrival.Dock();

            Assert.AreEqual(GameState.WaveActive, machine.Current);
        }

        [Test]
        public void Dispose_StopsReactingToWaves()
        {
            presenter.Dispose();

            machine.TryStartWave();

            Assert.AreEqual(0, arrival.Played);
        }

        private sealed class FakeArrival : IArrivalView
        {
            private Action docked;

            public int Played { get; private set; }

            public void PlayArrival(Action onDocked)
            {
                Played++;
                docked = onDocked;
            }

            public void Dock() => docked?.Invoke();
        }
    }
}
