using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class NeedToastsTests
    {
        private FakeNeedStates states;
        private List<string> shown;
        private NeedToasts toasts;

        [SetUp]
        public void SetUp()
        {
            states = new FakeNeedStates();
            shown = new List<string>();
            toasts = new NeedToasts(states, shown.Add);
        }

        [TearDown]
        public void TearDown()
        {
            toasts.Dispose();
        }

        [Test]
        public void Bottleneck_ShowsQueueGrowing()
        {
            states.Raise("food", NeedState.Ok, NeedState.Bottleneck);

            Assert.AreEqual(1, shown.Count);
            StringAssert.Contains("Food", shown[0]);
            StringAssert.Contains("queue growing", shown[0]);
        }

        [Test]
        public void Recovering_ShowsCatchingUp()
        {
            states.Raise("food", NeedState.Bottleneck, NeedState.Recovering);

            Assert.AreEqual(1, shown.Count);
            StringAssert.Contains("catching up", shown[0]);
        }

        [Test]
        public void OtherStates_ShowNothing()
        {
            states.Raise("food", NeedState.Locked, NeedState.Ok);
            states.Raise("food", NeedState.Ok, NeedState.Satisfied);
            states.Raise("food", NeedState.Recovering, NeedState.Ok);

            Assert.AreEqual(0, shown.Count);
        }

        [Test]
        public void Dispose_StopsTheToasts()
        {
            toasts.Dispose();

            states.Raise("food", NeedState.Ok, NeedState.Bottleneck);

            Assert.AreEqual(0, shown.Count);
        }

        private class FakeNeedStates : INeedStates
        {
            public event Action<string, NeedState, NeedState> Changed;

            public NeedState? StateOf(string needId) => null;

            public void Raise(string needId, NeedState from, NeedState to) => Changed?.Invoke(needId, from, to);
        }
    }
}