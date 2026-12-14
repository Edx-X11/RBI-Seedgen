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
    }
}
