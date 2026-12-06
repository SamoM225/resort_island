using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Save;

namespace ResortIsland.Waves
{
    public sealed class WaveHistory
    {
        private readonly List<WaveRecordSave> records;

        public WaveHistory(List<WaveRecordSave> records = null)
        {
            this.records = records ?? new List<WaveRecordSave>();
        }

        public IReadOnlyList<WaveRecordSave> Records => records;

        public int Count => records.Count;

        public double AverageSatisfaction => records.Count == 0 ? 0.0 : records.Average(record => (double)record.satisfaction);

        public int TotalMovesBeforeWave => records.Sum(record => record.movesBeforeWave);

        public int TotalMovesInWave => records.Sum(record => record.movesInWave);

        public void Record(int wave, int rating, float satisfactionPercent, int movesBeforeWave, int movesInWave)
        {
            if (wave < 1)
                throw new ArgumentOutOfRangeException(nameof(wave), "Waves start at 1.");

            records.RemoveAll(record => record.wave == wave);
            records.Add(new WaveRecordSave
            {
                wave = wave,
                rating = rating,
                satisfaction = Math.Clamp(satisfactionPercent, 0f, 100f),
                movesBeforeWave = Math.Max(0, movesBeforeWave),
                movesInWave = Math.Max(0, movesInWave)
            });
            records.Sort((a, b) => a.wave.CompareTo(b.wave));
        }

        public void Clear() => records.Clear();
    }
}