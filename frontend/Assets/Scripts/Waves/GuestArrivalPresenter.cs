using System;

namespace ResortIsland.Waves
{
    /// Plays the ferry and starts the wave when it docks; WaveGuests handles arrivals from the plan.
    public class GuestArrivalPresenter : IDisposable
    {
        private readonly IGameState state;
        private readonly IGameStateTransitions transitions;
        private readonly IArrivalView arrival;

        public GuestArrivalPresenter(IGameState state, IGameStateTransitions transitions, IArrivalView arrival)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.transitions = transitions ?? throw new ArgumentNullException(nameof(transitions));
            this.arrival = arrival ?? throw new ArgumentNullException(nameof(arrival));

            state.Changed += OnStateChanged;
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
        }

        private void OnStateChanged(GameState current)
        {
            if (current == GameState.WaveIncoming)
                arrival.PlayArrival(OnDocked);
        }

        private void OnDocked()
        {
            if (state.Current != GameState.WaveIncoming)
                return;

            transitions.TryTransitionTo(GameState.WaveActive);
        }
    }
}
