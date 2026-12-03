using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public enum BottleneckState
    {
        Ok,
        Bottleneck,
        Recovering
    }

    /// The per-need warning states of build doc §4.4, and how long each need spent in BOTTLENECK this
    /// wave (S5 recommends the building whose need was a bottleneck the longest, AC6).
    /// Only the queue of waiting units counts; seated guests are a healthy full building.
    ///   OK → BOTTLENECK: the queue is above the threshold and has not shrunk for hysteresis seconds.
    ///   BOTTLENECK → RECOVERING: the queue shrinks.
    ///   RECOVERING → OK: the queue is at or under the threshold.
    ///   RECOVERING → BOTTLENECK: the queue grows again for hysteresis seconds.
    public class BottleneckTracker
    {
        private class NeedTrack
        {
            public BottleneckState State;
            public int LastQueue;
            // queue size the current "is it growing?" check started from, and for how long it held
            public int WatchFrom = -1;
            public double WatchSeconds;
            public double BottleneckSeconds;
            public double StaffedBottleneckSeconds;
        }

        private readonly int threshold;
        private readonly double hysteresis;
        private readonly Dictionary<string, NeedTrack> needs = new Dictionary<string, NeedTrack>();

        public BottleneckTracker(int threshold, double hysteresisSeconds)
        {
            if (threshold < 0)
                throw new ArgumentOutOfRangeException(nameof(threshold), "The threshold cannot be negative.");
            if (hysteresisSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(hysteresisSeconds), "The hysteresis cannot be negative.");

            this.threshold = threshold;
            hysteresis = hysteresisSeconds;
        }

        public event Action<string, BottleneckState> StateChanged;

        /// One step of the wave: the queue (waiting units) of a need and whether its building has a Worker.
        public void Tick(string needId, int queue, bool staffed, double seconds)
        {
            if (string.IsNullOrEmpty(needId))
                throw new ArgumentException("A need id is required.", nameof(needId));
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");

            if (!needs.TryGetValue(needId, out NeedTrack track))
            {
                track = new NeedTrack();
                needs.Add(needId, track);
            }

            // the time step counts in the state the need was in during it
            if (track.State == BottleneckState.Bottleneck)
            {
                track.BottleneckSeconds += seconds;
                if (staffed) track.StaffedBottleneckSeconds += seconds;
            }

            switch (track.State)
            {
                case BottleneckState.Ok:
                    if (queue > threshold && Grows(track, queue, seconds))
                        Enter(needId, track, BottleneckState.Bottleneck);
                    else if (queue <= threshold)
                        StopWatch(track);
                    break;

                case BottleneckState.Bottleneck:
                    if (queue < track.LastQueue)
                        Enter(needId, track, BottleneckState.Recovering);
                    break;

                case BottleneckState.Recovering:
                    if (queue <= threshold)
                        Enter(needId, track, BottleneckState.Ok);
                    else if (Grows(track, queue, seconds))
                        Enter(needId, track, BottleneckState.Bottleneck);
                    break;
            }

            track.LastQueue = queue;
        }

        // The queue keeps growing (never below where the check started, and bigger now) for the hysteresis.
        private bool Grows(NeedTrack track, int queue, double seconds)
        {
            if (track.WatchFrom < 0 || queue < track.WatchFrom)
            {
                track.WatchFrom = queue;
                track.WatchSeconds = 0;
                return hysteresis <= 0 && queue > track.LastQueue;
            }

            track.WatchSeconds += seconds;
            return track.WatchSeconds >= hysteresis && queue > track.WatchFrom;
        }

        private static void StopWatch(NeedTrack track)
        {
            track.WatchFrom = -1;
            track.WatchSeconds = 0;
        }

        private void Enter(string needId, NeedTrack track, BottleneckState state)
        {
            track.State = state;
            StopWatch(track);
            StateChanged?.Invoke(needId, state);
        }

        public BottleneckState StateOf(string needId)
            => needId != null && needs.TryGetValue(needId, out NeedTrack track) ? track.State : BottleneckState.Ok;

        public double BottleneckSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out NeedTrack track) ? track.BottleneckSeconds : 0;

        /// Part of BottleneckSeconds when the building had a Worker: the seats, not the staff, were short.
        public double StaffedBottleneckSeconds(string needId)
            => needId != null && needs.TryGetValue(needId, out NeedTrack track) ? track.StaffedBottleneckSeconds : 0;

        public IEnumerable<string> Needs => needs.Keys;

        /// A new wave starts from calm.
        public void Reset() => needs.Clear();
    }
}
