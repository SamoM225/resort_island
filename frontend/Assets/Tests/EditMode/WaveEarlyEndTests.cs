using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveEarlyEndTests
    {
        private GameConfigs configs;
        private WaveRating rating;
        private GameStateMachine machine;
        private WaveArrivalsPresenter arrivals;
        private WaveBuildings buildings;
        private WaveWaits waits;
        private WaveEarlyEnd earlyEnd;
        private int dismissed;

        private sealed class OnePlan : IWavePlanner
        {
            private readonly WavePlan plan;
            public OnePlan(WavePlan plan) => this.plan = plan;
            public WavePlan Plan(int wave) => plan;
        }

        [SetUp]
        public void SetUp()
        {
            configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            rating = WaveRating.From(configs);
            machine = new GameStateMachine();
            arrivals = new WaveArrivalsPresenter(machine, new OnePlan(new WavePlan(1, 8, new[] { new NeedDemand("drinks", 8) })), 60);
            var bar = new BuildingService("drinks", 1, ServiceRules.From(configs.WaveSystem)) { Staffed = true };
            buildings = new WaveBuildings(new[] { bar });
            waits = new WaveWaits(machine, rating, buildings);
            dismissed = 0;
            earlyEnd = new WaveEarlyEnd(machine, machine, () => arrivals.Current, () => waits.Current, buildings, () => dismissed++);
        }

        [TearDown]
        public void TearDown()
        {
            waits.Dispose();
            arrivals.Dispose();
        }

        [Test]
        public void BetweenWaves_TheWaveCannotBeEnded()
        {
            Assert.IsFalse(earlyEnd.CanEnd);
            Assert.IsFalse(earlyEnd.End());
            Assert.AreEqual(GameState.AwaitingWave, machine.Current);
        }

        [Test]
        public void End_OpensWaveCompleteAndEmptiesTheQueues()
        {
            StartWave();
            buildings.Arrive("drinks"); // seated at once (1 seat, wait 0)
            buildings.Arrive("drinks"); // waits in the queue

            Assert.IsTrue(earlyEnd.CanEnd);
            Assert.IsTrue(earlyEnd.End());

            Assert.AreEqual(GameState.WaveComplete, machine.Current);
            Assert.AreEqual(0, buildings.WaitingFor("drinks"));
            Assert.IsTrue(buildings.ServiceFor("drinks").IsClear);
            Assert.AreEqual(1, dismissed, "the guests on the island go home");
        }

        [Test]
        public void End_RatesEveryUnservedGuestAsTheWorstWait_WithoutCoins()
        {
            StartWave();
            buildings.Arrive("drinks"); // 1 of 8 seated

            earlyEnd.End();

            WaveScore score = waits.Current;
            Assert.AreEqual(1, score.Units, "coins only for the seated guest");
            Assert.AreEqual(7, score.Unserved["drinks"]);
            Assert.AreEqual(configs.WaveSystem.WaveFloor, score.SatisfactionRatio, 1e-6,
                "1 perfect wait and 7 at unit_floor rate below the wave floor");
        }

        [Test]
        public void EndingEarly_NeverRatesBetterThanTheSeatedGuestsAlone()
        {
            StartWave();
            buildings.Arrive("drinks"); // seated at once: alone it would be a perfect wave
            double seatedOnly = waits.Current.SatisfactionRatio;

            earlyEnd.End();

            Assert.Less(waits.Current.SatisfactionRatio, seatedOnly);
        }

        [Test]
        public void Unserved_SurvivesTheSave()
        {
            StartWave();
            buildings.Arrive("drinks");
            earlyEnd.End();

            WaveSaveDataRoundTrip(waits.Current, out WaveScore restored);

            Assert.AreEqual(waits.Current.Units, restored.Units);
            Assert.AreEqual(7, restored.Unserved["drinks"]);
            Assert.AreEqual(waits.Current.SatisfactionRatio, restored.SatisfactionRatio, 1e-9);
        }

        private void WaveSaveDataRoundTrip(WaveScore score, out WaveScore restored)
        {
            var saved = WaveProgress.Snapshot(machine, score);
            restored = WaveProgress.RestoreScore(rating, saved);
        }

        private void StartWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }
    }
}
