---
paths:
  - "SoTF.Editor.Desktop/Components/Layout/**"
  - "SoTF.Editor.Desktop/Components/Pages/**"
  - "SoTF.Editor.Desktop/Components/Shared/**"
  - "SoTF.Editor.Services/Pages/**"
  - "SoTF.Editor.Services/Savegames/MainViewModel.cs"
---

# Pages

What a page writes: `saving.md`. The map: `map.md`.

## Navigation

- The Save dialog lists pages in the menu's order.
- A disabled control gets no tooltip, so a joined save says in a caption why world pages are off.
- The app bar shows no savegame name and no close button (the owner): the open savegame is the card with the Open chip, and opening another replaces it.
- Tools wear a chip only for exceptions: Saves at Once, and Host Save Only on a joined save.
- A found update keeps a red dot on Help until restart.
- The game watch skips a tick while a dialog, menu, select or focused text field is in use (`sotfShell.isInUse`), so half typed text is never lost.
- An answer to a question counts only for the savegame it was asked about, since another can be open by then.
- Every big action asks first with one sentence (`ConfirmAsync`). Closing with unsaved edits asks, Windows shutdown never waits.
- Busy work runs through `RunBusyAsync`, which yields once so the overlay paints first. A failed open, reload or restore offers Open Backup Folder, since the closed save disables Backups.
- No failure text shows its exception, an English log sentence: it points to the log.

## Change Dots

- A small amber dot marks every value that differs from what was loaded. Saving clears them.
- A dot is only a mark, never a button (the owner). Revert Page takes a page back.
- A dot sits on the changed field, never on a picture or title. A card with one setting wears it in its top right corner, so it never floats beside a label.
- `EditorPageBase` calls `NotifyChanged` after its own UI events, so only events re-render the layout, never scrolling. Every editing component inherits it. Map and Progress do not edit.
- Followers and NPCs reload after every actor change, so they remember loaded values only when the savegame object changes.
- Named values compare as text (`LoadedValues`), so only settable values count: computed labels follow the language.
- Decimal fields show two decimals, so typing back the shown value of `39,3456` is a real change and keeps its dot.
- The season bar computes from the loaded offset, never the edited one, or picks round the year add whole years. The loaded day restores the loaded offset exactly.

## Savegames

- Two columns (the owner): the folder panel and the groups. Card buttons always show, the Backups one without a count (the owner).
- A card's Restore Backup opens a fresh copy first.
- The list watches `SaveData.*` only while the game runs and three ticks after, and lists again once a change holds.
- One unreadable folder never empties the list. A dropped folder opens only when it holds `SaveData.*`, anything else says so.
- A drop does nothing while a dialog is open, since a tool's dialog holds the savegame it opened on.
- Every folder, file and link the app opens goes through `Interop/Explorer`, which logs a failed launch.

## Player And Inventory

- Max Health is derived, so it is read only. Fill All Bars fills strength first, then health.
- Fullness Buff and Hydration Buff have no bar: they go up to 65535, the game's own range is unknown, and a pixel was 200 units.
- Armour shows no slots, the game places pieces itself. The 10 are the segments beside the health bar.
- Worn pieces keep their order, new ones join the bottom, so the list never jumps.
- No New Piece row or header button: the owner disliked both. Add Piece sits in the worn list's title row.
- Inventory is one virtualized list of every item. Rendering all rows took 230 to 520 ms.
- No Add All From Category, the owner removed it.
- Teleport and spawning edit the save, so they work with the game closed.

## Followers, Storage, Structures, NPCs

- Spawn adds one follower copy. No Move to Kelvin or Virginia on this page.
- A cave blocks new followers: Move to Player, Spawn and Bring to Player stay clickable and say why, so no grey button leaves people guessing.
- A new follower arrives at the player, or while the player is underground beside a living follower on the surface.
- Structures carry no area, so one built in a cave reads as Surface.
- NPCs keep the pick by name, so an actor change keeps the table in view. It is virtualized with `OverscanCount` 30: the default re-rendered on almost every wheel tick.

## Game And Progress

- Game tabs carry names beside their icons: icon only tabs left people guessing.
- Game setup has no section bar and no setting search (the owner removed both). Nothing marks a value off the game's default: a blue edge read like a picked card.
- A preset card's Load Preset writes every setting of that mode and turns the mode Custom. A preset mode hides the groups.
- The game knows only Normal and Hard for stat regeneration.
- Every setting is a raised card with button rows instead of a `MudSelect`.
- The Game State columns are never a `MudGrid`, which kept each line at its content height and outgrew the window.
- Progress is read only. A joined save reads kills and trees as `-`. A card without a map spot shows a disabled button, so heights match.
