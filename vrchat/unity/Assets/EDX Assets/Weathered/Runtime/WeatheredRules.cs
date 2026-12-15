// RBI Weathered, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The age maths, shared by the shaders (RBIWeathered.cginc) and the scripts, and tested on every push.
using UnityEngine;

namespace RBI.Weathered
{
    public static class WeatheredRules
    {
        /// A material's age once the world's shift is added (each material can opt out with follow = 0).
        public static float Age(float own, float shift, float follow)
        {
            return Mathf.Clamp01(own + shift * follow);
        }

        /// How much of a layer shows at this age: none before start, all by full, a smooth S between.
        public static float Coverage(float age, float start, float full)
        {
            float width = Mathf.Max(full - start, 0.001f);
            float t = Mathf.Clamp01((age - start) / width);
            return t * t * (3f - 2f * t);
        }

        /// The world shift that makes a material of age 'own' look as old as 'target'.
        public static float ShiftFor(float own, float target)
        {
            return Mathf.Clamp(target - own, -1f, 1f);
        }

        /// Time-lapse: age from a start, moving 'perHour' per real hour, clamped to 0..1, looping if asked.
        /// Driven by server time so everyone in the instance sees the same age.
        public static float TimeLapse(float start, float perHour, double hours, bool loop)
        {
            float a = start + perHour * (float)hours;
            if (loop) return a - Mathf.Floor(a);
            return Mathf.Clamp01(a);
        }

        /// Ages as words, for the controller's label.
        public static string Describe(float age)
        {
            if (age < 0.1f) return "Brand new";
            if (age < 0.3f) return "Lived in";
            if (age < 0.55f) return "Worn";
            if (age < 0.8f) return "Neglected";
            return "Derelict";
        }

        /// One slider step, kept in range.
        public static float Step(float age, int steps, float stepSize)
        {
            return Mathf.Clamp01(age + steps * stepSize);
        }
    }
}
