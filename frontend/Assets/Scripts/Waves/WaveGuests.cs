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
            arrivals.WaveScheduled += OnWaveScheduled;
            arrivals.UnitArrived += OnUnitArrived;
        }

        public void Dispose()
        {
            arrivals.WaveScheduled -= OnWaveScheduled;
            arrivals.UnitArrived -= OnUnitArrived;
        }

        private void OnWaveScheduled(IReadOnlyList<WaveArrivalUnit> units)
        {
            if (units != null && units.Count > 0)
                spawner.Disembark(units);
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
                spawner.Dismiss(unit);
                return;
            }

            ServiceTicket ticket = unit.BuildingIndex >= 0 && unit.BuildingIndex < buildings.CountFor(unit.NeedId)
                ? buildings.ArriveAt(unit.NeedId, unit.BuildingIndex)
                : buildings.Arrive(unit.NeedId);
            spawner.Assign(unit, ticket);
        }
    }
}
