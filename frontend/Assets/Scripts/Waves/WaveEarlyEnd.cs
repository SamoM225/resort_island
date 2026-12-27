using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    /// The player ends a running wave before every guest was served: Wave Complete opens at once. Every
    /// guest of the wave that never got a seat (still in a queue, or not arrived yet) rates like the worst
    /// wait but pays no coins, so ending early never improves the rating.
    public sealed class WaveEarlyEnd
    {
        private readonly IGameState state;
        private readonly IGameStateTransitions transitions;
        private readonly Func<WaveArrivals> arrivals;
        private readonly Func<WaveScore> score;
        private readonly WaveBuildings buildings;
        private readonly Action dismissGuests;

        public WaveEarlyEnd(IGameState state, IGameStateTransitions transitions, Func<WaveArrivals> arrivals,
            Func<WaveScore> score, WaveBuildings buildings, Action dismissGuests = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.transitions = transitions ?? throw new ArgumentNullException(nameof(transitions));
            this.arrivals = arrivals ?? throw new ArgumentNullException(nameof(arrivals));
            this.score = score ?? throw new ArgumentNullException(nameof(score));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.dismissGuests = dismissGuests;
        }

        public bool CanEnd => state.Current == GameState.WaveActive || state.Current == GameState.WaveResolving;

        public bool End()
        {
            if (!CanEnd) return false;

            WaveScore current = score();
            WaveArrivals wave = arrivals();
            if (current != null && wave != null)
            {
                var planned = new Dictionary<string, int>();
                foreach (WaveArrivalUnit unit in wave.Units)
                {
                    if (unit == null || unit.NeedId == null) continue;
                    planned.TryGetValue(unit.NeedId, out int count);
                    planned[unit.NeedId] = count + 1;
                }
                foreach (KeyValuePair<string, int> need in planned)
                {
                    int seated = current.Waits.TryGetValue(need.Key, out List<double> waits) ? waits.Count : 0;
                    if (need.Value > seated && current.Rates(need.Key))
                        current.RecordUnserved(need.Key, need.Value - seated);
                }
            }

            buildings.ClearQueues();
            dismissGuests?.Invoke();
            if (state.Current == GameState.WaveActive)
                transitions.TryTransitionTo(GameState.WaveResolving);
            return transitions.TryTransitionTo(GameState.WaveComplete);
        }
    }
}
