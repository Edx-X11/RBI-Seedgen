// RBI Atmos: ticker and toasts, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Filling in ticker lines, scrolling them, and the toast queue. Tested on every push.
using UnityEngine;

namespace RBI.Atmos
{
    public static class FeedRules
    {
        /// "this morning" (5-12), "this afternoon" (12-17), "this evening" (17-21) or "tonight".
        public static string Part(int hour)
        {
            if (hour >= 5 && hour < 12) return "this morning";
            if (hour >= 12 && hour < 17) return "this afternoon";
            if (hour >= 17 && hour < 21) return "this evening";
            return "tonight";
        }

        /// Fills in {weather}, {time}, {players}, {date} and {part} (this morning / afternoon / evening, tonight) in a ticker line.
        public static string Fill(string line, string weather, int hour, int minute, int players, string date)
        {
            if (line == null) return "";
            string time = (hour < 10 ? "0" : "") + hour + ":" + (minute < 10 ? "0" : "") + minute;
            // Tickers made before {part} existed say "here tonight" whatever the hour: that follows the clock too.
            line = line.Replace("here tonight", "here {part}");
            return line.Replace("{weather}", weather).Replace("{time}", time).Replace("{players}", players.ToString()).Replace("{date}", date).Replace("{part}", Part(hour));
        }

        /// A short date like "Tue 15 Dec" (dayOfWeek 0 = Sunday).
        public static string Date(int dayOfWeek, int day, int month)
        {
            string days = "SunMonTueWedThuFriSat", months = "JanFebMarAprMayJunJulAugSepOctNovDec";
            int w = ((dayOfWeek % 7) + 7) % 7, m = Mathf.Clamp(month, 1, 12) - 1;
            return days.Substring(w * 3, 3) + " " + day + " " + months.Substring(m * 3, 3);
        }

        /// Joins lines with a separator into one strip.
        public static string Join(string[] lines, int count, string separator)
        {
            string s = "";
            for (int i = 0; i < count; i++)
            {
                if (lines[i] == null || lines[i].Length == 0) continue;
                if (s.Length > 0) s += separator;
                s += lines[i];
            }
            return s;
        }

        /// Where the strip's left edge is at time t: starts just off the right edge and runs off the left, then loops.
        public static float Scroll(float t, float speed, float viewWidth, float textWidth)
        {
            float span = viewWidth + Mathf.Max(textWidth, 1f);
            float d = (t * Mathf.Max(speed, 0.01f)) % span;
            if (d < 0f) d += span;
            return viewWidth - d;
        }

        // Toast queue: messages wait in a ring of fixed size; a full queue drops the oldest waiting one.

        /// Adds to the end of the queue. Returns the new count.
        public static int Push(string[] queue, int head, int count, string message)
        {
            int size = queue.Length;
            if (size == 0) return 0;
            if (count == size) { queue[head] = message; return count; }   // full: the caller moves head on (see Next)
            queue[(head + count) % size] = message;
            return count + 1;
        }

        /// The new head after taking one off the front.
        public static int Next(int head, int size) { return size == 0 ? 0 : (head + 1) % size; }

        /// How visible a toast is t seconds after it appears: fades in, holds, fades out.
        public static float Fade(float t, float fadeIn, float hold, float fadeOut)
        {
            if (t < 0f) return 0f;
            if (t < fadeIn) return t / Mathf.Max(fadeIn, 1e-4f);
            if (t < fadeIn + hold) return 1f;
            return Mathf.Clamp01(1f - (t - fadeIn - hold) / Mathf.Max(fadeOut, 1e-4f));
        }
    }
}
