# Changelog

## 1.0.2 (2026-12-15)

- Fixed: Peeling Plaster failed to compile ("unexpected token 'line'": `line` is a word shaders keep for themselves), so it drew white. (This fix missed 1.0.1.)
- Retro Enamel asks for shader model 3.5: its lighting needs more per-pixel data than 3.0 allows, which can turn it white on some setups.

## 1.0.1 (2026-12-15)

- Fixed: Aged Surface needed more per-pixel data than Quest-level shaders allow, so Unity drew plain white instead (Painted Metal, Painted Wood, Rusty Steel). It now uses one UV with each texture's own tiling. Make Selected repairs materials that were made white.

## 1.0.0 (2026-12-15)

First release: Aged Surface, Peeling Plaster and Retro Enamel shaders with one Age slider; Age Controller (synced, remembered, optional time-lapse); edge wear baker; the Workshop build mode with grid snapping and saving through RBI Persistence.
