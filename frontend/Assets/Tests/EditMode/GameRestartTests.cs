using System;
using System.Collections.Generic;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class GameRestartTests
    {
        private List<string> calls;
        private GameRestart restart;

        [SetUp]
        public void SetUp()
        {
            calls = new List<string>();
            restart = new GameRestart(
                () => calls.Add("waves"),
                () => calls.Add("economy"),
                () => calls.Add("resort"),
                () => calls.Add("save"),
                () => calls.Add("reload"));
        }

        [Test]
        public void TheStepsRunInOrder_WaveProgressFirstAndTheSceneReloadLast()
        {
            restart.Run();

            CollectionAssert.AreEqual(new[] { "waves", "economy", "resort", "save", "reload" }, calls);
        }

        [Test]
        public void ASecondRun_DoesNothing()
        {
            restart.Run();
            restart.Run();

            Assert.AreEqual(5, calls.Count);
        }

        [Test]
        public void MissingSteps_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new GameRestart(null, () => { }, () => { }, () => { }, () => { }));
            Assert.Throws<ArgumentNullException>(() => new GameRestart(() => { }, null, () => { }, () => { }, () => { }));
            Assert.Throws<ArgumentNullException>(() => new GameRestart(() => { }, () => { }, null, () => { }, () => { }));
            Assert.Throws<ArgumentNullException>(() => new GameRestart(() => { }, () => { }, () => { }, null, () => { }));
            Assert.Throws<ArgumentNullException>(() => new GameRestart(() => { }, () => { }, () => { }, () => { }, null));
        }
    }
}