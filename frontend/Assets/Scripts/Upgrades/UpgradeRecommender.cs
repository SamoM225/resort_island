using System;
using System.Collections.Generic;

namespace ResortIsland.Upgrades
{
    /// One building the S5 screen can suggest: its need, level and how long that need was a bottleneck.
    public class UpgradeCandidate
    {
        public UpgradeCandidate(string buildingId, string needId, int level, double bottleneckSeconds, double staffedBottleneckSeconds)
        {
            BuildingId = buildingId;
            NeedId = needId;
            Level = level;
            BottleneckSeconds = Math.Max(0, bottleneckSeconds);
            StaffedBottleneckSeconds = Math.Clamp(staffedBottleneckSeconds, 0, BottleneckSeconds);
        }

        public string BuildingId { get; }
        public string NeedId { get; }
        public int Level { get; }
        public double BottleneckSeconds { get; }
        public double StaffedBottleneckSeconds { get; }
    }

    public enum UpgradeReason
    {
        /// The building had a Worker most of the bottleneck: every seat was busy, more seats fix it.
        SeatsFull,
        /// The queue grew mostly while nobody worked there: more seats let it cope on its own.
        MostlyUnstaffed
    }

    public class UpgradeRecommendation
    {
        public UpgradeRecommendation(UpgradeCandidate candidate, UpgradeReason reason)
        {
            Candidate = candidate;
            Reason = reason;
        }

        public UpgradeCandidate Candidate { get; }
        public UpgradeReason Reason { get; }
        public string BuildingId => Candidate.BuildingId;
        public int BottleneckSecondsRounded => (int)Math.Round(Candidate.BottleneckSeconds);
    }

    /// S5: suggests upgrading the building whose need was in BOTTLENECK the longest this wave (AC6).
    /// A building already at the top level cannot be suggested, so the next longest one is. A wave
    /// without any bottleneck suggests nothing: an upgrade should answer a problem the player saw.
    public static class UpgradeRecommender
    {
        /// Shorter bottlenecks are noise (a queue that blinked over the threshold).
        public const double MinBottleneckSeconds = 1.0;

        public static UpgradeRecommendation Recommend(IEnumerable<UpgradeCandidate> candidates, BuildingLevelRules rules)
        {
            if (candidates == null)
                throw new ArgumentNullException(nameof(candidates));
            if (rules == null)
                throw new ArgumentNullException(nameof(rules));

            UpgradeCandidate best = null;
            foreach (UpgradeCandidate candidate in candidates)
            {
                if (candidate == null || rules.IsMax(candidate.Level))
                    continue;
                if (candidate.BottleneckSeconds < MinBottleneckSeconds)
                    continue;
                // the first in the list wins a tie, so the order of the buildings config decides
                if (best == null || candidate.BottleneckSeconds > best.BottleneckSeconds)
                    best = candidate;
            }

            if (best == null)
                return null;

            UpgradeReason reason = best.StaffedBottleneckSeconds * 2 >= best.BottleneckSeconds
                ? UpgradeReason.SeatsFull
                : UpgradeReason.MostlyUnstaffed;
            return new UpgradeRecommendation(best, reason);
        }
    }
}
