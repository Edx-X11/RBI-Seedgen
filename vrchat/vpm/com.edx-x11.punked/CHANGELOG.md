# Changelog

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
