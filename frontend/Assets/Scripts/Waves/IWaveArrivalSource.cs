using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public interface IWaveArrivalSource
    {
        event Action<IReadOnlyList<WaveArrivalUnit>> WaveScheduled;
        event Action<WaveArrivalUnit> UnitArrived;
    }
}
