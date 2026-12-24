using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zindan.Editor
{
    /// <summary>
    /// Generates atmospheric hand-inked dark gothic Chapter 2 (Fısıldayan Orman)
    /// 2.5D parallax layers (Forest_BG, Forest_Mid, Forest_FG) and the portrait of
    /// Konsey Büyü-Avcısı Vaelen (NPC_Vaelen) whenever custom painted PNGs are not present.
    /// Drop-in replacement friendly: existing custom PNGs on disk are never overwritten
    /// unless explicitly regenerated via menu item.
    /// </summary>
    public static class ForestArtGenerator
    {
        private const string EnvDir = "Assets/_Project/Art/Environments";
        private const string PortraitsDir = "Assets/_Project/Art/Portraits";

        public const string ForestBgPath = EnvDir + "/Forest_BG.png";
        public const string ForestMidPath = EnvDir + "/Forest_Mid.png";
        private const string ForestFgPathConst = EnvDir + "/Forest_FG.png";
        public const string ForestFgPath = ForestFgPathConst;
        public const string NpcVaelenPath = PortraitsDir + "/NPC_Vaelen.png";

        [MenuItem("Tools/Zindan/Regenerate Forest Art")]
        public static void RegenerateAll()
        {
            EnsureDirs();
            WriteForestBg(ForestBgPath);
            WriteForestMid(ForestMidPath);
            WriteForestFg(ForestFgPath);
            WriteNpcVaelen(NpcVaelenPath);
            AssetDatabase.Refresh();
            Debug.Log("[Zindan] Chapter 2 Fısıldayan Orman art layers and NPC_Vaelen.png generated.");
        }

        public static void EnsureForestArtExists()
        {
            EnsureDirs();
            bool changed = false;
            if (!File.Exists(ForestBgPath)) { WriteForestBg(ForestBgPath); changed = true; }
            if (!File.Exists(ForestMidPath)) { WriteForestMid(ForestMidPath); changed = true; }
            if (!File.Exists(ForestFgPath)) { WriteForestFg(ForestFgPath); changed = true; }
            if (!File.Exists(NpcVaelenPath)) { WriteNpcVaelen(NpcVaelenPath); changed = true; }
            if (changed) AssetDatabase.Refresh();
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(EnvDir)) Directory.CreateDirectory(EnvDir);
            if (!Directory.Exists(PortraitsDir)) Directory.CreateDirectory(PortraitsDir);
        }

        // ======================== 1. Forest_BG (1920x1080 Opaque) ========================

        private static void WriteForestBg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color skyTop = Hex("#0B111C");
            Color skyMid = Hex("#182536");
            Color mistHorizon = Hex("#283948");
            Color ashHorizon = Hex("#3A2524");
            Color moonCol = Hex("#C8DCED");
            Color groundFar = Hex("#141C1B");
            Color trailCol = Hex("#222526");
            Color runeBlue = Hex("#68C8E8");
            Color runeCrimson = Hex("#D64045");

            Vector2 moonCenter = new Vector2(0.24f * w, 0.78f * h);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);

                    // Night sky with subtle ash-crimson glow on the far right
                    Color c = Color.Lerp(mistHorizon, skyMid, Mathf.Clamp01((ny - 0.30f) / 0.35f));
                    c = Color.Lerp(c, skyTop, Mathf.Clamp01((ny - 0.62f) / 0.38f));
                    float rightEmber = Mathf.Pow(Mathf.Clamp01((nx - 0.45f) / 0.55f), 2.0f) * Mathf.Clamp01(1f - Mathf.Abs(ny - 0.34f) / 0.30f);
                    c = Color.Lerp(c, ashHorizon, rightEmber * 0.65f);

                    // Moon glow and disc
                    float md = Vector2.Distance(new Vector2(x, y), moonCenter);
                    if (md < 240f)
                    {
                        float halo = Mathf.Pow(1f - md / 240f, 2.3f);
                        c = Color.Lerp(c, moonCol, halo * 0.52f);
                    }
                    if (md < 42f)
                    {
                        float edge = Mathf.Clamp01((42f - md) / 3f);
                        float crater = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.14f;
                        c = Color.Lerp(c, moonCol * (1f - crater), edge * 0.92f);
                    }

                    // Diagonal moonlight shafts piercing the canopy
                    float beamCoord = (nx - 0.24f) + (ny - 0.78f) * 0.58f;
                    float beam = Mathf.Exp(-Mathf.Pow(beamCoord * 9.5f, 2f)) * Mathf.Clamp01(1f - ny * 0.2f);
                    float beamStreak = 0.65f + 0.35f * Mathf.PerlinNoise(beamCoord * 28f + 3f, ny * 2.5f);
                    c += new Color(0.28f, 0.38f, 0.48f, 0f) * beam * beamStreak * 0.22f;

                    // Ground plane below y = 0.31
                    float groundLine = 0.31f + Mathf.PerlinNoise(nx * 4.5f, 2.1f) * 0.03f;
                    if (ny < groundLine)
                    {
                        float gn = ny / Mathf.Max(0.01f, groundLine);
                        float grain = Mathf.PerlinNoise(nx * 42f, ny * 28f) * 0.18f;
                        c = Color.Lerp(Hex("#0C100F"), groundFar, gn) * (0.90f + grain);

                        // Winding mossy trail toward the obelisk
                        float trailCenter = 0.46f + Mathf.Sin(gn * 3.8f) * 0.08f - (1f - gn) * 0.06f;
                        float trailHalfW = Mathf.Lerp(0.14f, 0.025f, gn);
                        float td = Mathf.Abs(nx - trailCenter);
                        if (td < trailHalfW)
                        {
                            float tf = Mathf.Clamp01(1f - td / trailHalfW);
                            c = Color.Lerp(c, trailCol, tf * 0.72f);
                        }
                    }

                    // Layered mist band along the horizon
                    float mistBand = Mathf.Exp(-Mathf.Pow((ny - 0.33f) / 0.12f, 2f));
                    float mistTex = Mathf.PerlinNoise(nx * 5.2f + 1.4f, ny * 7.5f + 0.7f);
                    c = Color.Lerp(c, Hex("#364857"), mistBand * mistTex * 0.48f);

                    px[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
            }

            // Distant & mid-distant pine silhouettes
            DrawPineRange(px, w, h, 38, 0.28f, 0.36f, 0.68f, Hex("#101720"), 0.85f, 17);
            DrawPineRange(px, w, h, 26, 0.26f, 0.44f, 0.82f, Hex("#0D1318"), 0.94f, 43);

            // Cracked Ancient Stone Obelisk (slightly left of center: x ~ 0.39)
            DrawObelisk(px, w, h, (int)(0.39f * w), (int)(0.26f * h), 86, 330, runeBlue, runeCrimson);

            // Subtle falling ash specks & faint embers
            var rng = new System.Random(709);
            for (int i = 0; i < 240; i++)
            {
                int ax = rng.Next(0, w);
                int ay = rng.Next(0, h);
                bool ember = rng.NextDouble() > 0.86;
                Color dot = ember ? Hex("#FF8E3C") : Hex("#A4B0BD");
                DrawSoftDot(px, w, h, ax, ay, ember ? 2.4f : 1.7f, dot, ember ? 0.62f : 0.38f);
            }

            SavePng(path, w, h, px);
        }

        // ======================== 2. Forest_Mid (1280x720 Transparent) ========================

        private static void WriteForestMid(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color barkDark = Hex("#141514");
            Color barkLight = Hex("#2B2F2B");
            Color ink = Hex("#080909");
            Color moss = Hex("#2D4230");
            Color stone = Hex("#2C3236");
            Color runeGlow = Hex("#5CB8DC");

            // Gnarled side framing trunks leaving central stage wide open for NPCs
            DrawGnarledTrunk(px, w, h, 108, 74, 0, h, -0.04f, barkDark, barkLight, ink, 11);
            DrawGnarledTrunk(px, w, h, 248, 42, 0, h, 0.05f, barkDark, barkLight, ink, 23);
            DrawGnarledTrunk(px, w, h, w - 135, 84, 0, h, 0.03f, barkDark, barkLight, ink, 37);
            DrawGnarledTrunk(px, w, h, w - 295, 48, 0, h, -0.05f, barkDark, barkLight, ink, 53);

            // Low twisted roots & mossy forest floor ridge at bottom
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float edgeMask = Mathf.Clamp01(Mathf.Abs(nx - 0.5f) * 2.2f - 0.25f);
                int ridgeH = (int)(h * (0.04f + edgeMask * 0.07f + Mathf.PerlinNoise(nx * 14f, 5.2f) * 0.045f));
                for (int y = 0; y < ridgeH; y++)
                {
                    float t = y / (float)Mathf.Max(1, ridgeH);
                    Color c = Color.Lerp(ink, moss, t * 0.7f);
                    float a = Mathf.Clamp01(0.85f * (1f - Mathf.Max(0f, t - 0.78f) / 0.22f));
                    BlendPixel(px, w, h, x, y, c, a);
                }
            }

            // Mossy ruined standing stones near left & right midground
            DrawRuneStone(px, w, h, 345, 70, 52, 118, stone, moss, runeGlow);
            DrawRuneStone(px, w, h, w - 380, 62, 60, 102, stone, moss, Hex("#C74247"));

            // Drifting low mist curls
            for (int y = 0; y < (int)(h * 0.34f); y++)
            {
                float ny = y / (h * 0.34f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float m = Mathf.PerlinNoise(nx * 5.8f + 9f, ny * 4.2f + 3f);
                    float a = m * m * Mathf.Sin(ny * Mathf.PI) * 0.28f;
                    BlendPixel(px, w, h, x, y, Hex("#526A7A"), a);
                }
            }

            SavePng(path, w, h, px);
        }

        // ======================== 3. Forest_FG (1280x720 Transparent) ========================

        private static void WriteForestFg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            Color fgInk = Hex("#070909");
            Color mossEdge = Hex("#1A261C");

            // Overhanging dark canopy branches top-left and top-right
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float sideWeight = Mathf.Pow(Mathf.Abs(nx - 0.5f) * 2f, 1.35f);
                float canopy = sideWeight * 0.34f + Mathf.PerlinNoise(nx * 16f, 2.4f) * (0.09f + sideWeight * 0.14f);
                int topDepth = (int)(h * canopy);
                for (int y = h - 1; y >= h - topDepth && y >= 0; y--)
                {
                    float edgeDist = (y - (h - topDepth)) / (float)Mathf.Max(1, topDepth);
                    Color c = Color.Lerp(mossEdge, fgInk, Mathf.Clamp01(edgeDist * 1.4f));
                    float a = Mathf.Clamp01(edgeDist * 3.8f);
                    BlendPixel(px, w, h, x, y, c, a * 0.96f);
                }
            }

            // Hanging dark moss tendrils on the outer corners
            var rng = new System.Random(91);
            for (int i = 0; i < 34; i++)
            {
                bool left = i % 2 == 0;
                int bx = left ? rng.Next(10, 390) : rng.Next(w - 390, w - 10);
                int len = rng.Next(60, 175);
                int topY = h - 1;
                for (int d = 0; d < len; d++)
                {
                    float t = d / (float)len;
                    int pxX = bx + (int)(Mathf.Sin(t * 7f + i) * 6f);
                    int radius = Mathf.Max(1, (int)((1f - t) * 5f));
                    for (int ox = -radius; ox <= radius; ox++)
                    {
                        BlendPixel(px, w, h, pxX + ox, topY - d, fgInk, (1f - t * 0.7f) * 0.92f);
                    }
                }
            }

            // Thick dark foreground bough silhouettes at left and right bottom corners
            DrawCornerBough(px, w, h, true, fgInk, mossEdge);
            DrawCornerBough(px, w, h, false, fgInk, mossEdge);

            SavePng(path, w, h, px);
        }

        // ======================== 4. NPC_Vaelen (768x1024 Transparent) ========================

        private static void WriteNpcVaelen(string path)
        {
            const int w = 768, h = 1024;
            var px = new Color[w * h];

            Color cloakDark = Hex("#161922");
            Color cloakMid = Hex("#262D3B");
            Color cloakRim = Hex("#4B5B73");
            Color leather = Hex("#2E2019");
            Color bronze = Hex("#9E7742");
            Color bronzeDark = Hex("#52391B");
            Color obsidianMask = Hex("#121216");
            Color bowWood = Hex("#241812");
            Color crimsonRune = Hex("#E04347");
            Color skin = Hex("#B99F8C");
            Color ink = Hex("#090A0D");
            Color eyeGlow = Hex("#9BE0FF");

            float cx = w * 0.48f;

            // Curved arcane hunting bow behind/across right side
            for (int i = 0; i <= 360; i++)
            {
                float t = i / 360f;
                float angle = Mathf.Lerp(-1.12f, 1.05f, t);
                float bx = cx - 42f + Mathf.Cos(angle) * 290f;
                float by = 520f + Mathf.Sin(angle) * 380f;
                float thickness = Mathf.Lerp(9f, 16f, 1f - Mathf.Abs(t - 0.5f) * 2f);
                DrawInkDisc(px, w, h, bx, by, thickness, bowWood, ink, 3.0f);
                if (i % 24 >= 8 && i % 24 <= 15)
                {
                    DrawSoftDot(px, w, h, bx, by, 5.2f, crimsonRune, 0.72f);
                }
            }

            // Bowstring
            Vector2 topTip = new Vector2(cx - 42f + Mathf.Cos(1.05f) * 282f, 520f + Mathf.Sin(1.05f) * 372f);
            Vector2 botTip = new Vector2(cx - 42f + Mathf.Cos(-1.12f) * 282f, 520f + Mathf.Sin(-1.12f) * 372f);
            DrawLine(px, w, h, topTip.x, topTip.y, botTip.x, botTip.y, 1.8f, Hex("#C8B8A2"), 0.75f);

            // Cloak & Torso silhouette (waist up)
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                if (ny > 0.90f) continue;

                float halfW = 0f;
                if (ny < 0.62f)
                {
                    halfW = Mathf.Lerp(268f, 188f, ny / 0.62f);
                    halfW += Mathf.Sin(ny * 22f) * 14f;
                }
                else if (ny < 0.78f)
                {
                    float t = (ny - 0.62f) / 0.16f;
                    halfW = Mathf.Lerp(188f, 108f, t * t);
                }
                else
                {
                    float t = (ny - 0.78f) / 0.12f;
                    halfW = Mathf.Lerp(108f, 12f, t * t);
                }

                // Slight organic tattered hem at very bottom
                if (ny < 0.06f)
                {
                    halfW *= 0.94f + 0.06f * Mathf.PerlinNoise(y * 0.1f, 3f);
                }

                float centerOffset = (ny > 0.60f) ? -6f : Mathf.Sin(ny * 5f) * 8f;
                int x0 = Mathf.Max(0, (int)(cx + centerOffset - halfW));
                int x1 = Mathf.Min(w - 1, (int)(cx + centerOffset + halfW));

                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - (cx + centerOffset)) / Mathf.Max(1f, halfW);
                    float edgeDist = Mathf.Min(x - x0, x1 - x);
                    float shade = Mathf.PerlinNoise(x * 0.025f, y * 0.015f);
                    Color c = Color.Lerp(cloakDark, cloakMid, shade * 0.8f);

                    // Left moonlit rim light
                    if (lx < -0.68f) c = Color.Lerp(c, cloakRim, (-lx - 0.68f) / 0.32f * 0.85f);
                    // Right warm crimson rim accent from bow runes
                    if (lx > 0.72f) c = Color.Lerp(c, crimsonRune, (lx - 0.72f) / 0.28f * 0.32f);

                    // Leather harness straps across chest
                    if (ny > 0.12f && ny < 0.56f)
                    {
                        float d1 = Mathf.Abs(lx - (ny - 0.36f) * 1.9f);
                        float d2 = Mathf.Abs(lx + (ny - 0.36f) * 1.9f);
                        if (d1 < 0.12f || d2 < 0.12f)
                            c = Color.Lerp(leather, bronzeDark, Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.45f);
                    }

                    // Bronze shoulder pauldrons & brooch
                    if (ny > 0.49f && ny < 0.64f && Mathf.Abs(lx) > 0.54f)
                    {
                        float pShade = Mathf.Clamp01(1f - Mathf.Abs(ny - 0.57f) / 0.08f);
                        c = Color.Lerp(bronzeDark, bronze, pShade * (0.65f + (lx < 0f ? 0.35f : 0f)));
                    }

                    // Inner cloak fold shadows
                    if (ny > 0.10f && ny < 0.60f && Mathf.Abs(lx) < 0.22f)
                        c = Color.Lerp(c, ink, 0.32f);

                    // Crisp dark ink outline around outer contour
                    if (edgeDist < 5.5f) c = ink;

                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }

            // Hood cavity + upper face + scarred bronze-obsidian half-mask
            Vector2 faceCenter = new Vector2(cx - 4f, 756f);
            for (int y = 638; y <= 886; y++)
            {
                for (int x = (int)(faceCenter.x - 105f); x <= (int)(faceCenter.x + 105f); x++)
                {
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    float dx = (x - faceCenter.x) / 86f;
                    float dy = (y - faceCenter.y) / 114f;
                    float d = dx * dx + dy * dy;
                    if (d > 1.0f) continue;

                    Color c = ink;
                    if (d < 0.72f)
                    {
                        if (dy > 0.06f)
                        {
                            // Shadowed brow & eyes
                            c = Color.Lerp(ink, skin * 0.58f, Mathf.Clamp01((0.50f - dy) * 2.2f));
                        }
                        else
                        {
                            // Scarred bronze-and-obsidian half-mask covering nose bridge, cheek & jaw
                            bool leftHalfBronze = dx < 0.06f;
                            float wear = Mathf.PerlinNoise(x * 0.09f, y * 0.09f);
                            c = leftHalfBronze
                                ? Color.Lerp(bronzeDark, bronze, 0.45f + wear * 0.5f)
                                : Color.Lerp(obsidianMask, Hex("#2C2D36"), wear * 0.55f);

                            // Diagonal scar etched across mask
                            if (Mathf.Abs((dx + 0.15f) * 1.4f - dy) < 0.055f)
                                c = Color.Lerp(c, Hex("#D99B5E"), 0.55f);
                        }
                    }

                    // Hood edge ink line
                    if (d > 0.88f) c = ink;
                    BlendPixel(px, w, h, x, y, c, 1f);
                }
            }

            // Piercing pale arcane eyes inside shadowed hood
            DrawSoftDot(px, w, h, faceCenter.x - 28f, faceCenter.y + 32f, 11f, eyeGlow, 0.90f);
            DrawSoftDot(px, w, h, faceCenter.x + 24f, faceCenter.y + 30f, 11f, eyeGlow, 0.90f);
            DrawSoftDot(px, w, h, faceCenter.x - 28f, faceCenter.y + 32f, 4.2f, Color.white, 1f);
            DrawSoftDot(px, w, h, faceCenter.x + 24f, faceCenter.y + 30f, 4.2f, Color.white, 1f);

            // Subtle glowing crimson rune emblem on chest clasp
            DrawSoftDot(px, w, h, cx - 4f, 598f, 18f, crimsonRune, 0.48f);
            DrawInkDisc(px, w, h, cx - 4f, 598f, 11f, bronze, ink, 2.5f);
            DrawSoftDot(px, w, h, cx - 4f, 598f, 5.5f, crimsonRune, 0.95f);

            SavePng(path, w, h, px);
        }

        // ======================== Drawing Primitives ========================

        private static void DrawPineRange(Color[] px, int w, int h, int count, float baseY, float minH, float maxH, Color col, float alpha, int seed)
        {
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float tx = (i + (float)rng.NextDouble() * 0.7f) / count * w;
                float treeH = h * Mathf.Lerp(minH, maxH, (float)rng.NextDouble());
                float baseW = Mathf.Lerp(42f, 88f, (float)rng.NextDouble());
                int yStart = (int)(h * baseY);
                int yEnd = Mathf.Min(h - 1, yStart + (int)treeH);

                for (int y = yStart; y < yEnd; y++)
                {
                    float t = (y - yStart) / Mathf.Max(1f, treeH);
                    float tier = 1f - 0.25f * Mathf.Repeat(t * 5.2f, 1f);
                    float halfW = baseW * (1f - t) * tier;
                    int x0 = Mathf.Max(0, (int)(tx - halfW));
                    int x1 = Mathf.Min(w - 1, (int)(tx + halfW));
                    for (int x = x0; x <= x1; x++)
                    {
                        BlendPixel(px, w, h, x, y, col, alpha);
                    }
                }
            }
        }

        private static void DrawObelisk(Color[] px, int w, int h, int cx, int baseY, int baseW, int obH, Color runeBlue, Color runeCrimson)
        {
            Color stoneDark = Hex("#1C2229");
            Color stoneLight = Hex("#3A4752");
            Color ink = Hex("#090C10");

            for (int y = baseY; y < baseY + obH && y < h; y++)
            {
                float t = (y - baseY) / (float)obH;
                float halfW = t < 0.84f
                    ? Mathf.Lerp(baseW * 0.52f, baseW * 0.34f, t / 0.84f)
                    : Mathf.Lerp(baseW * 0.34f, 0f, (t - 0.84f) / 0.16f);

                int x0 = Mathf.Max(0, (int)(cx - halfW));
                int x1 = Mathf.Min(w - 1, (int)(cx + halfW));
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - cx) / Mathf.Max(1f, halfW);
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.06f);
                    Color c = Color.Lerp(stoneDark, stoneLight, (lx < 0f ? 0.65f : 0.22f) + n * 0.25f);

                    // Vertical crack splitting the upper obelisk
                    float crackX = Mathf.Sin(t * 13f) * 0.09f;
                    if (t > 0.25f && t < 0.86f && Mathf.Abs(lx - crackX) < 0.06f)
                        c = Color.Lerp(ink, runeCrimson, 0.55f);

                    if (x - x0 < 3 || x1 - x < 3) c = ink;
                    BlendPixel(px, w, h, x, y, c, 0.96f);
                }
            }

            // Glowing pale-blue & crimson etched runes
            for (int r = 0; r < 5; r++)
            {
                float ry = baseY + obH * (0.20f + r * 0.12f);
                bool crimson = r % 2 == 1;
                DrawSoftDot(px, w, h, cx - 2f, ry, 24f, crimson ? runeCrimson : runeBlue, 0.28f);
                DrawSoftDot(px, w, h, cx - 2f, ry, 6.5f, crimson ? runeCrimson : runeBlue, 0.90f);
            }
        }

        private static void DrawGnarledTrunk(Color[] px, int w, int h, int baseX, int halfWidth, int y0, int y1, float lean, Color dark, Color light, Color ink, int seed)
        {
            for (int y = y0; y < y1; y++)
            {
                float t = y / (float)h;
                float cx = baseX + t * w * lean + Mathf.Sin(t * 6.5f + seed) * 18f;
                float flare = t < 0.20f ? Mathf.Lerp(1.65f, 1.0f, t / 0.20f) : 1f;
                float hw = halfWidth * flare * (0.90f + 0.18f * Mathf.PerlinNoise(t * 9f, seed));
                int x0 = Mathf.Max(0, (int)(cx - hw));
                int x1 = Mathf.Min(w - 1, (int)(cx + hw));
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - cx) / Mathf.Max(1f, hw);
                    float bark = Mathf.PerlinNoise(x * 0.11f + seed, y * 0.025f);
                    Color c = Color.Lerp(dark, light, bark * (lx < 0f ? 0.72f : 0.30f));
                    if (x - x0 < 3 || x1 - x < 3) c = ink;
                    BlendPixel(px, w, h, x, y, c, 0.98f);
                }
            }
        }

        private static void DrawRuneStone(Color[] px, int w, int h, int cx, int baseY, int stoneW, int stoneH, Color stoneCol, Color mossCol, Color glowCol)
        {
            for (int y = baseY; y < baseY + stoneH && y < h; y++)
            {
                float t = (y - baseY) / (float)stoneH;
                float hw = stoneW * 0.5f * (1f - t * t * 0.35f);
                for (int x = Mathf.Max(0, (int)(cx - hw)); x <= Mathf.Min(w - 1, (int)(cx + hw)); x++)
                {
                    Color c = t < 0.26f ? Color.Lerp(mossCol, stoneCol, t / 0.26f) : stoneCol;
                    BlendPixel(px, w, h, x, y, c, 0.92f);
                }
            }
            DrawSoftDot(px, w, h, cx, baseY + stoneH * 0.56f, 16f, glowCol, 0.38f);
            DrawSoftDot(px, w, h, cx, baseY + stoneH * 0.56f, 4.5f, glowCol, 0.85f);
        }

        private static void DrawCornerBough(Color[] px, int w, int h, bool left, Color ink, Color moss)
        {
            for (int i = 0; i < 280; i++)
            {
                float t = i / 280f;
                float bx = left ? Mathf.Lerp(-20f, 340f, t) : Mathf.Lerp(w + 20f, w - 340f, t);
                float by = Mathf.Lerp(175f, -15f, t) + Mathf.Sin(t * 9f) * 14f;
                float r = Mathf.Lerp(46f, 10f, t);
                DrawInkDisc(px, w, h, bx, by, r, moss, ink, 4f);
            }
        }

        private static void DrawInkDisc(Color[] px, int w, int h, float cx, float cy, float r, Color fill, Color ink, float border)
        {
            int x0 = Mathf.Max(0, (int)(cx - r - 1));
            int x1 = Mathf.Min(w - 1, (int)(cx + r + 1));
            int y0 = Mathf.Max(0, (int)(cy - r - 1));
            int y1 = Mathf.Min(h - 1, (int)(cy + r + 1));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d > r) continue;
                    Color c = d > r - border ? ink : fill;
                    BlendPixel(px, w, h, x, y, c, Mathf.Clamp01(r - d));
                }
            }
        }

        private static void DrawSoftDot(Color[] px, int w, int h, float cx, float cy, float r, Color col, float alpha)
        {
            int x0 = Mathf.Max(0, (int)(cx - r));
            int x1 = Mathf.Min(w - 1, (int)(cx + r));
            int y0 = Mathf.Max(0, (int)(cy - r));
            int y1 = Mathf.Min(h - 1, (int)(cy + r));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    if (d > r) continue;
                    float a = Mathf.Pow(1f - d / r, 1.9f) * alpha;
                    BlendPixel(px, w, h, x, y, col, a);
                }
            }
        }

        private static void DrawLine(Color[] px, int w, int h, float x0, float y0, float x1, float y1, float halfThick, Color col, float alpha)
        {
            int steps = (int)Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1));
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)Mathf.Max(1, steps);
                float x = Mathf.Lerp(x0, x1, t);
                float y = Mathf.Lerp(y0, y1, t);
                DrawSoftDot(px, w, h, x, y, halfThick, col, alpha);
            }
        }

        private static void BlendPixel(Color[] px, int w, int h, int x, int y, Color src, float srcA)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || srcA <= 0.001f) return;
            int idx = y * w + x;
            Color dst = px[idx];
            float outA = srcA + dst.a * (1f - srcA);
            if (outA <= 0.0001f) return;
            px[idx] = new Color(
                (src.r * srcA + dst.r * dst.a * (1f - srcA)) / outA,
                (src.g * srcA + dst.g * dst.a * (1f - srcA)) / outA,
                (src.b * srcA + dst.b * dst.a * (1f - srcA)) / outA,
                outA);
        }

        private static void SavePng(string path, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, png);
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
    }
}
