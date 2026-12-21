using UnityEngine;
using ResortIsland.Config;

namespace ResortIsland.Resort
{

    public class BuildingDebug : MonoBehaviour
    {
        [SerializeField] private ResortManager resort;
        [Tooltip("Id of a building site in the island layout (Resources/IslandLayout).")]
        [SerializeField] private string siteId = "pool_terrace";

        [ContextMenu("Build on site")]
        private void BuildOnSite()
        {
            if (resort == null || !resort.IsReady)
            {
                Debug.LogWarning("Najprv spusti Play a vyplň pole Resort.");
                return;
            }
            BuildingSite site = resort.Layout != null ? resort.Layout.FindSite(siteId) : null;
            if (site == null)
            {
                Debug.LogWarning("Stavenisko " + siteId + " v layoute ostrova nie je.");
                return;
            }
            resort.TryBuildOnSite(site);
        }
    }
}
