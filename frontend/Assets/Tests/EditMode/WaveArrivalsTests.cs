using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveArrivalsTests
    {
        private GameConfigs configs;
        private ScriptedWavePlanner planner;
        private List<WaveArrivalUnit> arrived;

        [SetUp]
        public void SetUp()
        {
            configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            planner = new ScriptedWavePlanner(configs.Waves, StartingNeeds.From(configs.Buildings));
            arrived = new List<WaveArrivalUnit>();
        }

        private WaveArrivals ArrivalsOf(WavePlan plan)
        {
            WaveArrivals arrivals = new WaveArrivals(plan, configs.WaveSystem.WaveTimerS);
            arrivals.UnitArrived += arrived.Add;
            return arrivals;
        }

        private static WavePlan OneNeed(string needId, int units) => new WavePlan(1, units, new[] { new NeedDemand(needId, units) });

        [Test]
        public void Timer_ComesFromTheWaveSystemConfig()
        {
            Assert.AreEqual(90.0, ArrivalsOf(planner.Plan(1)).Duration);
        }

        [Test]
        public void EveryUnitOfTheWaveTable_ArrivesWithinTheTimer()
        {
            WaveArrivals arrivals = ArrivalsOf(planner.Plan(1));

            arrivals.Tick(90.0);

            Assert.AreEqual(22, arrivals.Total);
            Assert.IsTrue(arrivals.AllArrived);
            Assert.AreEqual(8, arrived.Count(unit => unit.NeedId == "rooms"));
            Assert.AreEqual(8, arrived.Count(unit => unit.NeedId == "drinks"));
            Assert.AreEqual(6, arrived.Count(unit => unit.NeedId == "food"));
        }

        [Test]
        public void NobodyArrives_BeforeTheFirstSlot()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("drinks", 8));

            arrivals.Tick(11.2);

            CollectionAssert.IsEmpty(arrived);
            Assert.AreEqual(0.05, arrivals.TimeUntilNext, 1e-9);
        }

        [Test]
        public void Units_ArriveEvenlyOverTheTimer()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("drinks", 8));

            for (int slot = 1; slot <= 8; slot++)
            {
                arrivals.Tick(11.25);
                Assert.AreEqual(slot, arrivals.Arrived);
            }

            Assert.IsTrue(arrivals.AllArrived);
        }

        [Test]
        public void EachNeed_IsSpreadOverTheWholeTimer()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("food", 6));

            arrivals.Tick(14.99);
            Assert.AreEqual(0, arrivals.Arrived);
            arrivals.Tick(0.01);
            Assert.AreEqual(1, arrivals.Arrived);
            arrivals.Tick(74.99);
            Assert.AreEqual(5, arrivals.Arrived);
            arrivals.Tick(0.01);
            Assert.AreEqual(6, arrivals.Arrived);
        }

        [Test]
        public void Needs_ArriveInTimeOrder()
        {
            WaveArrivals arrivals = ArrivalsOf(planner.Plan(1));

            arrivals.Tick(15.0);

            CollectionAssert.AreEqual(new[] { "rooms", "drinks", "food" },
                arrived.ConvertAll(unit => unit.NeedId));
            Assert.AreEqual(7.5, arrivals.TimeUntilNext, 1e-9);
        }

        [Test]
        public void LastUnits_ArriveWhenTheTimerEnds()
        {
            WaveArrivals arrivals = ArrivalsOf(planner.Plan(1));

            arrivals.Tick(89.99);
            Assert.AreEqual(19, arrivals.Arrived);

            arrivals.Tick(0.01);
            Assert.IsTrue(arrivals.AllArrived);
            Assert.AreEqual(double.PositiveInfinity, arrivals.TimeUntilNext);
        }

        [Test]
        public void Arrivals_DoNotDependOnFrameLength()
        {
            ArrivalsOf(planner.Plan(5)).Tick(90.0);
            List<string> oneFrame = arrived.ConvertAll(unit => unit.Id);

            arrived.Clear();
            WaveArrivals manyFrames = ArrivalsOf(planner.Plan(5));
            for (int frame = 0; frame < 5400; frame++)
                manyFrames.Tick(1.0 / 60.0);

            Assert.IsTrue(manyFrames.AllArrived);
            CollectionAssert.AreEqual(oneFrame, arrived.ConvertAll(unit => unit.Id));
        }

        [Test]
        public void RepeatedNeedUnitsHaveDistinctStableWaveIdentities()
        {
            WavePlan plan = new WavePlan(7, 3, new[]
            {
                new NeedDemand("food", 2),
                new NeedDemand("food", 1)
            });
            ArrivalsOf(plan).Tick(90.0);
            List<string> firstIds = arrived.ConvertAll(unit => unit.Id);

            arrived.Clear();
            ArrivalsOf(plan).Tick(90.0);

            Assert.AreEqual(3, firstIds.Distinct().Count());
            CollectionAssert.AreEqual(firstIds, arrived.ConvertAll(unit => unit.Id));
            Assert.IsTrue(arrived.TrueForAll(unit => unit.Wave == 7 && unit.NeedId == "food"));
        }

        [Test]
        public void AnAddedUnit_ArrivesAtItsTimeAmongThePlannedOnes()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("food", 2));
            var extra = new WaveArrivalUnit(1, 2, "food", 0);

            arrivals.Add(50.0, extra);

            Assert.AreEqual(3, arrivals.Total);
            CollectionAssert.Contains(arrivals.Units, extra);
            arrivals.Tick(49.0);
            CollectionAssert.DoesNotContain(arrived, extra);
            arrivals.Tick(1.0);
            CollectionAssert.AreEqual(new[] { "1:0", "1:2" }, arrived.ConvertAll(unit => unit.Id));
            arrivals.Tick(40.0);
            Assert.IsTrue(arrivals.AllArrived);
        }

        [Test]
        public void AUnitAddedForAPastTime_ArrivesWithTheNextTick()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("food", 1));
            arrivals.Tick(30.0);

            arrivals.Add(10.0, new WaveArrivalUnit(1, 1, "food"));
            arrivals.Tick(0.0);

            CollectionAssert.AreEqual(new[] { "1:1" }, arrived.ConvertAll(unit => unit.Id));
        }

        [Test]
        public void AddingAScheduledUnitAgain_IsRejected()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("food", 1));

            Assert.Throws<ArgumentException>(() => arrivals.Add(10.0, new WaveArrivalUnit(1, 0, "food")));
            Assert.Throws<ArgumentNullException>(() => arrivals.Add(10.0, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => arrivals.Add(double.NaN, new WaveArrivalUnit(1, 1, "food")));
        }

        [Test]
        public void NeedWithoutUnits_BringsNobody()
        {
            WaveArrivals arrivals = ArrivalsOf(OneNeed("relax", 0));

            arrivals.Tick(90.0);

            Assert.AreEqual(0, arrivals.Total);
            Assert.IsTrue(arrivals.AllArrived);
        }

        [Test]
        public void Tick_CannotGoBackInTime()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ArrivalsOf(planner.Plan(1)).Tick(-1.0));
        }

        [Test]
        public void Timer_MustBeAboveZero()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveArrivals(planner.Plan(1), 0));
        }
    }
}
