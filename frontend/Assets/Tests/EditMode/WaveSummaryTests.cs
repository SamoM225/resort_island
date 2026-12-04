using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveSummaryTests
    {
        private static double Contribution(double wait) => wait <= 5.0 ? 1.0 : 0.2;

        private static void Add(Dictionary<string, List<double>> waits, string needId, params double[] needWaits)
        {
            waits[needId] = new List<double>(needWaits);
        }

        [Test]
        public void ShortWaitsWentWell_LongWaitsNeedImprovement()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0, 1);
            Add(waits, "food", 20, 30);

            WaveSummary summary = WaveSummary.From(waits, 4, 4, Contribution);

            CollectionAssert.AreEqual(new[] { "rooms" }, summary.WentWell);
            CollectionAssert.AreEqual(new[] { "food" }, summary.NeedsImprovement);
        }

        [Test]
        public void Texts_NameTheNeeds()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "rooms", 0);
            Add(waits, "drinks", 0);
            Add(waits, "food", 30);

            WaveSummary summary = WaveSummary.From(waits, 3, 3, Contribution);

            Assert.AreEqual("Drinks & rooms went great!", summary.WentWellText);
            Assert.AreEqual("Food capacity needs improvement", summary.ImprovementText);
        }

        [Test]
        public void TheAverageOfTheWaitsDecides_NotASingleWait()
        {
            var waits = new Dictionary<string, List<double>>();
            Add(waits, "food", 0, 20);

            Assert.AreEqual(1, WaveSummary.From(waits, 2, 2, Contribution, 0.8).NeedsImprovement.Count);
            Assert.AreEqual(1, WaveSummary.From(waits, 2, 2, Contribution, 0.5).WentWell.Count);
        }

        [Test]
        public void WithoutWaits_ThereAreNoTexts_ButTheCountsStay()
        {
            WaveSummary summary = WaveSummary.From(new Dictionary<string, List<double>>(), 3, 5, Contribution);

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

            WaveSummary summary = WaveSummary.From(waits, 2, 2, Contribution);

            CollectionAssert.AreEqual(new[] { "drinks", "rooms" }, summary.WentWell);
        }

        [Test]
        public void EnergyAndResortValue_AreCarried()
        {
            WaveSummary summary = WaveSummary.From(new Dictionary<string, List<double>>(), 2, 2, Contribution, 0.8, 5, 15);

            Assert.AreEqual(5, summary.Energy);
            Assert.AreEqual(15, summary.ResortValue);
        }
    }
}