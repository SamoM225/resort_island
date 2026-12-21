using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public class NeedStates : INeedQueueTimes, IDisposable
    {
        private class Need
        {
            public NeedStateMachine Machine;
            public double BottleneckSeconds;
            public double StaffedBottleneckSeconds;
            public double QueueSeconds;
            public double StaffedQueueSeconds;
        }

        private readonly IGameState state;
        private readonly WaveBuildings buildings;
        private readonly Func<bool> arrivalsClosed;
        private readonly Func<IEnumerable<string>> allNeeds;
        private readonly Func<string, bool> isUnlocked;
        private readonly int threshold;
        private readonly double hysteresis;
        private readonly Dictionary<string, Need> needs = new Dictionary<string, Need>();

        public NeedStates(IGameState state, WaveBuildings buildings, Func<bool> arrivalsClosed,
            Func<IEnumerable<string>> allNeeds, Func<string, bool> isUnlocked, int threshold, double hysteresisSeconds)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.arrivalsClosed = arrivalsClosed ?? throw new ArgumentNullException(nameof(arrivalsClosed));
            this.allNeeds = allNeeds ?? throw new ArgumentNullException(nameof(allNeeds));
            this.isUnlocked = isUnlocked ?? throw new ArgumentNullException(nameof(isUnlocked));
            if (threshold < 0)
                throw new ArgumentOutOfRangeException(nameof(threshold), "The threshold cannot be negative.");
            if (hysteresisSeconds < 0 || double.IsNaN(hysteresisSeconds) || double.IsInfinity(hysteresisSeconds))
                throw new ArgumentOutOfRangeException(nameof(hysteresisSeconds), "The hysteresis must be a finite, non-negative time.");
            this.threshold = threshold;
            hysteresis = hysteresisSeconds;

            state.Changed += OnStateChanged;
        }

        public event Action<string, NeedState, NeedState> Changed;

        public IEnumerable<string> Needs => needs.Keys;

        public NeedState StateOf(string needId)
        {
            if (needId == null || !needs.TryGetValue(needId, out Need need))
                throw new ArgumentException($"Need \"{needId}\" has no state in this wave.", nameof(needId));
            return need.Machine.State;
        }

        public double BottleneckSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out Need need) ? need.BottleneckSeconds : 0;

        public double StaffedBottleneckSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out Need need) ? need.StaffedBottleneckSeconds : 0;

        public double QueueSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out Need need) ? need.QueueSeconds : 0;

        public double StaffedQueueSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out Need need) ? need.StaffedQueueSeconds : 0;

        public void Unlock(string needId)
        {
            if (needId != null && needs.TryGetValue(needId, out Need need))
                need.Machine.Unlock();
        }

        public void Tick(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");
            if (state.Current != GameState.WaveActive && state.Current != GameState.WaveResolving)
                return;

            bool closed = arrivalsClosed();
            List<IBuildingQueue> queues = buildings.Queues.ToList();
            foreach (KeyValuePair<string, Need> entry in needs)
            {
                int waiting = 0;
                int seated = 0;
                foreach (IBuildingQueue queue in queues.Where(queue => queue.NeedId == entry.Key))
                {
                    waiting += queue.Waiting;
                    seated += queue.Seated;
                }

                Need need = entry.Value;
                bool staffed = buildings.Serves(entry.Key) && buildings.IsStaffed(entry.Key);
                if (need.Machine.State == NeedState.Bottleneck)
                {
                    need.BottleneckSeconds += seconds;
                    if (staffed)
                        need.StaffedBottleneckSeconds += seconds;
                }
                if (waiting > threshold)
                {
                    need.QueueSeconds += seconds;
                    if (staffed)
                        need.StaffedQueueSeconds += seconds;
                }

                need.Machine.Tick(waiting, seated, closed, seconds);
            }
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            Clear();
        }

        private void OnStateChanged(GameState current)
        {
            if (current == GameState.WaveIncoming)
                Begin();
        }

        private void Begin()
        {
            Clear();
            foreach (string needId in allNeeds().Distinct())
            {
                var need = new Need { Machine = new NeedStateMachine(threshold, hysteresis, isUnlocked(needId)) };
                string id = needId;
                need.Machine.Changed += (from, to) => Changed?.Invoke(id, from, to);
                needs.Add(needId, need);
            }
        }

        private void Clear() => needs.Clear();
    }
}
