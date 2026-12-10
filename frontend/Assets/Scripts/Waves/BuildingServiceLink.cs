using UnityEngine;

namespace ResortIsland.Waves
{
    [DisallowMultipleComponent]
    public sealed class BuildingServiceLink : MonoBehaviour
    {
        private WaveBuildings buildings;

        public BuildingService Service { get; private set; }

        public void Bind(WaveBuildings waveBuildings, BuildingService service)
        {
            buildings = waveBuildings;
            Service = service;
        }

        public BuildingService Arrive(object identity)
            => buildings != null && Service != null ? buildings.ArriveAt(Service, identity) : null;
    }
}
