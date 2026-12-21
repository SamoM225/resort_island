using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveHistoryTests
    {
        private WaveHistory history;

        [SetUp]
        public void SetUp()
        {
            history = new WaveHistory();
        }

        [Test]
        public void StartsEmpty()
        {
            Assert.AreEqual(0, history.Count);
            Assert.AreEqual(0.0, history.AverageSatisfaction);
        }

        [Test]
        public void Record_StoresTheWave()
        {
            history.Record(1, 4, 85f, 2, 1);

            WaveRecordSave record = history.Records[0];
            Assert.AreEqual(1, record.wave);
            Assert.AreEqual(4, record.rating);
            Assert.AreEqual(85f, record.satisfaction);
            Assert.AreEqual(2, record.movesBeforeWave);
            Assert.AreEqual(1, record.movesInWave);
        }

        [Test]
        public void Record_OfTheSameWave_ReplacesTheEarlierOne()
        {
            history.Record(1, 2, 60f, 0, 0);
            history.Record(1, 5, 95f, 1, 1);

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(5, history.Records[0].rating);
        }

        [Test]
        public void Records_AreInTheOrderOfTheWaves()
        {
            history.Record(2, 3, 70f, 0, 0);
            history.Record(1, 4, 80f, 0, 0);

            Assert.AreEqual(1, history.Records[0].wave);
            Assert.AreEqual(2, history.Records[1].wave);
        }

        [Test]
        public void AverageSatisfaction_IsTheMeanOfTheWaves()
        {
            history.Record(1, 4, 80f, 0, 0);
            history.Record(2, 6, 100f, 0, 0);

            Assert.AreEqual(90.0, history.AverageSatisfaction, 0.001);
        }

        [Test]
        public void Moves_AreSummedOverTheWaves()
        {
            history.Record(1, 4, 80f, 2, 1);
            history.Record(2, 4, 80f, 3, 0);

            Assert.AreEqual(5, history.TotalMovesBeforeWave);
            Assert.AreEqual(1, history.TotalMovesInWave);
        }

        [Test]
        public void Satisfaction_IsKeptInPercent()
        {
            history.Record(1, 3, 150f, 0, 0);
            history.Record(2, 3, -5f, 0, 0);

            Assert.AreEqual(100f, history.Records[0].satisfaction);
            Assert.AreEqual(0f, history.Records[1].satisfaction);
        }

        [Test]
        public void Record_OfAWaveBelowOne_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => history.Record(0, 3, 50f, 0, 0));
        }

        [Test]
        public void TheListOfTheSave_IsFilledDirectly()
        {
            var saved = new List<WaveRecordSave>();
            var shared = new WaveHistory(saved);

            shared.Record(1, 3, 50f, 0, 0);

            Assert.AreEqual(1, saved.Count);
        }

        [Test]
        public void Clear_EmptiesTheHistory()
        {
            history.Record(1, 3, 50f, 0, 0);

            history.Clear();

            Assert.AreEqual(0, history.Count);
        }
    }
}