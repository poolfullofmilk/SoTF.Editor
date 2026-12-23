# Releasing

## The Workflow

The workflow releases, not a hand. This differs from the owner's `Release.md` in what follows.

- Versions have three parts. The minor or major moves only when the owner asks (the owner).
- `release.yml` runs the round trip, publishes on a `v*` tag and creates the release with the exe as its only file. A manual run only builds. `build.yml` builds and tests every branch push and pull request.
- The release body lists the commit titles since the previous tag, and the update dialog shows commit titles. They are what users read. `fetch-depth: 0` in `release.yml` is what makes the previous tag visible.
- The workflow cannot delete the previous release: the Tag Protector ruleset lets only admins delete a tag (HTTP 422).

1. `git pull`.
2. Bump `<Version>` in `SoTF.Editor.Desktop.csproj` first, so a Debug build shows no update dialog. Retake a README screenshot when its screen changed (below).
3. Update the README, `dotnet publish SoTF.Editor.Desktop -c Release`, and start the exe alone in an empty folder.
4. Commit, push, `git tag v<Version>`, `git push origin v<Version>`. The tag must match `<Version>`.
5. Once the new release is live, `gh release delete <previous> --yes --cleanup-tag`. Not before: the run needs the previous tag for its notes.

- Start a test exe with `SOTF_EDITOR_ROOT` (`Verify.md`): without it it writes the real `%AppData%` and `Documents` folders, and the installed copy holds the single instance handle.
- The exe is ReadyToRun: 102 MB instead of 79, and the first page opens 100 to 500 ms sooner.

## Screenshots

- `Screenshots/Overview.png` is the Player page, `Screenshots/Map.png` the map.
- Use a copy of a real save, and hash the real `Saves` before and after.
- Copy with `cp -rp` and `touch -r` on the folders, so the card keeps its save time.
- Put it in a generic folder such as `C:\Saves` that the Debug settings point at: cards show their folder, and a profile path names the owner.
- Check that no text or attribute names the owner before each shot.
- Over CDP, `Emulation.setDeviceMetricsOverride` at 1600 x 845 and scale 1.6 gives 2560 x 1352.
