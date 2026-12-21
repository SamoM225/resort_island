using System.Collections.Generic;
using ResortIsland.Save;

namespace ResortIsland.Waves
{
    public sealed class FinalSummary
    {
        public FinalSummary(int resortValue, double averageSatisfaction, int movesBeforeWave, int movesInWave, IReadOnlyList<WaveRecordSave> waves)
        {
            ResortValue = resortValue;
            AverageSatisfaction = averageSatisfaction;
            MovesBeforeWave = movesBeforeWave;
            MovesInWave = movesInWave;
            Waves = waves ?? new List<WaveRecordSave>();
        }

        public int ResortValue { get; }

        public double AverageSatisfaction { get; }

        public int MovesBeforeWave { get; }
        public int MovesInWave { get; }

        public IReadOnlyList<WaveRecordSave> Waves { get; }

        public static FinalSummary From(WaveHistory history, int resortValue)
        {
            return new FinalSummary(
                resortValue,
                history.AverageSatisfaction,
                history.TotalMovesBeforeWave,
                history.TotalMovesInWave,
                new List<WaveRecordSave>(history.Records));
        }
    }
}