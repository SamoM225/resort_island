using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Characters
{
    public enum GuestState
    {
        Arriving,
        Strolling,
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
        [SerializeField, Min(0.05f)] private float speed = 0.6f;
        [SerializeField, Min(0.1f)] private float retrySeconds = 0.75f;
        [SerializeField, Min(0f)] private float disembarkSpreadSeconds = 1.5f;
        [SerializeField, Min(1)] private int strollSteps = 60;
        [SerializeField] private Vector2 strollPauseSeconds = new Vector2(1f, 3f);

        private readonly List<Vector3Int> route = new List<Vector3Int>();
        private List<Vector3Int> strollCells;
        private System.Func<Vector3Int, bool> avoidWhileStrolling = _ => false;
        private readonly GuestNeedManager needs = new GuestNeedManager();
        private ResortManager resort;
        private Pier pier;
        private CharacterView view;
        private ServiceTicket ticket;
        private PlacedBuilding target;
        private GuestQueueLayout queueLayout;
        private Vector3Int cell;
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

        public void Initialize(ResortManager resortManager, Pier arrivalPier, string needId,
            System.Func<Vector3Int, bool> avoidCells = null)
        {
            resort = resortManager;
            pier = arrivalPier;
            if (avoidCells != null) avoidWhileStrolling = avoidCells;
            view = GetComponent<CharacterView>();

            if (resort == null || string.IsNullOrEmpty(needId))
            {
                enabled = false;
                return;
            }

            cell = resort.WorldToCell(transform.position);
            ResortSorting.Apply(gameObject);
            needs.Set(needId);

            state = GuestState.Arriving;
            initialized = true;
            view.SetState(CharacterState.Rest);
            timer = Time.time + Random.Range(0f, disembarkSpreadSeconds);
            BindFeedback();
        }

        public void Assign(ServiceTicket serviceTicket, PlacedBuilding assignedBuilding, GuestQueueLayout assignedQueue)
        {
            if (!initialized || serviceTicket == null || assignedBuilding == null || assignedQueue == null ||
                RemainingNeeds.Count == 0 || serviceTicket.NeedId != RemainingNeeds[0])
            {
                Leave();
                return;
            }

            ticket = serviceTicket;
            target = assignedBuilding;
            queueLayout = assignedQueue;
            lastSpot = ticket.State == TicketState.Served ? ticket.CompletedSpot : ticket.Spot;
            routeSpot = -1;
            if (!hasReservedCell)
            {
                route.Clear();
                routeIndex = 0;
            }
            BindFeedback();
            if (state != GuestState.Arriving)
                ChangeState(GuestState.MovingToBuilding);
        }

        public void Leave()
        {
            if (!initialized || state == GuestState.MovingToExit || state == GuestState.Leaving)
                return;

            if (!hasReservedCell)
            {
                route.Clear();
                routeIndex = 0;
            }
            ChangeState(GuestState.MovingToExit);
        }

        private void BindFeedback()
        {
            GuestServiceFeedback feedback = GetComponent<GuestServiceFeedback>();
            if (feedback == null) feedback = gameObject.AddComponent<GuestServiceFeedback>();
            feedback.Bind(this, ticket);
        }

        private void OnDestroy()
        {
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
                        ChangeState(ticket != null ? GuestState.MovingToBuilding : GuestState.Strolling);
                    break;
                case GuestState.Strolling:
                    Stroll();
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

        private void Stroll()
        {
            if (routeIndex < route.Count)
            {
                if (!WalkRoute())
                {
                    hasReservedCell = false;
                    route.Clear();
                    routeIndex = 0;
                    timer = Time.time + retrySeconds;
                    view.SetState(CharacterState.Rest);
                }
                else if (routeIndex >= route.Count)
                {
                    timer = Time.time + Random.Range(strollPauseSeconds.x, strollPauseSeconds.y);
                    view.SetState(CharacterState.Rest);
                }
                return;
            }

            if (Time.time < timer)
                return;

            if (strollCells == null)
                strollCells = GuestPaths.StrollTargets(cell, OnPath, strollSteps, avoidWhileStrolling);
            if (strollCells.Count == 0)
            {
                timer = Time.time + retrySeconds;
                return;
            }
            Vector3Int goal = strollCells[Random.Range(0, strollCells.Count)];
            if (goal == cell || !TryFindRoute(goal))
            {
                timer = Time.time + retrySeconds;
                return;
            }

            routeIndex = 1;
            view.SetState(CharacterState.Walk);
        }

        private bool OnPath(Vector3Int candidate) => resort.Paths != null && resort.Paths.Contains(candidate);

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
            if (next != cell && !resort.IsFree(next) && !OnPath(next))
                return false;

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

        private bool TryFindRoute(Vector3Int goal)
            => GuestPaths.TryRoute(cell, goal, OnPath, resort.IsFree, route) && route.Count > 1;
    }
}
