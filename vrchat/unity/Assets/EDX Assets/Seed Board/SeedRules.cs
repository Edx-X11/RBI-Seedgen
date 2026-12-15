// RBI Seed Board, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Minecraft: Java Edition's seed rules for UdonSharp, the same as RBI Seedgen's Java library and website
// (seeds.etworks.xyz), tested against the same files in spec/:
//   text box -> strip Java whitespace -> a whole number (Long.parseLong, digits from any script) or String.hashCode
//   seed of the day -> the first 8 bytes of SHA-256("rbi-seedgen:daily:" + yyyy-mm-dd), by the UTC date
using RBI.Core;

namespace RBI.Seeds
{
    public static class SeedRules
    {
        /// A seed for reading: the same number in groups of three ("-8 232 117 603 971 054 297"). Type it into
        /// Minecraft without the spaces; the board's copy box keeps the plain number. The minus is part of the seed.
        public static string Grouped(long seed)
        {
            string digits = seed.ToString();
            bool negative = digits.StartsWith("-");
            if (negative) digits = digits.Substring(1);
            string o = "";
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) o += " ";
                o += digits[i];
            }
            return (negative ? "-" : "") + o;
        }

        public const string DailyTopic = "rbi-seedgen:daily";

        /// The seed Minecraft makes from what's typed in its seed box. hasSeed is false for empty text
        /// (Minecraft then picks a random seed).
        public static long FromText(string text, out bool hasSeed)
        {
            string s = JavaStrip(text);
            hasSeed = s.Length > 0;
            if (!hasSeed) return 0;
            bool ok;
            long n = ParseJavaLong(s, out ok);
            return ok ? n : (long)JavaHash(s);
        }

        /// True when the text is a whole number Minecraft uses as it is.
        public static bool IsNumeric(string text)
        {
            string s = JavaStrip(text);
            if (s.Length == 0) return false;
            bool ok;
            ParseJavaLong(s, out ok);
            return ok;
        }

        public static long Daily(int year, int month, int day)
        {
            return EDXDaily.Seed(DailyTopic, year, month, day);
        }

        /// Java's String.hashCode: h = 31 * h + c over the UTF-16 units, wrapping at 32 bits.
        public static int JavaHash(string s)
        {
            int h = 0;
            for (int i = 0; i < s.Length; i++) h = 31 * h + s[i];
            return h;
        }

        /// Java's String.strip(): removes Character.isWhitespace from both ends (not the no-break spaces).
        public static string JavaStrip(string text)
        {
            if (text == null) return "";
            int start = 0, end = text.Length;
            while (start < end && IsJavaWhitespace(text[start])) start++;
            while (end > start && IsJavaWhitespace(text[end - 1])) end--;
            return text.Substring(start, end - start);
        }

        public static bool IsJavaWhitespace(char c)
        {
            int v = c;
            if (v >= 0x09 && v <= 0x0D) return true;
            if (v >= 0x1C && v <= 0x20) return true;
            if (v == 0x1680 || v == 0x2028 || v == 0x2029 || v == 0x205F || v == 0x3000) return true;
            if (v >= 0x2000 && v <= 0x200A && v != 0x2007) return true;
            return false;
        }

        /// Long.parseLong: an optional sign then decimal digits from any script, in range.
        public static long ParseJavaLong(string s, out bool ok)
        {
            ok = false;
            int n = s.Length;
            if (n == 0) return 0;
            int i = 0;
            bool negative = false;
            long limit = -long.MaxValue;
            if (s[0] == '-' || s[0] == '+')
            {
                if (s[0] == '-') { negative = true; limit = long.MinValue; }
                if (n == 1) return 0;
                i = 1;
            }
            long multmin = limit / 10;
            long result = 0;   // built as a negative number, like Java, so long.MinValue fits
            for (; i < n; i++)
            {
                int d = DigitValue(s[i]);
                if (d < 0 || result < multmin) return 0;
                result *= 10;
                if (result < limit + d) return 0;
                result -= d;
            }
            ok = true;
            return negative ? result : -result;
        }

        /// Java's Character.digit(char, 10): 0 to 9 for a decimal digit of any script, else -1.
        public static int DigitValue(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 0xD800 && c <= 0xDFFF) return -1;   // half of a surrogate pair: Java says no
            if (!char.IsDigit(c)) return -1;
            int start = c;
            while (start > 0 && char.IsDigit((char)(start - 1))) start--;
            return (c - start) % 10;
        }

        /// Two different adjectives and a noun, like "foggy lunar orchard".
        public static string Phrase(ref long state, string[] adjectives, string[] nouns)
        {
            if (adjectives == null || nouns == null || adjectives.Length < 2 || nouns.Length == 0) return "";
            int a = EDXRandom.Range(ref state, 0, adjectives.Length);
            int b = EDXRandom.Range(ref state, 0, adjectives.Length - 1);
            if (b >= a) b++;
            int c = EDXRandom.Range(ref state, 0, nouns.Length);
            return adjectives[a] + " " + adjectives[b] + " " + nouns[c];
        }
    }
}
