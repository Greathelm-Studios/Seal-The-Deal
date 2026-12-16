# AONAGI ground-floor lobby concepts

**Status:** Target concept for Alex to select; armed range view unavailable after image-tool refusal.

**Last updated:** 2026-11-22.

The lobby has a pale central reception, an opaque security-training wing on the left and a visible staff drill course behind clear glass on the right.

Nothing in this folder builds or changes Unity content.

## Review

- [Contact sheet](contact_sheet.png): dimensioned plan and five labelled view slots; the range slot explicitly records the missing view.
- [Plan](plan.png): 2560 × 1536, north at the top, faint 4 m grid; placement master for the entire 48 × 16 m room.
- [Arrival](view_1_arrival.png): reception, secretary, landlord mark and competing firms' sign-in stands.
- [Reception wide](view_2_reception_wide.png): diagonal across waiting furniture to tailor and lifts.
- [Range status notice](view_3_range.png): the armed image request was rejected by the image tool's violence filter; no scene image was returned and no substitute has been approved.
- [Wellness course](view_4_course.png): office vault desks, climb block, slide bar, ramp and stepping return.
- [Tailor close-up](view_5_rules_and_tailor.png): **view 5's selected subject is the tailor's corner**.
- [Prompts](PROMPTS.md), [selected image sources](selected_sources.json) and [drawing / assembly script](build_review.ps1).

The four delivered perspective images are 1600 × 900 PNGs.

All five camera specifications use an eye height of 1.65 m; a generated perspective cannot independently certify that height or an exact lens.

The [request](REQUEST.md), [Japanese Aero decision](../Japanese_Aero/DECISION.md) and [kit catalogue](../../README.md) define the brief and finish references.

The three user-supplied Unity captures are visual references: pearl panels, fine navy joints, silver framing, pale reflective tiles, squat pearl CRTs, green planters and strong cool daylight.

The ground-floor glass looks onto a plaza and street, rather than the upper-floor clouds in those captures.

## Coordinate and assembly conventions

All dimensions below are metres, expressed as width × depth × height unless an axis is named.

Plan x increases from the left/west wall, 0–48; plan z increases from the front/south glass, 0–16; y is height above the finished floor.

Object positions are footprint centres, not the existing kit's snap pivots; use the kit's documented front-left pivot when placing structural pieces.

To use the catalogue's inward −Z convention, a convenient assembly transform is Unity `(X,Y,Z) = (plan x, y, −plan z)`, rotating the pieces to face their room.

The plan controls positions, openings and distances; the renders communicate the finish and are not dimensioned models.

### Shared shell and finishes

| Part | Existing piece or new work | Size and placement |
|---|---|---|
| Floor | Existing `Slab_4x4` | 48 cells: 12 across × 4 deep; each 4 × 4 × 0.20; floor top y0. |
| Opaque perimeter | Existing `Wall_Solid_4m`, with 2 m infills where needed | 4 / 2 m runs × 0.20 deep × 4.30 high along north z16 and side walls x0, x48; lift frames replace two north bays. |
| South glass | Existing `Wall_Curtain_4m`, adapted entry | 4 m bays × 0.20 deep × 4.30 high along z0; central 4 m opening x22–26 is an open entry in the concept, not a specified automatic-door mechanism. |
| Façade columns | Existing façade/corner columns | Existing 0.4 m-wide section at 4 m bay joints; use inside corner variants at ends; keep extra columns out of the room. |
| Security divider | Existing `Wall_Solid_4m` ×3 | x12, z4–16; 12 m continuous opaque run, 0.20 thick; leave z0–4 completely open. |
| Wellness divider | Existing `Partition_Header_4m` ×3, clear glass finish | x36, z4–16, 0.10 thick, existing header to 4.30; leave z0–4 completely open. |
| Height extension | **New head infill / glazed head variant** | 0.20 high from y4.30–4.50; pearl above opaque walls, clear glazed extension at façade. Do not stretch every wall or leave an unexplained gap. |
| Ceiling | Existing ceiling panel/grid family | `Ceiling_Panel_4x4` floating 3.6 m panel per selected 4 m cell; flush `Ceiling_Grid_4x4` at walls; underside of main ceiling y4.50. Ceiling arrangement is schematic in the renders. |
| Lighting | Existing `Ceiling_LightStrip`, floating panel coves | Existing 1.50 × 0.20 × 0.04 strips, menu-authored after selection; preserve directional daylight and controlled shadows from the references. No lighting runtime is specified. |
| Pale finishes | Existing material families | Decision targets: pearl `#F4F8F8`, floor `#DCE8EC`, silver `#C8D2D9`, cobalt `#244FB9`, aqua `#45BFC7`, mist `#A8BFD1`, leaf `#70AF59`; red `#C7473E` only the hanko dot. |

