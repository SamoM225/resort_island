using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class BuildingBoostsTests
    {
        private GameConfigs configs;
        private GameStateMachine machine;
        private BuildingService bar;
        private BuildingService secondBar;
        private BuildingService restaurant;
        private WaveBuildings buildings;
        private BuildingBoosts boosts;
        private int energy;
        private int spent;

        [SetUp]
        public void SetUp()
        {
            configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            machine = new GameStateMachine();
            ServiceRules rules = ServiceRules.From(configs.WaveSystem);
            bar = new BuildingService("drinks", 1, rules) { Staffed = true };
            secondBar = new BuildingService("drinks", 1, rules) { Staffed = true };
            restaurant = new BuildingService("food", 1, rules) { Staffed = true };
            buildings = new WaveBuildings(new[] { bar, secondBar, restaurant });
            energy = 10;
            spent = 0;
            boosts = new BuildingBoosts(machine, buildings, configs.Energy, TrySpend);
        }

        [TearDown]
        public void TearDown() => boosts.Dispose();

        private bool TrySpend(int amount)
        {
            if (energy < amount) return false;
            energy -= amount;
            spent += amount;
            return true;
        }

        private void StartWave()
        {
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveIncoming));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive));
        }

        private void FinishWave()
        {
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveComplete));
            Assert.IsTrue(machine.TryTransitionTo(GameState.Upgrade));
            Assert.IsTrue(machine.TryTransitionTo(GameState.AwaitingWave));
        }

        [Test]
        public void TheTunablesComeFromTheEnergyConfig()
        {
            Assert.AreEqual(3, boosts.Cost);
            Assert.AreEqual(1, boosts.MaxPerBuilding);
            Assert.AreEqual(15.0, boosts.DurationSeconds, 1e-9);
            Assert.AreEqual(2.0, boosts.SpeedMultiplier, 1e-9, "speed_reduction_pct 0.5 halves the service time");
        }

        [Test]
        public void Boost_CostsTheConfiguredEnergyAndRunsForItsDuration()
        {
            StartWave();

            Assert.AreEqual(BoostResult.Boosted, boosts.TryBoost("drinks", 0));
            Assert.AreEqual(3, spent);
            Assert.IsTrue(bar.IsBoosted);
            Assert.AreEqual(15.0, boosts.SecondsLeft("drinks", 0), 1e-9);
            Assert.IsFalse(secondBar.IsBoosted, "only the tapped building is boosted");
        }

        [Test]
        public void Boost_HalvesTheServiceTimeOfSeatedGuests()
        {
            double serviceTime = configs.WaveSystem.ServiceTimeS;
            StartWave();
            bar.Arrive();
            restaurant.Arrive();
            boosts.TryBoost("drinks", 0);
            var servedAt = new System.Collections.Generic.List<string>();
            bar.UnitServed += () => servedAt.Add("drinks");
            restaurant.UnitServed += () => servedAt.Add("food");

            buildings.Tick(serviceTime / 2 + 0.01);

            CollectionAssert.AreEqual(new[] { "drinks" }, servedAt, "the boosted bar served in half the time, the restaurant did not");
        }

        [Test]
        public void Boost_EndsAfterItsDurationAndTheSpeedGoesBack()
        {
            StartWave();
            boosts.TryBoost("drinks", 0);

            buildings.Tick(10);
            Assert.AreEqual(5.0, boosts.SecondsLeft("drinks", 0), 1e-9);
            buildings.Tick(6);

            Assert.IsFalse(bar.IsBoosted);
            Assert.AreEqual(0.0, boosts.SecondsLeft("drinks", 0), 1e-9);
        }

        [Test]
        public void Boost_EndingInsideATick_SpeedsUpOnlyTheBoostedPart()
        {
            double serviceTime = configs.WaveSystem.ServiceTimeS; // 12 s staffed
            StartWave();
            boosts.TryBoost("drinks", 0);
            buildings.Tick(14);  // 1 s of boost left
            bar.Arrive();
            bool served = false;
            bar.UnitServed += () => served = true;

            // 1 s boosted (2 s of work) + the rest at normal speed: done after serviceTime - 1 s
            buildings.Tick(serviceTime - 1 - 0.01);
            Assert.IsFalse(served);
            buildings.Tick(0.02);
            Assert.IsTrue(served);
        }

        [Test]
        public void ABuildingCanBeBoostedOncePerWave()
        {
            StartWave();
            Assert.AreEqual(BoostResult.Boosted, boosts.TryBoost("drinks", 0));

            Assert.AreEqual(BoostResult.AlreadyUsed, boosts.TryBoost("drinks", 0));
            Assert.AreEqual(3, spent, "a refused boost costs nothing");
            Assert.IsFalse(boosts.CanBoost("drinks", 0));
            Assert.AreEqual(BoostResult.Boosted, boosts.TryBoost("drinks", 1), "the second bar has its own boost");
            Assert.AreEqual(BoostResult.Boosted, boosts.TryBoost(restaurant));
        }

        [Test]
        public void TheNextWaveGivesEveryBuildingItsBoostBack()
        {
            StartWave();
            boosts.TryBoost("drinks", 0);
            FinishWave();
            StartWave();

            Assert.IsTrue(boosts.CanBoost("drinks", 0));
            Assert.AreEqual(BoostResult.Boosted, boosts.TryBoost("drinks", 0));
        }

        [Test]
        public void WithoutEnoughEnergy_NothingHappensAndTheWaveGoesOn()
        {
            energy = 0;
            StartWave();
            bar.Arrive();

            Assert.AreEqual(BoostResult.NotEnoughEnergy, boosts.TryBoost("drinks", 0));
            Assert.IsFalse(bar.IsBoosted);
            Assert.AreEqual(0, spent);
            Assert.IsTrue(boosts.CanBoost("drinks", 0), "the boost is still there once the player has Energy");
            Assert.AreEqual(GameState.WaveActive, machine.Current);

            buildings.Tick(configs.WaveSystem.ServiceTimeS + 0.01);
            Assert.IsTrue(bar.IsClear, "the building serves at its normal speed without the boost");
            Assert.IsNotNull(BuildingBoosts.MessageFor(BoostResult.NotEnoughEnergy));
        }

        [Test]
        public void BetweenWaves_NothingCanBeBoosted()
        {
            Assert.AreEqual(BoostResult.NotDuringWave, boosts.TryBoost("drinks", 0));
            Assert.IsFalse(boosts.CanBoost("drinks", 0));
            Assert.AreEqual(0, spent);

            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveIncoming));
            Assert.AreEqual(BoostResult.NotDuringWave, boosts.TryBoost("drinks", 0), "the guests are still on the ferry");
        }

        [Test]
        public void AnUnknownBuilding_IsNotBoosted()
        {
            StartWave();
            var other = new BuildingService("drinks", 1, ServiceRules.From(configs.WaveSystem));

            Assert.AreEqual(BoostResult.UnknownBuilding, boosts.TryBoost("drinks", 5));
            Assert.AreEqual(BoostResult.UnknownBuilding, boosts.TryBoost("spa", 0));
            Assert.AreEqual(BoostResult.UnknownBuilding, boosts.TryBoost(other));
            Assert.AreEqual(0, spent);
        }

        [Test]
        public void TheWaveEnding_EndsTheRunningBoost()
        {
            StartWave();
            boosts.TryBoost("drinks", 0);

            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));

            Assert.IsFalse(bar.IsBoosted);
        }

        [Test]
        public void APausedGame_KeepsTheBoostTimeLeft()
        {
            StartWave();
            boosts.TryBoost("drinks", 0);
            buildings.Tick(4);

            // the pause stops the game time: the wave is not ticked (Time.timeScale = 0 → deltaTime 0)
            buildings.Tick(0);

            Assert.AreEqual(11.0, boosts.SecondsLeft("drinks", 0), 1e-9);
            BuildingBoostSave saved = boosts.Snapshot().buildings.Find(entry => entry.need == "drinks" && entry.index == 0);
            Assert.AreEqual(11.0, saved.secondsLeft, 1e-9);
            Assert.AreEqual(1, saved.uses);
        }

        [Test]
        public void AKilledWave_StartsAgainWithItsBoosts()
        {
            StartWave();
            boosts.TryBoost("drinks", 0);
            buildings.Tick(6);
            BoostSaveData saved = Roundtrip(boosts.Snapshot());

            // the game is started again: the wave from the beginning (WaveProgress.Resume)
            boosts.Dispose();
            var machineAgain = new GameStateMachine();
            machineAgain.Restore(saved.wave, GameState.AwaitingWave);
            ServiceRules rules = ServiceRules.From(configs.WaveSystem);
            var barAgain = new BuildingService("drinks", 1, rules) { Staffed = true };
            var buildingsAgain = new WaveBuildings(new[] { barAgain, new BuildingService("food", 1, rules) });
            boosts = new BuildingBoosts(machineAgain, buildingsAgain, configs.Energy, TrySpend);
            boosts.Restore(saved);

            Assert.IsNotNull(boosts.Snapshot(), "kept until the wave is played again");
            Assert.IsTrue(machineAgain.TryTransitionTo(GameState.WaveIncoming));
            Assert.IsTrue(machineAgain.TryTransitionTo(GameState.WaveActive));

            Assert.AreEqual(9.0, barAgain.BoostSecondsLeft, 1e-9, "the time left runs again");
            Assert.AreEqual(BoostResult.AlreadyUsed, boosts.TryBoost("drinks", 0), "the Energy was paid once");
            Assert.AreEqual(3, spent);
        }

        [Test]
        public void BoostsOfAnotherWave_AreNotRestored()
        {
            var saved = new BoostSaveData { wave = 4 };
            saved.buildings.Add(new BuildingBoostSave { need = "drinks", index = 0, uses = 1, secondsLeft = 5 });

            boosts.Restore(saved);
            StartWave();

            Assert.IsFalse(bar.IsBoosted);
            Assert.IsTrue(boosts.CanBoost("drinks", 0));
        }

        [Test]
        public void AfterTheWave_NothingIsSaved()
        {
            Assert.IsNull(boosts.Snapshot(), "no boost yet");
            StartWave();
            boosts.TryBoost("drinks", 0);
            Assert.IsNotNull(boosts.Snapshot());

            FinishWave();

            Assert.IsNull(boosts.Snapshot());
        }

        [Test]
        public void RunningLabel_ShowsTheSpeedAndTheSecondsLeft()
        {
            Assert.AreEqual("×2 · 15s", BuildingBoosts.RunningLabel(15.0, 2.0));
            Assert.AreEqual("×2 · 12s", BuildingBoosts.RunningLabel(11.2, 2.0));
            Assert.AreEqual("×1.5 · 1s", BuildingBoosts.RunningLabel(0.3, 1.5));
        }

        private static BoostSaveData Roundtrip(BoostSaveData data)
        {
            var wave = new WaveSaveData { boosts = data };
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(wave);
            return Newtonsoft.Json.JsonConvert.DeserializeObject<WaveSaveData>(json).boosts;
        }
    }
}
