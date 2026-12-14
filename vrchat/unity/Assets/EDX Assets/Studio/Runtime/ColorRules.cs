// E_DX Studio, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Colour helpers for UdonSharp (hex, HSV, the E_DX palette), kept free of Unity types so CI tests them on their own.
// Colours are float[3] (r, g, b, 0 to 1).
using UnityEngine;

namespace RBI.Studio
{
    public static class ColorRules
    {
        /// The Color Setter's default palette: E_DX Rose first, then classic paint colours.
        public static string[] Palette()
        {
            string[] hex = {
                "#E7A3AD", "#F3C1C9", "#C46B78", "#B9A0F0", "#78C2C0", "#8FD6A5", "#F0A359", "#EC7A98",
                "#F1DFE3", "#FFFFFF", "#9E8C99", "#4A2735", "#160C12", "#3B82F6", "#FACC15", "#EF4444"
            };
            return hex;
        }

        /// "#e7a3ad", "E7A3AD" or "#fff" as r, g, b. Null if it isn't a hex colour.
        public static float[] ParseHex(string text)
        {
            if (text == null) return null;
            string s = text.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length == 3) s = "" + s[0] + s[0] + s[1] + s[1] + s[2] + s[2];
            if (s.Length != 6) return null;
            float[] rgb = new float[3];
            for (int i = 0; i < 3; i++)
            {
                int hi = Hex(s[i * 2]), lo = Hex(s[i * 2 + 1]);
                if (hi < 0 || lo < 0) return null;
                rgb[i] = (hi * 16 + lo) / 255f;
            }
            return rgb;
        }

        /// r, g, b (0 to 1) as "#RRGGBB".
        public static string ToHex(float r, float g, float b)
        {
            return "#" + Byte(r) + Byte(g) + Byte(b);
        }

        /// Hue (0 to 1, round the colour wheel), saturation and value (0 to 1) as r, g, b.
        public static float[] HsvToRgb(float h, float s, float v)
        {
            h = h - Mathf.FloorToInt(h);   // Mathf, not (int): casts aren't a safe floor in every UdonSharp
            if (h < 0f) h += 1f;
            s = s < 0f ? 0f : (s > 1f ? 1f : s);
            v = v < 0f ? 0f : (v > 1f ? 1f : v);
            float scaled = h * 6f;
            int sector = Mathf.FloorToInt(scaled);
            if (sector > 5) sector = 5;
            float f = scaled - sector;
            float p = v * (1f - s), q = v * (1f - s * f), t = v * (1f - s * (1f - f));
            if (sector == 0) return new float[] { v, t, p };
            if (sector == 1) return new float[] { q, v, p };
            if (sector == 2) return new float[] { p, v, t };
            if (sector == 3) return new float[] { p, q, v };
            if (sector == 4) return new float[] { t, p, v };
            return new float[] { v, p, q };
        }

        private static string Byte(float v)
        {
            int n = Mathf.FloorToInt(v * 255f + 0.5f);
            n = n < 0 ? 0 : (n > 255 ? 255 : n);
            string digits = "0123456789ABCDEF";
            return "" + digits[n >> 4] + digits[n & 15];
        }

        private static int Hex(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }
    }
}
