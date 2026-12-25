# Verify

## The Round Trip

- `dotnet run Tests/SaveRoundTrip.cs` edits a temporary copy of `Tests\Sample` through every page and tool, then checks saves, reverts, backups, restores, the map and every language.
- It runs in its own sandbox, refuses when any folder it would write lies outside, and checks that the owner's folders and the game's saves stayed untouched.
- Its failure checks accept only I/O, data and JSON errors, so a crash never passes as a refusal.
- `Tests\Test` is a copy of the owner's real singleplayer save with a made up Steam id and no guest roles. Point the editor at a copy of it, never at the folder itself. The round trip only reads it, to prove on a second save that the rows without ids fit their structures.

## After A Change Near Saving

- Hash every file under the real `Saves` first and keep a verified copy, compare afterwards. Only the game may change them.
- Also round trip copies of the real savegames with a file-based app in the scratchpad: a no-op save leaves every file byte identical, an edit changes only what it should (compare the decoded nested JSON), and restoring the oldest backup brings every file back.
- After a refactor compare old and new: `git archive HEAD` into the scratchpad, run one harness (registered from `EditorServices.Singletons`) against both on the same copies, and diff page state, map points per filter and every decoded file, seeds and GUIDs normalized. Restore the settings file and remove only the backups it made.

## In The App

- Set `SOTF_EDITOR_ROOT` to a scratch folder and write a `settings.json` there first. Confirm the Savegames page shows that folder before you click anything.
- The sandbox moves settings, backups, exports, logs and the default saves folder under it, ignores a saves folder outside it, installs no update, deletes copies for good and has its own instance handle. It is a path convention, not an enforced sandbox.
- With `--remote-debugging-port=9333`, `http://127.0.0.1:9333/json` lists the page. Menu items are links (`a[href="Tools"]`) once a save is open, icon buttons carry an `aria-label`.
- `Emulation.setDeviceMetricsOverride` lasts only while its WebSocket is open, so size, act and shoot in one session.
- A `MudSelect` opens only on real `Input.dispatchMouseEvent` presses, a text field needs `Input.insertText` after focus. Close a dialog with its X first, its scrim takes every click.
- Check two languages and set the language back.
- Change dots: per page change every input, check its dot and the menu dot appear, put it back, check both go. Type numbers with `Input.insertText` and Tab, a value set from script skips the clamp.
- Text fit: sweep pages and tabs in every language at 1600 x 845 and 1280 x 680 for cut titles and wrapped buttons. Tabs look wrapped because they are tall, and World Object State names truncate on purpose.

## In The Game

- Put an edited copy in `Saves\<steam id>\SinglePlayer\<new ten digit id>` below 2147483647. Writes to `LocalLow` from a session land in the real folder.
- Single Player, Continue lists it, even when it came from a multiplayer save. Load, check, quit without saving. The game runs borderless on the primary screen.
- Delete the test folder while the game still runs, then exit: Steam Cloud uploads a new folder at exit and downloads it again when deleted with the game closed.
