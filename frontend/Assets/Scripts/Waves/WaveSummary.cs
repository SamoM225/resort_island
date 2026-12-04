using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public sealed class WaveSummary
    {
        public const double WentWellQueueSeconds = 1.0;
        public const int MostImprovements = 3;

        private readonly string[] wentWell;
        private readonly NeedImprovement[] improvements;
        private readonly Dictionary<string, int> servedByNeed;

        public WaveSummary(int served, int total, IEnumerable<string> wentWell, IEnumerable<NeedImprovement> improvements, int energy = 0, int resortValue = 0,
            IReadOnlyDictionary<string, int> servedByNeed = null)
        {
            Served = served;
            Total = total;
            Energy = energy;
            ResortValue = resortValue;
            this.wentWell = (wentWell ?? Enumerable.Empty<string>()).ToArray();
            this.improvements = (improvements ?? Enumerable.Empty<NeedImprovement>()).ToArray();
            this.servedByNeed = servedByNeed != null
                ? servedByNeed.ToDictionary(pair => pair.Key, pair => pair.Value)
                : new Dictionary<string, int>();
        }

        public int Served { get; }
        public IReadOnlyDictionary<string, int> ServedByNeed => servedByNeed;
        public int Total { get; }
        public int Energy { get; }
        public int ResortValue { get; }
        public IReadOnlyList<string> WentWell => wentWell;
        public IReadOnlyList<NeedImprovement> Improvements => improvements;
        public IReadOnlyList<string> NeedsImprovement => improvements.Select(improvement => improvement.NeedId).ToArray();

        public string WentWellText => wentWell.Length == 0 ? null : $"{Names(wentWell)} went great!";

        public string ImprovementText => improvements.Length == 0 ? null : string.Join("\n", improvements.Select(improvement => improvement.Text));

        public static WaveSummary From(
            IReadOnlyDictionary<string, List<double>> waits,
            int served,
            int total,
            INeedQueueTimes queueTimes,
            int energy = 0,
            int resortValue = 0)
        {
            if (queueTimes == null)
                throw new ArgumentNullException(nameof(queueTimes));

            var good = new List<string>();
            var candidates = new List<NeedImprovement>();
            var servedByNeed = new Dictionary<string, int>();

            if (waits != null)
            {
                foreach (KeyValuePair<string, List<double>> need in waits.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (need.Value == null || need.Value.Count == 0)
                        continue;

                    servedByNeed[need.Key] = need.Value.Count;

                    double queue = Math.Max(0, queueTimes.QueueSeconds(need.Key));
                    if (queue < WentWellQueueSeconds)
                    {
                        good.Add(need.Key);
                        continue;
                    }

                    double staffed = Math.Min(queue, Math.Max(0, queueTimes.StaffedQueueSeconds(need.Key)));
                    ImprovementReason reason = staffed * 2 > queue ? ImprovementReason.TooSmall : ImprovementReason.NoWorker;
                    candidates.Add(new NeedImprovement(need.Key, queue, reason));
                }
            }

            NeedImprovement[] chosen = candidates
                .OrderByDescending(improvement => improvement.QueueSeconds)
                .ThenBy(improvement => improvement.NeedId, StringComparer.Ordinal)
                .Take(MostImprovements)
                .ToArray();

            return new WaveSummary(served, total, good, chosen, energy, resortValue, servedByNeed);
        }

        private static string Names(string[] needIds)
        {
            var parts = new List<string>();
            for (int i = 0; i < needIds.Length; i++)
            {
                string id = needIds[i];
                if (string.IsNullOrEmpty(id))
                    continue;

                parts.Add(i == 0 ? char.ToUpperInvariant(id[0]) + id.Substring(1) : id.ToLowerInvariant());
            }

            return string.Join(" & ", parts);
        }
    }
}
