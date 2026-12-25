using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public class BuildingService : IBuildingQueue
    {
        private const double Done = 1.0 - 1e-9;

        private readonly ServiceRules rules;
        private readonly List<Unit> seated = new List<Unit>();
        private readonly List<Unit> waiting = new List<Unit>();
        private double clock;
        private double boostSeconds;
        private double boostMultiplier = 1;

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
        public int Waiting => waiting.Count;
        public bool IsClear => seated.Count == 0 && waiting.Count == 0;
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

        public ServiceTicket Arrive()
        {
            return Arrive(null);
        }

        public ServiceTicket Arrive(object identity)
        {
            var unit = new Unit(clock, new ServiceTicket(this, identity));
            waiting.Add(unit);
            SeatWaiting();
            return unit.Ticket;
        }

        /// Seconds of wave time the Energy boost still runs (Speed Up, §4.6); 0 = not boosted.
        public double BoostSecondsLeft => boostSeconds;
        public bool IsBoosted => boostSeconds > 0;

        /// Energy boost: every seated guest is served multiplier times faster for the next seconds of wave time,
        /// at once also for guests already seated (§4.4); the seats stay the same (HR7). A new boost replaces
        /// the running one. The boost only runs while the wave ticks, so a paused game keeps the time left.
        public void Boost(double seconds, double multiplier)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "A boost cannot last less than 0 s.");
            if (multiplier < 1 || double.IsNaN(multiplier) || double.IsInfinity(multiplier))
                throw new ArgumentOutOfRangeException(nameof(multiplier), "A boost speeds the service up (1 or more).");

            boostSeconds = seconds;
            boostMultiplier = multiplier;
        }

        public void EndBoost()
        {
            boostSeconds = 0;
            boostMultiplier = 1;
        }

        public void Tick(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");

            // the boosted part first, so the speed drops back exactly when the boost runs out
            if (boostSeconds > 0)
            {
                double boosted = Math.Min(seconds, boostSeconds);
                Run(boosted, rules.ProgressPerSecond(Staffed) * boostMultiplier);
                seconds -= boosted;
                boostSeconds -= boosted;
                if (boostSeconds <= 1e-9)
                    EndBoost();
            }

            Run(seconds, rules.ProgressPerSecond(Staffed));
        }

        private void Run(double seconds, double rate)
        {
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

        internal int PositionOf(ServiceTicket ticket)
        {
            for (int position = 0; position < waiting.Count; position++)
                if (waiting[position].Ticket == ticket)
                    return position;
            return -1;
        }

        internal float ProgressOf(ServiceTicket ticket)
        {
            foreach (Unit unit in seated)
                if (unit.Ticket == ticket)
                    return (float)Math.Min(1.0, unit.Progress);
            return ticket.State == TicketState.Served ? 1f : 0f;
        }

        internal double WaitSecondsOf(ServiceTicket ticket)
        {
            foreach (Unit unit in waiting)
                if (unit.Ticket == ticket)
                    return clock - unit.ArrivedAt;
            return 0.0;
        }

        public bool TryGetProgress(object identity, out double value)
        {
            foreach (Unit unit in seated)
            {
                if (Matches(unit.Ticket, identity))
                {
                    value = Math.Min(1.0, unit.Progress);
                    return true;
                }
            }

            value = 0.0;
            return false;
        }

        public bool IsServed(object identity)
            => identity != null && seated.All(unit => !Matches(unit.Ticket, identity)) &&
               waiting.All(unit => !Matches(unit.Ticket, identity)) &&
               served.Contains(identity);

        public bool TryGetWaitSeconds(object identity, out double seconds)
        {
            foreach (Unit unit in waiting)
            {
                if (Matches(unit.Ticket, identity))
                {
                    seconds = clock - unit.ArrivedAt;
                    return true;
                }
            }

            seconds = 0.0;
            return false;
        }

        /// Drops every guest in the queue and on the seats (the player ended the wave early).
        public void Clear()
        {
            seated.Clear();
            waiting.Clear();
        }

        public void Cancel(object identity)
        {
            if (identity == null) return;
            served.Remove(identity);
            seated.RemoveAll(unit => Matches(unit.Ticket, identity));
            waiting.RemoveAll(unit => Matches(unit.Ticket, identity));
            SeatWaiting();
        }

        public void Forget(object identity)
        {
            if (identity == null) return;
            served.RemoveAll(value => ReferenceEquals(value, identity) ||
                                      value is ServiceTicket servedTicket &&
                                      (ReferenceEquals(servedTicket, identity) ||
                                       ReferenceEquals(servedTicket.Identity, identity)));
            foreach (Unit unit in seated)
                if (Matches(unit.Ticket, identity))
                    unit.Ticket.ClearIdentity();
            foreach (Unit unit in waiting)
                if (Matches(unit.Ticket, identity))
                    unit.Ticket.ClearIdentity();
        }

        private readonly List<object> served = new List<object>();

        private static bool Matches(ServiceTicket ticket, object identity)
            => ticket != null && (ReferenceEquals(ticket, identity) ||
                                  ReferenceEquals(ticket.Identity, identity));

        private void Advance(double seconds, double rate)
        {
            clock += seconds;
            foreach (Unit unit in seated)
                unit.Progress += seconds * rate;
        }

        private void FinishServed()
        {
            for (int seat = seated.Count - 1; seat >= 0; seat--)
            {
                Unit unit = seated[seat];
                if (unit.Progress < Done)
                    continue;

                seated.RemoveAt(seat);
                unit.Ticket.CompletedSpot = unit.Ticket.Spot;
                unit.Ticket.State = TicketState.Served;
                served.Add(unit.Ticket);
                if (unit.Ticket.Identity != null)
                    served.Add(unit.Ticket.Identity);
                UnitServed?.Invoke();
            }
        }

        private void SeatWaiting()
        {
            while (seated.Count < Seats && waiting.Count > 0)
            {
                Unit unit = waiting[0];
                waiting.RemoveAt(0);
                unit.Ticket.Seat = FreeSeat();
                unit.Ticket.State = TicketState.Seated;
                seated.Add(unit);
                UnitSeated?.Invoke(clock - unit.ArrivedAt);
            }
        }

        private int FreeSeat()
        {
            int seat = 0;
            while (seated.Exists(unit => unit.Ticket.Seat == seat))
                seat++;
            return seat;
        }

        private sealed class Unit
        {
            public Unit(double arrivedAt, ServiceTicket ticket)
            {
                ArrivedAt = arrivedAt;
                Ticket = ticket;
            }

            public double ArrivedAt { get; }
            public ServiceTicket Ticket { get; }
            public double Progress { get; set; }
        }
    }
}
