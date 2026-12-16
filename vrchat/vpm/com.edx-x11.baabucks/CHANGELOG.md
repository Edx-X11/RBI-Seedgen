# Changelog

## 1.0.5 (2026-12-16)

- Vending Machine: finished now, as in Harborlight Loft: a dark kick plinth, a chrome header band, chrome edge rails, a chrome-framed window round the front panel and a push flap over the tray.

## 1.0.4 (2026-12-16)

- Gacha: the machine is turned now, as in Harborlight Loft, instead of a box: a footed base, a rounded pink drum, a chrome collar under the glass dome, a chrome coin plate behind the crank and a prize chute. The old box keeps its collider and script (the prizes wait inside it) but isn't drawn, so nothing about how it plays changes.

## 1.0.3 (2026-12-15)

- Fixed: a spin on a machine with no prizes for the tier it rolled kept your BaaBucks. It now rolls first and only charges for a real prize.
- Fixed: an older message's timer could hide a newer one on the gacha banner.
- Fixed: the earner retried forever when it had no wallet; the playtime reward paid while you were AFK (now only if you've moved or looked around).
- Drinks sync with Continuous mode beside VRC Object Sync (Manual sync there may not deliver the fill level).
- Bottles don't fizz: drinks have a Can Style switch (sips, fizz, sound and the cap reward), off for the five bottles, per the cosy-world rule that only cans fizz.
- Gacha prize cards show a capsule picture instead of an empty ring. The vending machine gets its own vend and "not enough" sounds. A new wallet comes with a small balance board.

## 1.0.2 (2026-12-15)

- Fixed: the liquid shader didn't compile: a variable was called `half`, which is a type name in shaders.

## 1.0.1 (2026-12-15)

- Fixed: the gacha used ~, which Udon doesn't have; same result, now Udon-safe.

## 1.0.0 (2026-12-14)

First release: Baa Drinks with the RBI Liquid shader, vending machine, caps stash, shop items, daily bonus with streaks.
