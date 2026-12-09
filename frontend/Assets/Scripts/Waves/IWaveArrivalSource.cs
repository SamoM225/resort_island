using System;

namespace ResortIsland.Waves
{
    public interface IWaveArrivalSource
    {
        event Action<WaveArrivalUnit> UnitArrived;
    }
}
