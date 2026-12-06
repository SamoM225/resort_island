using System;

namespace ResortIsland.Save
{
    [Serializable]
    public class WaveRecordSave
    {
        public int wave;

        public int rating;

        public float satisfaction;

        public int movesBeforeWave;
        public int movesInWave;
    }
}