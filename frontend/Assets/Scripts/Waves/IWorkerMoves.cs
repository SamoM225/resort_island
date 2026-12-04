using System;

namespace ResortIsland.Waves
{
    public interface IWorkerMoves
    {
        event Action<string> Moved;
    }
}
