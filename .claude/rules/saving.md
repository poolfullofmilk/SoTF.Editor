---
paths:
  - "SoTF.Editor.Services/Savegames/**"
  - "SoTF.Editor.Services/Actors/**"
  - "SoTF.Editor.Services/Tools/**"
  - "SoTF.Editor.Services/Pages/**"
  - "SoTF.Editor.Services/Settings/UserSettings.cs"
  - "SoTF.Editor.Data/Models/SaveData/**"
  - "SoTF.Editor.Data/Models/Storage/**"
  - "SoTF.Editor.Data/Models/*.cs"
  - "SoTF.Editor.Data/Helpers/SaveJson.cs"
  - "SoTF.Editor.Data/Helpers/SeasonCalendar.cs"
  - "SoTF.Editor.Data/Helpers/Constants.cs"
  - "SoTF.Editor.Data/ViewModels/EditActorViewModel.cs"
  - "SoTF.Editor.Data/ViewModels/CannibalMood.cs"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/CannibalAngerDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/ChangeStructureTypeDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/CopyPlayerDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/EditActorDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/GuestRolesDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/ItemPlaterDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/RestoreBackupDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/SaveChangesDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/SpawnActorsDialog.razor*"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/UnlocksDialog.razor*"
  - "SoTF.Editor.Data/Enums/GuestRole.cs"
---

# Savegames

## Kinds Of Save

- Real saves are in `LocalLow\Endnight\SonsOfTheForest\Saves\<steam id>\<mode>\<save id>`. The game's own `<save id>_backup_*.zip` beside them are ignored.
- `Multiplayer` is a game the player hosted. `MultiplayerClient` is a game they joined: only their own player, so world pages show a hint and world tools are off.
- A joined save has no `.name` file, thumbnail or host details, so its card is titled like `Hard 15 Days`.
- Neither side's save holds the other player's position. A host cannot move a friend. The friend teleports themselves on their joined save and the game loads them there.

## Writing

- `MainViewModel.SaveChanges` merges every page in a fixed order into a draft (`SavegameStore.Draft`), so a failed backup or write leaves the loaded store as it was: Revert Page still works and Save retries.
- A draft without a real difference makes no backup and writes nothing. Otherwise: check the files, back up, write.
- `SaveChanges` never reloads, the caller does it afterwards: a failed reload once read as a failed save.
- A list an edit needs and the save lacks is made. A missing document fails the save, or the edit is dropped without a word.
- Each document is written only where it was read, loose file or `SaveData.zip`. A loose file gone since loading, or one that appeared beside an archive entry, fails the save.
- `FileTransaction.Commit` stages every file under a name only that commit owns, then swaps with `File.Replace`, keeping the old file aside until the end. A vanished target fails, a new file never lands on one that appeared.
- A failure moves placed files back, newest first, trying every step. A failed undo keeps the `.replaced` files and names them in the error.
- Ceiling: not crash safe across files. A process killed mid commit can leave a mixed save. Nothing detects it, the backup just before restores it, and leftovers are never deleted by themselves.
- Settings and the player profile are one file each and use `FileTransaction.ReplaceSingle`, one rename, so their name never points at nothing.
- Settings that could not be read are copied to `settings.json.unreadable` before the first save over them.
- The game writes compact UTF-8 without a BOM (`SaveJson`).
- `SaveJson` keeps dates as text, or an edit in `GameState` rewrites `SaveTime` with this PC's offset.

## Changes

- `SaveDataWrapper` keeps each nested document as loaded text and counts a marked one only when it differs (`JToken.DeepEquals`). Parsing all at load cost 90 to 150 ms per open.
- `SerializeAllModified` skips a key without a parsed node on purpose: that token was edited in place and is already in its parent.
- Asking `HasUnsavedChanges` never merges, or a declined discard saves the edits.
- Save asks before overwriting outside changes: name, size and write time of every file, since a file rewritten in place leaves the folder time alone. A rewrite keeping size and time goes unnoticed.
- That yes holds only for the files as asked: the stamps are compared again right before writing.
- A card opens a fresh `Savegame`, or the old stamp warns for nothing.
- Save, Copy Player, Restore Backup, Item Plater and Unlocks warn while `SonsOfTheForest.exe` runs: the game writes over the editor's save unless it sits in its main menu.
- A savegame that fails to load closes itself, so no page stays half loaded. A damaged save can still be restored from its card.
- Only the shapes the game writes are read. Anything else marks a save damaged, which still lists.

## Backups

