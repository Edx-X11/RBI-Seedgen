// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// The money rules, free of Unity so CI tests them: daily visit streaks and bonuses, drink sips and caps, and labels.
namespace RBI.BaaBucks
{
    public static class BaaBucksRules
    {
        /// Days between two date keys (yyyymmdd), counting real calendar days (month and year ends included).
        public static int DaysBetween(int fromKey, int toKey)
        {
            return DayNumber(toKey) - DayNumber(fromKey);
        }

        /// Days since 1 March of year 0 for a yyyymmdd key (the usual civil-calendar trick; leap years included).
        public static int DayNumber(int key)
        {
            int y = key / 10000, m = key / 100 % 100, d = key % 100;
            if (m <= 2) { y -= 1; m += 12; }
            int era = (y >= 0 ? y : y - 399) / 400;
            int yoe = y - era * 400;
            int doy = (153 * (m - 3) + 2) / 5 + d - 1;
            int doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
            return era * 146097 + doe;
        }

        /// The streak after a visit today: same day keeps it, the next day adds one, a missed day starts again at 1.
        /// A first visit (lastKey 0) or a clock that went backwards starts at 1 too.
        public static int NextStreak(int lastKey, int streak, int todayKey)
        {
            if (lastKey <= 0) return 1;
            int gap = DaysBetween(lastKey, todayKey);
            if (gap == 0) return streak < 1 ? 1 : streak;
            if (gap == 1) return streak + 1;
            return 1;
        }

        /// True when today's bonus hasn't been given yet.
        public static bool BonusDue(int lastKey, int todayKey)
        {
            return lastKey <= 0 || DaysBetween(lastKey, todayKey) > 0;
        }

        /// The daily bonus for a streak: base, plus 'step' for each day after the first, up to 'capDays'.
        public static int DailyBonus(int streak, int baseAmount, int step, int capDays)
        {
            if (streak < 1) streak = 1;
            int extra = streak - 1;
            if (extra > capDays - 1) extra = capDays - 1;
            if (extra < 0) extra = 0;
            return baseAmount + extra * step;
        }

        /// The fill left after a sip (0 to 1). 'sips' is how many sips a full drink holds.
        public static float AfterSip(float fill, int sips)
        {
            if (sips < 1) sips = 1;
            float next = fill - 1f / sips;
            return next < 0.0001f ? 0f : next;
        }

        /// How many sips are left in a drink at this fill, rounded up (a drop counts as a sip).
        public static int SipsLeft(float fill, int sips)
        {
            if (fill <= 0f) return 0;
            int n = (int)System.Math.Ceiling(fill * sips - 0.0001);
            return n < 1 ? 1 : n;
        }

        /// "5 BaaBucks", "1 BaaBuck", "0 BaaBucks".
        public static string Money(int amount, string singular, string plural)
        {
            return amount + " " + (amount == 1 || amount == -1 ? singular : plural);
        }

        /// How many cap models to show in a stash for a balance: one per 'each' BaaBucks, at most 'most'.
        public static int CapsShown(int balance, int each, int most)
        {
            if (balance <= 0 || each <= 0) return 0;
            int n = (balance + each - 1) / each;
            return n > most ? most : n;
        }
    }
}
