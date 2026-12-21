using System;

namespace ResortIsland.Waves
{
    public sealed class WorkerMoveToast : IDisposable
    {
        private readonly IWorkerMoves moves;
        private readonly Action<string> show;

        public WorkerMoveToast(IWorkerMoves moves, Action<string> show)
        {
            this.moves = moves ?? throw new ArgumentNullException(nameof(moves));
            this.show = show ?? throw new ArgumentNullException(nameof(show));

            moves.Moved += OnMoved;
        }

        public void Dispose()
        {
            moves.Moved -= OnMoved;
        }

        private void OnMoved(string needId) => show(NeedTexts.WorkerHelp);
    }
}