- Backups lie outside the game folder, so Steam Cloud never touches them.
- `BackupManager.Create` compares every copy byte for byte. A failed copy deletes its dated folder.
- A dated folder holds `SoTF.Editor.Unfinished` until its copy is compared. One that still holds it is never listed or counted, and only the size limit removes it.
- A delete that stops at a locked or read-only file takes that mark along, so a failed copy writes it again.
- Linked folders and files are never followed.
- Restore refuses before any write when the backup is missing or empty, or a target path holds a link.
- Restore makes a safety backup, then commits every backup file and removes every save file the backup lacks (the game renames the `.name` file on each save). A failure puts all old files back.
- `SoTF.Editor.*` files at a backup's root are the editor's: never restored or compared. The same name deeper is save data.
- `Prune` keeps backups under `SizeLimit` (no setting), but always each savegame's first backup, the new one, every labelled one, and after a restore also the chosen one. It never fails a save or restore.
- `Delete` removes only a dated folder inside the backups folder. The newest backup is never offered.
- Same second backups are `(2)`, `(3)` and are ordered by that number, not by name.
- An unreadable backup lists with size 0 and unknown usage, and never blocks a save.
- The backup differences use the names each page shows. A damaged file reads Unable to Compare and still restores.

## Copies And Deleting

- `Duplicate` copies byte for byte into a new ten digit id below 2147483647 (the game skips larger ones), keeps file times, never overwrites and deletes a half copy.
- Only a copy the editor made (`UserSettings.CopiedSavegames`) can be deleted, to the Recycle Bin with the game's zips. The path stays listed, because Steam Cloud may bring the folder back.
- An export never overwrites. Dates in file names are invariant, or a Thai Windows names the year 2569.

## Pages Into The Save

- The game leaves out values that are `0` or `false`. A missing field reads as its default and is added only off its default.
- Game setup writes only while the page has changes: getting a preset mode ready rewrites the page's own values.
- Game setup: a setting back at its default is left out again, unknown settings stay untouched. Keys come from the game's `global-metadata.dat` (Inventory Pause is `GameSetting.Survival.PausedInInventory`). `SleepingDelay` and `InstantSleepSeasonSwitch` have unknown values and are left out.
- `_startingDayOffset` is saved as a double (`5.0`). An int made every save a change.
- Season is `floor((days + offset) / days per season) mod 4` from Spring (tested in game). The save holds no length per season. Short is unknown and gets no picker.
- `NamedIntDatas` compare as a set: the editor sorts them, the game does not.
- Clearing a World Object State, which the game reads as never touched, sets it as the clear button does. Removing the row is invisible to the change check and is never saved.
- Only a storage with a changed item, food state or count is written. The others stay as the save holds them.
- `GenericModule` compares with `JToken.DeepEquals`, or a storage edited back to the same content is written.
- A storage keeps every slot the save holds, even past its definition. A stored item writes its loaded `UniqueItems` back untouched unless count or item changed.
- A stored item the game data lacks, or its slot does not take, stays in its slot, so nothing behind it moves up.
- No Max command lowers a count: the game itself goes above a known maximum.
- A food module swaps only for another food state, or spoil timers reset on every save. Food states share one item id.
- Advanced storages take only items their slot supports.
- Armour pieces keep their loaded slot, only a new or clashing one moves. Renumbering made every save a change.
- Default durabilities are the game's since Patch 05 Hotfix 3: Leaf 25, Hide 40, Bone 65, Creepy 80, Tech 100, Solafite 130. Set All leaves a piece without one alone.
- Max Health is `100 + 2` per Strength Level above 1. `TargetHealth` is written only when Current Health changed.
- Moving the player clears `player.localToRaftUniqueId`, or the game puts them back on the raft.
- The outfit picker changes only the first outfit entry of `Clothing`. Other worn pieces such as the Rebreather stay.
- A blueprint page in `PlayerState` moves only for a blueprint added or removed on Inventory, never to match on each save.
- The game can repeat a player entry name: the newest wins everywhere (`PlayerEntries`).
- The item in hand is never removed by Remove All, Import or Set All.
- `StructuresPageViewModel.Update` finds every row in the draft by index before it removes any, or a removal shifts the rest onto the wrong structure.
- Lists without ids follow the finished `_structures` in order, each for its own types (`s_parallelLists`), so a structure that leaves takes its row along. Worked out from the two sample saves, untested in game.
- The game's rows end at the last structure with a `SaveId` (`0` is left out, the editor's own at the end have none). A list with another number of rows stays as it is, and the log says so.
- `_supportingStructureIds` holds row numbers of `_builtLinkersData`, so they move with its rows. A row without a support is `null`.
- Fish Trap 35 fits `_tarpStructureData` by count as well as Leaf Trap 92. Leaf Trap was taken: all four Fish Traps hold a catch, yet their rows would read untouched.
- The samples do not prove the types behind `ScrewTreeLinkers`, `FreeFormStructureLinkerManager` and every `_nodeLinkersData`, so a removal still shifts these.
- A free or locked structure type is never offered as a new type: it writes a broken structure.
- Platforms (98, 99) have no build cost in the game data: unknown, not free.

