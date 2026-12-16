# LOBBY

**Status:** Current · **Last updated:** 2026-12-16

## What the player sees

Hosting or joining puts every player in the shared **atrium**: a double-height white hall behind a glass front, a central aisle to the reception desk, two lift fronts and a water wall under a rear balcony, a tailor's corner, a lounge, and two practice rooms at the back.

The **ready board** (top right) lists both firms, their members, who is ready or in the fitting room, and one guidance line saying what start is waiting for. Looking at usable reception objects shows an interact prompt:

- **Firm sign-in stands** (one per firm either side of the aisle, each under its hanging firm sign): press **F** to sign in with that firm.
- **Reception desk:** press **F** to ready up or unready. When everyone is ready, the host's prompt becomes **Hold F to Start the run** with a fill bar (a quick tap still unreadies the host).
- **Tailor's mirror** in the corner left of the entrance: press **F** to open the fitting room ([CUSTOMISATION.md](CUSTOMISATION.md)).

The **secretary** behind the desk turns toward the player and speaks deadpan lines as subtitles ([NARRATION.md](NARRATION.md)) on arrivals, sign-ins, ready changes, refusals, and run start, raising `Secretary.LineSpoken` for future voice clips.

## Rules (proposals for the owner)

| Rule | Behaviour | Where configured |
|---|---|---|
| Start | Host starts when all are ready, nobody is fitting, both firms have a player, and firm imbalance is within limit | `LobbyRules`: `RequireBothFirms`, `MaxImbalance` |
| Auto-balance | New arrivals join the smaller firm (first firm on tie) | `LobbyRoster.ServerAdd` |
| Switching firm | Refused if target firm would lead by more than `MaxImbalance`; switching clears ready state | `LobbyRules`: `MaxImbalance` |
| Fitting room | Entering clears ready state so the host cannot start while someone is changing | `LobbyRoster.CmdSetFitting` |
| Short-handed start | When all are ready but firm balance/empty check fails and `AllowShortHandedStart` is enabled, first hold arms a 6 s confirm and second hold starts | `LobbyRules`: `AllowShortHandedStart`, `ConfirmSeconds` |
| Hold to start | Host holds interact for 1 s at the desk | `LobbyRules`: `StartHoldSeconds` |
| Leaving | Leavers drop off the board without auto-rebalancing remaining players | `LobbyRoster.OnRemoteConnectionState` |
| Firm names and colours | Read from `FirmDefinition` assets in `Profiles/Match/`, matched by `Tower` index (`0` = Building A, `1` = Building B) | `Profiles/Match/Firm_*.asset` |

## Ownership and netcode boundary (`AGENTS.md §3`)

| Thing | Owner | Synced | Rate |
|---|---|---|---|
| Roster (`ClientId`, `Name` <= 24 chars, `Firm`, `State`) | Host (`LobbyRoster`) | `SyncList<LobbyMember>` (~8 + name bytes) | On change only |
| Run in progress | Host | `bool` `SyncVar` | On change |
| Requests (sign in, ready, fitting, start, kick, Steam name) | Client sends `ServerRpc`; host validates | Small RPC per action | On press |
| Replies (firm chosen/refused, start blocked/confirm, kicked) | Host sends `TargetRpc` / `ObserversRpc` | Small RPC | On request |
| Prompts, board text, subtitles, secretary head/idle | Computed locally on each machine | Nothing | Never |

Late joiners receive the full `SyncList` on spawn; clients defer arrival greetings for `InitialSyncSeconds` (1 s) so initial list replay does not trigger greeting lines.

## Architecture and design rationale

