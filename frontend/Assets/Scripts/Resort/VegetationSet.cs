using System;
using UnityEngine;

namespace ResortIsland.Resort
{
    /// The looks of the island's vegetation (ResortEmpire/Sprites/Decor/Vegetation): every look is a tree
    /// sprite and its cast shadow, cut from the same Decor sheet, so they share the pivot and line up.
    /// Loaded from Resources/IslandVegetation by IslandVegetation.
    [CreateAssetMenu(fileName = "IslandVegetation", menuName = "ResortIsland/Config/IslandVegetation")]
    public sealed class VegetationSet : ScriptableObject
    {
        public const string ResourcePath = "IslandVegetation";

        [Serializable]
        public struct Look
        {
            public Sprite tree;
            public Sprite shadow;
        }

        [SerializeField] private int seed = 4242;
        [SerializeField] private Look[] palms = new Look[0];
        [SerializeField] private Look[] trees = new Look[0];
        [SerializeField] private Look[] bushes = new Look[0];
        [Tooltip("Opacity of the cast shadows (their sprites are already semi-transparent).")]
        [SerializeField, Range(0f, 1f)] private float shadowOpacity = 0.9f;

        [Header("Decor of the fully built island (IslandDecorPlanner)")]
        [Tooltip("Loungers_R0–R3: facing -x, +y, +x, -y.")]
        [SerializeField] private Sprite[] loungers = new Sprite[0];
        [SerializeField] private Sprite[] rocks = new Sprite[0];
        [SerializeField] private Sprite[] torches = new Sprite[0];
        [SerializeField] private Sprite helipad;
        [SerializeField] private Sprite helicopter;
        [Tooltip("Seaplane_R0–R3.")]
        [SerializeField] private Sprite[] seaplanes = new Sprite[0];

        public int Seed => seed;
        public float ShadowOpacity => shadowOpacity;

        public Sprite Helicopter => helicopter;

        /// The sprite of a piece of decor; variant picks the look or facing (wraps around). Null when missing.
        public Sprite DecorSprite(DecorKind kind, int variant)
        {
            switch (kind)
            {
                case DecorKind.Lounger: return Pick(loungers, variant);
                case DecorKind.Rock: return Pick(rocks, variant);
                case DecorKind.Torch: return Pick(torches, variant);
                case DecorKind.Helipad: return helipad;
                case DecorKind.Seaplane: return Pick(seaplanes, variant);
                default: return null;
            }
        }

        private static Sprite Pick(Sprite[] sprites, int variant)
            => sprites == null || sprites.Length == 0 ? null : sprites[((variant % sprites.Length) + sprites.Length) % sprites.Length];

        public static VegetationSet LoadDefault() => Resources.Load<VegetationSet>(ResourcePath);

        public int Count(VegetationKind kind) => LooksOf(kind)?.Length ?? 0;

        /// The look of a kind; variant wraps around. False when the kind has no looks.
        public bool TryGetLook(VegetationKind kind, int variant, out Look look)
        {
            Look[] looks = LooksOf(kind);
            look = default;
            if (looks == null || looks.Length == 0) return false;
            look = looks[((variant % looks.Length) + looks.Length) % looks.Length];
            return look.tree != null;
        }

        private Look[] LooksOf(VegetationKind kind)
        {
            switch (kind)
            {
                case VegetationKind.Palm: return palms;
                case VegetationKind.Tree: return trees;
                default: return bushes;
            }
        }
    }
}
