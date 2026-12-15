# Menu and HUD

**Status:** Current (verified against UI kit slice 1; client-side in-game menu and HUD still need two-instance live testing) · **Last updated:** 2026-11-29

## What the player sees

The game opens on the UI kit's title screen ([UI_KIT.md](UI_KIT.md)): **Host game**, **Join on this PC** (local test mode only), **Settings** and **Quit to desktop**, the Steam or local mode line and the status line. There are no lobby codes. In a scene without the kit, the playtest card shows instead. Hosting, joining, loading and every failure are the kit's (session and problem panels over the title, UI_KIT.md). In a game, Esc opens the kit's in-game menu, a glass pane over the running game (UI_KIT.md "What the player sees"): Back to game, Invite friends (Steam only), Settings and Leave game (asks first, host and client words differ), reception's seats while waiting, and the match lane's section. Only a scene without the kit still shows the old dark playtest card.

In game the menu is gone: the crosshair in the centre (drawn from Settings › Accessibility: style, colour, size) and, only when Settings › Accessibility › Show network stats is on, the network readout bottom-left above health on a kit plate. There is no on-screen Esc hint (Adam's 2026-11-15 rule against key-hint rows; the top-left corner is the floor race's). **Esc** opens the menu again. While the menu is open the mouse is free and your character stands still, so clicking never moves, jumps or fires.

In a scene with the briefcase match ([MATCH.md](MATCH.md)) the in-game menu also carries the match lane's section (in its match slot, `KitUI/InGameMenu/Content/MatchSlot`; Set Up UI moves an existing section there from the old card): where the match stands, the result and how it was won, and the host's **Start the match** / **Rematch** (clients read "The host can start a rematch."). The match opens the menu when it ends. The HUD adds the clock (top centre), both firms' briefcase and checkpoint (top right, yours first, cyan and amber), the countdown, the F / G prompt under the crosshair and one-off lines at the bottom.

### Floor race HUD (direction C, "graphic cuts")

**Status of this section:** Current in `FloorRace.unity`; Adam approved it for commit on 2026-11-29. Not yet played in a match or seen from a client. Adam chose direction C on 2026-11-29 after the polished v4 ("part of the office") still looked flat. KitOffice.unity and WeaponTest.unity keep the plate HUD. The v4 code is kept as a patch in `.claude/hud_v4_snapshot.patch` (not committed) in case Adam goes back to it.

Source of truth for layout and colour: `ArtSource/UI/review/57c_hud_direction_c_graphic.png`, built by `ArtSource/UI/motion/hud_directions/build_hud_directions.jsx` (`directionC`; numbers are 1080p pixels). Every cut leans the same way (/), 40 px across per 150 px of height (`OfficeHudArt.Slope`). Slants are a mesh (`UiSlant`, a UI graphic with cut edges), never rotated rectangles; nothing on this HUD has a corner radius.

| Piece | What the player sees | Built by / runs in |
|---|---|---|
| Floor slab (top left, bleeds off the left edge) | Cobalt slab, a huge white Saira "04" with "/10", a thin cyan cut along its slant that blinks when the goal changes; the number swells 6% when a new floor arrives | `FloorRaceHudSetup` / `FloorRaceHud` (`_graphicNumbers`) |
| Goal strip (under it) | Navy strip, the goal in white tracked caps; the cash line on a cobalt strip below when a floor is won | same |
| Event band (upper third) | A full-bleed cobalt band tilted 3°: wipes in from the left in 260 ms, its words follow 60 ms behind, a white stamp slams 140 ms after it lands, it leaves in 180 ms. "FIND THE BRIEFCASE" (PRIORITY) once per floor after the floor-change screen has faded; "BRIEFCASE SECURED" (ACQUIRED) when your firm takes the case | `FloorRaceMemo`, triggered by `FloorRaceHud` |
| ID badge (bottom left, bleeds off the edge) | Slanted paper card, a cobalt photo block cut to match with your initial, your name in tracked caps, "Associate, firm" underneath (just the firm when the name already says Associate), the health bar; health lost flashes amber | `ShootingLaneSetup.BuildBadge` / `CombatHud` (office look) |
| Ammo slab (bottom right, bleeds off the edge) | Navy slab, huge lit electric numerals ("09") that swell 6% per shot, "/12", "PISTOL", reload and low-ammo words in amber | `BuildGunCounter` / `CombatHud` |
| Let go (lower third) | A full-bleed navy band tilted the same way, wiping in: "HUMAN RESOURCES", "NOTICE OF TERMINATION", the reason ("Let go by Sam."), a red LET GO stamp; at its right end a slanted black block with "BACK ON THIS FLOOR IN" and the count in lit digits, or "BACK WHEN YOUR WHOLE FIRM IS DOWN" with no count. Knocked out: "KNOCKED OUT", "Out cold.", no stamp | `BuildNotice` / `CombatHud` |
| Prompts, bottom line, distance tag | Slanted paper tags with a slanted navy key cap; the briefcase distance on a slanted navy tag in lit digits | `FloorRaceHudSetup.GraphicMatchHud`, `GraphicItemHud` (this scene only; kit prefabs unchanged) |

