namespace ResortIsland.Waves
{
    public interface IGuestSpawner
    {
        void Spawn(WaveArrivalUnit unit, ServiceTicket ticket);
    }
}