Use a near-clear sight band from y0.35 to 2.10 throughout the lobby, with no opaque crossbar through a standing figure.

The catalogue records later glass frost beginning at 1.1 m and changing palette/gloss passes; **this request and its linked decision take precedence for this proposal**, rather than blindly cloning a later frosted partition material.

Do not put `Partition_Louvre` or full-height `Partition_Fluted` on the wellness viewing wall.

### Left wing: security training, x0–12

| Plan key | Existing piece or new prop | Size, position and orientation |
|---|---|---|
| R1 counter | Existing `Counter_Capsule_2m` ×4 | Each 2 × 1 × 1.10; centres (3,3.5), (5,3.5), (7,3.5), (9,3.5). Entire firing counter spans x2–10; target distances begin at its north edge z4. |
| R1 weapons | Existing approved weapon meshes, proposed placement only | Two pistol placements centred x3 and5, two rifles x7 and9, all z3.5, resting on y1.10. Use each source model's actual bounds; allow 0.40 × 0.20 m pistol pads and 1.0 × 0.25 m rifle pads, not rescaled weapon envelopes. |
| R2 lockers | **New security locker bank** | 2.4 along z × 0.6 along x × 1.80 high; centre (0.4,2.3), backed against opaque west wall, facing east. |
| R3 first aid | **New wall cabinet** | 0.60 along z × 0.12 projection × 0.70 high; centre (0.13,5.8), lower edge y1.10, on west wall. |
| R4 badge notice | **New decal / printed plate** using existing sign workflow | 0.60 along z × 0.45 high, projection ≤0.01; centre (0.12,4.6), lower edge y1.45. |
| R5 floor lanes | **New inlay graphic** using existing decal workflow | Three 2 m-wide lanes centred x2.75,6,9.25, from z4 to14.9; 25 mm inlaid strokes, no raised rails. |
| R5 fixed targets | **New inert dark-suit practice target prop** ×3 | Proposed 0.60 wide × 0.20 deep × 1.75 high, low 0.60 × 0.40 base; centres (2.75,7), (6,10), (9.25,13). Distances from z4 are exactly 3,6,9 m; no live characters stand downrange. |
| R6 moving target | Same **new practice target**, plus new track | Target centre (6,13); 2 m lateral track x5–7 at z13, 0.12 deep × 0.08 high. Travel/speed and hit behaviour remain future gameplay decisions. |
| R7 backstop | **New acoustic wall lining** | 11 × 0.30 × 2.60; centre (6,15.65), fixed to opaque rear wall, pale enough for dark targets to read. It is a visual concept, not a real ballistic safety design. |

The plan retains all requested range items; the unavailable image is clearly identified instead of being replaced without approval.

### Centre: reception, x12–36

