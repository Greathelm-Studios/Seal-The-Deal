# INTEGRATION

**Status:** Current · **Last updated:** 2026-12-15

Shared runtime glue in `Assets/_Project/Scripts/Integration/` used by `FloorRace.unity` to connect `Lobby`, `Items`, `Combat`, and `Match`.

## What the player sees

- **Reception room before the run (`LobbyRoom`, `LobbyRunFlow`):** Players spawn in the reception area, sign in with a firm at a stand (`F`), ready up at the desk, and change outfits at the mirror. Weapons are holstered while inside the reception neutral zone. When the host starts the run, everyone transitions into the Floor Race match; after the result, players return to reception.
- **Guns go to weapon slots, not hands (`GunPickups`, `GunPickupMap`):** Pressing `F` on a gun pickup equips it into slot 1 or 2 with a full magazine, refills a matching held gun, or swaps with the active gun and tosses the old pickup in front of the player (`LooseGunSpawns`).
- **Briefcase and carried items share hands (`SharedHands`, `PlayerParts`):** Holding a carried item or the briefcase prevents picking up the other until dropped (`G`). Carrying an item disables firing (left click throws); carrying the briefcase allows firing.

## Ownership and netcode boundary (`AGENTS.md §3`)

| Thing | Owner | Synced | Rate |
|---|---|---|---|
| Lobby start to match start and return to reception | Host (`LobbyRunFlow`) | Match phase `SyncVar` and roster run flag | Once per match |
| Gun pickup equip / swap | Host (`GunPickups`) | `WeaponHolder` slot `SyncVar`s and spawned/despawned pickup | Per pickup / swap |
| Hands rules, fire hold, reception gating | Computed locally from synced state; host checks decide | Nothing | Never |

## Architecture and files

Under [Assets/_Project/Scripts/Integration/](../../Assets/_Project/Scripts/Integration/):

1. **`LobbyRunFlow.cs`:** Host listens to `LobbyRoster.RunStartRequested` (unsubscribed in `OnDisable`), maps lobby firms into `MatchDirector.HostStartRun`, and teleports players back to `_lobbySpawns` after `_backToLobbySeconds`.
2. **`LobbyRoom.cs`:** Defines the reception `Bounds` (`_centre`, `_size`) as neutral ground and calls `LobbyInteractor.Block`/`Unblock` when the local player enters or leaves reception.
3. **`GunPickupMap.cs` & `GunPickups.cs`:** Maps `ItemDefinition` to `WeaponDefinition` and dropped pickup prefab, decoupling `Items` from `Combat`. Swapped-out guns drop via `LooseGunSpawns.cs` when no mode overrides `GunPickups.SpawnLoose`.
4. **`SharedHands.cs` & `PlayerParts.cs`:** Registers static hand/fire-hold/interact hooks across `Items`, `Combat`, and `Match` (cleaned up in `OnDisable`), and caches `ItemCarrier` / `FirmMember` lookups per player component.

## Known limitations

- **Firm names disagree:** Lobby rules use Cobalt and Cyan (`LobbyRules.asset`), while match definitions use Ashcombe & Pryce and Halloran Voss (`Firm_*.asset`).
- **Gun pickup drop sound edge case:** Picking up a gun momentarily places it in hand before `ServerUseUp()`, firing the release callback once.
- **Not yet verified over Steam on multiple machines or with more than two clients.**
