# Ground-floor lobby: concept images — request to Codex

**From:** Alex (environment artist), drafted by Claude · **Date:** 2026-11-22 · **Status:** Waiting for Codex

Seal the Deal is a fast close-quarters PvP shooter: two law firms fight over one briefcase, floor by floor, up one office building. The company is **AONAGI, 青凪総合サービス株式会社**, a Japanese office in the **2000s Japanese corporate futurism / Frutiger Aero** look decided in [../Japanese_Aero/DECISION.md](../Japanese_Aero/DECISION.md) (read it: palette, materials and kept rules all apply here).

We are about to build the **lobby scene**: the building's ground-floor reception, where up to 8 players wait between matches, mess about, change outfit and read the host's rules. Before it is built in Unity, Alex wants **concept images** of it.

The attached images are Unity captures of the office floors as they look now (`ArtSource/Kit/review/unity_office/`). They are the **style reference**: same kit, same materials, same light. The lobby must look like the ground floor of that same building, made from the same kit pieces (list and sizes: [../../README.md](../../README.md)).

Use your **image generation tool**.

## The room

One ground floor, **48 m wide, 16 m deep, 4.5 m to the ceiling**, on a 4 m bay grid. The whole long front (south) side is floor-to-ceiling glass onto a plaza and the street. It must still read as an office reception, not an arcade or a gym: every play feature is dressed as something a corporate building really has.

Three zones, left to right as seen from the street:

1. **Left wing, 12 × 16 m — "Security training" (警備訓練室), the shooting range.** Solid white wall between it and reception, 4 m doorway at the glass front. A waist-high counter as the firing line with pistols and rifles laid on it, three lanes marked on the floor, dark-suited body targets standing at 3, 6 and 9 m and one that slides side to side. Dressed as the building's security office: lockers, a first-aid cabinet, a notice about visitor badges.
2. **Centre, 24 × 16 m — Reception (受付).** In the middle of the back wall, a long white reception desk with a cobalt band and the secretary standing behind it; the AONAGI ring logo with its red hanko dot and a dot-matrix sign above. Two lift doors in the back wall to the left of the desk, a building directory to the right. A **firm sign-in stand** either side of the desk (one cobalt, one cyan: a lectern with a tall banner behind it). Back-left corner: the **tailor's corner** (仕立て), a glass-walled nook with a full-height mirror, a round plinth and a rail of suits; this is where players change outfit. Back-right wall: the **house rules board** (社内規程), a 3 × 1.8 m navy notice board the host walks up to, with five or six short lines of rules. Front, by the glass: a waiting area with benches, a water server, an umbrella stand, a vending machine, planters, and **loose office chairs, CRT monitors and small cabinets** that players pick up and throw at each other.
3. **Right wing, 12 × 16 m — "Wellness suite" (健康増進室), the movement course.** Glass partition between it and reception so the course is seen from the desk, 4 m doorway at the glass front. A U-shaped run: desks to vault, a 1.1 m cover block to climb, a low bar to slide under, a 1:4 ramp up to a 1 m-high platform, then stepping blocks back across gaps. Dressed as a staff fitness and fire-drill room: route arrows inlaid in the floor, a stretching poster, a slipper cabinet at the door.

Players fight each other here with guns, so keep sight lines honest: cover about 1.1 m, glass near-clear between knee and head height, no bars across a standing figure, doorways and routes open. Characters are dark-suited and must read against the pale room.

## Deliver

Write only inside `ArtSource/Kit/concepts/Lobby/`.

- `plan.png`: a clean top-down plan of the whole floor, 48 × 16 m with the 4 m grid faintly drawn, every item above placed and labelled in English, north (the back wall) at the top.
- Five eye-level views at 16:9, 1600 × 900, eye height 1.65 m:
  - `view_1_arrival.png`: just inside the glass front, centre, looking at the reception desk.
  - `view_2_reception_wide.png`: from the front-right corner of reception, looking diagonally across to the tailor's corner and the lifts.
  - `view_3_range.png`: standing at the firing-line counter looking down the lanes.
  - `view_4_course.png`: from the doorway of the wellness suite looking along the course.
  - `view_5_rules_and_tailor.png`: a closer view with the rules board or the tailor's corner as the subject (your pick; say which).
- `contact_sheet.png`: the plan and the five views on one sheet, labelled.
- `README.md`, for the person who will build it from the kit in Unity:
  - each zone's pieces: which existing kit piece it is, or a new prop to model, with sizes in metres and where it stands on the plan (x from the left wall, z from the glass front);
  - the exact signage strings in Japanese with romanisation and English;
  - anything in the brief you changed and why, and anything that would not work with the kit;
  - count your image tries.
- `PROMPTS.md`: the prompts you used.

Run no git commands that change state. Hand back when done; Alex picks before anything is built.
