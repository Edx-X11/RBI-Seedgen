// RBI World Tools, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RBI.WorldTools
{
    /// <summary>
    /// Procedural texture canvas (first written for Maddie's cozy world: prop textures, signs and gacha icons):
    /// a float/colour canvas with noise, shapes and a 5×7 bitmap font, height → tangent-space normal conversion,
    /// and PNG saving with correct importer settings (albedo sRGB / NormalMap).
    /// </summary>
    public sealed class RBITextureCanvas
    {
        public readonly int W, H;
        public readonly Color[] px;
        public readonly float[] height;

        public RBITextureCanvas(int w, int h, Color fill, float baseHeight = 0.5f)
        {
            W = w; H = h;
            px = new Color[w * h];
            height = new float[w * h];
            for (int i = 0; i < px.Length; i++) { px[i] = fill; height[i] = baseHeight; }
        }

        // ------------------------------------------------------------------ noise

        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        /// <summary>Tileable value noise (period = cells).</summary>
        public static float Value(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int m = cells;
            float a = Hash(((x0 % m) + m) % m, ((y0 % m) + m) % m, seed), b = Hash(((x0 + 1) % m + m) % m, ((y0 % m) + m) % m, seed);
            float c = Hash(((x0 % m) + m) % m, ((y0 + 1) % m + m) % m, seed), d = Hash(((x0 + 1) % m + m) % m, ((y0 + 1) % m + m) % m, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        public static float Fbm(float u, float v, int cells, int octaves, int seed)
        {
            float s = 0f, amp = 0.5f, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                s += Value(u, v, cells << o, seed + o * 31) * amp;
                norm += amp;
                amp *= 0.5f;
            }
            return s / norm;
        }

        // ------------------------------------------------------------------ drawing

        public int Idx(int x, int y) { return (((y % H) + H) % H) * W + (((x % W) + W) % W); }

        public void Set(int x, int y, Color c, float h = float.NaN)
        {
            int i = Idx(x, y);
            px[i] = c;
            if (!float.IsNaN(h)) height[i] = h;
        }

        public void Blend(int x, int y, Color c, float a, float h = float.NaN)
        {
            int i = Idx(x, y);
            px[i] = Color.Lerp(px[i], c, Mathf.Clamp01(a));
            if (!float.IsNaN(h)) height[i] = Mathf.Lerp(height[i], h, Mathf.Clamp01(a));
        }

        public void Rect(int x0, int y0, int w, int h, Color c, float ht = float.NaN)
        {
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++) Set(x, y, c, ht);
        }

        public void Frame(int x0, int y0, int w, int h, int t, Color c, float ht = float.NaN)
        {
            Rect(x0, y0, w, t, c, ht); Rect(x0, y0 + h - t, w, t, c, ht);
            Rect(x0, y0, t, h, c, ht); Rect(x0 + w - t, y0, t, h, c, ht);
        }

        public void Disc(float cx, float cy, float r, Color c, float ht = float.NaN, float soft = 1f)
        {
            for (int y = Mathf.FloorToInt(cy - r - 2); y <= Mathf.CeilToInt(cy + r + 2); y++)
                for (int x = Mathf.FloorToInt(cx - r - 2); x <= Mathf.CeilToInt(cx + r + 2); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01((r - d) / soft + 0.5f);
                    if (a > 0f) Blend(x, y, c, a, ht);
                }
        }

        public void Ring(float cx, float cy, float r, float t, Color c, float ht = float.NaN)
        {
            for (int y = Mathf.FloorToInt(cy - r - t - 2); y <= Mathf.CeilToInt(cy + r + t + 2); y++)
                for (int x = Mathf.FloorToInt(cx - r - t - 2); x <= Mathf.CeilToInt(cx + r + t + 2); x++)
                {
                    float d = Mathf.Abs(Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r);
                    float a = Mathf.Clamp01(t * 0.5f - d + 0.5f);
                    if (a > 0f) Blend(x, y, c, a, ht);
                }
        }

        public void Line(float x0, float y0, float x1, float y1, float t, Color c, float ht = float.NaN)
        {
            int n = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= n; i++)
            {
                float f = n == 0 ? 0f : (float)i / n;
                Disc(Mathf.Lerp(x0, x1, f), Mathf.Lerp(y0, y1, f), t * 0.5f, c, ht);
            }
        }

        /// <summary>Filled triangle (simple scanline via barycentric test).</summary>
        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col, float ht = float.NaN)
        {
            int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
            int y0 = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))), y1 = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
            float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
            if (Mathf.Abs(area) < 1e-3f) return;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float w0 = ((b.x - x) * (c.y - y) - (c.x - x) * (b.y - y)) / area;
                    float w1 = ((c.x - x) * (a.y - y) - (a.x - x) * (c.y - y)) / area;
                    float w2 = 1f - w0 - w1;
                    if (w0 >= 0f && w1 >= 0f && w2 >= 0f) Set(x, y, col, ht);
                }
        }

        // ------------------------------------------------------------------ 5×7 bitmap font (original pixel lettering)

        private static readonly Dictionary<char, string> Glyph = new Dictionary<char, string>
        {
            { 'A', ".###.#...##...#######...##...##...#" }, { 'B', "####.#...##...#####.#...##...#####." },
            { 'C', ".###.#...##....#....#....#...#.###." }, { 'D', "####.#...##...##...##...##...#####." },
            { 'E', "######....#....####.#....#....#####" }, { 'F', "######....#....####.#....#....#...." },
            { 'G', ".###.#...##....#.####...##...#.###." }, { 'H', "#...##...##...#######...##...##...#" },
            { 'I', ".###...#....#....#....#....#...###." }, { 'J', "..###...#....#....#....#.#..#..##.." },
            { 'K', "#...##..#.#.#..##...#.#..#..#.#...#" }, { 'L', "#....#....#....#....#....#....#####" },
            { 'M', "#...###.###.#.##.#.##...##...##...#" }, { 'N', "#...###..##.#.##..###...##...##...#" },
            { 'O', ".###.#...##...##...##...##...#.###." }, { 'P', "####.#...##...#####.#....#....#...." },
            { 'Q', ".###.#...##...##...##.#.##..#..##.#" }, { 'R', "####.#...##...#####.#.#..#..#.#...#" },
            { 'S', ".#####....#.....###.....#....#####." }, { 'T', "#####..#....#....#....#....#....#.." },
            { 'U', "#...##...##...##...##...##...#.###." }, { 'V', "#...##...##...##...##...#.#.#...#.." },
            { 'W', "#...##...##...##.#.##.#.###.###...#" }, { 'X', "#...##...#.#.#...#...#.#.#...##...#" },
            { 'Y', "#...##...#.#.#...#....#....#....#.." }, { 'Z', "#####....#...#...#...#...#....#####" },
            { '0', ".###.#...##..###.#.###..##...#.###." }, { '1', "..#...##....#....#....#....#...###." },
            { '2', ".###.#...#....#...#...#...#...#####" }, { '3', "####.....#....#.###.....#....#####." },
            { '4', "...#...##..#.#.#..#.#####...#....#." }, { '5', "######....####.....#....#....#####." },
            { '6', ".###.#....#....####.#...##...#.###." }, { '7', "#####....#...#...#...#....#....#..." },
            { '8', ".###.#...##...#.###.#...##...#.###." }, { '9', ".###.#...##...#.####....#....#.###." },
            { '&', ".##..#..#.#.#...#...#.#.##..#..##.#" }, { '-', "...............###..............." + ".." },
            { '.', ".........................##...##..." }, { '\'', "..#....#...#......................." },
            { ':', ".......##..##.......##..##........." }, { '!', "..#....#....#....#....#.........#.." },
            { '/', "....#....#...#...#...#...#....#...." }, { '+', ".......#....#..#####..#....#......." },
        };

        /// The 5×7 bitmap of a character (35 cells, row by row from the top, '#' = on), or null if there isn't one.
        public static string GlyphBits(char c)
        {
            string g;
            return Glyph.TryGetValue(char.ToUpperInvariant(c), out g) ? g : null;
        }

        public static int TextWidth(string text, int scale) { return text.Length * 6 * scale - scale; }

        /// <summary>Draws text centred at (cx, cy) - cy is the vertical centre. 'ht' writes a height (emboss/deboss).</summary>
        public void Text(string text, int cx, int cy, int scale, Color ink, float ht = float.NaN, float italic = 0f)
        {
            int x = cx - TextWidth(text, scale) / 2;
            int top = cy + 7 * scale / 2;
            foreach (char raw in text.ToUpperInvariant())
            {
                string g;
                if (Glyph.TryGetValue(raw, out g))
                    for (int row = 0; row < 7; row++)
                        for (int col = 0; col < 5; col++)
                            if (g[row * 5 + col] == '#')
                                for (int dy = 0; dy < scale; dy++)
                                    for (int dx = 0; dx < scale; dx++)
                                    {
                                        int yy = top - row * scale - dy;
                                        int sh = Mathf.RoundToInt((yy - cy) * italic);
                                        Set(x + col * scale + dx + sh, yy, ink, ht);
                                    }
                x += 6 * scale;
            }
        }

        // ------------------------------------------------------------------ output

        public Color[] NormalMap(float strength)
        {
            Color[] n = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float l = height[Idx(x - 1, y)], r = height[Idx(x + 1, y)], d = height[Idx(x, y - 1)], u = height[Idx(x, y + 1)];
                    Vector3 v = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    n[y * W + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }
            return n;
        }

        public void Blur(int radius)
        {
            float[] tmp = new float[height.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                float[] src = pass == 0 ? height : tmp, dst = pass == 0 ? tmp : height;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float s = 0f;
                        for (int k = -radius; k <= radius; k++) s += pass == 0 ? src[Idx(x + k, y)] : src[Idx(x, y + k)];
                        dst[y * W + x] = s / (2 * radius + 1);
                    }
            }
        }

        public Texture2D SaveAlbedo(string folder, string file, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            return Save(folder, file, px, false, wrap);
        }

        public Texture2D SaveNormal(string folder, string file, float strength, TextureWrapMode wrap = TextureWrapMode.Repeat)
        {
            return Save(folder, file, NormalMap(strength), true, wrap);
        }

        private Texture2D Save(string folder, string file, Color[] data, bool normal, TextureWrapMode wrap)
        {
            EnsureFolder(folder);
            string path = folder + "/" + file + ".png";
            Texture2D t = new Texture2D(W, H, TextureFormat.RGBA32, false, normal);
            t.SetPixels(data);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = wrap;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 4;
            ti.maxTextureSize = Mathf.Max(W, H);
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Creates an Assets/... folder (and its parents) if missing.</summary>
        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            int cut = folder.LastIndexOf('/');
            string parent = folder.Substring(0, cut);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(cut + 1));
        }

        /// <summary>Reads an existing image file's pixels WITHOUT touching its asset or importer.</summary>
        public static Texture2D ReadPixelsFromFile(string assetPath)
        {
            if (!File.Exists(assetPath)) return null;
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            return t.LoadImage(File.ReadAllBytes(assetPath)) ? t : null;
        }
    }
}
#endif
