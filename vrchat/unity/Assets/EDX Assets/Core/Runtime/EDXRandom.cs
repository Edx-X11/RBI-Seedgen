// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// A small, fast random number generator you can seed: SplitMix64. The same seed always gives the same
// numbers, on every player's machine, so a shared seed (from EDXDaily, or one synced long) is all you need
// to build the same random layout everywhere. UdonSharp has no static fields, so the state is a long you
// keep and pass by ref:
//
//   long state = EDXDaily.SeedToday("my-world:loot");
//   int a = EDXRandom.Range(ref state, 1, 7);      // 1 to 6
//   float f = EDXRandom.Value(ref state);          // 0 (included) to 1 (not included)
//   EDXRandom.Shuffle(ref state, order);           // an int[] in a seeded order
//
// Not for secrets or anything security-related: it's predictable by design.

namespace RBI.Core
{
    public static class EDXRandom
    {
        private const long Gamma = -7046029254386353131;   // 0x9E3779B97F4A7C15
        private const long Mix1 = -4658895280553007687;    // 0xBF58476D1CE4E5B9
        private const long Mix2 = -7723592293110705685;    // 0x94D049BB133111EB

        /// The next 64 random bits, as a signed long.
        public static long Next(ref long state)
        {
            state += Gamma;
            long z = state;
            z = (z ^ ShiftRight(z, 30)) * Mix1;
            z = (z ^ ShiftRight(z, 27)) * Mix2;
            return z ^ ShiftRight(z, 31);
        }

        /// A whole number from min (included) to max (not included), like UnityEngine.Random.Range for ints.
        public static int Range(ref long state, int min, int max)
        {
            if (max <= min) return min;
            long span = (long)max - min;
            long x = ShiftRight(Next(ref state), 1);
            long r = x - (x / span) * span;   // 63 bits mod the span (Udon has no % for long); the bias is far too small to matter
            return (int)(min + r);
        }

        /// A number from 0 (included) to 1 (not included).
        public static float Value(ref long state)
        {
            long top24 = ShiftRight(Next(ref state), 40);
            return top24 / 16777216f;
        }

        /// A number from min to max.
        public static float RangeFloat(ref long state, float min, float max)
        {
            return min + (max - min) * Value(ref state);
        }

        /// True with the given chance (0 to 1).
        public static bool Chance(ref long state, float chance)
        {
            return Value(ref state) < chance;
        }

        /// Shuffles the array in place (Fisher-Yates).
        public static void Shuffle(ref long state, int[] values)
        {
            if (values == null) return;
            for (int i = values.Length - 1; i > 0; i--)
            {
                int j = Range(ref state, 0, i + 1);
                int t = values[i];
                values[i] = values[j];
                values[j] = t;
            }
        }

        /// 0, 1, 2 ... count-1 in a seeded order.
        public static int[] Order(ref long state, int count)
        {
            int[] values = new int[count < 0 ? 0 : count];
            for (int i = 0; i < values.Length; i++) values[i] = i;
            Shuffle(ref state, values);
            return values;
        }

        /// A seed made from another seed and a number: for many independent streams from one daily seed.
        public static long Derive(long seed, long stream)
        {
            long state = seed ^ (stream * Mix1);
            return Next(ref state);
        }

        /// x >> n with zeros shifted in (C#'s >> on a long copies the sign bit).
        public static long ShiftRight(long x, int n)
        {
            if (n <= 0) return x;
            if (n >= 64) return 0;
            return (x >> n) & (-1L ^ (-1L << (64 - n)));   // -1 ^ m is ~m (Udon has no ~ for long)
        }
    }
}
