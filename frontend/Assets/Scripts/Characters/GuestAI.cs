using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Characters
{
    public enum GuestState
    {
        Arriving,
        EvaluatingNeeds,
        SelectingBuilding,
        MovingToBuilding,
        WaitingForService,
        ReceivingService,
        CheckingRemainingNeeds,
        MovingToExit,
        Leaving
    }

    [RequireComponent(typeof(CharacterView))]
    public sealed class GuestAI : MonoBehaviour
    {
        private const int OffPathCost = 60;
        private const int OnPathCost = 10;
        private const int TurnCost = 2;

        private static readonly HashSet<GuestAI> ActiveGuests = new HashSet<GuestAI>();

        [SerializeField, Min(0.05f)] private float speed = 0.6f;
        [SerializeField, Min(0.1f)] private float retrySeconds = 0.75f;

        private readonly List<Vector3Int> route = new List<Vector3Int>();
        private readonly GuestNeedManager needs = new GuestNeedManager();
        private ResortManager resort;
        private Pier pier;
        private CharacterView view;
        private ServiceTicket ticket;
        private PlacedBuilding target;
        private GuestQueueLayout queueLayout;
        private Vector3Int cell;
        private Vector3Int reservedCell;
        private int routeIndex;
        private int routeSpot = -1;
        private int lastSpot = -1;
        private float timer;
        private bool hasReservedCell;
        private bool initialized;
        private bool serviceCompleted;
        private bool presentingCompletedService;
        private GuestState state = GuestState.Arriving;

        public GuestState State => state;
        public IReadOnlyList<string> RemainingNeeds => needs.Remaining;

        public static bool OccupiesCell(ResortManager resort, Vector3Int candidate)
        {
            foreach (GuestAI guest in ActiveGuests)
                if (guest != null && guest.resort == resort &&
                    (guest.cell == candidate || (guest.hasReservedCell && guest.reservedCell == candidate)))
                    return true;
            return false;
        }

        public void Initialize(ResortManager resortManager, Pier arrivalPier, string needId, ServiceTicket serviceTicket,
            PlacedBuilding assignedBuilding, GuestQueueLayout assignedQueue)
        {
            resort = resortManager;
            pier = arrivalPier;
            ticket = serviceTicket;
            target = assignedBuilding;
            queueLayout = assignedQueue;
            view = GetComponent<CharacterView>();

            if (ticket == null || ticket.NeedId != needId || resort == null || target == null || queueLayout == null)
            {
                enabled = false;
                return;
            }

            cell = resort.WorldToCell(transform.position);
            ResortSorting.Apply(gameObject);
            needs.Set(needId);
            lastSpot = ticket.State == TicketState.Served ? ticket.CompletedSpot : ticket.Spot;

            state = GuestState.Arriving;
            initialized = true;
            ActiveGuests.Add(this);
            view.SetState(CharacterState.Rest);
            timer = Time.time + 0.25f;
            GuestServiceFeedback feedback = GetComponent<GuestServiceFeedback>();
            if (feedback == null) feedback = gameObject.AddComponent<GuestServiceFeedback>();
            feedback.Bind(this, ticket);
        }

        private void OnDestroy()
        {
            ActiveGuests.Remove(this);
            ticket?.Forget();
            ticket?.Forget();
        }

        private void Update()
        {
            if (!initialized || resort == null || !resort.IsReady) return;

            switch (state)
            {
                case GuestState.Arriving:
                    if (Time.time >= timer)
                        ChangeState(GuestState.MovingToBuilding);
                    break;
                case GuestState.MovingToBuilding:
                    WalkToQueueSpot();
                    break;
                case GuestState.WaitingForService:
                case GuestState.ReceivingService:
                    UpdateWaitingSpot();
                    break;
                case GuestState.MovingToExit:
                    WalkToExit();
                    break;
            }
        }

        private void ChangeState(GuestState newState)
        {
            state = newState;
            switch (newState)
            {
                case GuestState.MovingToBuilding:
                case GuestState.MovingToExit:
                    view.SetState(CharacterState.Walk);
                    break;
                case GuestState.ReceivingService:
                    view.SetState(CharacterState.Action);
                    break;
                default:
                    view.SetState(CharacterState.Rest);
                    break;
            }
        }

        private void WalkToQueueSpot()
        {
            if (hasReservedCell)
            {
                if (!WalkRoute())
                {
                    hasReservedCell = false;
                    route.Clear();
                    routeIndex = 0;
                    routeSpot = -1;
                    WaitForService();
                }
                return;
            }
            if (!TryGetQueueGoal(out int spot, out Vector3Int goal))
            {
                if (ticket.State == TicketState.Served)
                    BeginCompletedServicePresentation();
                else
                    WaitForService();
                return;
            }

            if (cell == goal)
            {
                if (ticket.State == TicketState.Served)
                    BeginCompletedServicePresentation();
                else if (ticket.State == TicketState.Seated)
                    ChangeState(GuestState.ReceivingService);
                else
                    ChangeState(GuestState.WaitingForService);
                return;
            }

            if (routeSpot != spot || routeIndex >= route.Count)
            {
                if (!TryFindRoute(goal))
                {
                    WaitForService();
                    return;
                }
                routeSpot = spot;
                routeIndex = 1;
            }

            if (!WalkRoute())
            {
                route.Clear();
                routeIndex = 0;
                routeSpot = -1;
                WaitForService();
            }
        }

        private void UpdateWaitingSpot()
        {
            if (!TryGetQueueGoal(out _, out Vector3Int goal))
            {
                if (ticket.State == TicketState.Served)
                {
                    if (presentingCompletedService && Time.time >= timer)
                        CompleteService();
                    else
                        BeginCompletedServicePresentation();
                }
                else if (Time.time >= timer)
                    ChangeState(GuestState.MovingToBuilding);
                return;
            }

            if (cell != goal)
            {
                if (Time.time >= timer)
                    ChangeState(GuestState.MovingToBuilding);
                return;
            }

            if (ticket.State == TicketState.Served)
            {
                if (presentingCompletedService)
                {
                    if (Time.time >= timer)
                        CompleteService();
                }
                else if (state == GuestState.ReceivingService)
                {
                    CompleteService();
                }
                else
                {
                    BeginCompletedServicePresentation();
                }
            }
            else if (ticket.State == TicketState.Seated && state != GuestState.ReceivingService)
                ChangeState(GuestState.ReceivingService);
            else if (ticket.State == TicketState.Waiting && state != GuestState.WaitingForService)
                ChangeState(GuestState.WaitingForService);
        }

        private bool TryGetQueueGoal(out int spot, out Vector3Int goal)
        {
            goal = default;
            spot = ticket.State == TicketState.Served ? ticket.CompletedSpot : ticket.Spot;
            if (spot >= 0)
                lastSpot = spot;
            else
                spot = lastSpot;

            return spot >= 0 && queueLayout.TryGetCell(spot, out goal);
        }

        private void WaitForService()
        {
            timer = Time.time + retrySeconds;
            ChangeState(GuestState.WaitingForService);
        }

        private void CompleteService()
        {
            if (!serviceCompleted)
            {
                needs.Fulfill(ticket.NeedId);
                serviceCompleted = true;
                GuestServiceFeedback feedback = GetComponent<GuestServiceFeedback>();
                if (feedback != null) feedback.ShowCompletion();
            }
            route.Clear();
            routeIndex = 0;
            routeSpot = -1;
            hasReservedCell = false;
            ChangeState(GuestState.MovingToExit);
        }

        private void BeginCompletedServicePresentation()
        {
            if (presentingCompletedService)
                return;

            presentingCompletedService = true;
            timer = Time.time + view.ActionCycleDuration;
            ChangeState(GuestState.ReceivingService);
        }

        private void WalkToExit()
        {
            Vector3Int exit = pier != null && pier.HasDock ? pier.Dock.LandingCell : cell;
            if (cell == exit)
            {
                ChangeState(GuestState.Leaving);
                Destroy(gameObject);
                return;
            }

            if (hasReservedCell)
            {
                if (!WalkRoute())
                {
                    hasReservedCell = false;
                    route.Clear();
                    routeIndex = 0;
                    timer = Time.time + retrySeconds;
                }
                return;
            }

            if (routeIndex >= route.Count)
            {
                if (Time.time < timer)
                    return;
                if (!TryFindRoute(exit))
                {
                    timer = Time.time + retrySeconds;
                    return;
                }
                routeIndex = 1;
            }

            if (!WalkRoute())
            {
                route.Clear();
                routeIndex = 0;
                timer = Time.time + retrySeconds;
            }
        }

        private bool WalkRoute()
        {
            if (routeIndex >= route.Count) return false;

            Vector3Int next = route[routeIndex];
            PathNetwork paths = resort.Paths;
            if (next != cell &&
                (!resort.IsFree(next) && (paths == null || !paths.Contains(next)) ||
                 IsOccupiedByOtherGuest(next)))
            {
                return false;
            }

            reservedCell = next;
            hasReservedCell = next != cell;
            Vector3 worldGoal = resort.CellToWorld(next);
            view.FaceDelta(worldGoal - transform.position);
            transform.position = Vector3.MoveTowards(transform.position, worldGoal, speed * Time.deltaTime);
            ResortSorting.Apply(gameObject);
            if ((transform.position - worldGoal).sqrMagnitude < 0.0001f)
            {
                cell = next;
                hasReservedCell = false;
                routeIndex++;
            }
            return true;
        }

        private bool IsOccupiedByOtherGuest(Vector3Int candidate)
        {
            foreach (GuestAI other in ActiveGuests)
            {
                if (other == null || other == this || other.resort != resort || other.state == GuestState.Leaving)
                    continue;
                if (other.cell == candidate || (other.hasReservedCell && other.reservedCell == candidate))
                    return true;
            }
            return false;
        }

        private bool TryFindRoute(Vector3Int goal)
        {
            PathNetwork paths = resort.Paths;
            bool OnPath(Vector3Int c) => paths != null && paths.Contains(c);
            bool Walkable(Vector3Int c) =>
                (c == cell || OnPath(c) || resort.IsFree(c)) &&
                (c == cell || !IsOccupiedByOtherGuest(c));
            return PathFinder.TryFind(new[] { cell }, Walkable, c => c == goal, route,
                OnPath, OffPathCost, OnPathCost, TurnCost) && route.Count > 1;
        }
    }
}
