# Handover: build HUD v4 ("part of the office") into the game

**Status:** Archived · **Last updated:** 2026-11-29

**Outcome:** v4 was built, then replaced by direction C, "graphic cuts", which Adam approved for commit on 2026-11-29. Current doc: [MENU_AND_HUD.md](../systems/MENU_AND_HUD.md).

## What Adam asked for

"Add all of it into the game": the v4 HUD mockup, built for real in `FloorRace.unity`. Adam did not pick between the inky and the digital stamps; the director recommended **inky** and this plan builds inky. Say so in the first report.

Watch first (all in `ArtSource/UI/review/`):
- `52_hud_v4_office_motion.mp4`: the whole HUD in motion (15 s, sound). `53_hud_v4_stamps_ink.mp4`: the inky stamps.
- `53_hud_v4_stamps_ink_vs_digital.png`, `52_hud_v4_office_motion_frames.png`.
- Source of truth for layout, sizes, colours and timings: `ArtSource/UI/motion/hud_v4/build_hud_v4.jsx` (EffectCraft script; numbers are 1080p pixels).
- FigCraft board: `ArtSource/UI/board/SealTheDeal_UI.figcraft`, sections "Now (28 Nov)", "HUD v4 mockup", "HUD v4 stamps".

## The design rule

**Building hardware shows numbers; paperwork shows words.** (Art bible §13 elevator numbers and cyan status lights; §15 stamps, contract formatting, firm branding.)

| Piece | v4 look | Code today |
|---|---|---|
| Floor | Lift indicator top-left: navy panel 128x112, glowing electric-blue Saira Expanded Light digit, "OF 10", cyan status light 8x8 that blinks when the goal changes | `FloorRaceHud` + `Editor/FloorRace/FloorRaceHudSetup.cs` (the cobalt tile built 2026-11-28) |
| Goal | Paper slip beside it (420x68), 4 px cobalt edge, firm name small in cobalt, goal line in navy | same |
| Health | ID badge bottom-left (304x104): cobalt photo square with the initial, firm, player name, "Associate", health as a cobalt bar along its foot; amber flash on loss; swings ~3.5° on a hit | `CombatHud` health group + `ShootingLaneSetup.BuildWeaponColumn` |
| Ammo | Gun counter bottom-right: navy panel 232x104, "PISTOL", glowing digits, "/ 12", cyan light that flickers per shot | `CombatHud` weapon plate + `ShootingLaneSetup.BuildWeaponColumn` |
| Events | Memo drops from above (paper 520x176, cobalt letterhead, firm, "Memo", sentence, line), then an ink stamp slams (135% to 100% in 140 ms) | new; driven by `FloorRaceDirector` / `MatchDirector` events |
| Death | "Notice of termination" (paper 800x290, "Human Resources"), reason line, "Back on this floor in" over a navy count panel with glowing digits, red **LET GO** stamp | `CombatHud` down card + `ShootingLaneSetup.BuildDownCard` |
| Briefcase off screen | Navy chip on the edge with glowing distance | kit `EdgeMarker.prefab` / `UiEdgeMarker` (do last; optional) |

Colours are `UiTokens` (Paper, Navy, Cobalt, Electric, Cyan, Amber, Ink2/Ink3, Hair, Silver). The stamp red is #D0232A, baked into the LET GO sprite only (the bible's "reserved warning colour").

## Decisions already made

- Scope is **FloorRace.unity only**. `KitOffice.unity` is claimed by Alex (WORKBOARD) and must not be rebuilt; `WeaponTest.unity` stays as is. Shared runtime scripts (`CombatHud`, `MatchHud`) must keep working with those scenes' existing HUD: every new serialized slot is optional (empty = old behaviour). `MatchHud` stands down via `MatchWiring.Complete` if a required slot is empty: do not add required slots.
- Stamps are **sprites baked from EffectCraft**, not a new font: export each stamp unrotated with its Roughen Edges + Turbulent Displace at 2x on transparent, import as Sprite (no mipmaps), rotate in Unity. Words: PRIORITY, ACQUIRED (cobalt), LET GO (red). Images can't be localised: say so.
- Health always visible on the badge **reverses** the shooting lane's "health shows only on damage" (commit "Rebuild the player HUD and match confirmations to the v3 title plate"). Check `docs/adr/` and `docs/DECISIONS.md`, call it a reversal and record it if Adam keeps it.

## Known traps

