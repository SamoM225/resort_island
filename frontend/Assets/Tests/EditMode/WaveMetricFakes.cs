using System;
using ResortIsland.Waves;

namespace ResortIsland.Tests
{
    internal class FakeWaveResult : IWaveResult
    {
        public int Rating { get; set; }
        public float Satisfaction { get; set; }
    }

    internal class FakeWorkerMoves : IWorkerMoves
    {
        public event Action<string> Moved;

        public void Move(string needId = null) => Moved?.Invoke(needId);
    }
}
