using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Analytics;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WorkerMovePromptMetricTests
    {
        private GameStateMachine machine;
        private FakeWorkerMoves moves;
        private Dictionary<string, NeedState> states;
        private Dictionary<string, int> queues;
        private WorkerMovePromptMetric metric;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            moves = new FakeWorkerMoves();
            states = new Dictionary<string, NeedState>();
            queues = new Dictionary<string, int>();
            metric = new WorkerMovePromptMetric(machine, moves,
                need => states.TryGetValue(need, out NeedState s) ? s : (NeedState?)null,
                need => queues.TryGetValue(need, out int q) ? q : 0);
        }

        [TearDown]
        public void TearDown()
        {
            metric.Dispose();
        }

        private double Rate()
        {
            var payload = new Dictionary<string, object>();
            metric.AddTo(payload);
            return (double)payload[WorkerMovePromptMetric.Key];
        }

        private void Need(string needId, NeedState state, int queue)
        {
            states[needId] = state;
            queues[needId] = queue;
        }

        private void StartWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }

        [Test]
        public void MoveToAQueueWithoutWarning_IsBeforePrompt()
        {
            StartWave();
            Need("drinks", NeedState.Ok, 2);

            moves.Move("drinks");

            Assert.AreEqual(1.0, Rate(), 1e-9);
        }

        [Test]
        public void MoveToABottleneck_IsAfterPrompt()
        {
            StartWave();
            Need("drinks", NeedState.Bottleneck, 6);

            moves.Move("drinks");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void MoveToARecoveringNeed_IsAfterPrompt()
        {
            StartWave();
            Need("drinks", NeedState.Recovering, 5);

            moves.Move("drinks");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void MoveToANeedWithoutQueue_IsNotBeforePrompt()
        {
            StartWave();
            Need("drinks", NeedState.Ok, 0);

            moves.Move("drinks");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void Rate_IsTheShareOfInWaveMoves()
        {
            StartWave();
            Need("drinks", NeedState.Ok, 1);
            Need("food", NeedState.Bottleneck, 7);

            moves.Move("drinks");
            moves.Move("food");
            moves.Move("food");

            Assert.AreEqual(0.33, Rate(), 1e-9);
        }

        [Test]
        public void MovesOutsideTheWave_DoNotCount()
        {
            Need("drinks", NeedState.Ok, 2);
            moves.Move("drinks");
            StartWave();
            Need("food", NeedState.Bottleneck, 6);

            moves.Move("food");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void MovesDuringTheDrain_Count()
        {
            StartWave();
            machine.TryTransitionTo(GameState.WaveResolving);
            Need("drinks", NeedState.Ok, 3);

            moves.Move("drinks");

            Assert.AreEqual(1.0, Rate(), 1e-9);
        }

        [Test]
        public void MoveToABuildingWithoutNeed_CountsAsAfterPrompt()
        {
            StartWave();

            moves.Move(null);
            moves.Move("unknown");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void WithoutMoves_RateIsZero()
        {
            StartWave();

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void NextWave_StartsFromZero()
        {
            StartWave();
            Need("drinks", NeedState.Ok, 2);
            moves.Move("drinks");
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);
            machine.TryTransitionTo(GameState.AwaitingWave);

            StartWave();
            Need("drinks", NeedState.Bottleneck, 6);
            moves.Move("drinks");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void Dispose_StopsCounting()
        {
            StartWave();
            metric.Dispose();
            Need("drinks", NeedState.Ok, 2);

            moves.Move("drinks");

            Assert.AreEqual(0.0, Rate(), 1e-9);
        }

        [Test]
        public void MissingDependencies_Throw()
        {
            Func<string, NeedState?> state = need => null;
            Func<string, int> queue = need => 0;
            Assert.Throws<ArgumentNullException>(() => new WorkerMovePromptMetric(null, moves, state, queue));
            Assert.Throws<ArgumentNullException>(() => new WorkerMovePromptMetric(machine, null, state, queue));
            Assert.Throws<ArgumentNullException>(() => new WorkerMovePromptMetric(machine, moves, null, queue));
            Assert.Throws<ArgumentNullException>(() => new WorkerMovePromptMetric(machine, moves, state, null));
        }
    }
}
