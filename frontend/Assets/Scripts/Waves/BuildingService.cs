using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public class BuildingService : IBuildingQueue
    {
        private const double Done = 1.0 - 1e-9;

        private readonly ServiceRules rules;
        private readonly List<ServiceUnit> seated = new List<ServiceUnit>();
        private readonly Queue<Arrival> arrivals = new Queue<Arrival>();
        private readonly List<object> served = new List<object>();
        private double clock;

        public BuildingService(string needId, int seats, ServiceRules rules)
        {
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("A building serves one need.", nameof(needId));
            if (seats < 1)
                throw new ArgumentOutOfRangeException(nameof(seats), "A building needs at least one seat.");

            NeedId = needId;
            Seats = seats;
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
        }

        public event Action<double> UnitSeated;
        public event Action UnitServed;

        public string NeedId { get; }
        public int Seats { get; private set; }
        public int Seated => seated.Count;
        public int Waiting => arrivals.Count;
        public bool IsClear => seated.Count == 0 && arrivals.Count == 0;
        public bool Staffed { get; set; }

        /// The building was upgraded (only between waves, the queue is empty then). Guests already
        /// seated keep their seats; more seats seat the waiting ones at once.
        public void SetSeats(int seats)
        {
            if (seats < 1)
                throw new ArgumentOutOfRangeException(nameof(seats), "A building needs at least one seat.");

            Seats = seats;
            SeatWaiting();
        }

        public void Arrive()
        {
            Arrive(null);
        }

        /// <summary>Arrives a unit with an identity that can read its own queue and service state.</summary>
        public void Arrive(object identity)
        {
            arrivals.Enqueue(new Arrival(identity, clock));
            SeatWaiting();
        }

        public void Tick(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");

            double rate = rules.ProgressPerSecond(Staffed);
            while (seated.Count > 0)
            {
                double untilNextServed = (1.0 - seated.Max(unit => unit.Progress)) / rate;
                if (untilNextServed > seconds)
                    break;

                Advance(untilNextServed, rate);
                seconds -= untilNextServed;
                FinishServed();
                SeatWaiting();
            }

            Advance(seconds, rate);
        }

        private void Advance(double seconds, double rate)
        {
            clock += seconds;
            for (int seat = 0; seat < seated.Count; seat++)
                seated[seat].Progress += seconds * rate;
        }

        private void FinishServed()
        {
            for (int seat = seated.Count - 1; seat >= 0; seat--)
            {
                if (seated[seat].Progress < Done)
                    continue;

                if (seated[seat].Identity != null)
                    served.Add(seated[seat].Identity);
                seated.RemoveAt(seat);
                UnitServed?.Invoke();
            }
        }

        private void SeatWaiting()
        {
            while (seated.Count < Seats && arrivals.Count > 0)
            {
                Arrival arrival = arrivals.Dequeue();
                double wait = clock - arrival.At;
                seated.Add(new ServiceUnit(arrival.Identity));
                UnitSeated?.Invoke(wait);
            }
        }

        public bool TryGetProgress(object identity, out double value)
        {
            foreach (ServiceUnit unit in seated)
            {
                if (ReferenceEquals(unit.Identity, identity))
                {
                    value = Math.Min(1.0, unit.Progress);
                    return true;
                }
            }

            value = 0;
            return false;
        }

        /// True after this exact unit has completed service, including after its seat is freed.
        public bool IsServed(object identity)
            => identity != null && served.Any(unit => ReferenceEquals(unit, identity));

        public bool TryGetWaitSeconds(object identity, out double seconds)
        {
            foreach (Arrival arrival in arrivals)
            {
                if (ReferenceEquals(arrival.Identity, identity))
                {
                    seconds = clock - arrival.At;
                    return true;
                }
            }

            seconds = 0;
            return false;
        }

        /// Explicitly removes a unit and frees its seat or queue position.
        public void Cancel(object identity)
        {
            if (identity == null) return;

            served.RemoveAll(unit => ReferenceEquals(unit, identity));
            seated.RemoveAll(unit => ReferenceEquals(unit.Identity, identity));
            if (arrivals.Count == 0) return;

            var remaining = new Queue<Arrival>();
            while (arrivals.Count > 0)
            {
                Arrival arrival = arrivals.Dequeue();
                if (!ReferenceEquals(arrival.Identity, identity))
                    remaining.Enqueue(arrival);
            }
            while (remaining.Count > 0)
                arrivals.Enqueue(remaining.Dequeue());
            SeatWaiting();
        }

        /// Clears a destroyed guest's identity without changing the underlying wave simulation.
        public void Forget(object identity)
        {
            if (identity == null) return;

            served.RemoveAll(unit => ReferenceEquals(unit, identity));
            foreach (ServiceUnit unit in seated)
                if (ReferenceEquals(unit.Identity, identity))
                    unit.Identity = null;

            var remaining = new Queue<Arrival>();
            while (arrivals.Count > 0)
            {
                Arrival arrival = arrivals.Dequeue();
                remaining.Enqueue(new Arrival(ReferenceEquals(arrival.Identity, identity) ? null : arrival.Identity, arrival.At));
            }
            while (remaining.Count > 0)
                arrivals.Enqueue(remaining.Dequeue());
        }

        private sealed class ServiceUnit
        {
            public ServiceUnit(object identity) => Identity = identity;
            public object Identity { get; set; }
            public double Progress { get; set; }
        }

        private readonly struct Arrival
        {
            public Arrival(object identity, double at)
            {
                Identity = identity;
                At = at;
            }

            public object Identity { get; }
            public double At { get; }
        }
    }
}