- **Roster-driven flow (`LobbyRoster`, `ReceptionDesk`):** `ReceptionDesk` uses preallocated string lookup tables indexed by `Mode` so zero strings allocate per frame; short-handed confirm prompts are built only when armed. On kick (`CmdKick`), the host verifies `conn.IsHost`, removes the target from `_members` immediately (avoiding transport disconnect lag), sends `TargetYouWereRemoved` (`LobbyRemovedNotice` displays the explanation over title UI), and disconnects after `0.3 s` (`KickGraceSeconds`) so the message arrives.
- **Counted interaction blocker (`LobbyInteractor`):** `Block()` / `Unblock()` uses a reference counter (`_blockers`) so overlapping owners (fitting room, host panel, `LobbyRoom` boundary) never prematurely unblock each other.
- **Secretary idle playback (`SecretaryIdle`):** Strips `Animator.avatar` so bone clips play without humanoid retargeting via a manual `PlayableGraph`, offset per world position and paused whenever `RunInProgress` is true or all renderers are off-screen.
- **Host player list (`LobbyHostPanel`, `LobbyHostControls`):** Host toggles **Tab** (gamepad: **D-pad Up hold 0.5 s**, per `LobbyInput`) in reception to open the player list, holding the cursor via `GameMenu.HoldCursor` and verifying `ClientId` + `Name` before executing a kick in case a slot reused mid-dialog.
- **UI & sound (`LobbyHud`, `LobbySounds`):** Uses UI kit plates, `UiTokens`, `UiScreenStack`, and `UiSound`. `LobbyHud` validates kit wiring in `Awake` and disables cleanly on older scenes.

## UI contract

- **Read on `LobbyRoster.Instance`:** `Count`, `this[i]`, `TryGetLocal`, `FirmSize`, `ReadyCount`, `Rules`, `RunInProgress`, `Evaluate(out StartBlock)`, `FirmProblem()`, `SmallerFirm()`, `StepFor`, `IsLocalHost`.
- **Events:** `LobbyRoster.OnChanged`, `OnArrived`, `OnReadyChanged`, `OnFirmChosen`, `OnFirmRefused`, `OnStartBlocked`, `OnStartNeedsConfirm`, `OnRunStarting`, `OnKicked`, `LocalRemovedByHost`, static `RunStartRequested` (host); `ReceptionDesk.OnConfirmArmed`; `Secretary.LineSpoken`; `LobbyInteractor.OnTargetChanged`, `OnUsed`.
- **Requests:** `RequestReady`, `RequestFirm`, `RequestFitting`, `RequestStart`, `RequestKick`.

## Files and setup

- Scripts under [Assets/_Project/Scripts/Lobby/](../../Assets/_Project/Scripts/Lobby/): `LobbyRoster.cs`, `LobbyInteractor.cs`, `LobbyInteractable.cs`, `ReceptionDesk.cs`, `FirmSignIn.cs`, `Secretary.cs`, `SecretaryIdle.cs`, `SecretaryLines.cs`, `LobbyHud.cs`, `LobbyInput.cs`, `LobbyRules.cs`, `LobbySounds.cs`, `LobbyHostControls.cs`, `LobbyHostPanel.cs`, `LobbyRemovedNotice.cs`.
- Tuning: `Assets/_Project/Profiles/Customisation/LobbyRules.asset`, `SecretaryLines.asset`.
- Scene setup: `LobbyLaneSetup.AddReceptionToOpenScene` ([LobbyLaneSetup.cs](../../Assets/_Project/Editor/Lanes/LobbyLaneSetup.cs)) adds the reception room and UI into `FloorRace.unity` when `Seal the Deal > Floor Race > Build Scene` runs.
- Scene: `Assets/_Project/Scenes/Game/Lobby.unity`, written by **Seal the Deal > Lobby > Build Scene** ([LobbySceneSetup.cs](../../Assets/_Project/Editor/LobbyScene/LobbySceneSetup.cs)); see "The lobby scene" below. It reuses `LobbyLaneSetup`'s assets and helpers (stands, desk, tailor's corner).

## The lobby scene

**Status:** rebuilt as the twin-lift atrium and rendered on 2026-12-16; nobody has played it. Renders: [docs/proof/lobby_2026-12-16/](../proof/lobby_2026-12-16/). Design it was built from: [ArtSource/Kit/concepts/Lobby_Atrium/](../../ArtSource/Kit/concepts/Lobby_Atrium/) (open `index.html`). The 48 x 16 m lobby it replaced is in [docs/proof/lobby_2026-11-23/](../proof/lobby_2026-11-23/).

