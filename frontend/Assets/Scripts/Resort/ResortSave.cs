using System;
using System.Collections.Generic;

namespace ResortIsland.Resort
{
    [Serializable]
    public class BuildingSave
    {
        public string instanceId;
        public string buildingId;
        /// IslandLayout site the building stands on (saves with siteLayoutVersion 1+).
        public string siteId;
        public int cellX;
        public int cellY;
        /// 0…3, see BuildingRotation.
        public int rotation;
        /// Upgrade level 1…; 0 = a save from before upgrades, loads as level 1.
        public int level = 1;
    }

    [Serializable]
    public class PathSave
    {
        public int cellX;
        public int cellY;
        /// PathKind (Auto / Manual; the main path is not saved, it comes from the pier).
        public int kind;
        /// Index into ResortSave.buildings of the building a generated path belongs to, -1 = none.
        public int owner = -1;
        public int entry;
        /// PathStyle id; empty = the default style.
        public string style;
        public int level = 1;
    }

    [Serializable]
    public class ResortSave
    {
        public List<BuildingSave> buildings = new List<BuildingSave>();
        public List<string> unlocks = new List<string>();
        public List<PathSave> paths = new List<PathSave>();
        /// False for saves made before paths existed - their paths are generated on load.
        public bool pathsGenerated;
        /// Bit order of PathSave.entry: 0 = old order (1 = -x, 2 = +x, 4 = -y, 8 = +y),
        /// 1 = PathFinder.Directions.
        public int pathMaskVersion;
        /// 0 = generated paths stored the old default style (they take the current default on load).
        public int pathStyleVersion;
        /// 0 = saved before buildings had a rotation and an entrance.
        public int buildingVersion;
        /// 0 = buildings were placed freely (any cell); 1 = buildings stand on IslandLayout sites (siteId).
        /// An older save is moved onto the sites when it is loaded.
        public int siteLayoutVersion;
        /// The highest wave the player has completed: zone gates (after_wave) are checked against it.
        public int wavesCompleted;
        /// Zones whose S9 (New Area Available) already opened by itself; Later keeps them available on the map.
        public List<string> offeredZones = new List<string>();
        /// Needs that have been in a played wave; a need bought later debuts softly (ScriptedWavePlanner).
        public List<string> playedNeeds = new List<string>();
    }

    [Serializable]
    public class BuildingLayoutSave
    {
        public int saveVersion = 1;
        public string savedAtUtc;
        public List<BuildingSave> buildings = new List<BuildingSave>();
    }
}
