using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveCompleteTextsTests
    {
        private static WaveSummary Summary(int served, int total, IEnumerable<string> good, params NeedImprovement[] improvements)
        {
            var servedByNeed = good.Concat(improvements.Select(i => i.NeedId)).ToDictionary(need => need, need => 1);
            return new WaveSummary(served, total, good, improvements, 3, 40, servedByNeed);
        }

        [Test]
        public void WentGreat_FollowsTheGameOrder()
        {
            WaveSummary summary = Summary(20, 20, new[] { "drinks", "rooms", "food" });

            CollectionAssert.AreEqual(new[] { "rooms", "food", "drinks" }, WaveCompleteTexts.WentGreat(summary).ToArray());
        }

        [Test]
        public void NextTime_NamesTheWaitAndTheCause()
        {
            WaveSummary summary = Summary(20, 20, new[] { "rooms" },
                new NeedImprovement("drinks", 13.6, ImprovementReason.NoWorker),
                new NeedImprovement("food", 9, ImprovementReason.TooSmall));

            IReadOnlyList<NextTimeRow> rows = WaveCompleteTexts.NextTime(summary);

            Assert.AreEqual(2, rows.Count);
            Assert.AreEqual("Drinks · long queue for 14 s", rows[0].Title);
            Assert.AreEqual("Mostly without a Worker", rows[0].Cause);
            Assert.AreEqual("Food · long queue for 9 s", rows[1].Title);
            Assert.AreEqual("Every seat busy, upgrade the Restaurant", rows[1].Cause);
            Assert.AreEqual(ImprovementReason.TooSmall, rows[1].Reason);
        }

        [Test]
        public void NextTime_ShowsOnlyTheLongestQueuesThatFit()
        {
            WaveSummary summary = Summary(20, 20, new string[0],
                new NeedImprovement("drinks", 20, ImprovementReason.NoWorker),
                new NeedImprovement("food", 12, ImprovementReason.TooSmall),
                new NeedImprovement("rooms", 5, ImprovementReason.NoWorker));

            CollectionAssert.AreEqual(new[] { "drinks", "food" }, WaveCompleteTexts.NextTime(summary).Select(row => row.NeedId).ToArray());
        }

        [Test]
        public void ServedShare_IsClamped()
        {
            Assert.AreEqual(0.875f, WaveCompleteTexts.ServedShare(Summary(21, 24, new[] { "rooms" })), 1e-4f);
            Assert.AreEqual(1f, WaveCompleteTexts.ServedShare(Summary(30, 24, new[] { "rooms" })));
            Assert.AreEqual(0f, WaveCompleteTexts.ServedShare(Summary(0, 0, new[] { "rooms" })));
        }

        [Test]
        public void NoSummary_GivesNothing()
        {
            Assert.IsEmpty(WaveCompleteTexts.WentGreat(null));
            Assert.IsEmpty(WaveCompleteTexts.NextTime(null));
            Assert.AreEqual(0f, WaveCompleteTexts.ServedShare(null));
        }

        [Test]
        public void GameComplete_CountsPerfectWaves()
        {
            var waves = new List<WaveRecordSave>
            {
                new WaveRecordSave { wave = 1, rating = WaveRating.Perfect },
                new WaveRecordSave { wave = 2, rating = 4 },
                new WaveRecordSave { wave = 3, rating = WaveRating.Perfect },
                null
            };

            Assert.AreEqual(2, GameCompleteTexts.PerfectCount(waves));
            Assert.AreEqual(0, GameCompleteTexts.PerfectCount(null));
            Assert.AreEqual("All 8 waves done", GameCompleteTexts.WavesDone(8));
            Assert.AreEqual(5, GameCompleteTexts.Stars(WaveRating.Perfect));
        }
    }
}
