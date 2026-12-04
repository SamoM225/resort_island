using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveSummaryTests
    {
        private FakeQueueTimes queues;

        [SetUp]
        public void SetUp()
        {
            queues = new FakeQueueTimes();
        }

        private static void Add(Dictionary<string, List<double>> waits, string needId, params double[] needWaits)
        {
            waits[needId] = new List<double>(needWaits);
        }

        [Test]
        public void NeedsWithoutAQueueWentWell_NeedsWithALongQueueNeedImprovement()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0, 1);
            Add(waits, "food", 20, 30);
            queues.Set("food", 15, 0);

            WaveSummary summary = WaveSummary.From(waits, 4, 4, queues);

            CollectionAssert.AreEqual(new[] { "rooms" }, summary.WentWell);
            CollectionAssert.AreEqual(new[] { "food" }, summary.NeedsImprovement);
        }

        [Test]
        public void Texts_NameTheNeedsAndTheReason()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0);
            Add(waits, "drinks", 0);
            Add(waits, "food", 30);
            queues.Set("food", 12, 0);

            WaveSummary summary = WaveSummary.From(waits, 3, 3, queues);

            Assert.AreEqual("Drinks & rooms went great!", summary.WentWellText);
            Assert.AreEqual("Food queued 12 s mostly without a Worker", summary.ImprovementText);
        }

        [Test]
        public void WithoutWaits_ThereAreNoTexts_ButTheCountsStay()
        {
            WaveSummary summary = WaveSummary.From(new Dictionary<string, List<double>>(), 3, 5, queues);

            Assert.IsNull(summary.WentWellText);
            Assert.IsNull(summary.ImprovementText);
            Assert.AreEqual(3, summary.Served);
            Assert.AreEqual(5, summary.Total);
        }

        [Test]
        public void NeedsAreListedAlphabetically()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0);
            Add(waits, "drinks", 0);

            WaveSummary summary = WaveSummary.From(waits, 2, 2, queues);

            CollectionAssert.AreEqual(new[] { "drinks", "rooms" }, summary.WentWell);
        }

        [Test]
        public void EnergyAndResortValue_AreCarried()
        {
            WaveSummary summary = WaveSummary.From(new Dictionary<string, List<double>>(), 2, 2, queues, 5, 15);

            Assert.AreEqual(5, summary.Energy);
            Assert.AreEqual(15, summary.ResortValue);
        }

        private class FakeQueueTimes : INeedQueueTimes
        {
            private readonly Dictionary<string, (double Queue, double Staffed)> times = new Dictionary<string, (double, double)>();

            public void Set(string needId, double queueSeconds, double staffedSeconds) => times[needId] = (queueSeconds, staffedSeconds);

            public double QueueSeconds(string needId) => times.TryGetValue(needId, out var time) ? time.Queue : 0;

            public double StaffedQueueSeconds(string needId) => times.TryGetValue(needId, out var time) ? time.Staffed : 0;
        }
    }
}
