using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveAutosaveTests
    {
        private GameStateMachine machine;
        private WaveAutosave autosave;
        private int saves;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            saves = 0;
            autosave = new WaveAutosave(machine, 10, () => saves++);
        }

        [TearDown]
        public void TearDown() => autosave.Dispose();

        private void StartWave()
        {
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveIncoming));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive));
        }

        [Test]
        public void TheIntervalComesFromTheWaveSystemConfig()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));

            Assert.AreEqual(10f, configs.WaveSystem.AutosaveIntervalS);
        }

        [Test]
        public void AMissingInterval_FailsTheConfigs()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json"))
                .Replace("\"autosave_interval_s\": 10,", string.Empty);

            Assert.Catch<Newtonsoft.Json.JsonException>(() => GameConfigs.Parse(json));
        }

        [Test]
        public void DuringAWave_SavesEveryInterval()
        {
            StartWave();

            for (int frame = 0; frame < 9; frame++) autosave.Tick(1);
            Assert.AreEqual(0, saves);
            autosave.Tick(1);
            Assert.AreEqual(1, saves);
            for (int frame = 0; frame < 20; frame++) autosave.Tick(1);
            Assert.AreEqual(3, saves);
        }

        [Test]
        public void TheDrainAndTheIncomingFerry_AreSavedToo()
        {
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveIncoming));
            autosave.Tick(10);
            Assert.AreEqual(1, saves);

            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));
            autosave.Tick(10);
            Assert.AreEqual(2, saves);
        }

        [Test]
        public void BetweenWaves_NothingIsSaved()
        {
            autosave.Tick(60);
            Assert.AreEqual(0, saves, "awaiting the wave");

            StartWave();
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveResolving));
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveComplete));
            autosave.Tick(60);
            Assert.IsTrue(machine.TryTransitionTo(GameState.Upgrade));
            autosave.Tick(60);

            Assert.AreEqual(0, saves, "Wave Complete and the upgrade are saved on their changes");
        }

        [Test]
        public void APausedGame_IsNotSavedAgainAndAgain()
        {
            StartWave();
            autosave.Tick(9);

            for (int frame = 0; frame < 1000; frame++) autosave.Tick(0); // Time.timeScale = 0 → deltaTime 0

            Assert.AreEqual(0, saves);
            autosave.Tick(1);
            Assert.AreEqual(1, saves, "the time counts on after the pause");
        }

        [Test]
        public void ALongFrame_SavesOnce()
        {
            StartWave();

            autosave.Tick(35);

            Assert.AreEqual(1, saves);
        }

        [Test]
        public void AStateChange_StartsTheIntervalAgain()
        {
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveIncoming));
            autosave.Tick(8);
            Assert.IsTrue(machine.TryTransitionTo(GameState.WaveActive)); // saved by WaveProgress on the change

            autosave.Tick(8);
            Assert.AreEqual(0, saves);
            autosave.Tick(2);
            Assert.AreEqual(1, saves);
        }

        [Test]
        public void AnIntervalNotAboveZero_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveAutosave(machine, 0, () => { }));
            Assert.Throws<ArgumentOutOfRangeException>(() => new WaveAutosave(machine, -5, () => { }));
        }
    }
}
