---
paths:
  - "SoTF.Editor.Desktop/Components/Pages/Map.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Common/MapPoints.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Common/PoiDetails.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/Teleport*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/SpawnActorsDialog*"
  - "SoTF.Editor.Desktop/wwwroot/JS/AppShell.js"
  - "SoTF.Editor.Services/Map/**"
  - "SoTF.Editor.Data/Models/Map/**"
  - "SoTF.Editor.Data/Models/Position.cs"
  - "SoTF.Editor.Data/Models/AreaMaskManager.cs"
  - "SoTF.Editor.Data/Helpers/PositionText.cs"
  - "SoTF.Editor.Data/Helpers/CoordinateConverter.cs"
---

# The Map And Teleports

## Where A Player Lands

- A map teleport or spawn lands on the point's exact X and Z in the point's own area (`Landing`), lifted by `LandingLift`.
- No offset fields and no Area select on the map (the owner): a friend picked Cave D for a spot over it and fell under the map, the height being a mountain's 251 m away.
- A height without its area, or an area without its height, drops the player out of a cave.
- Teleport to Coordinates is the only place that takes a typed position and area. It lands on the exact numbers without a lift, since someone stood there.
- `PositionText` is `x y z`, plus the area mask as a fourth number underground. It parses what Copy Coordinates writes, decimal commas too.
- The map knows no heights. A clicked spot is always Surface and borrows the nearest known surface height (a heightmap would be exact).
- A height from over `FarMetres` away warns, and the action stays clickable. A joined save knows few surface points, so most of its clicks are far.
- Cave F and Cave G share graph mask 4096: moving the player to such an actor asks Which Cave, nothing picked.
- Cave H and the Raft share graph mask 1 with the Surface and read as Surface.
- An area the game data lacks says so and blocks Teleport, Spawn and Bring to Player, since its other mask is unknown.
- A map teleport of Kelvin or Virginia moves every copy, a step apart.
- A joined save disables every point action but Teleport Player Here.
- Teleport and Bring to Player grey out within `NearbyMetres` with Already There. The player's point offers Teleport to Coordinates instead.

## Points And Clicks

- With no saved choice the map shows places, own things, player, followers and ziplines, no items, vehicles, loot, water or structures.
- A first choice starts from those defaults, or a group the open savegame lacks is saved as hidden.
- A group checkbox checks or clears from what its groups show: MudBlazor's cycle went from clear to mixed and selected nothing.
- The title sits on the page, everything else in one panel, and only the group list scrolls (the owner).
- Stacked icons open N Points Here, not a stack zoom (the owner). The list stops at 40 rows: 432 points sent 711 KB.
- Points within 24 px fold into one count bubble (the owner). The player and anchors never fold, nothing folds at the deepest zoom.
- A zipline pick waits for the next click. A click within 2 m of the fixed end keeps waiting, so no zipline has both ends on one spot.
- The structure of a zipline sits at the middle of its line and is matched to it by position.
- SVG lines need invariant numbers: with the decimal comma none drew.
- Escape closes the panel or pick only when no dialog, menu or text field has the key.
- Every black map edge is 40% (the owner).

## Drawing

- Points are plain `<img>` drawn by JS (`sotfMap`), not Blazor. `MapPoints` renders only when `PointsVersion` moves.
- JS creates elements only for loose points and bubbles near the view: about 350 marks instead of 3,500, at 14 to 20 µs of style per icon per change.
- Points stay between visits while nothing they show changed. The static JSON parses once.
- `Map.Dispose` never calls JS: awaiting it while the window closes can hang the shutdown.
- No drop shadow on points: a filter on every icon halved the pan frame rate.
- Marks read `--map-zoom` in their transform and are never restyled by a pan. `--map-zoom` is set only on change.
- Marks land on whole device pixels (`apply` rounds the pan, CSS rounds with `--dpr`), checked at 125% and 150%. A hovered or picked icon is off the grid.
- Hover grows a point through a typed `@property` `--poi-scale` in `transform`: the `scale` property grew toward the bottom right.
- The inherited `cursor` of `dragging` restyled every icon on press and release.
- JS blocks native image drag and ends a drag on `pointercancel`.
- The map image is decoded on open, or the first zoom stalled 100 ms.
- Every map source is 4096 px, so `dark.webp` cannot get sharper. Creature icons are the game's 32 px cutouts, no larger exist.
- Icons are rounded tiles with a white glyph at 48 of 64, so Material strokes stay on the pixel grid.
- Only the player's icon rotates, with where they looked.
