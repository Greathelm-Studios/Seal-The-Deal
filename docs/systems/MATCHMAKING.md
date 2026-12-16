# Matchmaking & Party Lobby

**Status:** Current (compiled in Unity 6000.4.8f1 with 0 errors; `PartyLobbyScreen.prefab`, `MatchmakingProfile.asset`, `KitCanvas.prefab`, and `FloorRace.unity` rebuilt cleanly; Play Mode and multi-client Steam playtest pending) · **Last updated:** 2026-12-16

## What the player sees

From the title screen, pressing **Play** opens a CoD-style **Party Lobby** (`PartyLobbyScreen`) over the live sky backdrop.

- **Invite friends:** The party leader can invite Steam friends via the overlay or share the 6-character party code. Up to 8 friends stay grouped in one persistent Steam party lobby across matches.
- **Find Match (Matchmaking):** Queues parties of up to 4 players into public 4v4 Floor Race lobbies (`std_game=seal_the_deal`, `kind=mm`, `mm_state=open`), or opens a new public matchmaking lobby after `CreateFallbackSeconds` (8 s). Once at least `MinPlayersToStart` (2) players are seated, a countdown runs (`StartCountdownSeconds` 5 s, shortened to `FullLobbyCountdownSeconds` 3 s when full) and everyone loads straight into **Floor Race Floor 1**, bypassing 3D Reception.
- **Custom Match:** Launches into the usual 3D Reception lobby (`LobbyRoster`, `ReceptionDesk`, `FirmSignIn`, fitting room) for 1–8 players.
- **After a matchmade run:** When the result screen finishes, everyone returns cleanly to the **Party Lobby** with their friend party intact, ready to re-queue.

In local test mode (`-local` or Steam offline), a 1-player local party is created so the full Party Lobby, Custom Match, and Matchmaking staging flow (including a **Start now** solo button) can be tested on one PC.

## Who owns what (`AGENTS.md §3`)

| Thing | Owner | Synced | Rate |
|---|---|---|---|
| Persistent party lobby | Steam (`SteamPartyService`); party leader owns lobby metadata | `kind=party`, `party_leader`, `party_state`, `target_lobby`, `target_mode`, `target_nonce`, `code`, `ver` | On party/queue events |
| Matchmaking search & fallback | Party leader's client (`SteamMatchmakingService`) | Joins or creates public `kind=mm` lobby, then writes `target_lobby` to party | On search result / fallback |
| Party hash auth | Client sends in `AuthRequestBroadcast`; **Host** (`LobbyAuthenticator`) validates & stores | `PartyHash` (`ulong`) once on connect | Once on connect |
| Staging state & countdown | **Host** (`MatchmakingSession`) | `SyncVar<MatchmakingSnapshot>` (mode, phase, `CountdownEndTick`, min/max), `SyncList<MatchmakingSlot>` (`ClientId`, `Name`, `Firm`, `PartyHash`) | On change only |
| Firm balancing | **Host** (`MatchmakingSession.AssignFirm`) | Keeps matching `PartyHash` together when `< 4` on that firm, else smaller firm | On join |
| Match start & return | **Host** (`MatchmakingSession`, `LobbyRunFlow`) | Calls `MatchDirector.HostStartRun`; sends `ObserversReturnToParty` RPC after result timer | On transition |

## App ID 480 (Spacewar) filter safety

While running under Valve's test app id `480`, `SteamMatchmaking.RequestLobbyList()` returns lobbies from all Spacewar testers unless filtered. Both `SteamMatchmakingService` and `SteamLobby.JoinByCode` always apply:

- `std_game = "seal_the_deal"`
- `ver = SteamLobby.GameVersion`
- `kind = "mm"` and `mm_state = "open"` (for matchmaking search)

Both `SteamLobby` and `SteamPartyService` use `CallResult<LobbyCreated_t>` and `CallResult<LobbyEnter_t>` (never global `Callback<>`) and filter `LobbyChatUpdate_t` / `LobbyDataUpdate_t` by exact lobby ID so party and match lobbies never collide.

## Files and setup

- Netcode: `Assets/_Project/Scripts/Net/SessionMode.cs`, `MatchmakingProfile.cs`, `SteamPartyService.cs`, `SteamMatchmakingService.cs`, `SteamLobby.cs`, `LobbyAuthenticator.cs`
- Match & integration: `Assets/_Project/Scripts/Match/MatchmakingSession.cs`, `Assets/_Project/Scripts/Integration/LobbyRunFlow.cs`, `Assets/_Project/Scripts/UI/GameMenu.cs`
- UI & builders: `Assets/_Project/Scripts/UI/Kit/PartyLobbyScreen.cs`, `TitleScreen.cs`, `UiRoot.cs`, `Assets/_Project/Editor/UI/UiKitPartyBuilder.cs`, `UiKitScreens.cs`, `UiKitSetup.cs`
- Scene & profile setup: `Assets/_Project/Profiles/Net/MatchmakingProfile.asset`, `Assets/_Project/Editor/Greybox/GreyboxSceneSetup.cs`, `Assets/_Project/Editor/FloorRace/FloorRaceSceneSetup.cs`
- Menu rebuilds: `Seal the Deal > UI > Rebuild Party Lobby Flow Prefabs`, `Seal the Deal > Floor Race > Build Scene`

## Known limitations

- Not yet playtested in Play Mode or over Steam with two PCs.
- Party leadership transfer if the Steam party leader disconnects mid-queue relies on Steam's automatic lobby owner reassignment (`SteamMatchmaking.GetLobbyOwner`); host migration during an active FishNet match remains out of scope by design.
