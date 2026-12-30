using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Save;

namespace ResortIsland.Waves
{
    /// One orange "Next time" row of S4 Wave Complete: a need that queued, how long, and why.
    public sealed class NextTimeRow
    {
        public string NeedId;
        /// "Drinks · long queue for 14 s"
        public string Title;
        /// "Mostly without a Worker" or "Every seat busy, upgrade the Beach Bar"
        public string Cause;
        public ImprovementReason Reason;
    }

    /// Texts of S4 Wave Complete: the needs that went great, the "Next time" rows and the served bar.
    public static class WaveCompleteTexts
    {
        /// The card has room for this many "Next time" rows; the longest queues are shown.
        public const int MostNextTimeRows = 2;

        private static readonly string[] NeedOrder = { "rooms", "food", "drinks", "relax", "ocean_view" };

        /// Needs that (almost) never queued, in the game's order.
        public static IReadOnlyList<string> WentGreat(WaveSummary summary)
        {
            if (summary == null) return Array.Empty<string>();
            return summary.WentWell
                .Where(need => !string.IsNullOrEmpty(need))
                .Distinct()
                .OrderBy(Order)
                .ThenBy(need => need, StringComparer.Ordinal)
                .ToArray();
        }

        /// The longest queues first (the summary already orders them), at most MostNextTimeRows.
        public static IReadOnlyList<NextTimeRow> NextTime(WaveSummary summary)
        {
            if (summary == null) return Array.Empty<NextTimeRow>();
            return summary.Improvements
                .Where(improvement => !string.IsNullOrEmpty(improvement.NeedId))
                .Take(MostNextTimeRows)
                .Select(improvement => new NextTimeRow
                {
                    NeedId = improvement.NeedId,
                    Title = $"{GuestNeedsModel.NeedName(improvement.NeedId)} · long queue for {Seconds(improvement.QueueSeconds)} s",
                    Cause = improvement.Reason == ImprovementReason.NoWorker
                        ? "Mostly without a Worker"
                        : $"Every seat busy, upgrade the {BuildingFor(improvement.NeedId)}",
                    Reason = improvement.Reason
                })
                .ToArray();
        }

        /// Width of the "Guests served" bar, 0–1.
        public static float ServedShare(WaveSummary summary)
        {
            if (summary == null || summary.Total <= 0) return 0f;
            return Math.Max(0f, Math.Min(1f, summary.Served / (float)summary.Total));
        }

        /// The building that serves a need, as the player knows it.
        public static string BuildingFor(string needId)
        {
            switch (needId)
            {
                case "rooms": return "Reception";
                case "food": return "Restaurant";
                case "drinks": return "Beach Bar";
                case "relax": return "Pool";
                case "ocean_view": return "Bungalows";
                default: return GuestNeedsModel.NeedName(needId) + " building";
            }
        }

        private static int Seconds(double seconds) => Math.Max(1, (int)Math.Round(seconds, MidpointRounding.AwayFromZero));

        private static int Order(string need)
        {
            int index = Array.IndexOf(NeedOrder, need);
            return index < 0 ? NeedOrder.Length : index;
        }
    }

    /// Texts of S8 Game Complete.
    public static class GameCompleteTexts
    {
        public static string WavesDone(int waveCount) => $"All {Math.Max(0, waveCount)} waves done";

        public static int PerfectCount(IEnumerable<WaveRecordSave> waves)
            => waves?.Count(wave => wave != null && wave.rating >= WaveRating.Perfect) ?? 0;

        /// Stars lit on a wave row (a Perfect wave shows the PERFECT badge instead).
        public static int Stars(int rating) => Math.Max(0, Math.Min(5, rating));
    }
}
