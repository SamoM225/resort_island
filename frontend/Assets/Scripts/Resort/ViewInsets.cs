namespace ResortIsland.Resort
{
    /// How much of the screen the UI covers right now, as a share of the screen width (0..1).
    /// A panel sets it every frame it is shown; CameraController moves the view so the island
    /// stays in the part of the screen that is still free.
    public static class ViewInsets
    {
        /// Share of the screen width covered from the right edge.
        public static float Right { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetOnPlay() => Right = 0f;
    }
}
