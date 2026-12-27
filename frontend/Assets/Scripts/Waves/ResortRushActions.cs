using System;
using System.Collections.Generic;
using System.Linq;
using ResortIsland.Characters;
using ResortIsland.Resort;
using UnityEngine;

namespace ResortIsland.Waves
{
    public sealed class ResortRushActions : IRushActions
    {
        private readonly ResortManager resort;
        private readonly Func<IEnumerable<(PlacedBuilding Building, string NeedId, int Index)>> islandBuildings;
        private readonly WaveBuildings buildings;
        private readonly BuildingBoosts boosts;

        public ResortRushActions(ResortManager resort,
            Func<IEnumerable<(PlacedBuilding Building, string NeedId, int Index)>> islandBuildings,
            WaveBuildings buildings, BuildingBoosts boosts)
        {
            this.resort = resort != null ? resort : throw new ArgumentNullException(nameof(resort));
            this.islandBuildings = islandBuildings ?? throw new ArgumentNullException(nameof(islandBuildings));
            this.buildings = buildings ?? throw new ArgumentNullException(nameof(buildings));
            this.boosts = boosts;
        }

        public int EnergyCost => boosts != null ? boosts.Cost : 0;

        public string BuildingName(RushTarget target)
        {
            PlacedBuilding building = Find(target);
            return building != null && building.Config != null
                ? GuestNeedsModel.BuildingName(building.Config.Id)
                : GuestNeedsModel.BuildingName(target?.NeedId);
        }

        public string MoveWorkerTo(RushTarget target)
        {
            PlacedBuilding building = Find(target);
            if (building == null)
                return "That building is gone";
            if (resort.WorkerAt(building) != null)
                return BuildingName(target) + " already has a worker";

            var workers = new List<WorkerAI>();
            var candidates = new List<(bool OnBreak, int Waiting)>();
            foreach (GameObject workerObject in resort.Workers)
            {
                WorkerAI worker = workerObject != null ? workerObject.GetComponent<WorkerAI>() : null;
                if (worker == null) continue;
                workers.Add(worker);
                candidates.Add((worker.IsOnBreak, WaitingAt(worker.AssignedBuilding)));
            }

            int best = RushWorkerChoice.Best(candidates);
            if (best < 0)
                return "No worker is free right now";
            return resort.MoveWorker(workers[best], building) ? null : "The worker cannot go there";
        }

        public string UseEnergy(RushTarget target)
        {
            if (boosts == null || target == null)
                return BuildingBoosts.MessageFor(BoostResult.NotDuringWave);

            BoostResult result = boosts.TryBoost(target.NeedId, target.Index);
            return result == BoostResult.Boosted ? null : BuildingBoosts.MessageFor(result) ?? "Speed up is not available";
        }

        private int WaitingAt(PlacedBuilding building)
        {
            if (building == null)
                return RushWorkerChoice.NoBuilding;

            foreach ((PlacedBuilding placed, string needId, int index) in islandBuildings())
                if (placed == building && index < buildings.CountFor(needId))
                    return buildings.ServiceFor(needId, index).Waiting;
            return RushWorkerChoice.NoBuilding;
        }

        private PlacedBuilding Find(RushTarget target)
            => target == null
                ? null
                : islandBuildings().Where(entry => entry.NeedId == target.NeedId && entry.Index == target.Index)
                    .Select(entry => entry.Building)
                    .FirstOrDefault(building => building != null);
    }
}
