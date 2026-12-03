using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Analytics;

namespace ResortIsland.Tests
{
    public class UpgradeTakeRateTrackerTests
    {
        private FakeAnalytics analytics;
        private UpgradeTakeRateTracker tracker;

        [SetUp]
        public void SetUp()
        {
            analytics = new FakeAnalytics();
            tracker = new UpgradeTakeRateTracker(analytics);
        }

        [Test]
        public void Offered_SendsTheBuildingAndTheLevelItLeadsTo()
        {
            tracker.Offered("beachbar", 2);

            Assert.AreEqual(1, analytics.Events.Count);
            Assert.AreEqual("upgrade_offered", analytics.Events[0].Name);
            Assert.AreEqual("beachbar", analytics.Events[0].Payload["building"]);
            Assert.AreEqual(2, analytics.Events[0].Payload["level"]);
        }

        [Test]
        public void Taken_SendsTheBuildingAndTheNewLevel()
        {
            tracker.Offered("restaurant", 3);
            tracker.Taken("restaurant", 3);

            Assert.AreEqual(2, analytics.Events.Count);
            Assert.AreEqual("upgrade_taken", analytics.Events[1].Name);
            Assert.AreEqual("restaurant", analytics.Events[1].Payload["building"]);
            Assert.AreEqual(3, analytics.Events[1].Payload["level"]);
        }

        private class FakeAnalytics : IAnalytics
        {
            public readonly List<(string Name, Dictionary<string, object> Payload)> Events = new List<(string, Dictionary<string, object>)>();

            public void Track(string name, Dictionary<string, object> payload = null) => Events.Add((name, payload));
        }
    }
}
