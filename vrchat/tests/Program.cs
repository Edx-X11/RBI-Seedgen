// Tests for E_DX Udon Core and the RBI Seed Board's rules, run as plain .NET in CI.
// The answers come from Python's hashlib and an independent SplitMix64 (tests/make_vectors.py), and from the
// spec/ files that RBI Seedgen's Java library and website are tested against.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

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
}