The slabs slide in from their own screen edge (240 ms, ease-out; `UiEdgeSlide`) whenever their HUD is shown. While you are down the slabs, strip and badge step back, any event band goes at once, and no pickup prompt shows (`MatchDirector.PromptFor`, `ItemCarrier`), matching the host, which refuses a pickup then. Reduced motion turns every slide, wipe, slam and swell into a fade. All motion runs on the kit's `UiMotion` tick or on existing per-frame HUD code with no allocations.

**Lit digits:** `UI/Fonts/SairaExpanded-Light Lit.mat`, the Saira atlas on TextMeshPro's Distance Field shader with glow on (face white, so the text colour carries the electric blue), written by `OfficeHudArt.LitDigits`.

**Stamps:** sprites baked from EffectCraft (`ArtSource/UI/motion/hud_v4/bake_stamps.jsx`, 2x, transparent) into `Assets/_Project/UI/Stamps/`: PRIORITY and ACQUIRED in white for the band, LET GO in the reserved warning red #D0232A, printed at 94% ink. **Images can't be localised.**

**Optional slots:** every office part on `CombatHud`, `FloorRaceHud` and `MatchHud` is optional, and `CombatHud._look` defaults to Plate, so scenes built before keep their HUD; only `FloorRaceSceneSetup` asks for the office look. Health always shows on the badge in the floor race ([ADR-0001](../adr/adr-0001-health-always-visible-on-the-id-badge.md), proposed).

Greybox: this is a playtest tool, not the final lobby. The final one lives in the reception with the secretary (GDD).

## Ownership and netcode boundary

`GameMenu` and `PredictionDebugHud` are local client-side presentation. `GameMenu` watches local player presence (`PlayerMotor.Local != null`) and `SteamLobby` events to own the local cursor lock, input gating, and HUD visibility. `HoldCursor` and `ReleaseCursor` are reference-counted local cursor holds per owner (with destroyed owners pruned automatically and all holds cleared on game transitions). `PredictionDebugHud` polls local `PlayerMotor.Local` and `SwitchboardStats` at 10 Hz (`0.1 s`), rebuilding strings only when sampled values change.

## Rules the menu keeps

