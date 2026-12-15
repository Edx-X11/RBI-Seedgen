# RBI Blocks & Cel

Block worlds, and lighting that looks drawn. Use **EDX Assets > Blocks & Cel**. All the tiles and designs are original.

## Block World

**Block World...** builds a landscape from 16 × 16 chunks: rolling hills, sandy beaches, lakes, snow on the high ground, trees, and an optional little house that shows off brick, planks, glass windows, a lamp and a rose-and-haze roof. Change the seed for a new landscape. A seed always gives the same land.

- **Only visible faces are kept.** Nothing is drawn between two blocks, inside a glass wall or under a lake, so even big worlds stay light.
- **Corner shading** is baked into every block corner and smoothed across faces, so blocks sit in their corners instead of looking pasted on.
- **Glass joins up.** The frame is only drawn round the outside of a pane, so a wall of glass reads as one window.
- **Water** sits an eighth of a block low, like a real pond. It gets darker and less see-through the deeper it is, has pixel waves that move one pixel at a time, and reflects the sky at low angles.
- **Weather:** with RBI Atmos, snow settles on block tops, rain darkens them, and rain rings ripple on the water.
- **Lamps** glow, and they bake light when you bake lighting.
- Solid and glass chunks get colliders; water doesn't. Tick *Lightmap UVs* to bake light into the blocks.

**Paint Block Atlas** paints the 16-pixel tiles: grass, dirt, stone, sand, logs, leaves, planks, brick, glass, water, snow, cobble, lamp, and Rose and Haze blocks. Edit the PNG to restyle them; the meshes don't change.

For your own editor scripts: `RBIBlocksBuilder.BuildWorld(blocks, name, origin, lightmapUVs)` turns any `int[x, y, z]` grid of block ids into chunks.

## Cel shading

**Make Selected > Cel** or **Cel Outlined** switches your models to cel shading and keeps their textures. The originals stay untouched.

- **Light snaps into a few bands** with soft edges, from realtime lights and also from **baked lightmaps and light probes**, so a baked world looks drawn too.
- **Shadows keep their colour.** They're tinted Night plum by default instead of going grey.
- **A sharp highlight and a rim of light** on edges.
- **Outlines** stay about the same width on screen near and far. On hard-edged models like cubes, run **Smooth Normals for Outlines** for a clean, unbroken line.

## No-Repeat Surface

**Make Selected > No-Repeat Surface** hides texture tiling on big floors, fields, roads and walls. The surface is split into hexagons, and each one shows the texture shifted and turned at random. The edges blend, and a slow colour wash sits on top. It can also work in world space (top-down), so many pieces line up. It takes three samples per map, which is fine on Quest for the main floor, but don't use it on everything.

Every push to `main` tests the block rules, which faces show, tiles, corner shading, terrain, tree spacing, cel bands (against the shader's formula) and the hexagon maths: that the blend always sums to 1 and never seams.
