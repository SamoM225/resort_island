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
            var unit = new Unit(clock, new ServiceTicket(this));
            waiting.Add(unit);
            SeatWaiting();
            return unit.Ticket;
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

        internal int PositionOf(ServiceTicket ticket)
        {
            for (int position = 0; position < waiting.Count; position++)
                if (waiting[position].Ticket == ticket)
                    return position;
            return -1;
        }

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
