using System;
using System.Linq;

namespace ResortIsland.Waves
{
    public sealed class NeedStatesSource : INeedStates
    {
        private readonly NeedStates states;

        public NeedStatesSource(NeedStates states)
        {
            this.states = states ?? throw new ArgumentNullException(nameof(states));
        }

        public event Action<string, NeedState, NeedState> Changed
        {
            add { states.Changed += value; }
            remove { states.Changed -= value; }
        }

        public NeedState? StateOf(string needId)
        {
            if (needId == null || !states.Needs.Contains(needId))
                return null;

            return states.StateOf(needId);
        }
    }
}