# RBI BaaBucks

BaaBucks for VRChat worlds: drinks, a vending machine, a caps stash, shop items and daily bonuses. Use **EDX Assets > BaaBucks**.

## The wallet

The money lives in **RBI Wallet** (part of Udon Core), in each player's PlayerData under `baabucks_balance`. Any script that uses the same key shares the same balance, such as the gacha in Maddie's cozy world. Every add and spend reads the saved balance first and writes the result straight away, so several scripts can share one balance safely.

PlayerData is kept per world: a new world starts everyone at 0. BaaBucks is a fun counter for cosmetic things, not a secure economy.

## Baa Drinks

*Make Baa Drinks* builds five original drinks as pickups:

| Drink | Bottle |
|---|---|
| Baa-Cola | Rocket |
| Baa-Berry | Contour |
| Baa-Orange | Classic |
| Sundown Baa-saparilla | Long neck |
| Highland Baa ginger brew | Flask |

Each has a painted label and a crown cap with the BaaBucks sheep. Use (the trigger) takes a sip; five sips finish it, and the cap pays 1 BaaBuck. Empties go back to their machine after 20 seconds.

**RBI Liquid shader** (`RBI/BaaBucks/Liquid`): the surface stays level when the bottle tips, sloshes when it moves and settles, and has a foam line and fizz. The fill level is synced, so everyone sees how much is left.

## Baa Gacha

*Create Baa Gacha* builds a machine, a collection board and eight capsule prizes. It grew from the gacha in Maddie's cozy world.

- **Spin** for 5 BaaBucks. The tier odds are yours to set; 55% common, 33% rare and 12% ultra-rare by default.
- **Pity**: a rare or better is guaranteed within 10 spins.
- **Duplicates** refund 1, 2 or 4 BaaBucks, by tier. Collecting the whole set pays a 25 BaaBuck bonus, once.
- **Saved per player**: the collection, the pity count and your spins. The collection uses `gacha_unlocked_mask`, the same key as the cozy world, so collections carry over within one world.
- **Prizes**: up to 31, each a single pooled pickup that's either in the machine or out. Unlocked prizes can be spawned from the board. *RBI Pickup Reset* and *RBI Void Catcher* send idle prizes home.

## Vending machine, caps stash and shop

- **Vending machine**: five slots of four drinks each. Pay from your wallet and a drink drops into the tray for everyone.
- **Caps stash**: a tin that shows your balance as a pile of caps, with the amount on the front.
- **Shop items**: *Make Selected Shop Items* turns objects into things to buy. An *unlock* is bought once and saved. A *repeat* item sends `_OnBought` every time.
- **Daily visit bonus** (on the wallet): 3 BaaBucks on your first visit of the day (UTC), plus 1 for each day in a row, up to 9. Hanging-out pay is there too, but off, because the cozy world's gacha already gives +1 every 15 minutes.
