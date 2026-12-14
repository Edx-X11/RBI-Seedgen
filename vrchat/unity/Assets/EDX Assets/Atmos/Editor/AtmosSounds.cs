// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Makes the weather sounds from scratch (no recordings, nothing to license): a rain loop, a wind loop and three thunder
// claps, written as WAV files the first time they're needed. Loops crossfade their ends so they repeat without a click.
#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RBI.Atmos
{
    public static class AtmosSounds
    {
        public const int Rate = 22050;

        public static AudioClip Rain(string folder) { return Make(folder, "RBI Rain Loop", 8f, true, RainSamples); }
        public static AudioClip Wind(string folder) { return Make(folder, "RBI Wind Loop", 10f, true, WindSamples); }
        public static AudioClip Thunder(string folder, int n) { return Make(folder, "RBI Thunder " + (n + 1), 6f, false, (len, rng) => ThunderSamples(len, rng, n)); }

        private static AudioClip Make(string folder, string name, float seconds, bool loop, Func<int, System.Random, float[]> make)
        {
            string path = folder + "/" + name + ".wav";
            AudioClip existing = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (existing != null) return existing;
            int len = Mathf.RoundToInt(seconds * Rate);
            System.Random rng = new System.Random(name.GetHashCode() & 0x7fffffff);
            float[] s = make(len, rng);
            if (loop) s = Crossfade(s, Rate / 2);
            Normalise(s, 0.8f);
            File.WriteAllBytes(path, Wav(s));
            AssetDatabase.ImportAsset(path);
            AudioImporter ai = (AudioImporter)AssetImporter.GetAtPath(path);
            AudioImporterSampleSettings st = ai.defaultSampleSettings;
            st.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            st.compressionFormat = AudioCompressionFormat.Vorbis;
            st.quality = 0.6f;
            ai.defaultSampleSettings = st;
            ai.forceToMono = true;
            ai.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static float White(System.Random r) { return (float)(r.NextDouble() * 2.0 - 1.0); }

        // Steady hiss with soft patter: lightly filtered noise plus many small drops.
        private static float[] RainSamples(int len, System.Random r)
        {
            float[] s = new float[len];
            float lp = 0f, hp = 0f;
            for (int i = 0; i < len; i++)
            {
                float w = White(r);
                lp += (w - lp) * 0.35f;
                float hiss = lp - hp;
                hp += (lp - hp) * 0.02f;
                s[i] = hiss * 0.5f;
            }
            for (int d = 0; d < len / 120; d++)   // drops: short decaying ticks
            {
                int at = r.Next(len);
                float amp = 0.15f + 0.35f * (float)r.NextDouble();
                float f = 2000f + 3000f * (float)r.NextDouble();
                for (int k = 0; k < 300 && at + k < len; k++)
                    s[at + k] += amp * Mathf.Exp(-k / 40f) * Mathf.Sin(k * f * 2f * Mathf.PI / Rate);
            }
            return s;
        }

        // Low rushing air that swells and eases: brown noise with a slow wobble.
        private static float[] WindSamples(int len, System.Random r)
        {
            float[] s = new float[len];
            float brown = 0f, lp = 0f;
            double phase = r.NextDouble() * 6.28;
            for (int i = 0; i < len; i++)
            {
                brown = Mathf.Clamp(brown + White(r) * 0.02f, -1f, 1f) * 0.999f;
                lp += (White(r) - lp) * 0.05f;
                float swell = 0.55f + 0.45f * (float)Math.Sin(phase + i * 2.0 * Math.PI / len * 2.0);   // two swells per loop, so it loops
                s[i] = (brown * 0.8f + lp * 0.4f) * swell;
            }
            return s;
        }

        // A crack, then a rolling rumble that fades: three different strikes.
        private static float[] ThunderSamples(int len, System.Random r, int n)
        {
            float[] s = new float[len];
            float brown = 0f, lp = 0f;
            int crack = n == 2 ? Rate / 2 : Rate / 10;   // the third one is distant: softer, later crack
            float crackAmp = n == 2 ? 0.25f : 1f;
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / Rate;
                brown = Mathf.Clamp(brown + White(r) * 0.04f, -1f, 1f) * 0.998f;
                float roll = 0.6f + 0.4f * Mathf.Sin(t * (3f + n) + n) * Mathf.Sin(t * 1.3f);
                float env = Mathf.Exp(-t / (1.6f + n * 0.4f)) * Mathf.Clamp01(t * 6f);
                float v = brown * roll * env * 1.4f;
                if (i < crack * 4)
                {
                    lp += (White(r) - lp) * 0.6f;
                    v += lp * crackAmp * Mathf.Exp(-(float)i / crack);
                }
                s[i] = v;
            }
            return s;
        }

        // Blends the last 'span' samples into the first ones and drops them, so the end runs straight into the start.
        private static float[] Crossfade(float[] s, int span)
        {
            int n = s.Length;
            span = Mathf.Min(span, n / 3);
            float[] o = new float[n - span];
            for (int i = 0; i < o.Length; i++) o[i] = s[i];
            for (int i = 0; i < span; i++)
            {
                float k = (float)i / span;
                o[i] = s[i] * k + s[n - span + i] * (1f - k);
            }
            return o;
        }

        private static void Normalise(float[] s, float peak)
        {
            float m = 1e-6f;
            for (int i = 0; i < s.Length; i++) m = Mathf.Max(m, Mathf.Abs(s[i]));
            float k = peak / m;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }

        private static byte[] Wav(float[] s)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                int bytes = s.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                for (int i = 0; i < s.Length; i++) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(s[i], -1f, 1f) * 32767f));
                return ms.ToArray();
            }
        }
    }
}
#endif
