using System;
using System.Collections.Generic;
using ResortIsland.Config;

namespace ResortIsland.Resort
{
    public enum ZoneState
    {
        /// Its gate (a completed wave) is not reached yet.
        Locked,
        /// The gate is reached: the player can buy it (S9). Not bought yet, so its need does not spawn (WR9).
        Available,
        /// A starting zone, or one the player bought: its buildings stand on its sites.
        Purchased
    }

    public enum ZonePurchase
    {
        Bought,
        NotAvailable,
        NotEnoughCoins
    }

    /// The two-step unlock of the island zones: the eligibility gate (a completed wave) makes a zone available,
    /// Coins buy it. Pure rules; ResortManager builds what was bought, AreaUnlockController shows S9.
    public class ZoneProgress
    {
        private readonly IslandLayout layout;
        private readonly Func<string, bool> isBought;
        private readonly Func<GameConfigs> configs;

        /// isBought: the zone's unlock id was bought (Unlocks.Has). configs: the game configs for gates and
        /// prices (null = the layout's fallback values).
        public ZoneProgress(IslandLayout layout, Func<string, bool> isBought, Func<GameConfigs> configs = null)
        {
            this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
            this.isBought = isBought ?? throw new ArgumentNullException(nameof(isBought));
            this.configs = configs ?? (() => null);
        }

        /// The highest wave the player has completed.
        public int WavesCompleted { get; set; }

        public int AfterWave(IslandZone zone) => ZoneTerms.AfterWave(zone, configs());
        public int Cost(IslandZone zone) => ZoneTerms.Cost(zone, configs());

        public ZoneState StateOf(IslandZone zone)
        {
            if (zone == null) return ZoneState.Locked;
            if (zone.IsStarting || isBought(zone.UnlockId)) return ZoneState.Purchased;
            return WavesCompleted >= AfterWave(zone) ? ZoneState.Available : ZoneState.Locked;
        }

        public bool CanAfford(IslandZone zone, int coins) => coins >= Cost(zone);

        /// Checks a purchase; the caller spends the Coins and builds the zone when it returns Bought.
        public ZonePurchase CheckPurchase(IslandZone zone, int coins)
        {
            if (StateOf(zone) != ZoneState.Available) return ZonePurchase.NotAvailable;
            return CanAfford(zone, coins) ? ZonePurchase.Bought : ZonePurchase.NotEnoughCoins;
        }

        /// Zones that are available and whose S9 has not opened by itself yet
        /// (S9 opens for them once, by itself).
        public List<IslandZone> NewlyAvailable(IEnumerable<string> alreadyOffered)
        {
            var offered = new HashSet<string>(alreadyOffered ?? new string[0]);
            var result = new List<IslandZone>();
            foreach (IslandZone zone in layout.Zones)
                if (StateOf(zone) == ZoneState.Available && !offered.Contains(zone.Id))
                    result.Add(zone);
            return result;
        }
    }
}
