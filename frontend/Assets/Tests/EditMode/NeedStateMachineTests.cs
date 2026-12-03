using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedStateMachineTests
    {
        private const int Threshold = 4;
        private const double Hysteresis = 3.0;

        private NeedStateMachine need;
        private List<(NeedState From, NeedState To)> changes;

        [SetUp]
        public void SetUp()
        {
            need = Create(true);
        }

        private NeedStateMachine Create(bool unlocked)
        {
            var machine = new NeedStateMachine(Threshold, Hysteresis, unlocked);
            changes = new List<(NeedState, NeedState)>();
            machine.Changed += (from, to) => changes.Add((from, to));
            return machine;
        }

        private void Run(params int[] queues)
        {
            foreach (int queue in queues)
                need.Tick(queue, 3, false, 1.0);
        }

        private void MakeBottleneck() => Run(5, 5, 6, 7);

        [Test]
        public void UnlockedBuilding_StartsOk()
        {
            Assert.AreEqual(NeedState.Ok, need.State);
        }

        [Test]
        public void LockedBuilding_StartsLocked()
        {
            need = Create(false);

            Assert.AreEqual(NeedState.Locked, need.State);
        }

        [Test]
        public void Locked_IgnoresTheQueue()
        {
            need = Create(false);

            Run(5, 6, 7, 8, 9, 10);

            Assert.AreEqual(NeedState.Locked, need.State);
            CollectionAssert.IsEmpty(changes);
        }

        [Test]
        public void Locked_UnlockingTheBuilding_IsOk()
        {
            need = Create(false);

            need.Unlock();

            Assert.AreEqual(NeedState.Ok, need.State);
            CollectionAssert.AreEqual(new[] { (NeedState.Locked, NeedState.Ok) }, changes);
        }

        [Test]
        public void Unlock_OutsideLocked_ChangesNothing()
        {
            need.Unlock();

            Assert.AreEqual(NeedState.Ok, need.State);
            CollectionAssert.IsEmpty(changes);
        }

        [Test]
        public void Ok_QueueUnderTheThreshold_StaysOk()
        {
            Run(1, 2, 3, 4, 4, 4, 4);

            Assert.AreEqual(NeedState.Ok, need.State);
        }

        [Test]
        public void Ok_QueueGrowingOverTheThresholdForTheHysteresis_IsABottleneck()
        {
            Run(5, 5, 6);
            Assert.AreEqual(NeedState.Ok, need.State, "the queue grew only 2 s");

            Run(7);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
            CollectionAssert.AreEqual(new[] { (NeedState.Ok, NeedState.Bottleneck) }, changes);
        }

        [Test]
        public void Ok_QueueStuckOverTheThreshold_IsNoBottleneck()
        {
            Run(6, 6, 6, 6, 6, 6);

            Assert.AreEqual(NeedState.Ok, need.State);
        }

        [Test]
        public void Ok_QueueThatShrinksOnTheWay_StartsTheHysteresisAgain()
        {
            Run(5, 6, 5, 6, 7, 8);
            Assert.AreEqual(NeedState.Ok, need.State, "the growth restarted at 6 and lasted only 2 s");

            Run(9);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
        }

        [Test]
        public void Ok_QueueThatDropsToTheThreshold_StartsTheHysteresisAgain()
        {
            Run(5, 6, 4, 5, 6, 7);
            Assert.AreEqual(NeedState.Ok, need.State);

            Run(8);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
        }

        [Test]
        public void Ok_ServedNeed_IsSatisfied()
        {
            need.Tick(0, 0, true, 1.0);

            Assert.AreEqual(NeedState.Satisfied, need.State);
            CollectionAssert.AreEqual(new[] { (NeedState.Ok, NeedState.Satisfied) }, changes);
        }

        [Test]
        public void Ok_GuestsStillSeated_IsNotSatisfied()
        {
            need.Tick(0, 1, true, 1.0);

            Assert.AreEqual(NeedState.Ok, need.State);
        }

        [Test]
        public void Ok_ArrivalsStillOpen_IsNotSatisfied()
        {
            need.Tick(0, 0, false, 1.0);

            Assert.AreEqual(NeedState.Ok, need.State);
        }

        [Test]
        public void Bottleneck_QueueStillGrowingOrStuck_StaysABottleneck()
        {
            MakeBottleneck();

            Run(8, 9, 9, 9);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
        }

        [Test]
        public void Bottleneck_QueueShrinks_IsRecovering()
        {
            MakeBottleneck();

            Run(6);

            Assert.AreEqual(NeedState.Recovering, need.State);
            Assert.AreEqual((NeedState.Bottleneck, NeedState.Recovering), changes[changes.Count - 1]);
        }

        [Test]
        public void Bottleneck_NeverJumpsStraightToSatisfied()
        {
            MakeBottleneck();

            need.Tick(0, 0, true, 1.0);

            Assert.AreEqual(NeedState.Recovering, need.State);
        }

        [Test]
        public void Recovering_QueueAtTheThreshold_IsOk()
        {
            MakeBottleneck();
            Run(6);

            Run(4);

            Assert.AreEqual(NeedState.Ok, need.State);
            Assert.AreEqual((NeedState.Recovering, NeedState.Ok), changes[changes.Count - 1]);
        }

        [Test]
        public void Recovering_QueueStillOverTheThreshold_StaysRecovering()
        {
            MakeBottleneck();
            Run(6);

            Run(5, 5, 5);

            Assert.AreEqual(NeedState.Recovering, need.State);
        }

        [Test]
        public void Recovering_QueueGrowingAgainForTheHysteresis_IsABottleneckAgain()
        {
            MakeBottleneck();
            Run(6);

            Run(6, 7, 8);
            Assert.AreEqual(NeedState.Recovering, need.State, "the queue grew again only 2 s");

            Run(9);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
            Assert.AreEqual((NeedState.Recovering, NeedState.Bottleneck), changes[changes.Count - 1]);
        }

        [Test]
        public void Recovering_ServedNeed_IsSatisfiedRatherThanOk()
        {
            MakeBottleneck();
            Run(6);

            need.Tick(0, 0, true, 1.0);

            Assert.AreEqual(NeedState.Satisfied, need.State);
            Assert.AreEqual((NeedState.Recovering, NeedState.Satisfied), changes[changes.Count - 1]);
        }

        [Test]
        public void Satisfied_StaysSatisfied()
        {
            need.Tick(0, 0, true, 1.0);

            Run(5, 6, 7, 8, 9);

            Assert.AreEqual(NeedState.Satisfied, need.State);
        }

        [Test]
        public void ZeroHysteresis_QueueThatGrowsOverTheThreshold_IsABottleneckAtOnce()
        {
            need = new NeedStateMachine(Threshold, 0.0, true);

            Run(5, 6);

            Assert.AreEqual(NeedState.Bottleneck, need.State);
        }

        [Test]
        public void InvalidValues_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NeedStateMachine(-1, Hysteresis, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NeedStateMachine(Threshold, -1.0, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NeedStateMachine(Threshold, double.NaN, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => need.Tick(-1, 0, false, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => need.Tick(0, -1, false, 1.0));
            Assert.Throws<ArgumentOutOfRangeException>(() => need.Tick(0, 0, false, -1.0));
        }
    }
}
