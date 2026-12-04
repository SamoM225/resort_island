using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public sealed class WaveSummary
    {
        public const double GoodThreshold = 0.8;
        public const double WentWellQueueSeconds = 1.0;
        public const int MostImprovements = 3;

        private readonly string[] wentWell;
        private readonly string[] needsImprovement;
        private readonly Dictionary<string, int> servedByNeed;
        private readonly NeedImprovement[] improvements;

        public WaveSummary(int served, int total, IEnumerable<string> wentWell, IEnumerable<string> needsImprovement, int energy = 0, int resortValue = 0,
            IReadOnlyDictionary<string, int> servedByNeed = null, IEnumerable<NeedImprovement> improvements = null)
        {
            this.improvements = (improvements ?? Enumerable.Empty<NeedImprovement>()).ToArray();
            Served = served;
            Total = total;
            Energy = energy;
            ResortValue = resortValue;
            this.wentWell = (wentWell ?? Enumerable.Empty<string>()).ToArray();
            this.needsImprovement = (needsImprovement ?? Enumerable.Empty<string>()).ToArray();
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
        public IReadOnlyList<string> NeedsImprovement => needsImprovement;
        public IReadOnlyList<NeedImprovement> Improvements => improvements;

        public string WentWellText => wentWell.Length == 0 ? null : $"{Names(wentWell)} went great!";

        public string ImprovementText
        {
            get
            {
                if (improvements.Length > 0)
                    return string.Join("\n", improvements.Select(improvement => improvement.Text));
                return needsImprovement.Length == 0 ? null : $"{Names(needsImprovement)} capacity needs improvement";
            }
        }

        public static WaveSummary FromQueues(
            IReadOnlyDictionary<string, List<double>> waits,
            int served,
            int total,
            Func<string, double> queueSeconds,
            Func<string, double> staffedQueueSeconds,
            int energy = 0,
            int resortValue = 0)
        {
            if (queueSeconds == null)
                throw new ArgumentNullException(nameof(queueSeconds));
            if (staffedQueueSeconds == null)
                throw new ArgumentNullException(nameof(staffedQueueSeconds));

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

                    double queue = Math.Max(0, queueSeconds(need.Key));
                    if (queue < WentWellQueueSeconds)
                    {
                        good.Add(need.Key);
                        continue;
                    }

                    double staffed = Math.Min(queue, Math.Max(0, staffedQueueSeconds(need.Key)));
                    ImprovementReason reason = staffed * 2 > queue ? ImprovementReason.TooSmall : ImprovementReason.NoWorker;
                    candidates.Add(new NeedImprovement(need.Key, queue, reason));
                }
            }

            NeedImprovement[] chosen = candidates
                .OrderByDescending(improvement => improvement.QueueSeconds)
                .ThenBy(improvement => improvement.NeedId, StringComparer.Ordinal)
                .Take(MostImprovements)
                .ToArray();

            return new WaveSummary(served, total, good, chosen.Select(improvement => improvement.NeedId), energy, resortValue, servedByNeed, chosen);
        }

        public static WaveSummary From(
            IReadOnlyDictionary<string, List<double>> waits,
            int served,
            int total,
            Func<double, double> contribution,
            double goodThreshold = GoodThreshold,
            int energy = 0,
            int resortValue = 0)
        {
            if (contribution == null)
                throw new ArgumentNullException(nameof(contribution));

            var good = new List<string>();
            var improve = new List<string>();
            var servedByNeed = new Dictionary<string, int>();

            if (waits != null)
            {
                foreach (KeyValuePair<string, List<double>> need in waits.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                {
                    if (need.Value == null || need.Value.Count == 0)
                        continue;

                    servedByNeed[need.Key] = need.Value.Count;

                    double average = need.Value.Average(wait => contribution(wait));
                    if (average >= goodThreshold)
                        good.Add(need.Key);
                    else
                        improve.Add(need.Key);
                }
            }

            return new WaveSummary(served, total, good, improve, energy, resortValue, servedByNeed);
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