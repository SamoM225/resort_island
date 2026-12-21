using System;
using NUnit.Framework;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveNeedsProgressTests
    {
        private const string Drinks = "drinks";
        private const string Rooms = "rooms";

        private GameStateMachine machine;
        private WaveBuildings buildings;
        private WaveNeedsProgress progress;
        private int changes;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            buildings = new WaveBuildings(new[] { Building(Drinks), Building(Drinks), Building(Rooms) });
            progress = new WaveNeedsProgress(machine, buildings);
            changes = 0;
            progress.Changed += () => changes++;
        }

        [TearDown]
        public void TearDown()
        {
            progress.Dispose();
        }

        private static BuildingService Building(string needId) => new BuildingService(needId, 1, new ServiceRules(12, 1, 0.33)) { Staffed = true };

        private void Arrive(string needId, int units)
        {
            for (int unit = 0; unit < units; unit++)
                buildings.Arrive(needId);
        }

        [Test]
        public void BeforeAnyGuest_EverythingIsZero()
        {
            Assert.AreEqual(0, progress.Served(Drinks));
            Assert.AreEqual(0, progress.Queue(Drinks));
            Assert.AreEqual(0, progress.Queue("unknown"));
        }

        [Test]
        public void Queue_AddsUpTheWaitingGuestsOfEveryBuildingOfTheNeed()
        {
            Arrive(Drinks, 7);
            Arrive(Rooms, 2);

            Assert.AreEqual(5, progress.Queue(Drinks), "2 seated at two bars, 5 waiting");
            Assert.AreEqual(1, progress.Queue(Rooms));
        }

        [Test]
        public void Served_CountsTheGuestsWhoseServiceEnded()
        {
            Arrive(Drinks, 3);

            buildings.Tick(12.0);

            Assert.AreEqual(2, progress.Served(Drinks));
            Assert.AreEqual(0, progress.Served(Rooms));
            Assert.AreEqual(0, progress.Queue(Drinks), "the third guest got a free seat");
        }

        [Test]
        public void ArrivalSeatingAndService_AllRefreshThePanel()
        {
            Arrive(Drinks, 1);
            Assert.AreEqual(2, changes, "arrived and seated");

            buildings.Tick(12.0);

            Assert.AreEqual(3, changes);
        }

        [Test]
        public void NextWave_StartsCountingFromZero()
        {
            Arrive(Drinks, 1);
            buildings.Tick(12.0);

            machine.TryStartWave();

            Assert.AreEqual(0, progress.Served(Drinks));
        }

        [Test]
        public void Dispose_StopsCounting()
        {
            progress.Dispose();

            Arrive(Drinks, 1);
            buildings.Tick(12.0);

            Assert.AreEqual(0, progress.Served(Drinks));
            Assert.AreEqual(0, changes);
        }

        [Test]
        public void MissingDependencies_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => new WaveNeedsProgress(null, buildings));
            Assert.Throws<ArgumentNullException>(() => new WaveNeedsProgress(machine, null));
        }
    }
}
