# Handover — Aonagi atrium for the live lobby

**Status:** Target · **Last updated:** 2026-12-16 · **From:** Alex / Codex · **To:** Alex / Claude Code, lobby session on `Alex_Env`

## Goal

Alex asked Claude to take the twin-lift design into the open [Lobby scene](../Assets/_Project/Scenes/Game/Lobby.unity). This is the shared pre-match space. Friends arrive together, pick firms, change outfits, play with the existing loose office furniture and visit the two practice rooms. Keep a clear view across the crowd to reception.

Start with the [design board](../ArtSource/Kit/concepts/Lobby_Atrium/index.html). Open it locally in a browser for a plan, section and nine selectable camera views. The [twin-lift overhead](../ArtSource/Kit/concepts/Lobby_Atrium/atrium.png) is the layout Alex liked. The [arrival study](../ArtSource/Kit/concepts/Lobby_Atrium/arrival.png) sets the daylight, contrast and colour. The [editable Blender 5.3 model](../ArtSource/Kit/concepts/Lobby_Atrium/Atrium.blend) sets proposed measurements. The older Lobby_Concourse study was rejected as cramped and arbitrary.

## Where it stands

The local design package is in “Prepare the twin-lift atrium design and Unity handover”. No scene, prefab, runtime code, profile or generator was changed for this handover. Claude retains the existing lobby claim. The scene and builder were present locally but untracked at inspection. Work in this checkout. A fresh clone of this commit alone will lack the current lobby work.

The [current builder](../Assets/_Project/Editor/LobbyScene/LobbySceneSetup.cs) still makes a 48 × 16 m ground floor with a central island. The proposal is **48 × 32 m**, 12 × 8 bays, with a 48 × 20 m shared hall, two back rooms and a 16 m central bay. The desk stays the ready-up point. Both lift fronts are scenery. The only elevated walkable area proposed is the 16 × 4 m rear balcony and its two stairs.

### Placement in metres

Plan X increases left to right from the street. Depth D increases from the glass front toward the lifts. In Blender use (X, D, height). In Unity use (48 − X, height, −D), equivalent to the builder's `P(X, height, -D)`. These are footprint centres or spans. Account for each kit pivot.

| Element | Plan X | D | Notes |
|---|---:|---:|---|
| Entrance | 21–27 | 0 | 6 m opening in glass. Existing 2 m and 4 m panels alone leave odd lengths on each side. Resolve the 1 m returns explicitly. |
| Eight spawns | 21, 23, 25, 27 | 2.25 and 3.75 | Two rows facing Unity −Z, proposed height 0.1. Keep the full set in TeamSpawner. |
| Ashcombe & Pryce / Halloran Voss | 19 / 29 | 6.5 | Existing lecterns face the street. Hanging labels at D 8.55, centre height 3.31. Both faces readable. |
| Central aisle | 21–27 | 0–18 | Two thin cobalt floor inlays. No raised island. |
| Tailor / lounge | 1–9 / 39–47 | 2–10 | Mirror at X 1.56, D 5.1 faces inward. Disc at 3.27, 5.1 stays collider-free. Vending at east wall. |
| Office furniture | 14 / 34 | 10.4 and 14.5 | Keep current loose prop count. Static dressing in the model illustrates spacing only. |
| Planter trees | 4.1 / 43.9 | 13.7 | Side landmarks clear of both room entrances. Use existing planters if there is no suitable tree. |
| Reception | 24 | 18 | Approx. 8 m total width. Keep the central interactive desk, secretary, bell and end counters. Model shows the envelope. |
| Security / Wellness | 0–16 / 32–48 | 20–32 | 4 m openings at X 10–14 and 34–38. Opaque wall west, glass east. Preserve the existing activities. |
| Stair flights | 16.1–18.1 / 29.9–31.9 | 20.8–28 | Two Stair_Straight_2m, 7.2 m run, 4.5 m rise. Check actual pivot and top landing in Unity. |
| Lift / water / lift | 20 / 24 / 28 | 28 | Three 4 m bays below the balcony. Lift_Door_Frame_4m_1F and paired Lift_Door_Panel leaves. Water_Wall with the Aonagi ring. |
| Balcony | 16–32 | 28–32 | Deck at +4.5. Clear guard between stair arrivals. Seats at the rear. Roof slab top +9, underside +8.8, lower room soffits +4.3. |

The [roof-off render](../ArtSource/Kit/concepts/Lobby_Atrium/08-plan.jpg) shows the upper deck covering the lift faces. Use the [landing camera](../ArtSource/Kit/concepts/Lobby_Atrium/07-landing.jpg) for the elevation. In Blender the ceiling collection is labelled “03”. The cameras are in “11”. Model materials, people, mirror, city, trees and suit shapes are placeholders. The empty Security volume and schematic Wellness obstacles reserve space only. The model is a layout reference for the Unity kit.

## What was checked

- `unity command scene list_open --caller plugin --skill unity-cli` returned Lobby active, loaded, clean, 19 roots. `unity command console status --caller plugin --skill unity-cli` reported zero current console errors, 39 warnings, no compile failure, cursor 215.
- `unity command script eval --caller plugin --skill unity-cli` read the active scene path, root names, dirty flag, play state and labels. Edit mode, clean, label `greybox-1ad0b76219df`. The label alone does not establish that a rebuild can overwrite the file.
- Blender 5.3 opened the saved model headlessly and rendered all nine cameras. Chrome rendered the board locally. These are design checks only. No Unity compile, Play Mode, client, Steam or performance verification of the new layout.

## Open questions and risks

Alex requested the main lobby implementation and then explicitly handed it to Claude. The final answer to the team-scope question was “yes, give claude handover”. It clearly authorised handover. It did not expressly settle whether the team has approved replacing the main scene. The doubled footprint and upstairs access add scope. Avoid treating the visual proposal as a change to match rules or approval for additional features.

The current [lobby documentation](systems/LOBBY.md) records that Start can lock reception without loading the match. Keep that issue separate. The model's estimated floor area doubles. Duplicating the current per-bay bounce light scheme would take it from 48 to 96 bounce lights alone. Check lighting cost before scaling it up. The current main camera uses 60° vertical field of view. The centred Blender arrival camera uses a 15.5 mm wide lens and 1.65 m eye height. Its visible signage is not proof that the outer players can see both stands.

## Next steps

1. Recheck the editor state, the existing claim, the team decision and `GeneratedAssetGuard.MayOverwrite(ScenePath)` before a scene rebuild. The menu entry is **Seal the Deal → Lobby → Build Scene**. The existing `BuildAndSave` also calls player and character setup, so inspect those side effects first.
2. Work in `LobbySceneSetup`. Update the shell and exterior tower together so the old tower underside cannot cut across the upper floor. Revise the current front opening logic, ceiling, room lighting, spawn array, fallback rig, camera and review viewpoints. Remove the old island and its pool light together.
3. Reuse [LobbyLaneSetup](../Assets/_Project/Editor/Lanes/LobbyLaneSetup.cs) for the existing stands and desk. Keep firm text and colour from LobbyRules. Keep the fitting room, rules board, roster, UI, existing prop behaviour and practice-room wiring intact. Shared helpers also serve FloorRace. The proposed changes are local to Lobby.
4. Compare street arrival, outside spawn positions, both stair approaches, lift faces and the balcony looking back toward the street against the board. Check the sign-in focus, mirror reach and ready desk manually when authorised. Update [LOBBY](systems/LOBBY.md) and [FEATURES](FEATURES.md) with observed results when the implementation lands.

