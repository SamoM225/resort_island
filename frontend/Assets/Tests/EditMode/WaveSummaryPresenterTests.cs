using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveSummaryPresenterTests
    {
        private GameStateMachine machine;
        private WaveScore score;
        private WavePlan plan;
        private FakeSummaryView view;
        private WaveSummaryPresenter presenter;

        [SetUp]
        public void SetUp()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            machine = new GameStateMachine();
            score = new WaveScore(WaveRating.From(configs), 1);
            score.RecordWait("drinks", 0.0);
            score.RecordWait("drinks", 0.0);
            plan = new WavePlan(1, 12, new List<NeedDemand> { new NeedDemand("drinks", 3) });
            view = new FakeSummaryView();
            presenter = new WaveSummaryPresenter(machine, () => score, wave => plan, () => new NoQueueTimes(), view);
        }

        [TearDown]
        public void TearDown()
        {
            presenter.Dispose();
        }

        [Test]
        public void NothingIsShownBeforeWaveComplete()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            machine.TryTransitionTo(GameState.WaveResolving);

            Assert.IsNull(view.Summary);
        }

        [Test]
        public void WaveComplete_ShowsServedAndTotalUnits()
        {
            GoToWaveComplete();

            Assert.IsNotNull(view.Summary);
            Assert.AreEqual(2, view.Summary.Served);
            Assert.AreEqual(3, view.Summary.Total);
            CollectionAssert.AreEqual(new[] { "drinks" }, view.Summary.WentWell);
        }

        [Test]
        public void WithoutAScore_NothingIsShown()
        {
            score = null;

            GoToWaveComplete();

            Assert.IsNull(view.Summary);
        }

        [Test]
        public void WithoutAPlan_TheTotalIsTheServedUnits()
        {
            plan = null;

            GoToWaveComplete();

            Assert.AreEqual(2, view.Summary.Total);
        }

        [Test]
        public void Dispose_StopsReacting()
        {
            presenter.Dispose();

            GoToWaveComplete();

            Assert.IsNull(view.Summary);
        }

        [Test]
        public void Summary_CarriesTheEnergyAndTheResortValueOfTheWave()
        {
            presenter.Dispose();
            presenter = new WaveSummaryPresenter(machine, () => score, wave => plan, () => new NoQueueTimes(), view, rating => rating * 10);

            GoToWaveComplete();

            Assert.AreEqual(score.Energy, view.Summary.Energy);
            Assert.AreEqual(score.Rating * 10, view.Summary.ResortValue);
        }
        [Test]
        public void Summary_UsesTheQueueTimesOfTheWave()
        {
            presenter.Dispose();
            presenter = new WaveSummaryPresenter(machine, () => score, wave => plan, () => new LongDrinksQueue(), view);

            GoToWaveComplete();

            CollectionAssert.IsEmpty(view.Summary.WentWell);
            Assert.AreEqual("drinks", view.Summary.Improvements[0].NeedId);
            Assert.AreEqual(ImprovementReason.NoWorker, view.Summary.Improvements[0].Reason);
        }

        [Test]
        public void WithoutQueueTimes_EveryNeedWentWell()
        {
            presenter.Dispose();
            presenter = new WaveSummaryPresenter(machine, () => score, wave => plan, () => null, view);

            GoToWaveComplete();

            CollectionAssert.AreEqual(new[] { "drinks" }, view.Summary.WentWell);
        }

        private void GoToWaveComplete()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
            machine.TryTransitionTo(GameState.WaveResolving);
            machine.TryTransitionTo(GameState.WaveComplete);
        }

        private class LongDrinksQueue : INeedQueueTimes
        {
            public double QueueSeconds(string needId) => needId == "drinks" ? 15 : 0;

            public double StaffedQueueSeconds(string needId) => 0;
        }

        private class FakeSummaryView : IWaveSummaryView
        {
            public WaveSummary Summary { get; private set; }

            public void ShowSummary(WaveSummary summary) => Summary = summary;
        }
    }
}