One building footprint, 48 m wide and 32 m deep on the 4 m bay grid (12 x 8 bays). Seen from the street:

- **The hall (48 x 20 m, 8.8 m clear):** two storeys of glass onto the plaza with a 6 m open entrance between two 1 m solid piers. Eight spawns in two rows just inside it. A central aisle, marked by two thin cobalt inlays in the floor, runs 18 m to the reception desk. The firm sign-in stands are 6.5 m in, either side of the aisle, each on a mat in its firm's colour with the firm's name hung from the roof behind it (readable from both sides).
- **Tailor's corner (left of the entrance) and lounge (right):** each an 8 x 8 m carpet. The tailor has a cobalt screen with the fitting-room mirror, a floor disc with no collider, a rail of suits and a bench. The lounge has three sofas, a table, the vending machine and the water server.
- **Office furniture:** a carpet with two desks either side of the aisle, and the eight loose props to throw (four chairs, two monitors, two cabinets). A plinth of planters stands on each side as a landmark; the kit has no tree.
- **Reception (20 m in):** the kit desk and secretary with a counter each end, 8 m in all. It is still the ready-up point.
- **Back left, Security training (16 x 12 m, 4.3 m clear):** the shooting range behind a solid wall with a 4 m doorway. Four counters just inside the door are the firing line, with two pistols and two AR-15s on them (`LooseGunSpawns`, back 20 s after being taken). Shots go west at the outer wall, away from the hall: player-body targets at 3, 6 and 9 m and one that slides side to side. The house rules board and the directory hang on its wall onto the hall.
- **Back right, Wellness suite (16 x 12 m):** the movement course behind glass with a 4 m doorway: two desks to vault, a 1.1 m block, a bar to slide under (0.75 m clear), a ramp to a 1 m platform and four stepping blocks back down (0.8 m gaps).
- **Between the rooms (16 m wide, double height):** the lift wall 28 m in: two lift fronts either side of the water wall with the Aonagi ring. They are scenery; the lifts do not run and the space behind them is closed. A straight stair on each side (2 m wide, 7.2 m run, 4.5 m rise) climbs to the **balcony**, 16 x 4 m over the lifts, with a glass guard, four seats and the lit Aonagi lightbox. It is the only walkable upper level.

**Dressing** (`Dressing` in the scene, built by `Dressing` in `LobbySceneSetup`). Kit pieces placed to break up the hall; none of them does anything:

- Four 8.8 m graphic columns just outside the skylight's corners, so their shadows cross the sunlit floor.
- A raised reflecting pool (8 x 4 m, 0.5 m high, solid) each side of the aisle under the skylight, 9.5 m to 17.5 m in, with a planter at its front end.
- Fluted glass screens behind the sign-in stands and louvre screens at the back of the tailor and the lounge, all 2.5 m high and solid.
- A cobalt ribbon on the floor leading from the front to each back room's door, and one under the roof either side of the skylight.
- On each long side wall: a zone letter near the front, a wave lightbox, and towards the back a feature two bays wide with lit niches below and cobalt panels above.
- Three sphere pendants over the tailor, the lounge and each desk cluster. They are models only and cast no light.
- Planters along the side walls and inside the entrance.

**Wall and ceiling trim** (`Wall and ceiling trim` in the scene, built by `Trim`). Lobby-only kit models from `ArtSource/Kit/lobby_shell.py`, laid over the plain kit walls and ceiling panels, which are unchanged: a skirting, a cornice at the storey band and another under the ceiling, and a full-height pilaster with a cobalt collar at every bay joint on the hall's two long walls; and a stepped coffer frame round every ceiling bay outside the skylight. None has a collider, and the coffers cast no shadows so they do not cut up the downlights.

