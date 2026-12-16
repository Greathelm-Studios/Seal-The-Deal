"""Lobby range-room props and the hall's landmark plinth: more pieces that were plain boxes in the Lobby builder.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_props.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Lockers_Range, Cabinet_FirstAid, Backstop_Panel, Plinth_Landmark.
Pivot: on the floor (the cabinet: its underside), centred. Front (-Y here) is Unity +Z, the side the room sees.
Every piece is symmetric in X, so the X flip on export does not matter.
"""
from modelkit import *

P = params(
    PIECE='Lockers_Range',
    EDGE=0.006,
    # ---- Lockers (old box: 2.4 long, 0.6 deep, 1.8 high)
    LOCK_W=2.4, LOCK_D=0.6, LOCK_H=1.8, LOCK_DOORS=6, LOCK_PLINTH=0.1, LOCK_PLINTH_IN=0.04, LOCK_CAP=0.03,
    LOCK_DOOR_T=0.015, LOCK_GAP=0.012, LOCK_VENTS=4, LOCK_VENT_W=0.22, LOCK_VENT_H=0.012, LOCK_VENT_STEP=0.035,
    LOCK_HANDLE_W=0.02, LOCK_HANDLE_H=0.14, LOCK_HANDLE_OUT=0.02, LOCK_PLATE=0.06,
    # ---- First aid cabinet (old box: 0.6 wide, 0.7 high, 0.12 deep)
    AID_W=0.6, AID_H=0.7, AID_D=0.14, AID_DOOR_T=0.014, AID_DOOR_IN=0.03, AID_SEAM=0.006,
    AID_TILE=0.28, AID_TILE_UP=0.62,           # aqua emblem tile and how far up the door its centre sits (share)
    AID_CROSS=0.19, AID_CROSS_BAR=0.06, AID_PROUD=0.006,
    AID_HINGE_R=0.011, AID_HINGE_H=0.07, AID_HINGE_IN=0.1,
    AID_GRIP_H=0.12, AID_GRIP_OUT=0.024, AID_GRIP_IN=0.055,
    AID_BLADE=0.22, AID_BLADE_T=0.016, AID_BLADE_UP=0.1, AID_BLADE_OFF=0.05,   # the flag sign over the cabinet
    AID_BLADE_CROSS=0.13, AID_BLADE_BAR=0.042,
    # ---- Backstop panel (old box: 11.4 long in all, 0.3 thick, 2.6 high; six of these)
    STOP_W=1.9, STOP_D=0.3, STOP_H=2.6, STOP_POST=0.08, STOP_PLINTH=0.12, STOP_SLATS=6, STOP_SLAT_T=0.06, STOP_SLAT_TILT=14.0,
    STOP_BACK_T=0.06,
    # ---- Landmark plinth (old box: 1.8 x 1.8 x 0.4; planters stand on its top, so the top stays at 0.4)
    MARK_W=1.8, MARK_H=0.4, MARK_KICK=0.06, MARK_KICK_IN=0.05, MARK_BAND=0.02, MARK_TOP_T=0.04, MARK_TOP_IN=0.03,
)

silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
mist = material('Accent_Mist', (0.72, 0.8, 0.9), roughness=0.4)
aqua = material('Accent_Aqua', (0.27, 0.75, 0.78), roughness=0.4)


def lockers():
    body_h = P.LOCK_H - P.LOCK_PLINTH - P.LOCK_CAP
    plinth = box(P.LOCK_W - 2 * P.LOCK_PLINTH_IN, P.LOCK_D - 2 * P.LOCK_PLINTH_IN, P.LOCK_PLINTH, base='bottom')
    body = box(P.LOCK_W, P.LOCK_D, body_h, base='bottom'); move(body, 0, 0, P.LOCK_PLINTH)
    cap = box(P.LOCK_W + 0.02, P.LOCK_D + 0.02, P.LOCK_CAP, base='bottom'); move(cap, 0, 0, P.LOCK_H - P.LOCK_CAP)
    bevel(cap, P.EDGE, segments=1)
    door_w = P.LOCK_W / P.LOCK_DOORS
    front = -P.LOCK_D / 2
    doors, dark, bright, plates = [], [], [], []
    for i in range(P.LOCK_DOORS):
        x = -P.LOCK_W / 2 + door_w * (i + 0.5)
        door = box(door_w - P.LOCK_GAP, P.LOCK_DOOR_T, body_h - 2 * P.LOCK_GAP, base='bottom')
        move(door, x, front - P.LOCK_DOOR_T / 2, P.LOCK_PLINTH + P.LOCK_GAP)
        doors.append(door)
        face = front - P.LOCK_DOOR_T
        for v in range(P.LOCK_VENTS):
            vent = box(P.LOCK_VENT_W, 0.004, P.LOCK_VENT_H, base='bottom')
            move(vent, x, face - 0.002, P.LOCK_H - P.LOCK_CAP - 0.16 - v * P.LOCK_VENT_STEP)
            dark.append(vent)
        handle = box(P.LOCK_HANDLE_W, P.LOCK_HANDLE_OUT, P.LOCK_HANDLE_H, base='bottom')
        move(handle, x + door_w / 2 - 0.07, face - P.LOCK_HANDLE_OUT / 2, 0.95)
        bright.append(handle)
        plate = box(P.LOCK_PLATE, 0.004, P.LOCK_PLATE * 0.6, base='bottom')
        move(plate, x, face - 0.002, P.LOCK_H - P.LOCK_CAP - 0.4)
        plates.append(plate)
    b = part('Kit_Lockers_Body', join(body, cap), silver)
    p = part('Kit_Lockers_Plinth', plinth, navy)
    d = part('Kit_Lockers_Doors', join(*doors), mist)
    v = part('Kit_Lockers_Vents', join(*dark), navy)
    h = part('Kit_Lockers_Handles', join(*bright), silver)
    n = part('Kit_Lockers_Plates', join(*plates), pearl)
    group('Lockers_Range', b, p, d, v, h, n, collider(b, kind='box'))
    return p, (P.LOCK_W - 2 * P.LOCK_PLINTH_IN, P.LOCK_D - 2 * P.LOCK_PLINTH_IN, P.LOCK_PLINTH)


