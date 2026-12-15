// Tests for E_DX Udon Core and the RBI Seed Board's rules, run as plain .NET in CI.
// The answers come from Python's hashlib and an independent SplitMix64 (tests/make_vectors.py), and from the
// spec/ files that RBI Seedgen's Java library and website are tested against.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using RBI.Core;
using RBI.Seeds;
using RBI.Studio;

internal static class Program
{
    private static int _checks, _failures;
    private static string _root;

    private static int Main(string[] args)
    {
        _root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        Run("SHA-256 and UTF-8 match Python's hashlib", Sha256);
        Run("SplitMix64 matches an independent Python version", SplitMix);
        Run("Daily seeds and numbers match Python", Daily);
        Run("Seed of the day matches spec/daily-vectors.tsv (Java and the website)", SeedOfTheDay);
        Run("Text seeds match spec/text-vectors.tsv (Minecraft's own rule)", TextSeeds);
        Run("Dates, keys and byte reading", Helpers);
        Run("Phrases use the website's words", Phrases);
        Run("Shuffles and streams", Shuffles);
        Run("UUIDs and short codes match Python's uuid module and RFC 9562", Ids);
        Run("Perlin noise matches Perlin's reference code", Noise);
        Run("Studio: normal maps and blur match numpy", Normals);
        Run("Studio: matcaps, toon steps and colours", Studio);
        Run("Persistence: the save format matches Python and reads back", Saves);
        Run("Atmos: weather amounts, blends and the daily schedule", Weather);
        Run("World Tools: LOD simplification and switch heights", Lods);
        Run("BaaBucks: streaks, bonuses, sips and caps (dates checked against .NET)", BaaBucks);
        Run("Baa Gacha: odds, pity, prizes, refunds and the collection", Gacha);
        Run("Punked: ad timing, lit windows by the hour, neon warm-up", Punked);
        Run("Weathered: age, coverage, time-lapse", Weathered);
        Run("Workshop: grid snapping, turning, overlaps, saves", Workshop);
        Run("Blocks: faces, tiles, corner shade, terrain, cel bands", Blocks);
        Run("No-repeat tiling: hexagon cells and weights", Hex);
        Run("Daylight: the sun, summer time, colours", Daylight);
        Run("Looks, window light, ticker and toasts", AtmosExtras);
        Run("Terrain: reading .rbiterrain packages, heightmaps, ground cover, roofs", TerrainImport);
        Console.WriteLine();
        Console.WriteLine(_failures == 0 ? $"All {_checks} checks passed." : $"{_failures} of {_checks} checks FAILED.");
        return _failures == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        int before = _checks, failedBefore = _failures;
        try { test(); }
        catch (Exception e) { Fail("crashed: " + e); }
        Console.WriteLine($"{(_failures == failedBefore ? "ok  " : "FAIL")} {name} ({_checks - before} checks)");
    }

    private static void Check(bool ok, string what)
    {
        _checks++;
        if (!ok) Fail(what);
    }

    private static void Equal<T>(T want, T got, string what)
    {
        Check(EqualityComparer<T>.Default.Equals(want, got), $"{what}: wanted {want}, got {got}");
    }

    private static void Fail(string what)
    {
        _failures++;
        if (_failures <= 40) Console.WriteLine("  " + what);
    }

    private static IEnumerable<string[]> Rows(string path)
    {
        foreach (string line in File.ReadAllLines(Path.Combine(_root, path), Encoding.UTF8))
            if (line.Length > 0 && !line.StartsWith("#")) yield return line.Split('\t');
    }