**Modelled furniture.** The lounge sofas and coffee table, the tailor's bench and its cobalt screen are kit models, not boxes: `Sofa_Lounge_2m`, `Sofa_Lounge_Corner`, `Table_Coffee`, `Bench_Fitting` and `Screen_Panel_2m`, built by `ArtSource/Kit/lobby_furniture.py` and listed in `KitImport`. The tailor's suit rack, mirror frame, drawers and fitting plinth are models too (`Rack_Suits`, `Mirror_Frame`, `Drawers_Tailor`, `Plinth_Fitting`, from `ArtSource/Kit/lobby_tailor.py`); the rack and plinth have no colliders, as before. So are the range's lockers, first aid cabinet and backstop (six `Backstop_Panel` baffles) and the hall's landmark plinths (`Lockers_Range`, `Cabinet_FirstAid`, `Plinth_Landmark`, from `ArtSource/Kit/lobby_props.py`). The wellness course's platform, four steps, slide bar and poster are drawn as models from `ArtSource/Kit/lobby_course.py` (`Course_Platform`, `Course_Step_085` to `_040`, `Course_SlideBar`, `Poster_Stretching`), but the builder's own boxes stay, undrawn, as their colliders, so the course plays exactly as before. `Finish` is the builder's last pass over the built lobby. It swaps the kit's brushed aluminium for a plain `Lobby_Aluminium` on every piece, because the brushed maps smear into streaks on the lobby's models, pool rims and frames. It also adds a `Window jamb` at each end of every window: a window's frame stops 0.2 m short of each end of its bay, which otherwise leaves an open slot between neighbours. It also swaps the kit's white wall, ceiling tile and navy trim for `Lobby_Paper`, `Lobby_Tile` and `Lobby_Navy`: one clean tone each, at the smoothness the kit's mask averages. The suit rack's jackets use matte `Lobby_Cloth_*` materials. `Plain` makes these copies of kit materials without their colour, normal and smoothness maps.

**Printed pieces and desk props (2026-12-16).** The stretching poster, the first aid cabinet and the badge notice are kit models with printed faces, not boxes with loose text. `Poster_Stretching` is a framed board with a picture light; `Cabinet_FirstAid` has a door, hinges, a pull, a raised cross and a flag sign; `Sign_Notice` is a small framed plate. Their prints (`Label_Poster_Stretching`, `Label_FirstAid`, `Label_Notice_Badges`) are drawn by `ArtSource/Kit/signs/make_signs.py lobby` and attached by the `Finish` pass through `KitSigns.Decorate`, which also gives the vending machine, water server and slipper cabinet their labels. The throwable Chair, Monitor and Cabinet props keep their box colliders and draw `Chair_Task`, `Monitor_Flat` and `Cabinet_File` instead. The reception desk carries `Monitor_Flat` and `Phone_Desk`, and the course's cover block is the `Course_Vault` model over an undrawn box collider.

`Tower` then dresses `Our tower above` as a glass curtain wall: brushed aluminium body, a quad on each face using the materials in `Assets/_Project/Art/Lobby/TowerGlass/`, and a `Tower reflection` probe that uses the baked `TowerReflection.exr`. The glass tiling is recomputed from the tower's size at 6 m by 8 m a tile. If the sky changes, re-bake that probe.

Ambient occlusion in `Assets/Settings/PC_Renderer.asset` runs at full resolution with high samples and high blur since 2026-12-16. This applies to every scene. At half resolution with low blur it left a smudged fringe along every trim edge on the lobby's white walls. The frame cost of the higher setting has not been measured.

The sign bodies are models from `ArtSource/Kit/lobby_signs.py`: the hanging firm signs (`Sign_Hanging_Firm`, whose cobalt body is swapped for the firm's colour), the rules board (`Board_Rules`), a plate behind each back room's name, over its door and on its back wall (`Sign_Room_Header`, placed by `PlateText`) and one behind the building directory (`Sign_Directory`). The text on all of them is still written by the builder. `Typeset` gives every lobby label one of the project's faces by its size: Saira Expanded for big names, Archivo SemiExpanded for headings and reading text, and Martian Mono for the small code lines (`Code`, `Mono`). Big names and headings are upper case, tracked, and shrink to fit their sign. Every sign face is a white animated screen (`Art/Animated/LobbyScreen.shader`, one `Lobby_Screen_*` material per sign type from `ScreenMaterial`): aqua waves, bubbles, a glass sheen, an edge line and, on the rules board and directory, a pale title bar. Text on the screens is navy with teal code lines. The firm signs' waves, name and a solid band across the foot take the firm's colour at build time. Pale text elsewhere (the tailor's name) gets a soft aqua glow (`Lobby_Type_*` materials). The room plates and the directory have a cyan rule and a code line, and the directory lists each place with its floor. Still plain boxes: the shell's piers, bands and door headers.

