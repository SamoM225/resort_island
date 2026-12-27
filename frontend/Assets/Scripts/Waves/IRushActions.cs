namespace ResortIsland.Waves
{
    public interface IRushActions
    {
        string BuildingName(RushTarget target);
        int EnergyCost { get; }
        string MoveWorkerTo(RushTarget target);
        string UseEnergy(RushTarget target);
    }
}
