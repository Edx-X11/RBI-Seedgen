# Changelog

## 1.1.1 (2026-12-15)

- Fixed: the Atmos editor menus no longer fail to compile with "UdonSharpBehaviour could not be found" (missing `using UdonSharp;`).

## 1.1.0 (2026-12-15)

- **RBI Daylight**: the sun and moon follow the real sky for your latitude (Glasgow by default). Time can be a day cycle on server time, each player's clock, a fixed hour, or real time shared by everyone in one time zone with UK/EU or US summer time.
- **Looks**: Rainy night, Golden hour, Overcast, Neon noir, Fog bank, Cosy lamp and Moonlit, synced and faded, from a panel.
- **RBI Sky**: day, golden hour and plum night, with stars, the moon, and drifting clouds that follow the weather and light up with lightning.
- **Day & Night Bakes**: bake day and night (and dusk), with Unity or Bakery. Day-Night Lit blends them as the sun moves, with cloud shadows moving over the daylight.
- **Window Light**: sun patches through windows that move through the day in fully baked rooms, with pane bars, rain streaks and dust.
- **Foliage**: wind sway and gusts, bends away from players (RBI Foliage Push), snow, wet, light through leaves, cloud shadows.
- **Lens Rain**, **Ticker** (LED Text, live {time} {weather} {date} {players}, keeper headlines) and **Toasts** (joins, leaves, weather, your own).
- Weather now shares _Udon_RBIClouds, and takes its sun and fog base from Daylight.

## 1.0.0 (2026-12-14)

First release: RBI Weather (8 weathers, synced or daily schedule), precipitation rings, Wet Surface shader, indoor zones, generated sounds.
