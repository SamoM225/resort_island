using System;

namespace ResortIsland.Waves
{
    /// <summary>
    /// Saves the game every wave_system.autosave_interval_s seconds of wave time while a wave is played
    /// (incoming, running, draining), on top of the saves on every change and when the app is paused or closed.
    /// The time counts with the game clock, so a paused game (background, tutorial) is not saved again and again.
    /// A save that fails is tried again at the next interval.
    /// </summary>
    public sealed class WaveAutosave : IDisposable
    {
        private readonly IGameState state;
        private readonly Action save;
        private double sinceSave;

        public WaveAutosave(IGameState state, double intervalSeconds, Action save)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.save = save ?? throw new ArgumentNullException(nameof(save));
            if (intervalSeconds <= 0 || double.IsNaN(intervalSeconds) || double.IsInfinity(intervalSeconds))
                throw new ArgumentOutOfRangeException(nameof(intervalSeconds), "wave_system.autosave_interval_s must be above 0.");

            IntervalSeconds = intervalSeconds;
            state.Changed += OnStateChanged;
        }

        public double IntervalSeconds { get; }

        /// <summary>Saves made by this autosave (for tests and logs).</summary>
        public int Saves { get; private set; }

        public void Dispose() => state.Changed -= OnStateChanged;

        public void Tick(double seconds)
        {
            if (seconds <= 0 || double.IsNaN(seconds) || !IsWavePlayed(state.Current))
                return;

            sinceSave += seconds;
            if (sinceSave < IntervalSeconds)
                return;

            // one save even after a long frame; the next interval starts now
            sinceSave = 0;
            Saves++;
            save();
        }

        // every state change saves already (WaveProgress), so the interval starts again
        private void OnStateChanged(GameState current) => sinceSave = 0;

        private static bool IsWavePlayed(GameState current)
            => current == GameState.WaveIncoming || current == GameState.WaveActive || current == GameState.WaveResolving;
    }
}
