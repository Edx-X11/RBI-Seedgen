# E_DX Studio

Looks and tools for VRChat worlds, built on [[E_DX Udon Core|Udon-Core]]. Everything is under **EDX Assets → Studio**. Install it from VCC with the listing `https://seeds.etworks.xyz/vpm.json`, or download [EDX-Studio.unitypackage](https://seeds.etworks.xyz/vrchat/EDX-Studio.unitypackage).

**Make Sample Materials** makes one material for each shader to start from.

## Shaders

All four work in the built-in render pipeline that VRChat uses, need no grab pass, and are kept light for Quest.

| Shader | What it does |
| --- | --- |
| `E_DX/Studio/Toon` | Cel shading with 1 to 4 soft light bands, a shade colour instead of black, a rim light, an optional matcap and an outline. Takes the main light, light probes and point lights, and casts and receives shadows. |
| `E_DX/Studio/Glass` | Reflections and what's behind both come from the reflection probe, so bake one nearby. It has Fresnel edges, a tint, bend (index of refraction), frost, an edge glow and an optional normal map for patterned glass. |
| `E_DX/Studio/Water` | Waves move the surface (use a subdivided plane), with ripples from noise, sky reflection from the probe, a sun glint and foam on the wave tops. Ripples follow world position, so planes join without seams. |
| `E_DX/Studio/Vape` | Soft vapour and smoke for particle systems or planes. Perlin-style noise in octaves is curled by more noise (domain warp) and rises over time. It's lit by the scene, uses each particle's colour, and fades where it meets walls when soft particles are on. |

For Quest, lower **Detail** to 2 on Water and Vape, and turn the outline width to 0 on Toon if you need every bit of speed.

## EDX Matcap Gen

Makes matcap textures (a lit sphere) from a lit colour, a shade colour, a highlight, a rim and a light direction, with smooth or toon bands. Presets: E_DX Rose, Rose Dawn, Chrome, Clay, Toon and Neon. It saves a PNG set up as a clamped texture. Use it in EDX Toon's Matcap slot or any matcap shader.

## EDX Normal Map Maker

Turns any texture into a normal map. Its brightness is read as height (tick **Dark is high** for things like grout lines), smoothed if you like, and the slopes become an OpenGL-style normal map, which is what Unity expects. **Tiling texture** keeps tiling textures seamless. It saves `<name>_normal.png` next to the source, already set to Normal map. The source doesn't need Read/Write. You can also right-click a texture → **EDX Assets → Make Normal Map**.

## EDX Color Setter

A paint tool in the spirit of the classic building-game paint tool. Pick a colour or a texture swatch on the palette board, then click any paintable object, or grab the paint brush, aim and pull the trigger. Everyone in the instance sees the same colours, late joiners included.

1. **EDX Assets → Studio → Create Color Setter** places the palette board and the brush.
2. Select the objects to paint and use **Make Selected Paintable**. Each gets an EDX Paint Target and a collider if it has none.
3. Optional: drag materials into the setter's **Material Swatches** to paint with textures.

Colours go on through a MaterialPropertyBlock on the setter's **Color Property** (`_Color` for Standard, EDX Toon and most shaders), so no materials are copied or changed. The board has 16 colours (E_DX Rose first), a custom colour from hue, saturation and value, **Undo** and **Reset all**. Tick **Only Instance Owner** to let just the instance owner paint.

To keep the paint between visits, add **RBIPersistentPaint** and a [[Data Broker|Persistence]]. With CommonRBI installed, the setter's **Access Control** decides who may paint.

For your own scripts (`using RBI.Studio;`): `setter._PaintTarget(index)`, `setter.colors[index]` (alpha 0 means not painted), and the `_OnPainted` event.

## Testing

The normal-map and blur maths is checked against numpy, the matcap and toon steps against their rules, and the colour conversion against Python's `colorsys`. The shaders themselves need Unity to compile, so they're checked when you import them.
