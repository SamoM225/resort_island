using System;

namespace ResortIsland.Waves
{
    public enum ImprovementReason
    {
        NoWorker,
        TooSmall
    }

    public sealed class NeedImprovement
    {
        public NeedImprovement(string needId, double queueSeconds, ImprovementReason reason)
        {
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("An improvement is about one need.", nameof(needId));
            if (queueSeconds < 0 || double.IsNaN(queueSeconds))
                throw new ArgumentOutOfRangeException(nameof(queueSeconds), "A queue cannot last a negative time.");

            NeedId = needId;
            QueueSeconds = queueSeconds;
            Reason = reason;
        }

        public string NeedId { get; }
        public double QueueSeconds { get; }
        public ImprovementReason Reason { get; }

        public string Text
        {
            get
            {
                string name = char.ToUpperInvariant(NeedId[0]) + NeedId.Substring(1);
                int seconds = Math.Max(1, (int)Math.Round(QueueSeconds, MidpointRounding.AwayFromZero));
                return Reason == ImprovementReason.NoWorker
                    ? $"{name} queued {seconds} s mostly without a Worker"
                    : $"{name} queued {seconds} s with every seat busy, the building is too small";
            }
        }
    }
}
