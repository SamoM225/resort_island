using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Characters
{
    public class GuestSpawner : MonoBehaviour, IGuestSpawner
    {
        private const int DisembarkSteps = 2;

        [SerializeField] private ResortManager resort;
        [SerializeField] private IslandGenerator island;
        [SerializeField] private Pier pier;
        [SerializeField] private GameObject[] guestPrefabs;
        [SerializeField, Min(0)] private int keptClearQueueSpots = 8;

        private readonly Dictionary<PlacedBuilding, GuestQueueLayout> queueLayouts = new Dictionary<PlacedBuilding, GuestQueueLayout>();
        private readonly Dictionary<WaveArrivalUnit, GuestAI> waiting = new Dictionary<WaveArrivalUnit, GuestAI>();
        private readonly HashSet<Vector3Int> queueCells = new HashSet<Vector3Int>();
        private int nextPrefab;

        public event Action<GuestAI> GuestSpawned;

        public void Disembark(IReadOnlyList<WaveArrivalUnit> units)
        {
            if (units == null || !CanSpawn())
                return;

            foreach (GuestAI left in waiting.Values)
                if (left != null) left.Leave();
            waiting.Clear();
            queueLayouts.Clear();

            Vector3Int landing = Landing();
            MarkQueueCells(landing);
            List<Vector3Int> cells = NearestCells.Take(GuestPaths.Reachable(landing, OnPath, DisembarkSteps), landing, units.Count);
            for (int i = 0; i < units.Count; i++)
            {
                WaveArrivalUnit unit = units[i];
                if (unit == null || waiting.ContainsKey(unit))
                    continue;

                GuestAI ai = Create(cells[i]);
                ai.Initialize(resort, pier, unit.NeedId, queueCells.Contains);
                waiting.Add(unit, ai);
                GuestSpawned?.Invoke(ai);
            }
        }

        public void Assign(WaveArrivalUnit unit, ServiceTicket ticket)
        {
            if (!CanSpawn())
                return;
            if (unit == null || ticket == null || ticket.NeedId != unit.NeedId)
            {
                Debug.LogError("[GuestSpawner] The arrival unit does not match its service ticket.");
                return;
            }

            PlacedBuilding target = FindTarget(unit.NeedId, ticket.BuildingIndex);
            if (target == null)
            {
                Debug.LogError($"[GuestSpawner] No placed building {ticket.BuildingIndex} serves need \"{unit.NeedId}\".");
                Dismiss(unit);
                return;
            }

            Vector3Int landing = Landing();
            if (!waiting.TryGetValue(unit, out GuestAI ai) || ai == null)
            {
                ai = Create(landing);
                ai.Initialize(resort, pier, unit.NeedId);
                GuestSpawned?.Invoke(ai);
            }
            waiting.Remove(unit);
            ai.Assign(ticket, target, QueueLayoutFor(target, landing));
        }

        public void Dismiss(WaveArrivalUnit unit)
        {
            if (unit == null || !waiting.TryGetValue(unit, out GuestAI ai))
                return;

            waiting.Remove(unit);
            if (ai != null) ai.Leave();
        }

        private void MarkQueueCells(Vector3Int landing)
        {
            queueCells.Clear();
            foreach (PlacedBuilding building in resort.Buildings)
                if (building != null && building.Config != null && building.Config.ServedNeed != null)
                    queueCells.UnionWith(QueueLayoutFor(building, landing).Cells(keptClearQueueSpots));
        }

        private bool CanSpawn()
        {
            if (resort != null && island != null && guestPrefabs != null && guestPrefabs.Length > 0)
                return true;

            Debug.LogError("[GuestSpawner] Resort, Island or guest prefabs are not assigned! Please assign them in the inspector.");
            return false;
        }

        private Vector3Int Landing() => pier != null && pier.HasDock ? pier.Dock.LandingCell : Vector3Int.zero;

        private bool OnPath(Vector3Int cell) => resort.Paths != null && resort.Paths.Contains(cell);

        private GuestAI Create(Vector3Int cell)
        {
            GameObject prefab = guestPrefabs[nextPrefab];
            nextPrefab = (nextPrefab + 1) % guestPrefabs.Length;
            GameObject guest = Instantiate(prefab, resort.CellToWorld(cell), Quaternion.identity, transform);
            ResortSorting.Apply(guest);
            CharacterWander wander = guest.GetComponent<CharacterWander>();
            if (wander != null) wander.enabled = false;
            GuestAI ai = guest.GetComponent<GuestAI>();
            if (ai == null) ai = guest.AddComponent<GuestAI>();
            return ai;
        }

        private PlacedBuilding FindTarget(string needId, int buildingIndex)
        {
            int currentIndex = 0;
            foreach (PlacedBuilding building in resort.Buildings)
                if (building != null && building.Config != null && building.Config.ServedNeed != null &&
                    building.Config.ServedNeed.Id == needId && currentIndex++ == buildingIndex)
                    return building;
            return null;
        }

        private GuestQueueLayout QueueLayoutFor(PlacedBuilding building, Vector3Int landing)
        {
            if (queueLayouts.TryGetValue(building, out GuestQueueLayout layout))
                return layout;

            Vector3Int entrance = building.EntranceCell;
            var approach = new List<Vector3Int>();
            if (!GuestPaths.TryRoute(landing, entrance, OnPath, resort.IsFree, approach))
                approach.Add(entrance);

            Vector2Int footprint = building.Footprint;
            Vector3Int center = building.Cell + new Vector3Int(footprint.x / 2, footprint.y / 2, 0);
            Vector3Int outward = entrance - center;
            layout = new GuestQueueLayout(approach, cell => cell == entrance || OnPath(cell), outward);
            queueLayouts.Add(building, layout);
            return layout;
        }
    }
}
