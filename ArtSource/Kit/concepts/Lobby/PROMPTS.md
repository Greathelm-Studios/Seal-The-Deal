# Lobby concept prompts

**Status:** Target concepts for Alex to select · **Date:** 2026-11-22

Built-in image_gen, one generation per eye-level view.
The three attached Unity captures are style references, not edit targets.
The plan is a dimensioned diagram drawn from the placement schedule; the contact sheet assembles the delivered files.

## Shared prompt (prepended verbatim to every view prompt)

```text
Use case: stylized-concept.
Asset: one coherent environment concept view for Seal the Deal; a modestly stylised real-time Unity office, not a photograph, architectural luxury advertisement or arcade.
Reference images: the three office captures attached by the user are STYLE references only: the same pearl lacquer panels, fine navy panel joints, polished pale blue-white tiled floors, silver fittings, squat rounded pearl CRT computers, navy office chairs, restrained cobalt and cyan company graphics, green blade-leaf planters, floating rounded ceiling panels and bright cool directional daylight. Translate that kit to a ground-floor lobby, not the reference's atrium or staircase. A plaza and street outside, NOT sky clouds at floor level. No stairs, mezzanine, second storey, gym apparatus, neon, giant screens, floor light trails, water feature, bubbles or luxury marble.
Fixed architecture: one floor 48 metres wide east-west, 16 metres deep south-north, requested ceiling 4.5 metres. Full long south frontage is clear floor-to-ceiling glass with vertical mullions, horizontal rails only above 2.1 m or below 0.35 m. North is the opaque back wall. West security wing x0-12; centre reception x12-36; east wellness wing x36-48. Coordinates x east from west wall, z north from front glass. Security/reception divider is solid pearl at x12,z4-16. Reception/wellness divider is near-clear glass at x36,z4-16, frost ONLY below .35m and above 2.1m. Each divider leaves an unobstructed 4m opening at the south front, z0-4. Clear glass has no opaque waist-height band or horizontal rails across a standing person.
Central reception layout: tailor's glass nook x12-18,z8-12, open 2m entrance in its south face x14-16; full-height mirror against west wall, 1.6m diameter round low fitting plinth at (15,10), dark suit rail against the nook's opaque rear wall z12. Two 4m-wide silver lift landing bays at x12-16 and x16-20 on north wall, each ONE pair of silver doors. Long pearl desk 8m wide x20-28 at z13, height1.1m, cobalt band; dark-suited secretary at (24,14.5). Logo on back wall over desk: aqua open ring with a tiny red hanko dot in lower-right gap, with AONAGI and 青凪総合サービス株式会社; a small dot-matrix sign above. Cobalt sign-in lectern at (21,10.5), cyan at (29,10.5), tall matching narrow banners immediately behind each at z11.2, not in door approaches. Building directory at (30.8,15.8). Navy rules board 3m wide x32-35 at north wall z15.8, 1.8m high, lower edge .9m. Front waiting pockets x14-19 and x29-34,z2-5 hold two pearl benches, low planters, four loose navy task chairs, two pearl CRT monitors on two small loose drawer cabinets. Maintain a broad clear central approach x21-27 from street to desk. Tall white vending machine and water server against opaque west reception divider near z5-8, umbrella stand near south entrance. Dark-suited characters read crisply against the pale room.
Palette targets: pearl #F4F8F8, pale floor #DCE8EC, silver #C8D2D9, cobalt #244FB9 used sparingly, aqua #45BFC7, mist #A8BFD1, leaf #70AF59, red #C7473E only the hanko dot. Controlled floor gloss, fine tile joints, bright sun and cool shadows as the captures, readable highlights not blown white.
Camera: horizontal 16:9 image, requested 1600x900, camera optical centre exactly 1.65m above floor. Upright straight verticals, grounded human-scale perspective; no aerial, cutaway, dollhouse or fisheye. No overlay captions, camera weapon, HUD, watermark or editorial dimension arrows. Production lettering uses Japanese primary / English secondary; do not add invented slogans.
```

## Try 1 — view_1_arrival.png

