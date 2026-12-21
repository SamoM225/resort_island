using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ResortIsland.UI
{
    public enum FontWeight
    {
        Bold,
        ExtraBold,
        Black,
        /// Fredoka Bold, the titles and big numbers of the designs.
        Title
    }

    /// Nunito and Fredoka (OFL, Resources/Fonts) as dynamic TMP font assets, made once at runtime. Falls back
    /// to the TMP default font when a file is missing.
    public static class GameFonts
    {
        private static readonly Dictionary<FontWeight, TMP_FontAsset> Cache = new Dictionary<FontWeight, TMP_FontAsset>();

        public static TMP_FontAsset Get(FontWeight weight)
        {
            if (Cache.TryGetValue(weight, out TMP_FontAsset cached) && cached != null) return cached;

            TMP_FontAsset asset = null;
            string file = weight == FontWeight.Title ? "Fredoka-Bold" : "Nunito-" + weight;
            Font font = Resources.Load<Font>("Fonts/" + file);
            if (font != null)
            {
                asset = TMP_FontAsset.CreateFontAsset(font, 64, 6, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,
                    1024, 1024, AtlasPopulationMode.Dynamic);
                if (asset != null) asset.name = file + " (runtime)";
            }
            if (asset == null && weight == FontWeight.Title) asset = Get(FontWeight.Black);
            if (asset == null) asset = TMP_Settings.defaultFontAsset;
            Cache[weight] = asset;
            return asset;
        }
    }
}
