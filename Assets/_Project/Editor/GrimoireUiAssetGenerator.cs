using System.IO;
using UnityEditor;
using UnityEngine;
using Zindan.UI;

namespace Zindan.Editor
{
    /// <summary>
    /// Generates high-resolution, hand-textured Tabletop Grimoire UI sprites into
    /// Assets/_Project/Art/UI/Grimoire/ and registers them in Resources/GrimoireUiSprites.asset.
    /// </summary>
    public static class GrimoireUiAssetGenerator
    {
        private const string OutDir = "Assets/_Project/Art/UI/Grimoire";
        private const string ResourcesDir = "Assets/_Project/Resources";
        private const string RegistryAssetPath = ResourcesDir + "/GrimoireUiSprites.asset";

        [MenuItem("Tools/Zindan/Rebuild Grimoire UI Art")]
        public static void RebuildFromMenu()
        {
            var registry = GenerateAll();
            Debug.Log($"[Zindan] Grimoire UI art rebuilt and saved at {RegistryAssetPath} (d6Faces={registry.d6Faces.Length}).");
        }

        public static GrimoireUiSprites GenerateAll()
        {
            if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);
            if (!Directory.Exists(ResourcesDir)) Directory.CreateDirectory(ResourcesDir);

            Sprite parchment = GenerateCharredParchment(OutDir + "/grimoire_parchment_panel.png", 512, 512, 52, true);
            Sprite compactCard = GenerateCharredParchment(OutDir + "/grimoire_card_compact.png", 256, 256, 30, false);
            Sprite buttonBanner = GenerateButtonBanner(OutDir + "/grimoire_button.png", 512, 128);
            Sprite slimPill = GenerateSlimPill(OutDir + "/grimoire_pill.png", 256, 64);
            Sprite hpFrame = GenerateHpBarFrame(OutDir + "/grimoire_hp_frame.png", 256, 36);
            Sprite waxSeal = GenerateWaxSeal(OutDir + "/grimoire_wax_seal.png", 192);
            Sprite clockDial = GenerateClockDial(OutDir + "/grimoire_clock_dial.png", 256);
            Sprite clockFill = GenerateClockFill(OutDir + "/grimoire_clock_fill.png", 256);
            Sprite d20Medallion = GenerateD20Medallion(OutDir + "/grimoire_d20_medallion.png", 256);

            Sprite[] d6Faces = new Sprite[6];
            for (int v = 1; v <= 6; v++)
            {
                d6Faces[v - 1] = GenerateD6Face($"{OutDir}/grimoire_d6_{v}.png", 128, v);
            }

            Sprite crestWarrior = GenerateClassCrest(OutDir + "/grimoire_crest_warrior.png", 128, 0);
            Sprite crestMage = GenerateClassCrest(OutDir + "/grimoire_crest_mage.png", 128, 1);
            Sprite crestScout = GenerateClassCrest(OutDir + "/grimoire_crest_scout.png", 128, 2);
            Sprite crestAlchemist = GenerateClassCrest(OutDir + "/grimoire_crest_alchemist.png", 128, 3);
            Sprite crestBard = GenerateClassCrest(OutDir + "/grimoire_crest_bard.png", 128, 4);
            Sprite crestRogue = GenerateClassCrest(OutDir + "/grimoire_crest_rogue.png", 128, 5);

            var registry = AssetDatabase.LoadAssetAtPath<GrimoireUiSprites>(RegistryAssetPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<GrimoireUiSprites>();
                AssetDatabase.CreateAsset(registry, RegistryAssetPath);
            }

            registry.parchmentPanel = parchment;
            registry.compactCard = compactCard;
            registry.buttonBanner = buttonBanner;
            registry.slimPill = slimPill;
            registry.hpBarFrame = hpFrame;
            registry.waxSeal = waxSeal;
            registry.clockDial = clockDial;
            registry.clockFill = clockFill;
            registry.d20Medallion = d20Medallion;
            registry.d6Faces = d6Faces;
            registry.crestWarrior = crestWarrior;
            registry.crestMage = crestMage;
            registry.crestScout = crestScout;
            registry.crestAlchemist = crestAlchemist;
            registry.crestBard = crestBard;
            registry.crestRogue = crestRogue;

            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return registry;
        }

        // ======================== 9-SLICED CHARRED PARCHMENT ========================

