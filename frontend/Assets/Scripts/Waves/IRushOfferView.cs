using System;

namespace ResortIsland.Waves
{
    public interface IRushOfferView
    {
        event Action MoveWorkerChosen;
        event Action UseEnergyChosen;
        event Action IgnoreChosen;
        void Show(string buildingName, int guests, int energyCost);
        void Hide();
    }
}
