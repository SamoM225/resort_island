using System;
using System.Collections.Generic;
using System.Globalization;

namespace ResortIsland.UI
{
    /// <summary>
    /// Frame times of the last seconds for checking the frame rate and the response on a device (SCRUM-153):
    /// frames per second, the slowest frame, the hitches (frames slower than HitchSeconds) and the time from
    /// the last tap to the frame that shows its effect. Plain C#, fed by PerfOverlay.
    /// </summary>
    public sealed class FrameStats
    {
        /// A frame slower than this is visible as a hitch (two frames at 30 fps would be 66 ms).
        public const double HitchSeconds = 0.05;
        /// The response the requirements allow for any action (tap → visible effect).
        public const double ResponseLimitSeconds = 0.4;

        private readonly double windowSeconds;
        private readonly Queue<double> frames = new Queue<double>();
        private double total;

        public FrameStats(double windowSeconds)
        {
            if (windowSeconds <= 0 || double.IsNaN(windowSeconds))
                throw new ArgumentOutOfRangeException(nameof(windowSeconds), "The window must be above 0 s.");
            this.windowSeconds = windowSeconds;
        }

        public int Frames => frames.Count;
        public double FramesPerSecond => total > 0 ? frames.Count / total : 0.0;
        public double SlowestSeconds { get; private set; }
        public int Hitches { get; private set; }
        /// Tap → the end of the frame that shows its effect, of the last tap; null before the first one.
        public double? LastResponseSeconds { get; private set; }
        /// The slowest response since the start (or the last Reset).
        public double SlowestResponseSeconds { get; private set; }

        /// One frame took this long (unscaled time, a paused game still renders).
        public void AddFrame(double seconds)
        {
            if (seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
                return;

            frames.Enqueue(seconds);
            total += seconds;
            while (frames.Count > 1 && total - frames.Peek() >= windowSeconds)
                total -= frames.Dequeue();

            SlowestSeconds = 0;
            Hitches = 0;
            foreach (double frame in frames)
            {
                if (frame > SlowestSeconds) SlowestSeconds = frame;
                if (frame > HitchSeconds) Hitches++;
            }
        }

        public void AddResponse(double seconds)
        {
            if (seconds < 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
                return;

            LastResponseSeconds = seconds;
            if (seconds > SlowestResponseSeconds) SlowestResponseSeconds = seconds;
        }

        public void Reset()
        {
            frames.Clear();
            total = 0;
            SlowestSeconds = 0;
            Hitches = 0;
            LastResponseSeconds = null;
            SlowestResponseSeconds = 0;
        }

        /// "30 fps · max 41 ms · 0 hitches · tap 52 ms" (the overlay and the log).
        public string Summary()
        {
            string text = string.Format(CultureInfo.InvariantCulture, "{0:0} fps · max {1:0} ms · {2} hitch{3}",
                FramesPerSecond, SlowestSeconds * 1000.0, Hitches, Hitches == 1 ? string.Empty : "es");
            if (LastResponseSeconds.HasValue)
                text += string.Format(CultureInfo.InvariantCulture, " · tap {0:0} ms (max {1:0})",
                    LastResponseSeconds.Value * 1000.0, SlowestResponseSeconds * 1000.0);
            return text;
        }

        /// Whether the window meets the requirements: at least minFps and no response over 400 ms.
        public bool Meets(int minFps) => FramesPerSecond + 0.5 >= minFps && SlowestResponseSeconds <= ResponseLimitSeconds;
    }
}