| Plan key | Existing piece or new prop | Size, position and orientation |
|---|---|---|
| C1 desk | Existing `Desk_Reception` ×2; **new joined cap / cobalt band** | Each 4 × 0.90 × 1.10, centres (22,13) and (26,13), faces south. Overall 8 m span x20–28; a new visual cap removes the duplicate end-block seam, without silently scaling one desk. |
| C2 secretary | Existing dark business-suit character, proposed role | Standing centre (24,14.3); reserve 0.70 × 0.70 m standing area and keep a rear passage. No NPC logic or animation is part of this concept. |
| C3 landlord mark | Existing `Logo_Aonagi`, retypeset company decal | Existing ring Ø0.40, 0.028 stroke, red dot Ø0.05; centre x24 on north wall z15.88 at y2.75; adjacent company wordmark can occupy a 3.0 × 0.50 panel. A larger apparent ring in renders is a concept exaggeration. |
| C3 LED | Existing `Sign_LED_Reception` | 1.20 × 0.06 × 0.18; centre x24, z15.88, y3.55. Text is specified below; not a large screen. |
| Lift 1 / 2 | Existing `Lift_Door_Frame_4m_1F` and `Lift_Door_Panel` | Landing bays x12–16 and16–20 at z16; two pairs of leaves total. Existing centred openings are 1.40 wide × 2.20 high; each leaf 0.75 × 0.04 × 2.25. Use actual imported frame bounds; catalogue and approved lift sheet differ on 4.3 / 4.5 m frame height. |
| C4 firm A | **New lectern and banner**, existing sign/decal method | Lectern 0.65 × 0.50 × 1.10 at (21,10.5); banner 0.90 × 0.08 × 2.40 at (21,11.2). Cobalt, Ashcombe & Pryce. |
| C5 firm B | Same **new lectern and banner** | At (29,10.5) and (29,11.2), cyan, Halloran Voss. They identify competing firms, not visitor versus staff registration. |
| C6 directory | **New wall plate / decal** | 1.20 wide × 0.06 deep × 1.80 high; centre (30.8,15.82), lower edge y0.90; faces south. |
| C7 rules board | **New navy notice board** | Exactly 3.0 wide × 0.06 deep × 1.80 high; centre (33.5,15.82), lower edge y0.90, faces south; six short lines below. Keep its approach empty. |
| C8 nook shell | Existing glass/header and solid wall pieces | Footprint x12–18,z8–12, 6 × 4 m. West side uses existing opaque divider; north wall z12 is solid; east face x18 and south returns are clear glass. South entrance x14–16 is 2 m wide and fully open. Glass/header pieces need 2 m infills; north run is 4 + 2 m. |
| C8 mirror | **New mirror prop / existing mirror shader approach** | 1.20 along z × 0.05 deep × 2.20 high, against west wall at (12.18,10.2), bottom y0.10; no mirror technology is chosen by this image proposal. |
| C8 plinth | **New low fitting plinth** | Ø1.60 × 0.15 high at (15,10); softly rounded pearl/silver base, not a portal. |
| C8 suit rail | **New wall rail with three suit garments** | 2.0 wide × 0.40 deep × 1.70 overall; centre (16.5,11.65), backed by opaque nook north wall. No tall clothes rail against clear viewing glass. |
| C8 drawers | **New small cabinet variant**, matching bench pedestal | 0.40 × 0.55 × 0.60 at (17.45,9), fixed dressing. |
| C9 benches | **New corporate waiting bench** ×2 | Each 3.20 × 0.65 × 0.85 overall, seat y0.46; centres (16.3,2.2), (31.7,2.2), facing north. The catalogue has chairs and desks, not this long bench. |
| C10 planters | Existing `Planter_Box` ×4 | Pot 1.0 × 0.45 × 0.55; centres (14.2,4.2), (18.4,4.2), (29.8,4.2), (34,4.2). Select short leaf clusters, target overall ≤1.10, to keep waiting cover low; do not change an authored prefab without selection. |
| C11 loose chairs | Existing `Chair_Task` ×4 | Centres (16,4.5), (18,5.5), (30,5.5), (32,4.5); reserve about 0.65 × 0.65 footprint each, existing seat y0.47; use actual imported model bounds for collision. |
| C12 loose cabinets | **New carryable small-cabinet variant** ×2 | 0.40 × 0.55 × 0.60, centres (18.4,3), (29.6,3). The 1.60 m `Storage_Low` is fixed in current kit setup and is not silently made throwable. |
| C12 loose CRTs | Existing `Monitor_Flat` ×2 | Current pearl CRT size 0.55 × 0.36 × 0.46, same two centres as cabinets, foot y0.60; name is historical, not an instruction to use LCDs. |
| C13 vending | Existing `Vending_Machine` | Nominal 0.90 wide × 0.65 deep × 1.80 high; centre (12.55,7), turned to face east against opaque security divider. |
| C14 water | Existing `Water_Server` | 0.35 × 0.35 × 1.35 including bottle, centre (12.4,5.5), backed against opaque security divider. |
| C15 umbrellas | Existing `Umbrella_Stand` | 0.22 × 0.22 × 0.55, umbrellas up to 1.0 total; centre (13.2,0.6), outside the wing threshold. |

