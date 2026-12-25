using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zindan.Editor
{
    /// <summary>
    /// Generates hand-inked dark gothic Chapter 4 (Zümrüt Yeraltı Şehri)
    /// 2.5D parallax layers (Undercity_BG, Undercity_Mid, Undercity_FG) and the portrait of
    /// Sör Cassian (NPC_Cassian) whenever custom PNGs are not present.
    /// Existing custom PNGs on disk are never overwritten unless explicitly regenerated.
    /// </summary>
    public static class UndercityArtGenerator
    {
        private const string EnvDir = "Assets/_Project/Art/Environments";
        private const string PortraitsDir = "Assets/_Project/Art/Portraits";

        public const string UndercityBgPath = EnvDir + "/Undercity_BG.png";
        public const string UndercityMidPath = EnvDir + "/Undercity_Mid.png";
        public const string UndercityFgPath = EnvDir + "/Undercity_FG.png";
        public const string NpcCassianPath = PortraitsDir + "/NPC_Cassian.png";

        [MenuItem("Tools/Zindan/Regenerate Undercity Art")]
        public static void RegenerateAll()
        {
            EnsureDirs();
            WriteUndercityBg(UndercityBgPath);
            WriteUndercityMid(UndercityMidPath);
            WriteUndercityFg(UndercityFgPath);
            WriteNpcCassian(NpcCassianPath);
            AssetDatabase.Refresh();
            Debug.Log("[Zindan] Chapter 4 Zümrüt Yeraltı Şehri art layers and NPC_Cassian.png generated.");
        }

        public static void EnsureUndercityArtExists()
        {
            EnsureDirs();
            bool changed = false;
            if (!File.Exists(UndercityBgPath)) { WriteUndercityBg(UndercityBgPath); changed = true; }
            if (!File.Exists(UndercityMidPath)) { WriteUndercityMid(UndercityMidPath); changed = true; }
            if (!File.Exists(UndercityFgPath)) { WriteUndercityFg(UndercityFgPath); changed = true; }
            if (!File.Exists(NpcCassianPath)) { WriteNpcCassian(NpcCassianPath); changed = true; }
            if (changed) AssetDatabase.Refresh();
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(EnvDir)) Directory.CreateDirectory(EnvDir);
            if (!Directory.Exists(PortraitsDir)) Directory.CreateDirectory(PortraitsDir);
        }

        // ======================== 1. Undercity_BG (1280x720 Opaque) ========================

        private static void WriteUndercityBg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color deepAbyss = Hex("#061316");
            Color tealMid = Hex("#0D4A4B");
            Color emeraldGlow = Hex("#20E3C2");
            Color stoneDark = Hex("#0B1417");
            Color windowGold = Hex("#F5B84C");

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);

                    // Glowing bioluminescent cavern backdrop
                    float glowCenter = Mathf.Exp(-Mathf.Pow((ny - 0.62f) / 0.28f, 2f)) * Mathf.Exp(-Mathf.Pow((nx - 0.48f) / 0.52f, 2f));
                    float mistN = Mathf.PerlinNoise(nx * 5.2f, ny * 6.5f);
                    Color c = Color.Lerp(deepAbyss, tealMid, Mathf.Clamp01(glowCenter * 1.15f + mistN * 0.25f));
                    c = Color.Lerp(c, emeraldGlow, Mathf.Pow(glowCenter, 1.8f) * 0.42f * (0.65f + 0.35f * mistN));

                    // Volumetric turquoise shafts from upper cavern fissures
                    float shaft1 = Mathf.Exp(-Mathf.Pow((nx - 0.28f + (ny - 0.8f) * 0.30f) * 12f, 2f));
                    float shaft2 = Mathf.Exp(-Mathf.Pow((nx - 0.66f - (ny - 0.8f) * 0.24f) * 10f, 2f));
                    c += new Color(0.12f, 0.56f, 0.52f, 0f) * (shaft1 + shaft2) * ny * 0.28f;

                    px[y * w + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
            }

            // Massive arched stone ribs & background cavern columns
            DrawCavernArch(px, w, h, 300, 390, 48, stoneDark, tealMid);
            DrawCavernArch(px, w, h, 960, 420, 56, stoneDark, tealMid);
            DrawPillar(px, w, h, 145, 76, stoneDark, Hex("#163438"));
            DrawPillar(px, w, h, 520, 58, stoneDark, Hex("#143B3C"));
            DrawPillar(px, w, h, 860, 68, stoneDark, Hex("#123638"));
            DrawPillar(px, w, h, 1135, 84, stoneDark, Hex("#152D32"));

            // Layered gothic spires & tiny golden city windows
            var rng = new System.Random(1409);
            for (int i = 0; i < 34; i++)
            {
                int sx = rng.Next(20, w - 20);
                int sw = rng.Next(28, 72);
                int sh = rng.Next(120, 360);
                DrawGothicSpire(px, w, h, sx, 0, sw, sh, stoneDark, windowGold, emeraldGlow, rng);
            }

            // Sweeping emerald-mist valley & arched bridges
            DrawBridge(px, w, h, 60, 740, 220, stoneDark, emeraldGlow);
            DrawBridge(px, w, h, 520, 1240, 290, stoneDark, emeraldGlow);

            // Drifting turquoise fog band
            for (int y = 0; y < (int)(h * 0.45f); y++)
            {
                float ny = y / (h * 0.45f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float m = Mathf.PerlinNoise(nx * 6.4f + 2f, ny * 4.8f + 5f);
                    float a = m * m * Mathf.Sin(ny * Mathf.PI) * 0.30f;
                    BlendPixel(px, w, h, x, y, Hex("#1FA69B"), a);
                }
            }

            SavePng(path, w, h, px);
        }

        // ======================== 2. Undercity_Mid (1280x720 Transparent) ========================

        private static void WriteUndercityMid(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            Color stone = Hex("#0D181B");
            Color rim = Hex("#216969");
            Color lantern = Hex("#2EEBD0");
            Color warm = Hex("#F5B84C");

            // Side gothic arched bridge piers leaving central NPC stage clear
            DrawPillar(px, w, h, 96, 56, stone, rim);
            DrawPillar(px, w, h, w - 110, 62, stone, rim);

            // Stone viaduct lanterns flanking left & right
            DrawSoftDot(px, w, h, 240, 310, 56f, lantern, 0.42f);
            DrawSoftDot(px, w, h, 240, 310, 10f, warm, 0.90f);
            DrawSoftDot(px, w, h, w - 260, 325, 62f, lantern, 0.40f);
            DrawSoftDot(px, w, h, w - 260, 325, 11f, warm, 0.92f);

            // Low parapet stone railing along bottom edge
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float edge = Mathf.Clamp01(Mathf.Abs(nx - 0.5f) * 2.2f - 0.25f);
                int bh = (int)(h * (0.04f + edge * 0.09f));
                for (int y = 0; y < bh; y++)
                {
                    Color c = y > bh - 5 ? rim : stone;
                    BlendPixel(px, w, h, x, y, c, 0.94f);
                }
            }

            // Rising emerald mist wisps
            for (int y = 0; y < (int)(h * 0.30f); y++)
            {
                float ny = y / (h * 0.30f);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float m = Mathf.PerlinNoise(nx * 5.8f + 7f, ny * 5.1f);
                    BlendPixel(px, w, h, x, y, Hex("#20E3C2"), m * m * Mathf.Sin(ny * Mathf.PI) * 0.20f);
                }
            }

            SavePng(path, w, h, px);
        }

        // ======================== 3. Undercity_FG (1280x720 Transparent) ========================

        private static void WriteUndercityFg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            Color fgInk = Hex("#050A0C");
            Color tealRim = Hex("#154043");

            // Overhead gothic cavern arch framing top edges
            for (int x = 0; x < w; x++)
            {
                float nx = x / (float)(w - 1);
                float side = Mathf.Pow(Mathf.Abs(nx - 0.5f) * 2f, 1.5f);
                float jagged = Mathf.PerlinNoise(nx * 14f, 1.7f) * 0.06f;
                int topDepth = (int)(h * (0.06f + side * 0.34f + jagged));
                for (int y = h - 1; y >= h - topDepth && y >= 0; y--)
                {
                    float d = (y - (h - topDepth)) / (float)Mathf.Max(1, topDepth);
                    Color c = Color.Lerp(tealRim, fgInk, Mathf.Clamp01(d * 1.8f));
                    BlendPixel(px, w, h, x, y, c, Mathf.Clamp01(d * 4f) * 0.98f);
                }
            }

            // Corner stone silhouettes at bottom left/right
            DrawCornerRailing(px, w, h, true, fgInk, tealRim);
            DrawCornerRailing(px, w, h, false, fgInk, tealRim);

            SavePng(path, w, h, px);
        }

        // ======================== 4. NPC_Cassian (768x1024 Transparent) ========================

        private static void WriteNpcCassian(string path)
        {
            const int w = 768, h = 1024;
            var px = new Color[w * h];

            Color cloakLight = Hex("#D8DFE6");
            Color cloakShade = Hex("#7F8C99");
            Color tunic = Hex("#6F1E22");
            Color tunicLight = Hex("#9E2E32");
            Color steel = Hex("#383E45");
            Color steelLight = Hex("#7A848E");
            Color gold = Hex("#D4A843");
            Color skin = Hex("#C8A28A");
            Color skinShade = Hex("#7B5746");
            Color hair = Hex("#2B1D17");
            Color ink = Hex("#0B0C0E");
            Color crimsonEdge = Hex("#C82830");

            float cx = w * 0.49f;

            // Two-handed greatsword angled diagonally across lower body
            DrawLine(px, w, h, cx - 220f, 120f, cx + 190f, 360f, 13f, steelLight, 1f);
            DrawLine(px, w, h, cx - 220f, 120f, cx + 190f, 360f, 4f, crimsonEdge, 0.72f);
            DrawLine(px, w, h, cx - 195f, 225f, cx - 135f, 115f, 9f, gold, 1f); // crossguard

            // Sweeping white cloak behind shoulders
            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)h;
                if (ny > 0.69f) continue;

                float halfW = ny < 0.56f
                    ? Mathf.Lerp(265f, 220f, ny / 0.56f)
                    : Mathf.Lerp(220f, 118f, (ny - 0.56f) / 0.13f);
                halfW += Mathf.Sin(ny * 14f) * 14f;

                int x0 = Mathf.Max(0, (int)(cx - halfW));
                int x1 = Mathf.Min(w - 1, (int)(cx + halfW));
                for (int x = x0; x <= x1; x++)
                {
                    float lx = (x - cx) / Mathf.Max(1f, halfW);
                    float fold = Mathf.PerlinNoise(x * 0.025f, y * 0.015f);
                    Color c;
                    // White cloak draped over shoulders & outer arms; crimson tunic + dark armor center
                    if (ny > 0.45f || Mathf.Abs(lx) > 0.58f)
                        c = Color.Lerp(cloakShade, cloakLight, 0.45f + fold * 0.52f + (lx > 0f ? 0.12f : -0.08f));
                    else if (Mathf.Abs(lx) < 0.28f && ny > 0.20f)
                        c = Color.Lerp(tunic, tunicLight, fold * 0.8f);
                    else
                        c = Color.Lerp(steel, steelLight, fold * 0.7f);

                    if (x - x0 < 5 || x1 - x < 5) c = ink;
                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }

            // Gold sun brooch on right shoulder
            DrawInkDisc(px, w, h, cx - 102f, 598f, 24f, gold, ink, 3f);
            DrawSoftDot(px, w, h, cx - 102f, 598f, 34f, gold, 0.35f);

            // Long swept-back dark hair behind head
            for (int y = 580; y <= 880; y++)
            {
                float t = (y - 580f) / 300f;
                float hw = Mathf.Lerp(102f, 74f, t);
                for (int x = (int)(cx - hw - 18f); x <= (int)(cx + hw - 8f); x++)
                {
                    if (x < 0 || x >= w) continue;
                    BlendPixel(px, w, h, x, y, hair, 0.96f);
                }
            }

            // Head & determined face
            Vector2 head = new Vector2(cx + 2f, 756f);
            for (int y = 640; y <= 885; y++)
            {
                for (int x = (int)(head.x - 98f); x <= (int)(head.x + 98f); x++)
                {
                    if (x < 0 || x >= w) continue;
                    float dx = (x - head.x) / 80f;
                    float dy = (y - head.y) / 112f;
                    float d = dx * dx + dy * dy;
                    if (d > 1.0f) continue;

                    Color c = Color.Lerp(skinShade, skin, Mathf.Clamp01(0.55f + dx * 0.45f));
                    if (dy < -0.22f) c = Color.Lerp(c, hair, 0.85f); // neat dark beard
                    if (dy > 0.48f) c = hair;
                    if (d > 0.89f) c = ink;
                    BlendPixel(px, w, h, x, y, c, 1f);
                }
            }

            SavePng(path, w, h, px);
        }

        // ======================== Drawing Primitives ========================

        private static void DrawCavernArch(Color[] px, int w, int h, int cx, int rx, int thick, Color dark, Color rim)
        {
            for (int x = Mathf.Max(0, cx - rx); x <= Mathf.Min(w - 1, cx + rx); x++)
            {
                float t = (x - cx) / (float)rx;
                int y = (int)(h * (0.86f - t * t * 0.52f));
                for (int oy = -thick; oy <= thick; oy++)
                {
                    Color c = oy < -thick + 8 ? rim : dark;
                    BlendPixel(px, w, h, x, y + oy, c, 0.90f);
                }
            }
        }

        private static void DrawPillar(Color[] px, int w, int h, int cx, int hw, Color dark, Color rim)
        {
            for (int y = 0; y < h; y++)
            {
                float flare = 1f + Mathf.Pow(Mathf.Abs(y / (float)h - 0.5f) * 2f, 2f) * 0.35f;
                int pw = (int)(hw * flare);
                for (int x = Mathf.Max(0, cx - pw); x <= Mathf.Min(w - 1, cx + pw); x++)
                {
                    float lx = (x - cx) / (float)Mathf.Max(1, pw);
                    Color c = Mathf.Abs(lx) > 0.82f ? rim : dark;
                    BlendPixel(px, w, h, x, y, c, 0.96f);
                }
            }
        }

        private static void DrawGothicSpire(Color[] px, int w, int h, int cx, int baseY, int sw, int sh, Color stone, Color gold, Color teal, System.Random rng)
        {
            for (int y = baseY; y < baseY + sh && y < h; y++)
            {
                float t = (y - baseY) / (float)sh;
                float hw = sw * 0.5f * (1f - t * t * 0.85f);
                for (int x = Mathf.Max(0, (int)(cx - hw)); x <= Mathf.Min(w - 1, (int)(cx + hw)); x++)
                {
                    BlendPixel(px, w, h, x, y, stone, 0.94f);
                }
                if (t > 0.10f && t < 0.85f && y % 16 == 0 && rng.NextDouble() > 0.45)
                {
                    int wx = cx + rng.Next(-(int)Mathf.Max(1, hw * 0.6f), (int)Mathf.Max(1, hw * 0.6f) + 1);
                    Color wc = rng.NextDouble() > 0.25 ? gold : teal;
                    DrawSoftDot(px, w, h, wx, y, 3.2f, wc, 0.85f);
                }
            }
        }

        private static void DrawBridge(Color[] px, int w, int h, int x0, int x1, int yBase, Color dark, Color glow)
        {
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(w - 1, x1); x++)
            {
                float t = (x - x0) / (float)Mathf.Max(1, x1 - x0);
                int y = yBase + (int)(Mathf.Sin(t * Mathf.PI) * 44f);
                for (int oy = -10; oy <= 6; oy++)
                {
                    BlendPixel(px, w, h, x, y + oy, oy > 2 ? glow : dark, oy > 2 ? 0.35f : 0.92f);
                }
            }
        }

        private static void DrawCornerRailing(Color[] px, int w, int h, bool left, Color ink, Color rim)
        {
            for (int i = 0; i < 240; i++)
            {
                float t = i / 240f;
                float bx = left ? Mathf.Lerp(-20f, 310f, t) : Mathf.Lerp(w + 20f, w - 310f, t);
                float by = Mathf.Lerp(175f, -15f, t);
                DrawInkDisc(px, w, h, bx, by, Mathf.Lerp(44f, 16f, t), rim, ink, 5f);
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
                    BlendPixel(px, w, h, x, y, col, Mathf.Pow(1f - d / r, 1.9f) * alpha);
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
