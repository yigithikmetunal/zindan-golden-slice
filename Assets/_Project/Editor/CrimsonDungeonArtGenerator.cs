using System.IO;
using UnityEditor;
using UnityEngine;

namespace Zindan.Editor
{
    /// <summary>
    /// Generates Chapter 5 (Kızıl Zindan — Külkanat Vaelgor) 2.5D parallax layers
    /// (Dungeon_BG, Dungeon_Mid, Dungeon_FG) and the dragon portrait (NPC_Vaelgor) when missing.
    /// Existing custom PNGs on disk are never overwritten unless explicitly regenerated.
    /// </summary>
    public static class CrimsonDungeonArtGenerator
    {
        private const string EnvDir = "Assets/_Project/Art/Environments";
        private const string PortraitsDir = "Assets/_Project/Art/Portraits";

        public const string DungeonBgPath = EnvDir + "/Dungeon_BG.png";
        public const string DungeonMidPath = EnvDir + "/Dungeon_Mid.png";
        public const string DungeonFgPath = EnvDir + "/Dungeon_FG.png";
        public const string NpcVaelgorPath = PortraitsDir + "/NPC_Vaelgor.png";

        [MenuItem("Tools/Zindan/Regenerate Crimson Dungeon Art")]
        public static void RegenerateAll()
        {
            EnsureDirs();
            WriteDungeonBg(DungeonBgPath);
            WriteDungeonMid(DungeonMidPath);
            WriteDungeonFg(DungeonFgPath);
            WriteNpcVaelgor(NpcVaelgorPath);
            AssetDatabase.Refresh();
            Debug.Log("[Zindan] Chapter 5 Kızıl Zindan art layers and NPC_Vaelgor.png generated.");
        }

        public static void EnsureDungeonArtExists()
        {
            EnsureDirs();
            bool changed = false;
            if (!File.Exists(DungeonBgPath)) { WriteDungeonBg(DungeonBgPath); changed = true; }
            if (!File.Exists(DungeonMidPath)) { WriteDungeonMid(DungeonMidPath); changed = true; }
            if (!File.Exists(DungeonFgPath)) { WriteDungeonFg(DungeonFgPath); changed = true; }
            if (!File.Exists(NpcVaelgorPath)) { WriteNpcVaelgor(NpcVaelgorPath); changed = true; }
            if (changed) AssetDatabase.Refresh();
        }

        private static void EnsureDirs()
        {
            if (!Directory.Exists(EnvDir)) Directory.CreateDirectory(EnvDir);
            if (!Directory.Exists(PortraitsDir)) Directory.CreateDirectory(PortraitsDir);
        }

        private static void WriteDungeonBg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];

