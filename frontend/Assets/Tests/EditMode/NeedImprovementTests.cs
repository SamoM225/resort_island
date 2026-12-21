using System;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedImprovementTests
    {
        [Test]
        public void NoWorker_SaysTheQueueWasMostlyWithoutAWorker()
        {
            var improvement = new NeedImprovement("drinks", 23.4, ImprovementReason.NoWorker);

            Assert.AreEqual("Drinks queued 23 s mostly without a Worker", improvement.Text);
        }

        [Test]
        public void TooSmall_SaysEverySeatWasBusy()
        {
            var improvement = new NeedImprovement("food", 12.5, ImprovementReason.TooSmall);

            Assert.AreEqual("Food queued 13 s with every seat busy, the building is too small", improvement.Text);
        }

        [Test]
        public void ShortQueue_IsShownAsAtLeastOneSecond()
        {
            var improvement = new NeedImprovement("rooms", 0.2, ImprovementReason.NoWorker);

            Assert.AreEqual("Rooms queued 1 s mostly without a Worker", improvement.Text);
        }

        [Test]
        public void InvalidValues_Throw()
        {
            Assert.Throws<ArgumentException>(() => new NeedImprovement("", 1, ImprovementReason.NoWorker));
            Assert.Throws<ArgumentOutOfRangeException>(() => new NeedImprovement("drinks", -1, ImprovementReason.NoWorker));
        }
    }
}