The waiting-area loose set is **eight items**: four chairs, two CRTs and two small cabinets.

The secretary, benches, plants and service machines are fixed concept dressing, not an unbounded loose-prop population.

### Right wing: wellness suite, x36–48

| Plan key | Existing piece or new prop | Size, position and orientation |
|---|---|---|
| W1 vault desks | Existing `Desk_Sculpt` ×2 | 1.60 × 0.80 × 0.74 at (39,4.6), (39,6.4); no chairs or desktop clutter on the route. |
| W2 climb cover | Existing `Cover_Block_2m` | 2.0 × 0.60 × 1.10 at (39,8); fixed pale cover, long axis x. |
| W3 slide | **New low training bar** | 2.0 clear width, 0.05 tube; underside y0.75, top y0.80; centre (39,9.5), two low legs. The static image does not establish player slide clearance. |
| W4 ramp | Existing `Ramp_2x4` | 2.0 wide × 4.0 run, rise1.0; x42–44,z10–14, rises north. A short inlaid turn after the bar joins the ramp's south foot. |
| W5 platform | **New platform mesh**, finish from kit | 4.0 × 2.0 × 1.0, centre (43,15), x41–45,z14–16; top y1.0. A slab alone is only 0.20 thick and does not provide this solid 1 m envelope. |
| W6 steps | **New stepping plinth family** ×5 | Each 1.40 × 1.40; centres x45.5, z13.1 /10.9 /8.7 /6.5 /4.3; heights0.85 /0.70 /0.55 /0.40 /0.25. Clear gaps between blocks0.80; gap from platform to first block0.20. No floor pits. |
| W7 slippers | Existing `Slipper_Cabinet` | 0.90 × 0.35 × 0.70 at (36.8,4.35), faces south by the open doorway. Low cabinet stays beside the clear opening; it does not span it. |
| W8 stretch | **New instructional typesetting / line diagram** | 1.20 along z × 0.02 projection × 1.80 high; centre (47.9,7.5), lower edge y1.0, on opaque east wall. The image's person drawings are only concept placeholders. |
| W9 route | **New inlay graphic**, existing decal workflow | 0.12–0.20 wide aqua strokes, flat arrows: north through desks/block/bar; east to ramp foot; north up ramp; east across platform; south over steps; west to start. No emissive floor trail. |

Obstacle sizes and gaps are proposed geometry, not observed movement validation or a new gameplay tuning decision.

## Exact signage master

Typeset real signs from these UTF-8 strings, not by tracing generated text.

Use the project's existing **M PLUS 1** for Japanese and **Michroma** for Latin, with Japanese primary and English secondary; romanisation is reference copy for the builder.

| Application | Exact Japanese | Romanisation | Exact English |
|---|---|---|---|
| Company | 青凪総合サービス株式会社 | Aonagi Sōgō Sābisu Kabushiki-gaisha | AONAGI |
| Desk / directory | 受付 | Uketsuke | RECEPTION |
| LED | ようこそ AONAGI へ | Yōkoso AONAGI e | WELCOME TO AONAGI |
| Left wing | 警備訓練室 | Keibi kunren-shitsu | SECURITY TRAINING |
| Right wing | 健康増進室 | Kenkō zōshin-shitsu | WELLNESS SUITE |
| Tailor | 仕立て | Shitate | TAILOR |
| Tailor reminder | 身だしなみを整えましょう | Midashinami o totonoemashō | PLEASE CHECK YOUR APPEARANCE |
| Directory title | 館内案内 | Kannai annai | BUILDING DIRECTORY |
| Lift | エレベーター | Erebētā | LIFTS |
| Rules title | 社内規程 | Shanai kitei | HOUSE RULES |
| Both firm stands | 法律事務所受付 | Hōritsu jimusho uketsuke | FIRM SIGN-IN |
| Cobalt firm | アシュコム＆プライス | Ashukomu ando Puraisu | ASHCOMBE & PRYCE |
| Cyan firm | ハロラン・ヴォス | Haroran Vosu | HALLORAN VOSS |
| Badge notice | 来訪者証を着用してください | Raihōshashō o chakuyō shite kudasai | VISITOR BADGES REQUIRED |
| First aid | 救急箱 | Kyūkyūbako | FIRST AID |
| Lockers | ロッカー | Rokkā | LOCKERS |
| Course arrows | 避難訓練ルート | Hinan kunren rūto | FIRE-DRILL ROUTE |
| Stretch poster | ストレッチング | Sutorecchingu | STRETCHING |
| Slipper cabinet | スリッパ | Surippa | SLIPPERS |
| Water server | 飲料水 | Inryōsui | DRINKING WATER |
| Umbrellas | 傘立て | Kasatate | UMBRELLAS |
| Vending | お飲み物 | Onomimono | DRINKS |

