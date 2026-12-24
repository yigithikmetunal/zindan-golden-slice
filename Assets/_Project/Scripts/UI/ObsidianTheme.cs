using TMPro;
using UnityEngine;

namespace Zindan.UI
{
    /// <summary>
    /// Tabletop Grimoire palette: crisp black & espresso fountain-pen ink on warm aged
    /// antique parchment, with crimson wax headings and high-contrast semantic status colors.
    /// </summary>
    public static class ObsidianTheme
    {
        public static readonly Color BgVoid = new Color(0.055f, 0.051f, 0.067f, 1f);            // #0E0D11
        public static readonly Color BgSurface = new Color(0.898f, 0.827f, 0.686f, 0.96f);      // #E5D3AF warm parchment
        public static readonly Color BgElevated = new Color(0.871f, 0.784f, 0.620f, 0.98f);     // #DEC89E
        public static readonly Color ParchmentTint = new Color(1.000f, 1.000f, 1.000f, 0.96f);
        public static readonly Color AccentGold = new Color(0.831f, 0.659f, 0.325f, 1f);        // #D4A853
        public static readonly Color AccentCrimson = new Color(0.659f, 0.141f, 0.165f, 1f);     // #A8242A
        public static readonly Color HeadingAccent = new Color(0.431f, 0.078f, 0.098f, 1f);     // #6E1419 deep wax-crimson ink
        public static readonly Color BorderGold = new Color(0.361f, 0.239f, 0.118f, 0.55f);     // dark antique bronze
        public static readonly Color TextPrimary = new Color(0.067f, 0.043f, 0.027f, 1f);       // #110B07 crisp black ink
        public static readonly Color TextMuted = new Color(0.231f, 0.169f, 0.118f, 1f);         // #3B2B1E dark espresso ink
        public static readonly Color TextOnDark = new Color(0.965f, 0.918f, 0.824f, 1f);        // #F6EAD2 for HP bar & d20 medallion

        // Semantic Status Ink Colors (High Contrast on Warm Parchment)
        public static readonly Color StatusFull = new Color(0.086f, 0.396f, 0.204f, 1f);        // #166534
        public static readonly Color StatusPartial = new Color(0.604f, 0.204f, 0.071f, 1f);     // #9A3412
        public static readonly Color StatusThreat = new Color(0.600f, 0.106f, 0.106f, 1f);      // #991B1B
        public static readonly Color StatusLocked = new Color(0.012f, 0.412f, 0.631f, 1f);      // #0369A1
        public static readonly Color StatusPoison = new Color(0.247f, 0.384f, 0.071f, 1f);      // #3F6212

        private static TMP_FontAsset _cachedFont;

        public static void SetPreferredFont(TMP_FontAsset font)
        {
            if (IsValidFont(font)) _cachedFont = font;
        }

        public static TMP_FontAsset GetCrispFont()
        {
            if (IsValidFont(_cachedFont)) return _cachedFont;

            var persisted = Resources.Load<TMP_FontAsset>("ZindanTurkishSDF");
            if (IsValidFont(persisted))
            {
                _cachedFont = persisted;
                return _cachedFont;
            }

            try
            {
                var def = TMP_Settings.defaultFontAsset;
                if (IsValidFont(def))
                {
                    _cachedFont = def;
                    return _cachedFont;
                }
            }
            catch
            {
                // Ignore if TMP Settings is not yet initialized
            }

            var libSans = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (IsValidFont(libSans))
            {
                _cachedFont = libSans;
                return _cachedFont;
            }

            try
            {
                if (Shader.Find("TextMeshPro/Mobile/Distance Field") != null)
                {
                    var osFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans" }, 32);
                    if (osFont != null)
                    {
                        var dyn = TMP_FontAsset.CreateFontAsset(osFont);
                        if (IsValidFont(dyn))
                        {
                            _cachedFont = dyn;
                            return _cachedFont;
                        }
                    }
                }
            }
            catch
            {
                // Ignore dynamic font creation failures
            }

            return null;
        }

        public static void ApplyCrispFont(TMP_Text label)
        {
            if (label == null) return;
            var font = GetCrispFont();
            if (IsValidFont(font))
            {
                label.font = font;
            }
        }

        private static bool IsValidFont(TMP_FontAsset font)
        {
            return font != null && font.material != null;
        }
    }
}
