using System;

namespace ResortIsland.Waves
{
    public sealed class NeedToasts : IDisposable
    {
        private readonly INeedStates states;
        private readonly Action<string> show;

        public NeedToasts(INeedStates states, Action<string> show)
        {
            this.states = states ?? throw new ArgumentNullException(nameof(states));
            this.show = show ?? throw new ArgumentNullException(nameof(show));

            states.Changed += OnChanged;
        }

        public void Dispose()
        {
            states.Changed -= OnChanged;
        }

        private void OnChanged(string needId, NeedState from, NeedState to)
        {
            string name = NeedTexts.DisplayName(needId);

            if (to == NeedState.Bottleneck)
                show(NeedTexts.QueueGrowingToast(name));
            else if (to == NeedState.Recovering)
                show(NeedTexts.CatchingUpToast(name));
        }
    }
}