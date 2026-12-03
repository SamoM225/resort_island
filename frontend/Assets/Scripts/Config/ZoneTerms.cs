namespace ResortIsland.Config
{
    /// When a zone opens and what it costs. The unlocks game config (backend, admin panel) is the source of
    /// truth for unlocks it knows; the island layout's values are the fallback for zones it does not have yet.
    public static class ZoneTerms
    {
        /// The wave that has to be completed before the zone can be bought (0 = open from the start).
        public static int AfterWave(IslandZone zone, GameConfigs configs)
        {
            if (zone == null || zone.IsStarting) return 0;
            UnlockConfig unlock = Find(zone.UnlockId, configs);
            return unlock != null ? unlock.AfterWave : zone.AfterWave;
        }

        /// Coins the zone costs (0 for a starting zone).
        public static int Cost(IslandZone zone, GameConfigs configs)
        {
            if (zone == null || zone.IsStarting) return 0;
            UnlockConfig unlock = Find(zone.UnlockId, configs);
            return unlock != null ? unlock.Cost : zone.Cost;
        }

        /// Resort Value the zone adds once it is bought (its price when the config does not know the zone).
        public static int ResortValue(IslandZone zone, GameConfigs configs)
        {
            if (zone == null || zone.IsStarting) return 0;
            UnlockConfig unlock = Find(zone.UnlockId, configs);
            return unlock != null ? unlock.ResortValue : zone.Cost;
        }

        private static UnlockConfig Find(string unlockId, GameConfigs configs)
        {
            if (configs?.Unlocks?.Unlocks == null || string.IsNullOrEmpty(unlockId)) return null;
            foreach (UnlockConfig unlock in configs.Unlocks.Unlocks)
                if (unlock != null && unlock.Id == unlockId) return unlock;
            return null;
        }
    }
}
