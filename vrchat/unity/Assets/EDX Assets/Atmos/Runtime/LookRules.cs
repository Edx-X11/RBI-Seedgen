// RBI Atmos: looks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Ready-made moods that tint the ambient light, fog and sun on top of the time of day and the weather.
// Tested on every push.
using UnityEngine;

namespace RBI.Atmos
{
    public static class LookRules
    {
        public const int Natural = 0, RainyNight = 1, GoldenHour = 2, Overcast = 3, NeonNoir = 4, FogBank = 5, CosyLamp = 6, Moonlit = 7;
        public const int Count = 8;

        // Channels: ambient r g b, fog r g b, fog density, sun r g b, sun scale, strength
        public const int AmbR = 0, AmbG = 1, AmbB = 2, FogR = 3, FogG = 4, FogB = 5, FogDensity = 6, SunR = 7, SunG = 8, SunB = 9, SunScale = 10, Strength = 11;
        public const int Channels = 12;

        public static string Name(int look)
        {
            switch (look)
            {
                case RainyNight: return "Rainy night";
                case GoldenHour: return "Golden hour";
                case Overcast: return "Overcast";
                case NeonNoir: return "Neon noir";
                case FogBank: return "Fog bank";
                case CosyLamp: return "Cosy lamp";
                case Moonlit: return "Moonlit";
            }
            return "Natural";
        }

        /// One value of a look. Colours are 0..1; Natural has strength 0 so it leaves the day as it is.
        public static float Value(int look, int channel)
        {
            switch (look)
            {
                case RainyNight: return Pick(channel, 0.086f, 0.047f, 0.07f, 0.16f, 0.32f, 0.34f, 0.025f, 0.7f, 0.75f, 0.9f, 0.25f, 0.9f);
                case GoldenHour: return Pick(channel, 0.62f, 0.45f, 0.36f, 0.85f, 0.62f, 0.45f, 0.006f, 1f, 0.72f, 0.45f, 1.1f, 0.8f);
                case Overcast: return Pick(channel, 0.48f, 0.5f, 0.54f, 0.6f, 0.62f, 0.65f, 0.015f, 0.85f, 0.88f, 0.92f, 0.45f, 0.85f);
                case NeonNoir: return Pick(channel, 0.28f, 0.06f, 0.26f, 0.3f, 0.06f, 0.32f, 0.016f, 0.3f, 0.85f, 0.9f, 0.35f, 0.95f);
                case FogBank: return Pick(channel, 0.55f, 0.57f, 0.6f, 0.62f, 0.64f, 0.68f, 0.02f, 0.9f, 0.92f, 0.95f, 0.35f, 0.9f);
                case CosyLamp: return Pick(channel, 0.46f, 0.28f, 0.13f, 0.3f, 0.17f, 0.09f, 0.01f, 1f, 0.68f, 0.36f, 0.6f, 0.85f);
                case Moonlit: return Pick(channel, 0.12f, 0.16f, 0.26f, 0.1f, 0.13f, 0.2f, 0.012f, 0.62f, 0.72f, 0.95f, 0.35f, 0.85f);
            }
            return Pick(channel, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.01f, 1f, 1f, 1f, 1f, 0f);
        }

        /// Looks that are about the weather rather than the hour (Overcast, Fog bank) still get darker at night: their
        /// ambient and fog colours are scaled by this, from the daylight amount (0 at night, 1 in full day).
        public static bool FollowsDay(int look) { return look == Overcast || look == FogBank; }

        public static float Lift(int look, int channel, float daylight)
        {
            if (!FollowsDay(look) || channel > FogB) return 1f;
            return Mathf.Lerp(0.18f, 1f, Mathf.Clamp01(daylight));
        }

        /// Apply, with a day-following look's colours dimmed for the time of day.
        public static float ApplyLit(float dayValue, int look, int channel, float t, float daylight)
        {
            float s = Mathf.Clamp01(Value(look, Strength) * t);
            return Mathf.Lerp(dayValue, Value(look, channel) * Lift(look, channel, daylight), s);
        }

        private static float Pick(int c, float a0, float a1, float a2, float a3, float a4, float a5, float a6, float a7, float a8, float a9, float a10, float a11)
        {
            switch (c)
            {
                case 0: return a0; case 1: return a1; case 2: return a2; case 3: return a3; case 4: return a4; case 5: return a5;
                case 6: return a6; case 7: return a7; case 8: return a8; case 9: return a9; case 10: return a10; case 11: return a11;
            }
            return 0f;
        }

        /// Blends what the day gives towards the look, by the look's strength times t (0..1, for fading between looks).
        public static float Apply(float dayValue, int look, int channel, float t)
        {
            float s = Mathf.Clamp01(Value(look, Strength) * t);
            return Mathf.Lerp(dayValue, Value(look, channel), s);
        }
    }
}
