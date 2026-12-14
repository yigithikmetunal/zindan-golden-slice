using TMPro;
using UnityEngine;

namespace Zindan.UI
{
    /// <summary>
    /// High-contrast Obsidian & Crimson design tokens and null-safe crisp TMP_FontAsset resolver
    /// supporting full Turkish glyphs without throwing even before TMP Settings initialize.
    /// </summary>
    public static class ObsidianTheme
    {
        public static readonly Color BgVoid = new Color(0.055f, 0.051f, 0.067f, 1f);         // #0E0D11
        public static readonly Color BgSurface = new Color(0.055f, 0.051f, 0.067f, 0.88f);   // rgba(14,13,17,0.88)
        public static readonly Color BgElevated = new Color(0.118f, 0.106f, 0.149f, 0.96f);  // #1E1B26
        public static readonly Color AccentGold = new Color(0.784f, 0.608f, 0.235f, 1f);     // #C89B3C
        public static readonly Color AccentCrimson = new Color(0.722f, 0.161f, 0.184f, 1f);  // #B8292F
        public static readonly Color BorderGold = new Color(0.784f, 0.608f, 0.235f, 0.36f);
        public static readonly Color TextPrimary = new Color(0.902f, 0.882f, 0.839f, 1f);    // #E6E1D6
        public static readonly Color TextMuted = new Color(0.604f, 0.576f, 0.525f, 1f);      // #9A9386

        // Semantic Status Colors
        public static readonly Color StatusFull = new Color(0.180f, 0.545f, 0.341f, 1f);     // #2E8B57 Emerald
        public static readonly Color StatusPartial = new Color(0.851f, 0.467f, 0.024f, 1f);  // #D97706 Amber
        public static readonly Color StatusThreat = new Color(0.863f, 0.149f, 0.149f, 1f);   // #DC2626 Crimson
        public static readonly Color StatusLocked = new Color(0.220f, 0.741f, 0.973f, 1f);   // #38BDF8 Ice Blue
        public static readonly Color StatusPoison = new Color(0.518f, 0.800f, 0.086f, 1f);   // #84CC16 Acid Green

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
