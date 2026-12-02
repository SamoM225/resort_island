using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Config;

namespace ResortIsland.Upgrades
{
    /// The building level ladder from the backend config (buildings.levels): seats per level and the
    /// Coins it costs to reach a level. An upgrade changes only the seats; service speed stays (build doc §4.8).
    public class BuildingLevelRules
    {
        private readonly SortedDictionary<int, BuildingLevelConfig> byLevel = new SortedDictionary<int, BuildingLevelConfig>();

        public BuildingLevelRules(IEnumerable<BuildingLevelConfig> levels)
        {
            if (levels == null)
                throw new ArgumentNullException(nameof(levels));

            foreach (BuildingLevelConfig level in levels)
            {
                if (level == null)
                    continue;
                if (level.Capacity < 1)
                    throw new ArgumentException($"Level {level.Level} has no seats.", nameof(levels));
                if (level.UpgradeCost < 0)
                    throw new ArgumentException($"Level {level.Level} has a negative cost.", nameof(levels));
                if (level.ResortValue < 0)
                    throw new ArgumentException($"Level {level.Level} has a negative Resort Value.", nameof(levels));
                if (byLevel.ContainsKey(level.Level))
                    throw new ArgumentException($"Level {level.Level} is in the config twice.", nameof(levels));

                byLevel.Add(level.Level, level);
            }

            if (byLevel.Count == 0)
                throw new ArgumentException("The config has no building levels.", nameof(levels));

            int expected = byLevel.Keys.First();
            foreach (int level in byLevel.Keys)
            {
                if (level != expected)
                    throw new ArgumentException($"Building levels skip level {expected}.", nameof(levels));
                expected++;
            }

            StartLevel = byLevel.Keys.First();
            MaxLevel = byLevel.Keys.Last();
        }

        public int StartLevel { get; }
        public int MaxLevel { get; }

        public int Clamp(int level) => Math.Clamp(level, StartLevel, MaxLevel);

        public bool IsMax(int level) => Clamp(level) >= MaxLevel;

        public int Seats(int level) => byLevel[Clamp(level)].Capacity;

        /// Coins for the next level; 0 at the max level.
        public int NextCost(int level) => IsMax(level) ? 0 : byLevel[Clamp(level) + 1].UpgradeCost;

        /// Resort Value a building adds when it reaches the level.
        public int ResortValue(int level) => byLevel[Clamp(level)].ResortValue;

        public static BuildingLevelRules From(BuildingsConfig buildings)
        {
            if (buildings == null)
                throw new ArgumentNullException(nameof(buildings));

            return new BuildingLevelRules(buildings.Levels ?? new List<BuildingLevelConfig>());
        }
    }
}
