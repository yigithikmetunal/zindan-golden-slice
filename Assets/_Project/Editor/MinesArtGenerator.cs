using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zindan.Editor
{
    /// <summary>
    /// Generates hand-inked dark gothic Chapter 3 (Demirçekiç Madenleri)
    /// 2.5D parallax layers (Mines_BG, Mines_Mid, Mines_FG) and the portrait of
    /// Başdemirci Brokk (NPC_Brokk) whenever custom painted PNGs are not present.
    /// Drop-in replacement friendly: existing custom PNGs on disk are never overwritten
    /// unless explicitly regenerated via the menu item.
    /// </summary>
    public static class MinesArtGenerator
    {
        private const string EnvDir = "Assets/_Project/Art/Environments";
        private const string PortraitsDir = "Assets/_Project/Art/Portraits";

        public const string MinesBgPath = EnvDir + "/Mines_BG.png";
        public const string MinesMidPath = EnvDir + "/Mines_Mid.png";
        public const string MinesFgPath = EnvDir + "/Mines_FG.png";
        public const string NpcBrokkPath = PortraitsDir + "/NPC_Brokk.png";

        [MenuItem("Tools/Zindan/Regenerate Mines Art")]
        public static void RegenerateAll()
        {
            EnsureDirs();
            WriteMinesBg(MinesBgPath);
            WriteMinesMid(MinesMidPath);
            WriteMinesFg(MinesFgPath);
            WriteNpcBrokk(NpcBrokkPath);
            AssetDatabase.Refresh();
            Debug.Log("[Zindan] Chapter 3 Demirçekiç Madenleri art layers and NPC_Brokk.png generated.");
        }

        public static void EnsureMinesArtExists()
        {
            EnsureDirs();
            bool changed = false;
            if (!File.Exists(MinesBgPath)) { WriteMinesBg(MinesBgPath); changed = true; }
            if (!File.Exists(MinesMidPath)) { WriteMinesMid(MinesMidPath); changed = true; }
            if (!File.Exists(MinesFgPath)) { WriteMinesFg(MinesFgPath); changed = true; }
            if (!File.Exists(NpcBrokkPath)) { WriteNpcBrokk(NpcBrokkPath); changed = true; }
            if (changed) AssetDatabase.Refresh();
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(EnvDir)) Directory.CreateDirectory(EnvDir);
            if (!Directory.Exists(PortraitsDir)) Directory.CreateDirectory(PortraitsDir);
        }

        // ======================== 1. Mines_BG (1280x720 Opaque) ========================

        private static void WriteMinesBg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color cavernDeep = Hex("#0E0B0D");
            Color basaltDark = Hex("#1B1618");
            Color basaltLight = Hex("#302627");
            Color lavaHot = Hex("#FF6E1F");
            Color lavaDeep = Hex("#A82118");
            Color runeBlue = Hex("#5CB8DC");
            Color runeCrimson = Hex("#D64045");
            Color forgeGlow = Hex("#FF8E3C");

            Vector2 forgeOrigin = new Vector2(0.76f * w, 0.25f * h);

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);

                    // Layered basalt cavern walls
                    float rockN = Mathf.PerlinNoise(nx * 9.5f, ny * 6.5f) * 0.65f + Mathf.PerlinNoise(nx * 24f, ny * 18f) * 0.35f;
                    float ridge = Mathf.Sin(nx * 18f + rockN * 3.2f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(cavernDeep, basaltDark, rockN);
                    c = Color.Lerp(c, basaltLight, ridge * rockN * 0.36f);

                    // Warm underglow rising from lava fissures below
                    float bottomHeat = Mathf.Pow(Mathf.Clamp01(1f - ny / 0.55f), 2.1f);
                    c = Color.Lerp(c, lavaDeep, bottomHeat * 0.52f);

                    // Distant dwarven smelter / furnace glow on right-midground
                    float fd = Vector2.Distance(new Vector2(x, y), forgeOrigin);
                    if (fd < 380f)
                    {
                        float halo = Mathf.Pow(1f - fd / 380f, 2.2f);
                        c = Color.Lerp(c, forgeGlow, halo * 0.42f);
                    }

                    // Basalt floor below y = 0.26 with glowing lava cracks
                    float floorLine = 0.26f + Mathf.PerlinNoise(nx * 5.2f, 4.1f) * 0.03f;
                    if (ny < floorLine)
                    {
                        float fn = ny / Mathf.Max(0.01f, floorLine);
                        float grain = Mathf.PerlinNoise(nx * 36f, ny * 26f);
                        c = Color.Lerp(Hex("#110D0F"), Hex("#281D1C"), fn * (0.65f + grain * 0.35f));

                        // Lava fissure vein cutting across floor
                        float crackCenter = 0.12f + Mathf.Sin(nx * 8.5f + 0.8f) * 0.045f + (nx - 0.5f) * 0.06f;
                        float crackDist = Mathf.Abs(ny - crackCenter);
                        if (crackDist < 0.028f)
                        {
                            float cf = 1f - crackDist / 0.028f;
                            Color lc = Color.Lerp(lavaDeep, lavaHot, Mathf.Pow(cf, 1.5f));
                            c = Color.Lerp(c, lc, Mathf.Clamp01(cf * 1.15f));
                        }
                        else if (crackDist < 0.085f)
                        {
                            float glow = 1f - (crackDist - 0.028f) / 0.057f;
                            c += lavaHot * glow * glow * 0.22f;
                        }
                    }

                    // Vaulted carved stone arch silhouettes in far background
                    float archDist = Mathf.Abs(nx - 0.52f);
                    float archHeight = 0.72f - archDist * archDist * 2.2f;
                    if (ny > floorLine && ny < archHeight && archDist < 0.34f && Mathf.Abs(archDist - 0.31f) < 0.018f)
                    {
                        c = Color.Lerp(c, Hex("#0A0809"), 0.55f);
                    }

                    // Smoke haze near upper ceiling
                    float smokeBand = Mathf.Exp(-Mathf.Pow((ny - 0.72f) / 0.24f, 2f));
                    float smokeTex = Mathf.PerlinNoise(nx * 4.5f + 2.1f, ny * 6.0f + 1.3f);
                    c = Color.Lerp(c, Hex("#291E1D"), smokeBand * smokeTex * 0.42f);

                    px[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
            }

            // Distant iron bridge spanning the fiery chasm
            DrawIronBridge(px, w, h, (int)(0.18f * w), (int)(0.92f * w), (int)(0.36f * h));

            // Distant smelter hearth & molten grate
            DrawSmelterArch(px, w, h, (int)forgeOrigin.x, (int)forgeOrigin.y, 140, 175, lavaDeep, lavaHot);

            // Cracked Ancient Seal Stone (left-center midground: x ~ 0.37) showing pickaxe scars
            DrawBrokenSealStone(px, w, h, (int)(0.37f * w), (int)(0.24f * h), 148, 260, runeBlue, runeCrimson);

            // Drifting forge sparks & floating soot
            var rng = new System.Random(1103);
            for (int i = 0; i < 260; i++)
            {
                int ax = rng.Next(0, w);
                int ay = rng.Next(0, h);
                bool spark = rng.NextDouble() > 0.45;
                Color dot = spark ? Color.Lerp(lavaHot, Hex("#FFD166"), (float)rng.NextDouble()) : Hex("#574A46");
                DrawSoftDot(px, w, h, ax, ay, spark ? 2.6f : 1.9f, dot, spark ? 0.70f : 0.32f);
            }

            SavePng(path, w, h, px);
        }

        // ======================== 2. Mines_Mid (1280x720 Transparent) ========================

        private static void WriteMinesMid(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color ironDark = Hex("#1A1718");
            Color ironEdge = Hex("#4B403A");
            Color bronze = Hex("#7A5A32");
            Color ink = Hex("#090708");
            Color ember = Hex("#FF7824");

            // Riveted iron mining pillars flanking open central NPC zone
            DrawIronPillar(px, w, h, 108, 42, ironDark, ironEdge, bronze, ink);
            DrawIronPillar(px, w, h, w - 132, 46, ironDark, ironEdge, bronze, ink);
            DrawIronPillar(px, w, h, w - 340, 28, ironDark, ironEdge, bronze, ink);

            // Hanging iron chains on left & right midground
            DrawChain(px, w, h, 240, h - 10, 415, ironDark, ironEdge, ink);
            DrawChain(px, w, h, w - 245, h - 10, 360, ironDark, ironEdge, ink);
            DrawChain(px, w, h, w - 415, h - 10, 500, ironDark, ironEdge, ink);

            // Stone anvil & glowing ember brazier near right-midground
            DrawBrazier(px, w, h, w - 395, 118, ironDark, bronze, ember, ink);

            // Low jagged basalt ridge across bottom framing
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float sideMask = Mathf.Clamp01(Mathf.Abs(nx - 0.5f) * 2.1f - 0.2f);
                int ridgeH = (int)(h * (0.04f + sideMask * 0.08f + Mathf.PerlinNoise(nx * 13f, 8.2f) * 0.04f));
                for (int y = 0; y < ridgeH; y++)
                {
                    float t = y / (float)Mathf.Max(1, ridgeH);
                    Color c = Color.Lerp(ink, Hex("#2C1F1C"), t * 0.72f);
                    float a = Mathf.Clamp01(0.92f * (1f - Mathf.Max(0f, t - 0.80f) / 0.20f));
                    BlendPixel(px, w, h, x, y, c, a);
                }
            }

            // Rising warm ember haze near floor
            for (int y = 0; y < (int)(h * 0.28f); y++)
            {
                float ny = y / (h * 0.28f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float n = Mathf.PerlinNoise(nx * 5.5f + 4f, ny * 4.5f + 2f);
                    float a = n * n * Mathf.Sin(ny * Mathf.PI) * 0.22f;
                    BlendPixel(px, w, h, x, y, Hex("#8C331C"), a);
                }
            }

            SavePng(path, w, h, px);
        }

        // ======================== 3. Mines_FG (1280x720 Transparent) ========================

        private static void WriteMinesFg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            Color fgInk = Hex("#080607");
            Color rimRock = Hex("#241816");

            // Overhead basalt ceiling & stalactites framing top edge
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float arch = Mathf.Pow(Mathf.Abs(nx - 0.5f) * 2f, 1.55f);
                float jagged = Mathf.PerlinNoise(nx * 19f, 3.7f) * 0.08f + Mathf.Pow(Mathf.PerlinNoise(nx * 44f, 1.2f), 2f) * 0.10f;
                int topDepth = (int)(h * (0.07f + arch * 0.30f + jagged * (0.4f + arch)));
                for (int y = h - 1; y >= h - topDepth && y >= 0; y--)
                {
                    float dist = (y - (h - topDepth)) / (float)Mathf.Max(1, topDepth);
                    Color c = Color.Lerp(rimRock, fgInk, Mathf.Clamp01(dist * 1.6f));
                    BlendPixel(px, w, h, x, y, c, Mathf.Clamp01(dist * 4.2f) * 0.98f);
                }
            }

            // Heavy angled iron corner beams at lower left & right
            DrawCornerBeam(px, w, h, true, fgInk, rimRock);
            DrawCornerBeam(px, w, h, false, fgInk, rimRock);

            SavePng(path, w, h, px);
        }

        // ======================== 4. NPC_Brokk (768x1024 Transparent) ========================

        private static void WriteNpcBrokk(string path)
        {
            const int w = 768, h = 1024;
            var px = new Color[w * h];

            Color apronDark = Hex("#2B1A12");
            Color apronMid = Hex("#4B2E1E");
            Color bronze = Hex("#B07D3F");
            Color bronzeDark = Hex("#5C3D1A");
            Color steel = Hex("#4D5258");
            Color steelLight = Hex("#8C9299");
            Color skin = Hex("#C49678");
            Color skinShade = Hex("#7E5640");
            Color beard = Hex("#4F3222");
            Color beardLight = Hex("#7A4E34");
            Color ember = Hex("#FF6E1F");
            Color goldGlow = Hex("#FFBE55");
            Color ink = Hex("#090708");

            float cx = w * 0.48f;

            // Massive Dwarven War Hammer resting across right shoulder
            DrawLine(px, w, h, cx + 190f, 92f, cx + 125f, 840f, 16f, Hex("#3A2418"), 1f);
            DrawLine(px, w, h, cx + 190f, 92f, cx + 125f, 840f, 19f, ink, 0.35f);
            // Hammer head (molten rune glow along face)
            for (int y = 748; y <= 888; y++)
            {
                for (int x = (int)(cx + 28f); x <= (int)(cx + 242f); x++)
                {
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    float lx = (x - (cx + 135f)) / 107f;
                    float ly = (y - 818f) / 70f;
                    if (Mathf.Abs(lx) > 0.96f || Mathf.Abs(ly) > 0.92f) continue;

                    Color c = Color.Lerp(steel, steelLight, Mathf.Clamp01(0.55f - ly * 0.45f));
                    if (Mathf.Abs(lx) > 0.72f) c = Color.Lerp(c, bronze, 0.65f);
                    // Glowing molten rune band across center of hammer
                    if (Mathf.Abs(ly) < 0.14f && Mathf.Abs(lx) < 0.62f)
                        c = Color.Lerp(ember, goldGlow, 1f - Mathf.Abs(ly) / 0.14f);
                    if (Mathf.Abs(lx) > 0.90f || Mathf.Abs(ly) > 0.85f) c = ink;
                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }
            DrawSoftDot(px, w, h, cx + 135f, 818f, 68f, ember, 0.30f);

            // Broad Dwarven Torso, Bronze Pauldrons & Blacksmith Apron
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                if (ny > 0.68f) continue;

                float halfW = ny < 0.56f
                    ? Mathf.Lerp(288f, 256f, ny / 0.56f)
                    : Mathf.Lerp(256f, 128f, (ny - 0.56f) / 0.12f);
                halfW += Mathf.Sin(ny * 16f) * 8f;

                int x0 = Mathf.Max(0, (int)(cx - halfW));
                int x1 = Mathf.Min(w - 1, (int)(cx + halfW));

                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - cx) / Mathf.Max(1f, halfW);
                    float edgeDist = Mathf.Min(x - x0, x1 - x);
                    float grain = Mathf.PerlinNoise(x * 0.03f, y * 0.02f);

                    Color c = Color.Lerp(apronDark, apronMid, grain * 0.85f);

                    // Steel plate under shoulders & forged bronze pauldrons
                    if (ny > 0.44f && Mathf.Abs(lx) > 0.46f)
                    {
                        float pShade = Mathf.Clamp01(1f - Mathf.Abs(ny - 0.56f) / 0.14f);
                        c = Color.Lerp(bronzeDark, bronze, pShade * (0.55f + (lx > 0f ? 0.40f : 0.10f)));
                        if (Mathf.Abs(lx) > 0.88f) c = Color.Lerp(c, ember, 0.38f);
                    }
                    else if (ny > 0.18f && ny < 0.25f)
                    {
                        // Heavy studded leather forge belt
                        c = Color.Lerp(Hex("#1F1510"), bronze, Mathf.Repeat((x * 0.06f), 1f) < 0.18f ? 0.75f : 0.0f);
                    }
                    else if (ny > 0.25f && ny < 0.55f && Mathf.Abs(lx) < 0.18f)
                    {
                        // Soot-stained forge straps
                        c = Color.Lerp(c, bronzeDark, 0.28f);
                    }

                    // Warm furnace rim light from right, cool rune hint from left
                    if (lx > 0.74f) c = Color.Lerp(c, ember, (lx - 0.74f) / 0.26f * 0.42f);
                    if (lx < -0.78f) c = Color.Lerp(c, Hex("#5CA8D6"), (-lx - 0.78f) / 0.22f * 0.22f);

                    if (edgeDist < 5.5f) c = ink;
                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }

            // Dwarven Head & Brow
            Vector2 headCenter = new Vector2(cx - 10f, 748f);
            for (int y = 635; y <= 885; y++)
            {
                for (int x = (int)(headCenter.x - 115f); x <= (int)(headCenter.x + 115f); x++)
                {
                    if (x < 0 || x >= w || y < 0 || y >= h) continue;
                    float dx = (x - headCenter.x) / 96f;
                    float dy = (y - headCenter.y) / 118f;
                    float d = dx * dx + dy * dy;
                    if (d > 1.0f) continue;

                    Color c = Color.Lerp(skinShade, skin, Mathf.Clamp01(0.5f + dx * 0.4f + dy * 0.25f));
                    if (dy > 0.42f) c = Color.Lerp(beard, beardLight, 0.4f); // thick dark hair/brow crown
                    if (d > 0.89f) c = ink;
                    BlendPixel(px, w, h, x, y, c, 1f);
                }
            }

            // Fierce amber eyes beneath heavy brow
            DrawInkDisc(px, w, h, headCenter.x - 32f, headCenter.y + 18f, 11f, Hex("#1A0F0B"), ink, 2f);
            DrawInkDisc(px, w, h, headCenter.x + 28f, headCenter.y + 18f, 11f, Hex("#1A0F0B"), ink, 2f);
            DrawSoftDot(px, w, h, headCenter.x - 32f, headCenter.y + 18f, 6.5f, goldGlow, 0.92f);
            DrawSoftDot(px, w, h, headCenter.x + 28f, headCenter.y + 18f, 6.5f, goldGlow, 0.92f);

            // Braided Dwarven Beard with Bronze Clasps
            for (int y = 395; y <= 725; y++)
            {
                float t = (y - 395f) / 330f;
                float bw = Mathf.Lerp(56f, 108f, Mathf.Sin(t * Mathf.PI * 0.82f));
                int x0 = Mathf.Max(0, (int)(headCenter.x - bw));
                int x1 = Mathf.Min(w - 1, (int)(headCenter.x + bw));
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - headCenter.x) / Mathf.Max(1f, bw);
                    float braid = Mathf.Sin(lx * 14f + t * 18f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(beard, beardLight, braid * (lx > 0f ? 0.72f : 0.36f));
                    if (t > 0.22f && t < 0.29f && (Mathf.Abs(lx) < 0.24f || Mathf.Abs(Mathf.Abs(lx) - 0.55f) < 0.16f))
                    {
                        c = Color.Lerp(bronzeDark, bronze, braid);
                    }
                    if (x - x0 < 4 || x1 - x < 4 || y < 402) c = ink;
                    BlendPixel(px, w, h, x, y, c, 1f);
                }
            }

            // Forged Guild Emblem on chest
            DrawInkDisc(px, w, h, cx - 10f, 365f, 26f, bronze, ink, 4f);
            DrawSoftDot(px, w, h, cx - 10f, 365f, 10f, ember, 0.90f);

            SavePng(path, w, h, px);
        }

        // ======================== Drawing Primitives ========================

        private static void DrawIronBridge(Color[] px, int w, int h, int x0, int x1, int yBase)
        {
            Color iron = Hex("#161214");
            Color rim = Hex("#452D26");
            for (int x = x0; x <= x1; x++)
            {
                float t = (x - x0) / (float)Mathf.Max(1, x1 - x0);
                int yArch = yBase + (int)(Mathf.Sin(t * Mathf.PI) * 32f);
                for (int y = yArch - 12; y <= yArch + 6; y++)
                {
                    Color c = y > yArch + 2 ? rim : iron;
                    BlendPixel(px, w, h, x, y, c, 0.85f);
                }
                if ((x - x0) % 72 < 8)
                {
                    for (int y = 0; y < yArch - 10; y++)
                        BlendPixel(px, w, h, x, y, iron, 0.72f);
                }
            }
        }

        private static void DrawSmelterArch(Color[] px, int w, int h, int cx, int baseY, int archW, int archH, Color lavaDeep, Color lavaHot)
        {
            Color stone = Hex("#1D1617");
            Color ink = Hex("#0A0809");
            for (int y = baseY; y < baseY + archH && y < h; y++)
            {
                float t = (y - baseY) / (float)archH;
                float hw = archW * 0.5f * (t < 0.55f ? 1f : Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow((t - 0.55f) / 0.45f, 2f))));
                for (int x = Mathf.Max(0, (int)(cx - hw)); x <= Mathf.Min(w - 1, (int)(cx + hw)); x++)
                {
                    float lx = Mathf.Abs(x - cx) / Mathf.Max(1f, hw);
                    Color c;
                    if (lx < 0.68f && t < 0.76f)
                    {
                        float heat = Mathf.Clamp01(1f - t * 0.85f) * (1f - lx * 0.4f);
                        c = Color.Lerp(lavaDeep, lavaHot, heat);
                    }
                    else
                    {
                        c = lx > 0.90f ? ink : stone;
                    }
                    BlendPixel(px, w, h, x, y, c, 0.96f);
                }
            }
        }

        private static void DrawBrokenSealStone(Color[] px, int w, int h, int cx, int baseY, int stoneW, int stoneH, Color runeBlue, Color runeCrimson)
        {
            Color stoneDark = Hex("#181A1F");
            Color stoneLight = Hex("#353942");
            Color ink = Hex("#09080A");

            for (int y = baseY; y < baseY + stoneH && y < h; y++)
            {
                float t = (y - baseY) / (float)stoneH;
                float hw = stoneW * 0.5f * (t < 0.78f ? Mathf.Lerp(1f, 0.86f, t / 0.78f) : Mathf.Lerp(0.86f, 0.25f, (t - 0.78f) / 0.22f));
                int x0 = Mathf.Max(0, (int)(cx - hw));
                int x1 = Mathf.Min(w - 1, (int)(cx + hw));
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - cx) / Mathf.Max(1f, hw);
                    float n = Mathf.PerlinNoise(x * 0.08f, y * 0.07f);
                    Color c = Color.Lerp(stoneDark, stoneLight, (lx > 0f ? 0.60f : 0.25f) + n * 0.25f);

                    // Jagged pickaxe fracture diagonal across seal stone
                    float fractureY = 0.48f + lx * 0.24f + Mathf.Sin(lx * 11f) * 0.05f;
                    if (Mathf.Abs(t - fractureY) < 0.045f)
                        c = Color.Lerp(ink, runeCrimson, 0.78f);
                    else if (Mathf.Abs(t - fractureY) < 0.095f)
                        c = Color.Lerp(c, runeBlue, 0.25f);

                    if (x - x0 < 3 || x1 - x < 3) c = ink;
                    BlendPixel(px, w, h, x, y, c, 0.98f);
                }
            }

            // Pickaxe-cracked rune glow points
            DrawSoftDot(px, w, h, cx, baseY + stoneH * 0.48f, 44f, runeBlue, 0.28f);
            DrawSoftDot(px, w, h, cx + 18f, baseY + stoneH * 0.52f, 34f, runeCrimson, 0.35f);
            DrawSoftDot(px, w, h, cx, baseY + stoneH * 0.48f, 8f, Color.Lerp(runeBlue, Color.white, 0.35f), 0.92f);
        }

        private static void DrawIronPillar(Color[] px, int w, int h, int cx, int hw, Color dark, Color light, Color bronze, Color ink)
        {
            for (int y = 0; y < h; y++)
            {
                bool braceBand = (y % 130) < 18;
                for (int x = Mathf.Max(0, cx - hw); x <= Mathf.Min(w - 1, cx + hw); x++)
                {
                    float lx = (x - cx) / (float)Mathf.Max(1, hw);
                    Color c = braceBand
                        ? Color.Lerp(dark, bronze, 0.55f)
                        : Color.Lerp(dark, light, lx > 0f ? 0.55f : 0.20f);
                    if (Mathf.Abs(lx) > 0.88f) c = ink;
                    BlendPixel(px, w, h, x, y, c, 0.98f);
                }
            }
        }

        private static void DrawChain(Color[] px, int w, int h, int cx, int topY, int length, Color dark, Color light, Color ink)
        {
            for (int y = topY; y > topY - length && y >= 0; y -= 22)
            {
                bool wide = ((topY - y) / 22) % 2 == 0;
                DrawInkDisc(px, w, h, cx, y, wide ? 9f : 6f, light, ink, 2.5f);
                DrawInkDisc(px, w, h, cx, y, wide ? 3.5f : 2.0f, dark, dark, 0f);
            }
        }

        private static void DrawBrazier(Color[] px, int w, int h, int cx, int baseY, Color iron, Color bronze, Color ember, Color ink)
        {
            DrawSoftDot(px, w, h, cx, baseY + 62f, 88f, ember, 0.36f);
            for (int y = baseY; y < baseY + 46; y++)
            {
                float t = (y - baseY) / 46f;
                float hw = Mathf.Lerp(26f, 44f, t);
                for (int x = (int)(cx - hw); x <= (int)(cx + hw); x++)
                {
                    Color c = y > baseY + 34 ? Color.Lerp(bronze, ember, 0.45f) : iron;
                    if (Mathf.Abs(x - cx) > hw - 3) c = ink;
                    BlendPixel(px, w, h, x, y, c, 0.96f);
                }
            }
            DrawSoftDot(px, w, h, cx, baseY + 52f, 34f, Hex("#FFB74D"), 0.85f);
        }

        private static void DrawCornerBeam(Color[] px, int w, int h, bool left, Color ink, Color rim)
        {
            for (int i = 0; i < 290; i++)
            {
                float t = i / 290f;
                float bx = left ? Mathf.Lerp(-24f, 320f, t) : Mathf.Lerp(w + 24f, w - 320f, t);
                float by = Mathf.Lerp(190f, -18f, t);
                float r = Mathf.Lerp(48f, 18f, t);
                DrawInkDisc(px, w, h, bx, by, r, rim, ink, 5f);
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
                    Color c = border > 0f && d > r - border ? ink : fill;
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
                DrawSoftDot(px, w, h, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), halfThick, col, alpha);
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