            Color deepObsidian = Hex("#0B0608");
            Color basaltRed = Hex("#3A1014");
            Color magmaGlow = Hex("#E84A1A");
            Color ashMist = Hex("#6E241C");

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float n = Mathf.PerlinNoise(nx * 4.5f, ny * 5.2f);
                    float heat = Mathf.Exp(-Mathf.Pow(ny / 0.36f, 2f)) * (0.7f + 0.3f * n);
                    float archGlow = Mathf.Exp(-Mathf.Pow((nx - 0.5f) / 0.32f, 2f)) * Mathf.Exp(-Mathf.Pow((ny - 0.44f) / 0.28f, 2f));
                    Color c = Color.Lerp(deepObsidian, basaltRed, Mathf.Clamp01(ny * 0.4f + heat * 0.8f));
                    c = Color.Lerp(c, magmaGlow, Mathf.Clamp01(heat * 0.55f + archGlow * 0.45f));
                    c = Color.Lerp(c, ashMist, n * 0.16f);
                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }

            // Obsidian cathedral ribs & broken dragon chains
            DrawPillar(px, w, h, 140, 96, Hex("#100A0C"), Hex("#4A1614"));
            DrawPillar(px, w, h, 430, 68, Hex("#140B0D"), Hex("#591A16"));
            DrawPillar(px, w, h, 860, 74, Hex("#120A0C"), Hex("#521814"));
            DrawPillar(px, w, h, 1150, 98, Hex("#0E080A"), Hex("#3E1212"));

            // Cracked lava veins along floor
            for (int x = 0; x < w; x++)
            {
                float wave = Mathf.Sin(x * 0.015f) * 18f + Mathf.PerlinNoise(x * 0.03f, 2f) * 24f;
                int cy = (int)(62 + wave);
                for (int dy = -6; dy <= 6; dy++)
                {
                    int py = cy + dy;
                    if (py < 0 || py >= h) continue;
                    float fall = 1f - Mathf.Abs(dy) / 7f;
                    BlendPixel(px, w, h, x, py, Hex("#FF8828"), fall * 0.82f);
                }
            }

            SavePng(px, w, h, path);
        }

        private static void WriteDungeonMid(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);

            // Broken ancient chains hanging from ceiling and jagged basalt spires
            DrawChain(px, w, h, 260, 710, 220, Hex("#2A2224"), Hex("#8A3A24"));
            DrawChain(px, w, h, 1020, 710, 280, Hex("#2A2224"), Hex("#8A3A24"));
            DrawSpire(px, w, h, 90, 260, 110, Hex("#140C0E"));
            DrawSpire(px, w, h, 1190, 290, 120, Hex("#140C0E"));
            SavePng(px, w, h, path);
        }

        private static void WriteDungeonFg(string path)
        {
            const int w = 1280, h = 720;
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);

            // Framing jagged obsidian arch corners leaving center >75% wide open
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = x / (float)(w - 1);
                    float ny = y / (float)(h - 1);
                    float leftArch = (1f - nx) * 3.8f + (ny - 0.5f) * 0.6f;
                    float rightArch = nx * 3.8f + (ny - 0.5f) * 0.6f;
                    float topArch = ny;
                    if (leftArch > 3.55f || rightArch > 3.55f || (topArch > 0.90f && (nx < 0.25f || nx > 0.75f)))
                    {
                        float jag = Mathf.PerlinNoise(nx * 14f, ny * 14f);
                        if (jag > 0.30f)
                            px[y * w + x] = new Color(0.04f, 0.02f, 0.025f, 0.92f);
                    }
                }
            }

            SavePng(px, w, h, path);
        }

        private static void WriteNpcVaelgor(string path)
        {
            const int w = 640, h = 820;
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);

            Color scaleDark = Hex("#1A0D0E");
            Color scaleRim = Hex("#B83228");
            Color wingGlow = Hex("#FF681F");
            Color eyeGold = Hex("#FFD65A");

            // Swept-back obsidian dragon wings
            DrawEllipse(px, w, h, 175, 470, 155, 220, -0.45f, scaleDark, scaleRim);
            DrawEllipse(px, w, h, 465, 470, 155, 220, 0.45f, scaleDark, scaleRim);
            // Glowing wing embers
            DrawEllipse(px, w, h, 195, 455, 85, 130, -0.45f, wingGlow, wingGlow, 0.24f);
            DrawEllipse(px, w, h, 445, 455, 85, 130, 0.45f, wingGlow, wingGlow, 0.24f);

            // Muscular chest & neck silhouette
            DrawEllipse(px, w, h, 320, 310, 150, 230, 0f, scaleDark, scaleRim);
            // Glowing molten chest core cracks
            DrawEllipse(px, w, h, 320, 360, 46, 78, 0f, wingGlow, eyeGold, 0.72f);

            // Horned dragon head
            DrawEllipse(px, w, h, 320, 565, 102, 118, 0f, Hex("#201012"), scaleRim);
            DrawHorn(px, w, h, 245, 625, 150, 770, Hex("#3A2422"), Hex("#C86428"));
            DrawHorn(px, w, h, 395, 625, 490, 770, Hex("#3A2422"), Hex("#C86428"));

            // Fierce golden slit eyes
            DrawEllipse(px, w, h, 278, 578, 20, 9, -0.25f, eyeGold, Color.white);
            DrawEllipse(px, w, h, 362, 578, 20, 9, 0.25f, eyeGold, Color.white);

            SavePng(px, w, h, path);
        }

        private static void DrawPillar(Color[] px, int w, int h, int cx, int width, Color dark, Color rim)
        {
            int half = width / 2;
            for (int y = 0; y < h; y++)
            {
                for (int x = cx - half; x <= cx + half; x++)
                {
                    if (x < 0 || x >= w) continue;
                    float edge = Mathf.Abs(x - cx) / (float)Mathf.Max(1, half);
                    Color c = Color.Lerp(dark, rim, Mathf.Pow(edge, 3.2f) * 0.65f);
                    px[y * w + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }
        }

        private static void DrawChain(Color[] px, int w, int h, int cx, int yTop, int yBot, Color iron, Color heat)
        {
            for (int y = yBot; y <= yTop; y += 22)
            {
                for (int dy = -12; dy <= 12; dy++)
                {
                    for (int dx = -10; dx <= 10; dx++)
                    {
                        float r = (dx * dx) / 80f + (dy * dy) / 130f;
                        if (r > 0.55f && r < 1.05f)
                        {
                            int tx = cx + dx;
                            int ty = y + dy;
                            if (tx >= 0 && tx < w && ty >= 0 && ty < h)
                                px[ty * w + tx] = Color.Lerp(iron, heat, 1f - (y - yBot) / (float)Mathf.Max(1, yTop - yBot));
                        }
                    }
                }
            }
        }

        private static void DrawSpire(Color[] px, int w, int h, int cx, int height, int baseW, Color col)
        {
            for (int y = 0; y < height && y < h; y++)
            {
                float half = baseW * 0.5f * (1f - y / (float)height);
                for (int x = (int)(cx - half); x <= (int)(cx + half); x++)
                {
                    if (x >= 0 && x < w) px[y * w + x] = new Color(col.r, col.g, col.b, 0.96f);
                }
            }
        }

        private static void DrawEllipse(
            Color[] px, int w, int h, float cx, float cy, float rx, float ry, float angle,
            Color fill, Color rim, float alpha = 1f)
        {
            float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
            int pad = (int)Mathf.Max(rx, ry) + 4;
            int minX = Mathf.Max(0, (int)cx - pad), maxX = Mathf.Min(w - 1, (int)cx + pad);
            int minY = Mathf.Max(0, (int)cy - pad), maxY = Mathf.Min(h - 1, (int)cy + pad);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * ca + dy * sa;
                    float ly = -dx * sa + dy * ca;
                    float d = (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry);
                    if (d <= 1f)
                    {
                        Color c = Color.Lerp(fill, rim, Mathf.Pow(d, 2.6f) * 0.7f);
                        BlendPixel(px, w, h, x, y, c, alpha * Mathf.Clamp01((1f - d) * 8f));
                    }
                }
            }
        }

        private static void DrawHorn(Color[] px, int w, int h, float x0, float y0, float x1, float y1, Color body, Color edge)
        {
            const int steps = 80;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float x = Mathf.Lerp(x0, x1, t) + Mathf.Sin(t * Mathf.PI) * (x1 < x0 ? -24f : 24f);
                float y = Mathf.Lerp(y0, y1, t);
                float rad = Mathf.Lerp(26f, 4f, t);
                DrawEllipse(px, w, h, x, y, rad, rad, 0f, body, edge);
            }
        }

        private static void BlendPixel(Color[] px, int w, int h, int x, int y, Color src, float alpha)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || alpha <= 0f) return;
            Color dst = px[y * w + x];
            float outA = alpha + dst.a * (1f - alpha);
            if (outA <= 0.0001f) return;
            float r = (src.r * alpha + dst.r * dst.a * (1f - alpha)) / outA;
            float g = (src.g * alpha + dst.g * dst.a * (1f - alpha)) / outA;
            float b = (src.b * alpha + dst.b * dst.a * (1f - alpha)) / outA;
            px[y * w + x] = new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), Mathf.Clamp01(outA));
        }

        private static void SavePng(Color[] px, int w, int h, string path)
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