```text
Camera at (24,1.2), looking due north toward (24,13), level 1.65m, wide 24mm equivalent. Arrival just inside central glass entry. Make the long reception desk, secretary, AONAGI open-ring and red dot, and compact LED sign the focal point. Text: "受付" / "RECEPTION", "AONAGI", "青凪総合サービス株式会社", LED "ようこそ AONAGI へ". Two lifts read at rear-left behind the desk's left part; tailor nook farther left, directory and navy rules board rear-right; cobalt and cyan sign-in stands flank the desk. Benches, a CRT on a low cabinet, loose chairs and planters appear in foreground side pockets while the central route stays empty. Show the right clear partition and a glimpse of the staff movement room. The solid left divider has "警備訓練室" / "SECURITY TRAINING" at its front opening. Only a few dark-suited people for scale, not crowds.
```

## Try 2 — view_2_reception_wide.png

```text
Camera at (34,2), looking northwest toward (18,13), level 1.65m, wide 22-24mm equivalent. Diagonal across reception from its front-right corner. Show the entire depth to the tailor's corner and both silver lift bays, with the desk and secretary at right mid-background, AONAGI logo above, cobalt and cyan firm stands correctly either side. Tailor glass nook on rear-left contains full-height mirror, round low fitting plinth and hanging dark suits, legible "仕立て" / "TAILOR". The long south glass front and plaza are along the LEFT foreground edge in this orientation. Tall vending machine, water server sit against opaque west divider beyond a bench waiting pocket. Low cabinet with pearl CRT and loose navy task chairs in the near waiting pocket. No movement course visible through the opaque security wall, no extra staircase.
```

## Try 3 — view_3_range.png

```text
Camera at (6,2.6), looking due north down the security wing, level1.65m, 24mm equivalent. A 12m-wide by16m-deep corporate security training office. Pearl waist-high firing counter 8m long across x2-10,z3.5 with two clean flat-colour low-poly pistols and two rifles laid on its top; four modular rounded 2m counter sections, silver base. Three lanes marked with subtle navy inlays on pale floor running north, no glowing lights. Show three distinct full-height dark business-suit body targets at distances measured from the NORTH counter edge z4: left lane target at (2.75,7) labelled "3 m", centre at (6,10) "6 m", right at (9.25,13) "9 m". One additional dark-suited sliding target at (6,13) on a low lateral rail x5-7; clearly distinguish the fourth target from the three static ones. Pale sound-absorbing backstop against north wall z15.65, white walls make silhouettes visible. Slim lockers along opaque west wall near entrance, white first-aid cabinet on west wall and a visitor-badge notice reading "来訪者証を着用してください" / "VISITOR BADGES REQUIRED". Header "警備訓練室" / "SECURITY TRAINING". Sun enters from the glass front BEHIND camera. Solid white east wall separates the room from reception. Restrained security-office fit-out, no shooting arcade, no glowing target rings, no gore and no person firing.
```

## Try 4 — view_4_course.png

```text
Camera at (37.8,1.8), looking northeast toward (43.5,10), level1.65m, wide22mm equivalent. View from the south-west doorway into a 12x16m corporate wellness and fire-drill room. Make the U-shaped route spatially readable: start near (39,3), follow inlaid cyan arrows north along west leg x39 through two real pearl office desks 1.6x.8m height .74m at z5 and7 to vault, a white 2x.6x1.1m cover block at z9 to climb, then a low silver slide bar spanning2m at z11 with its underside .75m. Rear turn goes east toward x45, passing a 2m-wide 4m-run 1:4 white ramp at x42,z10-14 rising north to a 1m-high platform x41-45,z14-16; arrows turn right across the platform then south onto a return leg of five distinct squat stepping blocks at x45.5,z12,9.8,7.6,5.4,3.2 with visible floor-level gaps, eventually back toward the entrance. These are desks, staff drill equipment and service plinths, not colourful gym toys or a parkour arena. Near-clear glass wall on LEFT separates reception; no frost or bars through standing figures; glimpses of reception desk beyond. Slipper cabinet at doorway against opaque front return, stretching instruction poster on east opaque wall. Sign "健康増進室" / "WELLNESS SUITE"; small label "避難訓練ルート" / "FIRE-DRILL ROUTE". Daylit pale finishes match references, dark suit character for scale, no sportswear.
```

## Try 5 — view_5_rules_and_tailor.png

