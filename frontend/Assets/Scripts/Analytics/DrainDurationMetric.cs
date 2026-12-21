using System;
using System.Collections.Generic;
using ResortIsland.Waves;

namespace ResortIsland.Analytics
{
    public class DrainDurationMetric : IWaveMetric, IDisposable
    {
        public const string Key = "drain_duration_s";

        private readonly IGameState state;
        private readonly Func<double> clock;
        private double drainStarted = double.NaN;
        private double drainEnded = double.NaN;

        public DrainDurationMetric(IGameState state, Func<double> clock)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));

            state.Changed += OnStateChanged;
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
        }

        public void AddTo(Dictionary<string, object> payload)
        {
            payload[Key] = Math.Round(Duration(), 2);
        }

        private double Duration()
        {
            if (double.IsNaN(drainStarted))
                return 0.0;

            double end = double.IsNaN(drainEnded) ? clock() : drainEnded;
            return Math.Max(0.0, end - drainStarted);
        }

        private void OnStateChanged(GameState current)
        {
            switch (current)
            {
                case GameState.WaveIncoming:
                    drainStarted = double.NaN;
                    drainEnded = double.NaN;
                    break;
                case GameState.WaveResolving:
                    drainStarted = clock();
                    drainEnded = double.NaN;
                    break;
                case GameState.WaveComplete:
                    if (!double.IsNaN(drainStarted) && double.IsNaN(drainEnded))
                        drainEnded = clock();
                    break;
            }
        }
    }
}
