---
paths:
  - "SoTF.Editor.Services/Integration/**"
  - "SoTF.Editor.Desktop/Components/Shared/Dialogs/UpdateDialog.razor*"
  - "SoTF.Editor.Desktop/SoTF.Editor.Desktop.csproj"
  - "SoTF.Editor.Data/Helpers/AppInfo.cs"
  - "SoTF.Editor.Data/ViewModels/ReleaseInfo.cs"
---

# Updates

- The check reads the `releases/latest` redirect without following it, so it needs no token. It runs on every start, with no setting. Unreachable means unknown, never up to date.
- What Changed compares the build's commit (`GITHUB_SHA`) to the new tag. A build without one shows the release body. Ceiling: GitHub compares 250 commits at most.
- The download must match the asset's SHA-256 `digest`. A mismatch or no digest opens the release page instead.
- A protected folder, a Debug build or a renamed exe opens the release page.
- The new exe deletes every other `SoTF.Editor_v*.exe` beside it, after waiting for the old process. One still running keeps them.
- `IncludeSourceRevisionInInformationalVersion` stays false, so the version reads plain.
- A `v1.0` tag parses lower than `1.0.0.0`, so it never prompts falsely.
- To see the dialog, build with `-p:Version=0.9`, with `GITHUB_SHA` set to an older pushed commit for the full list.
