// Just enough of UnityEngine for the world scripts' plain C# to compile in .NET tests. Same behaviour as Unity's.
namespace UnityEngine
{
    public static class Mathf
    {
        public static int FloorToInt(float f) => (int)System.Math.Floor(f);
        public static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Abs(float v) => System.Math.Abs(v);
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int RoundToInt(float f) => (int)System.Math.Round(f, System.MidpointRounding.ToEven);
        public static float Pow(float f, float p) => (float)System.Math.Pow(f, p);
        public static float Floor(float f) => (float)System.Math.Floor(f);
        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
    }
}
