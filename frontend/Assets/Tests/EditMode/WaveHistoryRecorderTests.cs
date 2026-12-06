using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveHistoryRecorderTests
    {
        private GameStateMachine machine;
        private FakeMoves moves;
        private WaveHistory history;
        private WaveRating rating;
        private WaveScore score;
        private WaveHistoryRecorder recorder;
        private int changes;

        [SetUp]
        public void SetUp()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            rating = WaveRating.From(configs);
            machine = new GameStateMachine();
            moves = new FakeMoves();
            history = new WaveHistory();
            score = NewScore(1);
            changes = 0;
            recorder = new WaveHistoryRecorder(machine, moves, () => score, history, () => changes++);
        }

        [TearDown]
        public void TearDown()
        {
            recorder.Dispose();
        }

        [Test]
        public void Claim_RecordsTheRatingAndTheSatisfactionOfTheWave()
        {
            ClaimWave();

            Assert.AreEqual(1, history.Count);
            WaveRecordSaveView record = new WaveRecordSaveView(history);
            Assert.AreEqual(1, record.Wave);
            Assert.AreEqual(score.Rating, record.Rating);
            Assert.AreEqual(score.Satisfaction, record.Satisfaction, 0.001f);
        }

        [Test]
        public void NothingIsRecordedBeforeTheClaim()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);

            Assert.AreEqual(0, history.Count);
        }

        [Test]
        public void Moves_AreCountedBeforeTheWaveAndInTheWave()
        {
            moves.Raise();
            moves.Raise();
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            moves.Raise();
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);

            Assert.AreEqual(2, history.Records[0].movesBeforeWave);
            Assert.AreEqual(1, history.Records[0].movesInWave);
        }

        [Test]
        public void AMoveAfterTheWave_CountsForTheNextWave()
        {
            ClaimWave();
            moves.Raise();
            machine.TryTransitionTo(GameState.AwaitingWave);
            score = NewScore(2);

            ClaimWave();

            Assert.AreEqual(2, history.Count);
            Assert.AreEqual(0, history.Records[0].movesBeforeWave);
            Assert.AreEqual(1, history.Records[1].movesBeforeWave);
        }

        [Test]
        public void WithoutAScore_NothingIsRecorded()
        {
            score = null;

            ClaimWave();

            Assert.AreEqual(0, history.Count);
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void TheRecord_IsAnnounced()
        {
            ClaimWave();

            Assert.AreEqual(1, changes);
        }

        [Test]
        public void Dispose_StopsRecording()
        {
            recorder.Dispose();

            ClaimWave();

            Assert.AreEqual(0, history.Count);
        }

        private WaveScore NewScore(int wave)
        {
            var created = new WaveScore(rating, wave);
            created.RecordWait("drinks", 0.0);
            return created;
        }

        private void ClaimWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);
        }

        private readonly struct WaveRecordSaveView
        {
            private readonly ResortIsland.Save.WaveRecordSave record;

            public WaveRecordSaveView(WaveHistory history)
            {
                record = history.Records[0];
            }

            public int Wave => record.wave;
            public int Rating => record.rating;
            public float Satisfaction => record.satisfaction;
        }

        private class FakeMoves : IWorkerMoves
        {
            public event Action<string> Moved;

            public void Raise() => Moved?.Invoke("drinks");
        }
    }
}