## Actors

- Every actor change goes through `MainViewModel.ModifyActors`, which writes unsaved follower edits first, or the reload drops them.
- `RemoveByUniqueId` drops every match from spawners, influence and event memories and `ActorItems`: the game can repeat a memory.
- An actor that is removed takes its order in `RobbyOrderManager.OrdersDict` along (`ActorModifier.Forget`), or the next one with its id carries it out.
- A new actor never takes an id that still has an influence or event memory: the game once deleted Virginia, kept her memory, and a reused id showed every influence three times.
- One memory per actor: the newest wins and a repeated type counts once.
- The game deletes a dead follower's actor after a while and keeps only `IsVirginiaDead` or `IsRobbyDead` (Robby is Kelvin). Revive then creates the follower anew.
- Revive changes only dying, injured, dead and despawned copies. Every other state is alive: asleep, swimming, in a golf cart.
- A follower carries more than `EquippedItems`, so a changed tick removes only blocks that were equipped before. An outfit the game data lacks stays.
- Every Kelvin and Virginia, spawned copies too, has its own `FollowerState` by unique id. The save holds no creation time for an actor.
- Family 0 is every loner, so Apply To Family is off for it.
- A filter the actor dialog hides never applies. Remove stays grey while it would remove the game's own Kelvin or Virginia.
- The actor dialog edits copies of the influences, so closing without Apply changes nothing.
- The player's cave is `player.areaMask`. Followers and NPCs carry `GraphMask`, written with every move.
- The two masks number one cave differently. An area the game data lacks knows only the mask it was read from (`Area.UnknownMask`), so nobody moves between player and actors there.

## Tools And Reverts

- Tools change only the in-memory JSON. Exceptions: the Item Plater saves its own draft at once (after asking to discard edits), Unlocks edits `PlayerProfile.json`, Copy Player writes another savegame after its backup.
- Unlocks writes only toggled values, after a backup. A locked, damaged, gone or meanwhile changed profile is never written. Every repeat of a name changes.
- Copy Player copies the player as saved on disk. A part the other save lacks is skipped. Position, area and raft stay. Untested in game.
- `GuestRole` holds the game's numbers from `Sons.Multiplayer.PlayerRoles`: Unknown 0, Guest 1, Banned 2, Trusted 4, Admin 16, Owner 32. New players start Trusted. Another number reads Unknown and is rewritten only when a role is picked.
- Up to 4.2.x the editor guessed 16 as Banned and 4 as Admin.
- Ripen Gardens sets growing plots to `-1`, which the game counts as ripe. Fill 3D Printers fills to 1000 ml: a sled prints at that, the real maximum is scene data. Both untested in game.
- Printer file names carry an underscore the enum cannot (`Resin3dPrinter_BunkerASaveData.json`).
- Reset Fires keeps a fuller fire and the game's own drain rates (0.25, 0.1). Only a rate below 0.001, which Eternal Fires left, goes back to 1.
- A world item with `State` 1 was taken, so the map and the cloner leave it out.
- `RuntimeCreated` marks the editor's copies and what players put down alike, so Remove All Copies says that both go.
- `consumed.` entries only count what was eaten or used and stop no further use.
- No rain catcher tool (unknown capacity) and no new item flag cleanup (the game clears them).
- Cannibal Anger sets an influence and its negative as sentiment on living cannibals. Fear and other influences stay. 0 also resets kills, cut trees and village visits. A raise survived a game load, calming is untested.
- Followers, NPCs, Map and Tools change JSON at once, so a revert puts back only the entries that page or tool owns and keeps every other token. Player, Inventory, Storage, Game and Structures reload.
- Reset Containers and Set to Endgame own their World Object State rows, Cannibal Anger the fields it set, every other tool its documents. A tool put back by hand stays clean.
- Armour moved through the inventory ties Player and Inventory: reverting one takes both back.
