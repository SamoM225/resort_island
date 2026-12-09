using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    /// Turns each released wave unit into one queue ticket and one guest.
    public sealed class WaveGuests : IDisposable
    {
        private readonly IWaveArrivalSource arrivals;
        private readonly WaveBuildings buildings;
        private readonly IGuestSpawner spawner;
        private readonly Action<string> report;
        private readonly HashSet<WaveArrivalUnit> handled = new HashSet<WaveArrivalUnit>();

        public WaveGuests(IWaveArrivalSource arrivals, WaveBuildings buildings, IGuestSpawner spawner, Action<string> report = null)
        {
            this.arrivals = arrivals ?? throw new ArgumentNullException(nameof(arrivals));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            this.report = report;
            arrivals.UnitArrived += OnUnitArrived;
        }

        public void Dispose()
        {
            arrivals.UnitArrived -= OnUnitArrived;
        }

        private void OnUnitArrived(WaveArrivalUnit unit)
        {
            if (unit == null)
            {
                report?.Invoke("An arrival without unit identity was ignored.");
                return;
            }
            if (!handled.Add(unit))
                return;

            if (!buildings.Serves(unit.NeedId))
            {
                report?.Invoke($"Unit {unit.Id} of need \"{unit.NeedId}\" arrived, but no building serves it.");
                return;
            }

            ServiceTicket ticket = buildings.Arrive(unit.NeedId);
            spawner.Spawn(unit, ticket);
        }
    }
}