        private static Sprite GenerateCharredParchment(string path, int w, int h, int border, bool ornateCorners)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color baseLight = Hex("#E5D3AF");
            Color baseDark = Hex("#C9AE7E");
            Color sootEdge = Hex("#1C1009");
            Color emberTint = Hex("#7A4522");
            Color gold = Hex("#5C3D1E");

            float seedX = ornateCorners ? 11.3f : 43.7f;
            float seedY = ornateCorners ? 27.1f : 19.4f;

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float edgeDistX = Mathf.Min(x, w - 1 - x);
                    float edgeDistY = Mathf.Min(y, h - 1 - y);
                    float edgeDist = Mathf.Min(edgeDistX, edgeDistY);

                    // Irregular torn/charred outer contour
                    float angleNoise =
                        Mathf.PerlinNoise(nx * 14f + seedX, ny * 14f + seedY) * 0.6f +
                        Mathf.PerlinNoise(nx * 32f + seedY, ny * 32f + seedX) * 0.4f;
                    float raggedMargin = (ornateCorners ? 6f : 3f) + angleNoise * (ornateCorners ? 11f : 6f);

                    // Soft corner chamfer
                    float cornerDist = CornerRadiusDist(x, y, w, h, ornateCorners ? 24f : 14f);
                    float alpha = Mathf.Clamp01((edgeDist - raggedMargin + 3.5f) * 0.45f) * Mathf.Clamp01(1f - cornerDist * 0.25f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Multi-octave parchment fiber grain
                    float f1 = Mathf.PerlinNoise(nx * 6f + seedX, ny * 6f + seedY);
                    float f2 = Mathf.PerlinNoise(nx * 19f + seedY, ny * 19f + seedX);
                    float f3 = Mathf.PerlinNoise(nx * 46f + seedX * 0.5f, ny * 46f + seedY * 0.5f);
                    float fiber = f1 * 0.50f + f2 * 0.30f + f3 * 0.20f;

                    // Radial warm center glow tapering into dark soot border
                    float radial = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.5f, 0.52f));
                    Color col = Color.Lerp(baseLight, baseDark, Mathf.Clamp01(radial * 1.15f + (fiber - 0.5f) * 0.45f));

                    // Warm subtle fiber veins
                    col = Color.Lerp(col, baseLight * 1.18f, Mathf.Clamp01((f2 - 0.56f) * 1.6f));

                    // Charred soot & faint scorch glow near outer edges
                    float scorchBand = 1f - Mathf.Clamp01((edgeDist - raggedMargin) / (ornateCorners ? 28f : 18f));
                    col = Color.Lerp(col, emberTint, scorchBand * 0.26f);
                    col = Color.Lerp(col, sootEdge, Mathf.Pow(scorchBand, 1.8f) * 0.85f);

                    // Fine recessed antique-gold double border inside the 9-slice margin
                    float bOuter = ornateCorners ? 28f : 15f;
                    float bInner = ornateCorners ? 34f : 20f;
                    bool onOuterLine = Mathf.Abs(edgeDist - bOuter) < (ornateCorners ? 1.5f : 1.1f) && edgeDistX >= bOuter - 1f && edgeDistY >= bOuter - 1f;
                    bool onInnerLine = ornateCorners && Mathf.Abs(edgeDist - bInner) < 0.85f && edgeDistX >= bInner - 1f && edgeDistY >= bInner - 1f;
                    if (onOuterLine) col = Color.Lerp(col, gold, 0.72f);
                    else if (onInnerLine) col = Color.Lerp(col, gold, 0.38f);

                    // Diamond corner ornaments on full parchment sheet
                    if (ornateCorners)
                    {
                        float dCorner = DiamondCornerSignal(x, y, w, h, bOuter + 3f, 8.5f);
                        if (dCorner > 0f) col = Color.Lerp(col, gold, dCorner * 0.88f);
                    }
                    else
                    {
                        // Subtle vellum stitch dashes on hero cards
                        float dStitch = Mathf.Abs(edgeDist - 10f);
                        if (dStitch < 0.9f && (((x + y) / 6) % 2 == 0))
                            col = Color.Lerp(col, gold, 0.32f);
                    }

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, new Vector4(border, border, border, border));
        }

        private static Sprite GenerateButtonBanner(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color topCol = Hex("#DEC89E");
            Color botCol = Hex("#C2A574");
            Color edgeDark = Hex("#4B2E19");
            Color gold = Hex("#63421E");

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float edgeX = Mathf.Min(x, w - 1 - x);
                    float edgeY = Mathf.Min(y, h - 1 - y);
                    float edge = Mathf.Min(edgeX, edgeY);

                    float corner = CornerRadiusDist(x, y, w, h, 14f);
                    float alpha = Mathf.Clamp01((edge - 2f) * 0.7f) * Mathf.Clamp01(1f - corner * 0.35f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float grain = Mathf.PerlinNoise(nx * 18f + 7f, ny * 8f + 3f) * 0.65f +
                                  Mathf.PerlinNoise(nx * 44f + 2f, ny * 20f + 9f) * 0.35f;
                    Color col = Color.Lerp(botCol, topCol, ny);
                    col = Color.Lerp(col, topCol * 1.25f, (grain - 0.5f) * 0.45f);

                    float rimDark = 1f - Mathf.Clamp01((edge - 3f) / 14f);
                    col = Color.Lerp(col, edgeDark, rimDark * 0.55f);

                    // Top warm bevel highlight
                    if (Mathf.Abs(y - (h - 9f)) < 1.2f && edgeX > 12f)
                        col = Color.Lerp(col, new Color(1f, 0.92f, 0.76f), 0.16f);

                    // Antique brass frame line
                    if (Mathf.Abs(edge - 6.5f) < 1.35f)
                        col = Color.Lerp(col, gold, 0.74f);

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, new Vector4(36, 24, 36, 24));
        }

        private static Sprite GenerateSlimPill(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color fillTop = Hex("#DFC9A0");
            Color fillBot = Hex("#C3A676");
            Color gold = Hex("#5C3D1E");

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float sd = RoundedBoxSdf(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 4f, h * 0.5f - 4f, 12f);
                    float alpha = Mathf.Clamp01(-sd * 0.75f + 0.5f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float n = Mathf.PerlinNoise(nx * 14f + 5f, ny * 8f + 1f);
                    Color col = Color.Lerp(fillBot, fillTop, ny) * Mathf.Lerp(0.92f, 1.08f, n);
                    if (Mathf.Abs(sd + 2.2f) < 1.2f) col = Color.Lerp(col, gold, 0.78f);
                    col.a = alpha * 0.96f;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, new Vector4(24, 16, 24, 16));
        }

        private static Sprite GenerateHpBarFrame(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color bronze = Hex("#A98142");
            Color dark = Hex("#1B1410");

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sd = RoundedBoxSdf(x - w * 0.5f, y - h * 0.5f, w * 0.5f - 2f, h * 0.5f - 2f, 6f);
                    bool inBorder = sd <= 0.5f && sd >= -4.5f;
                    if (!inBorder)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float t = Mathf.Clamp01((y / (float)(h - 1)));
                    Color c = Color.Lerp(dark, bronze, 0.55f + t * 0.45f);
                    c.a = Mathf.Clamp01(1f - Mathf.Abs(sd + 2f) * 0.25f);
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, new Vector4(14, 10, 14, 10));
        }

        // ======================== WAX SEAL, DIAL & D20 ========================

        private static Sprite GenerateWaxSeal(string path, int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Color crimsonCore = Hex("#9E1F25");
            Color crimsonBright = Hex("#D13B3E");
            Color crimsonDeep = Hex("#4B0E12");
            Color goldHint = Hex("#E2BE74");

            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    // Sculpted organic wax edge wobble
                    float wobble = 0.055f * Mathf.Sin(ang * 5f + 0.6f) + 0.035f * Mathf.Sin(ang * 9f - 0.8f) +
                                   (Mathf.PerlinNoise(dx * 3f + 4f, dy * 3f + 4f) - 0.5f) * 0.08f;
                    float outerR = 0.88f + wobble;
                    float alpha = Mathf.Clamp01((outerR - r) * 28f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // 3D glossy wax shading from upper-left light
                    float light = Mathf.Clamp01(0.55f + (-dx * 0.42f + dy * 0.48f));
                    Color col = Color.Lerp(crimsonDeep, crimsonCore, light);

                    // Raised thick outer wax lip
                    float rim = Mathf.Exp(-Mathf.Pow((r - (outerR - 0.14f)) / 0.10f, 2f));
                    col = Color.Lerp(col, crimsonBright, rim * (0.40f + light * 0.42f));

                    // Recessed inner stamp ring
                    float innerGroove = Mathf.Abs(r - 0.56f);
                    if (innerGroove < 0.038f)
                        col = Color.Lerp(col, crimsonDeep, 0.72f);

                    // Embossed 4-point grimoire star sigil inside the seal
                    if (r < 0.48f)
                    {
                        float star = Mathf.Max(
                            Mathf.Clamp01(1f - (Mathf.Abs(dx) * 3.8f + Mathf.Abs(dy) * 0.9f)),
                            Mathf.Clamp01(1f - (Mathf.Abs(dy) * 3.8f + Mathf.Abs(dx) * 0.9f)));
                        float coreDot = Mathf.Clamp01(1f - r * 7.5f);
                        float sigil = Mathf.Clamp01(Mathf.Max(star, coreDot));
                        col = Color.Lerp(col, Color.Lerp(crimsonBright, goldHint, 0.25f), sigil * 0.65f);
                    }

                    // Specular gloss spot
                    float spec = Mathf.Exp(-Vector2.SqrMagnitude(new Vector2(dx + 0.30f, dy - 0.30f)) * 18f);
                    col = Color.Lerp(col, new Color(1f, 0.78f, 0.72f), spec * 0.34f);

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        private static Sprite GenerateClockDial(string path, int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Color brass = Hex("#C89B49");
            Color brassDark = Hex("#4B3619");
            Color obsidian = Hex("#14100E");

            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    float outerA = Mathf.Clamp01((0.97f - r) * 32f);
                    if (outerA <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float light = Mathf.Clamp01(0.55f + (-dx * 0.35f + dy * 0.45f));
                    Color col = Color.Lerp(obsidian, brassDark, 0.25f);

                    // Outer engraved brass bezel
                    if (r >= 0.78f)
                    {
                        col = Color.Lerp(brassDark, brass, light);
                        if (Mathf.Abs(r - 0.94f) < 0.025f || Mathf.Abs(r - 0.80f) < 0.02f)
                            col = Color.Lerp(col, Color.white * 0.95f, 0.18f);
                    }
                    else if (r >= 0.50f)
                    {
                        // Inner track recess for the crimson radial fill
                        col = new Color(0.08f, 0.06f, 0.06f, 0.94f);
                    }
                    else
                    {
                        // Inner brass hub & dark obsidian center
                        col = r > 0.44f ? Color.Lerp(brassDark, brass, light) : obsidian;
                    }

                    // 4 crisp quadrant divider lines (12, 3, 6, 9 o'clock)
                    float crossX = Mathf.Abs(dx);
                    float crossY = Mathf.Abs(dy);
                    bool onCross = (crossX < 0.036f || crossY < 0.036f) && r >= 0.46f && r <= 0.82f;
                    if (onCross) col = Color.Lerp(obsidian, brass, 0.65f);

                    // Subtle rune ticks around outer bezel
                    float tick = Mathf.Abs(Mathf.Sin(ang * 8f));
                    if (tick > 0.96f && r > 0.83f && r < 0.91f)
                        col = Color.Lerp(col, brassDark, 0.65f);

                    col.a = outerA;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        private static Sprite GenerateClockFill(string path, int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float outerA = Mathf.Clamp01((0.77f - r) * 32f);
                    float innerA = Mathf.Clamp01((r - 0.50f) * 32f);
                    float a = Mathf.Min(outerA, innerA);
                    if (a <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Subtle glow gradient across wedge ring
                    float rimGlow = 1f - Mathf.Abs(r - 0.635f) / 0.14f;
                    Color col = Color.Lerp(new Color(0.85f, 0.85f, 0.85f, 1f), Color.white, Mathf.Clamp01(rimGlow));
                    col.a = a;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        private static Sprite GenerateD20Medallion(string path, int sz)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Color obsidian = Hex("#1A1514");
            Color obsidianHi = Hex("#2B221E");
            Color brass = Hex("#D4A853");
            Color brassDark = Hex("#5E4420");

            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx) + Mathf.PI * 0.5f;

                    // Regular hexagon SDF (pointy top)
                    float hexR = 0.84f / Mathf.Cos(Mathf.Repeat(ang + Mathf.PI / 6f, Mathf.PI / 3f) - Mathf.PI / 6f);
                    float alpha = Mathf.Clamp01((hexR - r) * 28f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    float light = Mathf.Clamp01(0.55f + (-dx * 0.3f + dy * 0.45f));
                    Color col = Color.Lerp(obsidian, obsidianHi, light);

                    // Inner triangle facets of an icosahedron silhouette
                    float innerTriR = 0.54f / Mathf.Cos(Mathf.Repeat(ang + Mathf.PI / 3f, 2f * Mathf.PI / 3f) - Mathf.PI / 3f);
                    bool outerEdge = Mathf.Abs(hexR - r) < 0.065f;
                    bool innerEdge = Mathf.Abs(innerTriR - r) < 0.03f && r < hexR - 0.04f;
                    bool spoke = Mathf.Abs(Mathf.Sin(ang * 3f)) < 0.055f && r > innerTriR * 0.9f && r < hexR - 0.03f;

                    if (outerEdge) col = Color.Lerp(brassDark, brass, light);
                    else if (innerEdge || spoke) col = Color.Lerp(col, brass, 0.55f);

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        // ======================== CARVED BONE D6 FACES (1..6) ========================

        private static Sprite GenerateD6Face(string path, int sz, int value)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Color boneLight = Hex("#EFE4CC");
            Color boneMid = Hex("#D8C6A2");
            Color boneShadow = Hex("#8E7752");
            Color rimBronze = Hex("#4B361E");
            Color pipInk = Hex("#1D1410");

            Vector2[] pips = GetPipCoordinates(value);

            for (int y = 0; y < sz; y++)
            {
                float ny = y / (float)(sz - 1);
                for (int x = 0; x < sz; x++)
                {
                    float nx = x / (float)(sz - 1);
                    float sd = RoundedBoxSdf(x - (sz - 1) * 0.5f, y - (sz - 1) * 0.5f, sz * 0.5f - 6f, sz * 0.5f - 6f, 20f);
                    float alpha = Mathf.Clamp01(-sd * 0.7f + 0.5f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    // Aged bone gradient + light grain
                    float grain = Mathf.PerlinNoise(nx * 10f + value * 3.1f, ny * 10f + value * 1.7f);
                    float diag = Mathf.Clamp01((1f - nx) * 0.45f + ny * 0.65f);
                    Color col = Color.Lerp(boneMid, boneLight, diag);
                    col = Color.Lerp(col, boneShadow, Mathf.Clamp01((grain - 0.55f) * 0.75f));

                    // Rounded dark-bronze carved bevel
                    if (sd > -7f)
                        col = Color.Lerp(col, rimBronze, Mathf.Clamp01((sd + 7f) / 7f) * 0.85f);
                    else if (sd > -12f)
                        col = Color.Lerp(col, boneShadow, 0.35f);

                    // Recessed inked pips
                    for (int i = 0; i < pips.Length; i++)
                    {
                        float d = Vector2.Distance(new Vector2(nx, ny), pips[i]);
                        if (d < 0.092f)
                        {
                            float pit = Mathf.Clamp01((0.092f - d) * 28f);
                            Color pCol = d < 0.072f ? pipInk : boneShadow;
                            col = Color.Lerp(col, pCol, pit);
                        }
                    }

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        private static Vector2[] GetPipCoordinates(int value)
        {
            const float L = 0.28f, M = 0.50f, R = 0.72f;
            switch (value)
            {
                case 1: return new[] { new Vector2(M, M) };
                case 2: return new[] { new Vector2(L, R), new Vector2(R, L) };
                case 3: return new[] { new Vector2(L, R), new Vector2(M, M), new Vector2(R, L) };
                case 4: return new[] { new Vector2(L, L), new Vector2(L, R), new Vector2(R, L), new Vector2(R, R) };
                case 5: return new[] { new Vector2(L, L), new Vector2(L, R), new Vector2(M, M), new Vector2(R, L), new Vector2(R, R) };
                default: return new[] { new Vector2(L, L), new Vector2(L, M), new Vector2(L, R), new Vector2(R, L), new Vector2(R, M), new Vector2(R, R) };
            }
        }

        // ======================== CIRCULAR CLASS CRESTS ========================

        private static Sprite GenerateClassCrest(string path, int sz, int kind)
        {
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            Color obsidian = Hex("#161210");
            Color brass = Hex("#D4A853");
            Color brassDark = Hex("#5D441E");
            Color iconAccent = kind == 0 ? Hex("#C8413E")
                : kind == 1 ? Hex("#5CA8E6")
                : kind == 2 ? Hex("#B9B08A")
                : kind == 3 ? Hex("#84CC16")
                : kind == 4 ? Hex("#E0A84C")
                : Hex("#9B6BFF");

            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((0.95f - r) * 24f);
                    if (alpha <= 0.004f)
                    {
                        tex.SetPixel(x, y, Color.clear);
                        continue;
                    }

                    Color col = Color.Lerp(obsidian, brassDark, r * 0.35f);
                    if (r >= 0.78f)
                        col = Color.Lerp(brassDark, brass, 0.55f + dy * 0.35f);
                    else
                    {
                        bool drawIcon = false;
                        if (kind == 0) // Warrior: vertical blade + crossguard
                            drawIcon = (Mathf.Abs(dx) < 0.08f && dy > -0.46f && dy < 0.52f) || (Mathf.Abs(dy + 0.16f) < 0.07f && Mathf.Abs(dx) < 0.34f);
                        else if (kind == 1) // Mage: arcane 4-point star
                            drawIcon = (Mathf.Abs(dx) * 3.0f + Mathf.Abs(dy) * 0.85f) < 0.72f || (Mathf.Abs(dy) * 3.0f + Mathf.Abs(dx) * 0.85f) < 0.72f;
                        else if (kind == 2) // Scout: diagonal arrow
                            drawIcon = Mathf.Abs(dx - dy) < 0.07f && r < 0.50f || (dx > 0.15f && dy > 0.15f && (Mathf.Abs(dx - 0.38f) < 0.07f || Mathf.Abs(dy - 0.38f) < 0.07f) && r < 0.58f);
                        else if (kind == 3) // Alchemist: flask silhouette
                            drawIcon = (Vector2.Distance(new Vector2(dx, dy + 0.18f), Vector2.zero) < 0.30f) || (Mathf.Abs(dx) < 0.11f && dy >= 0.05f && dy < 0.44f);
                        else if (kind == 4) // Bard: lyre / crescent strings
                            drawIcon = (Mathf.Abs(r - 0.36f) < 0.08f && dy > -0.35f) || (Mathf.Abs(dx) < 0.04f && dy > -0.20f && dy < 0.35f) || (Mathf.Abs(dx - 0.14f) < 0.035f && dy > -0.15f && dy < 0.32f) || (Mathf.Abs(dx + 0.14f) < 0.035f && dy > -0.15f && dy < 0.32f);
                        else // Rogue: crossed twin daggers
                            drawIcon = (Mathf.Abs(dx - dy) < 0.065f && r < 0.48f) || (Mathf.Abs(dx + dy) < 0.065f && r < 0.48f);

                        if (drawIcon) col = Color.Lerp(iconAccent, brass, 0.35f);
                    }

                    col.a = alpha;
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return SaveSprite(tex, path, 100f, Vector4.zero);
        }

        // ======================== MATH & IMPORT HELPERS ========================

        private static float RoundedBoxSdf(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - bx + r;
            float qy = Mathf.Abs(py) - by + r;
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float CornerRadiusDist(int x, int y, int w, int h, float radius)
        {
            float cx = x < radius ? radius : x > w - 1 - radius ? w - 1 - radius : x;
            float cy = y < radius ? radius : y > h - 1 - radius ? h - 1 - radius : y;
            return Mathf.Max(0f, Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - radius);
        }

        private static float DiamondCornerSignal(int x, int y, int w, int h, float offset, float size)
        {
            float d1 = Mathf.Abs(x - offset) + Mathf.Abs(y - offset);
            float d2 = Mathf.Abs(x - (w - 1 - offset)) + Mathf.Abs(y - offset);
            float d3 = Mathf.Abs(x - offset) + Mathf.Abs(y - (h - 1 - offset));
            float d4 = Mathf.Abs(x - (w - 1 - offset)) + Mathf.Abs(y - (h - 1 - offset));
            float minD = Mathf.Min(Mathf.Min(d1, d2), Mathf.Min(d3, d4));
            return Mathf.Clamp01((size - minD) * 0.45f);
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        private static Sprite SaveSprite(Texture2D tex, string assetPath, float ppu, Vector4 border)
        {
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = ppu;
                imp.spriteBorder = border;
                imp.alphaIsTransparency = true;
                imp.filterMode = FilterMode.Bilinear;
                imp.mipmapEnabled = false;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
    }
}
