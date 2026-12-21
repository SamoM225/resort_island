using System;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class FinalScreenStepTests
    {
        private GameStateMachine machine;
        private WaveHistory history;
        private FakeFinalView view;
        private FinalScreenStep step;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            history = new WaveHistory();
            history.Record(1, 4, 80f, 1, 0);
            history.Record(2, 6, 100f, 0, 2);
            view = new FakeFinalView();
            step = new FinalScreenStep(machine, () => 8, history, () => 12345, view);
        }

        [Test]
        public void IsTheLastScreenOfTheUpgradeStep()
        {
            Assert.Greater(step.Order, 200);
        }

        [Test]
        public void BeforeTheLastWave_NothingOpens()
        {
            ClaimWave(3);

            Assert.IsFalse(step.TryOpen(() => { }));
            Assert.IsNull(view.Summary);
        }

        [Test]
        public void OnTheLastWave_TheSummaryOpens()
        {
            ClaimWave(8);

            Assert.IsTrue(step.TryOpen(() => { }));
            Assert.IsNotNull(view.Summary);
            Assert.AreEqual(12345, view.Summary.ResortValue);
            Assert.AreEqual(90.0, view.Summary.AverageSatisfaction, 0.001);
            Assert.AreEqual(2, view.Summary.Waves.Count);
            Assert.AreEqual(1, view.Summary.MovesBeforeWave);
            Assert.AreEqual(2, view.Summary.MovesInWave);
        }

        [Test]
        public void AfterTheLastWave_TheGameComesBackToTheFinalScreen()
        {
            machine.Restore(9, GameState.AwaitingWave);

            step.ShowIfFinishedAtStart();

            Assert.IsNotNull(view.Summary);
        }

        [Test]
        public void OnTheLastWaveItself_NothingComesBackAtStart()
        {
            machine.Restore(8, GameState.AwaitingWave);

            step.ShowIfFinishedAtStart();

            Assert.IsNull(view.Summary);
        }

        private void ClaimWave(int wave)
        {
            for (int i = 1; i < wave; i++)
            {
                machine.TryStartWave();
                machine.TryTransitionTo(GameState.WaveActive);
                machine.TryTransitionTo(GameState.WaveResolving);
                machine.TryTransitionTo(GameState.WaveComplete);
                machine.TryTransitionTo(GameState.Upgrade);
                machine.TryTransitionTo(GameState.AwaitingWave);
            }

            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
            machine.TryTransitionTo(GameState.Upgrade);
        }

        private class FakeFinalView : IFinalScreenView
        {
            public FinalSummary Summary { get; private set; }

            public event Action PlayAgain;

            public void Show(FinalSummary summary) => Summary = summary;

            public void Click() => PlayAgain?.Invoke();
        }
    }
}