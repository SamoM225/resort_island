using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public interface IGuestSpawner
    {
        void Disembark(IReadOnlyList<WaveArrivalUnit> units);
        void Assign(WaveArrivalUnit unit, ServiceTicket ticket);
        void Dismiss(WaveArrivalUnit unit);
    }
}
