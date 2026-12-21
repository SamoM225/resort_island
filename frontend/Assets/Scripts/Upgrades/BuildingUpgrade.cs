using System;
using ResortIsland.Waves;

namespace ResortIsland.Upgrades
{
    public enum UpgradeStatus
    {
        /// The player can upgrade now.
        Available,
        /// Between waves, not at the max level, but the Coins are not enough yet.
        NotEnoughCoins,
        /// The top level of the ladder.
        MaxLevel,
        /// A wave is running: upgrades are not offered at all (WR6).
        NotBetweenWaves
    }

    /// When an upgrade is possible. Upgrades happen only between waves: in AWAITING_WAVE and in the
    /// UPGRADE step after Wave Complete (build doc §5.3.7, WR6).
    public static class BuildingUpgrade
    {
        public static bool IsBetweenWaves(GameState state) => state == GameState.AwaitingWave || state == GameState.Upgrade;

        public static UpgradeStatus Check(BuildingLevelRules rules, int level, int coins, GameState state)
        {
            if (rules == null)
                throw new ArgumentNullException(nameof(rules));

            if (!IsBetweenWaves(state))
                return UpgradeStatus.NotBetweenWaves;
            if (rules.IsMax(level))
                return UpgradeStatus.MaxLevel;
            if (coins < rules.NextCost(level))
                return UpgradeStatus.NotEnoughCoins;
            return UpgradeStatus.Available;
        }

        /// Coins still missing for the next level (0 when affordable or at the max level).
        public static int MissingCoins(BuildingLevelRules rules, int level, int coins)
        {
            if (rules == null)
                throw new ArgumentNullException(nameof(rules));

            return Math.Max(0, rules.NextCost(level) - Math.Max(0, coins));
        }
    }
}