def cross(size, bar, thick, axis):
    """A plus sign as an upright and two arms, lying in the plane across `axis` ('Y' faces front, 'X' faces sideways).
    WHY not two crossed bars: they overlap in the middle and z-fight."""
    arm = (size - bar) / 2
    if axis == 'Y':
        pieces = [box(bar, thick, size)]
        for s in (-1, 1):
            a = box(arm, thick, bar); move(a, s * (bar + arm) / 2, 0, 0)
            pieces.append(a)
    else:
        pieces = [box(thick, bar, size)]
        for s in (-1, 1):
            a = box(thick, arm, bar); move(a, 0, s * (bar + arm) / 2, 0)
            pieces.append(a)
    return join(*pieces)


def first_aid():
    """A wall cabinet with a real door: shadow seam, hinges, pull handle, a raised emblem, and a flag sign above
    that reads from along the wall. The name strip under the emblem is a printed label (KitSigns.cs)."""
    door_w, door_h = P.AID_W - 2 * P.AID_DOOR_IN, P.AID_H - 2 * P.AID_DOOR_IN
    body = box(P.AID_W, P.AID_D, P.AID_H, base='bottom')
    bevel(body, 0.018, segments=3)
    seam = box(door_w + 2 * P.AID_SEAM, 0.004, door_h + 2 * P.AID_SEAM, base='bottom')
    move(seam, 0, -P.AID_D / 2 - 0.002, P.AID_DOOR_IN - P.AID_SEAM)
    door = box(door_w, P.AID_DOOR_T, door_h, base='bottom')
    move(door, 0, -P.AID_D / 2 - P.AID_DOOR_T / 2, P.AID_DOOR_IN)
    bevel(door, 0.005, segments=2)
    face = -P.AID_D / 2 - P.AID_DOOR_T
    tile_z = P.AID_DOOR_IN + door_h * P.AID_TILE_UP
    tile = box(P.AID_TILE, P.AID_PROUD, P.AID_TILE); move(tile, 0, face - P.AID_PROUD / 2, tile_z)
    bevel(tile, 0.002, segments=1)
    mark = cross(P.AID_CROSS, P.AID_CROSS_BAR, P.AID_PROUD, 'Y'); move(mark, 0, face - P.AID_PROUD * 1.5, tile_z)

    metal = []
    for z in (P.AID_DOOR_IN + P.AID_HINGE_IN, P.AID_H - P.AID_DOOR_IN - P.AID_HINGE_IN):
        hinge = cylinder(P.AID_HINGE_R, P.AID_HINGE_H, segments=12)
        move(hinge, -door_w / 2 - P.AID_SEAM / 2, -P.AID_D / 2 - P.AID_DOOR_T / 2, z)
        metal.append(hinge)
    grip_x = door_w / 2 - P.AID_GRIP_IN
    base = box(0.034, 0.004, P.AID_GRIP_H + 0.03); move(base, grip_x, face - 0.002, P.AID_H / 2)
    grip = box(0.014, 0.01, P.AID_GRIP_H); move(grip, grip_x, face - P.AID_GRIP_OUT, P.AID_H / 2)
    bevel(grip, 0.003, segments=1)
    metal += [base, grip]
    for s in (-1, 1):
        post = box(0.012, P.AID_GRIP_OUT, 0.012); move(post, grip_x, face - P.AID_GRIP_OUT / 2, P.AID_H / 2 + s * (P.AID_GRIP_H / 2 - 0.012))
        metal.append(post)

    wall = P.AID_D / 2
    blade_z = P.AID_H + P.AID_BLADE_UP + P.AID_BLADE / 2
    blade_y = wall - P.AID_BLADE_OFF - P.AID_BLADE / 2
    blade = box(P.AID_BLADE_T, P.AID_BLADE, P.AID_BLADE); move(blade, 0, blade_y, blade_z)
    bevel(blade, 0.004, segments=1)
    arm = box(P.AID_BLADE_T * 0.6, P.AID_BLADE_OFF, 0.03); move(arm, 0, wall - P.AID_BLADE_OFF / 2, blade_z)
    foot = box(0.05, 0.006, 0.08); move(foot, 0, wall - 0.003, blade_z)
    metal += [arm, foot]
    marks = [mark]
    for s in (-1, 1):
        m = cross(P.AID_BLADE_CROSS, P.AID_BLADE_BAR, 0.004, 'X'); move(m, s * (P.AID_BLADE_T / 2 + 0.002), blade_y, blade_z)
        marks.append(m)

    b = part('Kit_FirstAid_Body', join(body, door), pearl)
    s = part('Kit_FirstAid_Seam', seam, navy)
    e = part('Kit_FirstAid_Emblem', join(tile, blade), aqua)
    c = part('Kit_FirstAid_Cross', join(*marks), pearl)
    l = part('Kit_FirstAid_Metal', join(*metal), silver)
    group('Cabinet_FirstAid', b, s, e, c, l)
    return s, (door_w + 2 * P.AID_SEAM, 0.004, door_h + 2 * P.AID_SEAM)


