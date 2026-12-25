using System;
using System.Collections.Generic;

namespace ResortIsland.Waves
{
    public static class RushWorkerChoice
    {
        public const int NoBuilding = -1;

        public static int Best(IReadOnlyList<(bool OnBreak, int Waiting)> workers)
        {
            if (workers == null)
                throw new ArgumentNullException(nameof(workers));

            int best = -1;
            for (int i = 0; i < workers.Count; i++)
                if (!workers[i].OnBreak && (best < 0 || workers[i].Waiting < workers[best].Waiting))
                    best = i;
            return best;
        }
    }
}
