# RBI Atmos

Weather for VRChat worlds. Add it from the VCC listing (`https://seeds.etworks.xyz/vpm.json`), then use **EDX Assets > Atmos**.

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

RBI Weather sets these global values every frame, each from 0 to 1: `_Udon_RBIWetness`, `_Udon_RBIRain`, `_Udon_RBISnow`, `_Udon_RBIWind`, `_Udon_RBIFog`, `_Udon_RBIFlash` and `_Udon_RBIClouds`. Listeners get `_OnWeatherChanged` and `_OnLightning`.

RBI Daylight adds:
- `_Udon_RBISunDir`: xyz points towards the sun, and w is its elevation in degrees.
- `_Udon_RBISunColour`
- `_Udon_RBISunlight`: 0 to 1, after cloud.
- `_Udon_RBIDaylight`: 0 at night, 1 in full day.
- `_Udon_RBIGolden`: the sunrise and sunset glow.

`RBIAtmosSky.cginc` gives your shaders the same cloud layer, and `rbis_cloudShadow()` gives them its moving shadows.

# Day and night (1.1)

## Daylight

Use **Create Daylight, Sky and Looks**. The sun and moon follow the real sky for your latitude. Glasgow (55.9°) is the default, so winter days there are short and the sun stays low. Pick how time runs:

| Mode | Time |
|---|---|
| Day cycle | A day every 48 minutes (you choose the length). Runs on server time, so everyone sees the same sky. |
| Real time | Each player's own clock. |
| Real time, shared | VRChat's network clock in one time zone you set, with UK/EU or US summer time worked out automatically. Everyone sees the same real sky, and clocks in the world can read the same hour (`_Hour()`). |
| Fixed | One hour that never moves. 9 pm makes a good rainy night. |

The light changes colour through the day: warm and low at sunrise and sunset, white at noon, a plum-dark ambient at night (E_DX Rose's Night). With RBI Weather in the scene, cloud still dims the sun and fog still builds on top.

## Looks

A panel of eight moods, synced and faded for everyone: Natural, Rainy night, Golden hour, Overcast, Neon noir, Fog bank, Cosy lamp and Moonlit. Each tints the ambient light, fog and sun on top of the time of day.

## RBI Sky

The sky shifts through day blue, golden hour and a plum night with stars and a moon. Its cloud layer drifts with the wind, thickens with the weather's clouds, glows at sunset, picks up the city's light at night, and flashes with lightning. It also works without Daylight, from its own sliders.

## Day & Night Bakes (works with Bakery)

Baked light looks best but usually can't change. This lets it change:

1. List your day lights and your night lights (lamps, neon, screens) in **Day & Night Bakes...**.
2. Switch to Night, bake (with Unity's lightmapper or Bakery), then click **Save as Night**. Do the same for Dusk if you want one.
3. Switch to Day and bake last.
4. Click **Make Day-Night Materials**.

`RBI/Atmos/Day-Night Lit` then blends the bakes as the sun moves: day fades to dusk, and dusk fades to night. Cloud shadows drift over the sunlit part of the day bake. Glow maps can light up only at night, for windows and lamps. Don't move static objects between bakes. The tool warns you if anything no longer lines up.

Lit avatars and other moving objects use light probes, which come from the last bake. Bake day last if the world is mostly day, or night last if it's mostly night.

## Window Light

In **Window Light...**, pick a window and the surfaces its light falls on. Patches of sun then move across the floor and walls through the day: long and golden in the evening, gone at night, dimmed by cloud, with the bars between panes, rain streaks running down while it rains, and dust in the light. It works in fully baked rooms with no realtime light or shadow.

## Foliage

**Make Selected Foliage** gives plants:
- sway and gusts with the wind
- bending away from you and the three nearest players
- snow on the tops and a darker look in rain
- sunlight glowing through the leaves
- the moving cloud shadows

## Lens rain, ticker and toasts

- **Lens Rain** puts raindrops on "the camera" while you're out in the rain. There are more when you look up, they slide down, and they dry off indoors. It's off in VR by default.
- **Ticker** is a scrolling LED sign:
  - `{time}`, `{weather}`, `{date}` and `{players}` fill in live
  - keepers can post a headline for everyone, which the broker remembers
  - the dot-matrix LEDs stay still while the text runs across them
- **Toasts** pop up near the bottom of your view when someone joins or leaves, when the weather turns, or when your own scripts call `_Show("text")`.

Every push to `main` tests the sun against known positions (Glasgow's midsummer and midwinter noon, equinox sunrise and sunset), the summer time rules against the real 2026 clock-change dates, and the window light, looks, ticker and toast queue.
