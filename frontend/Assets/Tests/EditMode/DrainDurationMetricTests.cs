using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Analytics;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class DrainDurationMetricTests
    {
        private GameStateMachine machine;
        private DrainDurationMetric metric;
        private double now;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            now = 0.0;
            metric = new DrainDurationMetric(machine, () => now);
        }

        [TearDown]
        public void TearDown()
        {
            metric.Dispose();
        }

        private double Logged()
        {
            var payload = new Dictionary<string, object>();
            metric.AddTo(payload);
            return (double)payload[DrainDurationMetric.Key];
        }

        private void PlayWave(double drainStartsAt, double drainEndsAt)
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            now = drainStartsAt;
            machine.TryTransitionTo(GameState.WaveResolving);
            now = drainEndsAt;
            machine.TryTransitionTo(GameState.WaveComplete);
        }

        [Test]
        public void Drain_IsTheTimeFromTheTimerEndToWaveComplete()
        {
            PlayWave(90.0, 127.456);

            Assert.AreEqual(37.46, Logged(), 1e-9);
        }

        [Test]
        public void QueuesAlreadyClearAtTheTimerEnd_IsNoDrain()
        {
            PlayWave(90.0, 90.0);

            Assert.AreEqual(0.0, Logged(), 1e-9);
        }

        [Test]
        public void TimeAfterWaveComplete_DoesNotCount()
        {
            PlayWave(90.0, 100.0);

            now = 500.0;

            Assert.AreEqual(10.0, Logged(), 1e-9);
        }

        [Test]
        public void NextWave_MeasuresItsOwnDrain()
        {
            PlayWave(90.0, 130.0);
            machine.TryTransitionTo(GameState.Upgrade);
            machine.TryTransitionTo(GameState.AwaitingWave);

            PlayWave(300.0, 305.0);

            Assert.AreEqual(5.0, Logged(), 1e-9);
        }

        [Test]
        public void BeforeAnyDrain_IsZero()
        {
            Assert.AreEqual(0.0, Logged(), 1e-9);
        }

        [Test]
        public void WithTheCompletionTracker_WaveCompleteCarriesTheDrain()
        {
            var analytics = new RecordingAnalytics();
            using (var tracker = new WaveCompletionTracker(machine, analytics, metric))
            {
                PlayWave(90.0, 112.0);
            }

            Dictionary<string, object> complete = analytics.Events.Find(e => e.Name == WaveCompletionTracker.CompleteEvent).Payload;
            Assert.AreEqual(22.0, (double)complete[DrainDurationMetric.Key], 1e-9);
        }

        [Test]
        public void MissingDependencies_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new DrainDurationMetric(null, () => 0.0));
            Assert.Throws<ArgumentNullException>(() => new DrainDurationMetric(machine, null));
        }

        private class RecordingAnalytics : IAnalytics
        {
            public readonly List<(string Name, Dictionary<string, object> Payload)> Events = new List<(string, Dictionary<string, object>)>();

            public void Track(string eventName, Dictionary<string, object> payload) => Events.Add((eventName, payload));
        }
    }
}
