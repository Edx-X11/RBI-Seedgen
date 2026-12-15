# Changelog

## 1.0.2 (2026-12-15)

- Fixed: Neon Sign and the holo ad pillars used % on long numbers, which Udon doesn't have, so U# wouldn't compile ("Method is not exposed to Udon: 'ms % 1200'").

## 1.0.1 (2026-12-15)

- Fixed: RBICityWindows no longer fails to compile with "The name 'VRCShader' does not exist" (missing `using VRC.SDKBase;`).

## 1.0.0 (2026-12-14)

First release: Lit Windows (interior mapping), Holo Pillar, Neon, Wet Street and Haze shaders; holo ad player, neon signs, city clock; builders under EDX Assets > Punked.
