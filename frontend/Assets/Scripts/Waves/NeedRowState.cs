namespace ResortIsland.Waves
{
    public class NeedRowState
    {
        public NeedRowState(string name, int served, int total, int queue, NeedState? state = null, string needId = null)
        {
            Name = name;
            Served = served;
            Total = total;
            Queue = queue;
            State = state;
            NeedId = needId;
        }

        public string Name { get; }
        public int Served { get; }
        public int Total { get; }
        public int Queue { get; }

        public NeedState? State { get; }

        /// Id of the need (rooms, food ...); null in old callers.
        public string NeedId { get; }
    }
}