The pools and screens narrow the routes between the aisle and the desks; nobody has walked them.

**Room lights** (`Room lights` in the scene). Without them everything out of the sun sits in flat grey ambient light. All 78 are shadowless real-time spots, which Forward+ handles; the old lobby had 76:

- Hall: twelve pools hung at 8.5 m on an 8 m grid, brighter than the rooms' to reach the floor, and thirteen upward lights at 4.4 m that lift the roof without lighting players from below.
- Each room: four pools from its own ceiling, two washes on its back wall, and one upward light per 4 m bay on the floor (24 in all).
- Two washes on the lift wall, one on the logo wall, a pool over the balcony, and a warmer, brighter pool over the desk.
- Six warm accent pools from the roof onto the two sign-in stands, the tailor, the lounge and the two desk clusters, and six roof washes: four grazing the hall's long side walls, two on the cobalt walls over the rooms. These give the shaded parts of the hall bright and dim places instead of one even tone.

Room values match KitOffice's room pools; the hall's were tuned against renders on 2026-12-16. Their frame cost has not been measured.

**Look** (set by `Look`, `Reflections` and `LoadLobbyMaterials` in `LobbySceneSetup`, after `OfficeLook.Apply`). The lobby is brighter and bluer than the office floors, and nothing here changes KitOffice or FloorRace:

- **Shade is cool, not grey.** The scene's own ambient gradient (near-white with a little blue from above, deeper from below) and a softer, cream sun (3 against the office's 5.5) replace the office values in this scene only. Running `Apply Office Look` on the lobby puts the office values back until the next build.
- **Grade.** A second global volume, `Lobby Look`, sits over `Office Look` with its own profile, `Art/Look/LobbyLook_Volume.asset`: a little more saturation and contrast, and bloom on the light strips. The shared `OfficeLook_Volume.asset` is untouched.
- **Sun shadows reach 60 m.** `PC_RPAsset` (shared with every scene) drew sun shadows only within 30 m of the camera. Past that the sun lit the hall's far side and the back rooms as if they had no roof, so they turned white and changed as you walked. It was raised to 60 m on 2026-12-16, which covers the hall corner to corner. KitOffice and FloorRace get the longer distance too; their look and frame cost after the change have not been checked.
- **Skylight.** A 16 x 16 m glass roof over the middle of the hall, 4 m to 20 m in from the entrance (`Skylight` under `Ceiling`): glass, a lining round the opening and bars between the panes. The sun through it falls across the desk, the lift wall and both stairs. The cobalt ceiling strips over the aisle were removed to make way for it. The tower above (`Our tower above`) now stands over the back rooms only, so the hall roof is open to the sky. The roof has no collision and nobody can get up there.
- **Side windows.** The outer side wall of each back room is glass at ground level (`Window_4m`), so both rooms get daylight. In Security that glass is behind the range targets' backstop.
- **Warm light on cool shade.** All pools, washes and accents are warm and strong; the shade is cooler and dimmer. That contrast is what gives the shaded areas shape.
- **Reflections.** Five baked, box-projected probes (`Hall`, `Lifts`, `Balcony`, `Security`, `Wellness`) saved as `Art/Look/Probes/Lobby_*.exr`, so the polished floor mirrors the room instead of the sky. They are baked on every build; move a wall by hand and they are stale until the next one. Loose props and targets are left out of the picture.
- **Lobby materials** in `Prefabs/Lobby/Materials/`, swapped onto the lobby's copies of kit pieces: `Lobby_Joint` (pale blue panel joints and window frames, in place of navy), `Lobby_Floor` (one clean pale tone, slightly less mirror-like, in place of the kit floor's grey marbling), `Lobby_Ceiling` (the ceiling tile with a faint glow, since nothing lights a ceiling from below in real time) and `Lobby_Carpet` (slate blue, in place of the dark overlay). The kit's own materials are unchanged.

