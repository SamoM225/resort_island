using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public class WaveArrivals
    {
        private const double Tolerance = 1e-9;

        private readonly List<(double At, WaveArrivalUnit Unit)> schedule;
        private readonly List<WaveArrivalUnit> units;
        private double clock;
        private int next;

        public WaveArrivals(WavePlan plan, double duration)
        {
            if (plan == null)
                throw new ArgumentNullException(nameof(plan));
            if (duration <= 0 || double.IsNaN(duration))
                throw new ArgumentOutOfRangeException(nameof(duration), "Guests need time to arrive.");

            Duration = duration;
            schedule = Schedule(plan, duration);
            units = schedule.Select(arrival => arrival.Unit).ToList();
        }

        public event Action<WaveArrivalUnit> UnitArrived;

        public double Duration { get; }
        public IReadOnlyList<WaveArrivalUnit> Units => units;
        public int Total => schedule.Count;
        public int Arrived => next;
        public bool AllArrived => next == schedule.Count;
        public bool TimerEnded => clock + Tolerance >= Duration;
        /// Seconds of the arrival timer that have run (Duration at most).
        public double Elapsed => Math.Min(clock, Duration);
        public double TimeUntilNext => AllArrived ? double.PositiveInfinity : Math.Max(0.0, schedule[next].At - clock);

        public void Tick(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");

            clock += seconds;
            while (next < schedule.Count && schedule[next].At <= clock + Tolerance)
            {
                WaveArrivalUnit unit = schedule[next].Unit;
                next++;
                UnitArrived?.Invoke(unit);
            }
        }

        public void Add(double at, WaveArrivalUnit unit)
        {
            if (unit == null)
                throw new ArgumentNullException(nameof(unit));
            if (double.IsNaN(at) || double.IsInfinity(at))
                throw new ArgumentOutOfRangeException(nameof(at), "An arrival needs a time.");
            if (units.Contains(unit))
                throw new ArgumentException($"Unit {unit.Id} is already scheduled.", nameof(unit));

            int position = next;
            while (position < schedule.Count && schedule[position].At <= at)
                position++;
            schedule.Insert(position, (at, unit));
            units.Add(unit);
        }

        private static List<(double At, WaveArrivalUnit Unit)> Schedule(WavePlan plan, double duration)
        {
            var arrivals = new List<(double At, WaveArrivalUnit Unit)>();
            if (plan.Needs == null)
                return arrivals;

            int unitIndex = 0;
            foreach (NeedDemand need in plan.Needs)
            {
                if (need == null || string.IsNullOrEmpty(need.NeedId) || need.Units <= 0)
                    continue;

                for (int unit = 1; unit <= need.Units; unit++)
                    arrivals.Add((duration * unit / need.Units,
                        new WaveArrivalUnit(plan.Wave, unitIndex++, need.NeedId)));
            }

            return arrivals.OrderBy(arrival => arrival.At).ToList();
        }
    }
}
