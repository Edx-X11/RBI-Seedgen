# Changelog

## 1.0.7 (2026-12-16)

- Fixed: the kit's turned meshes (the tip jar's glass, collar and label) were wound inside out, so their outsides were culled and the label didn't show. They face the right way now, and making a tip jar again corrects meshes saved by older versions.
- Pickup Reset Button: modelled now: a night-blue wall plate with a brass rim and a round rose push button. The box keeps its collider and script but isn't drawn.

## 1.0.6 (2026-12-16)

- Mirror: a walnut frame round the glass, a smoked backing so the wall doesn't show when it's off, and a brass ledge behind the buttons.
- Guestbook: hung like a noticeboard, in a walnut frame on a felt backing with a brass ledge.
- Welcome Guide: the card hangs in a walnut frame on a smoked backing; the orb sits on a small brass bracket.
- Supporters Board: the plain panel is now a framed board (night-blue panel, walnut frame).
- All of these share one small mesh builder with the doors: faces wound outwards, metre UVs and lightmap UVs.

## 1.0.5 (2026-12-15)

- Door Pair: the doors are modelled now, as in Harborlight Loft, instead of plain boxes: a walnut leaf with two raised panels and a generated grain, a painted frame and head, a brass handle and a brass plaque. One shared mesh with three materials, lightmap UVs included. The clickable area and the Arrive points are unchanged.

## 1.0.4 (2026-12-15)

- Welcome Guide: the open tab and the mirrors' current setting light up instead of greying out; headings are rose, and the "Don't show when I arrive" label is readable size.
- Mirrors no longer change when the mirror itself is clicked (easy to do by accident); turn on Click To Change to have it back.
- Guestbook: _ClearBook lets the instance owner wipe the book.

## 1.0.3 (2026-12-15)

- Fixed: the Mood Switch's ambient tint did nothing in scenes lit by their skybox. It now switches the scene to a plain ambient colour.

## 1.0.2 (2026-12-15)

- The tip jar looks like a jar: a turned glass body with a shoulder, neck and lip, a brass collar and a kraft-paper TIPS label. It uses E_DX Glass when E_DX Studio is installed, and see-through glass otherwise.
- Fixed: the coin heap grew from its middle and could poke out of the jar. It now rises from the jar's floor.

## 1.0.1 (2026-12-15)

- Fixed: RBISeat no longer fails to compile with "VRCStation is an ambiguous reference" on current VRChat SDKs.

## 1.0.0 (2026-12-14)

First release: 27 world pieces grown from Maddie's cozy world, with builders under EDX Assets > World Kit.
