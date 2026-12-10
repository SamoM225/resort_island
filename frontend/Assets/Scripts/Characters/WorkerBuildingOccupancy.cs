using System.Collections.Generic;
using UnityEngine;

namespace ResortIsland.Characters
{
    public sealed class WorkerBuildingOccupancy : MonoBehaviour
    {
        private readonly HashSet<WorkerAI> workers = new HashSet<WorkerAI>();

        public int Occupancy
        {
            get
            {
                RemoveDestroyedWorkers();
                return workers.Count;
            }
        }

        public bool IsOccupied => Occupancy > 0;

        public bool TryOccupy(WorkerAI worker)
        {
            if (worker == null) return false;
            RemoveDestroyedWorkers();
            if (workers.Contains(worker)) return true;
            if (workers.Count > 0) return false;
            return workers.Add(worker);
        }

        public void Release(WorkerAI worker)
        {
            if (worker != null) workers.Remove(worker);
        }

        private void RemoveDestroyedWorkers()
        {
            workers.RemoveWhere(worker => worker == null);
        }
    }
}
