# Workboard

Who is working on what right now. Rules: [AGENTS.md](../AGENTS.md) §12. A line counts once it is pushed.

## Release risks

Anything that threatens 7 Oct or 29 Oct, scope creep, or a change to netcode authority. The whole team reads this. Date each line and say who raised it; whoever handles it removes it.

- 2026-10-03, Adam's Claude session: **v1 now supports up to 8 players (1–4 per team), not 2v2.** Netcode and props sync were budgeted for 4; 8 doubles player traffic and the bodies throwing furniture. Needs a 4v4 test over Steam well before 29 Oct. Locked doors and central spiral stairs are new floor-template work too.
- 2026-11-13, Harvey's Claude session: **prop sync on main is new and has never been seen from a client.** Props now move through Switchboard instead of FishNet's NetworkTransform ([systems/SWITCHBOARD.md](systems/SWITCHBOARD.md)). It compiles; nobody has played it. Needs one editor-plus-build session with furniture being blasted before anything is built on it. Host authority is unchanged. To go back, revert the commit "Move prop sync to Switchboard".
- 2026-11-14, Adam's review session (updated 2026-12-15): **host-side Steam lobby membership and game version authentication (`NET-2`) is now wired in `LobbyAuthenticator` + `SteamLobby`** and compiles cleanly, but has not yet been tested from a second Steam client ([REVIEW_2026-11-14.md](REVIEW_2026-11-14.md), [systems/NETCODE.md](systems/NETCODE.md)).
- 2026-11-15, Harvey's Claude session (updated 2026-12-15): **proximity voice chat is not yet tested with a second player over Steam or in a build.** Design rules settled by Adam on 2026-12-12 (**both teams hear each other, dead players are muted**, [DECISIONS.md](DECISIONS.md)) are now wired in `VoiceChat` (host relay + client mic suppression; compiled, not yet played). Remaining before release: listen test with 2 clients over Steam, rebuild `SettingsScreen.prefab` from the merged builder after branch merge, and include BSD licence texts for Concentus and RNNoise in credits or alongside the build. Details and limits: [systems/VOICE.md](systems/VOICE.md).
- 2026-11-22, Harvey's Antigravity session: **Steam Audio 4.8.1 added for HRTF spatial audio.** Adds native binaural spatializer binaries for Windows x64 and macOS in `Assets/Plugins/SteamAudio/` (Apache 2.0): its licence text (`LICENSE.md` and `THIRDPARTY.md`) must be included in the credits screen or shipped beside the build before release. No netcode authority change; compiled only and needs a headphone listening pass with proximity voice chat. Details: [systems/AUDIO.md](systems/AUDIO.md).

- 2026-11-24, Harvey's Claude session: **generated floors are going two storeys, bigger and more of a maze, with several layout types.** Harvey said on 2026-11-24 that the team has agreed this; the GDD still describes the two towers and has not been updated. The cost stands: two storeys reach past the generator into the mode (walk map, fall check, lift check, respawn spots), and bigger floors raise piece and draw counts. Built so far: the ceiling plan, four layout types and two storeys with stairs. **Two storeys cost about what KitOffice does to draw (5,300 to 7,000 draw calls) and 19 ms to generate, and no match has been played on them or seen from a client.** Plan: [HANDOVER_floor_gen_layouts.md](HANDOVER_floor_gen_layouts.md).

## In progress

| Who (human / tool) | Task | Branch | Claimed scenes and prefabs | Since |
|---|---|---|---|---|
| Alex / Codex | Twin-lift atrium design and spatial study | Alex_Env | None | 2026-12-16 |
| Alex / Codex | Animated STDMC eye cards | Alex_Env | STDMC_Toon.prefab | 2026-11-12 |
| Harvey / Claude Code | Player hit flinch (PlayerHits) and blood splats | harvey-netcode | Player.prefab (one added component, one assigned profile) | 2026-11-15 |
| Alex / Claude Code | Lobby scene (reception, range, movement course) | Alex_Env | Scenes/Game/Lobby.unity | 2026-11-23 |
| Alex / Claude Code | KitOffice dressing: office-joke notices, posters, more plants | Alex_Env | KitOffice.unity | 2026-11-22 |
