using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Upgrades;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class BuildingUpgradeTests
    {
        private GameConfigs configs;
        private BuildingLevelRules rules;
        private ServiceRules service;
        private double waveSeconds;

        [SetUp]
        public void SetUp()
        {
            configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            rules = BuildingLevelRules.From(configs.Buildings);
            service = ServiceRules.From(configs.WaveSystem);
            waveSeconds = configs.WaveSystem.WaveTimerS;
        }

        private static BuildingLevelConfig Level(int level, int capacity, int cost)
            => new BuildingLevelConfig { Level = level, Capacity = capacity, UpgradeCost = cost };

        // ---- the level ladder ------------------------------------------------------------------

        [Test]
        public void Rules_ReadTheLadderFromTheConfig()
        {
            Assert.AreEqual(1, rules.StartLevel);
            Assert.AreEqual(3, rules.MaxLevel);
            Assert.AreEqual(3, rules.Seats(1));
            Assert.AreEqual(5, rules.Seats(2));
            Assert.AreEqual(7, rules.Seats(3));
        }

        [Test]
        public void NextCost_IsThePriceOfTheNextLevel_AndZeroAtTheTop()
        {
            Assert.AreEqual(500, rules.NextCost(1));
            Assert.AreEqual(1200, rules.NextCost(2));
            Assert.AreEqual(0, rules.NextCost(3));
        }

        [Test]
        public void Rules_ReadTheResortValueOfEveryLevel()
        {
            Assert.AreEqual(0, rules.ResortValue(1));
            Assert.AreEqual(500, rules.ResortValue(2));
            Assert.AreEqual(1200, rules.ResortValue(3));
            Assert.Throws<ArgumentException>(() => new BuildingLevelRules(new[] { new BuildingLevelConfig { Level = 1, Capacity = 3, ResortValue = -1 } }));
        }

        [Test]
        public void Clamp_KeepsBrokenSavedLevelsOnTheLadder()
        {
            Assert.AreEqual(1, rules.Clamp(0));
            Assert.AreEqual(3, rules.Clamp(9));
            Assert.AreEqual(7, rules.Seats(9));
            Assert.IsTrue(rules.IsMax(9));
            Assert.IsFalse(rules.IsMax(2));
        }

        [Test]
        public void Rules_RejectABrokenLadder()
        {
            Assert.Throws<ArgumentException>(() => new BuildingLevelRules(new List<BuildingLevelConfig>()));
            Assert.Throws<ArgumentException>(() => new BuildingLevelRules(new[] { Level(1, 3, 0), Level(3, 7, 1200) }));
            Assert.Throws<ArgumentException>(() => new BuildingLevelRules(new[] { Level(1, 3, 0), Level(1, 5, 500) }));
            Assert.Throws<ArgumentException>(() => new BuildingLevelRules(new[] { Level(1, 0, 0) }));
        }

        // ---- when an upgrade is possible -------------------------------------------------------

        [Test]
        public void Check_BetweenWavesWithEnoughCoins_IsAvailable()
        {
            Assert.AreEqual(UpgradeStatus.Available, BuildingUpgrade.Check(rules, 1, 500, GameState.AwaitingWave));
            Assert.AreEqual(UpgradeStatus.Available, BuildingUpgrade.Check(rules, 2, 5000, GameState.Upgrade));
        }

        [TestCase(GameState.WaveIncoming)]
        [TestCase(GameState.WaveActive)]
        [TestCase(GameState.WaveResolving)]
        [TestCase(GameState.WaveComplete)]
        public void Check_DuringAWave_IsNeverOffered(GameState state)
        {
            Assert.AreEqual(UpgradeStatus.NotBetweenWaves, BuildingUpgrade.Check(rules, 1, 99999, state));
        }

        [Test]
        public void Check_WithoutEnoughCoins_SaysWhatIsMissing()
        {
            Assert.AreEqual(UpgradeStatus.NotEnoughCoins, BuildingUpgrade.Check(rules, 2, 840, GameState.AwaitingWave));
            Assert.AreEqual(360, BuildingUpgrade.MissingCoins(rules, 2, 840));
            Assert.AreEqual(0, BuildingUpgrade.MissingCoins(rules, 1, 840));
        }

        [Test]
        public void Check_AtTheTopLevel_IsMaxEvenWithCoins()
        {
            Assert.AreEqual(UpgradeStatus.MaxLevel, BuildingUpgrade.Check(rules, 3, 99999, GameState.AwaitingWave));
            Assert.AreEqual(0, BuildingUpgrade.MissingCoins(rules, 3, 0));
        }

        // ---- what the panel shows --------------------------------------------------------------

        [Test]
        public void Offer_Level1_ShowsTheBuildDocNumbers()
        {
            UpgradeOffer offer = UpgradeOffer.For("restaurant", 1, 620, GameState.AwaitingWave, rules, service, waveSeconds);

            Assert.AreEqual(1, offer.Level);
            Assert.AreEqual(2, offer.NextLevel);
            Assert.AreEqual(3, offer.Seats);
            Assert.AreEqual(5, offer.NextSeats);
            Assert.AreEqual(500, offer.Cost);
            Assert.AreEqual(UpgradeStatus.Available, offer.Status);
            Assert.AreEqual(22, offer.PerWaveStaffed);
            Assert.AreEqual(37, offer.NextPerWaveStaffed);
            Assert.AreEqual(7, offer.PerWaveAlone);
            Assert.AreEqual(12, offer.NextPerWaveAlone);
        }

        [Test]
        public void Offer_Level2WithoutCoins_ShowsTheMissingAmount()
        {
            UpgradeOffer offer = UpgradeOffer.For("beachbar", 2, 840, GameState.AwaitingWave, rules, service, waveSeconds);

            Assert.AreEqual(UpgradeStatus.NotEnoughCoins, offer.Status);
            Assert.AreEqual(1200, offer.Cost);
            Assert.AreEqual(360, offer.MissingCoins);
            Assert.AreEqual(52, offer.NextPerWaveStaffed);
            Assert.AreEqual(17, offer.NextPerWaveAlone);
        }

        [Test]
        public void Offer_TopLevel_HasNoNextStep()
        {
            UpgradeOffer offer = UpgradeOffer.For("reception", 3, 5000, GameState.AwaitingWave, rules, service, waveSeconds);

            Assert.IsTrue(offer.IsMax);
            Assert.AreEqual(UpgradeStatus.MaxLevel, offer.Status);
            Assert.AreEqual(3, offer.NextLevel);
            Assert.AreEqual(7, offer.NextSeats);
            Assert.AreEqual(0, offer.Cost);
        }

        // ---- the wave simulation gets the seats ------------------------------------------------

        [Test]
        public void SetSeats_MoreSeatsSeatTheWaitingGuestsAtOnce()
        {
            var building = new BuildingService("drinks", rules.Seats(1), service);
            for (int unit = 0; unit < 6; unit++)
                building.Arrive();
            Assert.AreEqual(3, building.Seated);
            Assert.AreEqual(3, building.Waiting);

            building.SetSeats(rules.Seats(2));

            Assert.AreEqual(5, building.Seats);
            Assert.AreEqual(5, building.Seated);
            Assert.AreEqual(1, building.Waiting);
        }

        [Test]
        public void SetSeats_NeedsAtLeastOneSeat()
        {
            var building = new BuildingService("drinks", 3, service);
            Assert.Throws<ArgumentOutOfRangeException>(() => building.SetSeats(0));
        }

        [Test]
        public void WaveBuildings_UpgradedSeats_ChangeOnlyThatNeed()
        {
            WaveBuildings buildings = WaveBuildings.From(configs);

            buildings.SetBuildingState("drinks", 0, 7, staffed: true);

            Assert.AreEqual(7, buildings.SeatsOf("drinks"));
            Assert.AreEqual(3, buildings.SeatsOf("food"));
            Assert.IsTrue(buildings.Serves("relax"));
            Assert.IsFalse(buildings.Serves("spa"));
            Assert.Throws<ArgumentException>(() => buildings.SeatsOf("spa"));
        }
    }
}
