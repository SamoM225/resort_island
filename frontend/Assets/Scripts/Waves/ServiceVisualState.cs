using System;

namespace ResortIsland.Waves
{
    public readonly struct BuildingQueueVisualState
    {
        public BuildingQueueVisualState(int seated, int capacity, int waiting)
        {
            Capacity = Math.Max(0, capacity);
            Seated = Math.Min(Capacity, Math.Max(0, seated));
            Waiting = Math.Max(0, waiting);
        }

        public int Seated { get; }
        public int Capacity { get; }
        public int Waiting { get; }
        public string SeatsLabel => $"{Seated}/{Capacity}";
        public string QueueLabel => $"Queue {Waiting}";
    }

    public static class GuestServiceVisualState
    {
        public const double LongWaitSeconds = 10.0;

        public static float ProgressFill(double progress)
            => (float)Math.Max(0.0, Math.Min(1.0, progress));

        public static bool ShowProgressRing(bool receivingService, bool hasProgress)
            => receivingService && hasProgress;

        public static bool ShowWaitingBubble(double waitedSeconds, bool actuallyWaiting)
            => actuallyWaiting && waitedSeconds > LongWaitSeconds;
    }
}
