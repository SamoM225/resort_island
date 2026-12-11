using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Resort;
using ResortIsland.Waves;

namespace ResortIsland.Characters
{
    public class GuestSpawner : MonoBehaviour, IGuestSpawner
    {
        [SerializeField] private ResortManager resort;
        [SerializeField] private IslandGenerator island;
        [SerializeField] private Pier pier;
        [SerializeField] private GameObject[] guestPrefabs;

        private readonly Dictionary<PlacedBuilding, GuestQueueLayout> queueLayouts = new Dictionary<PlacedBuilding, GuestQueueLayout>();
        private int nextPrefab;

        public event Action<GuestAI> GuestSpawned;

        public void Spawn(WaveArrivalUnit unit, ServiceTicket ticket)
        {
            if (resort == null || island == null || guestPrefabs == null || guestPrefabs.Length == 0)
            {
                Debug.LogError("[GuestSpawner] Resort, Island or guest prefabs are not assigned! Please assign them in the inspector.");
                return;
            }
            if (unit == null || ticket == null || ticket.NeedId != unit.NeedId)
            {
                Debug.LogError("[GuestSpawner] The arrival unit does not match its service ticket.");
                return;
            }

            PlacedBuilding target = FindTarget(unit.NeedId, ticket.BuildingIndex);
            if (target == null)
            {
                Debug.LogError($"[GuestSpawner] No placed building {ticket.BuildingIndex} serves need \"{unit.NeedId}\".");
                return;
            }

            Vector3Int landing = pier != null && pier.HasDock ? pier.Dock.LandingCell : Vector3Int.zero;
            List<Vector3Int> cells = NearestCells.Take(FreeCells(), landing, 1);
            Vector3Int spawnCell = cells.Count > 0 ? cells[0] : landing;
            GameObject prefab = guestPrefabs[nextPrefab];
            nextPrefab = (nextPrefab + 1) % guestPrefabs.Length;
            GameObject guest = Instantiate(prefab, resort.CellToWorld(spawnCell), Quaternion.identity, transform);
            ResortSorting.Apply(guest);
            CharacterWander wander = guest.GetComponent<CharacterWander>();
            if (wander != null) wander.enabled = false;
            GuestAI ai = guest.GetComponent<GuestAI>();
            if (ai == null) ai = guest.AddComponent<GuestAI>();
            ai.Initialize(resort, pier, unit.NeedId, ticket, target, QueueLayoutFor(target, landing));
            GuestSpawned?.Invoke(ai);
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

            PathNetwork paths = resort.Paths;
            bool OnPath(Vector3Int cell) => paths != null && paths.Contains(cell);
            bool Walkable(Vector3Int cell) => cell == landing || OnPath(cell) || resort.IsFree(cell);
            var approach = new List<Vector3Int>();
            bool found = PathFinder.TryFind(new[] { landing }, Walkable,
                cell => cell == building.EntranceCell, approach, OnPath,
                PathFinder.StepCost, PathFinder.ExistingPathStepCost, PathFinder.TurnCost);
            if (!found)
                approach.Add(building.EntranceCell);

            Vector2Int footprint = building.Footprint;
            Vector3Int center = building.Cell + new Vector3Int(footprint.x / 2, footprint.y / 2, 0);
            Vector3Int outward = building.EntranceCell - center;
            layout = new GuestQueueLayout(approach, Walkable, outward);
            queueLayouts.Add(building, layout);
            return layout;
        }

        private IEnumerable<Vector3Int> FreeCells()
        {
            foreach (TileData tile in island.Tiles)
            {
                Vector3Int cell = new Vector3Int(tile.x - island.MapWidth / 2, tile.y - island.MapHeight / 2, 0);
                if (tile.isLand && resort.IsFree(cell) && !GuestAI.OccupiesCell(resort, cell))
                    yield return cell;
            }
        }
    }
}
