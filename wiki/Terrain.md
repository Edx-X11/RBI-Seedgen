# RBI Terrain (Unity)

Real places in your world. **EDX Assets > Terrain > Import Real Place** turns a `.rbiterrain` package into a Unity
terrain: the real hills, the ground cover painted from the map, a water surface at the lochs' level, and every
building raised to its height.

## Getting a package

The packages come from the [RBI Terrain](https://github.com/Edx-X11/RBI-Terrain) command line (Java 21):

```
java -jar rbiterrain-0.1.0.jar places
java -jar rbiterrain-0.1.0.jar build --place alexandria
java -jar rbiterrain-0.1.0.jar build --bbox 56.00,-4.60,56.02,-4.56 --name "My bit of the loch"
```

Download the jar from [RBI Terrain's releases](https://github.com/Edx-X11/RBI-Terrain/releases/latest). The
Terrain menu has links to it and to [terrain.etworks.xyz](https://terrain.etworks.xyz/), where Loch Lomond is in 3D.

## The window

| Setting | What it does |
| --- | --- |
| Size | 1 is real size. Lower it for a model of the place (0.1 makes a 3 km town 300 m across). |
| Hill height | 1 is real. Raise it so a flat place still has some shape. |
| Height detail | The Unity heightmap: 513 to 4097. The smallest size that holds every cell is used, up to this. |
| Ground cover detail | The resolution the land cover is painted at. |
| Buildings | Every footprint extruded to its height (from the map's height or levels), standing on the lowest ground under it, with colliders. |
| Water surface | A plane at the middle height of the water cells: right for lochs, rough for rivers on a slope. |
| Credits sign | A sign at the south-west corner crediting OpenStreetMap. |

Each import makes its own folder under `Assets/EDX Assets/Terrain/Generated/`, holding the terrain data, its eight
terrain layers, the building meshes and a copy of the package's `CREDITS.txt`. Importing the same place again makes a
new folder; nothing earlier is overwritten.

## Ground cover

| Layer | Map classes |
| --- | --- |
| Grass | grass, parks, gardens, pitches, golf, cemeteries |
| Water | lochs, rivers, the sea |
| Woodland | woods and forest |
| Farmland | farmland, meadow |
| Town | residential, retail, commercial, industrial, quarries, building footprints |
| Sand and rock | beaches, shingle, bare rock, scree |
| Moor and wetland | heath, scrub, bog, marsh |
| Roads and paths | roads, rails, tracks, paths, cycleways |

The layers are plain colours with a little grain. Swap in your own textures on the terrain layers to restyle the
place without importing it again.

## Keeping it right

- Map data is © OpenStreetMap contributors, under the [ODbL](https://www.openstreetmap.org/copyright). Keep the credits
  sign, or credit them on your world's page.
- Real size gets big fast: Loch Lomond is 17 x 37 km. Far from the middle of a world, VRChat jitters, so keep what
  players walk on within about 4 km, or use Size to make a model.
- Big terrains and many buildings cost memory on Quest. Use a smaller area or lower detail for Android builds.
