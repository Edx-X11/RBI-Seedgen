# Changelog

## 1.1.5 (2026-12-15)

- Fixed: letters missing from world UI ("Welcoma n", "Fumiture"). Boards drew text at 10x, which overflowed Unity's font texture; they now draw at 2x, still sharp in VR. **EDX Assets > Fix Missing Letters in World UI** (or the RBI Hub's check) fixes boards you've already made.
- Fixed: panels shrank and shifted away from their text when seen at a slant (titles and Close hung outside). Panels now fill their space exactly from any angle; the glow sits inside the edge.
- RBI Hub: new scene checks: an extra EventSystem, the reference camera, world text, Manual-sync scripts beside Object Sync, negative-scale colliders, Unity baking alongside Bakery, store IDs to fill in before upload, keepers chosen by name, and links that need Allow Untrusted URLs.

## 1.1.4 (2026-12-15)

- The RBI Hub lists RBI Terrain (real places from open map data).

## 1.1.3 (2026-12-15)

- New: RBI Typing Hold. Every text box E_DX builders make holds you still while you type (on desktop, WASD both types and walks), and lets go on Enter, on clicking away, when the box is switched off, or after two minutes.

## 1.1.2 (2026-12-15)

- Fixed: EDXRandom.Range, EDXDaily.Number and EDXHash used % or ~ on long and uint numbers, which Udon doesn't have. Same results, now Udon-safe.

## 1.1.1 (2026-12-15)

- Fixed: RBI Persistence's base item no longer has its own Start, which made UdonSharp stop with "U# does not yet support hiding base methods" on items that have one (the Ticker, Age Controller and Workshop). Every saved item now joins the broker from its own Start.

## 1.1.0 (2026-12-15)

- **RBI Hub** (EDX Assets > RBI Hub, or Tools > RBI Hub): one window for every E_DX package. A Start checklist (world descriptor, saving, weather, daylight, light probes, a box-projected reflection probe, lightmap compression, baked lighting, realtime shadows) with a button to fix each; every package's tools as labelled buttons; and every RBI piece in the scene with its settings right there. Opens itself the first time a package is imported.

## 1.0.0 (2026-12-14)

First release: EDXHash (SHA-256), EDXDaily (shared daily seeds), EDXRandom (SplitMix64), EDXEvents, the E_DX/Rose UI shader, the EDXUIKit editor kit and the EDXDailyLayout example.
