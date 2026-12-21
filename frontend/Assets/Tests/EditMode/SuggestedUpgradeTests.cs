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
    public class SuggestedUpgradeTests
    {
        private BuildingLevelRules rules;

        [SetUp]
        public void SetUp()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            rules = BuildingLevelRules.From(configs.Buildings);
        }

        private static UpgradeCandidate Candidate(string id, double seconds, int level = 1, double staffed = 0)
            => new UpgradeCandidate(id, id + "_need", level, seconds, staffed);

        // ---- which building S5 suggests (AC6) --------------------------------------------------

        [Test]
        public void Recommend_PicksTheNeedThatWasABottleneckTheLongest()
        {
            UpgradeRecommendation pick = UpgradeRecommender.Recommend(new[]
            {
                Candidate("reception", 4),
                Candidate("beachbar", 34),
                Candidate("restaurant", 12)
            }, rules);

            Assert.AreEqual("beachbar", pick.BuildingId);
            Assert.AreEqual(34, pick.BottleneckSecondsRounded);
        }

        [Test]
        public void Recommend_SkipsBuildingsAtTheTopLevel()
        {
            UpgradeRecommendation pick = UpgradeRecommender.Recommend(new[]
            {
                Candidate("beachbar", 50, level: 3),
                Candidate("restaurant", 12, level: 2)
            }, rules);

            Assert.AreEqual("restaurant", pick.BuildingId);
        }

        [Test]
        public void Recommend_WaveWithoutABottleneck_SuggestsNothing()
        {
            Assert.IsNull(UpgradeRecommender.Recommend(new[] { Candidate("reception", 0), Candidate("beachbar", 0.4) }, rules));
            Assert.IsNull(UpgradeRecommender.Recommend(new UpgradeCandidate[0], rules));
            Assert.IsNull(UpgradeRecommender.Recommend(new[] { Candidate("beachbar", 40, level: 3) }, rules));
        }

        [Test]
        public void Recommend_TieGoesToTheFirstInConfigOrder()
        {
            UpgradeRecommendation pick = UpgradeRecommender.Recommend(new[] { Candidate("reception", 10), Candidate("beachbar", 10) }, rules);

            Assert.AreEqual("reception", pick.BuildingId);
        }

        [Test]
        public void Reason_SaysWhetherTheSeatsOrTheStaffWereShort()
        {
            Assert.AreEqual(UpgradeReason.SeatsFull,
                UpgradeRecommender.Recommend(new[] { Candidate("beachbar", 30, staffed: 20) }, rules).Reason);
            Assert.AreEqual(UpgradeReason.MostlyUnstaffed,
                UpgradeRecommender.Recommend(new[] { Candidate("beachbar", 30, staffed: 5) }, rules).Reason);
        }

        // ---- the UPGRADE step (hook for S5 and S9) ---------------------------------------------

        private class FakeScreen : IUpgradeStepScreen
        {
            private readonly List<string> log;
            private readonly string name;

            public FakeScreen(string name, int order, bool hasSomething, List<string> log)
            {
                this.name = name;
                Order = order;
                HasSomething = hasSomething;
                this.log = log;
            }

            public int Order { get; }
            public bool HasSomething { get; set; }
            public Action Closed { get; private set; }

            public bool TryOpen(Action closed)
            {
                if (!HasSomething) return false;
                log.Add(name);
                Closed = closed;
                return true;
            }
        }

        [Test]
        public void UpgradeStep_OpensScreensOneAtATimeInOrder_ThenFinishes()
        {
            var log = new List<string>();
            var step = new UpgradeStep();
            var s9 = new FakeScreen("S9", 200, true, log);
            var s5 = new FakeScreen("S5", SuggestedOrder, true, log);
            step.Add(s9);
            step.Add(s5);
            bool done = false;

            step.Run(() => done = true);
            CollectionAssert.AreEqual(new[] { "S5" }, log);
            Assert.IsFalse(done);

            s5.Closed();
            CollectionAssert.AreEqual(new[] { "S5", "S9" }, log);
            Assert.IsFalse(done);

            s9.Closed();
            Assert.IsTrue(done);
            Assert.IsFalse(step.IsRunning);
        }

        [Test]
        public void UpgradeStep_ScreensWithNothingToShowAreSkipped()
        {
            var log = new List<string>();
            var step = new UpgradeStep();
            step.Add(new FakeScreen("S5", SuggestedOrder, false, log));
            bool done = false;

            step.Run(() => done = true);

            Assert.IsTrue(done);
            CollectionAssert.IsEmpty(log);
        }

        [Test]
        public void UpgradeStep_ClosingTwiceDoesNotSkipTheNextScreen()
        {
            var log = new List<string>();
            var step = new UpgradeStep();
            var s5 = new FakeScreen("S5", SuggestedOrder, true, log);
            var s9 = new FakeScreen("S9", 200, true, log);
            step.Add(s5);
            step.Add(s9);
            bool done = false;

            step.Run(() => done = true);
            s5.Closed();
            s5.Closed();

            Assert.IsFalse(done);
            CollectionAssert.AreEqual(new[] { "S5", "S9" }, log);
        }

        [Test]
        public void Claim_WithAnUpgradeScreen_WaitsInUpgradeUntilItCloses()
        {
            var machine = new GameStateMachine();
            var view = new ClaimView();
            var step = new UpgradeStep();
            var s5 = new FakeScreen("S5", SuggestedOrder, true, new List<string>());
            step.Add(s5);
            var presenter = new WaveCompletePresenter(machine, machine, () => new FakeWaveResult { Rating = 4, Satisfaction = 0.8f },
                _ => 100, _ => { }, view, step);

            foreach (GameState next in new[] { GameState.WaveIncoming, GameState.WaveActive, GameState.WaveResolving, GameState.WaveComplete })
                machine.TryTransitionTo(next);
            view.Click();

            Assert.AreEqual(GameState.Upgrade, machine.Current);

            s5.Closed();

            Assert.AreEqual(GameState.AwaitingWave, machine.Current);
            presenter.Dispose();
        }

        private const int SuggestedOrder = 100;

        private class ClaimView : IWaveCompleteView
        {
            public event Action Claimed;
            public void Show(int stars, bool perfect, int satisfactionPercent, int coins) { }
            public void Hide() { }
            public void Click() => Claimed?.Invoke();
        }
    }
}
