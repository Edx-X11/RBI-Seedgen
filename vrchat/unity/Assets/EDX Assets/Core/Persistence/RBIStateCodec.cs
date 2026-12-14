// E_DX Udon Core: RBI Persistence, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// How the Persistence Broker writes a world's saved state as one string (VRChat keeps a string per key in
// PlayerData). Plain text, so it's easy to read in a debugger:
//   rbi1
//   <key> TAB <value>        one line per saved thing; tabs, new lines and backslashes are escaped
// Numbers are written as whole numbers (positions in millimetres, rotations in ten-thousandths), never with a
// decimal point, so a player whose language writes 1,5 for 1.5 reads exactly what another player wrote.
// Kept free of Unity types so CI tests it on its own.
using UnityEngine;

namespace RBI.Core
{
    public static class RBIStateCodec
    {
        public const string Header = "rbi1";

        /// keys[i] = values[i] for the first count entries, as one string.
        public static string Encode(string[] keys, string[] values, int count)
        {
            string s = Header;
            for (int i = 0; i < count; i++)
            {
                if (keys[i] == null || keys[i].Length == 0) continue;
                s += "\n" + Escape(keys[i]) + "\t" + Escape(values[i] == null ? "" : values[i]);
            }
            return s;
        }

        /// How many entries a saved string holds (0 if it isn't one).
        public static int Count(string saved)
        {
            if (saved == null || !saved.StartsWith(Header)) return 0;
            int n = 0;
            for (int i = 0; i < saved.Length; i++) if (saved[i] == '\n') n++;
            return n;
        }

        /// Reads a saved string into keys and values (each at least Count(saved) long). Returns how many it read.
        public static int Decode(string saved, string[] keys, string[] values)
        {
            int n = Count(saved);
            if (n == 0) return 0;
            int read = 0;
            int start = Header.Length + 1;
            while (start <= saved.Length && read < n && read < keys.Length && read < values.Length)
            {
                int end = saved.IndexOf('\n', start);
                if (end < 0) end = saved.Length;
                string line = saved.Substring(start, end - start);
                int tab = line.IndexOf('\t');
                if (tab > 0)
                {
                    keys[read] = Unescape(line.Substring(0, tab));
                    values[read] = Unescape(line.Substring(tab + 1));
                    read++;
                }
                start = end + 1;
            }
            return read;
        }

        /// The value saved under key, or fallback.
        public static string Find(string saved, string key, string fallback)
        {
            int n = Count(saved);
            if (n == 0) return fallback;
            string[] keys = new string[n], values = new string[n];
            int read = Decode(saved, keys, values);
            for (int i = 0; i < read; i++) if (keys[i] == key) return values[i];
            return fallback;
        }

        public static string Escape(string s)
        {
            string o = "";
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') o += "\\\\";
                else if (c == '\t') o += "\\t";
                else if (c == '\n') o += "\\n";
                else if (c == '\r') o += "\\r";
                else o += c;
            }
            return o;
        }

        public static string Unescape(string s)
        {
            string o = "";
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    o += n == 't' ? '\t' : (n == 'n' ? '\n' : (n == 'r' ? '\r' : n));
                }
                else o += c;
            }
            return o;
        }

        /// Whole numbers joined by commas: "12,-5,300".
        public static string Ints(int[] values)
        {
            string s = "";
            for (int i = 0; i < values.Length; i++) s += (i > 0 ? "," : "") + values[i].ToString();
            return s;
        }

        /// The whole numbers back; missing or broken ones are 0. count says how many to expect.
        public static int[] ParseInts(string s, int count)
        {
            int[] o = new int[count];
            if (s == null) return o;
            int k = 0, v = 0, sign = 1;
            bool any = false;
            for (int i = 0; i <= s.Length && k < count; i++)
            {
                char c = i < s.Length ? s[i] : ',';
                if (c == ',') { o[k++] = any ? v * sign : 0; v = 0; sign = 1; any = false; }
                else if (c == '-' && !any) sign = -1;
                else if (c >= '0' && c <= '9') { v = v * 10 + (c - '0'); any = true; }
            }
            return o;
        }

        /// A position (metres) as millimetres and a rotation (quaternion) as ten-thousandths: 7 whole numbers.
        public static string Pose(float px, float py, float pz, float qx, float qy, float qz, float qw)
        {
            int[] v = { Round(px * 1000f), Round(py * 1000f), Round(pz * 1000f), Round(qx * 10000f), Round(qy * 10000f), Round(qz * 10000f), Round(qw * 10000f) };
            return Ints(v);
        }

        /// The 7 numbers of a pose back as floats: px, py, pz (metres), qx, qy, qz, qw.
        public static float[] ParsePose(string s)
        {
            int[] v = ParseInts(s, 7);
            return new float[] { v[0] / 1000f, v[1] / 1000f, v[2] / 1000f, v[3] / 10000f, v[4] / 10000f, v[5] / 10000f, v[6] / 10000f };
        }

        private static int Round(float f)
        {
            return Mathf.RoundToInt(f);   // not (int): a float-to-int cast isn't a safe round in every UdonSharp
        }
    }
}
