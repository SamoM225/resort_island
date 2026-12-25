using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public class WaveNeedsProgress : INeedsProgress, IDisposable
    {
        private readonly IGameState state;
        private readonly WaveBuildings buildings;
        private readonly Dictionary<string, int> served = new Dictionary<string, int>();
        private readonly Func<string, int> added;

        public WaveNeedsProgress(IGameState state, WaveBuildings buildings, Func<string, int> added = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.added = added ?? (_ => 0);

            state.Changed += OnStateChanged;
            buildings.UnitArrived += OnQueueChanged;
            buildings.UnitSeated += OnUnitSeated;
            buildings.UnitServed += OnUnitServed;
        }

        public event Action Changed;

        public int Served(string needId) => needId != null && served.TryGetValue(needId, out int count) ? count : 0;

        public int Queue(string needId) => buildings.WaitingFor(needId);

        public int Added(string needId) => added(needId);

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            buildings.UnitArrived -= OnQueueChanged;
            buildings.UnitSeated -= OnUnitSeated;
            buildings.UnitServed -= OnUnitServed;
        }

        private void OnStateChanged(GameState current)
        {
            if (current != GameState.WaveIncoming)
                return;

            served.Clear();
            Changed?.Invoke();
        }

        private void OnQueueChanged(string needId) => Changed?.Invoke();

        private void OnUnitSeated(string needId, double wait) => Changed?.Invoke();

        private void OnUnitServed(string needId)
        {
            served.TryGetValue(needId, out int count);
            served[needId] = count + 1;
            Changed?.Invoke();
        }
    }
}
