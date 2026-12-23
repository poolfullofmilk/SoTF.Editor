# SoTF Editor

A savegame editor for Sons of the Forest: a WPF window hosting a `BlazorWebView` with MudBlazor, on .NET 10, in nine languages. It reads a savegame folder, lets people edit it page by page and writes back only what changed, after a verified copy of the whole savegame.

## Never

- **Never edit a real savegame.** Copy it with its parent folders into the scratchpad and point Savegames, Change Folder at the copy.
- **Never weaken the backup, staging or change checks.** A player's savegame matters more than any feature (`.claude/rules/saving.md`).
- **A save without edits writes nothing.** A rewrite on a no-op save is a bug.
- **Never commit a save file that names real players.** `MultiplayerPlayerRolesSaveData.json` holds friends' Steam ids and names.
- **No comments, in any file** (the owner). A reason that must survive goes into the area's file below, in one line.

## Layout

| Project | Holds |
|---|---|
| `SoTF.Editor.Data` | Savegame and game data models, view models, enums, helpers, the `resx` texts and the embedded game data |
| `SoTF.Editor.Services` | `Savegames`, `Pages` (one view model per page), `Actors`, `Map`, `Tools`, `Settings`, `Integration` (updates) |
| `SoTF.Editor.Desktop` | Startup, `MainWindow`, `Components`, `Theming`, `Interop`, `wwwroot` |
| `Tests` | `SaveRoundTrip.cs`, the sample save it edits and a larger save for trying by hand |

## Where The Rules Are

This file holds for every change. Each file in `.claude/rules/` loads when a file of its area is read. Read it whole before you change the area (`cat` it when it did not load), and correct it in the same change when it stops being true. It holds only what the code cannot say.

| File | Area |
|---|---|
| `saving.md` | Loading, saving, backups, restore, tools, actors, the game's own data |
| `pages.md` | Navigation, change dots, each page |
| `map.md` | The map, teleports, positions |
| `look.md` | Layout, controls, colours, WebView2 and MudBlazor traps |
| `text.md` | Texts and the languages |
| `updates.md` | The update check, the download and replacing the exe |
| `Docs/Release.md` | Releasing and the screenshots. Loads by hand |
| `Docs/Verify.md` | The test, the sandbox, checking in the app and the game. Loads by hand |

The long guide of before and the comments that gave reasons are at `git show 440d36a:CLAUDE.md` and `:<file>`. Look there before you undo something that looks odd and stands in no file here.

## Every Change

- `Check.ps1` clean, then `dotnet run Tests/SaveRoundTrip.cs` once, on the final code. A new page or edit path gets a check there.
- Logs go to `Documents\SoTF.Editor\Logs`, beside the backups, exports and loadouts. Settings and the WebView2 profile are in `%AppData%\SoTF.Editor`.
- A Debug build uses `SoTF.Editor Debug` for all of these folders.
- The log holds events, not lists: no line per World Object State, unchanged storage or nameless joined save.
- No tray: the editor has no background work, so closing it exits.
- The static map points come from `lmachens/sons-of-the-forest-map` and much save handling from SOTFEdit by codengine, both MIT. Keep them in `THIRD-PARTY-NOTICES.txt` while either ships.
