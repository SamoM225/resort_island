using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    /// <summary>
    /// The score of one wave. During the wave every unit's wait (arrival until seated, service not counted)
    /// is recorded silently; the player never sees it. At the end it gives the satisfaction, rating and coins.
    /// </summary>
    public sealed class WaveScore : IWaveResult
    {
        private readonly WaveRating rating;
        private readonly Dictionary<string, List<double>> waits = new Dictionary<string, List<double>>();
        private readonly Dictionary<string, int> unserved = new Dictionary<string, int>();

        public int Wave { get; }

        public WaveScore(WaveRating rating, int wave)
        {
            this.rating = rating ?? throw new ArgumentNullException(nameof(rating));
            Wave = wave;
        }

        public IReadOnlyDictionary<string, List<double>> Waits => waits;

        public int Units { get; private set; }

        /// <summary>Guests of a wave ended early that were never seated (need id -> count): they rate like the
        /// worst wait, but pay no coins.</summary>
        public IReadOnlyDictionary<string, int> Unserved => unserved;

        /// <summary>Satisfaction 0-1.</summary>
        public double SatisfactionRatio => rating.Satisfaction(RatedWaits());

        /// <summary>Satisfaction in percent, as shown on Wave Complete and logged to analytics.</summary>
        public float Satisfaction => (float)(SatisfactionRatio * 100.0);

        /// <summary>1-5 stars, 6 = Perfect.</summary>
        public int Rating => rating.RatingFor(SatisfactionRatio);

        public bool IsPerfect => Rating == WaveRating.Perfect;

        public int Coins => rating.CoinsFor(Units, Rating);

        /// <summary>Energy the player gets on Claim (energy.drop_by_rating).</summary>
        public int Energy => rating.EnergyFor(Rating);

        public void RecordWait(string needId, double waitSeconds)
        {
            if (!rating.HasNeed(needId))
                throw new ArgumentException($"Need \"{needId}\" is not in the needs config.", nameof(needId));
            if (waitSeconds < 0 || double.IsNaN(waitSeconds))
                throw new ArgumentOutOfRangeException(nameof(waitSeconds), "A wait cannot be negative.");

            if (!waits.TryGetValue(needId, out List<double> needWaits))
            {
                needWaits = new List<double>();
                waits.Add(needId, needWaits);
            }
            needWaits.Add(waitSeconds);
            Units++;
        }

        public bool Rates(string needId) => rating.HasNeed(needId);

        /// <summary>Guests the wave did not serve because the player ended it early.</summary>
        public void RecordUnserved(string needId, int count)
        {
            if (!rating.HasNeed(needId))
                throw new ArgumentException($"Need \"{needId}\" is not in the needs config.", nameof(needId));
            if (count <= 0) return;
            unserved.TryGetValue(needId, out int already);
            unserved[needId] = already + count;
        }

        private IEnumerable<KeyValuePair<string, List<double>>> RatedWaits()
        {
            if (unserved.Count == 0) return waits;
            var all = new Dictionary<string, List<double>>();
            foreach (KeyValuePair<string, List<double>> need in waits)
                all[need.Key] = new List<double>(need.Value);
            foreach (KeyValuePair<string, int> need in unserved)
            {
                if (!all.TryGetValue(need.Key, out List<double> list))
                    all[need.Key] = list = new List<double>();
                for (int i = 0; i < need.Value; i++) list.Add(rating.WorstWait);
            }
            return all;
        }
    }
}
