namespace ResortIsland.Waves
{
    public interface INeedQueueTimes
    {
        double QueueSeconds(string needId);
        double StaffedQueueSeconds(string needId);
    }

    public class NoQueueTimes : INeedQueueTimes
    {
        public double QueueSeconds(string needId) => 0;

        public double StaffedQueueSeconds(string needId) => 0;
    }
}
