// E_DX Udon Core, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
//
// The same number for everyone, every day, with no networking: a seed is SHA-256 of "<topic>:<yyyy-mm-dd>".
// Every player in every instance (and any website or app that does the same sum) gets the same seed for the
// same topic and date, so a world can have a daily maze, daily loot or a daily puzzle without syncing a byte.
//
//   long seed = EDXDaily.SeedToday("my-world:maze");            // today in UTC: the same moment worldwide
//   long state = seed;                                          // then draw from it with EDXRandom
//   int room = EDXRandom.Range(ref state, 0, 12);
//
// Pick a topic that is yours ("<your world>:<thing>") so two worlds don't share seeds by accident.
// Used by E_DX's own projects: RBI Seedgen's seed of the day is Seed("rbi-seedgen:daily", date), and
// Daily Baa's sheep is Number("daily-baa", date, 1, 100). Both match their websites.

namespace RBI.Core
{
    public static class EDXDaily
    {
        /// "yyyy-mm-dd" (ISO 8601), the form every seed is made from.
        public static string IsoDate(int year, int month, int day)
        {
            return Pad(year, 4) + "-" + Pad(month, 2) + "-" + Pad(day, 2);
        }

        /// yyyymmdd as one int (20261214): handy to sync, compare or store a day.
        public static int DateKey(int year, int month, int day)
        {
            return year * 10000 + month * 100 + day;
        }

        public static int TodayKeyUtc()
        {
            System.DateTime now = System.DateTime.UtcNow;
            return DateKey(now.Year, now.Month, now.Day);
        }

        public static int TodayKeyLocal()
        {
            System.DateTime now = System.DateTime.Now;
            return DateKey(now.Year, now.Month, now.Day);
        }

        /// The 64-bit seed for a topic on a date: the first 8 bytes of SHA-256(topic + ":" + yyyy-mm-dd), big-endian.
        public static long Seed(string topic, int year, int month, int day)
        {
            return EDXHash.ReadLong(Digest(topic, year, month, day), 0);
        }

        public static long SeedForKey(string topic, int dateKey)
        {
            return Seed(topic, dateKey / 10000, (dateKey / 100) % 100, dateKey % 100);
        }

        /// Today's seed, by the UTC date, so it changes at the same moment for everyone.
        public static long SeedToday(string topic)
        {
            return SeedForKey(topic, TodayKeyUtc());
        }

        /// The first 4 bytes as an unsigned 32-bit number.
        public static uint Seed32(string topic, int year, int month, int day)
        {
            return EDXHash.ReadUInt(Digest(topic, year, month, day), 0);
        }

        /// A whole number from low to high (both included) for a topic on a date: Seed32 mod the range, plus low.
        public static int Number(string topic, int year, int month, int day, int low, int high)
        {
            if (high < low) return low;
            uint span = (uint)(high - low) + 1;
            uint s = Seed32(topic, year, month, day);
            return low + (int)(s - (s / span) * span);   // Udon has no % for uint: a - (a / b) * b is the same
        }

        private static byte[] Digest(string topic, int year, int month, int day)
        {
            return EDXHash.Sha256Text(topic + ":" + IsoDate(year, month, day));
        }

        private static string Pad(int value, int width)
        {
            string s = value.ToString();
            while (s.Length < width) s = "0" + s;
            return s;
        }
    }
}
