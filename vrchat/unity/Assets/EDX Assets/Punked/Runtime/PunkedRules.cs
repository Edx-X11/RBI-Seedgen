// RBI Punked, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The timing rules behind the city, free of Unity so CI tests them.
namespace RBI.Punked
{
    public static class PunkedRules
    {
        /// The ad frame showing at a server time (ms). Every player gets the same frame: server time is shared, unlike
        /// each player's own shader clock. 'offset' staggers pillars so they don't all change together.
        public static int AdFrame(long serverMs, float secondsPerAd, int frames, int offset)
        {
            if (frames <= 0) return 0;
            long per = (long)(secondsPerAd * 1000f);
            if (per < 500) per = 500;
            long slot = serverMs / per + offset;
            int f = (int)(slot - (slot / frames) * frames);   // Udon has no % for long: a - (a / b) * b is the same
            return f < 0 ? f + frames : f;
        }

        /// Milliseconds into the current ad (for the change wipe).
        public static long IntoAd(long serverMs, float secondsPerAd)
        {
            long per = (long)(secondsPerAd * 1000f);
            if (per < 500) per = 500;
            long r = serverMs - (serverMs / per) * per;
            return r < 0 ? r + per : r;
        }

        /// How many windows are lit at an hour of the day (0 to 24), from the evening peak down to the small hours.
        /// 'evening' is the share lit at 9 pm; daytime keeps a few on (offices, dark flats).
        public static float LitShare(float hour, float evening)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            float day = 0.15f * evening;
            if (hour >= 7f && hour < 17f) return day;                                    // daytime
            if (hour >= 17f && hour < 21f) return Lerp(day, evening, (hour - 17f) / 4f); // evening: lights come on
            if (hour >= 21f) return Lerp(evening, evening * 0.55f, (hour - 21f) / 3f);   // going to bed
            if (hour < 4f) return Lerp(evening * 0.55f, evening * 0.12f, hour / 4f);     // the small hours
            return Lerp(evening * 0.12f, day, (hour - 4f) / 3f);                         // early risers
        }

        /// The neon warm-up: a tube turned on stutters before it holds. Brightness 0 or 1 at 'ms' after switching on.
        public static float WarmUp(long ms, int seed)
        {
            if (ms >= 1200 || ms < 0) return 1f;
            long slot = ms / 60;
            uint h = (uint)(slot * 2654435761u) ^ (uint)(seed * 40503);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            float chance = 0.25f + 0.6f * ms / 1200f;   // more often on as it warms
            return (h - (h / 1000u) * 1000u) / 1000f < chance ? 1f : 0f;
        }

        private static float Lerp(float a, float b, float t)
        {
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            return a + (b - a) * t;
        }
    }
}
