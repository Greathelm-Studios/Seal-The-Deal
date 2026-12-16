---
title: "ADR-0001: Health always visible on the ID badge (floor race)"
status: "Proposed"
date: "2026-11-28"
authors: "Adam (asked for HUD v4 in the game; approves), director session (recommendation)"
tags: ["hud", "ui", "decision", "reversal"]
supersedes: ""
superseded_by: ""
---

# ADR-0001: Health always visible on the ID badge (floor race)

## Status

**Proposed**, pending Adam's review of HUD v4. This reverses an earlier choice; if Adam rejects it, set this record to Rejected and the floor race goes back to health on damage only.

## Context

The shooting lane's HUD showed health only after a hit and for 2.5 s after (`CombatHud._healthLinger`), from the commit "Rebuild the player HUD and match confirmations to the v3 title plate". That kept the screen clear when nothing was happening.

HUD v4 ("part of the office", mockup `ArtSource/UI/motion/hud_v4/build_hud_v4.jsx`, reviewed by Adam on 2026-11-28) makes the HUD part of the building: the player's health is the bar along the foot of their ID badge, which also carries their name and firm. A badge that vanishes between hits loses the name and firm, and the badge is the one place on screen that says whose side you are on. Adam asked for the mockup to be built into the game as shown.

## Decision

In the floor race (`FloorRace.unity`, `CombatHud` office look) the ID badge, and with it health, shows at all times except while the player is down, when the termination or knockout notice takes over. A hit flashes the lost share amber and swings the badge, so damage still reads as an event. Other scenes keep the plate look and its health-on-damage rule (`CombatHud._look` = Plate is the default).

## Consequences

### Positive

- **POS-001**: The player's name and firm are always on screen, which the badge exists to show.
- **POS-002**: Health is readable before a fight, not only after the first hit.
- **POS-003**: The rule is per scene through one serialized switch; KitOffice and WeaponTest are unchanged.

### Negative

- **NEG-001**: A permanent bottom-left element; the screen is busier at rest than with v3.
- **NEG-002**: Two health rules live in `CombatHud` (plate and office) until one look is retired.
- **NEG-003**: The network readout had to move up to clear the taller badge.

## Alternatives Considered

### Badge on damage only

- **ALT-001**: **Description**: Keep the v3 rule and fade the whole badge in after a hit.
- **ALT-002**: **Rejection Reason**: The name and firm would flicker in and out with health, and the mockup Adam asked for shows the badge throughout.

### Badge always, health bar on damage only

- **ALT-003**: **Description**: Keep the badge up but hide only its health bar between hits.
- **ALT-004**: **Rejection Reason**: An empty gap at the badge's foot reads as missing art; the bar is the badge's only moving part.

## Implementation Notes

- **IMP-001**: `CombatHud.ShowHealthFade`: office look shows the badge group whenever the player is neither dead nor knocked out; the gun counter follows the same fade.
- **IMP-002**: Built only by `ShootingLaneSetup.AddToOpenSceneWithOfficeHud`, which `FloorRaceSceneSetup` calls.
- **IMP-003**: Success: Adam approves the always-on badge in play; if not, switch the floor race back by building with `AddToOpenScene()`.

## References

- **REF-001**: [docs/systems/MENU_AND_HUD.md](../systems/MENU_AND_HUD.md), "Floor race HUD (direction C, "graphic cuts")".
- **REF-002**: [docs/archive/HANDOVER_hud_v4.md](../archive/HANDOVER_hud_v4.md).
- **REF-003**: Art bible §13 (lift numbers, status lights) and §15 (stamps, firm branding).
