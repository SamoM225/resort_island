using System;
using System.Collections.Generic;

namespace ResortIsland.Analytics
{
    /// upgrade_take_rate = upgrade_taken / upgrade_offered. S5 offers one upgrade after a wave; the player
    /// takes it or skips it. Both events carry the building and the level the upgrade leads to.
    public class UpgradeTakeRateTracker
    {
        public const string OfferedEvent = "upgrade_offered";
        public const string TakenEvent = "upgrade_taken";
        public const string BuildingKey = "building";
        public const string LevelKey = "level";

        private readonly IAnalytics analytics;

        public UpgradeTakeRateTracker(IAnalytics analytics)
        {
            this.analytics = analytics ?? throw new ArgumentNullException(nameof(analytics));
        }

        public void Offered(string buildingId, int level) => analytics.Track(OfferedEvent, Payload(buildingId, level));

        public void Taken(string buildingId, int level) => analytics.Track(TakenEvent, Payload(buildingId, level));

        private static Dictionary<string, object> Payload(string buildingId, int level)
            => new Dictionary<string, object> { [BuildingKey] = buildingId, [LevelKey] = level };
    }
}
