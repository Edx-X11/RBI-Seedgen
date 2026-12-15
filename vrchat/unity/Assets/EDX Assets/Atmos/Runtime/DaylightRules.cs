// RBI Atmos: daylight, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Where the sun is, how bright the day is, and what colour the light and sky are, for any hour and place.
// The sun follows the real sky for the latitude you set (Glasgow by default), so winter days are short and low.
// Tested on every push.
using UnityEngine;

namespace RBI.Atmos
{
    public static class DaylightRules
    {
        public const int RealTime = 0, Cycle = 1, Fixed = 2, SharedRealTime = 3;
        public const int NoSummerTime = 0, EuropeSummerTime = 1, USSummerTime = 2;

        /// The hour (0..24) the sky shows. Real time uses the player's clock; a cycle runs on server time so
        /// everyone sees the same sky; fixed never moves.
        public static float Hour(int mode, float localHour, long serverMs, float minutesPerDay, float fixedHour, float offsetHours)
        {
            float h;
            if (mode == RealTime) h = localHour;
            else if (mode == Cycle)
            {
                double day = (minutesPerDay < 0.1f ? 0.1f : minutesPerDay) * 60000.0;
                double t = serverMs % day;
                if (t < 0) t += day;
                h = (float)(t / day * 24.0);
            }
            else h = fixedHour;
            h = (h + offsetHours) % 24f;
            return h < 0f ? h + 24f : h;
        }

        /// Day of week (0 Sunday) for a date, Sakamoto's method.
        public static int Weekday(int y, int m, int d)
        {
            int[] t = { 0, 3, 2, 5, 0, 3, 5, 1, 4, 6, 2, 4 };
            if (m < 3) y -= 1;
            return (y + y / 4 - y / 100 + y / 400 + t[m - 1] + d) % 7;
        }

        private static int DaysIn(int y, int m)
        {
            if (m == 2) return (y % 4 == 0 && (y % 100 != 0 || y % 400 == 0)) ? 29 : 28;
            return (m == 4 || m == 6 || m == 9 || m == 11) ? 30 : 31;
        }

        /// The date of the last Sunday of a month.
        public static int LastSunday(int y, int m)
        {
            int last = DaysIn(y, m);
            return last - Weekday(y, m, last);
        }

        /// The n-th Sunday (1-based) of a month.
        public static int NthSunday(int y, int m, int n)
        {
            int first = 1 + (7 - Weekday(y, m, 1)) % 7;
            return first + (n - 1) * 7;
        }

        /// Is summer time on at this UTC moment? Europe: last Sunday of March 01:00 UTC to last Sunday of October 01:00 UTC.
        /// US: second Sunday of March 2:00 local to first Sunday of November 2:00 local (standardOffset = the zone's winter offset).
        public static bool SummerTime(int rule, int y, int m, int d, float utcHour, float standardOffset)
        {
            if (rule == EuropeSummerTime)
            {
                if (m < 3 || m > 10) return false;
                if (m > 3 && m < 10) return true;
                int ls = LastSunday(y, m);
                if (m == 3) return d > ls || (d == ls && utcHour >= 1f);
                return d < ls || (d == ls && utcHour < 1f);
            }
            if (rule == USSummerTime)
            {
                if (m < 3 || m > 11) return false;
                if (m > 3 && m < 11) return true;
                if (m == 3)
                {
                    int s = NthSunday(y, 3, 2);
                    float startUtc = 2f - standardOffset;              // 02:00 standard local time
                    float hourOnDay = utcHour + (d - s) * 24f;
                    return hourOnDay >= startUtc;
                }
                int e = NthSunday(y, 11, 1);
                float endUtc = 2f - (standardOffset + 1f);              // 02:00 summer local time
                float h = utcHour + (d - e) * 24f;
                return h < endUtc;
            }
            return false;
        }

        /// Local hour (0..24) in a time zone from a UTC date and hour, with summer time when the rule says.
        public static float ZoneHour(int y, int m, int d, float utcHour, float standardOffset, int rule)
        {
            float h = utcHour + standardOffset + (SummerTime(rule, y, m, d, utcHour, standardOffset) ? 1f : 0f);
            h %= 24f;
            return h < 0f ? h + 24f : h;
        }

