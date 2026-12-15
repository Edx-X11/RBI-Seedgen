// RBI Terrain for Unity, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The plain-C# half of the importer: reading a .rbiterrain package (a zip made by the RBI Terrain command line),
// resampling its height grid for a Unity terrain, grouping its land cover into terrain layers, and turning building
// footprints into triangles. No Unity types here, so all of it is tested outside Unity on every push.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace RBI.TerrainImport
{
    public class TerrainPackage
    {
        public string name = "";
        public double cellMetres;
        public int width, height;
        public float minHeight, maxHeight;
        public double[] box = new double[4];
        public double[] centre = new double[2];
        public float[] heights;          // row-major, north row first
        public byte[] landcover;         // same layout
        public List<Building> buildings = new List<Building>();
        public List<Way> ways = new List<Way>();
        public string credits = "";

        public float WidthMetres { get { return (float)(width * cellMetres); } }
        public float DepthMetres { get { return (float)(height * cellMetres); } }
    }

    public class Building
    {
        public double[] ring = new double[0];   // x east, y north, metres from the centre: x0, y0, x1, y1...
        public float height, ground;
        public string type = "", name = "";
    }

    public class Way
    {
        public double[] line = new double[0];
        public string kind = "", type = "", name = "";
        public float width;
        public bool bridge, tunnel;
    }

    public static class TerrainRules
    {
        // ------------------------------------------------------------------ reading the package

        public static TerrainPackage Read(byte[] zipBytes)
        {
            var files = new Dictionary<string, byte[]>();
            using (var zip = new ZipArchive(new MemoryStream(zipBytes), ZipArchiveMode.Read))
                foreach (var e in zip.Entries)
                    using (var s = e.Open())
                    using (var m = new MemoryStream())
                    {
                        s.CopyTo(m);
                        files[e.FullName] = m.ToArray();
                    }
            if (!files.ContainsKey("terrain.json")) throw new InvalidDataException("Not an RBI Terrain package: there's no terrain.json inside.");
            var meta = Json.Parse(Encoding.UTF8.GetString(files["terrain.json"])) as Dictionary<string, object>;
            if (meta == null || Str(meta, "format") != "rbi-terrain") throw new InvalidDataException("terrain.json isn't an RBI Terrain description.");
            if (Num(meta, "version") > 1) throw new InvalidDataException("This package is format version " + Num(meta, "version") + "; this importer reads version 1. Update RBI Terrain in VCC.");

            var p = new TerrainPackage
            {
                name = Str(meta, "name"),
                cellMetres = Num(meta, "cellMetres"),
                width = (int)Num(meta, "width"),
                height = (int)Num(meta, "height"),
                minHeight = (float)Num(meta, "minHeight"),
                maxHeight = (float)Num(meta, "maxHeight"),
                box = Nums(meta, "box"),
                centre = Nums(meta, "centre"),
            };
            if (p.width < 2 || p.height < 2 || p.cellMetres <= 0) throw new InvalidDataException("terrain.json has no usable size.");
            int n = p.width * p.height;
            p.heights = Floats(Need(files, "heights.f32"), n);
            p.landcover = files.ContainsKey("landcover.u8") ? files["landcover.u8"] : new byte[n];
            if (p.landcover.Length != n) throw new InvalidDataException("landcover.u8 is the wrong size for " + p.width + " x " + p.height + ".");
            if (files.ContainsKey("CREDITS.txt")) p.credits = Encoding.UTF8.GetString(files["CREDITS.txt"]).Trim();
            if (files.ContainsKey("features.json")) ReadFeatures(p, Encoding.UTF8.GetString(files["features.json"]));
            return p;
        }

        private static void ReadFeatures(TerrainPackage p, string text)
        {
            var f = Json.Parse(text) as Dictionary<string, object>;
            if (f == null) return;
            object list;
            if (f.TryGetValue("buildings", out list) && list is List<object>)
                foreach (var o in (List<object>)list)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    var b = new Building { ring = Nums(d, "ring"), height = (float)Num(d, "height"), ground = (float)Num(d, "ground"), type = Str(d, "type"), name = Str(d, "name") };
                    if (b.ring.Length >= 6 && b.height > 0) p.buildings.Add(b);
                }
            if (f.TryGetValue("ways", out list) && list is List<object>)
                foreach (var o in (List<object>)list)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    var w = new Way { line = Nums(d, "line"), kind = Str(d, "kind"), type = Str(d, "type"), name = Str(d, "name"), width = (float)Num(d, "width"), bridge = Bool(d, "bridge"), tunnel = Bool(d, "tunnel") };
                    if (w.line.Length >= 4) p.ways.Add(w);
                }
        }

        private static byte[] Need(Dictionary<string, byte[]> files, string name)
        {
            byte[] b;
            if (!files.TryGetValue(name, out b)) throw new InvalidDataException("The package has no " + name + ".");
            return b;
        }

        private static float[] Floats(byte[] b, int n)
        {
            if (b.Length != n * 4) throw new InvalidDataException("heights.f32 is the wrong size: " + b.Length + " bytes for " + n + " cells.");
            var f = new float[n];
            for (int i = 0; i < n; i++)
            {
                f[i] = BitConverter.IsLittleEndian ? BitConverter.ToSingle(b, i * 4)
                    : BitConverter.ToSingle(new[] { b[i * 4 + 3], b[i * 4 + 2], b[i * 4 + 1], b[i * 4] }, 0);
                if (float.IsNaN(f[i]) || float.IsInfinity(f[i])) f[i] = 0;
            }
            return f;
        }

        private static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is string ? (string)v : ""; }
        private static double Num(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is double ? (double)v : 0; }
        private static bool Bool(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
        private static double[] Nums(Dictionary<string, object> d, string k)
        {
            object v;
            if (!d.TryGetValue(k, out v) || !(v is List<object>)) return new double[0];
            var l = (List<object>)v;
            var r = new List<double>(l.Count);
            foreach (var x in l)
            {
                if (x is double) r.Add((double)x);
                else if (x is List<object>) foreach (var y in (List<object>)x) if (y is double) r.Add((double)y);   // [[x, y], ...] works too
            }
            return r.ToArray();
        }

        // ------------------------------------------------------------------ heights

        /// The Unity heightmap size for a grid: the smallest 2^n + 1 that keeps every cell, capped (33..4097).
        public static int HeightmapSize(int width, int height, int cap)
        {
            int need = Math.Max(width, height), s = 33;
            while (s < need && s < cap) s = (s - 1) * 2 + 1;
            return Math.Min(s, Math.Max(33, cap));
        }

        /// The height grid resampled to size x size, 0..1 between min and max, laid out Unity's way: [z, x] with
        /// z = 0 at the south edge.
        public static float[,] UnityHeights(TerrainPackage p, int size)
        {
            var r = new float[size, size];
            float range = Math.Max(p.maxHeight - p.minHeight, 0.01f);
            for (int z = 0; z < size; z++)
                for (int x = 0; x < size; x++)
                {
                    // x across west->east, z up south->north, sampled on the cell-centre grid
                    double gx = (double)x / (size - 1) * (p.width - 1);
                    double gyFromSouth = (double)z / (size - 1) * (p.height - 1);
                    double row = (p.height - 1) - gyFromSouth;
                    r[z, x] = Clamp01((Sample(p, gx, row) - p.minHeight) / range);
                }
            return r;
        }

        /// Bilinear height at a fractional (col, row).
        public static float Sample(TerrainPackage p, double col, double row)
        {
            col = Math.Max(0, Math.Min(p.width - 1, col));
            row = Math.Max(0, Math.Min(p.height - 1, row));
            int c0 = (int)Math.Floor(col), r0 = (int)Math.Floor(row);
            int c1 = Math.Min(c0 + 1, p.width - 1), r1 = Math.Min(r0 + 1, p.height - 1);
            float tx = (float)(col - c0), ty = (float)(row - r0);
            float a = p.heights[r0 * p.width + c0], b = p.heights[r0 * p.width + c1];
            float c = p.heights[r1 * p.width + c0], d = p.heights[r1 * p.width + c1];
            return Lerp(Lerp(a, b, tx), Lerp(c, d, tx), ty);
        }

        /// Ground height at metres from the centre (x east, y north).
        public static float GroundAt(TerrainPackage p, double x, double y)
        {
            double col = (x + p.WidthMetres / 2.0) / p.cellMetres - 0.5;
            double row = (p.DepthMetres / 2.0 - y) / p.cellMetres - 0.5;
            return Sample(p, col, row);
        }

        // ------------------------------------------------------------------ land cover

        public const int Layers = 8;
        public static readonly string[] LayerNames = { "Grass", "Water", "Woodland", "Farmland", "Town", "Sand and rock", "Moor and wetland", "Roads and paths" };
        // Colours for each layer (0xRRGGBB), from the land classes they hold.
        public static readonly int[] LayerColours = { 0x7fa65a, 0x3f7ea6, 0x3d6b3a, 0xa7b86a, 0xb7a49b, 0xb9ad8f, 0x857a66, 0x5b5560 };

        /// Which terrain layer a land cover code paints (codes: see Package-Format on the RBI Terrain wiki).
        public static int LayerOf(int code)
        {
            switch (code)
            {
                case 1: return 1;                 // water
                case 2: return 2;                 // wood
                case 3: return 3;                 // farmland
                case 4: case 5: case 12: return 4; // residential, industrial, building
                case 7: case 8: return 5;         // sand, rock
                case 9: case 10: return 6;        // wetland, heath
                case 11: case 13: case 14: return 7; // road, rail, path
                default: return 0;                // grass, park, cemetery, unknown
            }
        }

        /// The splat map at size x size, [z, x, layer] like Unity's alphamaps, each texel the mix of the land cover
        /// under it (box-sampled, so thin roads still show at low resolutions).
        public static float[,,] Alphamaps(TerrainPackage p, int size)
        {
            var a = new float[size, size, Layers];
            double sx = (double)p.width / size, sz = (double)p.height / size;
            for (int z = 0; z < size; z++)
                for (int x = 0; x < size; x++)
                {
                    int c0 = (int)(x * sx), c1 = Math.Max(c0 + 1, (int)((x + 1) * sx));
                    int rs0 = (int)(z * sz), rs1 = Math.Max(rs0 + 1, (int)((z + 1) * sz));   // rows counted from the south
                    int count = 0;
                    for (int rs = rs0; rs < rs1 && rs < p.height; rs++)
                        for (int c = c0; c < c1 && c < p.width; c++)
                        {
                            int row = p.height - 1 - rs;
                            a[z, x, LayerOf(p.landcover[row * p.width + c])] += 1f;
                            count++;
                        }
                    if (count == 0) { a[z, x, 0] = 1f; continue; }
                    for (int l = 0; l < Layers; l++) a[z, x, l] /= count;
                }
            return a;
        }

        /// The height lochs and rivers are laid at: the middle water cell's height, or NaN when there's no water.
        public static float WaterLevel(TerrainPackage p)
        {
            var w = new List<float>();
            for (int i = 0; i < p.landcover.Length; i++) if (p.landcover[i] == 1) w.Add(p.heights[i]);
            if (w.Count == 0) return float.NaN;
            w.Sort();
            return w[w.Count / 2];
        }

        // ------------------------------------------------------------------ buildings

        /// Triangles for a footprint (flat x, y pairs, either winding, an optional repeated last point), as indices
        /// into the footprint's points, all wound counter-clockwise seen from above. Ear clipping; never throws.
        public static List<int> Triangulate(double[] ring)
        {
            var pts = Points(ring);
            var tris = new List<int>();
            int n = pts.Count;
            if (n < 3) return tris;
            var idx = new List<int>();
            bool ccw = Area(pts) > 0;
            for (int i = 0; i < n; i++) idx.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < n * n)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(pts[a], pts[b], pts[c]) <= 1e-9) continue;   // reflex or flat
                    bool inside = false;
                    foreach (int k in idx)
                        if (k != a && k != b && k != c && InTriangle(pts[k], pts[a], pts[b], pts[c])) { inside = true; break; }
                    if (inside) continue;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;   // a self-crossing footprint: fan the rest rather than lose the roof
            }
            for (int i = 1; i + 1 < idx.Count; i++) { tris.Add(idx[0]); tris.Add(idx[i]); tris.Add(idx[i + 1]); }
            return tris;
        }

        /// The footprint's points without a repeated closing point.
        public static List<double[]> Points(double[] ring)
        {
            var pts = new List<double[]>();
            for (int i = 0; i + 1 < ring.Length; i += 2) pts.Add(new[] { ring[i], ring[i + 1] });
            if (pts.Count > 1 && Math.Abs(pts[0][0] - pts[pts.Count - 1][0]) < 1e-9 && Math.Abs(pts[0][1] - pts[pts.Count - 1][1]) < 1e-9)
                pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        public static double Area(List<double[]> pts)
        {
            double s = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % pts.Count];
                s += a[0] * b[1] - b[0] * a[1];
            }
            return s / 2;
        }

        private static double Cross(double[] a, double[] b, double[] c) { return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]); }

        private static bool InTriangle(double[] p, double[] a, double[] b, double[] c)
        {
            double d1 = Cross(a, b, p), d2 = Cross(b, c, p), d3 = Cross(c, a, p);
            return d1 >= 0 && d2 >= 0 && d3 >= 0;
        }

        private static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        private static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
    }

    /// A small JSON reader: objects become Dictionary<string, object>, arrays List<object>, numbers double.
    public static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Value(s, ref i);
            return v;
        }

        private static object Value(string s, ref int i)
        {
            Skip(s, ref i);
            if (i >= s.Length) throw new InvalidDataException("JSON ended early");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Skip(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true)
                {
                    Skip(s, ref i);
                    string k = Text(s, ref i);
                    Skip(s, ref i);
                    if (s[i] != ':') throw new InvalidDataException("JSON: expected : at " + i);
                    i++;
                    d[k] = Value(s, ref i);
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return d; }
                    throw new InvalidDataException("JSON: expected , or } at " + i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Skip(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Value(s, ref i));
                    Skip(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return l; }
                    throw new InvalidDataException("JSON: expected , or ] at " + i);
                }
            }
            if (c == '"') return Text(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int start = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (start == i) throw new InvalidDataException("JSON: unexpected '" + c + "' at " + i);
            return double.Parse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Text(string s, ref int i)
        {
            if (s[i] != '"') throw new InvalidDataException("JSON: expected a string at " + i);
            i++;
            var b = new StringBuilder();
            while (s[i] != '"')
            {
                if (s[i] == '\\')
                {
                    i++;
                    char e = s[i];
                    if (e == 'n') b.Append('\n'); else if (e == 't') b.Append('\t'); else if (e == 'r') b.Append('\r');
                    else if (e == 'b') b.Append('\b'); else if (e == 'f') b.Append('\f');
                    else if (e == 'u') { b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; }
                    else b.Append(e);
                    i++;
                }
                else b.Append(s[i++]);
            }
            i++;
            return b.ToString();
        }

        private static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    }
}
