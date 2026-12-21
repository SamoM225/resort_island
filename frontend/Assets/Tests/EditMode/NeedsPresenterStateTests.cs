using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedsPresenterStateTests
    {
        private GameStateMachine machine;
        private FakeStates states;
        private FakeView view;
        private NeedsPresenter presenter;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            states = new FakeStates();
            view = new FakeView();
            presenter = new NeedsPresenter(machine, new FakePlanner(), new NoNeedsProgress(), view, states);
        }

        [TearDown]
        public void TearDown()
        {
            presenter.Dispose();
        }

        [Test]
        public void BetweenTheWaves_TheStatesAreNotShown()
        {
            states.Set("food", NeedState.Bottleneck);

            Assert.IsNull(view.Rows[1].State);
        }

        [Test]
        public void InTheWave_TheRowsCarryTheStates()
        {
            StartWave();

            states.Set("food", NeedState.Bottleneck);

            Assert.AreEqual(NeedState.Bottleneck, view.Rows[1].State);
            Assert.IsNull(view.Rows[0].State);
        }

        [Test]
        public void ALockedNeed_IsNotShown()
        {
            StartWave();

            states.Set("rooms", NeedState.Locked);

            Assert.AreEqual(1, view.Rows.Count);
            Assert.AreEqual("Food", view.Rows[0].Name);
        }

        [Test]
        public void AStateChange_RefreshesTheRows()
        {
            StartWave();
            view.Rows = null;

            states.Set("food", NeedState.Recovering);

            Assert.IsNotNull(view.Rows);
        }

        [Test]
        public void WithoutAStateSource_TheRowsHaveNoState()
        {
            presenter.Dispose();
            presenter = new NeedsPresenter(machine, new FakePlanner(), new NoNeedsProgress(), view);

            StartWave();

            Assert.IsNull(view.Rows[0].State);
            Assert.IsNull(view.Rows[1].State);
        }

        [Test]
        public void Dispose_StopsReactingToTheStates()
        {
            StartWave();
            presenter.Dispose();
            view.Rows = null;

            states.Set("food", NeedState.Bottleneck);

            Assert.IsNull(view.Rows);
        }

        private void StartWave()
        {
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }

        private class FakePlanner : IWavePlanner
        {
            private readonly WavePlan plan = new WavePlan(1, 14, new List<NeedDemand> { new NeedDemand("rooms", 8), new NeedDemand("food", 6) });

            public WavePlan Plan(int wave) => plan;
        }

        private class FakeStates : INeedStates
        {
            private readonly Dictionary<string, NeedState> map = new Dictionary<string, NeedState>();

            public event Action<string, NeedState, NeedState> Changed;

            public NeedState? StateOf(string needId) => map.TryGetValue(needId, out NeedState found) ? found : (NeedState?)null;

            public void Set(string needId, NeedState to)
            {
                NeedState from = map.TryGetValue(needId, out NeedState found) ? found : NeedState.Ok;
                map[needId] = to;
                Changed?.Invoke(needId, from, to);
            }
        }

        private class FakeView : INeedsView
        {
            public IReadOnlyList<NeedRowState> Rows { get; set; }

            public void Show(IReadOnlyList<NeedRowState> needs) => Rows = needs;
        }
    }
}