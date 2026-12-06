using System;

namespace ResortIsland.Waves
{
    public interface IFinalScreenView
    {
        event Action PlayAgain;
        void Show(FinalSummary summary);
    }
}