Directory entries, in order: `受付 / RECEPTION`, `エレベーター / LIFTS`, `仕立て / TAILOR`, `警備訓練室 / SECURITY TRAINING`, `健康増進室 / WELLNESS SUITE`.

Lane labels are exactly `3 m`, `6 m`, `9 m`; mark the moving rail `移動標的 / MOVING TARGET` (Idō hyōteki).

The illustrated rules board uses these six short corporate notices as **placeholder sign copy**, not an agreed list of configurable match rules:

| Exact Japanese | Romanisation | English |
|---|---|---|
| 来訪者証を着用 | Raihōshashō o chakuyō | WEAR YOUR VISITOR BADGE |
| 通路を確保 | Tsūro o kakuho | KEEP ROUTES CLEAR |
| 備品は大切に | Bihin wa taisetsu ni | TREAT EQUIPMENT WITH CARE |
| 訓練後は元の位置へ | Kunren-go wa moto no ichi e | RETURN EQUIPMENT AFTER TRAINING |
| 身だしなみを整える | Midashinami o totonoeru | CHECK YOUR APPEARANCE |
| 開始の案内は受付で | Kaishi no annai wa uketsuke de | ASK RECEPTION ABOUT THE START |

The six lines are visual composition only; what the host can edit and how those values affect a match still requires the team's design decision.

## Changes, kit gaps and limits

1. **Tailor moved forward within the back-left area:** its north wall is z12, leaving a 4 m-deep lift-approach strip at z12–16; its east side leaves a roughly2 m passage to the left of the desk. A nook occupying the absolute north-west corner would conflict with the two 4 m lift bays beside a centred reception desk.
2. **4.5 m clear ceiling needs new work:** the catalogue's ordinary pieces reach4.3 m under a4.5 m floor-to-floor stack. This concept preserves the requested4.5 m clear height and identifies0.2 m head infills. If the lobby must share the exact kit floor-to-floor stack, choose4.3 m clear instead; do not quietly change that dimension.
3. **Lift doors are not complete shafts:** the room plan stops at the north landing wall. Each existing car needs about3.7 ×3.55 m and a4 m shaft cell **beyond** z16; that service volume is outside the48 ×16 m public room. A whole-building footprint strictly limited to48 ×16 m cannot accommodate these rear shafts without revising the layout.
4. **4 m wing openings are omitted bays:** `Wall_Door_4m` has a1.2 m opening, not4 m. No ordinary door prefab is scaled into a4 m portal. The tailor's2 m open entry is likewise a missing partition segment, not the1.2 m glass door.
5. **Ground-floor glazing needs its own entry/collision decision:** the kit catalogue records window panes without colliders and glass partitions with them. A street-facing lobby enclosure must not inherit those settings by assumption. This proposal does not change collision, projectiles or netcode.
6. **Reception gunfire conflicts with current recorded behaviour:** the brief allows players to fight here; [INTEGRATION.md](../../../../docs/systems/INTEGRATION.md) and the November13 integration decision prohibit reception firing. The brief governs this visual proposal; existing docs/runtime remain authoritative for the shipped behaviour until the team agrees a change.
7. **Loose cabinets are a new prop variant:** current `Storage_Low` is fixed. The proposal identifies small carryable drawers instead of silently changing that asset or increasing a whole floor's prop population.
8. **Perspective limitations:** generated views compress the plan, exaggerate the landlord mark and banner/ceiling forms, and vary small printed glyphs. Use the plan/schedule for dimensions and the signage master for lettering. The course's initial high slide bar and cluttered desks were corrected in a separate image edit. No image proves vault, slide, jump, shooting, sightline or multiplayer behaviour.
9. **Image-tool refusal:** try3 returned a violence-filter rejection with no image. The missing armed range view is not represented as completed; an unarmed alternative was offered to Alex and awaits a reply.

