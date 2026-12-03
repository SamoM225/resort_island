using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ResortIsland.UI
{
    /// One size for the whole UI. Every canvas that scales with the screen (the HUD, the upgrade panel,
    /// S5, S9, the scene panels such as Wave Complete) is made Factor times as big as it was designed:
    /// below 1 = smaller, more of the island stays visible. TUNING: on a phone keep body text readable
    /// (24-unit text at 0.7 is about 10 pt in landscape).
    public static class UiScale
    {
        public const float Factor = 0.7f;

        private static readonly HashSet<int> scaled = new HashSet<int>();

        /// Scales a canvas scaler once (its reference resolution is divided by Factor).
        public static void Apply(CanvasScaler scaler)
        {
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return;
            if (!scaled.Add(scaler.GetInstanceID())) return;
            scaler.referenceResolution /= Factor;
        }

        // Canvases that come with the scene; the ones built in code call Apply themselves.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ScaleSceneCanvases()
        {
            foreach (CanvasScaler scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Apply(scaler);
        }
    }
}