def backstop():
    back = box(P.STOP_W, P.STOP_BACK_T, P.STOP_H, base='bottom'); move(back, 0, P.STOP_D / 2 - P.STOP_BACK_T / 2, 0)
    plinth = box(P.STOP_W, P.STOP_D, P.STOP_PLINTH, base='bottom')
    posts = []
    for s in (-1, 1):
        post = box(P.STOP_POST, P.STOP_D, P.STOP_H, base='bottom'); move(post, s * (P.STOP_W - P.STOP_POST) / 2, 0, 0)
        posts.append(post)
    slats = []
    clear = P.STOP_H - P.STOP_PLINTH
    step = clear / P.STOP_SLATS
    slat_w = P.STOP_W - 2 * P.STOP_POST
    slat_d = P.STOP_D - P.STOP_BACK_T - 0.04
    for i in range(P.STOP_SLATS):
        slat = box(slat_w, slat_d, P.STOP_SLAT_T)
        bevel(slat, 0.01, segments=1)
        rotate(slat, P.STOP_SLAT_TILT, 'X')    # front edge down: a baffle that turns rounds toward the floor
        move(slat, 0, -P.STOP_BACK_T / 2 - 0.01, P.STOP_PLINTH + step * (i + 0.5))
        slats.append(slat)
    b = part('Kit_Backstop_Back', back, navy)
    f = part('Kit_Backstop_Frame', join(plinth, *posts), silver)
    s = part('Kit_Backstop_Slats', join(*slats), mist)
    # The frame's posts and plinth span the whole panel, so its bounding box is the collider.
    group('Backstop_Panel', b, f, s, collider(f, kind='box'))
    return f, (P.STOP_W, P.STOP_D, P.STOP_H)


def landmark():
    body_h = P.MARK_H - P.MARK_KICK - P.MARK_BAND - P.MARK_TOP_T
    kick = box(P.MARK_W - 2 * P.MARK_KICK_IN, P.MARK_W - 2 * P.MARK_KICK_IN, P.MARK_KICK, base='bottom')
    body = box(P.MARK_W, P.MARK_W, body_h, base='bottom'); move(body, 0, 0, P.MARK_KICK)
    bevel(body, 0.03, segments=2)
    band = box(P.MARK_W - 2 * P.MARK_TOP_IN, P.MARK_W - 2 * P.MARK_TOP_IN, P.MARK_BAND, base='bottom')
    move(band, 0, 0, P.MARK_KICK + body_h)
    top = box(P.MARK_W, P.MARK_W, P.MARK_TOP_T, base='bottom'); move(top, 0, 0, P.MARK_H - P.MARK_TOP_T)
    bevel(top, 0.012, segments=2)
    k = part('Kit_Landmark_Kick', kick, navy)
    b = part('Kit_Landmark_Body', body, pearl)
    n = part('Kit_Landmark_Band', band, cobalt)
    t = part('Kit_Landmark_Top', top, pearl)
    group('Plinth_Landmark', k, b, n, t, collider(b, kind='box'), collider(t, kind='box'))
    return t, (P.MARK_W, P.MARK_W, P.MARK_TOP_T)


BUILDERS = {'Lockers_Range': lockers, 'Cabinet_FirstAid': first_aid, 'Backstop_Panel': backstop, 'Plinth_Landmark': landmark}
measured, size = BUILDERS[P.PIECE]()
expect(measured, size=size)