The profile and the four materials are rewritten on each build unless someone has edited them by hand since.
The house rules board (`RulesBoard`) is read-only. It writes its lines once when the scene loads, from `Profiles/FloorRace/FloorRace.asset` (floors, head start, loot per floor, wipe respawn, cash per floor) and `LobbyRules` (how uneven firms may be). Nothing is synced: every machine reads the same assets. A host changing rules from the board is not built.

Players start with the scene's starting loadout and can shoot each other here; a dead player comes back after the player prefab's own respawn time.

Plan x runs left to right as seen from the street, which is Unity's minus x, so the tool flips x once (`X()` and `P()` in the tool); z is minus the plan's z. The design's Blender model uses (X, depth, height); in Unity that is (48 - X, height, -depth).

The kit's wall pieces are 4.3 m high and a storey is 4.5 m, so the hall's outer walls are two pieces with a plain band between them. The windows are 4 m, so the 6 m entrance is closed off by a 1 m pier each side rather than a cut pane. The water wall is two `Water_Wall` pieces stretched to fill a 4 m bay, and the ring is `Logo_Aonagi` scaled up five times.

The desk keeps the lane tool's screen, phone, bell, secretary and `ReceptionDesk`; only its box body is swapped for `Desk_Reception` (`KitDeskBody`). Kit pieces with labels (lightbox, desk, lift fronts) get them from `KitSigns.Decorate`, as in KitOffice. The hanging firm signs and floor mats use the same per-firm material `LobbyLaneSetup.Stand` writes, so they follow `LobbyRules`.

**Sign-in stands** (2026-12-16): the modelled `Stand_SignIn` kit piece ([stand_signin.py](../../ArtSource/Kit/stand_signin.py)): a pearl lectern on a silver foot with a sloped writing top, and a rounded banner totem behind it. `LobbyLaneSetup.Stand` places it, swaps its `Accent_Cobalt` faces for the firm's colour, and writes the firm name as live text in Archivo. The bilingual header (AONAGI ring, 法律事務所 / FIRM SIGN-IN) and the 記帳はこちら / SIGN IN HERE line are fixed textures from `make_signs.py signin`, placed by `KitSigns`. Interaction is unchanged: the stand is found by its focus point on the writing top, not by its colliders. The same `Stand` call builds the stands in `FloorRace.unity`'s reception, which has not been rebuilt or checked with them. Nobody has played with the new stands yet.

Not in the scene yet, shown as plain boxes or left out: security lockers, sofas and benches, the tailor's screen and suits, trees, and Japanese signage on the walls (the wall text is the stand-in font, English only).

## Known limitations

- **The desk's Start does not start a match from `Lobby.unity`.** The floor race is in `FloorRace.unity`, and nothing moves players between scenes yet. Holding Start in the lobby scene marks the run as started and locks reception until the host leaves.
- In `Lobby.unity` nothing has been checked in play: walking, the stairs and balcony, the course's jumps and slide, picking up guns and props, the targets, sign-in, the mirror and the desk at their new places, a second player.
- Whether a player at the outer spawns can read both hanging firm signs at the game's 60 degree view has not been checked.

- Kicked players can rejoin immediately (banning requires persistent Steam ID tracking).
- `TeamSpawner` ignores lobby firms while waiting in reception; `LobbyRunFlow.HostStartRun` applies lobby firm choices when the match starts ([INTEGRATION.md](INTEGRATION.md)).
- One shared reception room is used (owner preference over per-firm ground floors).
- Interact is **F** (gamepad north button); host panel gamepad binding is **D-pad Up hold (0.5 s)**.
- The secretary reuses the player STDMC model with idle breathing only (no seated desk animation or glasses).
- Lobby remains joinable after a match starts (matching netcode behaviour).
