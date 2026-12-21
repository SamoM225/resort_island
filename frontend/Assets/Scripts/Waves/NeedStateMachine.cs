using System;

namespace ResortIsland.Waves
{
    public class NeedStateMachine
    {
        private readonly int threshold;
        private readonly double hysteresis;
        private int lastQueue;
        private int growthFrom = -1;
        private double growthSeconds;

        public NeedStateMachine(int threshold, double hysteresisSeconds, bool unlocked)
        {
            if (threshold < 0)
                throw new ArgumentOutOfRangeException(nameof(threshold), "The threshold cannot be negative.");
            if (hysteresisSeconds < 0 || double.IsNaN(hysteresisSeconds) || double.IsInfinity(hysteresisSeconds))
                throw new ArgumentOutOfRangeException(nameof(hysteresisSeconds), "The hysteresis must be a finite, non-negative time.");

            this.threshold = threshold;
            hysteresis = hysteresisSeconds;
            State = unlocked ? NeedState.Ok : NeedState.Locked;
        }

        public NeedState State { get; private set; }

        public event Action<NeedState, NeedState> Changed;

        public void Unlock()
        {
            if (State == NeedState.Locked)
                Enter(NeedState.Ok);
        }

        public void Tick(int queue, int seated, bool arrivalsClosed, double seconds)
        {
            if (queue < 0)
                throw new ArgumentOutOfRangeException(nameof(queue), "A queue cannot be negative.");
            if (seated < 0)
                throw new ArgumentOutOfRangeException(nameof(seated), "Seated guests cannot be negative.");
            if (seconds < 0 || double.IsNaN(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Time cannot go back.");

            bool served = arrivalsClosed && queue == 0 && seated == 0;
            switch (State)
            {
                case NeedState.Ok:
                    if (Overloaded(queue, seconds))
                        Enter(NeedState.Bottleneck);
                    else if (served)
                        Enter(NeedState.Satisfied);
                    break;
                case NeedState.Bottleneck:
                    if (queue < lastQueue)
                        Enter(NeedState.Recovering);
                    break;
                case NeedState.Recovering:
                    if (served)
                        Enter(NeedState.Satisfied);
                    else if (queue <= threshold)
                        Enter(NeedState.Ok);
                    else if (Overloaded(queue, seconds))
                        Enter(NeedState.Bottleneck);
                    break;
            }

            lastQueue = queue;
        }

        private bool Overloaded(int queue, double seconds)
        {
            if (queue <= threshold || queue < lastQueue)
            {
                StopGrowth();
                return false;
            }

            if (growthFrom < 0)
            {
                growthFrom = queue;
                growthSeconds = 0;
            }
            else
            {
                growthSeconds += seconds;
            }

            return growthSeconds >= hysteresis && queue > growthFrom;
        }

        private void StopGrowth()
        {
            growthFrom = -1;
            growthSeconds = 0;
        }

        private void Enter(NeedState state)
        {
            NeedState previous = State;
            State = state;
            StopGrowth();
            Changed?.Invoke(previous, state);
        }
    }
}
