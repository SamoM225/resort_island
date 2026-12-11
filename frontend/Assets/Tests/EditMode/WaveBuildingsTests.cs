using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ResortIsland.Config;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    public class WaveBuildingsTests
    {
        private GameConfigs configs;
        private List<(string NeedId, double Wait)> seated;

        [SetUp]
        public void SetUp()
        {
            configs = GameConfigs.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            seated = new List<(string, double)>();
        }

        private WaveBuildings Watch(WaveBuildings buildings)
        {
            buildings.UnitSeated += (needId, wait) => seated.Add((needId, wait));
            return buildings;
        }

        private static BuildingService OneSeat(string needId) => new BuildingService(needId, 1, new ServiceRules(12, 1, 0.33)) { Staffed = true };

        [Test]
        public void Configs_GiveOneBuildingPerNeed()
        {
            WaveBuildings buildings = WaveBuildings.From(configs);

            CollectionAssert.AreEquivalent(new[] { "rooms", "food", "drinks", "relax", "ocean_view" }, buildings.Queues.Select(queue => queue.NeedId));
            Assert.IsTrue(buildings.Queues.All(queue => queue.Seats == 3));
        }

        [Test]
        public void Unit_GoesToTheBuildingOfItsNeed()
        {
            WaveBuildings buildings = WaveBuildings.From(configs);

            buildings.Arrive("drinks");

            Assert.AreEqual(1, buildings.Queues.Single(queue => queue.NeedId == "drinks").Seated);
            Assert.AreEqual(0, buildings.Queues.Where(queue => queue.NeedId != "drinks").Sum(queue => queue.Seated));
        }

        [Test]
        public void GuestArrival_ReturnsTheBuildingServiceThatTracksItsProgress()
        {
            BuildingService first = OneSeat("drinks");
            BuildingService second = OneSeat("drinks");
            WaveBuildings buildings = new WaveBuildings(new[] { first, second });
            object guest = new object();

            BuildingService assigned = buildings.Arrive("drinks", guest);
            buildings.Tick(6.0);

            Assert.AreSame(first, assigned);
            Assert.IsTrue(first.TryGetProgress(guest, out double progress));
            Assert.AreEqual(0.5, progress, 1e-6);
            Assert.IsFalse(second.TryGetProgress(guest, out _));
        }

        [Test]
        public void ArrivalAtBuilding_PublishesExistingNeedQueueEvents()
        {
            BuildingService first = OneSeat("drinks");
            BuildingService second = OneSeat("drinks");
            WaveBuildings buildings = new WaveBuildings(new[] { first, second });
            int arrived = 0;
            buildings.UnitArrived += needId => { if (needId == "drinks") arrived++; };
            object guest = new object();

            buildings.ArriveAt(second, guest);

            Assert.AreEqual(1, arrived);
            Assert.IsTrue(second.TryGetProgress(guest, out _));
            Assert.IsFalse(first.TryGetProgress(guest, out _));
        }

        [Test]
        public void QueueVisualState_UsesPerBuildingCapacityAndWaiterCount()
        {
            BuildingQueueVisualState state = new BuildingQueueVisualState(seated: 2, capacity: 5, waiting: 3);

            Assert.AreEqual("2/5", state.SeatsLabel);
            Assert.AreEqual("Queue 3", state.QueueLabel);
            Assert.AreEqual("3/3", new BuildingQueueVisualState(4, 3, 0).SeatsLabel);
            Assert.AreEqual("0/0", new BuildingQueueVisualState(-1, 0, -2).SeatsLabel);
            Assert.IsFalse(GuestServiceVisualState.ShowWaitingBubble(10.0, actuallyWaiting: true));
            Assert.IsTrue(GuestServiceVisualState.ShowWaitingBubble(10.01, actuallyWaiting: true));
            Assert.IsFalse(GuestServiceVisualState.ShowWaitingBubble(10.01, actuallyWaiting: false));
            Assert.IsTrue(GuestServiceVisualState.ShowProgressRing(receivingService: true, hasProgress: true));
            Assert.IsFalse(GuestServiceVisualState.ShowProgressRing(receivingService: false, hasProgress: true));
            Assert.AreEqual(0.65f, GuestServiceVisualState.ProgressFill(0.65), 1e-6f);
            Assert.AreEqual(1f, GuestServiceVisualState.ProgressFill(1.5), 1e-6f);
        }

        [Test]
        public void SeatedUnit_TellsItsNeedAndWait()
        {
            WaveBuildings buildings = Watch(new WaveBuildings(new[] { OneSeat("drinks") }));

            buildings.Arrive("drinks");
            buildings.Arrive("drinks");
            buildings.Tick(12.0);

            Assert.AreEqual(2, seated.Count);
            Assert.AreEqual(("drinks", 0.0), seated[0]);
            Assert.AreEqual("drinks", seated[1].NeedId);
            Assert.AreEqual(12.0, seated[1].Wait, 1e-6);
        }

        [Test]
        public void Tick_MovesEveryBuilding()
        {
            WaveBuildings buildings = new WaveBuildings(new[] { OneSeat("drinks"), OneSeat("food") });
            buildings.Arrive("drinks");
            buildings.Arrive("food");

            buildings.Tick(12.0);

            Assert.IsTrue(buildings.Queues.All(queue => queue.IsClear));
        }

        [Test]
        public void NeedWithoutBuilding_CannotArrive()
        {
            WaveBuildings buildings = new WaveBuildings(new[] { OneSeat("drinks") });

            Assert.Throws<ArgumentException>(() => buildings.Arrive("food"));
        }

        [Test]
        public void SecondBuildingOfANeed_TakesTheUnitsTheFirstHasNoSeatFor()
        {
            WaveBuildings buildings = new WaveBuildings(new[] { OneSeat("drinks"), OneSeat("drinks") });

            ServiceTicket first = buildings.Arrive("drinks");
            ServiceTicket second = buildings.Arrive("drinks");

            Assert.IsTrue(buildings.Queues.All(queue => queue.Seated == 1 && queue.Waiting == 0),
                "Two one-seat bars should seat two guests at once.");
            Assert.AreEqual(0, first.BuildingIndex);
            Assert.AreEqual(1, second.BuildingIndex);
        }

        [Test]
        public void SetCount_AddsTheBuildingsAZoneBrings()
        {
            WaveBuildings buildings = WaveBuildings.From(configs);

            buildings.SetCount("drinks", 2);

            Assert.AreEqual(2, buildings.CountFor("drinks"));
            Assert.AreEqual(6, buildings.Queues.Where(queue => queue.NeedId == "drinks").Sum(queue => queue.Seats));
            for (int i = 0; i < 6; i++) buildings.Arrive("drinks");
            Assert.AreEqual(0, buildings.Queues.Sum(queue => queue.Waiting), "Six guests fit on the seats of two bars.");
        }

        [Test]
        public void SetCount_KeepsOneBuilding_AndCannotGrowWithoutAFactory()
        {
            WaveBuildings fromConfigs = WaveBuildings.From(configs);
            fromConfigs.SetCount("drinks", 0);
            Assert.AreEqual(1, fromConfigs.CountFor("drinks"));

            WaveBuildings fixedSet = new WaveBuildings(new[] { OneSeat("drinks") });
            Assert.Throws<InvalidOperationException>(() => fixedSet.SetCount("drinks", 2));
        }

        [Test]
        public void SetBuildingState_StaffsOnlyThatBuilding()
        {
            BuildingService bar = OneSeat("drinks");
            BuildingService restaurant = OneSeat("food");
            WaveBuildings buildings = new WaveBuildings(new[] { bar, restaurant });

            buildings.SetBuildingState("drinks", 0, 0, staffed: false);
            buildings.SetBuildingState("food", 0, 0, staffed: true);

            Assert.IsFalse(bar.Staffed);
            Assert.IsTrue(restaurant.Staffed);
        }

        [Test]
        public void SetBuildingState_SecondBarIsStaffedOnItsOwn()
        {
            BuildingService firstBar = OneSeat("drinks");
            BuildingService secondBar = OneSeat("drinks");
            WaveBuildings buildings = new WaveBuildings(new[] { firstBar, secondBar });

            buildings.SetBuildingState("drinks", 0, 0, staffed: true);
            buildings.SetBuildingState("drinks", 1, 0, staffed: false);

            Assert.IsTrue(buildings.IsStaffed("drinks", 0));
            Assert.IsFalse(buildings.IsStaffed("drinks", 1), "A Worker at one bar must not speed up the other bar.");
        }

        [Test]
        public void SetBuildingState_EmptyBuildingServesSlower()
        {
            BuildingService bar = OneSeat("drinks");
            BuildingService restaurant = OneSeat("food");
            WaveBuildings buildings = new WaveBuildings(new[] { bar, restaurant });
            buildings.SetBuildingState("drinks", 0, 0, staffed: false);
            buildings.SetBuildingState("food", 0, 0, staffed: true);
            buildings.Arrive("drinks");
            buildings.Arrive("food");

            buildings.Tick(12.0);

            Assert.IsTrue(restaurant.IsClear, "The staffed building serves a guest in service_time.");
            Assert.AreEqual(1, bar.Seated, "The empty building is still serving at utilization_empty.");
        }

        [Test]
        public void SetBuildingState_WorkerMoveSpeedsUpSeatedGuestAtOnce()
        {
            BuildingService bar = OneSeat("drinks");
            WaveBuildings buildings = new WaveBuildings(new[] { bar });
            buildings.SetBuildingState("drinks", 0, 0, staffed: false);
            buildings.Arrive("drinks");
            buildings.Tick(6.0);

            buildings.SetBuildingState("drinks", 0, 0, staffed: true);
            buildings.Tick(10.5);

            Assert.IsTrue(bar.IsClear, "After the move the seated guest finishes at full speed, not at utilization_empty.");
        }

        [Test]
        public void SetBuildingState_GivesThatBuildingItsLevelSeats()
        {
            WaveBuildings buildings = WaveBuildings.From(configs);
            buildings.SetCount("drinks", 2);

            buildings.SetBuildingState("drinks", 1, 7, staffed: true);

            Assert.AreEqual(3, buildings.SeatsOf("drinks", 0));
            Assert.AreEqual(7, buildings.SeatsOf("drinks", 1));
            Assert.AreEqual(3, buildings.SeatsOf("food"));
        }

        [Test]
        public void SetBuildingState_IgnoresABuildingTheModelHasNotYet()
        {
            WaveBuildings buildings = new WaveBuildings(new[] { OneSeat("drinks") });

            Assert.DoesNotThrow(() => buildings.SetBuildingState("drinks", 1, 5, staffed: true));
            Assert.DoesNotThrow(() => buildings.SetBuildingState("spa", 0, 5, staffed: true));
            Assert.AreEqual(1, buildings.CountFor("drinks"));
        }
    }
}
