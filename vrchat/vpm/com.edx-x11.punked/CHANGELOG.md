# Changelog

## 1.0.7 (2026-12-16)

- Holo Ad Pillar: the projector is turned now, as in Harborlight Loft: a stepped dark-metal plinth with a glowing cyan emitter ring. The old cylinder keeps its collider but isn't drawn.
- Neon Sign: with a backboard, the board gets a brushed aluminium frame and four stand-offs to the wall, like a real shop sign.

## 1.0.6 (2026-12-16)

- Street Lamp: modelled now, as in Harborlight Loft, instead of a cylinder and a box: a cast plinth, a tapering pole, a curved arm and a lantern with a glowing glass underneath, in one mesh with lightmap UVs and a pole collider. The light and the haze cone hang from the lantern.

## 1.0.5 (2026-12-15)

- Neon keeps its colour without bloom: bright pink no longer clips to white. Default brightness 2.2 and a softer core; a "Keep the colour without bloom" switch on the material (turn it off if your world has bloom).
- Neon Sign window: glow strength, tube thickness, backboard on/off and colour, who can switch it (everyone, just whoever clicks, or keepers: the instance owner, or the master when they're away, never matched by name), a list of letters it can't draw, and "Put it on the wall I'm looking at". Wider labels.
- Neon signs default to switching just for whoever clicks. Their glow light is realtime, so no baked glow stays on the wall when the sign's off.
- Lit Windows always show lit rooms, City Clock or not; with a City Clock every Lit Windows building follows it, including ones added later.

## 1.0.4 (2026-12-15)

- Wet Street asks for shader model 3.5: its lighting needs more per-pixel data than 3.0 allows, which can turn it white on some setups.

## 1.0.3 (2026-12-15)

- Holo pillars: the far side of the pillar, seen through it, is now faint (new Far Side setting), so its mirrored ad no longer doubles up the text.
- Fixed: the street lamp's haze was brightest at the ground and faded out towards the lamp; it now glows from the lamp down.

## 1.0.2 (2026-12-15)

- Fixed: Neon Sign and the holo ad pillars used % on long numbers, which Udon doesn't have, so U# wouldn't compile ("Method is not exposed to Udon: 'ms % 1200'").

## 1.0.1 (2026-12-15)

- Fixed: RBICityWindows no longer fails to compile with "The name 'VRCShader' does not exist" (missing `using VRC.SDKBase;`).

## 1.0.0 (2026-12-14)

First release: Lit Windows (interior mapping), Holo Pillar, Neon, Wet Street and Haze shaders; holo ad player, neon signs, city clock; builders under EDX Assets > Punked.
