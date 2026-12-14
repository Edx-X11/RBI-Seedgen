// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Bottle shapes, all original: each is a profile (radius, height in metres) spun round into a mesh (a lathe). The liquid
// follows the inside of the same profile, the way Maddie's cozy world bottles do (92% of the inner width, a little above
// the base), so it always fits the glass.
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace RBI.BaaBucks
{
    public static class BaaShapes
    {
        public const int Rocket = 0, Contour = 1, Classic = 2, LongNeck = 3, Flask = 4;

        /// Outer glass profile, bottom to top (radius, height). Base at y = 0.
        public static Vector2[] Profile(int shape)
        {
            switch (shape)
            {
                case Rocket:   // a tall bulb that tapers to a rocket nose, then the neck
                    return P(0.000f, 0.000f, 0.030f, 0.000f, 0.034f, 0.010f, 0.036f, 0.050f, 0.035f, 0.100f, 0.030f, 0.140f,
                             0.020f, 0.170f, 0.012f, 0.190f, 0.011f, 0.215f, 0.013f, 0.220f, 0.013f, 0.226f);
                case Contour:  // waisted in the middle, round hips and shoulders
                    return P(0.000f, 0.000f, 0.028f, 0.000f, 0.032f, 0.012f, 0.033f, 0.040f, 0.026f, 0.075f, 0.031f, 0.110f,
                             0.032f, 0.130f, 0.024f, 0.160f, 0.012f, 0.185f, 0.011f, 0.205f, 0.013f, 0.210f, 0.013f, 0.215f);
                case Classic:  // straight sides, sloping shoulders
                    return P(0.000f, 0.000f, 0.032f, 0.000f, 0.034f, 0.008f, 0.034f, 0.120f, 0.030f, 0.145f, 0.014f, 0.175f,
                             0.012f, 0.195f, 0.014f, 0.200f, 0.014f, 0.206f);
                case LongNeck: // slim body and a long neck
                    return P(0.000f, 0.000f, 0.029f, 0.000f, 0.031f, 0.008f, 0.031f, 0.115f, 0.026f, 0.135f, 0.012f, 0.160f,
                             0.010f, 0.225f, 0.012f, 0.230f, 0.012f, 0.236f);
                default:       // Flask: short and round
                    return P(0.000f, 0.000f, 0.040f, 0.000f, 0.046f, 0.015f, 0.047f, 0.050f, 0.042f, 0.080f, 0.026f, 0.100f,
                             0.016f, 0.112f, 0.015f, 0.135f, 0.017f, 0.140f, 0.017f, 0.146f);
            }
        }

        private static Vector2[] P(params float[] v)
        {
            Vector2[] p = new Vector2[v.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]);
            return p;
        }

        public static float Height(Vector2[] profile) { return profile[profile.Length - 1].y; }

        /// Radius of the profile at height y (straight lines between points).
        public static float RadiusAt(Vector2[] p, float y)
        {
            for (int i = 1; i < p.Length; i++)
                if (y <= p[i].y && p[i].y > p[i - 1].y)
                    return Mathf.Lerp(p[i - 1].x, p[i].x, Mathf.InverseLerp(p[i - 1].y, p[i].y, y));
            return p[p.Length - 1].x;
        }

        /// The liquid's profile: inside the glass (2 mm wall, 92% width), from just above the base to 'top' of the height.
        public static Vector2[] LiquidProfile(Vector2[] glass, float top)
        {
            float h = Height(glass);
            float y0 = Mathf.Max(0.004f, 0.03f * h), y1 = top * h;
            List<Vector2> p = new List<Vector2> { new Vector2(0f, y0) };
            const int Steps = 24;
            for (int i = 0; i <= Steps; i++)
            {
                float y = Mathf.Lerp(y0, y1, i / (float)Steps);
                p.Add(new Vector2(0.92f * Mathf.Max(0.002f, RadiusAt(glass, y) - 0.002f), y));
            }
            p.Add(new Vector2(0f, y1));
            return p.ToArray();
        }

        /// The widest radius between two heights (for the label band and the liquid shader's _Radius).
        public static float MaxRadius(Vector2[] p, float y0, float y1)
        {
            float r = 0f;
            for (int i = 0; i <= 20; i++) r = Mathf.Max(r, RadiusAt(p, Mathf.Lerp(y0, y1, i / 20f)));
            return r;
        }

        /// Spins a profile into a mesh. u goes round (0 to 1), v follows the profile's length (0 at the first point).
        public static Mesh Lathe(string name, Vector2[] prof, int sides)
        {
            float[] along = new float[prof.Length];
            for (int i = 1; i < prof.Length; i++) along[i] = along[i - 1] + Vector2.Distance(prof[i], prof[i - 1]);
            float total = Mathf.Max(1e-5f, along[prof.Length - 1]);
            List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            for (int i = 0; i < prof.Length; i++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    v.Add(new Vector3(Mathf.Cos(a) * prof[i].x, prof[i].y, Mathf.Sin(a) * prof[i].x));
                    uv.Add(new Vector2(s / (float)sides, along[i] / total));
                }
            int row = sides + 1;
            for (int i = 0; i < prof.Length - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * row + s, b = a + row;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            Mesh m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// A band round the bottle for the label: the glass profile pushed out 0.6 mm between two heights, uv v 0 to 1.
        public static Mesh LabelBand(string name, Vector2[] glass, float y0, float y1, int sides)
        {
            const int Rows = 10;
            Vector2[] p = new Vector2[Rows + 1];
            for (int i = 0; i <= Rows; i++)
            {
                float y = Mathf.Lerp(y0, y1, i / (float)Rows);
                p[i] = new Vector2(RadiusAt(glass, y) + 0.0006f, y);
            }
            Mesh m = Lathe(name, p, sides);
            // v straight up the band (not along the curve) so the print doesn't stretch
            Vector2[] uv = m.uv;
            Vector3[] vs = m.vertices;
            for (int i = 0; i < uv.Length; i++) uv[i].y = Mathf.InverseLerp(y0, y1, vs[i].y);
            m.uv = uv;
            return m;
        }

        /// A crown cap: a short ring with crimps round its edge and a flat top (radius r, height h).
        public static Mesh Cap(string name, float r, float h)
        {
            const int Crimps = 21, PerCrimp = 4;
            int sides = Crimps * PerCrimp;
            List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            for (int ring = 0; ring < 2; ring++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float crimp = ring == 0 ? 1f + 0.08f * Mathf.Abs(Mathf.Sin(s / (float)PerCrimp * Mathf.PI)) : 1f;
                    v.Add(new Vector3(Mathf.Cos(a) * r * crimp, ring * h, Mathf.Sin(a) * r * crimp));
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
            int row = sides + 1;
            for (int s = 0; s < sides; s++) { t.Add(s); t.Add(s + row); t.Add(s + 1); t.Add(s + 1); t.Add(s + row); t.Add(s + row + 1); }
            int centre = v.Count;
            v.Add(new Vector3(0f, h, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
            int topStart = v.Count;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r));
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int s = 0; s < sides; s++) { t.Add(centre); t.Add(topStart + s + 1); t.Add(topStart + s); }
            Mesh m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
#endif
