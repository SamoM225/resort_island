using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Config;

namespace ResortIsland.Waves
{
    /// The service model of every building in the wave, grouped by the need they serve. A need can be served
    /// by more than one building (a second bar or pool from an island zone): a unit goes to the one where it
    /// waits least, so their seats add up.
    public class WaveBuildings
    {
        private const int StartLevel = 1;

        private readonly Dictionary<string, List<BuildingService>> byNeed = new Dictionary<string, List<BuildingService>>();
        private readonly Func<string, BuildingService> create;

        /// create: makes another building for a need (SetCount); null = the count cannot grow.
        public WaveBuildings(IEnumerable<BuildingService> buildings, Func<string, BuildingService> create = null)
        {
            if (buildings == null)
                throw new ArgumentNullException(nameof(buildings));

            this.create = create;
            foreach (BuildingService building in buildings)
                Add(building);
        }

        public event Action<string, double> UnitSeated;
        public event Action<string> UnitArrived;
        public event Action<string> UnitServed;

        public IEnumerable<IBuildingQueue> Queues => byNeed.Values.SelectMany(list => list);

        public int CountFor(string needId) => needId != null && byNeed.TryGetValue(needId, out var list) ? list.Count : 0;

        public ServiceTicket Arrive(string needId)
        {
            if (needId == null || !byNeed.TryGetValue(needId, out List<BuildingService> list) || list.Count == 0)
                throw new ArgumentException($"No building serves need \"{needId}\".", nameof(needId));

            // the shortest queue, then the most free seats; the first building on a tie
            int bestIndex = BestBuildingIndex(list);
            return ArriveAt(needId, list, bestIndex, null);
        }

        public ServiceTicket ArriveAt(string needId, int index)
        {
            if (needId == null || !byNeed.TryGetValue(needId, out List<BuildingService> list) || index < 0 || index >= list.Count)
                throw new ArgumentException($"Need \"{needId}\" has no building number {index}.", nameof(needId));

            return ArriveAt(needId, list, index, null);
        }

        /// Creates a unit tracked by a caller-provided identity and returns the owning service.
        public BuildingService Arrive(string needId, object identity)
        {
            if (needId == null || !byNeed.TryGetValue(needId, out List<BuildingService> list) || list.Count == 0)
                throw new ArgumentException($"No building serves need \"{needId}\".", nameof(needId));
            int bestIndex = BestBuildingIndex(list);
            ArriveAt(needId, list, bestIndex, identity);
            return list[bestIndex];
        }

        public BuildingService ArriveAt(BuildingService building, object identity)
        {
            if (building == null || !byNeed.TryGetValue(building.NeedId, out List<BuildingService> list))
                throw new ArgumentException("The service does not belong to these wave buildings.", nameof(building));

            int index = list.FindIndex(candidate => ReferenceEquals(candidate, building));
            if (index < 0)
                throw new ArgumentException("The service does not belong to these wave buildings.", nameof(building));
            ArriveAt(building.NeedId, list, index, identity);
            return building;
        }

        public int WaitingFor(string needId)
            => needId != null && byNeed.TryGetValue(needId, out List<BuildingService> list) ? list.Sum(building => building.Waiting) : 0;

        public bool Serves(string needId) => CountFor(needId) > 0;

        public BuildingService ServiceFor(string needId, int index = 0) => Building(needId, index);

        /// Which building of its need the service is (the n-th of ServiceFor), or -1 when it is not one of these.
        public int IndexOf(BuildingService building)
            => building != null && byNeed.TryGetValue(building.NeedId, out List<BuildingService> list)
                ? list.FindIndex(candidate => ReferenceEquals(candidate, building))
                : -1;

        /// Seats of the index-th building that serves the need.
        public int SeatsOf(string needId, int index = 0) => Building(needId, index).Seats;

        public bool IsStaffed(string needId, int index = 0) => Building(needId, index).Staffed;

        /// Copies one placed building into the model: its seats (level; 0 = keep them) and whether a Worker
        /// stands there. Takes effect at once, also for guests already being served. A building the model does
        /// not have yet (bought after the wave model was synced, SetCount) is ignored until the next wave.
        public void SetBuildingState(string needId, int index, int seats, bool staffed)
        {
            if (needId == null || index < 0 || !byNeed.TryGetValue(needId, out List<BuildingService> list) || index >= list.Count)
                return;

            BuildingService building = list[index];
            if (seats > 0 && seats != building.Seats)
                building.SetSeats(seats);
            building.Staffed = staffed;
        }

        private BuildingService Building(string needId, int index)
        {
            if (needId == null || !byNeed.TryGetValue(needId, out List<BuildingService> list) || index < 0 || index >= list.Count)
                throw new ArgumentException($"Need \"{needId}\" has no building number {index}.", nameof(needId));

            return list[index];
        }

        private int BestBuildingIndex(List<BuildingService> list)
        {
            int best = 0;
            for (int index = 1; index < list.Count; index++)
                if (list[index].Waiting < list[best].Waiting ||
                    (list[index].Waiting == list[best].Waiting &&
                     list[index].Seats - list[index].Seated > list[best].Seats - list[best].Seated))
                    best = index;
            return best;
        }

        private ServiceTicket ArriveAt(string needId, List<BuildingService> list, int index, object identity)
        {
            ServiceTicket ticket = list[index].Arrive(identity);
            ticket.BuildingIndex = index;
            UnitArrived?.Invoke(needId);
            return ticket;
        }

        /// Empties every queue and seat (the player ended the wave early).
        public void ClearQueues()
        {
            foreach (List<BuildingService> list in byNeed.Values)
                foreach (BuildingService building in list)
                    building.Clear();
        }

        public void Tick(double seconds)
        {
            foreach (List<BuildingService> list in byNeed.Values)
                foreach (BuildingService building in list)
                    building.Tick(seconds);
        }

        /// Makes as many buildings serve the need as the resort has (between waves, when every queue is clear).
        /// A need keeps at least one building. Busy buildings are never removed.
        public void SetCount(string needId, int count)
        {
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("A building serves one need.", nameof(needId));

            count = Math.Max(1, count);
            if (!byNeed.TryGetValue(needId, out List<BuildingService> list))
                list = new List<BuildingService>();

            while (list.Count < count)
            {
                if (create == null)
                    throw new InvalidOperationException("These wave buildings cannot add a building.");
                Add(create(needId));
                list = byNeed[needId];
            }
            for (int i = list.Count - 1; i >= 0 && list.Count > count; i--)
                if (list[i].IsClear) list.RemoveAt(i);
        }

        private void Add(BuildingService building)
        {
            if (!byNeed.TryGetValue(building.NeedId, out List<BuildingService> list))
                byNeed[building.NeedId] = list = new List<BuildingService>();
            list.Add(building);
            building.UnitSeated += wait => UnitSeated?.Invoke(building.NeedId, wait);
            building.UnitServed += () => UnitServed?.Invoke(building.NeedId);
        }

        public static WaveBuildings From(GameConfigs configs)
        {
            if (configs == null)
                throw new ArgumentNullException(nameof(configs));

            int seats = BuildingSeats.For(configs.Buildings, StartLevel);
            ServiceRules rules = ServiceRules.From(configs.WaveSystem);
            BuildingService Create(string needId) => new BuildingService(needId, seats, rules);
            return new WaveBuildings(configs.Buildings.Buildings.Select(building => building.Need).Distinct().Select(Create), Create);
        }
    }
}