- **Menu open ⇔ mouse free ⇔ player idle.** One script (`GameMenu`) owns all three so they can't disagree; others open it only through `GameMenu.Open()` and close it through `Resume()`. If something else frees the mouse (the editor's own Esc, alt-tab), the menu opens to match. The kit's title only takes the "not in a game" state (`HandTitleToKit`, `AtTitle`, `StateChanged`).
- **Another screen can hold the mouse** (a fitting room, the host's player list): `GameMenu.HoldCursor(owner)` / `ReleaseCursor(owner)`, counted per owner. While any hold exists in a game the mouse is free and visible, the player stands still (every input reader reads the cursor lock), the HUD stays up and the "mouse freed elsewhere" rule does not open the menu. Esc still opens the menu over the held screen; `GameMenu.OpenInGame` says when it is, so the held screen can stand still under it. The mouse goes back only once no hold is left and the confirm button is up. Starting or leaving a game drops every hold, and a destroyed owner stops counting. `GameMenu.CursorFree` is what the menu last asked of the mouse (batch runs can't lock it).
- **Closing waits for the confirm button to be let go.** The pad's A is both UI Submit and Jump, so a close (Back to game, a match starting, a player spawning) holds the menu open until UI Submit is released.
- The menu opens by itself whenever you have no player: before joining, after leaving, and when the connection drops.
- Every wait says what it's doing ("Opening a lobby on Steam...", "Joining from Steam...", "Connecting to Adam's game..."), with Cancel.
- A failed join or a lost game opens the kit's problem panel: what happened in plain words (ui_inventory §5.3), the button that fixes it, and Back.
- Buttons that can't be used are dimmed, not hidden, except whole sections that don't apply in the current mode.
- Keyboard focus lands on the likeliest next button when the menu opens.

## Look

Flat dark card, amber for the one primary action per state, white text with a muted grey for secondary lines. Contrast on the card: text 15.6:1, muted 7.5:1, error 8:1, primary button label 10:1. HUD text sits on dark chips so it reads over the light grey walls. TextMeshPro throughout (essentials committed under `Assets/TextMesh Pro/`).

## Scripts and tools

- [GameMenu.cs](../../Assets/_Project/Scripts/UI/GameMenu.cs): state, buttons, the mouse. Text is rebuilt only on lobby events, never per frame.
- [PredictionDebugHud.cs](../../Assets/_Project/Scripts/UI/PredictionDebugHud.cs): the network readout; see NETCODE.md "What to watch". Shown by Settings › Accessibility › Show network stats, off by default in every build since 2026-11-28 (a profile that already saved it on keeps it on).
- [GreyboxUiSetup.cs](../../Assets/_Project/Editor/Greybox/GreyboxUiSetup.cs) `Ensure` and Rebuild Game UI also add the UI kit (Seal the Deal > Lanes > Set Up UI) and keep it pointed at the menu. `Ensure` leaves an existing `GameUI` alone unless it detects legacy pre-TMP `LobbyCanvas` or pre-codeless `JoinCodeGroup` widgets; `Rebuild Game UI` prompts with a confirmation dialog in interactive Editor sessions because scene objects cannot carry `GeneratedAssetGuard` asset labels.
- [GreyboxSceneSetup.cs](../../Assets/_Project/Editor/Greybox/GreyboxSceneSetup.cs) keeps `SetUpScene` separate from `EnsurePlayRig` so `Greybox.unity` preserves its build order (`Tower` between `NetworkManager` and `UI`), and nests `STDMC_Toon.prefab` inside `Player.prefab` so character model updates propagate without rebuilding `Player.prefab`.
- [GreyboxUiSetup.cs](../../Assets/_Project/Editor/Greybox/GreyboxUiSetup.cs): builds the whole `GameUI` canvas. **Seal the Deal > Greybox > Rebuild Game UI** deletes and rebuilds it after asking, so change layout, copy and colours there rather than in the scene; hand edits in the scene are lost on a rebuild.
## Known limitations

- Settings has Controls, Video, Audio and Accessibility ([UI_KIT.md](UI_KIT.md) "Settings"). Mouse sensitivity, invert and key rebinding show once the movement lane's camera and input reader read `InputPrefs`; field of view has no hook yet.
- No player names over heads and no team indicator yet.
- Floor race HUD (direction C): no room name on screen (the floors carry room signs); no second-slot tab on the ammo slab; the badge and the let-go reason always say "Associate 1", "Associate 2" because this scene has no `LobbyRoster` to take Steam names from; the badge name is read when the player spawns; the let-go band covers the network readout when stats are on; the kit's straight edge bars stay inside the slanted prompt and bottom-line tags; the slabs slide in again whenever their HUD object is switched back on. Not yet seen from a client.
- The playtest card (scenes without the kit only) fades in but has no other motion and no sounds.
