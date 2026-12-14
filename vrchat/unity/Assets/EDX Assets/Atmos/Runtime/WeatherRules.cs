// RBI Atmos, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Weather rules for UdonSharp, kept free of Unity so CI tests them: the weather types, what each looks and sounds
// like (as 0 to 1 amounts the shaders and audio read), and a daily schedule that every instance shares.
using RBI.Core;

namespace RBI.Atmos
{
    public static class WeatherRules
    {
        public const int Clear = 0, Cloudy = 1, Drizzle = 2, Rain = 3, Storm = 4, Fog = 5, Snow = 6, NeonRain = 7;
        public const int Count = 8;

        // What each weather sets, as amounts from 0 to 1:
        public const int Precipitation = 0, Snowfall = 1, Clouds = 2, FogAmount = 3, Wetness = 4, Lightning = 5, Wind = 6, Neon = 7;
        public const int Channels = 8;

        public static string Name(int weather)
        {
            string[] names = { "Clear", "Cloudy", "Drizzle", "Rain", "Storm", "Fog", "Snow", "Neon rain" };
            return weather >= 0 && weather < Count ? names[weather] : "";
        }

        /// The amount of a channel for a weather.
        public static float Amount(int weather, int channel)
        {
            //                 rain  snow  cloud fog   wet   bolt  wind  neon
            float[] table = {
                               0f,   0f,   0.1f, 0f,   0f,   0f,   0.1f, 0f,     // clear
                               0f,   0f,   0.7f, 0.1f, 0f,   0f,   0.3f, 0f,     // cloudy
                               0.3f, 0f,   0.8f, 0.2f, 0.5f, 0f,   0.2f, 0f,     // drizzle
                               0.75f, 0f,  0.9f, 0.3f, 0.9f, 0f,   0.4f, 0f,     // rain
                               1f,   0f,   1f,   0.35f, 1f,  1f,   0.9f, 0f,     // storm
                               0f,   0f,   0.6f, 1f,   0.3f, 0f,   0.05f, 0f,    // fog
                               0f,   0.8f, 0.8f, 0.4f, 0.2f, 0f,   0.3f, 0f,     // snow
                               0.6f, 0f,   0.9f, 0.5f, 1f,   0f,   0.3f, 1f      // neon rain
            };
            if (weather < 0 || weather >= Count || channel < 0 || channel >= Channels) return 0f;
            return table[weather * Channels + channel];
        }

        /// A channel partway from one weather to another (t from 0 to 1), eased so changes start and end gently.
        public static float Blend(int from, int to, int channel, float t)
        {
            t = t < 0f ? 0f : (t > 1f ? 1f : t);
            float e = t * t * (3f - 2f * t);
            float a = Amount(from, channel), b = Amount(to, channel);
            return a + (b - a) * e;
        }

        /// Which weather follows which: weights for a calm, Scottish-feeling sequence. Snow only in winter months.
        public static int[] NextWeights(int weather, int month)
        {
            bool winter = month == 12 || month <= 2;
            int[] w;
            if (weather == Clear) w = new int[] { 50, 35, 8, 2, 0, 5, winter ? 5 : 0, 0 };
            else if (weather == Cloudy) w = new int[] { 25, 35, 18, 10, 2, 6, winter ? 6 : 0, 0 };
            else if (weather == Drizzle) w = new int[] { 5, 30, 30, 25, 3, 5, winter ? 4 : 0, 0 };
            else if (weather == Rain) w = new int[] { 2, 25, 25, 30, 12, 3, winter ? 3 : 0, 0 };
            else if (weather == Storm) w = new int[] { 0, 20, 20, 45, 15, 0, 0, 0 };
            else if (weather == Fog) w = new int[] { 25, 40, 15, 5, 0, 15, 0, 0 };
            else if (weather == Snow) w = new int[] { 10, 35, 5, 5, 0, 10, winter ? 35 : 0, 0 };
            else w = new int[] { 0, 30, 20, 30, 10, 0, 0, 10 };   // neon rain only comes from a world that asks for it
            return w;
        }

        /// Picks the next weather from the weights, with r a number from 0 up to the weights' total.
        public static int Pick(int[] weights, int r)
        {
            for (int i = 0; i < weights.Length; i++)
            {
                if (r < weights[i]) return i;
                r -= weights[i];
            }
            return Cloudy;
        }

        public static int Total(int[] weights)
        {
            int t = 0;
            for (int i = 0; i < weights.Length; i++) t += weights[i];
            return t;
        }

        /// The day's weather, one per hour (24 values), the same in every instance and for every player: from
        /// EDXDaily's seed for the topic and date. Each hour follows from the last, so the day hangs together.
        public static int[] Day(string topic, int year, int month, int day)
        {
            long state = EDXDaily.Seed(topic, year, month, day);
            int[] hours = new int[24];
            int[] start = { 40, 35, 10, 8, 0, 7, month == 12 || month <= 2 ? 6 : 0, 0 };
            int current = Pick(start, EDXRandom.Range(ref state, 0, Total(start)));
            for (int h = 0; h < 24; h++)
            {
                hours[h] = current;
                if (h % 2 == 1)   // weather changes at most every two hours
                {
                    int[] w = NextWeights(current, month);
                    current = Pick(w, EDXRandom.Range(ref state, 0, Total(w)));
                }
            }
            return hours;
        }

        /// Seconds until the next lightning flash in a storm, from a random number u (0 to 1): mostly 6 to 20 s apart.
        public static float NextLightning(float u)
        {
            return 6f + 14f * u * u;
        }
    }
}
