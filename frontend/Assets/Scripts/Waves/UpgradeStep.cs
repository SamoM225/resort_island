using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    /// A screen shown in the UPGRADE step after Wave Complete: S5 (suggested upgrade), and later S9
    /// (area unlock). TryOpen returns false when it has nothing to show; otherwise it calls closed once
    /// the player is done with it.
    public interface IUpgradeStepScreen
    {
        /// Screens open in this order (S5 = 100; an area unlock should follow it, e.g. 200).
        int Order { get; }
        bool TryOpen(Action closed);
    }

    /// The UPGRADE step between Wave Complete and AWAITING_WAVE: opens each registered screen in order,
    /// one at a time, then reports the step done. Hook for other screens: WaveController.UpgradeStep.Add.
    public class UpgradeStep
    {
        private readonly List<IUpgradeStepScreen> screens = new List<IUpgradeStepScreen>();
        private readonly Queue<IUpgradeStepScreen> pending = new Queue<IUpgradeStepScreen>();
        private Action done;

        public bool IsRunning => done != null;

        public void Add(IUpgradeStepScreen screen)
        {
            if (screen == null)
                throw new ArgumentNullException(nameof(screen));
            if (screens.Contains(screen))
                return;

            screens.Add(screen);
            screens.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        public void Remove(IUpgradeStepScreen screen) => screens.Remove(screen);

        /// Runs the screens; onDone is called when the last one closed (at once when none had anything).
        public void Run(Action onDone)
        {
            if (onDone == null)
                throw new ArgumentNullException(nameof(onDone));
            if (IsRunning)
                return;

            done = onDone;
            pending.Clear();
            foreach (IUpgradeStepScreen screen in screens)
                pending.Enqueue(screen);
            OpenNext();
        }

        private void OpenNext()
        {
            while (pending.Count > 0)
            {
                IUpgradeStepScreen screen = pending.Dequeue();
                bool closed = false;
                bool opened = screen.TryOpen(() =>
                {
                    if (closed) return;
                    closed = true;
                    OpenNext();
                });
                if (opened || closed)
                    return;
            }

            Action finished = done;
            done = null;
            finished?.Invoke();
        }
    }
}
