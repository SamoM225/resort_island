using UnityEngine;

namespace ResortIsland.UI
{
    /// Full-screen modal screens open right now (Wave Complete, the final screen). The HUD hides its
    /// top row while one is open, so the screen's title is not drawn over the coins and the wave card.
    public static class ModalScreens
    {
        public static int Open { get; private set; }

        public static void Push() => Open++;

        public static void Pop() => Open = Mathf.Max(0, Open - 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnPlay() => Open = 0;
    }
}
