using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedStatesTests
    {
        private const string Rooms = "rooms";
        private const string Drinks = "drinks";
        private const string Relax = "relax";

        private GameStateMachine machine;
        private WaveBuildings buildings;
        private NeedStates states;
        private bool arrivalsClosed;
        private List<(string Need, NeedState From, NeedState To)> changes;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            buildings = new WaveBuildings(new[] { Building(Rooms), Building(Drinks) });
            arrivalsClosed = false;
            states = Create(buildings);
        }

        [TearDown]
        public void TearDown()
        {
            states.Dispose();
        }

        private static BuildingService Building(string needId) => new BuildingService(needId, 1, new ServiceRules(12, 1, 0.33));

        private NeedStates Create(WaveBuildings waveBuildings)
        {
            var created = new NeedStates(machine, waveBuildings, () => arrivalsClosed,
                () => new[] { Rooms, Drinks, Relax }, needId => needId != Relax, 4, 3.0);
            changes = new List<(string, NeedState, NeedState)>();
            created.Changed += (need, from, to) => changes.Add((need, from, to));
            return created;
        }

        private void StartWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }

        private void Arrive(string needId, int units)
        {
            for (int unit = 0; unit < units; unit++)
                buildings.Arrive(needId);
        }

        private void Seconds(int count)
        {
            for (int second = 0; second < count; second++)
                states.Tick(1.0);
        }

        private void MakeDrinksBottleneck()
        {
            Arrive(Drinks, 6);
            Seconds(2);
            Arrive(Drinks, 1);
            Seconds(1);
            Arrive(Drinks, 1);
            Seconds(1);
        }

        [Test]
        public void BeforeTheFirstWave_ThereAreNoStates()
        {
            CollectionAssert.IsEmpty(states.Needs);
            Assert.Throws<ArgumentException>(() => states.StateOf(Drinks));
        }

        [Test]
        public void WaveStart_BoughtBuildingsAreOk_TheOthersLocked()
        {
            StartWave();

            Assert.AreEqual(NeedState.Ok, states.StateOf(Rooms));
            Assert.AreEqual(NeedState.Ok, states.StateOf(Drinks));
            Assert.AreEqual(NeedState.Locked, states.StateOf(Relax));
        }

        [Test]
        public void GrowingQueue_IsABottleneck_AndIsReported()
        {
            StartWave();

            MakeDrinksBottleneck();

            Assert.AreEqual(NeedState.Bottleneck, states.StateOf(Drinks));
            Assert.AreEqual(NeedState.Ok, states.StateOf(Rooms));
            CollectionAssert.AreEqual(new[] { (Drinks, NeedState.Ok, NeedState.Bottleneck) }, changes);
        }

        [Test]
        public void QueuesOfAllBuildingsOfANeed_AddUp()
        {
            states.Dispose();
            buildings = new WaveBuildings(new[] { Building(Drinks), Building(Drinks) });
            states = Create(buildings);
            StartWave();

            Arrive(Drinks, 8);
            Seconds(2);
            Arrive(Drinks, 1);
            Seconds(1);
            Arrive(Drinks, 1);
            Seconds(1);

            Assert.AreEqual(NeedState.Bottleneck, states.StateOf(Drinks), "4 waiting at each bar, 8 together");
        }

        [Test]
        public void BeforeTheWaveIsActive_NothingChanges()
        {
            machine.TryStartWave();

            MakeDrinksBottleneck();

            Assert.AreEqual(NeedState.Ok, states.StateOf(Drinks));
            CollectionAssert.IsEmpty(changes);
        }

        [Test]
        public void DuringTheDrain_TheNeedIsSatisfiedOnceServed()
        {
            StartWave();
            machine.TryTransitionTo(GameState.WaveResolving);
            arrivalsClosed = true;

            Seconds(1);

            Assert.AreEqual(NeedState.Satisfied, states.StateOf(Rooms));
            Assert.AreEqual(NeedState.Satisfied, states.StateOf(Drinks));
            Assert.AreEqual(NeedState.Locked, states.StateOf(Relax));
        }

        [Test]
        public void ServedNeed_IsNotSatisfiedWhileGuestsStillArrive()
        {
            StartWave();

            Seconds(1);

            Assert.AreEqual(NeedState.Ok, states.StateOf(Drinks));
        }

        [Test]
        public void Unlock_UnlocksALockedNeed()
        {
            StartWave();

            states.Unlock(Relax);

            Assert.AreEqual(NeedState.Ok, states.StateOf(Relax));
            CollectionAssert.AreEqual(new[] { (Relax, NeedState.Locked, NeedState.Ok) }, changes);
        }

        [Test]
        public void BottleneckSeconds_CountTheTimeInBottleneck_AndTheStaffedPart()
        {
            StartWave();
            MakeDrinksBottleneck();

            buildings.SetBuildingState(Drinks, 0, 0, true);
            Seconds(2);
            buildings.SetBuildingState(Drinks, 0, 0, false);
            Seconds(1);

            Assert.AreEqual(3.0, states.BottleneckSeconds(Drinks), 1e-9);
            Assert.AreEqual(2.0, states.StaffedBottleneckSeconds(Drinks), 1e-9);
            Assert.AreEqual(0.0, states.BottleneckSeconds(Rooms), 1e-9);
        }

        [Test]
        public void QueueSeconds_CountOnlyTheTimeOverTheThreshold_AndTheStaffedPart()
        {
            StartWave();
            Arrive(Drinks, 5);
            Seconds(2);
            Arrive(Drinks, 1);
            Seconds(1);
            buildings.SetBuildingState(Drinks, 0, 0, true);
            Seconds(2);

            Assert.AreEqual(3.0, states.QueueSeconds(Drinks), 1e-9, "4 waiting is at the threshold, 5 is over it");
            Assert.AreEqual(2.0, states.StaffedQueueSeconds(Drinks), 1e-9);
            Assert.AreEqual(0.0, states.QueueSeconds(Rooms), 1e-9);
        }

        [Test]
        public void QueueSeconds_StartFromZeroInTheNextWave()
        {
            StartWave();
            Arrive(Drinks, 6);
            Seconds(3);
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            Assert.AreEqual(3.0, states.QueueSeconds(Drinks), 1e-9, "Wave Complete still reads this wave");
            machine.TryTransitionTo(GameState.Upgrade);
            machine.TryTransitionTo(GameState.AwaitingWave);

            StartWave();

            Assert.AreEqual(0.0, states.QueueSeconds(Drinks), 1e-9);
            Assert.AreEqual(0.0, states.StaffedQueueSeconds(Drinks), 1e-9);
        }

        [Test]
        public void NextWave_StartsCalm()
        {
            StartWave();
            MakeDrinksBottleneck();
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);
            machine.TryTransitionTo(GameState.AwaitingWave);

            StartWave();

            Assert.AreEqual(NeedState.Ok, states.StateOf(Drinks));
            Assert.AreEqual(0.0, states.BottleneckSeconds(Drinks), 1e-9);
        }

        [Test]
        public void Dispose_StopsFollowingTheWaves()
        {
            states.Dispose();

            StartWave();

            CollectionAssert.IsEmpty(states.Needs);
        }

        [Test]
        public void InvalidValues_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new NeedStates(null, buildings, () => false, () => new[] { Drinks }, _ => true, 4, 3.0));
            Assert.Throws<ArgumentNullException>(() => new NeedStates(machine, null, () => false, () => new[] { Drinks }, _ => true, 4, 3.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NeedStates(machine, buildings, () => false, () => new[] { Drinks }, _ => true, -1, 3.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => states.Tick(-1.0));
        }
    }
}
