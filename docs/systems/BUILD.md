# BUILD

**Status:** Current · **Last updated:** 2026-12-16

## What the player sees

A standalone Seal the Deal build that boots straight into the floor race (`FloorRace.unity`), plus a version line in the menu corner (`v0.1.0 · build 52 · 3f2a9c1`). The first line of every log records the build, OS, CPU, and GPU so any submitted `Player.log` identifies its exact build. Third-party licences (`THIRD_PARTY_LICENSES.txt`) ship beside the executable and inside `StreamingAssets/` for the tucked-away Licences viewer in Settings.

## Ownership and netcode boundary

`BuildInfo` is purely local client/editor metadata. Player Settings' `bundleVersion` (`Application.version`) is compared by Steam lobbies on join, so builds never mutate it.

## Architecture and design rationale

- **No project settings mutated on build:** `StandaloneBuild` passes `FloorRace.unity` directly to the build pipeline while leaving `EditorBuildSettings` untouched (`KitOffice.unity` is still listed there).
- **Non-dirtying build stamp & licence bundle:** Build metadata (`buildNumber`, `commit`, `builtUtc`, `target`) is written into `StreamingAssets/build_info.json`, and `ThirdPartyLicenses.BuildCombinedText` writes `THIRD_PARTY_LICENSES.txt` (Concentus, RNNoise, Steam Audio) into both `StreamingAssets/` and beside the player, never dirtying `Assets/`.
- **Log-on-launch and domain-reload safety:** `BuildInfo` resets static caches under `RuntimeInitializeLoadType.SubsystemRegistration` and logs platform diagnostics on `BeforeSceneLoad`.

## Files and tuning

- [BuildInfo.cs](../../Assets/_Project/Scripts/Build/BuildInfo.cs): namespace `CloseTheDeal.Build`, static API (`Version`, `BuildNumber`, `Commit`, `BuiltUtc`, `IsStamped`, `Display`).
- [ThirdPartyLicenses.cs](../../Assets/_Project/Scripts/Build/ThirdPartyLicenses.cs): combines and loads Concentus, RNNoise, and Steam Audio licence notices from `StreamingAssets/THIRD_PARTY_LICENSES.txt` (or `Assets/Plugins/` in the Editor).
- Editor build menu: **Seal the Deal > Build > Standalone (macOS)** or **(Windows)** into `Builds/<platform>/` (gitignored), or CLI via `-executeMethod CloseTheDeal.Editor.Build.StandaloneBuild.BuildFromCommandLine -playerTarget <mac|windows> -buildOut <folder>`.

## Known limitations

- On a macOS host without Windows Build Support installed, Windows standalone builds fail until that Unity Hub module is installed.
- Player Settings still carries template identity (`CloseTheDeal` product name, `DefaultCompany`, URP bundle ID, Unity splash) pending owner sign-off.
- No `steam_appid.txt` is placed alongside the player yet, so standalone builds run in local test mode only.
- Builds are unsigned and un-notarised, so macOS Gatekeeper warns on other machines.
