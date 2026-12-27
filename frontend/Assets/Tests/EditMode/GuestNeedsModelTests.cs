using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class GuestNeedsModelTests
    {
        private static NeedBuilding Building(string id, string need, bool staffed, int level = 1, int seats = 3)
            => new NeedBuilding(id, need, level, seats, staffed);

        private static NeedRowState Wave(string need, int served, int total, int queue, NeedState? state = null)
            => new NeedRowState(need, served, total, queue, state, need);

        [Test]
        public void Build_ListsOnlyNeedsWithABuilding_InBuildingOrder()
        {
            var buildings = new List<NeedBuilding>
            {
                Building("reception", "rooms", true),
                Building("restaurant", "food", true),
                Building("beachbar", "drinks", false)
            };
            var wave = new List<NeedRowState>
            {
                Wave("drinks", 9, 22, 7, NeedState.Bottleneck),
                Wave("relax", 0, 5, 2, NeedState.Ok), // the pool is not built: no row
                Wave("rooms", 8, 12, 1, NeedState.Satisfied)
            };

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, wave, true, 2, 1.0 / 3.0);

            CollectionAssert.AreEqual(new[] { "rooms", "food", "drinks" }, NeedIds(summary.Rows));
            Assert.AreEqual("Rooms", summary.Rows[0].Name);
            Assert.AreEqual(NeedChip.Satisfied, summary.Rows[0].Chip);
            Assert.AreEqual("8/12 served", summary.Rows[0].ServedText);
            Assert.AreEqual(0, summary.Rows[1].Total, "food is not in this wave");
            Assert.AreEqual(NeedChip.None, summary.Rows[1].Chip);
            Assert.IsTrue(summary.Rows[2].Warning);
        }

        [Test]
        public void Build_PointsAtTheEmptyOrTheStaffedBuilding()
        {
            var buildings = new List<NeedBuilding>
            {
                Building("reception", "rooms", true),
                Building("beachbar", "drinks", true),
                Building("beachbar", "drinks", false)
            };

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, null, false, 2, 1.0 / 3.0);

            Assert.AreEqual(-1, summary.Rows[0].EmptyBuilding);
            Assert.AreEqual(0, summary.Rows[0].StaffedBuilding);
            Assert.AreEqual(2, summary.Rows[1].EmptyBuilding);
            Assert.AreEqual(1, summary.Rows[1].StaffedBuilding);
            Assert.AreEqual("2 / 3", summary.Badge);
        }

        [Test]
        public void Detail_ShowsLevelSeatsAndSpeed()
        {
            Assert.AreEqual("Reception · Lv1 · 3 seats · full speed",
                GuestNeedsModel.Detail(new[] { Building("reception", "rooms", true) }, 1.0 / 3.0));
            Assert.AreEqual("Beach Bar · Lv2 · 5 seats · 1/3 speed",
                GuestNeedsModel.Detail(new[] { Building("beachbar", "drinks", false, 2, 5) }, 1.0 / 3.0));
            Assert.AreEqual("Pool ×2 · 6 seats · 1/2 staffed",
                GuestNeedsModel.Detail(new[] { Building("pool", "relax", true), Building("pool", "relax", false) }, 1.0 / 3.0));
            Assert.AreEqual("Pool · Lv1 · 1 seat · full speed",
                GuestNeedsModel.Detail(new[] { Building("pool", "relax", true, 1, 1) }, 1.0 / 3.0));
        }

        [Test]
        public void SpeedText_UsesSimpleFractions()
        {
            Assert.AreEqual("1/3 speed", GuestNeedsModel.SpeedText(0.33));
            Assert.AreEqual("1/2 speed", GuestNeedsModel.SpeedText(0.5));
            Assert.AreEqual("full speed", GuestNeedsModel.SpeedText(1.0));
            Assert.AreEqual("45% speed", GuestNeedsModel.SpeedText(0.45));
        }

        [Test]
        public void Subtitle_NamesTheNeedThatWantsAWorker()
        {
            var buildings = new List<NeedBuilding>
            {
                Building("reception", "rooms", true),
                Building("restaurant", "food", false),
                Building("beachbar", "drinks", false)
            };
            var wave = new List<NeedRowState>
            {
                Wave("rooms", 8, 12, 1, NeedState.Satisfied),
                Wave("food", 7, 12, 5, NeedState.Ok),
                Wave("drinks", 9, 22, 7, NeedState.Bottleneck)
            };

            GuestNeedsSummary running = GuestNeedsModel.Build(buildings, wave, true, 1, 1.0 / 3.0);
            Assert.AreEqual("13 guests waiting · Drinks needs a worker", running.Subtitle);
            Assert.IsTrue(running.Attention);

            GuestNeedsSummary between = GuestNeedsModel.Build(buildings, wave, false, 1, 1.0 / 3.0);
            Assert.AreEqual("Next wave: 46 guests · Drinks needs a worker", between.Subtitle);
            Assert.AreEqual(NeedChip.None, between.Rows[2].Chip, "no state chips between waves");
        }

        [Test]
        public void Subtitle_BetweenWaves_CountsTheGuestsOfThePlan()
        {
            var buildings = new List<NeedBuilding> { Building("reception", "rooms", true), Building("beachbar", "drinks", true) };
            var wave = new List<NeedRowState> { Wave("rooms", 0, 8, 0, NeedState.Ok), Wave("drinks", 0, 8, 0, NeedState.Ok) };

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, wave, false, 2, 1.0 / 3.0, nextWaveGuests: 12);

            Assert.AreEqual("Next wave: 12 guests", summary.Subtitle, "the same number as the forecast card, not the sum of the needs");
        }

        [Test]
        public void Attention_IsOffWhenEveryBuildingIsStaffedAndNothingIsStuck()
        {
            var buildings = new List<NeedBuilding> { Building("reception", "rooms", true) };
            var wave = new List<NeedRowState> { Wave("rooms", 3, 12, 4, NeedState.Ok) };

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, wave, true, 1, 1.0 / 3.0);

            Assert.IsFalse(summary.Attention);
            Assert.AreEqual("4 guests waiting", summary.Subtitle);
        }

        [Test]
        public void WaitingText_ShowsTheGrowthOfTheQueue()
        {
            var buildings = new List<NeedBuilding> { Building("beachbar", "drinks", false) };
            var wave = new List<NeedRowState> { Wave("drinks", 9, 22, 7, NeedState.Bottleneck) };

            GuestNeedsSummary summary = GuestNeedsModel.Build(buildings, wave, true, 0, 1.0 / 3.0, _ => 2);

            Assert.AreEqual("7 waiting (+2)", summary.Rows[0].WaitingText);
        }

        [Test]
        public void QueueTrend_ComparesWithTheOldestSampleInTheWindow()
        {
            var trend = new QueueTrend(5.0);
            trend.Sample("drinks", 0.0, 3);
            trend.Sample("drinks", 3.0, 4);
            trend.Sample("drinks", 6.0, 6);

            Assert.AreEqual(2, trend.Growth("drinks"), "the sample at 0 s is older than 5 s");

            trend.Sample("drinks", 7.0, 2);
            Assert.AreEqual(0, trend.Growth("drinks"), "a shrinking queue does not grow");
            Assert.AreEqual(0, trend.Growth("food"));
        }

        [Test]
        public void Clock_RoundsUpToWholeSeconds()
        {
            Assert.AreEqual("0:51", GuestNeedsModel.Clock(50.2));
            Assert.AreEqual("1:30", GuestNeedsModel.Clock(90));
            Assert.AreEqual("0:00", GuestNeedsModel.Clock(-1));
        }

        private static List<string> NeedIds(IReadOnlyList<GuestNeedRow> rows)
        {
            var ids = new List<string>();
            foreach (GuestNeedRow row in rows) ids.Add(row.NeedId);
            return ids;
        }
    }
}
