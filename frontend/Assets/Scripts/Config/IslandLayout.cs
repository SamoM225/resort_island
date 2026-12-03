using System;
using System.Collections.Generic;
using UnityEngine;
using ResortIsland.Resort;

namespace ResortIsland.Config
{
    /// An area of the island that opens as a whole: the starting area, or one the player unlocks.
    [Serializable]
    public class IslandZone
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [Tooltip("Unlocks id of the zone (the same id as in the unlocks game config). Empty = open from the start.")]
        [SerializeField] private string unlockId;
        [Tooltip("TUNING fallback: the zone becomes available after this wave is completed. The unlocks game config " +
                 "(after_wave) wins when it has the unlock id.")]
        [SerializeField, Min(0)] private int afterWave;
        [Tooltip("TUNING fallback: Coins the zone costs. The unlocks game config (cost) wins when it has the unlock id.")]
        [SerializeField, Min(0)] private int cost;

        public IslandZone() { }

        public IslandZone(string id, string displayName, string unlockId, int afterWave, int cost)
        {
            this.id = id;
            this.displayName = displayName;
            this.unlockId = unlockId;
            this.afterWave = afterWave;
            this.cost = cost;
        }

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? id : displayName;
        public string UnlockId => unlockId;
        public bool IsStarting => string.IsNullOrEmpty(unlockId);
        public int AfterWave => afterWave;
        public int Cost => cost;
    }

    /// A prepared lot for one building: its footprint, the way it faces and the zone it belongs to.
    /// Buildings are built only on sites.
    [Serializable]
    public class BuildingSite
    {
        [SerializeField] private string id;
        [SerializeField] private string zoneId;
        [SerializeField] private BuildingConfig building;
        [Tooltip("Lowest x/y cell of the footprint in the rotation below (centered Grid coordinates).")]
        [SerializeField] private Vector3Int origin;
        [Tooltip("0…3, see BuildingRotation. The entrance should face the plaza.")]
        [SerializeField, Range(0, 3)] private int rotation;

        public BuildingSite() { }

        public BuildingSite(string id, string zoneId, BuildingConfig building, Vector3Int origin, int rotation)
        {
            this.id = id;
            this.zoneId = zoneId;
            this.building = building;
            this.origin = origin;
            this.rotation = rotation;
        }

        public string Id => id;
        public string ZoneId => zoneId;
        public BuildingConfig Building => building;
        public Vector3Int Origin => origin;
        public int Rotation => BuildingRotation.Normalize(rotation);

        public Vector2Int Size => building != null ? BuildingRotation.Size(building.Footprint, Rotation) : Vector2Int.one;

        /// Cell in front of the door: the site's path ends here.
        public Vector3Int Entrance => building != null
            ? BuildingRotation.EntranceCell(origin, building.Footprint, building.Entrance, Rotation)
            : origin;

        public IEnumerable<Vector3Int> Cells()
        {
            Vector2Int size = Size;
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
                yield return new Vector3Int(origin.x + x, origin.y + y, 0);
        }

        public bool Contains(Vector3Int cell)
        {
            Vector2Int size = Size;
            return cell.x >= origin.x && cell.x < origin.x + size.x && cell.y >= origin.y && cell.y < origin.y + size.y;
        }

    }

    /// The designed layout of the island: the plaza the paths start from, the zones and the building
    /// sites in them. IslandGenerator keeps every site on buildable land, ResortManager builds only on sites
    /// and lays the path from the plaza to a site's entrance together with its building.
    [CreateAssetMenu(fileName = "IslandLayout", menuName = "ResortIsland/Config/IslandLayout")]
    public class IslandLayout : ScriptableObject
    {
        public const string ResourcePath = "IslandLayout";

        [Header("Plaza (start of the paths)")]
        [SerializeField] private Vector3Int plazaCenter = Vector3Int.zero;
        [Tooltip("0 = one cell, 1 = 3×3 cells around the centre.")]
        [SerializeField, Min(0)] private int plazaRadius = 1;

        [Header("Zones and sites")]
        [SerializeField] private IslandZone[] zones = new IslandZone[0];
        [SerializeField] private BuildingSite[] sites = new BuildingSite[0];

        [Header("Construction plots (ResortEmpire/Sprites/Buildings/Plot*.png, R0…R3)")]
        [SerializeField] private Sprite[] plot2x2 = new Sprite[4];
        [SerializeField] private Sprite[] plot3x3 = new Sprite[4];

        public Vector3Int PlazaCenter => plazaCenter;
        public int PlazaRadius => plazaRadius;
        public IReadOnlyList<IslandZone> Zones => zones ?? Array.Empty<IslandZone>();
        public IReadOnlyList<BuildingSite> Sites => sites ?? Array.Empty<BuildingSite>();

        /// Sets the layout in code (tests, tools).
        public void Configure(Vector3Int plaza, int radius, IslandZone[] zoneList, BuildingSite[] siteList)
        {
            plazaCenter = plaza;
            plazaRadius = Mathf.Max(0, radius);
            zones = zoneList ?? new IslandZone[0];
            sites = siteList ?? new BuildingSite[0];
        }

        public static IslandLayout LoadDefault() => Resources.Load<IslandLayout>(ResourcePath);

        public IEnumerable<Vector3Int> PlazaCells()
        {
            for (int y = -plazaRadius; y <= plazaRadius; y++)
            for (int x = -plazaRadius; x <= plazaRadius; x++)
                yield return plazaCenter + new Vector3Int(x, y, 0);
        }

        public IslandZone FindZone(string zoneId)
        {
            foreach (IslandZone zone in Zones)
                if (zone != null && zone.Id == zoneId) return zone;
            return null;
        }

        public BuildingSite FindSite(string siteId)
        {
            if (string.IsNullOrEmpty(siteId)) return null;
            foreach (BuildingSite site in Sites)
                if (site != null && site.Id == siteId) return site;
            return null;
        }

        public IEnumerable<BuildingSite> SitesIn(string zoneId)
        {
            foreach (BuildingSite site in Sites)
                if (site != null && site.ZoneId == zoneId) yield return site;
        }

        public IslandZone ZoneOf(BuildingSite site) => site != null ? FindZone(site.ZoneId) : null;

        /// Every cell some site's footprint covers.
        public HashSet<Vector3Int> LotCells()
        {
            var cells = new HashSet<Vector3Int>();
            foreach (BuildingSite site in Sites)
                if (site != null)
                    foreach (Vector3Int cell in site.Cells()) cells.Add(cell);
            return cells;
        }

        /// Cells that must be land: plaza, every lot with a one-cell ring around it (the entrance lies in it).
        public HashSet<Vector3Int> LandCells()
        {
            var cells = new HashSet<Vector3Int>(PlazaCells());
            foreach (BuildingSite site in Sites)
            {
                if (site == null) continue;
                Vector2Int size = site.Size;
                for (int y = -1; y <= size.y; y++)
                for (int x = -1; x <= size.x; x++)
                    cells.Add(site.Origin + new Vector3Int(x, y, 0));
            }
            return cells;
        }

        /// Construction plot sprite for a footprint (2×2 or 3×3) turned like the site; null when there is none.
        public Sprite PlotSprite(Vector2Int footprint, int rotation)
        {
            Sprite[] set = Mathf.Max(footprint.x, footprint.y) <= 2 ? plot2x2 : plot3x3;
            if (set == null || set.Length == 0) return null;
            int index = ((rotation % 4) + 4) % 4;
            return index < set.Length ? set[index] : set[0];
        }

        /// Problems that make the layout unusable: duplicate ids, missing buildings or zones, overlapping
        /// lots, an entrance inside another lot or on the plaza.
        public List<string> Validate()
        {
            var errors = new List<string>();
            var zoneIds = new HashSet<string>();
            foreach (IslandZone zone in Zones)
            {
                if (zone == null || string.IsNullOrEmpty(zone.Id)) { errors.Add("A zone has no id."); continue; }
                if (!zoneIds.Add(zone.Id)) errors.Add("Duplicate zone id " + zone.Id + ".");
            }

            var siteIds = new HashSet<string>();
            var lots = new Dictionary<Vector3Int, string>();
            var plaza = new HashSet<Vector3Int>(PlazaCells());
            foreach (BuildingSite site in Sites)
            {
                if (site == null || string.IsNullOrEmpty(site.Id)) { errors.Add("A site has no id."); continue; }
                if (!siteIds.Add(site.Id)) errors.Add("Duplicate site id " + site.Id + ".");
                if (site.Building == null) errors.Add("Site " + site.Id + " has no building.");
                if (FindZone(site.ZoneId) == null) errors.Add("Site " + site.Id + " is in an unknown zone " + site.ZoneId + ".");
                foreach (Vector3Int cell in site.Cells())
                {
                    if (lots.TryGetValue(cell, out string other)) errors.Add("Sites " + other + " and " + site.Id + " overlap at " + cell + ".");
                    else lots[cell] = site.Id;
                    if (plaza.Contains(cell)) errors.Add("Site " + site.Id + " covers the plaza at " + cell + ".");
                }
            }

            foreach (BuildingSite site in Sites)
            {
                if (site == null || site.Building == null) continue;
                if (lots.TryGetValue(site.Entrance, out string blocking))
                    errors.Add("The entrance of " + site.Id + " lies in site " + blocking + ".");
            }
            return errors;
        }
    }
}
