using System;
using System.Collections.Generic;
using UnityEngine;
using Zindan.Core;

namespace Zindan.UI
{
    [Serializable]
    public sealed class PortraitEntry
    {
        public string portraitId;
        public CharacterClassType classType;
        public Sprite sprite;
    }

    /// <summary>
    /// Maps portrait IDs (e.g. "warrior_01", "bard_02") to high-resolution hero sprites
    /// loaded from Assets/_Project/Art/Portraits/Heroes/, falling back to clean crisp procedural
    /// gothic portraits whenever an external PNG has not yet been dropped in.
    /// </summary>
    public sealed class PortraitCatalog : MonoBehaviour
    {
        [SerializeField] private List<PortraitEntry> entries = new List<PortraitEntry>();
        private readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        public void SetEntries(List<PortraitEntry> list)
        {
            entries = list ?? new List<PortraitEntry>();
            _cache.Clear();
        }

        public Sprite GetPortrait(string portraitId, CharacterClassType classType)
        {
            string key = string.IsNullOrWhiteSpace(portraitId)
                ? ClassDefinitionCatalog.GetDefaultPortraitId(classType, 0)
                : portraitId.Trim();

            if (_cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e != null && string.Equals(e.portraitId, key, StringComparison.OrdinalIgnoreCase) && e.sprite != null)
                {
                    _cache[key] = e.sprite;
                    return e.sprite;
                }
            }

            var generated = BuildFallbackPortrait(key, classType);
            _cache[key] = generated;
            return generated;
        }

        private static Sprite BuildFallbackPortrait(string portraitId, CharacterClassType classType)
        {
            const int w = 256, h = 320;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var def = ClassDefinitionCatalog.Get(classType);
            Color accent = ColorUtility.TryParseHtmlString(def.AccentHex, out Color ac) ? ac : new Color(0.78f, 0.61f, 0.24f);
            bool alt = portraitId.EndsWith("02", StringComparison.OrdinalIgnoreCase);
            Color bgTop = new Color(0.08f, 0.07f, 0.10f, 1f);
            Color bgBot = Color.Lerp(new Color(0.04f, 0.03f, 0.05f, 1f), accent, alt ? 0.26f : 0.18f);
            Color sil = new Color(0.07f, 0.06f, 0.08f, 1f);
            Color rim = Color.Lerp(accent, new Color(0.95f, 0.88f, 0.72f), 0.30f);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float glow = Mathf.Exp(-Vector2.SqrMagnitude(new Vector2((nx - 0.5f) * 2f, (ny - 0.62f) * 1.8f)) * 1.4f);
                    Color c = Color.Lerp(bgBot, bgTop, ny) + accent * (glow * 0.22f);

                    float dx = (nx - 0.5f) * 2f;
                    float dy = ny;
                    bool head = Vector2.Distance(new Vector2(dx, (dy - 0.62f) * 1.35f), Vector2.zero) < (alt ? 0.28f : 0.31f);
                    bool shoulders = Mathf.Abs(dx) < (0.72f - Mathf.Max(0f, dy - 0.10f) * 1.0f) && dy < 0.48f;
                    bool hoodOrHelm = classType == CharacterClassType.Rogue || classType == CharacterClassType.Mage
                        ? (Mathf.Abs(dx) < 0.42f && dy > 0.54f && dy < 0.88f && Vector2.Distance(new Vector2(dx, (dy - 0.64f) * 1.15f), Vector2.zero) < 0.39f)
                        : false;

                    if (head || shoulders || hoodOrHelm)
                    {
                        float rimFactor = Mathf.Clamp01(Mathf.Abs(dx) * 1.2f);
                        c = Color.Lerp(sil, rim, Mathf.Pow(rimFactor, 3.0f) * 0.68f);
                        // Subtle glowing eye line on alt silhouette
                        if (Mathf.Abs(dy - 0.63f) < 0.014f && Mathf.Abs(dx) > 0.05f && Mathf.Abs(dx) < 0.16f)
                            c = Color.Lerp(accent, Color.white, 0.45f);
                    }

                    // Gold hairline border
                    int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    if (edge < 4) c = new Color(0.78f, 0.61f, 0.24f, 0.85f);

                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