    private static string Unescape(string s)
    {
        if (s == "\\e") return "";
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 >= s.Length) { sb.Append(s[i]); continue; }
            char c = s[++i];
            if (c == 's') sb.Append(' ');
            else if (c == 't') sb.Append('\t');
            else if (c == 'n') sb.Append('\n');
            else if (c == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));

    // ---------------------------------------------------------------- tests

    private static void Sha256()
    {
        foreach (var r in Rows("vrchat/tests/vectors/sha256.tsv"))
        {
            string text = Unescape(r[0]);
            Equal(r[1], Hex(EDXHash.Utf8(text)), "UTF-8 of " + r[0]);
            Equal(r[2], EDXHash.ToHex(EDXHash.Sha256Text(text)), "SHA-256 of " + r[0]);
        }
        // and against .NET's own SHA-256 for every length from 0 to 300 bytes
        var rng = new Random(1836);
        using var sha = System.Security.Cryptography.SHA256.Create();
        for (int n = 0; n <= 300; n++)
        {
            var bytes = new byte[n];
            rng.NextBytes(bytes);
            Equal(Hex(sha.ComputeHash(bytes)), EDXHash.ToHex(EDXHash.Sha256(bytes)), "SHA-256 of " + n + " random bytes");
        }
        Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", EDXHash.ToHex(EDXHash.Sha256(null)), "SHA-256 of null");
        Equal("efbfbd", Hex(EDXHash.Utf8("\uD800")), "a lone surrogate becomes U+FFFD");
    }

    private static void SplitMix()
    {
        foreach (var r in Rows("vrchat/tests/vectors/splitmix.tsv"))
        {
            long state = long.Parse(r[0], CultureInfo.InvariantCulture);
            for (int i = 0; i < 4; i++) Equal(long.Parse(r[1 + i], CultureInfo.InvariantCulture), EDXRandom.Next(ref state), $"Next #{i + 1} from {r[0]}");
            for (int i = 0; i < 4; i++) Equal(int.Parse(r[5 + i], CultureInfo.InvariantCulture), EDXRandom.Range(ref state, 0, 100), $"Range(0,100) #{i + 1} from {r[0]}");
            for (int i = 0; i < 2; i++) Equal(int.Parse(r[9 + i], CultureInfo.InvariantCulture), EDXRandom.Range(ref state, -5, 5), $"Range(-5,5) #{i + 1} from {r[0]}");
            for (int i = 0; i < 2; i++)
            {
                double want = double.Parse(r[11 + i], CultureInfo.InvariantCulture);
                float got = EDXRandom.Value(ref state);
                Check(Math.Abs(want - got) < 1e-6 && got >= 0f && got < 1f, $"Value #{i + 1} from {r[0]}: wanted {want}, got {got}");
            }
        }
        long s = 7;
        Equal(3, EDXRandom.Range(ref s, 3, 3), "Range with max <= min gives min");
        Equal(0L, EDXRandom.ShiftRight(-1L, 64), "ShiftRight by 64");
        Equal(1L, EDXRandom.ShiftRight(long.MinValue, 63), "ShiftRight brings in zeros");
        Equal(long.MaxValue, EDXRandom.ShiftRight(-1L, 1), "ShiftRight(-1, 1)");
        for (int i = 0; i < 10000; i++)
        {
            int v = EDXRandom.Range(ref s, -3, 4);
            Check(v >= -3 && v < 4, "Range(-3, 4) in range: " + v);
            float f = EDXRandom.RangeFloat(ref s, 2f, 5f);
            Check(f >= 2f && f <= 5f, "RangeFloat in range: " + f);
        }
    }

    private static void Daily()
    {
        foreach (var r in Rows("vrchat/tests/vectors/daily.tsv"))
        {
            var d = DateTime.ParseExact(r[1], "yyyy-MM-dd", CultureInfo.InvariantCulture);
            Equal(long.Parse(r[2], CultureInfo.InvariantCulture), EDXDaily.Seed(r[0], d.Year, d.Month, d.Day), "Seed " + r[0] + " " + r[1]);
            Equal(uint.Parse(r[3], CultureInfo.InvariantCulture), EDXDaily.Seed32(r[0], d.Year, d.Month, d.Day), "Seed32 " + r[0] + " " + r[1]);
            Equal(int.Parse(r[4], CultureInfo.InvariantCulture), EDXDaily.Number(r[0], d.Year, d.Month, d.Day, 1, 100), "Number 1-100 " + r[0] + " " + r[1]);
            Equal(int.Parse(r[5], CultureInfo.InvariantCulture), EDXDaily.Number(r[0], d.Year, d.Month, d.Day, 1, 6), "Number 1-6 " + r[0] + " " + r[1]);
            Equal(long.Parse(r[2], CultureInfo.InvariantCulture), EDXDaily.SeedForKey(r[0], EDXDaily.DateKey(d.Year, d.Month, d.Day)), "SeedForKey " + r[1]);
        }
        Equal(5, EDXDaily.Number("x", 2026, 1, 1, 5, 4), "Number with high < low gives low");
    }

    private static void SeedOfTheDay()
    {
        int n = 0;
        foreach (var r in Rows("spec/daily-vectors.tsv"))
        {
            var d = DateTime.ParseExact(r[0], "yyyy-MM-dd", CultureInfo.InvariantCulture);
            Equal(long.Parse(r[1], CultureInfo.InvariantCulture), SeedRules.Daily(d.Year, d.Month, d.Day), "seed of the day " + r[0]);
            n++;
        }
        Check(n >= 5, "spec/daily-vectors.tsv has rows");
    }

    private static void TextSeeds()
    {
        int n = 0;
        foreach (var r in Rows("spec/text-vectors.tsv"))
        {
            string text = Unescape(r[0] == "" ? "\\e" : r[0]);
            bool has;
            long seed = SeedRules.FromText(text, out has);
            if (r[1] == "random") Check(!has, "no seed for " + r[0]);
            else
            {
                Check(has, "a seed for " + r[0]);
                Equal(long.Parse(r[1], CultureInfo.InvariantCulture), seed, "seed for " + r[0]);
            }
            n++;
        }
        Check(n >= 30, "spec/text-vectors.tsv has rows");
        Equal(" x ", SeedRules.JavaStrip(" \t x \n"), "strip keeps no-break spaces, like Java");
        Equal(99162322, SeedRules.JavaHash("hello"), "hashCode of hello");
        Check(SeedRules.IsNumeric(" -42 ") && !SeedRules.IsNumeric("4 2") && !SeedRules.IsNumeric(""), "IsNumeric");
        bool ok;
        Equal(long.MinValue, SeedRules.ParseJavaLong("-9223372036854775808", out ok), "parse the smallest long");
        Check(ok, "the smallest long parses");
        SeedRules.ParseJavaLong("9223372036854775808", out ok);
        Check(!ok, "one past the largest long doesn't parse");
        SeedRules.ParseJavaLong("+", out ok);
        Check(!ok, "a lone sign doesn't parse");
    }

    private static void Helpers()
    {
        Equal("0007-03-09", EDXDaily.IsoDate(7, 3, 9), "IsoDate pads");
        Equal(20261214, EDXDaily.DateKey(2026, 12, 14), "DateKey");
        var b = new byte[] { 0x80, 0, 0, 0, 0, 0, 0, 0, 0xff, 0xff, 0xff, 0xff };
        Equal(long.MinValue, EDXHash.ReadLong(b, 0), "ReadLong of 0x80 00..");
        Equal(uint.MaxValue, EDXHash.ReadUInt(b, 8), "ReadUInt of ff ff ff ff");
        Equal(-1L, EDXHash.ReadLong(new byte[] { 255, 255, 255, 255, 255, 255, 255, 255 }, 0), "ReadLong of all ff");
    }

    private static void Phrases()
    {
        var adjectives = SeedWords.Adjectives();
        var nouns = SeedWords.Nouns();
        var lines = File.ReadAllLines(Path.Combine(_root, "spec/words.txt")).Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
        int split = lines.IndexOf("[nouns]");
        Check(lines[0] == "[adjectives]" && split > 0, "words.txt has both lists");
        Check(adjectives.SequenceEqual(lines.Skip(1).Take(split - 1)), "SeedWords.Adjectives() is spec/words.txt's list (run vrchat/make_words.py)");
        Check(nouns.SequenceEqual(lines.Skip(split + 1)), "SeedWords.Nouns() is spec/words.txt's list (run vrchat/make_words.py)");
        long state = 1836;
        var seen = new HashSet<string>();
        for (int i = 0; i < 3000; i++)
        {
            string p = SeedRules.Phrase(ref state, adjectives, nouns);
            var w = p.Split(' ');
            Check(w.Length == 3 && w[0] != w[1] && adjectives.Contains(w[0]) && adjectives.Contains(w[1]) && nouns.Contains(w[2]), "phrase " + p);
            seen.Add(p);
        }
        Check(seen.Count > 2900, "phrases vary: " + seen.Count + " different in 3000");
        Equal("", SeedRules.Phrase(ref state, new[] { "one" }, nouns), "no phrase from one adjective");
    }

    private static void Shuffles()
    {
        long a = 99, b = 99;
        var x = EDXRandom.Order(ref a, 50);
        var y = EDXRandom.Order(ref b, 50);
        Check(x.SequenceEqual(y), "same seed, same order");
        Check(x.OrderBy(v => v).SequenceEqual(Enumerable.Range(0, 50)), "Order is a permutation");
        Check(!x.SequenceEqual(Enumerable.Range(0, 50)), "Order isn't the identity");
        Check(EDXRandom.Order(ref a, 0).Length == 0 && EDXRandom.Order(ref a, -3).Length == 0, "empty orders");
        EDXRandom.Shuffle(ref a, null);
        Check(EDXRandom.Derive(5, 1) != EDXRandom.Derive(5, 2), "streams differ");
        Check(EDXRandom.Derive(5, 1) == EDXRandom.Derive(5, 1), "streams repeat");
        // every position equally likely, roughly
        var counts = new int[5];
        long s = 3;
        for (int i = 0; i < 50000; i++) counts[EDXRandom.Order(ref s, 5)[0]]++;
        Check(counts.All(c => c > 9000 && c < 11000), "Order is fair: " + string.Join(",", counts));
    }

    private static void Ids()
    {
        foreach (var r in Rows("vrchat/tests/vectors/ids.tsv"))
        {
            switch (r[0])
            {
                case "namespace":
                    Equal(r[3], EDXId.NameUuidIn(r[1], r[2]), "NameUuidIn " + r[2]);
                    break;
                case "name":
                    string id = EDXId.NameUuid(Unescape(r[1]), Unescape(r[2]));
                    Equal(r[3], id, "NameUuid " + r[1] + "/" + r[2]);
                    Equal(8, EDXId.Version(id), "version of a name UUID");
                    break;
                case "v4":
                    long state = long.Parse(r[1], CultureInfo.InvariantCulture);
                    Equal(r[2], EDXId.NewUuid(ref state), "NewUuid #1 from " + r[1]);
                    Equal(r[3], EDXId.NewUuid(ref state), "NewUuid #2 from " + r[1]);
                    Equal(4, EDXId.Version(r[2]), "version of a random UUID");
                    break;
                case "code":
                    long s = long.Parse(r[1], CultureInfo.InvariantCulture);
                    int n = int.Parse(r[2], CultureInfo.InvariantCulture);
                    Equal(Unescape(r[3]), EDXId.ShortCode(ref s, n), "ShortCode #1 from " + r[1]);
                    Equal(Unescape(r[4]), EDXId.ShortCode(ref s, n), "ShortCode #2 from " + r[1]);
                    break;
                case "daily":
                    var d = DateTime.ParseExact(r[2], "yyyy-MM-dd", CultureInfo.InvariantCulture);
                    Equal(r[4], EDXId.DailyCode(r[1], d.Year, d.Month, d.Day, int.Parse(r[3], CultureInfo.InvariantCulture)), "DailyCode " + r[1]);
                    break;
                default:
                    Fail("unknown row " + r[0]);
                    break;
            }
        }
        // ParseUuid agrees with .NET's Guid parser on random UUIDs, and turns down near misses
        var rng = new Random(7);
        long st = 5;
        for (int i = 0; i < 500; i++)
        {
            string u = EDXId.NewUuid(ref st);
            Check(Guid.TryParseExact(u, "D", out _), "a well-formed UUID: " + u);
            Check(EDXId.IsUuid(u) && EDXId.IsUuid(u.ToUpperInvariant()), "IsUuid " + u);
            int at = rng.Next(36);
            string broken = u.Substring(0, at) + (u[at] == '-' ? 'a' : (at == 8 || at == 13 || at == 18 || at == 23 ? 'a' : 'g')) + u.Substring(at + 1);
            Check(!EDXId.IsUuid(broken), "not a UUID: " + broken);
        }
        Check(!EDXId.IsUuid(null) && !EDXId.IsUuid("") && !EDXId.IsUuid(Guid.NewGuid().ToString("N")), "IsUuid turns down other forms");
        Equal("", EDXId.NameUuidIn("not a uuid", "x"), "NameUuidIn with a bad namespace");
        Equal("K7MQ2XDA", EDXId.NormalizeCode(" k7mq-2xda "), "NormalizeCode");
        Equal("0111", EDXId.NormalizeCode("oIiL"), "NormalizeCode reads O as 0, I and L as 1");
        Equal("", EDXId.NormalizeCode("ABCU"), "U isn't a Crockford character");
        Check(EDXId.SameCode("k7mq 2xda", "K7MQ-2XDA") && !EDXId.SameCode("", ""), "SameCode");
        long c = 11;
        var codes = new HashSet<string>();
        for (int i = 0; i < 2000; i++)
        {
            string code = EDXId.ShortCode(ref c, 8);
            Check(code.Length == 9 && code[4] == '-' && EDXId.NormalizeCode(code).Length == 8, "code shape " + code);
            codes.Add(code);
        }
        Check(codes.Count == 2000, "2000 codes, all different");
    }

    private static void Noise()
    {
        int[] perlin = EDXNoise.Table();
        Check(Math.Abs(EDXNoise.Perlin(perlin, 3.14f, 42f, 7f) - 0.136919958784) < 2e-5, "Perlin(3.14, 42, 7) is the reference 0.13692: " + EDXNoise.Perlin(perlin, 3.14f, 42f, 7f));
        var tables = new System.Collections.Generic.Dictionary<string, int[]> { { "perlin", perlin }, { "1836", EDXNoise.SeededTable(1836) }, { "-42", EDXNoise.SeededTable(-42) } };
        foreach (var r in Rows("vrchat/tests/vectors/noise.tsv"))
        {
            int[] t = tables[r[0]];
            float x = float.Parse(r[1], CultureInfo.InvariantCulture), y = float.Parse(r[2], CultureInfo.InvariantCulture), z = float.Parse(r[3], CultureInfo.InvariantCulture);
            double want = double.Parse(r[4], CultureInfo.InvariantCulture), wantFbm = double.Parse(r[5], CultureInfo.InvariantCulture);
            float got = EDXNoise.Perlin(t, x, y, z), fbm = EDXNoise.Fbm(t, x, y, z, 4, 2f, 0.5f);
            // floats carry about 7 digits, so far from the origin the C# answers differ from Python's doubles a little
            Check(Math.Abs(want - got) < 6e-4, $"Perlin {r[0]} at {x},{y},{z}: wanted {want}, got {got}");
            Check(Math.Abs(wantFbm - fbm) < 4e-3, $"Fbm {r[0]} at {x},{y},{z}: wanted {wantFbm}, got {fbm}");
        }
        var rng = new Random(3);
        for (int i = 0; i < 20000; i++)
        {
            float x = (float)(rng.NextDouble() * 200 - 100), y = (float)(rng.NextDouble() * 200 - 100), z = (float)(rng.NextDouble() * 200 - 100);
            float n = EDXNoise.Perlin(perlin, x, y, z);
            Check(n >= -1.05f && n <= 1.05f, "Perlin stays near -1 to 1: " + n);
            float u = EDXNoise.Noise01(perlin, x, y, z);
            Check(u >= 0f && u <= 1f, "Noise01 stays in 0 to 1: " + u);
            float step = Math.Abs(EDXNoise.Perlin(perlin, x + 0.001f, y, z) - n);
            Check(step < 0.02f, $"Perlin is smooth: a step of 0.001 moved it {step}");
            if (i < 500) Equal(0f, EDXNoise.Perlin(perlin, (int)x, (int)y, (int)z), "zero on whole-number points");
        }
        Check(!EDXNoise.SeededTable(1).SequenceEqual(EDXNoise.SeededTable(2)), "different seeds, different tables");
        Check(EDXNoise.SeededTable(5).Take(256).OrderBy(v => v).SequenceEqual(Enumerable.Range(0, 256)), "a seeded table is a permutation");
        Equal(0f, EDXNoise.Fbm(perlin, 1.5f, 2.5f, 3.5f, 0, 2f, 0.5f), "no octaves, no noise");
    }

    private static float[] Floats(string list) => list.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();

    private static void Normals()
    {
        int n = 0;
        foreach (var r in Rows("vrchat/tests/vectors/normals.tsv"))
        {
            int w = int.Parse(r[0], CultureInfo.InvariantCulture), h = int.Parse(r[1], CultureInfo.InvariantCulture);
            float strength = float.Parse(r[2], CultureInfo.InvariantCulture);
            bool wrap = r[3] == "1";
            int blur = int.Parse(r[4], CultureInfo.InvariantCulture);
            float[] heights = Floats(r[5]), want = Floats(r[6]);
            if (blur > 0) heights = StudioMath.Blur(heights, w, h, blur, wrap);
            float[] got = StudioMath.NormalMap(heights, w, h, strength, wrap);
            Equal(want.Length, got.Length, "normal map size");
            float worst = 0f;
            for (int i = 0; i < want.Length; i++) worst = Math.Max(worst, Math.Abs(want[i] - got[i]));
            Check(worst < 2e-5f, $"{w}x{h} strength {strength} wrap {wrap} blur {blur}: largest difference {worst}");
            for (int i = 0; i < got.Length; i += 3)
            {
                float x = got[i] * 2 - 1, y = got[i + 1] * 2 - 1, z = got[i + 2] * 2 - 1;
                Check(Math.Abs(x * x + y * y + z * z - 1f) < 1e-4f && z > 0f, "normals are unit length and face out");
            }
            n++;
        }
        Check(n == 5, "5 images");
        // a flat image is flat; a slope up to the right leans the normal left (OpenGL style, red = x)
        float[] flat = StudioMath.NormalMap(new float[16], 4, 4, 3f, true);
        Check(flat.All(v => Math.Abs(v - 0.5f) < 1e-6f || Math.Abs(v - 1f) < 1e-6f), "a flat image gives (0.5, 0.5, 1)");
        float[] ramp = new float[25];
        for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++) ramp[y * 5 + x] = x * 0.1f;
        float[] lean = StudioMath.NormalMap(ramp, 5, 5, 2f, false);
        Check(lean[(2 * 5 + 2) * 3] < 0.5f && Math.Abs(lean[(2 * 5 + 2) * 3 + 1] - 0.5f) < 1e-6f, "a slope rising to the right leans left");
        Check(Math.Abs(StudioMath.Blur(Enumerable.Repeat(0.3f, 30).ToArray(), 6, 5, 2, false).Average() - 0.3f) < 1e-6f, "blurring a flat image changes nothing");
        Check(Math.Abs(StudioMath.Luminance(1, 1, 1) - 1f) < 1e-6f && StudioMath.Luminance(0, 1, 0) > StudioMath.Luminance(1, 0, 0), "luminance");
    }

    private static void Studio()
    {
        float[] shade = { 0.1f, 0.05f, 0.08f }, lit = { 0.9f, 0.6f, 0.7f }, none = { 0f, 0f, 0f }, front = { 0f, 0f, 1f };
        float[] centre = StudioMath.MatcapPixel(64, 64, 128, shade, lit, none, none, front, 30f, 3f, 0);
        Check(Math.Abs(centre[0] - lit[0]) < 0.01f && centre[3] > 0.99f, "lit from the front, the middle is the lit colour");
        float[] corner = StudioMath.MatcapPixel(0, 0, 128, shade, lit, none, none, front, 30f, 3f, 0);
        Equal(0f, corner[3], "outside the sphere is see-through");
        float[] fromLeft = { -1f, 0f, 0f };
        float[] right = StudioMath.MatcapPixel(124, 64, 128, shade, lit, none, none, fromLeft, 30f, 3f, 0);
        Check(Math.Abs(right[0] - shade[0]) < 0.01f, "lit from the left, the right edge is the shade colour");
        float[] toon = StudioMath.MatcapPixel(40, 70, 128, shade, lit, none, none, new float[] { 0.3f, 0.5f, 0.8f }, 30f, 3f, 2);
        float[] levels = { shade[0], (shade[0] + lit[0]) / 2f, lit[0] };
        Check(levels.Any(v => Math.Abs(v - toon[0]) < 1e-5f), "toon matcaps use only the band colours: " + toon[0]);
        Equal(0f, StudioMath.Steps(0.2f, 1), "1 band: dark below the middle");
        Equal(1f, StudioMath.Steps(0.6f, 1), "1 band: lit above it");
        Equal(0.5f, StudioMath.Steps(0.5f, 2), "2 bands: the middle step");

        foreach (var r in Rows("vrchat/tests/vectors/colors.tsv"))
        {
            float h = float.Parse(r[0], CultureInfo.InvariantCulture), s = float.Parse(r[1], CultureInfo.InvariantCulture), v = float.Parse(r[2], CultureInfo.InvariantCulture);
            float[] rgb = ColorRules.HsvToRgb(h, s, v);
            for (int c = 0; c < 3; c++)
                Check(Math.Abs(rgb[c] - float.Parse(r[3 + c], CultureInfo.InvariantCulture)) < 2e-5f, $"HSV {h},{s},{v} channel {c}");
            Equal(r[6], ColorRules.ToHex(rgb[0], rgb[1], rgb[2]), "hex of " + r[6]);
            float[] back = ColorRules.ParseHex(r[6].ToLowerInvariant());
            Check(back != null && Math.Abs(back[0] - rgb[0]) <= 0.5f / 255f + 1e-6f, "hex round trip " + r[6]);
        }
        var pal = ColorRules.Palette();
        Check(pal.Length == 16 && pal.All(p => ColorRules.ParseHex(p) != null) && pal.Distinct().Count() == 16, "16 different palette colours");
        Equal("#E7A3AD", pal[0], "the palette starts with E_DX Rose");
        Check(ColorRules.ParseHex("#fff").All(v => v == 1f) && ColorRules.ParseHex("#ggg") == null && ColorRules.ParseHex("12345") == null && ColorRules.ParseHex(null) == null, "short, bad and missing hex");
        Check(ColorRules.HsvToRgb(1.25f, 1f, 1f).SequenceEqual(ColorRules.HsvToRgb(0.25f, 1f, 1f)), "hue wraps round");
        Check(ColorRules.HsvToRgb(-0.75f, 1f, 1f).SequenceEqual(ColorRules.HsvToRgb(0.25f, 1f, 1f)), "negative hue wraps too");
    }

    private static void Weather()
    {
        for (int w = 0; w < RBI.Atmos.WeatherRules.Count; w++)
        {
            Check(RBI.Atmos.WeatherRules.Name(w).Length > 0, "weather " + w + " has a name");
            for (int c = 0; c < RBI.Atmos.WeatherRules.Channels; c++)
            {
                float a = RBI.Atmos.WeatherRules.Amount(w, c);
                Check(a >= 0f && a <= 1f, $"amount {w}/{c} in 0..1");
                for (int to = 0; to < RBI.Atmos.WeatherRules.Count; to++)
                {
                    Check(RBI.Atmos.WeatherRules.Blend(w, to, c, 0f) == a, "a blend starts at its first weather");
                    Check(Math.Abs(RBI.Atmos.WeatherRules.Blend(w, to, c, 1f) - RBI.Atmos.WeatherRules.Amount(to, c)) < 1e-6, "a blend ends at its second weather");
                    float mid = RBI.Atmos.WeatherRules.Blend(w, to, c, 0.5f), b = RBI.Atmos.WeatherRules.Amount(to, c);
                    Check(mid >= Math.Min(a, b) - 1e-6 && mid <= Math.Max(a, b) + 1e-6, "a blend stays between its ends");
                }
            }
        }
        Check(RBI.Atmos.WeatherRules.Amount(-1, 0) == 0f && RBI.Atmos.WeatherRules.Amount(0, 99) == 0f, "out-of-range amounts are 0");
        Check(RBI.Atmos.WeatherRules.Amount(RBI.Atmos.WeatherRules.Storm, RBI.Atmos.WeatherRules.Lightning) >= 0.5f, "storms have lightning");
        Check(RBI.Atmos.WeatherRules.Pick(new[] { 0, 3, 2 }, 0) == 1 && RBI.Atmos.WeatherRules.Pick(new[] { 0, 3, 2 }, 4) == 2, "Pick follows the weights");
        int snowOutOfSeason = 0, neon = 0, days = 0;
        var seen = new HashSet<int>();
        for (int i = 0; i < 730; i++)
        {
            var d = new DateTime(2026, 1, 1).AddDays(i);
            int[] h = RBI.Atmos.WeatherRules.Day("test:weather", d.Year, d.Month, d.Day);
            int[] again = RBI.Atmos.WeatherRules.Day("test:weather", d.Year, d.Month, d.Day);
            Check(h.Length == 24 && h.SequenceEqual(again), "a day's schedule is 24 hours and repeats");
            bool winter = d.Month == 12 || d.Month <= 2;
            for (int k = 0; k < 24; k++)
            {
                Check(h[k] >= 0 && h[k] < RBI.Atmos.WeatherRules.Count, "scheduled weather is valid");
                if (k % 2 == 1) Check(h[k] == h[k - 1], "weather holds for two hours");
                if (h[k] == RBI.Atmos.WeatherRules.Snow && !winter && (k == 0 || h[k - 1] != RBI.Atmos.WeatherRules.Snow)) snowOutOfSeason++;
                if (h[k] == RBI.Atmos.WeatherRules.NeonRain) neon++;
                seen.Add(h[k]);
            }
            days++;
        }
        Check(snowOutOfSeason == 0, "no snow starts outside winter: " + snowOutOfSeason);
        Check(neon == 0, "neon rain is never scheduled (worlds choose it)");
        Check(seen.Count >= 6, "the schedule uses most weathers: " + seen.Count);
        Check(!RBI.Atmos.WeatherRules.Day("a", 2026, 6, 1).SequenceEqual(RBI.Atmos.WeatherRules.Day("b", 2026, 6, 1)) ||
              !RBI.Atmos.WeatherRules.Day("a", 2026, 6, 2).SequenceEqual(RBI.Atmos.WeatherRules.Day("b", 2026, 6, 2)), "schedule names give different weather");
        for (int i = 0; i <= 10; i++) { float t = RBI.Atmos.WeatherRules.NextLightning(i / 10f); Check(t >= 6f && t <= 20f, "lightning gap " + t); }
    }

    private static void Lods()
    {
        // a wavy grid: n x n quads
        const int N = 40;
        var xyz = new List<float>();
        for (int y = 0; y <= N; y++) for (int x = 0; x <= N; x++) { xyz.Add(x * 0.1f); xyz.Add((float)Math.Sin(x * 0.3) * 0.2f); xyz.Add(y * 0.1f); }
        var tris = new List<int>();
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            int i = y * (N + 1) + x;
            tris.AddRange(new[] { i, i + N + 1, i + 1, i + 1, i + N + 1, i + N + 2 });
        }
        float[] p = xyz.ToArray();
        int[] t = tris.ToArray();
        int full = t.Length / 3;
        int prev = int.MaxValue;
        foreach (float keep in new[] { 0.5f, 0.2f, 0.05f })
        {
            int cells = RBI.WorldTools.LodRules.CellsFor(full, keep);
            int[] remap; int count;
            int[] s = RBI.WorldTools.LodRules.Simplify(p, t, cells, out remap, out count);
            int got = s.Length / 3;
            Check(got > 0 && got < full, $"keep {keep}: {got} of {full} triangles");
            Check(got < prev, "less kept, fewer triangles");
            prev = got;
            Check(got > full * keep * 0.3 && got < full * keep * 2.5, $"keep {keep} lands near its target ({got})");
            Check(remap.Length == p.Length / 3 && remap.All(r => r >= 0 && r < count), "every vertex maps to a new one");
            bool degenerate = false, dup = false;
            var tri = new HashSet<string>();
            for (int k = 0; k < s.Length; k += 3)
            {
                Check(s[k] < count && s[k + 1] < count && s[k + 2] < count, "indices in range");
                if (s[k] == s[k + 1] || s[k + 1] == s[k + 2] || s[k] == s[k + 2]) degenerate = true;
                int a = s[k], b = s[k + 1], c = s[k + 2];
                int m = Math.Min(a, Math.Min(b, c));
                string key = m == a ? $"{a},{b},{c}" : m == b ? $"{b},{c},{a}" : $"{c},{a},{b}";
                if (!tri.Add(key)) dup = true;
            }
            Check(!degenerate, "no collapsed triangles");
            Check(!dup, "no repeated triangles");
            float[] avg = RBI.WorldTools.LodRules.Average(p, 3, remap, count);
            bool inside = true;
            for (int k = 0; k < count; k++)
                if (avg[k * 3] < -1e-4 || avg[k * 3] > N * 0.1f + 1e-4 || Math.Abs(avg[k * 3 + 1]) > 0.2001f) inside = false;
            Check(inside, "merged vertices stay inside the mesh's bounds");
        }
        int[] r2; int c2;
        int[] same = RBI.WorldTools.LodRules.Simplify(p, t, 100000, out r2, out c2);
        Check(same.Length == t.Length && c2 == p.Length / 3, "a fine grid keeps the mesh as it is");
        Check(RBI.WorldTools.LodRules.CellsFor(10000, 0.5f) > RBI.WorldTools.LodRules.CellsFor(10000, 0.1f), "more kept, more cells");
        foreach (int levels in new[] { 2, 3, 4, 6 })
        {
            float[] h = RBI.WorldTools.LodRules.Heights(levels, 0.5f, 0.015f);
            Check(h.Length == levels && Math.Abs(h[levels - 1] - 0.015f) < 1e-6, "the last level is the cull height");
            for (int k = 1; k < levels; k++) Check(h[k] < h[k - 1], $"heights go down ({levels} levels)");
            Check(h[0] <= 1f, "first height on screen");
        }
    }

    private static void BaaBucks()
    {
        var start = new DateTime(1999, 12, 25);
        for (int i = 0; i < 12000; i += 7)
        {
            DateTime a = start.AddDays(i), b = start.AddDays(i + (i % 40));
            int ka = a.Year * 10000 + a.Month * 100 + a.Day, kb = b.Year * 10000 + b.Month * 100 + b.Day;
            Check(RBI.BaaBucks.BaaBucksRules.DaysBetween(ka, kb) == (int)(b - a).TotalDays, $"days {ka} to {kb}");
        }
        Check(RBI.BaaBucks.BaaBucksRules.DaysBetween(20280228, 20280301) == 2 && RBI.BaaBucks.BaaBucksRules.DaysBetween(20261231, 20270101) == 1, "leap day and new year");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(0, 0, 20261214) == 1, "first visit starts a streak");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(20261213, 4, 20261214) == 5, "next day adds one");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(20261214, 4, 20261214) == 4, "same day keeps it");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(20261211, 9, 20261214) == 1, "a missed day starts again");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(20261231, 2, 20270101) == 3, "streaks cross new year");
        Check(RBI.BaaBucks.BaaBucksRules.NextStreak(20261215, 3, 20261214) == 1, "a clock gone backwards starts again");
        Check(RBI.BaaBucks.BaaBucksRules.BonusDue(0, 20261214) && RBI.BaaBucks.BaaBucksRules.BonusDue(20261213, 20261214) && !RBI.BaaBucks.BaaBucksRules.BonusDue(20261214, 20261214), "bonus once a day");
        Check(RBI.BaaBucks.BaaBucksRules.DailyBonus(1, 3, 1, 7) == 3 && RBI.BaaBucks.BaaBucksRules.DailyBonus(4, 3, 1, 7) == 6 && RBI.BaaBucks.BaaBucksRules.DailyBonus(30, 3, 1, 7) == 9, "bonus grows to its cap");
        float f = 1f;
        int taken = 0;
        while (f > 0f && taken < 100) { f = RBI.BaaBucks.BaaBucksRules.AfterSip(f, 5); taken++; }
        Check(taken == 5, "five sips empty a five-sip drink: " + taken);
        Check(RBI.BaaBucks.BaaBucksRules.SipsLeft(1f, 5) == 5 && RBI.BaaBucks.BaaBucksRules.SipsLeft(0.6f, 5) == 3 && RBI.BaaBucks.BaaBucksRules.SipsLeft(0f, 5) == 0, "sips left");
        Check(RBI.BaaBucks.BaaBucksRules.Money(1, "BaaBuck", "BaaBucks") == "1 BaaBuck" && RBI.BaaBucks.BaaBucksRules.Money(5, "BaaBuck", "BaaBucks") == "5 BaaBucks", "money words");
        Check(RBI.BaaBucks.BaaBucksRules.CapsShown(0, 5, 40) == 0 && RBI.BaaBucks.BaaBucksRules.CapsShown(1, 5, 40) == 1 && RBI.BaaBucks.BaaBucksRules.CapsShown(26, 5, 40) == 6 && RBI.BaaBucks.BaaBucksRules.CapsShown(5000, 5, 40) == 40, "caps in the stash");
    }

    private static void Gacha()
    {
        int[] w = { 55, 33, 12 };
        int[] counts = new int[3];
        const int N = 100000;
        for (int i = 0; i < N; i++) counts[RBI.BaaBucks.GachaRules.Tier((i + 0.5f) / N, w, 0, 0, 1)]++;
        Check(Math.Abs(counts[0] - 55000) < 50 && Math.Abs(counts[1] - 33000) < 50 && Math.Abs(counts[2] - 12000) < 50, $"tier odds follow the weights ({counts[0]}/{counts[1]}/{counts[2]})");
        Check(RBI.BaaBucks.GachaRules.Tier(0f, w, 9, 10, 1) == 1, "pity lifts a common to rare on the tenth spin");
        Check(RBI.BaaBucks.GachaRules.Tier(0.99f, w, 9, 10, 1) == 2, "pity never lowers an ultra-rare");
        Check(RBI.BaaBucks.GachaRules.Tier(0f, w, 3, 10, 1) == 0, "no pity before its time");
        Check(RBI.BaaBucks.GachaRules.Tier(0f, w, 50, 0, 1) == 0, "pity off when pityAt is 0");
        Check(RBI.BaaBucks.GachaRules.NextPity(4, 0, 1) == 5 && RBI.BaaBucks.GachaRules.NextPity(4, 1, 1) == 0 && RBI.BaaBucks.GachaRules.NextPity(4, 2, 1) == 0, "pity counts and resets");
        // the longest run without a rare, with pity at 10, is 9
        var rng = new Random(3);
        int run = 0, longest = 0, pity = 0;
        for (int i = 0; i < 50000; i++)
        {
            int t = RBI.BaaBucks.GachaRules.Tier((float)rng.NextDouble(), w, pity, 10, 1);
            pity = RBI.BaaBucks.GachaRules.NextPity(pity, t, 1);
            run = t >= 1 ? 0 : run + 1;
            longest = Math.Max(longest, run);
        }
        Check(longest == 9, "never more than 9 spins without a rare: " + longest);
        int[] tiers = { 0, 0, 1, 2, 0, 1 };
        var seen = new HashSet<int>();
        for (int i = 0; i < 1000; i++)
        {
            int p = RBI.BaaBucks.GachaRules.Prize(i / 1000f, tiers, 1);
            Check(p == 2 || p == 5, "a rare roll gives a rare prize");
            seen.Add(p);
        }
        Check(seen.Count == 2, "every rare prize can come up");
        Check(RBI.BaaBucks.GachaRules.Prize(0.5f, new[] { 0, 0 }, 2) >= 0, "a missing tier falls back to a lower one");
        Check(RBI.BaaBucks.GachaRules.Prize(0.5f, new int[0], 0) == -1, "no prizes, no prize");
        Check(RBI.BaaBucks.GachaRules.Prize(0.99999f, tiers, 0) == 4, "the top of the roll picks the last prize in the tier");
        int mask = 0;
        for (int i = 0; i < 12; i++) { Check(!RBI.BaaBucks.GachaRules.Complete(mask, 12), "not complete yet"); mask = RBI.BaaBucks.GachaRules.With(mask, i); }
        Check(RBI.BaaBucks.GachaRules.Complete(mask, 12) && RBI.BaaBucks.GachaRules.Count(mask, 12) == 12, "twelve of twelve is complete");
        Check(RBI.BaaBucks.GachaRules.With(0, 31) == 0 && !RBI.BaaBucks.GachaRules.Has(-1, 31), "prize 32 doesn't fit and is ignored");
        Check(RBI.BaaBucks.GachaRules.DuplicateRefund(2, new[] { 1, 2, 9 }, 5) == 5 && RBI.BaaBucks.GachaRules.DuplicateRefund(0, new[] { 1, 2, 4 }, 5) == 1 && RBI.BaaBucks.GachaRules.DuplicateRefund(7, new[] { 1 }, 5) == 0, "refunds by tier, capped at the spin cost");
    }

    private static void Blocks()
    {
        for (int a = 0; a < RBI.Blocks.VoxelRules.Count; a++)
        {
            Check(RBI.Blocks.VoxelRules.Name(a).Length > 0, "every block has a name");
            Check(!RBI.Blocks.VoxelRules.FaceShows(RBI.Blocks.VoxelRules.Air, a), "air has no faces");
            for (int f = 0; f < 6; f++) { int t = RBI.Blocks.VoxelRules.Tile(a, f); Check(t >= 0 && t < 32, "tile on the 8 x 4 atlas"); }
            for (int b = 0; b < RBI.Blocks.VoxelRules.Count; b++)
            {
                int ka = RBI.Blocks.VoxelRules.Kind(a), kb = RBI.Blocks.VoxelRules.Kind(b);
                bool shows = RBI.Blocks.VoxelRules.FaceShows(a, b);
                if (a != 0 && b == 0) Check(shows, "faces next to air always show");
                if (a != 0 && kb == RBI.Blocks.VoxelRules.Solid) Check(!shows, "a solid neighbour hides the face");
                if (a != 0 && ka == kb && ka != RBI.Blocks.VoxelRules.Cutout) Check(!shows, "no faces inside glass walls, lakes or solid ground");
                if (ka == RBI.Blocks.VoxelRules.Solid && kb != RBI.Blocks.VoxelRules.Solid && kb != RBI.Blocks.VoxelRules.None) Check(shows, "solid shows through glass, water and leaves");
            }
        }
        Check(RBI.Blocks.VoxelRules.FaceShows(RBI.Blocks.VoxelRules.Leaves, RBI.Blocks.VoxelRules.Leaves), "leaves show their neighbours through the holes");
        Check(RBI.Blocks.VoxelRules.Tile(RBI.Blocks.VoxelRules.Grass, 2) != RBI.Blocks.VoxelRules.Tile(RBI.Blocks.VoxelRules.Grass, 0), "grass has a green top and a side");
        Check(RBI.Blocks.VoxelRules.Glows(RBI.Blocks.VoxelRules.Lamp) && !RBI.Blocks.VoxelRules.Glows(RBI.Blocks.VoxelRules.Stone), "lamps glow");
        // Corner shade: the classic table.
        Check(RBI.Blocks.VoxelRules.CornerAO(false, false, false) == 3 && RBI.Blocks.VoxelRules.CornerAO(true, true, false) == 0
            && RBI.Blocks.VoxelRules.CornerAO(true, false, false) == 2 && RBI.Blocks.VoxelRules.CornerAO(false, false, true) == 2
            && RBI.Blocks.VoxelRules.CornerAO(true, false, true) == 1, "corner shade values");
        for (int i = 0; i < 8; i++) { bool s1 = (i & 1) != 0, s2 = (i & 2) != 0, c = (i & 4) != 0; int ao = RBI.Blocks.VoxelRules.CornerAO(s1, s2, c); Check(ao >= 0 && ao <= 3, "corner shade in range"); }
        // Terrain: deterministic, in range, columns stack the right way.
        int H = 40, sea = 14;
        for (int x = -50; x < 50; x += 3) for (int z = -50; z < 50; z += 7)
        {
            int h = RBI.Blocks.VoxelRules.Height(x, z, 7, sea, 22, H);
            Check(h >= 1 && h <= H - 1 && h == RBI.Blocks.VoxelRules.Height(x, z, 7, sea, 22, H), "ground height in range and the same every time");
            float n = RBI.Blocks.VoxelRules.Noise(x * 1.3f, z * 0.7f, 9f, 3);
            Check(n >= 0f && n <= 1f, "noise in 0..1");
            for (int y = 0; y < H; y++)
            {
                int b = RBI.Blocks.VoxelRules.Column(y, h, sea, 30);
                if (y > h) Check(b == (y <= sea ? RBI.Blocks.VoxelRules.Water : RBI.Blocks.VoxelRules.Air), "water up to the sea, air above");
                if (y < h - 3) Check(b == RBI.Blocks.VoxelRules.Stone, "stone deep down");
                if (y == h) Check(b != RBI.Blocks.VoxelRules.Air && b != RBI.Blocks.VoxelRules.Water, "a surface block on top");
            }
        }
        int same = 0, diff = 0;
        for (int x = 0; x < 64; x++) for (int z = 0; z < 64; z++)
        {
            if (RBI.Blocks.VoxelRules.Height(x, z, 1, sea, 22, H) == RBI.Blocks.VoxelRules.Height(x, z, 2, sea, 22, H)) same++; else diff++;
            if (!RBI.Blocks.VoxelRules.TreeAt(x, z, 5, 0.2f)) continue;
            for (int dx = -2; dx <= 2; dx++) for (int dz = -2; dz <= 2; dz++)
                if ((dx != 0 || dz != 0)) Check(!RBI.Blocks.VoxelRules.TreeAt(x + dx, z + dz, 5, 0.2f), "trees never touch");
        }
        Check(diff > same, "different seeds make different land");
        Check(!RBI.Blocks.VoxelRules.TreeAt(3, 3, 5, 0f), "no trees at density 0");
        // Cel bands: rising, in range, on the steps when hard.
        for (int bands = 1; bands <= 6; bands++)
        {
            float prev = 0f;
            for (int i = 0; i <= 1000; i++)
            {
                float b = RBI.Blocks.VoxelRules.Band(i / 1000f, bands, 0.2f);
                Check(b >= prev - 1e-5f && b >= 0f && b <= 1f, "bands only rise");
                prev = b;
                float hard = RBI.Blocks.VoxelRules.Band(i / 1000f, bands, 0f);
                float k = hard * bands;
                Check(Math.Abs(k - Math.Round(k)) < 1e-3, "hard bands land on steps");
            }
        }
        Check(Math.Abs(RBI.Blocks.VoxelRules.Band(0.37f, 0, 0.2f) - 0.37f) < 1e-6f, "0 bands means smooth light");
    }

    private static void Hex()
    {
        var cells = new int[6]; var w = new float[3];
        var rnd = new Random(12);
        for (int i = 0; i < 20000; i++)
        {
            float u = (float)(rnd.NextDouble() * 40 - 20), v = (float)(rnd.NextDouble() * 40 - 20);
            RBI.Blocks.HexTiling.Cells(u, v, cells, w);
            Check(Math.Abs(w[0] + w[1] + w[2] - 1f) < 1e-4f && w[0] >= -1e-5f && w[1] >= -1e-5f && w[2] >= -1e-5f, "weights are a blend");
            Check(cells[0] != cells[2] || cells[1] != cells[3], "three different cells");
            // Moving a hair keeps the same three cells with nearly the same weights (no seams), unless crossing an edge
            var c2 = new int[6]; var w2 = new float[3];
            RBI.Blocks.HexTiling.Cells(u + 1e-3f, v, c2, w2);
            float after = 0f;
            for (int a = 0; a < 3; a++) for (int b = 0; b < 3; b++)
                if (cells[a * 2] == c2[b * 2] && cells[a * 2 + 1] == c2[b * 2 + 1]) after += 1f;
            Check(after >= 2f, "neighbouring points share their cells");
            HexWeightsShared(cells, w, c2, w2);
            RBI.Blocks.HexTiling.Sharpen(w, 6f);
            Check(Math.Abs(w[0] + w[1] + w[2] - 1f) < 1e-4f, "sharpened weights still sum to 1");
        }
    }

    // A cell's weight must change smoothly: if it's in both lists, its weight moved only a little; if it left, it was ~0.
    private static void HexWeightsShared(int[] c1, float[] w1, int[] c2, float[] w2)
    {
        for (int a = 0; a < 3; a++)
        {
            bool found = false;
            for (int b = 0; b < 3; b++)
                if (c1[a * 2] == c2[b * 2] && c1[a * 2 + 1] == c2[b * 2 + 1]) { found = true; Check(Math.Abs(w1[a] - w2[b]) < 0.01f, "weights change smoothly"); }
            if (!found) Check(w1[a] < 0.01f, "a cell only drops out when its weight is ~0");
        }
    }

    private static void Daylight()
    {
        float el, az;
        // Glasgow (55.9 N): midsummer noon about 57.5 degrees up, midwinter noon about 10.7.
        RBI.Atmos.DaylightRules.Sun(12f, 55.9f, 172, out el, out az);
        Check(Math.Abs(el - 57.5f) < 1.2f && Math.Abs(az - 180f) < 1f, $"midsummer noon sun over Glasgow ({el:F1}, {az:F0})");
        RBI.Atmos.DaylightRules.Sun(12f, 55.9f, 355, out el, out az);
        Check(Math.Abs(el - 10.7f) < 1.2f, $"midwinter noon sun is low ({el:F1})");
        RBI.Atmos.DaylightRules.Sun(0f, 55.9f, 355, out el, out az);
        Check(el < -40f, "midnight in winter is dark");
        RBI.Atmos.DaylightRules.Sun(6f, 55.9f, 80, out el, out az);
        Check(Math.Abs(el) < 3f && Math.Abs(az - 90f) < 6f, $"equinox sunrise in the east ({el:F1}, {az:F0})");
        RBI.Atmos.DaylightRules.Sun(18f, 55.9f, 266, out el, out az);
        Check(Math.Abs(el) < 3f && Math.Abs(az - 270f) < 6f, $"equinox sunset in the west ({el:F1}, {az:F0})");
        for (int day = 1; day <= 365; day += 11)
            for (float h = 0; h < 24f; h += 0.5f)
            {
                RBI.Atmos.DaylightRules.Sun(h, 55.9f, day, out el, out az);
                Check(el >= -90f && el <= 90f && az >= 0f && az < 360.001f, "sun angles in range");
                float x, y, z;
                RBI.Atmos.DaylightRules.Direction(el, az, 0f, out x, out y, out z);
                Check(Math.Abs(x * x + y * y + z * z - 1f) < 1e-4f && Math.Abs(y - (float)Math.Sin(el * Math.PI / 180)) < 1e-4f, "sun direction is a unit vector pointing up by the elevation");
                float dl = RBI.Atmos.DaylightRules.Daylight(el), g = RBI.Atmos.DaylightRules.Golden(el), st = RBI.Atmos.DaylightRules.SunStrength(el), mo = RBI.Atmos.DaylightRules.MoonStrength(el);
                Check(dl >= 0 && dl <= 1 && g >= 0 && g <= 1 && st >= 0 && st <= 1 && mo >= 0 && mo <= 0.25f, "light amounts in range");
                float r, gg, b;
                RBI.Atmos.DaylightRules.SunColour(el, out r, out gg, out b);
                Check(r >= gg && gg >= b && b > 0, "sunlight is white to warm, never blue");
                RBI.Atmos.DaylightRules.Ambient(el, out r, out gg, out b);
                Check(r >= 0 && gg >= 0 && b >= 0 && r <= 1 && gg <= 1 && b <= 1, "ambient in range");
            }
        Check(RBI.Atmos.DaylightRules.Daylight(-20f) == 0f && RBI.Atmos.DaylightRules.Daylight(30f) == 1f && RBI.Atmos.DaylightRules.SunStrength(-10f) == 0f, "night is night, day is day");
        float prev = -1;
        for (int e = -30; e <= 90; e++) { float d = RBI.Atmos.DaylightRules.Daylight(e); Check(d >= prev, "daylight only grows as the sun rises"); prev = d; }
        // Cycle and fixed modes.
        Check(Math.Abs(RBI.Atmos.DaylightRules.Hour(1, 0, 0, 48f, 0, 0) - 0f) < 1e-4f && Math.Abs(RBI.Atmos.DaylightRules.Hour(1, 0, 24 * 60000, 48f, 0, 0) - 12f) < 1e-3f, "a 48-minute day is half done after 24 minutes");
        Check(Math.Abs(RBI.Atmos.DaylightRules.Hour(1, 0, -24 * 60000, 48f, 0, 0) - 12f) < 1e-3f, "negative server time wraps");
        Check(RBI.Atmos.DaylightRules.Hour(2, 3f, 999, 48f, 21f, 0f) == 21f && Math.Abs(RBI.Atmos.DaylightRules.Hour(2, 0, 0, 48f, 21f, 5f) - 2f) < 1e-4f, "fixed hour, and the offset wraps past midnight");
        Check(RBI.Atmos.DaylightRules.Hour(0, 13.5f, 0, 48f, 0, 0) == 13.5f, "real time is the player's clock");
        // Summer time against known dates.
        Check(RBI.Atmos.DaylightRules.Weekday(2026, 12, 15) == 2 && RBI.Atmos.DaylightRules.Weekday(2000, 1, 1) == 6, "weekdays");
        Check(RBI.Atmos.DaylightRules.LastSunday(2026, 3) == 29 && RBI.Atmos.DaylightRules.LastSunday(2026, 10) == 25, "UK clocks change on 29 March and 25 October 2026");
        Check(RBI.Atmos.DaylightRules.NthSunday(2026, 3, 2) == 8 && RBI.Atmos.DaylightRules.NthSunday(2026, 11, 1) == 1, "US clocks change on 8 March and 1 November 2026");
        Check(!RBI.Atmos.DaylightRules.SummerTime(1, 2026, 3, 29, 0.99f, 0) && RBI.Atmos.DaylightRules.SummerTime(1, 2026, 3, 29, 1f, 0), "UK summer time starts at 01:00 UTC");
        Check(RBI.Atmos.DaylightRules.SummerTime(1, 2026, 10, 25, 0.99f, 0) && !RBI.Atmos.DaylightRules.SummerTime(1, 2026, 10, 25, 1f, 0), "and ends at 01:00 UTC");
        Check(RBI.Atmos.DaylightRules.SummerTime(1, 2026, 7, 1, 12, 0) && !RBI.Atmos.DaylightRules.SummerTime(1, 2026, 12, 15, 12, 0) && !RBI.Atmos.DaylightRules.SummerTime(0, 2026, 7, 1, 12, 0), "summer, winter, and zones without it");
        Check(!RBI.Atmos.DaylightRules.SummerTime(2, 2026, 3, 8, 6.99f, -5) && RBI.Atmos.DaylightRules.SummerTime(2, 2026, 3, 8, 7f, -5), "US Eastern starts at 02:00 local (07:00 UTC)");
        Check(RBI.Atmos.DaylightRules.SummerTime(2, 2026, 11, 1, 5.99f, -5) && !RBI.Atmos.DaylightRules.SummerTime(2, 2026, 11, 1, 6f, -5), "and ends at 02:00 summer time (06:00 UTC)");
        Check(Math.Abs(RBI.Atmos.DaylightRules.ZoneHour(2026, 7, 1, 23.5f, 0f, 1) - 0.5f) < 1e-4f, "UK local time wraps past midnight in summer");
        Check(Math.Abs(RBI.Atmos.DaylightRules.ZoneHour(2026, 12, 15, 2f, -5f, 2) - 21f) < 1e-4f, "US Eastern winter time");
    }

    private static void AtmosExtras()
    {
        for (int l = 0; l < RBI.Atmos.LookRules.Count; l++)
        {
            Check(RBI.Atmos.LookRules.Name(l).Length > 0, "every look has a name");
            for (int c = 0; c < RBI.Atmos.LookRules.Channels; c++)
            {
                float v = RBI.Atmos.LookRules.Value(l, c);
                Check(v >= 0f && v <= 1.5f, "look values in range");
                Check(Math.Abs(RBI.Atmos.LookRules.Apply(0.42f, l, c, 0f) - 0.42f) < 1e-6f, "a look at 0 changes nothing");
            }
        }
        for (int c = 0; c < RBI.Atmos.LookRules.Channels; c++) Check(RBI.Atmos.LookRules.Apply(0.42f, 0, c, 1f) == 0.42f, "Natural leaves the day alone");
        Check(Math.Abs(RBI.Atmos.LookRules.Value(1, 0) - 0x16 / 255f) < 0.01f, "Rainy night's ambient is E_DX Rose Night");
        Check(RBI.Seeds.SeedRules.Grouped(-8232117603971054297L) == "-8 232 117 603 971 054 297", "seeds read in groups of three");
        Check(RBI.Seeds.SeedRules.Grouped(42) == "42" && RBI.Seeds.SeedRules.Grouped(1000) == "1 000" && RBI.Seeds.SeedRules.Grouped(long.MinValue) == "-9 223 372 036 854 775 808", "grouping edges");
        Check(RBI.Atmos.FeedRules.Part(8) == "this morning" && RBI.Atmos.FeedRules.Part(13) == "this afternoon" && RBI.Atmos.FeedRules.Part(19) == "this evening" && RBI.Atmos.FeedRules.Part(23) == "tonight" && RBI.Atmos.FeedRules.Part(3) == "tonight", "the part of the day");
        Check(RBI.Atmos.FeedRules.Fill("3 here tonight", "", 9, 0, 3, "").EndsWith("here this morning"), "old 'tonight' lines follow the clock");
        Check(RBI.Atmos.LookRules.ApplyLit(0.1f, RBI.Atmos.LookRules.FogBank, RBI.Atmos.LookRules.FogR, 1f, 0f) < 0.25f, "Fog bank's fog is dark at night, not a white wall");
        Check(Math.Abs(RBI.Atmos.LookRules.ApplyLit(0.1f, RBI.Atmos.LookRules.FogBank, RBI.Atmos.LookRules.FogR, 1f, 1f) - RBI.Atmos.LookRules.Apply(0.1f, RBI.Atmos.LookRules.FogBank, RBI.Atmos.LookRules.FogR, 1f)) < 1e-6f, "by day it's the plain look");
        Check(RBI.Atmos.LookRules.ApplyLit(0.4f, RBI.Atmos.LookRules.NeonNoir, RBI.Atmos.LookRules.FogDensity, 1f, 0f) == RBI.Atmos.LookRules.Apply(0.4f, RBI.Atmos.LookRules.NeonNoir, RBI.Atmos.LookRules.FogDensity, 1f), "night looks aren't dimmed");
        Check(Math.Abs(RBI.Atmos.LookRules.Value(RBI.Atmos.LookRules.NeonNoir, 4) - RBI.Atmos.LookRules.Value(RBI.Atmos.LookRules.RainyNight, 4)) > 0.15f, "Neon noir's fog isn't Rainy night's teal");

        // Window light: a window 1 m across facing +z at the origin, sun straight in.
        var c0 = new UnityEngine.Vector3(0, 1, 0); var r = new UnityEngine.Vector3(0.5f, 0, 0); var u = new UnityEngine.Vector3(0, 0.5f, 0);
        var sun = new UnityEngine.Vector3(0, 0.5f, 0.8660254f);
        float hu, hv;
        Check(RBI.Atmos.WindowLightRules.Hit(new UnityEngine.Vector3(0, 0, -1.7320508f), sun, c0, r, u, out hu, out hv) && Math.Abs(hu) < 1e-4f && Math.Abs(hv) < 1e-4f, "the floor patch lines up with the middle of the window");
        Check(!RBI.Atmos.WindowLightRules.Hit(new UnityEngine.Vector3(0, 0, 1f), sun, c0, r, u, out hu, out hv), "points the far side of the window get none");
        Check(!RBI.Atmos.WindowLightRules.Hit(new UnityEngine.Vector3(0, 0, -1f), new UnityEngine.Vector3(1, 0, 0), c0, r, u, out hu, out hv), "light parallel to the window passes by");
        var rnd = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            float fu = (float)(rnd.NextDouble() * 2.4 - 1.2), fv = (float)(rnd.NextDouble() * 2.4 - 1.2);
            float t = RBI.Atmos.WindowLightRules.Through(fu, fv, 2, 2, 0.06f, 0.02f);
            Check(t >= 0f && t <= 1f, "light amount in range");
            if (Math.Abs(fu) > 1f || Math.Abs(fv) > 1f) Check(t == 0f, "nothing outside the frame");
            if (Math.Abs(fu) < 0.005f && Math.Abs(fv) < 0.5f) Check(t < 0.5f, "the middle bar casts a shadow");
        }
        Check(RBI.Atmos.WindowLightRules.Through(0.5f, 0.5f, 2, 2, 0.06f, 0.02f) > 0.99f, "the middle of a pane is fully lit");

        // Ticker and toasts.
        Check(RBI.Atmos.FeedRules.Fill("{time} · {weather} · {players} · {date}", "Rain", 7, 5, 12, "Tue 15 Dec") == "07:05 · Rain · 12 · Tue 15 Dec", "ticker fills in its parts");
        Check(RBI.Atmos.FeedRules.Fill(null, "", 0, 0, 0, "") == "", "an empty line stays empty");
        Check(RBI.Atmos.FeedRules.Date(2, 15, 12) == "Tue 15 Dec" && RBI.Atmos.FeedRules.Date(0, 1, 1) == "Sun 1 Jan" && RBI.Atmos.FeedRules.Date(-1, 3, 99) == "Sat 3 Dec", "short dates, kept in range");
        Check(RBI.Atmos.FeedRules.Join(new[] { "", "a", null, "b" }, 4, " | ") == "a | b", "empty lines are skipped");
        float prevX = 1e9f;
        for (int k = 0; k < 100; k++)
        {
            float x = RBI.Atmos.FeedRules.Scroll(k * 0.1f, 80f, 1000f, 600f);
            Check(x <= 1000f && x > -600f, "the strip is always on its way across");
            Check(x < prevX || x > 900f, "it moves left, then starts again on the right");
            prevX = x;
        }
        var q = new string[3]; int head = 0, count = 0;
        foreach (var m in new[] { "a", "b", "c", "d" })
        {
            bool full = count == q.Length;
            count = RBI.Atmos.FeedRules.Push(q, head, count, m);
            if (full) head = RBI.Atmos.FeedRules.Next(head, q.Length);
        }
        Check(count == 3 && q[head] == "b" && q[(head + 1) % 3] == "c" && q[(head + 2) % 3] == "d", "a full queue drops the oldest and keeps the order");
        Check(RBI.Atmos.FeedRules.Fade(0.15f, 0.3f, 3f, 0.6f) == 0.5f && RBI.Atmos.FeedRules.Fade(2f, 0.3f, 3f, 0.6f) == 1f && RBI.Atmos.FeedRules.Fade(4f, 0.3f, 3f, 0.6f) == 0f && RBI.Atmos.FeedRules.Fade(-1f, 0.3f, 3f, 0.6f) == 0f, "toasts fade in, hold and fade out");
    }

    private static void Weathered()
    {
        Check(RBI.Weathered.WeatheredRules.Age(0.4f, 0.3f, 1f) == 0.7f || Math.Abs(RBI.Weathered.WeatheredRules.Age(0.4f, 0.3f, 1f) - 0.7f) < 1e-6f, "shift adds when following");
        Check(RBI.Weathered.WeatheredRules.Age(0.4f, 0.3f, 0f) == 0.4f, "materials that don't follow keep their age");
        Check(RBI.Weathered.WeatheredRules.Age(0.9f, 0.5f, 1f) == 1f && RBI.Weathered.WeatheredRules.Age(0.1f, -0.5f, 1f) == 0f, "age stays 0 to 1");
        float prev = 0f;
        for (int i = 0; i <= 1000; i++)
        {
            float a = i / 1000f, c = RBI.Weathered.WeatheredRules.Coverage(a, 0.2f, 0.8f);
            Check(c >= prev - 1e-6f && c >= 0f && c <= 1f, "coverage only grows with age at " + a);
            prev = c;
        }
        Check(RBI.Weathered.WeatheredRules.Coverage(0.2f, 0.2f, 0.8f) == 0f && RBI.Weathered.WeatheredRules.Coverage(0.8f, 0.2f, 0.8f) == 1f, "coverage starts and ends where asked");
        Check(Math.Abs(RBI.Weathered.WeatheredRules.Coverage(0.5f, 0.2f, 0.8f) - 0.5f) < 1e-5f, "coverage is half way in the middle");
        Check(RBI.Weathered.WeatheredRules.Coverage(0.5f, 0.5f, 0.5f) == 0f && RBI.Weathered.WeatheredRules.Coverage(0.51f, 0.5f, 0.5f) == 1f, "a zero-width layer switches cleanly");
        for (int o = 0; o <= 10; o++) for (int g = 0; g <= 10; g++)
        {
            float own = o / 10f, target = g / 10f;
            Check(Math.Abs(RBI.Weathered.WeatheredRules.Age(own, RBI.Weathered.WeatheredRules.ShiftFor(own, target), 1f) - target) < 1e-5f, "the controller's shift lands on the age it wants");
        }
        Check(Math.Abs(RBI.Weathered.WeatheredRules.TimeLapse(0.2f, 0.1f, 3.0, false) - 0.5f) < 1e-5f, "time-lapse ages by the hour");
        Check(RBI.Weathered.WeatheredRules.TimeLapse(0.5f, 0.1f, 100.0, false) == 1f, "time-lapse stops at derelict");
        float l = RBI.Weathered.WeatheredRules.TimeLapse(0.5f, 0.1f, 7.0, true);
        Check(Math.Abs(l - 0.2f) < 1e-4f, "looping time-lapse wraps round (" + l + ")");
        Check(RBI.Weathered.WeatheredRules.Describe(0f) == "Brand new" && RBI.Weathered.WeatheredRules.Describe(1f) == "Derelict", "words for the ages");
        Check(RBI.Weathered.WeatheredRules.Step(0.95f, 1, 0.1f) == 1f && RBI.Weathered.WeatheredRules.Step(0.05f, -1, 0.1f) == 0f, "buttons stop at the ends");
    }

    private static void Workshop()
    {
        const int W = 12, D = 10; const float S = 0.5f;
        Check(RBI.Weathered.WorkshopRules.CellOf(0.1f, 0.1f, S, W, D) == 0, "the corner cell");
        Check(RBI.Weathered.WorkshopRules.CellOf(5.99f, 4.99f, S, W, D) == W * D - 1, "the far cell");
        Check(RBI.Weathered.WorkshopRules.CellOf(-0.01f, 1f, S, W, D) == -1 && RBI.Weathered.WorkshopRules.CellOf(6f, 1f, S, W, D) == -1, "off the floor");
        Check(RBI.Weathered.WorkshopRules.CellOf(1f, 1f, 0f, W, D) == -1, "no cell size, no cell");
        for (int rot = -4; rot < 8; rot++)
        {
            int fw = RBI.Weathered.WorkshopRules.FootW(2, 1, rot), fd = RBI.Weathered.WorkshopRules.FootD(2, 1, rot);
            Check(fw * fd == 2 && (((rot & 1) == 0) ? fw == 2 : fw == 1), "turning swaps the footprint at " + rot);
        }
        for (int cell = 0; cell < W * D; cell++)
        {
            int f = RBI.Weathered.WorkshopRules.Fit(cell, 3, 2, W, D);
            Check(f >= 0 && f % W + 3 <= W && f / W + 2 <= D, "fitted pieces stay on the floor");
            Check(f % W <= cell % W && f / W <= cell / W, "fitting only moves back, never further away");
            for (int rot = 0; rot < 4; rot++)
            {
                int p = RBI.Weathered.WorkshopRules.Pack(cell, rot);
                Check(RBI.Weathered.WorkshopRules.CellOfPacked(p) == cell && RBI.Weathered.WorkshopRules.RotOfPacked(p) == rot, "pack and unpack");
            }
        }
        Check(RBI.Weathered.WorkshopRules.Fit(0, 13, 1, W, D) == -1, "too big for the floor");
        Check(RBI.Weathered.WorkshopRules.Pack(-1, 2) == RBI.Weathered.WorkshopRules.Unplaced && RBI.Weathered.WorkshopRules.CellOfPacked(-1) == -1, "unplaced stays unplaced");
        // Overlap against a brute-force cell check, every pair of small footprints on a small floor.
        int w = 5, d = 4;
        for (int a = 0; a < w * d; a++) for (int b = 0; b < w * d; b++)
            for (int fa = 1; fa <= 2; fa++) for (int fb = 1; fb <= 2; fb++)
            {
                int ca = RBI.Weathered.WorkshopRules.Fit(a, fa, 3 - fa, w, d), cb = RBI.Weathered.WorkshopRules.Fit(b, fb, fb, w, d);
                bool brute = false;
                for (int x = 0; x < fa && !brute; x++) for (int z = 0; z < 3 - fa && !brute; z++)
                    for (int x2 = 0; x2 < fb; x2++) for (int z2 = 0; z2 < fb; z2++)
                        if (ca % w + x == cb % w + x2 && ca / w + z == cb / w + z2) brute = true;
                Check(RBI.Weathered.WorkshopRules.Overlaps(ca, fa, 3 - fa, cb, fb, fb, w) == brute, "overlap matches a cell-by-cell check");
            }
        Check(!RBI.Weathered.WorkshopRules.Overlaps(-1, 1, 1, 0, 1, 1, W), "a piece on the shelf blocks nothing");
        for (int cell = 0; cell < W * D; cell++)
        {
            var c = RBI.Weathered.WorkshopRules.Centre(cell, 2, 2, S, W);
            Check(RBI.Weathered.WorkshopRules.CornerFor(c.x, c.z, 2, 2, S, W, D) == cell || cell % W == W - 1 || cell / W == D - 1, "dropping at a piece's centre finds its corner again");
        }
        Check(RBI.Weathered.WorkshopRules.QuarterOf(0f) == 0 && RBI.Weathered.WorkshopRules.QuarterOf(89f) == 1 && RBI.Weathered.WorkshopRules.QuarterOf(-90f) == 3 && RBI.Weathered.WorkshopRules.QuarterOf(359f) == 0 && RBI.Weathered.WorkshopRules.QuarterOf(181f) == 2, "nearest quarter turn");
        Check(RBI.Weathered.WorkshopRules.EntriesIn("") == 0 && RBI.Weathered.WorkshopRules.EntriesIn(null) == 0 && RBI.Weathered.WorkshopRules.EntriesIn("4,-1,9") == 3, "counting saved pieces");
    }

    private static void Punked()
    {
        for (long ms = -20000; ms < 200000; ms += 997)
        {
            int f = RBI.Punked.PunkedRules.AdFrame(ms, 6f, 4, 0);
            Check(f >= 0 && f < 4, "ad frame in range at " + ms);
            Check(RBI.Punked.PunkedRules.AdFrame(ms, 6f, 4, 1) == (f + 1) % 4, "stagger moves one ad on");
            long into = RBI.Punked.PunkedRules.IntoAd(ms, 6f);
            Check(into >= 0 && into < 6000, "time into the ad in range");
        }
        Check(RBI.Punked.PunkedRules.AdFrame(5999, 6f, 4, 0) == 0 && RBI.Punked.PunkedRules.AdFrame(6000, 6f, 4, 0) == 1 && RBI.Punked.PunkedRules.AdFrame(24000, 6f, 4, 0) == 0, "ads change every six seconds and loop");
        Check(RBI.Punked.PunkedRules.AdFrame(1000, 0.01f, 4, 0) == 2, "very short ads are held for half a second");
        Check(RBI.Punked.PunkedRules.AdFrame(123, 6f, 0, 0) == 0, "no frames, frame 0");
        float prev = RBI.Punked.PunkedRules.LitShare(0f, 0.7f);
        float most = 0f, least = 1f;
        for (int m = 0; m <= 24 * 60; m += 5)
        {
            float h = m / 60f, s = RBI.Punked.PunkedRules.LitShare(h, 0.7f);
            Check(s >= 0f && s <= 0.7f + 1e-6f, "lit share in range at " + h);
            Check(Math.Abs(s - prev) < 0.05f, "lights change gradually at " + h);
            prev = s; most = Math.Max(most, s); least = Math.Min(least, s);
        }
        Check(Math.Abs(RBI.Punked.PunkedRules.LitShare(21f, 0.7f) - 0.7f) < 1e-6f, "the evening peak at 9 pm");
        Check(RBI.Punked.PunkedRules.LitShare(3.5f, 0.7f) < RBI.Punked.PunkedRules.LitShare(23f, 0.7f), "fewer lights at 3:30 than at 11 pm");
        Check(RBI.Punked.PunkedRules.LitShare(25f, 0.7f) == RBI.Punked.PunkedRules.LitShare(1f, 0.7f) && RBI.Punked.PunkedRules.LitShare(-1f, 0.7f) == RBI.Punked.PunkedRules.LitShare(23f, 0.7f), "hours wrap round");
        int ons = 0, offs = 0;
        for (long ms = 0; ms < 1200; ms += 10) { if (RBI.Punked.PunkedRules.WarmUp(ms, 3) > 0f) ons++; else offs++; }
        Check(ons > 20 && offs > 10, $"neon stutters while warming ({ons} on, {offs} off)");
        Check(RBI.Punked.PunkedRules.WarmUp(1200, 3) == 1f && RBI.Punked.PunkedRules.WarmUp(99999, 3) == 1f, "neon holds once warm");
        Check(RBI.Punked.PunkedRules.WarmUp(300, 3) == RBI.Punked.PunkedRules.WarmUp(300, 3), "the stutter is the same every time (no randomness)");
    }

    private static void Saves()
    {
        int rows = 0;
        foreach (var r in Rows("vrchat/tests/vectors/saves.tsv"))
        {
            string[] keys = r[0] == "\\e" ? new string[0] : Unescape(r[0]).Split('|');
            // "\\e" is an empty field: no values, or one empty value when there's one key
            string[] values = r[1] == "\\e" ? (keys.Length == 1 ? new[] { "" } : new string[0]) : Unescape(r[1]).Split('|');
            Equal(keys.Length, values.Length, "as many values as keys");
            string want = Unescape(r[2]);
            Equal(want, RBIStateCodec.Encode(keys, values, keys.Length), "save text for " + r[0]);
            int n = RBIStateCodec.Count(want);
            Equal(keys.Length, n, "entry count");
            string[] k2 = new string[n], v2 = new string[n];
            Equal(n, RBIStateCodec.Decode(want, k2, v2), "entries read");
            Check(k2.SequenceEqual(keys) && v2.SequenceEqual(values), "keys and values read back for " + r[0]);
            for (int i = 0; i < n; i++) Equal(values[Array.IndexOf(keys, keys[i])], RBIStateCodec.Find(want, keys[i], "?"), "Find " + keys[i] + " (the first one, if a key is there twice)");
            rows++;
        }
        Equal(120, rows, "save rows");
        Equal("fallback", RBIStateCodec.Find("not a save", "x", "fallback"), "a broken save finds nothing");
        Equal(0, RBIStateCodec.Count(null), "no save");
        Equal("rbi1", RBIStateCodec.Encode(new[] { "", null }, new[] { "a", "b" }, 2), "entries without keys are left out");
        Check(RBIStateCodec.ParseInts("12,-5,x,7", 5).SequenceEqual(new[] { 12, -5, 0, 7, 0 }), "ParseInts copes with junk and missing numbers");
        var rng = new Random(4);
        for (int i = 0; i < 2000; i++)
        {
            float px = (float)(rng.NextDouble() * 2000 - 1000), py = (float)(rng.NextDouble() * 200 - 100), pz = (float)(rng.NextDouble() * 2000 - 1000);
            var q = System.Numerics.Quaternion.Normalize(new System.Numerics.Quaternion((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f));
            string pose = RBIStateCodec.Pose(px, py, pz, q.X, q.Y, q.Z, q.W);
            Check(!pose.Contains(".") && pose.Split(',').Length == 7, "a pose is 7 whole numbers: " + pose);
            float[] back = RBIStateCodec.ParsePose(pose);
            Check(Math.Abs(back[0] - px) < 0.0011f && Math.Abs(back[1] - py) < 0.0011f && Math.Abs(back[2] - pz) < 0.0011f, "position back to the millimetre");
            Check(Math.Abs(back[3] - q.X) < 0.0002f && Math.Abs(back[6] - q.W) < 0.0002f, "rotation back closely");
        }
    }

    // A small package built the way RBI Terrain's Exports.java writes one: 4 x 3 cells of 10 m, north row first.
    private static byte[] TestPackage(string terrainJson = null)
    {
        var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
        {
            void Put(string name, byte[] data) { using (var s = zip.CreateEntry(name).Open()) s.Write(data, 0, data.Length); }
            Put("terrain.json", Encoding.UTF8.GetBytes(terrainJson ?? "{\"format\":\"rbi-terrain\",\"version\":1,\"name\":\"Test \\u00e9 place\",\"box\":[55.98,-4.6,55.99,-4.58],\"centre\":[55.985,-4.59],\"cellMetres\":10.0,\"width\":4,\"height\":3,\"minHeight\":0.0,\"maxHeight\":110.0,\"landcover\":{\"0\":\"grass\"},\"credits\":[\"x\"]}"));
            var h = new List<byte>();
            // rows north to south: 100..103, 50..53, 0..3 (plus 7 on the last cell, so the max is 110)
            float[] heights = { 100, 101, 102, 103, 50, 51, 52, 53, 0, 1, 2, 110 };
            foreach (float f in heights) h.AddRange(BitConverter.GetBytes(f));
            Put("heights.f32", h.ToArray());
            Put("landcover.u8", new byte[] { 2, 2, 0, 0, 1, 1, 11, 0, 1, 1, 4, 12 });
            Put("features.json", Encoding.UTF8.GetBytes("{\"buildings\":[{\"ring\":[0,0,6,0,6,4,3,7,0,4,0,0],\"height\":9.5,\"levels\":3,\"type\":\"house\",\"ground\":51.5},{\"ring\":[0,0,1,0],\"height\":3,\"ground\":0}],\"ways\":[{\"line\":[-20,0,20,0],\"kind\":\"road\",\"type\":\"primary\",\"width\":7.5,\"name\":\"A82\",\"bridge\":true}]}"));
            Put("CREDITS.txt", Encoding.UTF8.GetBytes("Map data (c) OpenStreetMap contributors\n"));
        }
        return ms.ToArray();
    }

    private static void TerrainImport()
    {
        var p = RBI.TerrainImport.TerrainRules.Read(TestPackage());
        Check(p.name == "Test \u00e9 place", "name, with a \\u escape");
        Check(p.width == 4 && p.height == 3 && Math.Abs(p.cellMetres - 10) < 1e-9, "size");
        Check(p.WidthMetres == 40f && p.DepthMetres == 30f, "extent in metres");
        Check(p.heights[0] == 100f && p.heights[11] == 110f, "heights read little-endian, north row first");
        Check(p.buildings.Count == 1, "a two-point 'building' is dropped");
        Check(p.buildings[0].height == 9.5f && p.buildings[0].ground == 51.5f && p.buildings[0].type == "house", "building fields");
        Check(p.ways.Count == 1 && p.ways[0].bridge && p.ways[0].name == "A82" && p.ways[0].width == 7.5f, "way fields");
        Check(p.credits.Contains("OpenStreetMap"), "credits kept");

        Check(RBI.TerrainImport.TerrainRules.HeightmapSize(4, 3, 2049) == 33, "small grids get the smallest heightmap");
        Check(RBI.TerrainImport.TerrainRules.HeightmapSize(912, 1961, 2049) == 2049, "Loch Lomond fits 2049");
        Check(RBI.TerrainImport.TerrainRules.HeightmapSize(1500, 1500, 1025) == 1025, "the cap holds");
        Check(RBI.TerrainImport.TerrainRules.HeightmapSize(1000, 600, 4097) == 1025, "1000 cells need 1025");

        var u = RBI.TerrainImport.TerrainRules.UnityHeights(p, 33);
        Check(Math.Abs(u[0, 0] - 0f) < 1e-5, "Unity's [0,0] is the south-west corner");
        Check(Math.Abs(u[32, 0] - 100f / 110f) < 1e-5, "the top row is the north edge");
        Check(Math.Abs(u[32, 32] - 103f / 110f) < 1e-5, "north-east corner");
        Check(Math.Abs(u[0, 32] - 1f) < 1e-5, "south-east corner is the highest point");
        Check(Math.Abs(u[16, 0] - 50f / 110f) < 1e-5, "middle row");
        Check(Math.Abs(RBI.TerrainImport.TerrainRules.GroundAt(p, -15, 10) - 100f) < 1e-4, "ground at the north-west cell centre");
        Check(Math.Abs(RBI.TerrainImport.TerrainRules.GroundAt(p, -15, 0) - 50f) < 1e-4, "ground at the middle row");

        var a = RBI.TerrainImport.TerrainRules.Alphamaps(p, 4);
        bool sums = true;
        for (int z = 0; z < 4; z++) for (int x = 0; x < 4; x++) { float t = 0; for (int l = 0; l < 8; l++) t += a[z, x, l]; if (Math.Abs(t - 1) > 1e-5) sums = false; }
        Check(sums, "every ground-cover texel adds up to 1");
        Check(a[3, 0, 2] > 0.99f, "woods in the north-west");
        Check(a[0, 0, 1] > 0.99f, "water in the south-west");
        Check(a[0, 3, 4] > 0.99f, "town (a building) in the south-east");
        Check(RBI.TerrainImport.TerrainRules.LayerOf(11) == 7 && RBI.TerrainImport.TerrainRules.LayerOf(14) == 7 && RBI.TerrainImport.TerrainRules.LayerOf(13) == 7, "roads, paths and rails share a layer");
        Check(RBI.TerrainImport.TerrainRules.LayerOf(6) == 0 && RBI.TerrainImport.TerrainRules.LayerOf(99) == 0, "parks and unknown codes are grass");
        Check(RBI.TerrainImport.TerrainRules.LayerNames.Length == RBI.TerrainImport.TerrainRules.Layers && RBI.TerrainImport.TerrainRules.LayerColours.Length == RBI.TerrainImport.TerrainRules.Layers, "a name and colour per layer");
        Check(RBI.TerrainImport.TerrainRules.WaterLevel(p) == 50f, "water level is the middle water cell");

        // roofs: a house shape (concave-free pentagon) and an L shape (concave), both windings
        foreach (var ring in new[] { p.buildings[0].ring, new double[] { 0, 0, 4, 0, 4, 1, 1, 1, 1, 4, 0, 4 }, new double[] { 0, 4, 1, 4, 1, 1, 4, 1, 4, 0, 0, 0 } })
        {
            var pts = RBI.TerrainImport.TerrainRules.Points(ring);
            var tris = RBI.TerrainImport.TerrainRules.Triangulate(ring);
            double area = 0;
            bool upward = true;
            for (int i = 0; i < tris.Count; i += 3)
            {
                var A = pts[tris[i]]; var B = pts[tris[i + 1]]; var C = pts[tris[i + 2]];
                double cr = ((B[0] - A[0]) * (C[1] - A[1]) - (B[1] - A[1]) * (C[0] - A[0])) / 2;
                if (cr < -1e-9) upward = false;
                area += cr;
            }
            Check(tris.Count == (pts.Count - 2) * 3, "a roof has n - 2 triangles");
            Check(Math.Abs(area - Math.Abs(RBI.TerrainImport.TerrainRules.Area(pts))) < 1e-6, "the roof covers the footprint exactly");
            Check(upward, "every roof triangle winds the same way");
        }

        bool refused = false;
        try { RBI.TerrainImport.TerrainRules.Read(TestPackage("{\"format\":\"something else\"}")); } catch (InvalidDataException) { refused = true; }
        Check(refused, "a zip that isn't an RBI Terrain package is refused");
        refused = false;
        try { RBI.TerrainImport.TerrainRules.Read(TestPackage("{\"format\":\"rbi-terrain\",\"version\":2,\"width\":4,\"height\":3,\"cellMetres\":10}")); } catch (InvalidDataException e) { refused = e.Message.Contains("version 2"); }
        Check(refused, "a newer format says to update");
        var j = RBI.TerrainImport.Json.Parse("{\"a\":[1,-2.5e1,true,null,\"x\\\"y\"],\"b\":{}}") as Dictionary<string, object>;
        var arr = (List<object>)j["a"];
        Check((double)arr[1] == -25.0 && (bool)arr[2] && arr[3] == null && (string)arr[4] == "x\"y", "JSON numbers, literals and escapes");
    }
}
