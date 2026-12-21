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
        public void ServedByNeed_CountsTheGuestsOfEachNeed()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0, 1, 2);
            Add(waits, "drinks", 0);
            Add(waits, "food");

            WaveSummary summary = WaveSummary.From(waits, 4, 4, queues);

            Assert.AreEqual(3, summary.ServedByNeed["rooms"]);
            Assert.AreEqual(1, summary.ServedByNeed["drinks"]);
            Assert.IsFalse(summary.ServedByNeed.ContainsKey("food"), "a need without guests is not listed");
        }

        [Test]
        public void QueueUnderOneSecond_WentWell_FromOneSecond_NeedsImprovement()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0);
            Add(waits, "drinks", 0);
            queues.Set("rooms", 0.99, 0);
            queues.Set("drinks", 1.0, 0);

            WaveSummary summary = WaveSummary.From(waits, 2, 2, queues);

            CollectionAssert.AreEqual(new[] { "rooms" }, summary.WentWell);
            CollectionAssert.AreEqual(new[] { "drinks" }, summary.NeedsImprovement);
        }

        [Test]
        public void AtMostThreeImprovements_TheLongestQueuesFirst()
        {
            var waits = new Dictionary<string, List<double>>();
            foreach (string need in new[] { "rooms", "drinks", "food", "relax" })
                Add(waits, need, 0);
            queues.Set("rooms", 5, 0);
            queues.Set("drinks", 30, 0);
            queues.Set("food", 12, 0);
            queues.Set("relax", 8, 0);

            WaveSummary summary = WaveSummary.From(waits, 4, 4, queues);

            CollectionAssert.AreEqual(new[] { "drinks", "food", "relax" }, summary.NeedsImprovement);
            CollectionAssert.IsEmpty(summary.WentWell, "rooms queued too, it is only not among the three longest");
        }

        [Test]
        public void EqualQueues_AreListedAlphabetically()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0);
            Add(waits, "drinks", 0);
            queues.Set("rooms", 10, 0);
            queues.Set("drinks", 10, 0);

            WaveSummary summary = WaveSummary.From(waits, 2, 2, queues);

            CollectionAssert.AreEqual(new[] { "drinks", "rooms" }, summary.NeedsImprovement);
        }

        [Test]
        public void QueueMostlyWithoutAWorker_IsANoWorkerAdvice()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "drinks", 0);
            queues.Set("drinks", 20, 10);

            WaveSummary summary = WaveSummary.From(waits, 1, 1, queues);

            Assert.AreEqual(ImprovementReason.NoWorker, summary.Improvements[0].Reason, "half the time without a Worker");
        }

        [Test]
        public void QueueMostlyWithAWorker_IsATooSmallAdvice()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "drinks", 0);
            queues.Set("drinks", 20, 11);

            WaveSummary summary = WaveSummary.From(waits, 1, 1, queues);

            Assert.AreEqual(ImprovementReason.TooSmall, summary.Improvements[0].Reason);
            Assert.AreEqual("Drinks queued 20 s with every seat busy, the building is too small", summary.ImprovementText);
        }

        [Test]
        public void SeveralImprovements_AreOneLineEach()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "drinks", 0);
            Add(waits, "food", 0);
            queues.Set("drinks", 20, 0);
            queues.Set("food", 9, 9);

            WaveSummary summary = WaveSummary.From(waits, 2, 2, queues);

            Assert.AreEqual(
                "Drinks queued 20 s mostly without a Worker\nFood queued 9 s with every seat busy, the building is too small",
                summary.ImprovementText);
        }

        [Test]
        public void MissingQueueTimes_Throw()
        {
            Assert.Throws<System.ArgumentNullException>(() => WaveSummary.From(new Dictionary<string, List<double>>(), 0, 0, null));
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
