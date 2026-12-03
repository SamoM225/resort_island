using System;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class BottleneckTrackerTests
    {
        private const double Tolerance = 1e-6;
        private const string Drinks = "drinks";

        // build doc defaults: warning over 4 waiting units that keep growing for 3 s
        private BottleneckTracker tracker;

        [SetUp]
        public void SetUp()
        {
            tracker = new BottleneckTracker(4, 3.0);
        }

        // queue values one second apart
        private void Run(bool staffed, params int[] queues)
        {
            foreach (int queue in queues)
                tracker.Tick(Drinks, queue, staffed, 1.0);
        }

        [Test]
        public void QueueUnderTheThreshold_StaysOk()
        {
            Run(false, 1, 2, 3, 4, 4, 4, 4, 4);

            Assert.AreEqual(BottleneckState.Ok, tracker.StateOf(Drinks));
            Assert.AreEqual(0, tracker.BottleneckSeconds(Drinks));
        }

        [Test]
        public void QueueGrowingOverTheThreshold_BecomesABottleneckAfterTheHysteresis()
        {
            Run(false, 5, 5, 6);
            Assert.AreEqual(BottleneckState.Ok, tracker.StateOf(Drinks), "not yet 3 s");

            Run(false, 7);

            Assert.AreEqual(BottleneckState.Bottleneck, tracker.StateOf(Drinks));
        }

        [Test]
        public void QueueStuckOverTheThresholdWithoutGrowing_IsNoBottleneck()
        {
            Run(false, 6, 6, 6, 6, 6, 6);

            Assert.AreEqual(BottleneckState.Ok, tracker.StateOf(Drinks));
        }

        [Test]
        public void ShrinkingBottleneck_IsRecovering_ThenOkUnderTheThreshold()
        {
            Run(false, 5, 6, 7, 8);
            Assert.AreEqual(BottleneckState.Bottleneck, tracker.StateOf(Drinks));

            Run(true, 7);
            Assert.AreEqual(BottleneckState.Recovering, tracker.StateOf(Drinks));

            Run(true, 6, 5, 4);
            Assert.AreEqual(BottleneckState.Ok, tracker.StateOf(Drinks));
        }

        [Test]
        public void RecoveringQueueThatGrowsAgain_IsABottleneckAgain()
        {
            Run(false, 5, 6, 7, 8, 7);
            Assert.AreEqual(BottleneckState.Recovering, tracker.StateOf(Drinks));

            Run(false, 8, 9, 9, 10);

            Assert.AreEqual(BottleneckState.Bottleneck, tracker.StateOf(Drinks));
        }

        [Test]
        public void BottleneckSeconds_CountOnlyTheTimeInBottleneck_AndTheStaffedPart()
        {
            Run(false, 5, 6, 7, 8);       // enters BOTTLENECK on the 4th second
            Run(false, 9, 10);            // 2 s without a Worker
            Run(true, 11, 12, 13);        // 3 s with a Worker
            Run(true, 12);                // 1 s more counted, then RECOVERING
            Run(true, 11, 10);            // recovering: not counted

            Assert.AreEqual(6.0, tracker.BottleneckSeconds(Drinks), Tolerance);
            Assert.AreEqual(4.0, tracker.StaffedBottleneckSeconds(Drinks), Tolerance);
        }

        [Test]
        public void StateChanged_ReportsEachSwitch()
        {
            int switches = 0;
            tracker.StateChanged += (need, state) => switches++;

            Run(false, 5, 6, 7, 8, 7, 4);

            Assert.AreEqual(3, switches);
        }

        [Test]
        public void Reset_StartsTheNextWaveCalm()
        {
            Run(false, 5, 6, 7, 8, 9);

            tracker.Reset();

            Assert.AreEqual(BottleneckState.Ok, tracker.StateOf(Drinks));
            Assert.AreEqual(0, tracker.BottleneckSeconds(Drinks));
        }

        [Test]
        public void NegativeTime_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Tick(Drinks, 1, false, -1.0));
        }
    }
}
