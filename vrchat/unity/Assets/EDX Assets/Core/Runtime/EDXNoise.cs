// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// Perlin noise for UdonSharp: Ken Perlin's "improved noise" (2002), with his reference permutation table, so it
// gives the same numbers as his reference code and as every other faithful port. Smooth random values for wind,
// flickering lights, bobbing, terrain heights or anything that should wander without jumping.
//
// UdonSharp has no static fields, so the permutation table is an array you make once and pass in:
//   int[] table = EDXNoise.Table();                       // Perlin's own table, the same everywhere
//   int[] mine  = EDXNoise.SeededTable(EDXDaily.SeedToday("my-world:wind"));   // a different noise per seed
//   float n = EDXNoise.Perlin(table, x, y, z);            // about -1 to 1, 0 at whole-number points
//   float f = EDXNoise.Fbm(table, x, y, z, 4, 2f, 0.5f);  // 4 octaves of detail, -1 to 1
//   float u = EDXNoise.Noise01(table, t * 0.5f, 0f, 0f); // 0 to 1, handy for flicker: light.intensity = u * 2f
// The E_DX Studio shaders use the same idea on the GPU (gradient noise), for vapour and water.
using UnityEngine;

namespace RBI.Core
{
    public static class EDXNoise
    {
        /// Ken Perlin's reference permutation, doubled to 512 entries so lookups never wrap.
        public static int[] Table()
        {
            int[] p = {
                151, 160, 137, 91, 90, 15, 131, 13, 201, 95, 96, 53, 194, 233, 7, 225,
                140, 36, 103, 30, 69, 142, 8, 99, 37, 240, 21, 10, 23, 190, 6, 148,
                247, 120, 234, 75, 0, 26, 197, 62, 94, 252, 219, 203, 117, 35, 11, 32,
                57, 177, 33, 88, 237, 149, 56, 87, 174, 20, 125, 136, 171, 168, 68, 175,
                74, 165, 71, 134, 139, 48, 27, 166, 77, 146, 158, 231, 83, 111, 229, 122,
                60, 211, 133, 230, 220, 105, 92, 41, 55, 46, 245, 40, 244, 102, 143, 54,
                65, 25, 63, 161, 1, 216, 80, 73, 209, 76, 132, 187, 208, 89, 18, 169,
                200, 196, 135, 130, 116, 188, 159, 86, 164, 100, 109, 198, 173, 186, 3, 64,
                52, 217, 226, 250, 124, 123, 5, 202, 38, 147, 118, 126, 255, 82, 85, 212,
                207, 206, 59, 227, 47, 16, 58, 17, 182, 189, 28, 42, 223, 183, 170, 213,
                119, 248, 152, 2, 44, 154, 163, 70, 221, 153, 101, 155, 167, 43, 172, 9,
                129, 22, 39, 253, 19, 98, 108, 110, 79, 113, 224, 232, 178, 185, 112, 104,
                218, 246, 97, 228, 251, 34, 242, 193, 238, 210, 144, 12, 191, 179, 162, 241,
                81, 51, 145, 235, 249, 14, 239, 107, 49, 192, 214, 31, 181, 199, 106, 157,
                184, 84, 204, 176, 115, 121, 50, 45, 127, 4, 150, 254, 138, 236, 205, 93,
                222, 114, 67, 29, 24, 72, 243, 141, 128, 195, 78, 66, 215, 61, 156, 180
            };
            int[] table = new int[512];
            for (int i = 0; i < 512; i++) table[i] = p[i & 255];
            return table;
        }

        /// A table shuffled from a seed (with EDXRandom), for noise of your own: same seed, same noise, everywhere.
        public static int[] SeededTable(long seed)
        {
            int[] order = EDXRandom.Order(ref seed, 256);
            int[] table = new int[512];
            for (int i = 0; i < 512; i++) table[i] = order[i & 255];
            return table;
        }

        /// Improved Perlin noise at (x, y, z), roughly -1 to 1.
        public static float Perlin(int[] table, float x, float y, float z)
        {
            int xf = Floor(x), yf = Floor(y), zf = Floor(z);
            int X = xf & 255, Y = yf & 255, Z = zf & 255;
            x -= xf; y -= yf; z -= zf;
            float u = Fade(x), v = Fade(y), w = Fade(z);
            int A = table[X] + Y, AA = table[A] + Z, AB = table[A + 1] + Z;
            int B = table[X + 1] + Y, BA = table[B] + Z, BB = table[B + 1] + Z;
            return Lerp(w,
                Lerp(v, Lerp(u, Grad(table[AA], x, y, z), Grad(table[BA], x - 1, y, z)),
                        Lerp(u, Grad(table[AB], x, y - 1, z), Grad(table[BB], x - 1, y - 1, z))),
                Lerp(v, Lerp(u, Grad(table[AA + 1], x, y, z - 1), Grad(table[BA + 1], x - 1, y, z - 1)),
                        Lerp(u, Grad(table[AB + 1], x, y - 1, z - 1), Grad(table[BB + 1], x - 1, y - 1, z - 1))));
        }

        /// The same, from 0 to 1.
        public static float Noise01(int[] table, float x, float y, float z)
        {
            float n = Perlin(table, x, y, z) * 0.5f + 0.5f;
            return n < 0f ? 0f : (n > 1f ? 1f : n);
        }

        /// Fractal noise: octaves of Perlin noise, each lacunarity times finer and gain times fainter. About -1 to 1.
        public static float Fbm(int[] table, float x, float y, float z, int octaves, float lacunarity, float gain)
        {
            float sum = 0f, amplitude = 1f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * Perlin(table, x, y, z);
                total += amplitude;
                x *= lacunarity; y *= lacunarity; z *= lacunarity;
                amplitude *= gain;
            }
            return total > 0f ? sum / total : 0f;
        }

        private static int Floor(float v)
        {
            return Mathf.FloorToInt(v);   // not (int)v: a float-to-int cast isn't a safe floor in every UdonSharp
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static float Lerp(float t, float a, float b)
        {
            return a + t * (b - a);
        }

        private static float Grad(int hash, float x, float y, float z)
        {
            int h = hash & 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }
    }
}
