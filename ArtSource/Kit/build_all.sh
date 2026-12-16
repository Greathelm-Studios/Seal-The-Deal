#!/usr/bin/env bash
# Usage: ArtSource/Kit/build_all.sh <path to blender-modeling skill>
set -euo pipefail
SKILL="${1:?pass the blender-modeling skill folder}"
HERE="$(cd "$(dirname "$0")" && pwd)"
MDL="node $SKILL/scripts/mdl.mjs"
PIECES="Slab_4x4 Slab_2x4 Slab_4x2 Slab_2x2 Slab_Stairwell Wall_Solid_4m Wall_Solid_2m Window_4m Window_2m Column_Facade
Column_CornerL Column_CornerR Partition_Glass_4m Partition_Glass_2m Stair_Flight Stair_Column Stair_CagePanel Wall_Solid_4m_Cobalt
Wall_Solid_2m_Cobalt Wall_Solid_4m_PortalHead Wall_Door_4m_PortalHead Stair_Steps Stair_LockedDoor Ceiling_LightStrip
Wall_Return_2x2 Wall_Return_2x2_Cobalt Wall_Niche_4m Counter_Capsule_2m Cover_Block_2m Partition_Frost_4m Partition_Frost_2m
Stair_Straight_2m Ramp_2x4 Guard_Glass_4m Guard_Glass_2m Slab_4x4_LightLine Sign_Zone_L Sign_Zone_R Sign_Zone_C
Sign_Zone_H Sign_Zone_A Guard_Rail_4m Guard_Rail_2m Partition_Header_4m Partition_Header_2m Partition_Header_Curve_2x2
Carpet_Overlay_4x4 Ceiling_Grid_4x4 Logo_Aonagi Sign_LED_Reception Water_Wall Lift_Door_Frame_4m_1F Lift_Door_Frame_4m_RF
Lift_Door_Panel Lift_Shaft_Wall_4m Lift_Car Pool_Raised_8x4 Wall_Curtain_4m Ceiling_Beams_4x4 Ribbon_Floor_16m Ribbon_Ceiling_16m
Lightbox_Wall_Wave Lightbox_Wall_Logo Ceiling_Panel_4x4 Partition_Glass_Door_2m Stair_Straight_Half_2m
Partition_Fluted_4m Partition_Fluted_2m Partition_Louvre_4m Partition_Louvre_2m Pendant_Sphere"

for p in $PIECES; do
  $MDL build "$HERE/kit_pieces.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  # --watertight is off: panes, rails and slabs with holes are open by design at their joins.
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Aero office props and doors on the trim sheet (props_aero.py, trim/): build, trim unwrap, merge, check, export, verify.
AERO="Monitor_Flat PC_Tower Keyboard Workstation_Bench Chair_Task Chair_Pod Phone_Desk Doc_Tray Desk_Sculpt Desk_Reception
Storage_Low Copier Water_Server Umbrella_Stand Vending_Machine Slipper_Cabinet Planter_Box Light_Pendant_Linear
Column_Graphic Column_Graphic_Tall Door_Leaf Wall_Door_4m Wall_Door_2m"
bash "$HERE/trim/build_props.sh" "$SKILL" $AERO

# Lobby firm sign-in stand: its own script, plain kit materials (no trim sheet).
$MDL build "$HERE/stand_signin.py" --out "$HERE/build/Stand_SignIn.blend" > "$HERE/build/Stand_SignIn.build.log"
if $MDL check --blend "$HERE/build/Stand_SignIn.blend" > "$HERE/build/Stand_SignIn.check.log"; then echo "ok    Stand_SignIn"; else echo "FAIL  Stand_SignIn (build/Stand_SignIn.check.log)"; fi
$MDL export --blend "$HERE/build/Stand_SignIn.blend" --out "$HERE/export/Stand_SignIn" > /dev/null
$MDL verify --manifest "$HERE/export/Stand_SignIn/manifest.json" > "$HERE/build/Stand_SignIn.verify.log" || echo "VERIFY FAIL Stand_SignIn"

# Lobby seating and joinery: one script, one piece per PIECE, plain kit materials.
for p in Sofa_Lounge_2m Sofa_Lounge_Corner Table_Coffee Bench_Fitting Screen_Panel_2m Cabinet_File; do
  $MDL build "$HERE/lobby_furniture.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Lobby wall and ceiling detail: skirting, pilaster, cornice, coffer.
for p in Wall_Pilaster_Lobby Wall_Skirting_Lobby_4m Wall_Cornice_Lobby_4m Ceiling_Coffer_4x4; do
  $MDL build "$HERE/lobby_shell.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Tailor's corner props: suit rack, mirror frame, drawers, fitting plinth.
for p in Rack_Suits Mirror_Frame Drawers_Tailor Plinth_Fitting; do
  $MDL build "$HERE/lobby_tailor.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Range-room props and the hall's landmark plinth.
for p in Lockers_Range Cabinet_FirstAid Backstop_Panel Plinth_Landmark; do
  $MDL build "$HERE/lobby_props.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Wellness-suite course: the look of the platform, steps, slide bar and poster (the builder keeps the colliders).
for p in Course_Platform Course_Step_085 Course_Step_070 Course_Step_055 Course_Step_040 Course_Vault Course_SlideBar Poster_Stretching; do
  $MDL build "$HERE/lobby_course.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done

# Lobby sign bodies: hanging firm sign, rules board, room header plate, directory plate.
for p in Sign_Hanging_Firm Board_Rules Sign_Room_Header Sign_Directory Sign_Notice; do
  $MDL build "$HERE/lobby_signs.py" --out "$HERE/build/$p.blend" --set PIECE="$p" > "$HERE/build/$p.build.log"
  if $MDL check --blend "$HERE/build/$p.blend" > "$HERE/build/$p.check.log"; then echo "ok    $p"; else echo "FAIL  $p (build/$p.check.log)"; fi
  $MDL export --blend "$HERE/build/$p.blend" --out "$HERE/export/$p" > /dev/null
  $MDL verify --manifest "$HERE/export/$p/manifest.json" > "$HERE/build/$p.verify.log" || echo "VERIFY FAIL $p"
done
