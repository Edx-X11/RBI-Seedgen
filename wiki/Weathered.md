# RBI Weathered

Make a world look lived in, then left alone. Use **EDX Assets > Weathered**. Everything is drawn by the shaders, so there are no textures to paint, and they're light enough for Quest.

## One slider for age

Every Weathered material has an **Age** slider, from brand new to derelict. Each kind of wear starts at its own age:

1. Grime settles first.
2. Paint chips off the edges, then the faces.
3. The metal underneath rusts.
4. Rust runs down the paint in streaks.

**Create Age Controller** puts a panel in the world with Newer, Older and Reset buttons. It ages every material that has *Follow the world* ticked, all at once and the same for everyone. With an RBI Persistence broker in the scene, the world stays the age it was left at. Turn on **Time-lapse** and the world ages slowly on its own while the instance runs, worked out from server time so it matches for everyone.

## The materials

| Shader | Use it for |
|---|---|
| **Aged Surface** | Anything painted. Underneath is metal (which rusts) or wood (which doesn't). Also has sun fade, rust streaks and grime along the bottom. |
| **Peeling Plaster** | Old walls. Paint and plaster crack and peel away to show brick, either drawn by the shader or your own texture. The curled edges catch the light, and damp tide marks rise from the floor. It works in world space, so a wall made of many pieces lines up. |
| **Retro Enamel** | Fridges, cookers, lockers, signs, bikes. A deep gloss with a clear coat that keeps its shine at angles, small chips with rust rings, and a chalky fade on the top. |

**Make Selected** has ready presets: Painted Metal, Painted Wood, Rusty Steel, Peeling Plaster Wall, and Retro Enamel in mint, cream and cherry.

**Bake Edge Wear** works out where each selected mesh has outside edges and creases, then stores that in its vertex colours. Paint then chips where it really would, and grime collects in the corners.

Copies of an object wear differently depending on where they stand. Things that move, like pickups, keep their own pattern.

All three shaders follow RBI Atmos rain, getting darker and glossier when wet.

## Workshop

**Create Workshop** makes a build mode:
- a floor with a grid, a Build mode button and a Clear room button
- eight pieces on a shelf: crate, table, chair, shelf, fridge, cooker, locker and rug

**How players build:**
1. Turn on Build mode.
2. Pick a piece up. Use turns it a quarter.
3. Drop it on the floor. It snaps to the grid and never overlaps another piece.
4. Drop it anywhere else and it goes back to the shelf.

Everyone sees the same room. Each piece is a single number in the sync, so 40 pieces cost 160 bytes. With an RBI Persistence broker, the room is saved between visits. You can limit building to the broker's keepers.

To use your own furniture, swap the box shapes for your models and keep the root object, which holds the pickup and the footprint.

Every push to `main` tests the age curves, time-lapse, grid snapping, turning, the overlap check (against a cell-by-cell count) and save loading.
