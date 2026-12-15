# Changelog

## 1.0.1 (2026-12-15)

- Fixed: Aged Surface needed more per-pixel data than Quest-level shaders allow, so Unity drew plain white instead (Painted Metal, Painted Wood, Rusty Steel). It now uses one UV with each texture's own tiling. Make Selected repairs materials that were made white.
- Fixed: Peeling Plaster failed to compile ("unexpected token 'line'": `line` is a reserved word in shader code), so it drew white.

## 1.0.0 (2026-12-15)

First release: Aged Surface, Peeling Plaster and Retro Enamel shaders with one Age slider; Age Controller (synced, remembered, optional time-lapse); edge wear baker; the Workshop build mode with grid snapping and saving through RBI Persistence.
