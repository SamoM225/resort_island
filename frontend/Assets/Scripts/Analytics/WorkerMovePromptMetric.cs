using System;
using System.Collections.Generic;
using ResortIsland.Waves;

namespace ResortIsland.Analytics
{
    public class WorkerMovePromptMetric : IWaveMetric, IDisposable
    {
        public const string Key = "worker_move_before_prompt_rate";

        private readonly IGameState state;
        private readonly IWorkerMoves moves;
        private readonly Func<string, NeedState?> needState;
        private readonly Func<string, int> queue;
        private int movesInWave;
        private int movesBeforePrompt;

        public WorkerMovePromptMetric(IGameState state, IWorkerMoves moves, Func<string, NeedState?> needState, Func<string, int> queue)
        {
            this.state = state ?? throw new ArgumentNullException(nameof(state));
            this.moves = moves ?? throw new ArgumentNullException(nameof(moves));
            this.needState = needState ?? throw new ArgumentNullException(nameof(needState));
            this.queue = queue ?? throw new ArgumentNullException(nameof(queue));

            state.Changed += OnStateChanged;
            moves.Moved += OnMoved;
        }

        public void Dispose()
        {
            state.Changed -= OnStateChanged;
            moves.Moved -= OnMoved;
        }

        public void AddTo(Dictionary<string, object> payload)
        {
            payload[Key] = movesInWave == 0 ? 0.0 : Math.Round((double)movesBeforePrompt / movesInWave, 2);
        }

        private void OnStateChanged(GameState current)
        {
            if (current != GameState.WaveIncoming)
                return;

            movesInWave = 0;
            movesBeforePrompt = 0;
        }

        private void OnMoved(string needId)
        {
            if (!IsWaveRunning(state.Current))
                return;

            movesInWave++;
            if (IsBeforePrompt(needId))
                movesBeforePrompt++;
        }

        private bool IsBeforePrompt(string needId) =>
            !string.IsNullOrEmpty(needId) && needState(needId) == NeedState.Ok && queue(needId) > 0;

        private static bool IsWaveRunning(GameState current) =>
            current == GameState.WaveIncoming || current == GameState.WaveActive || current == GameState.WaveResolving;
    }
}
