# RBI Atmos

Weather for VRChat worlds. Add it from the VCC listing (`https://seeds.etworks.xyz/vpm/index.json`), then use **EDX Assets > Atmos**.

## The weathers

Clear, cloudy, drizzle, rain, storm, fog, snow and neon rain. Each one sets eight amounts from 0 to 1 (rain, snow, clouds, fog, wetness, lightning, wind, neon), and a change fades between them over 20 seconds (you can set the time).

## Two ways to choose

| Mode | What happens |
|---|---|
| 0, chosen | Someone presses a button on the panel and everyone sees that weather, late joiners too. |
| 1, daily | The weather follows the day's schedule, one weather per hour, changing at most every two hours. Every instance works out the same schedule from Udon Core's daily seed, so nothing is synced. Snow only starts in December, January and February. Neon rain is never scheduled: a world picks it. |

## What it changes

- **Rain and snow** fall on three rings round the player's head, Minecraft style. Wind slants them; neon rain picks up city colours.
- **Lightning** flashes the sky and the sun, then thunder follows 0.4 to 3 seconds later.
- **Fog** thickens and takes the weather's colour. **The sun** dims under cloud (it must be Mixed or Realtime for that to show).
- **Sounds**: rain, wind and three thunder claps, made from scratch the first time you build it. There are no recordings and nothing to license.
- **Indoor zones** (*Make Selected Indoor Zones*): inside them the rain stops falling on you and the sounds are muffled.

## Wet Surface shader

`RBI/Atmos/Wet Surface` is a standard-lit material that darkens and turns glossy as things get wet. Puddles gather on flat ground, rain rings ripple in them, and snow settles on upward faces. Tick *Preview without RBI Weather* to see it in the editor.

## For your own shaders

RBI Weather sets these global values every frame, each from 0 to 1: `_Udon_RBIWetness`, `_Udon_RBIRain`, `_Udon_RBISnow`, `_Udon_RBIWind`, `_Udon_RBIFog` and `_Udon_RBIFlash`. Listeners get `_OnWeatherChanged` and `_OnLightning`.