```text
Selected close subject: TAILOR'S CORNER, not rules board. Camera at (17.5,6.5), looking northwest toward (14.5,10.5), optical centre1.65m, normal-wide32mm equivalent. Close view of rear-left 6x4m glass-walled reception nook x12-18,z8-12. Open 2m south entrance x14-16, truly clear glass across body height, silver perimeter/navy vertical mullions, frost only at bottom .35m and above2.1m, no crossbar in front of suit. Full-height mirror 1.2m wide by2.2m high fixed against opaque west wall x12.2 at z10.5; 1.6m diameter low .15m pearl circular fitting plinth at(15,10). One dark-suited employee stands on the plinth, naturally reflected once in mirror. Rail of three spare dark business suits on hangers against nook's north opaque wall z12, matching pearl compact drawer unit, discrete small wall sign "仕立て" / "TAILOR" and "身だしなみを整えましょう" / "PLEASE CHECK YOUR APPEARANCE". Two lift bays can be glimpsed just outside the nook to the right, but main subject is outfit-changing corner. A corporate tailor service, no retail mannequins, magic portal, clothing store checkout or fashion catwalk. Mirror reflection must be physically plausible, no repeated people.
```

## Shared prompt change for tries 2–5

The shared prompt above is the exact prefix for try 1.
For tries 2, 3, 4 and 5, the following sentence was inserted immediately after `not in door approaches.` in that prefix:

```text
These are competing LAW FIRM sign-in stands, NOT visitor/staff registration: cobalt banner 'ASHCOMBE & PRYCE', cyan banner 'HALLORAN VOSS'; each headed '法律事務所' with smaller 'FIRM SIGN-IN'.
```

## Try 3 result

The image tool rejected the armed range request under its violence filter and returned no image.
The prompt was not retried.
An unarmed alternative requires Alex's answer; no substitute has been authorised.

## Try 6 — arrival banner correction

Edit target: the native output from try 1.

```text
Use case: text-localization. Edit ONLY the two sign-in banner graphics in the supplied lobby concept. Preserve the image composition, architecture, camera, room, lighting, secretary, desk, surrounding AONAGI graphics, all props and near-clear glass.
The left cobalt stand and its tall banner are for the law firm ASHCOMBE & PRYCE: replace the current visitor registration labels with Japanese heading "法律事務所", smaller English "FIRM SIGN-IN", and large exact name "ASHCOMBE & PRYCE".
The right cyan stand and its tall banner are for the law firm HALLORAN VOSS: replace the current staff registration labels with the same heading "法律事務所", smaller English "FIRM SIGN-IN", and large exact name "HALLORAN VOSS".
Retain cobalt and cyan identities, each lectern and banner silhouette and positions; no new objects, no other text changes, no editorial overlay.
```

## Try 7 — wellness equipment correction

Edit target: the native output from try 4.

```text
Use case: precise-object-edit. Target: the supplied AONAGI corporate wellness-room concept. Preserve composition, camera, pale office finishes, daylight, glass wall, reception visible beyond, signs, person, ramp and platform, and five stepping blocks.
Change ONLY this equipment: lower the upside-down U-shaped silver slide bar at the far left course leg, behind the white cover block. Its horizontal tube's UNDERSIDE must be 0.75 metres above the floor, visibly much LOWER than the 1.1m-high white block in front of it. It is for sliding UNDER, not a standing-height handrail. Keep it 2 metres wide and planted on two short legs on the floor.
Remove the two navy task chairs at the two vaulting desks and remove the CRT computers, binders, paper cups and other desktop clutter on those two desks, leaving two clear plain pearl office desks ready to vault. Preserve the two desks and drawer pedestals themselves. Do not remove the CRT furniture in the reception on the other side of glass.
No new objects, no other changes, no added overlay labels.
```

## Selection and non-generative formatting

Seven image-tool calls: six successful images, one refusal, four selected final images.
Selected outputs are tries 6, 2, 7 and 5, respectively, for views 1, 2, 4 and 5.
The range slot remains unavailable.
Native source paths are listed in `selected_sources.json`.
`build_review.ps1` draws the dimensioned plan, resamples selected views once to 1600 × 900 and assembles the labelled contact sheet.
The notice in the range slot is a delivery-status card, not an eye-level concept image or another image-generation try.


