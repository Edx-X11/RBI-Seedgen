# RBI Punked

A rainy neon city for your world. Use **EDX Assets > Punked**. Every design is original: no logos or brands from games or films.

## Windows with rooms behind them

`RBI/Punked/Lit Windows` draws a grid of windows on a flat building face, with a whole room in perspective through each one: back wall, side walls, floor and ceiling. It's the trick big games use, called interior mapping, and it adds no extra geometry. As you walk past, you see into the rooms at the right angle.

- **Every room is different**: wall colour, a warm lamp, the cold flicker of a TV or a neon glow, posters, someone standing at the window or a sofa, and blinds or curtains part-way down.
- **Lights follow the night**: *Create City Clock* turns windows on through the evening and off through the small hours, by each player's own clock. It can also hold a fixed hour, for a world that's always 2 am.
- **Glass**: it reflects the scene's reflection probe, and rain runs down it while RBI Atmos says it's raining.
- **Setting up:** *Make Selected Buildings Lit* sizes the grid to each building, about one window every 3.2 m.

## Holographic ad pillars

`RBI/Punked/Holo Pillar` is a column of light showing ads that cycle, with:
- scanlines and colour fringing
- flicker and the odd glitch tear
- a wipe when the ad changes

**RBI Holo Ad Player** picks the ad from the server time, so everyone sees the same one with nothing synced. It can also stagger several pillars so they change in turn. The four sample ads (Baa-Cola, RBIndustries, Daily Baa, Neon Noodles) are painted from scratch. Swap in your own atlas, with frames side by side.

## Neon signs

*Create Neon Sign...* takes any words and bends tubes along 5×7 letters, with round joints. `RBI/Punked/Neon` gives them:
- a white-hot core and HDR glow for bloom
- mains hum
- optionally a broken tube that stutters

**RBI Neon Sign** switches the sign for everyone. Tubes stutter on like real neon warming up, or spell out letter by letter. Late joiners just see it on.

## Wet street and haze

| Shader | What it does |
|---|---|
| `RBI/Punked/Wet Street` | Asphalt darkens and turns glossy as it gets wet. Puddles stretch the neon into long wet-road streaks, and rain rings ripple in them. It follows RBI Atmos, or its own sliders. |
| `RBI/Punked/Haze` | The glow in the air under a street lamp or through a window, with drifting dust and rain falling through the beam. It fades as you get close, so it never fills your view. *Create Street Lamp with Haze* builds one. |

All five shaders are one pass with no grab pass, so they're Quest friendly. Every push to `main` tests the timing rules: ad changes, the lights-by-the-hour curve and the neon warm-up.
