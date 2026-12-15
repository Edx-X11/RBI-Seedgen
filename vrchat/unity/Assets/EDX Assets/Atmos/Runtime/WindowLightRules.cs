// RBI Atmos: window light, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The patch of sunlight a window throws on the floor and walls (mirrors RBIWindowLight.shader). From a point,
// follow a ray towards the sun; if it passes through the window's frame (and not a bar between panes), it's lit.
// Tested on every push.
using UnityEngine;

namespace RBI.Atmos
{
    public static class WindowLightRules
    {
        /// Where a ray from p towards the sun crosses the window, as (u, v) from -1 to 1 across it, or false if it
        /// never reaches the window (going away from it, or parallel). c = window centre, r/u = half-size vectors.
        public static bool Hit(Vector3 p, Vector3 toSun, Vector3 c, Vector3 r, Vector3 up, out float hu, out float hv)
        {
            hu = 0f; hv = 0f;
            Vector3 n = Cross(r, up);
            float denom = Dot(toSun, n);
            if (Mathf.Abs(denom) < 1e-6f) return false;
            float t = Dot(Sub(c, p), n) / denom;
            if (t <= 0f) return false;
            Vector3 h = new Vector3(p.x + toSun.x * t - c.x, p.y + toSun.y * t - c.y, p.z + toSun.z * t - c.z);
            hu = Dot(h, r) / Mathf.Max(Dot(r, r), 1e-8f);
            hv = Dot(h, up) / Mathf.Max(Dot(up, up), 1e-8f);
            return true;
        }

        /// 1 where light comes through, 0 on the frame and the bars between panes, soft over 'soft' of the window.
        public static float Through(float u, float v, int panesX, int panesY, float bar, float soft)
        {
            float edge = Mathf.Min(1f - Mathf.Abs(u), 1f - Mathf.Abs(v));
            float inside = Mathf.Clamp01(edge / Mathf.Max(soft, 1e-4f));
            if (inside <= 0f) return 0f;
            float gx = Bars((u * 0.5f + 0.5f) * Mathf.Max(panesX, 1), bar, soft), gy = Bars((v * 0.5f + 0.5f) * Mathf.Max(panesY, 1), bar, soft);
            return inside * gx * gy;
        }

        // 0 on a bar (at whole numbers), 1 between them.
        private static float Bars(float x, float bar, float soft)
        {
            float f = x - Mathf.Floor(x);
            float d = Mathf.Min(f, 1f - f);
            return Mathf.Clamp01((d - bar * 0.5f) / Mathf.Max(soft, 1e-4f) + 0.5f);
        }

        private static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        private static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        private static Vector3 Sub(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
    }
}
