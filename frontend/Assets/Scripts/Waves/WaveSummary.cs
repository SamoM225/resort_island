using System;
using System.Collections.Generic;
using System.Linq;

namespace ResortIsland.Waves
{
    public sealed class WaveSummary
    {
        public const double GoodThreshold = 0.8;

        private readonly string[] wentWell;
        private readonly string[] needsImprovement;
        private readonly Dictionary<string, int> servedByNeed;

        public WaveSummary(int served, int total, IEnumerable<string> wentWell, IEnumerable<string> needsImprovement, int energy = 0, int resortValue = 0,
            IReadOnlyDictionary<string, int> servedByNeed = null)
        {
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

        public string WentWellText => wentWell.Length == 0 ? null : $"{Names(wentWell)} went great!";

        public string ImprovementText => needsImprovement.Length == 0 ? null : $"{Names(needsImprovement)} capacity needs improvement";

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