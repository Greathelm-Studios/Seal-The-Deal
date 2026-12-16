"""Firm sign-in stand for the Lobby reception: a lectern with a banner totem behind it.

Build:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/stand_signin.py --out ArtSource/Kit/build/Stand_SignIn.blend

Concept: concepts/Lobby/view_1_arrival.png (the two stands either side of the desk).
Pivot: the lectern's foot, centred, on the floor. Front (-Y here) is Unity +Z, the side players stand on.
Materials are named for the Unity kit materials they map to. The Accent_Cobalt faces are the firm colour: the Lobby
builder swaps that slot per firm and places the text, so one model serves both firms.
"""
import math

import bmesh
from modelkit import *

P = params(
    # ---- Lectern
    BASE_W=0.46, BASE_D=0.36, BASE_H=0.02,     # silver foot plate
    NECK_W=0.2, NECK_D=0.1,                    # pearl body
    TOP_W=0.56, TOP_D=0.40, TOP_T=0.03,        # writing top
    TOP_Z=1.0,                                 # writing top centre height (old stand's desk top: 1.0)
    TOP_TILT=15.0,                             # degrees, front edge down toward the reader
    LIP_T=0.012,                               # silver lip under the top
    STRIPE_W=0.04, STRIPE_INSET=0.12,          # firm-colour stripe on the body's front, inset from top and foot
    # ---- Banner totem behind the lectern
    BANNER_Y=0.6,                              # behind the lectern (old sign: 0.6)
    PLINTH_W=0.86, PLINTH_D=0.28, PLINTH_H=0.06,
    FRAME_W=0.78, FRAME_D=0.05, FRAME_H=2.3,   # silver frame panel. WHY 2.3: tops out under the 2.4 m ceiling coves'
                                               # sightline from the entrance while still over a standing player's head
    FRAME_R=0.12,                              # rounded top corners
    FACE_INSET=0.03,                           # pearl face sits this far in from the frame edge
    FACE_PROUD=0.006,                          # how far each face layer stands off the one under it
    FIRM_BOTTOM=0.35, FIRM_TOP=1.78,           # firm-colour field, heights above the floor
    EDGE=0.004,                                # small bevel on every hard edge
)

silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
firm = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.3)   # firm colour slot


def rounded_panel(w, d, h, r, arc=8):
    """A convex slab standing on z = 0, its two top corners rounded with radius r (front faces -Y).

    WHY an extruded outline, not a box unioned with two cylinders: the union leaves zero-area faces along the seams.
    """
    pts = [(-w / 2, 0.0), (w / 2, 0.0)]
    for cx, a0 in ((w / 2 - r, 0.0), (-w / 2 + r, 90.0)):
        for i in range(arc + 1):
            a = math.radians(a0 + 90.0 * i / arc)
            pts.append((cx + r * math.cos(a), h - r + r * math.sin(a)))
    bm = bmesh.new()
    front = [bm.verts.new((x, -d / 2, z)) for x, z in pts]
    back = [bm.verts.new((x, d / 2, z)) for x, z in pts]
    bm.faces.new(list(reversed(front)))
    bm.faces.new(back)
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((front[i], front[j], back[j], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


# ---- Lectern
base = box(P.BASE_W, P.BASE_D, P.BASE_H, base='bottom')
bevel(base, P.EDGE * 2)
lectern_base = part('Kit_SignIn_Lectern_Base', base, silver)

neck_h = P.TOP_Z - P.BASE_H
neck = box(P.NECK_W, P.NECK_D, neck_h, base='bottom'); move(neck, 0, 0, P.BASE_H)
bevel(neck, 0.03, segments=4)
stripe = box(P.STRIPE_W, P.FACE_PROUD, neck_h - 2 * P.STRIPE_INSET, base='bottom')
move(stripe, 0, -P.NECK_D / 2, P.BASE_H + P.STRIPE_INSET)
bevel(stripe, P.EDGE * 0.5, segments=1)
paint(neck, 0); paint(stripe, 1)
lectern_body = part('Kit_SignIn_Lectern_Body', join(neck, stripe), [pearl, firm])

top = box(P.TOP_W, P.TOP_D, P.TOP_T)
bevel(top, P.EDGE * 2, segments=2)
lip = box(P.TOP_W + 0.02, P.TOP_D + 0.02, P.LIP_T); move(lip, 0, 0, -(P.TOP_T + P.LIP_T) / 2)
bevel(lip, P.EDGE, segments=1)
paint(top, 0); paint(lip, 1)
desk = join(top, lip)
rotate(desk, P.TOP_TILT, 'X')                  # front (-Y) edge down
move(desk, 0, 0, P.TOP_Z + P.TOP_T / 2 + P.LIP_T)
lectern_top = part('Kit_SignIn_Lectern_Top', desk, [pearl, silver])

# ---- Banner
plinth = box(P.PLINTH_W, P.PLINTH_D, P.PLINTH_H, base='bottom')
bevel(plinth, P.EDGE * 2)
move(plinth, 0, P.BANNER_Y, 0)
banner_plinth = part('Kit_SignIn_Banner_Plinth', plinth, silver)

frame = rounded_panel(P.FRAME_W, P.FRAME_D, P.FRAME_H - P.PLINTH_H, P.FRAME_R)
bevel(frame, P.EDGE, segments=1)
move(frame, 0, P.BANNER_Y, P.PLINTH_H)
banner_frame = part('Kit_SignIn_Banner_Frame', frame, silver)

fw = P.FRAME_W - 2 * P.FACE_INSET
face = rounded_panel(fw, P.FACE_PROUD, P.FRAME_H - P.PLINTH_H - 2 * P.FACE_INSET, P.FRAME_R - P.FACE_INSET)
move(face, 0, P.BANNER_Y - P.FRAME_D / 2 - P.FACE_PROUD / 2, P.PLINTH_H + P.FACE_INSET)
field = box(fw, P.FACE_PROUD, P.FIRM_TOP - P.FIRM_BOTTOM, base='bottom')
move(field, 0, P.BANNER_Y - P.FRAME_D / 2 - P.FACE_PROUD * 1.5, P.FIRM_BOTTOM)
paint(face, 0); paint(field, 1)
banner_face = part('Kit_SignIn_Banner_Face', join(face, field), [pearl, firm], smooth=None)

# Box colliders: the stand blocks players and takes the interaction ray. WHY boxes, not hulls: cheap, and the stand's
# parts are near-rectangular anyway.
cols = [collider(p, kind='box') for p in (lectern_body, lectern_top, banner_frame, banner_plinth)]
stand = group('Stand_SignIn', lectern_base, lectern_body, lectern_top, banner_plinth, banner_frame, banner_face, *cols)

expect(lectern_base, size=(P.BASE_W, P.BASE_D, P.BASE_H))
expect(banner_frame, size=(P.FRAME_W, P.FRAME_D, P.FRAME_H - P.PLINTH_H))
