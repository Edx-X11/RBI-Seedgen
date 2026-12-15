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
        public const float Deg2Rad = (float)(System.Math.PI / 180.0), Rad2Deg = (float)(180.0 / System.Math.PI);
        public static float Sin(float f) => (float)System.Math.Sin(f);
        public static float Cos(float f) => (float)System.Math.Cos(f);
        public static float Asin(float f) => (float)System.Math.Asin(f);
        public static float Atan2(float y, float x) => (float)System.Math.Atan2(y, x);
        public static int Clamp(int v, int lo, int hi) => v < lo ? lo : (v > hi ? hi : v);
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
