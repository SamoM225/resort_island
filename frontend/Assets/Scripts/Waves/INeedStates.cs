using System;

namespace ResortIsland.Waves
{
    public interface INeedStates
    {
        event Action<string, NeedState, NeedState> Changed;
        NeedState? StateOf(string needId);
    }
}