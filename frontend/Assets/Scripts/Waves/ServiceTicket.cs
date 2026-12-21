using System;

namespace ResortIsland.Waves
{
    public enum TicketState
    {
        Waiting,
        Seated,
        Served
    }

    /// One unit of demand inside one building's live wave-service queue.
    public sealed class ServiceTicket
    {
        private readonly BuildingService service;
        private object identity;

        internal ServiceTicket(BuildingService service, object identity = null)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            this.identity = identity;
        }

        public string NeedId => service.NeedId;
        public int BuildingIndex { get; internal set; }
        public TicketState State { get; internal set; }
        public int Seat { get; internal set; } = -1;
        public int CompletedSpot { get; internal set; } = -1;
        public int QueuePosition => State == TicketState.Waiting ? service.PositionOf(this) : -1;
        public float Progress => service.ProgressOf(this);
        public double WaitSeconds => service.WaitSecondsOf(this);
        public bool IsServed => State == TicketState.Served;

        internal object Identity => identity;
        internal void ClearIdentity() => identity = null;
        public void Forget() => service.Forget(this);

        /// The current unique physical spot: seats first, then waiting guests; -1 after service.
        public int Spot
        {
            get
            {
                if (State == TicketState.Seated)
                    return Seat;
                return State == TicketState.Waiting ? service.Seats + QueuePosition : -1;
            }
        }
    }
}
