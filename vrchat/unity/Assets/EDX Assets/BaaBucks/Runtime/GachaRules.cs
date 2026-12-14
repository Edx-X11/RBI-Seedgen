// RBI BaaBucks, by Maddie/Matta (E_DX). MIT licence: see LICENSE.md in the package.
// Gacha rules, free of Unity so CI tests them: tier odds with a pity timer, picking a prize in a tier, duplicate refunds,
// and the collection mask (up to 31 prizes in one saved int).
namespace RBI.BaaBucks
{
    public static class GachaRules
    {
        /// The tier for a roll u (0 to 1) given each tier's weight. 'pity' is spins since the last prize of tier 'pityTier'
        /// or better; at 'pityAt' spins the roll is lifted to at least that tier. pityAt 0 turns pity off.
        public static int Tier(float u, int[] weights, int pity, int pityAt, int pityTier)
        {
            int total = 0;
            for (int i = 0; i < weights.Length; i++) total += weights[i] < 0 ? 0 : weights[i];
            int tier = 0;
            if (total > 0)
            {
                float pick = u * total;
                int run = 0;
                tier = weights.Length - 1;
                for (int i = 0; i < weights.Length; i++)
                {
                    run += weights[i] < 0 ? 0 : weights[i];
                    if (pick < run) { tier = i; break; }
                }
            }
            if (pityAt > 0 && pity + 1 >= pityAt && tier < pityTier) tier = pityTier;
            return tier;
        }

        /// The pity count after a spin landed on 'tier'.
        public static int NextPity(int pity, int tier, int pityTier)
        {
            return tier >= pityTier ? 0 : pity + 1;
        }

        /// The prize index for a roll u (0 to 1) among prizes of 'tier'. Falls back to a lower tier if none exist, then to
        /// any prize; -1 only when there are no prizes at all.
        public static int Prize(float u, int[] prizeTier, int tier)
        {
            for (int t = tier; t >= -1; t--)
            {
                int count = 0;
                for (int i = 0; i < prizeTier.Length; i++) if (t < 0 || prizeTier[i] == t) count++;
                if (count == 0) continue;
                int k = (int)(u * count);
                if (k >= count) k = count - 1;
                if (k < 0) k = 0;
                for (int i = 0; i < prizeTier.Length; i++)
                {
                    if (t >= 0 && prizeTier[i] != t) continue;
                    if (k == 0) return i;
                    k--;
                }
            }
            return -1;
        }

        public static bool Has(int mask, int i) { return i >= 0 && i < 31 && (mask & (1 << i)) != 0; }
        public static int With(int mask, int i) { return i >= 0 && i < 31 ? mask | (1 << i) : mask; }

        public static int Count(int mask, int prizes)
        {
            int c = 0;
            for (int i = 0; i < prizes && i < 31; i++) if ((mask & (1 << i)) != 0) c++;
            return c;
        }

        /// True when every prize is collected.
        public static bool Complete(int mask, int prizes)
        {
            return prizes > 0 && Count(mask, prizes) >= (prizes < 31 ? prizes : 31);
        }

        /// BaaBucks back for a duplicate: 'refund' per tier (index by tier), never more than the spin cost.
        public static int DuplicateRefund(int tier, int[] refund, int spinCost)
        {
            if (refund == null || tier < 0 || tier >= refund.Length) return 0;
            int r = refund[tier];
            if (r < 0) r = 0;
            return r > spinCost ? spinCost : r;
        }
    }
}