        /// The sun's height above the horizon and its compass bearing, in degrees, from solar time, latitude and day of year.
        public static void Sun(float hour, float latitude, int dayOfYear, out float elevation, out float azimuth)
        {
            float decl = -23.44f * Mathf.Cos(Mathf.Deg2Rad * (360f / 365f * (dayOfYear + 10)));
            float lat = Mathf.Deg2Rad * Mathf.Clamp(latitude, -89.9f, 89.9f), d = Mathf.Deg2Rad * decl;
            float ha = Mathf.Deg2Rad * (15f * (hour - 12f));
            float sinEl = Mathf.Sin(lat) * Mathf.Sin(d) + Mathf.Cos(lat) * Mathf.Cos(d) * Mathf.Cos(ha);
            sinEl = Mathf.Clamp(sinEl, -1f, 1f);
            elevation = Mathf.Asin(sinEl) * Mathf.Rad2Deg;
            // Bearing from north, clockwise.
            float y = -Mathf.Sin(ha) * Mathf.Cos(d);
            float x = Mathf.Sin(d) * Mathf.Cos(lat) - Mathf.Cos(d) * Mathf.Sin(lat) * Mathf.Cos(ha);
            azimuth = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            if (azimuth < 0f) azimuth += 360f;
        }

        /// A unit direction pointing at the sun (world +z is north, +x east, +y up), turned by the world's north offset.
        public static void Direction(float elevation, float azimuth, float northOffset, out float x, out float y, out float z)
        {
            float el = elevation * Mathf.Deg2Rad, az = (azimuth + northOffset) * Mathf.Deg2Rad;
            x = Mathf.Cos(el) * Mathf.Sin(az);
            y = Mathf.Sin(el);
            z = Mathf.Cos(el) * Mathf.Cos(az);
        }

        /// 0 at night, 1 in full day, smooth through twilight (sun 6 degrees below to 10 above the horizon).
        public static float Daylight(float elevation)
        {
            float t = Mathf.Clamp01((elevation + 6f) / 16f);
            return t * t * (3f - 2f * t);
        }

        /// How golden the light is: most at sunrise and sunset, none at noon or night.
        public static float Golden(float elevation)
        {
            if (elevation < -4f || elevation > 20f) return 0f;
            float peak = 3f;
            return elevation < peak ? Mathf.Clamp01((elevation + 4f) / (peak + 4f)) : Mathf.Clamp01(1f - (elevation - peak) / (20f - peak));
        }

        /// Sunlight colour: warm and low near the horizon, white overhead. Returns rgb in r, g, b.
        public static void SunColour(float elevation, out float r, out float g, out float b)
        {
            float gold = Golden(elevation);
            r = 1f; g = Mathf.Lerp(0.96f, 0.62f, gold); b = Mathf.Lerp(0.9f, 0.35f, gold);
        }

        /// Sunlight strength (before clouds): nothing below the horizon, full when high.
        public static float SunStrength(float elevation)
        {
            return Mathf.Clamp01(elevation / 25f) * 0.85f + Mathf.Clamp01((elevation + 2f) / 4f) * 0.15f;
        }

        /// Moonlight strength: a faint blue light at night only.
        public static float MoonStrength(float elevation)
        {
            return (1f - Daylight(elevation)) * 0.25f;
        }

        /// Ambient (sky) colour from night to day, through a dusky rose at twilight. Matches E_DX Rose's Night at night.
        public static void Ambient(float elevation, out float r, out float g, out float b)
        {
            float day = Daylight(elevation), gold = Golden(elevation);
            // night #160c12-ish plum, day soft blue-grey, twilight rose
            r = Mathf.Lerp(0.09f, 0.62f, day) + gold * 0.18f;
            g = Mathf.Lerp(0.05f, 0.68f, day) + gold * 0.04f;
            b = Mathf.Lerp(0.08f, 0.76f, day) - gold * 0.06f;
        }
    }
}
