using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WorkerMoveToastTests
    {
        private FakeMoves moves;
        private List<string> shown;
        private WorkerMoveToast toast;

        [SetUp]
        public void SetUp()
        {
            moves = new FakeMoves();
            shown = new List<string>();
            toast = new WorkerMoveToast(moves, shown.Add);
        }

        [TearDown]
        public void TearDown()
        {
            toast.Dispose();
        }

        [Test]
        public void MovingAWorker_ShowsTheHelpToast()
        {
            moves.Raise("food");

            Assert.AreEqual(1, shown.Count);
            Assert.AreEqual("Oh, someone's here to help!", shown[0]);
        }

        [Test]
        public void MovingAWorkerToABuildingWithoutANeed_ShowsTheToastToo()
        {
            moves.Raise(null);

            Assert.AreEqual(1, shown.Count);
        }

        [Test]
        public void Dispose_StopsTheToast()
        {
            toast.Dispose();

            moves.Raise("food");

            Assert.AreEqual(0, shown.Count);
        }

        private class FakeMoves : IWorkerMoves
        {
            public event Action<string> Moved;

            public void Raise(string needId) => Moved?.Invoke(needId);
        }
    }
}