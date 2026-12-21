using System;

namespace ResortIsland.Waves
{
    public sealed class WaveHistoryRecorder : IDisposable
    {
        private readonly IGameState state;
        private readonly IWorkerMoves moves;
        private readonly Func<WaveScore> scoreProvider;
        private readonly WaveHistory history;
        private readonly Action changed;

        private int movesBeforeNextWave;
        private int movesBeforeWave;
        private int movesInWave;

        public WaveHistoryRecorder(IGameState state, IWorkerMoves moves, Func<WaveScore> scoreProvider, WaveHistory history, Action changed = null)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.moves = moves ?? throw new ArgumentNullException(nameof(moves));
            this.scoreProvider = scoreProvider ?? throw new ArgumentNullException(nameof(scoreProvider));
            this.history = history ?? throw new ArgumentNullException(nameof(history));
            this.changed = changed;

            state.Changed += OnStateChanged;
            moves.Moved += OnMoved;
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            moves.Moved -= OnMoved;
        }

        private void OnStateChanged(GameState current)
        {
            if (current == GameState.WaveIncoming)
            {
                movesBeforeWave = movesBeforeNextWave;
                movesBeforeNextWave = 0;
                movesInWave = 0;
            }
            else if (current == GameState.Upgrade)
            {
                Record();
            }
        }

        private void Record()
        {
            WaveScore score = scoreProvider();
            if (score == null)
                return;

            history.Record(score.Wave, score.Rating, score.Satisfaction, movesBeforeWave, movesInWave);
            changed?.Invoke();
        }

        private void OnMoved(string needId)
        {
            if (WaveRunning(state.Current))
                movesInWave++;
            else
                movesBeforeNextWave++;
        }

        private static bool WaveRunning(GameState current) =>
            current == GameState.WaveIncoming || current == GameState.WaveActive || current == GameState.WaveResolving;
    }
}