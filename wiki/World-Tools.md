# RBI World Tools

Editor tools for building worlds. Nothing here is uploaded with your world. Use **EDX Assets > World Tools**.

| Tool | What it does |
|---|---|
| LOD - Generate for Selected | Keeps the original as LOD0 and adds simplified copies at about 50% and 20% of the triangles (vertex clustering, saved under `World Tools/LOD Meshes`). Then it culls the object below 1.5% of the screen. Originals are never edited. Meshes need Read/Write ticked. |
| LOD - Fix LOD Groups in Scene | Removes missing renderers, puts switch heights back in order and recalculates out-of-date bounds. It reports empty levels, renderers in two levels and very low cull heights. It's one Undo step. |
| LOD - Report Heavy Meshes | Lists meshes over 5,000 triangles that have no LOD Group, heaviest first. |
| Room Builder | A window for building a room to your sizes. Cut windows (with frames, glass and mullions) and doorways into any wall. Adds skirting boards and ceiling beams, paints a wood floor and wallpaper from scratch, and adds a reflection probe and light probes. Parts are named Floor / Ceiling / Wall_… in the room's own space. It grew from the cozy world's fixed 7×8 m room. |
| Light Probe Grid | Fills a room with probes at three heights, skips probes inside colliders, and adds rings round baked lights. First written for Maddie's cozy world. |
| Texture Canvas (`RBITextureCanvas`) | A procedural texture painter for your own editor scripts: noise, shapes, 5×7 lettering, height to normal map, and PNG saving with the right import settings. BaaBucks paints its labels with it. |
