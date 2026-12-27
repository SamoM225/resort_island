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
    public class WaveGuestsTests
    {
        private GameStateMachine machine;
        private WaveArrivalsPresenter arrivals;
        private WaveBuildings buildings;
        private FakeSpawner spawner;
        private WaveGuests guests;

        [SetUp]
        public void SetUp()
        {
            machine = new GameStateMachine();
            arrivals = new WaveArrivalsPresenter(machine, new FakePlanner(), 4.0);
            buildings = new WaveBuildings(new[]
            {
                new BuildingService("drinks", 1, new ServiceRules(2.0, 1.0, 1.0)),
                new BuildingService("food", 1, new ServiceRules(2.0, 1.0, 1.0))
            });
            spawner = new FakeSpawner();
            guests = new WaveGuests(arrivals, buildings, spawner);
            machine.TryStartWave();
            machine.TryTransitionTo(GameState.WaveActive);
        }

        [TearDown]
        public void TearDown()
        {
            guests.Dispose();
            arrivals.Dispose();
        }

        [Test]
        public void EachReleasedUnitSpawnsOneGuestWithItsExactNeedAndIdentity()
        {
            arrivals.Tick(4.0);

            Assert.AreEqual(4, spawner.Spawned.Count);
            CollectionAssert.AreEquivalent(new[] { "drinks", "drinks", "drinks", "food" },
                spawner.Spawned.ConvertAll(guest => guest.Unit.NeedId));
            CollectionAssert.AreEqual(new[] { "1:0", "1:1", "1:2", "1:3" },
                spawner.Spawned.ConvertAll(guest => guest.Unit.Id));
            Assert.IsTrue(spawner.Spawned.TrueForAll(guest => guest.Ticket.NeedId == guest.Unit.NeedId));
            Assert.AreEqual(3, buildings.Queues.Single(queue => queue.NeedId == "drinks").Seated
                + buildings.Queues.Single(queue => queue.NeedId == "drinks").Waiting);
            Assert.AreEqual(1, buildings.Queues.Single(queue => queue.NeedId == "food").Seated
                + buildings.Queues.Single(queue => queue.NeedId == "food").Waiting);

            List<ServiceTicket> drinks = spawner.Spawned.FindAll(guest => guest.Unit.NeedId == "drinks")
                .ConvertAll(guest => guest.Ticket);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, drinks.ConvertAll(ticket => ticket.Spot));
            Assert.AreEqual(0, drinks[1].QueuePosition);
            Assert.AreEqual(1, drinks[2].QueuePosition);
        }

        [Test]
        public void AllPlannedUnitsDisembarkTogetherWhenTheWaveStarts()
        {
            Assert.AreEqual(1, spawner.Disembarked.Count);
            CollectionAssert.AreEqual(new[] { "1:0", "1:1", "1:2", "1:3" },
                spawner.Disembarked[0].Select(unit => unit.Id).ToList());
            CollectionAssert.AreEquivalent(new[] { "drinks", "drinks", "drinks", "food" },
                spawner.Disembarked[0].Select(unit => unit.NeedId).ToList());
            Assert.IsEmpty(spawner.Spawned);
            Assert.IsTrue(buildings.Queues.All(queue => queue.IsClear));
        }

        [Test]
        public void GuestsJoinTheirQueueOnlyWhenTheirUnitIsReleased()
        {
            arrivals.Tick(1.5);

            Assert.AreEqual(1, spawner.Spawned.Count);
            Assert.AreEqual(1, buildings.Queues.Sum(queue => queue.Seated + queue.Waiting));

            arrivals.Tick(2.5);

            Assert.AreEqual(4, spawner.Spawned.Count);
            Assert.AreEqual(1, spawner.Disembarked.Count);
        }

        [Test]
        public void UnitOfAnUnservedNeedSendsItsGuestAwayWithoutATicket()
        {
            var source = new FakeArrivalSource();
            var model = new WaveBuildings(new[]
            {
                new BuildingService("food", 1, new ServiceRules(2.0, 1.0, 1.0))
            });
            var guestSpawner = new FakeSpawner();
            using (new WaveGuests(source, model, guestSpawner))
            {
                var pool = new WaveArrivalUnit(2, 0, "pool");
                source.Schedule(pool);
                source.Raise(pool);

                CollectionAssert.AreEqual(new[] { pool }, guestSpawner.Dismissed);
                Assert.IsEmpty(guestSpawner.Spawned);
                Assert.IsTrue(model.Queues.All(queue => queue.IsClear));
            }
        }

        [Test]
        public void EmptyScheduleDisembarksNobody()
        {
            var source = new FakeArrivalSource();
            var guestSpawner = new FakeSpawner();
            using (new WaveGuests(source, buildings, guestSpawner))
            {
                source.Schedule();

                Assert.IsEmpty(guestSpawner.Disembarked);
            }
        }

        [Test]
        public void QueueTicketsAdvanceSequentiallyAndRetainTheCompletedSeat()
        {
            arrivals.Tick(4.0);
            List<ServiceTicket> drinks = spawner.Spawned.FindAll(guest => guest.Unit.NeedId == "drinks")
                .ConvertAll(guest => guest.Ticket);

            buildings.Tick(2.0);

            Assert.AreEqual(TicketState.Served, drinks[0].State);
            Assert.AreEqual(0, drinks[0].CompletedSpot);
            Assert.AreEqual(TicketState.Seated, drinks[1].State);
            Assert.AreEqual(0, drinks[1].Spot);
            Assert.AreEqual(TicketState.Waiting, drinks[2].State);
            Assert.AreEqual(1, drinks[2].Spot);
            Assert.AreEqual(0, drinks[2].QueuePosition);

            buildings.Tick(4.0);
            Assert.AreEqual(TicketState.Served, drinks[1].State);
            Assert.AreEqual(TicketState.Served, drinks[2].State);
        }

        [Test]
        public void DuplicateUnitDeliveryIsIgnoredButAnotherSameNeedUnitIsHandled()
        {
            var source = new FakeArrivalSource();
            var model = new WaveBuildings(new[]
            {
                new BuildingService("food", 1, new ServiceRules(2.0, 1.0, 1.0))
            });
            var guestSpawner = new FakeSpawner();
            using (var waveGuests = new WaveGuests(source, model, guestSpawner))
            {
                source.Raise(new WaveArrivalUnit(3, 0, "food"));
                source.Raise(new WaveArrivalUnit(3, 0, "food"));
                source.Raise(new WaveArrivalUnit(3, 1, "food"));

                Assert.AreEqual(2, guestSpawner.Spawned.Count);
                CollectionAssert.AreEqual(new[] { "3:0", "3:1" },
                    guestSpawner.Spawned.ConvertAll(guest => guest.Unit.Id));
                Assert.AreEqual(2, model.Queues.Single().Seated + model.Queues.Single().Waiting);
            }
        }

        [Test]
        public void FoodRelaxAndOceanViewUnitsReachTheirConfiguredQueues()
        {
            GameConfigs configs = GameConfigs.Parse(File.ReadAllText(
                Path.Combine(Application.dataPath, "Tests/EditMode/Fixtures/configs_response.json")));
            var source = new FakeArrivalSource();
            WaveBuildings model = WaveBuildings.From(configs);
            var guestSpawner = new FakeSpawner();
            using (var waveGuests = new WaveGuests(source, model, guestSpawner))
            {
                source.Raise(new WaveArrivalUnit(1, 0, "food"));
                source.Raise(new WaveArrivalUnit(1, 1, "relax"));
                source.Raise(new WaveArrivalUnit(1, 2, "ocean_view"));

                CollectionAssert.AreEqual(new[] { "food", "relax", "ocean_view" },
                    guestSpawner.Spawned.ConvertAll(guest => guest.Unit.NeedId));
                Assert.IsTrue(guestSpawner.Spawned.TrueForAll(guest => guest.Ticket.NeedId == guest.Unit.NeedId));
                Assert.AreEqual(1, model.Queues.Single(queue => queue.NeedId == "food").Seated);
                Assert.AreEqual(1, model.Queues.Single(queue => queue.NeedId == "relax").Seated);
                Assert.AreEqual(1, model.Queues.Single(queue => queue.NeedId == "ocean_view").Seated);
            }
        }

        [Test]
        public void AUnitForOneBuilding_QueuesThere_EvenWhenAnotherOneIsFree()
        {
            var source = new FakeArrivalSource();
            var bars = new WaveBuildings(new[]
            {
                new BuildingService("drinks", 1, new ServiceRules(2.0, 1.0, 1.0)),
                new BuildingService("drinks", 1, new ServiceRules(2.0, 1.0, 1.0))
            });
            var guestSpawner = new FakeSpawner();
            using (new WaveGuests(source, bars, guestSpawner))
            {
                source.Raise(new WaveArrivalUnit(2, 0, "drinks", 1));
                source.Raise(new WaveArrivalUnit(2, 1, "drinks", 1));

                Assert.IsTrue(guestSpawner.Spawned.TrueForAll(guest => guest.Ticket.BuildingIndex == 1));
                Assert.IsTrue(bars.ServiceFor("drinks", 0).IsClear);
                Assert.AreEqual(1, bars.ServiceFor("drinks", 1).Seated);
                Assert.AreEqual(1, bars.ServiceFor("drinks", 1).Waiting);
            }
        }

        [Test]
        public void AUnitForABuildingTheNeedDoesNotHave_GoesToTheBestOne()
        {
            var source = new FakeArrivalSource();
            var guestSpawner = new FakeSpawner();
            using (new WaveGuests(source, buildings, guestSpawner))
            {
                source.Raise(new WaveArrivalUnit(2, 0, "food", 3));

                Assert.AreEqual(1, guestSpawner.Spawned.Count);
                Assert.AreEqual(0, guestSpawner.Spawned[0].Ticket.BuildingIndex);
            }
        }

        [Test]
        public void Dispose_UnsubscribesFromArrivals()
        {
            guests.Dispose();
            arrivals.Tick(4.0);

            Assert.AreEqual(1, spawner.Disembarked.Count);
            Assert.IsEmpty(spawner.Spawned);
            Assert.IsTrue(buildings.Queues.All(queue => queue.IsClear));
        }

        private sealed class FakePlanner : IWavePlanner
        {
            public WavePlan Plan(int wave)
                => new WavePlan(wave, 4, new[] { new NeedDemand("drinks", 3), new NeedDemand("food", 1) });
        }

        private sealed class FakeSpawner : IGuestSpawner
        {
            public readonly List<(WaveArrivalUnit Unit, ServiceTicket Ticket)> Spawned =
                new List<(WaveArrivalUnit, ServiceTicket)>();
            public readonly List<IReadOnlyList<WaveArrivalUnit>> Disembarked = new List<IReadOnlyList<WaveArrivalUnit>>();
            public readonly List<WaveArrivalUnit> Dismissed = new List<WaveArrivalUnit>();

            public void Disembark(IReadOnlyList<WaveArrivalUnit> units) => Disembarked.Add(units);

            public void Assign(WaveArrivalUnit unit, ServiceTicket ticket)
                => Spawned.Add((unit, ticket));

            public void Dismiss(WaveArrivalUnit unit) => Dismissed.Add(unit);
        }

        private sealed class FakeArrivalSource : IWaveArrivalSource
        {
            public event Action<IReadOnlyList<WaveArrivalUnit>> WaveScheduled;
            public event Action<WaveArrivalUnit> UnitArrived;

            public void Schedule(params WaveArrivalUnit[] units) => WaveScheduled?.Invoke(units);

            public void Raise(WaveArrivalUnit unit) => UnitArrived?.Invoke(unit);
        }
    }
}