The [kit catalogue](../../README.md) also contains historical statements naming deleted backup scenes and older layouts; use its piece envelopes and the current linked decision, not those stale scene-build instructions, for this proposal.

Concept renders are for review only, not new poster textures to import into the office.

Production poster art still follows the project's existing external-wallpaper restriction; build the stretch instructions as deliberate typesetting/line art after selection, not a crop of these generated renders.

No runtime architecture, gameplay scripts, authored assets, system docs, boards or git state were changed.

AgentHub and Scribe tools were not available in this session; all authored files stay within the requested folder.

## Image tries

**7 image-tool calls: 6 returned images, 1 returned no image; 4 selected final views.**

| Try | Result | Selection |
|---|---|---|
| 1 | Arrival | Superseded by6: banners incorrectly read visitor/staff. |
| 2 | Reception wide | Selected. |
| 3 | Armed range | Rejected by image tool; no output. |
| 4 | Wellness course | Superseded by7: high slide bar and desk clutter. |
| 5 | Tailor close-up | Selected. |
| 6 | Arrival banner correction | Selected. |
| 7 | Lower slide bar and clear vault desks | Selected. |

The plan and contact sheet are deterministic diagram/assembly outputs, not additional image-generation tries.

Selected native outputs are1672 ×941 and are resampled once to1600 ×900 with high-quality bicubic filtering; the tiny aspect adjustment is formatting, not a measured camera correction.

## Validation record

The generated arrival, wide, wellness and tailor images were visually reviewed in the tool results; the banner and slide-bar defects prompted the targeted edits above.

The saved plan was opened and reviewed for room proportions, zone widths, every requested item, labels and open wing thresholds.

Run the local diagram/assembly command from the repository root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ArtSource/Kit/concepts/Lobby/build_review.ps1
```

The switch is process-local and does not change the machine's execution policy.

The assembly command above completed with exit code0.

Opened the saved contact sheet and confirmed the full plan, all five labelled slots, all four concept views, the range status notice and the build notes are visible without cropping.

Static file inspection used these PowerShell commands from the repository root:

```powershell
Add-Type -AssemblyName System.Drawing
$lobbyDir = Join-Path (Get-Location) 'ArtSource/Kit/concepts/Lobby'
Get-ChildItem -LiteralPath $lobbyDir -Filter '*.png' | ForEach-Object {
    $lobbyImage = [System.Drawing.Image]::FromFile($_.FullName)
    '{0}: {1} x {2}' -f $_.Name, $lobbyImage.Width, $lobbyImage.Height
    $lobbyImage.Dispose()
}
$lobbyGuide = Get-Content -Raw -Encoding UTF8 -LiteralPath (
    Join-Path $lobbyDir 'README.md')
$lobbyLinks = [regex]::Matches($lobbyGuide, '\]\(([^)]+)\)')
$lobbyMissing = @($lobbyLinks | Where-Object {
    -not (Test-Path -LiteralPath (Join-Path $lobbyDir $_.Groups[1].Value))
})
'README links: {0}; missing: {1}' -f $lobbyLinks.Count,$lobbyMissing.Count
```

Results: all7 PNGs decoded; plan2560 ×1536; contact sheet2400 ×3910; four perspective views and one explicit status notice each1600 ×900; README links15, missing0.

These are document/image checks, not automated test work or Unity/Play Mode validation.

Next: Alex selects the concept and resolves the armed-range image slot before any Unity build.
