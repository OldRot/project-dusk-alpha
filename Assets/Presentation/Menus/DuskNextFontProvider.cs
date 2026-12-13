using TMPro;
using UnityEngine;

namespace DuskPresentation.Menus
{
    /// <summary>
    /// Provides a TMP font asset that covers the Turkish glyphs used by the Dusk Next UI.
    /// The recovered static TMP atlas only contains a partial character set, so a dynamic
    /// font asset is generated from the shipped Liberation Sans source font on demand.
    /// </summary>
    public static class DuskNextFontProvider
    {
        private const string SourceFontResource = "DuskNextFonts/LiberationSans";
        private static TMP_FontAsset runtimeFont;

        public static TMP_FontAsset Font
        {
            get
            {
                if (runtimeFont != null) return runtimeFont;
                runtimeFont = CreateRuntimeFont();
                return runtimeFont != null ? runtimeFont : TMP_Settings.defaultFontAsset;
            }
        }

        /// <summary>True when the runtime generated font asset is in use.</summary>
        public static bool HasRuntimeFont => runtimeFont != null;

        private static TMP_FontAsset CreateRuntimeFont()
        {
            Font source = Resources.Load<Font>(SourceFontResource);
            if (source == null) return null;
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(source);
            if (asset == null) return null;
            asset.name = "DuskNext Runtime Font";
            asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            asset.isMultiAtlasTexturesEnabled = true;
            return asset;
        }
    }
}