- **Saira on navy:** `FloorRaceHudSetup` notes the kit's Title face "draws in navy whatever the colour". Build the lift panel first and capture it headless to prove electric digits render on navy before building more. Glow = a material asset copied from the SDF atlas with glow on, assigned via `fontSharedMaterial` after `UiKitAssets.Text()` (that helper only applies a role material when the atlas matches).
- The badge is taller than the old health plate: move the network readout (`UiKitSetup.EnsureNetworkReadout`, pinned at 24, 96 bottom-left) above it.
- One channel per fact: one memo at a time; the termination notice interrupts any memo; hold the floor-start brief until the floor-change screen has faded; when the memo covers "your firm has the briefcase", `MatchHud` must not also show that line.
- Firm names from `MatchDirector.FirmName(firm)`; never hardcode "Ashcombe & Pryce" / "Halloran Voss". Player name from `MatchRecords.NameOf(clientId)`, cached when the local player changes.
- Held respawns ("back when your whole firm is down", `HeldDownLine` in `CombatHud`) are common in the floor race: the notice needs that state. Knocked out is not let go: no stamp.
- Motion through the kit's `UiMotion` wake/tick (`IUiAnimated`), not per-frame `Update`; respect `UiMotion.Reduced`; no string allocation in hot paths.
- Every `Floor Race > Build Scene` (or the headless `FloorRaceSceneSetup.BuildFromCommandLine`) also rewrites `Art/Look/OfficeLook_*`, the four `UI/Fonts/*SDF.asset` atlases, `Profiles/Weapons/Pistol.asset` and `Prefabs/Items/Materials/GrenadeCase*.mat`: revert those after each rebuild.

## Proposed copy (needs Adam's OK)

Memo: "Find the briefcase." / "It's somewhere on this floor." (PRIORITY). "Briefcase secured." / "{rival firm} will want it back." (ACQUIRED). Notice: "Notice of termination", "Human Resources", reason line from the kill ("Let go by {name}.", "Shown the window by {name}.", "Left the building."), "Back on this floor in". Badge role: "Associate".

## How to check

- Headless HUD capture: `ShootingLaneSetup.SelfCheckFromCommandLine -laneRole hud -laneScene Assets/_Project/Scenes/FloorRace.unity -lanePort <free> -laneOut <dir>` (starts the match; writes `hud_*` with HUD and `plate_*` without). Extend `HudRoutine` to reach the floor-start memo, a local briefcase pickup and the termination notice, and add 2560x1080 to `HudSizes`.
- A clip: `StartClip`/`RecordClipFrame` render the camera only; switch the canvas to camera mode as `HudShot` does, then a `watch-video` frame pass.
- `compile-check` after each C# batch; `code-review` before any commit (hook-enforced).
- Report "ready for review" with known issues; Adam approves.

## Where it stands (2026-11-28, end of the build session)

**Built in FloorRace.unity, ready for Adam's review, uncommitted.** Every piece in the table above except the briefcase edge chip. Inky stamps, as planned.

- Headless captures pass 14 scripted checks (brief waits for the floor-change screen, badge name from the match records, badge swings, knocked out has no stamp, the notice takes the memo away, held and counted comebacks, reduced motion). Review images and two clips: `ArtSource/UI/review/54_hud_v4_ingame_*` (real speed; the short freezes are where a screenshot was taken; never commit the .mp4 files).
- KitOffice.unity's HUD capture still passes with its old wiring.
- Not done: the briefcase edge chip; not seen from a client; no sound pass beyond the existing UI cues; a ready commit message is in `.claude/COMMIT_MSG_hud_v4.txt` (not for committing).
- 2026-11-29 polish pass (corners, shadows, paper, prompt, distance tag, stamps, smaller notice): review images `ArtSource/UI/review/55_hud_v4_polish_*`, before and after in `55_hud_v4_polish_before_after.png`.
- 2026-11-29 fixes: no pickup prompts while down; the held comeback line on one row. Before and after: `ArtSource/UI/review/56_hud_v4_fix_before_after_*.png`.
- 2026-11-29: Adam chose direction C ("graphic cuts") over the polished v4. The floor race HUD is rebuilt in C (MENU_AND_HUD.md, "Floor race HUD (direction C)"); review images `ArtSource/UI/review/58_hud_c_ingame_*`. v4 is kept only as `.claude/hud_v4_snapshot.patch` plus `.claude/hud_v4_snapshot_new_files.tgz`.
- Known issues: see MENU_AND_HUD.md "Known limitations" and the session report.
