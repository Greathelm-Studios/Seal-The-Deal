"""Lobby seating and joinery: the pieces that were plain boxes in the Lobby builder.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_furniture.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Sofa_Lounge_2m, Sofa_Lounge_Corner, Table_Coffee, Bench_Fitting, Screen_Panel_2m, Cabinet_File.
Pivot: on the floor, centred. Front (-Y here) is Unity +Z, the side people sit on or look at.
Materials are named for the Unity kit materials they map to. Flat colours only: the detail is in the shapes
(recessed plinths, separate cushions, legs, reveals), so each piece reads as built from parts.
"""
from modelkit import *

P = params(
    PIECE='Sofa_Lounge_2m',
    EDGE=0.006,                                # small bevel on hard joinery edges
    # ---- Sofa (the old box was 0.9 deep and 0.45 high; seat height kept at 0.45)
    SOFA_W=2.0, SOFA_D=0.9,
    PLINTH_H=0.08, PLINTH_INSET=0.06,          # dark recessed plinth, so the body floats off the floor
    BODY_H=0.2,                                # upholstered base the cushions sit on
    SEAT_T=0.17, SEAT_GAP=0.015, SEAT_SOFT=0.05,   # seat cushions: thickness, gap between them, rounding
    BACK_T=0.22, BACK_TOP=0.82,                # back rail thickness and height above the floor
    BACKPAD_T=0.14, BACKPAD_TILT=9.0,          # loose back cushions, leaning back (degrees)
    TRIM_H=0.012,                              # aluminium line between plinth and body
    # ---- Coffee table (old box: 2.4 x 1.1 x 0.4)
    TABLE_W=2.4, TABLE_D=1.1, TABLE_H=0.4,
    TOP_T=0.04, SHELF_T=0.025, SHELF_Z=0.14, SHELF_INSET=0.12,
    LEG_T=0.04, LEG_INSET=0.1,                 # square aluminium hoop legs, in from each end
    # ---- Filing cabinet: the look of the throwable Cabinet prop, whose box is 0.5 x 0.6 x 1.4
    FILE_W=0.5, FILE_D=0.6, FILE_H=1.4,
    FILE_PLINTH=0.06, FILE_PLINTH_IN=0.03, FILE_DRAWERS=4, FILE_GAP=0.012, FILE_FRONT_T=0.014,
    FILE_HANDLE_W=0.2, FILE_HANDLE_H=0.02, FILE_HANDLE_OUT=0.014,
    FILE_TAG_W=0.09, FILE_TAG_H=0.035,         # label holder under each handle
    # ---- Fitting-room bench (old box: 3.6 x 0.9 x 0.45)
    BENCH_W=3.6, BENCH_D=0.9, BENCH_H=0.45,
    BENCH_PAD_T=0.1, BENCH_DECK_T=0.05, BENCH_PADS=3,
    # ---- Screen panel (old box: 6.6 long, 0.15 thick, 2.6 high; three of these)
    SCREEN_W=2.2, SCREEN_D=0.15, SCREEN_H=2.6,
    SCREEN_PLINTH=0.1, SCREEN_CAP=0.03, SCREEN_REVEAL=0.02, SCREEN_PROUD=0.012, SCREEN_PANELS=2,
)

cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
mist = material('Accent_Mist', (0.72, 0.8, 0.9), roughness=0.4)


def soft_box(w, d, h, soft, segments=3):
    """A cushion: a box standing on z = 0 with all its edges rounded."""
    bm = box(w, d, h, base='bottom')
    bevel(bm, soft, segments=segments)
    return bm


def sofa_base(w, d):
    """Recessed plinth, aluminium line and upholstered body for a sofa footprint w x d. Returns (plinth, trim, body)."""
    plinth = box(w - 2 * P.PLINTH_INSET, d - 2 * P.PLINTH_INSET, P.PLINTH_H, base='bottom')
    trim = box(w - P.PLINTH_INSET, d - P.PLINTH_INSET, P.TRIM_H, base='bottom'); move(trim, 0, 0, P.PLINTH_H)
    body = box(w, d, P.BODY_H, base='bottom'); move(body, 0, 0, P.PLINTH_H + P.TRIM_H)
    bevel(body, 0.025, segments=2)
    return plinth, trim, body


def sofa(corner):
    w = P.SOFA_D if corner else P.SOFA_W
    d = P.SOFA_D
    seat_z = P.PLINTH_H + P.TRIM_H + P.BODY_H
    plinth, trim, body = sofa_base(w, d)
    parts = [part('Kit_Sofa_Plinth', plinth, navy), part('Kit_Sofa_Trim', trim, silver)]

    back_h = P.BACK_TOP - seat_z
    back = box(w, P.BACK_T, back_h, base='bottom'); move(back, 0, d / 2 - P.BACK_T / 2, seat_z)
    bevel(back, 0.03, segments=2)
    shell = [body, back]
    seat_d = d - P.BACK_T
    if corner:
        # A second back along +X, so the corner closes the U.
        side = box(P.BACK_T, seat_d, back_h, base='bottom'); move(side, w / 2 - P.BACK_T / 2, -P.BACK_T / 2, seat_z)
        bevel(side, 0.03, segments=2)
        shell.append(side)
    shell_part = part('Kit_Sofa_Body', join(*shell), cobalt)
    parts.append(shell_part)

    cushions = []
    if corner:
        seat_w = w - P.BACK_T
        seat = soft_box(seat_w - P.SEAT_GAP, seat_d - P.SEAT_GAP, P.SEAT_T, P.SEAT_SOFT)
        move(seat, -P.BACK_T / 2, -P.BACK_T / 2, seat_z)
        cushions.append(seat)
    else:
        seat_w = w / 2
        for sx in (-1, 1):
            seat = soft_box(seat_w - P.SEAT_GAP, seat_d - P.SEAT_GAP, P.SEAT_T, P.SEAT_SOFT)
            move(seat, sx * seat_w / 2, -P.BACK_T / 2, seat_z)
            cushions.append(seat)
            pad_h = back_h - P.SEAT_T - 0.02
            pad = soft_box(seat_w - 0.06, P.BACKPAD_T, pad_h, 0.045)
            rotate(pad, -P.BACKPAD_TILT, 'X')
            move(pad, sx * seat_w / 2, d / 2 - P.BACK_T - P.BACKPAD_T / 2 + 0.02, seat_z + P.SEAT_T - 0.01)
            cushions.append(pad)
    parts.append(part('Kit_Sofa_Cushions', join(*cushions), mist))

    # WHY one box over the body: it reaches the floor-side of the seat and the top of the back, which is all a player meets.
    col = collider(shell_part, kind='box')
    name = 'Sofa_Lounge_Corner' if corner else 'Sofa_Lounge_2m'
    group(name, *parts, col)
    return shell_part, (w, d, P.BACK_TOP - P.PLINTH_H - P.TRIM_H)


def hoop(w, h, t, depth):
    """A square-section hoop leg in the XZ plane, standing on z = 0: two posts and a foot rail."""
    post = box(t, depth, h, base='bottom')
    left = post.copy(); move(left, -w / 2 + t / 2, 0, 0)
    right = post.copy(); move(right, w / 2 - t / 2, 0, 0)
    foot = box(w, depth, t, base='bottom')
    bm = join(left, right, foot)
    return bm


def table():
    top = box(P.TABLE_W, P.TABLE_D, P.TOP_T, base='bottom'); move(top, 0, 0, P.TABLE_H - P.TOP_T)
    bevel(top, P.EDGE * 2, segments=2)
    shelf = box(P.TABLE_W - 2 * P.SHELF_INSET, P.TABLE_D - 2 * P.SHELF_INSET, P.SHELF_T, base='bottom')
    move(shelf, 0, 0, P.SHELF_Z)
    bevel(shelf, P.EDGE, segments=1)
    legs = []
    for sx in (-1, 1):
        leg = hoop(P.TABLE_D - 2 * P.LEG_INSET, P.TABLE_H - P.TOP_T, P.LEG_T, P.LEG_T)
        rotate(leg, 90, 'Z')
        move(leg, sx * (P.TABLE_W / 2 - P.LEG_INSET - P.LEG_T / 2), 0, 0)
        legs.append(leg)
    t = part('Kit_Table_Top', top, pearl)
    s = part('Kit_Table_Shelf', shelf, mist)
    l = part('Kit_Table_Legs', join(*legs), silver)
    col = collider(t, kind='box')
    group('Table_Coffee', t, s, l, col)
    return t, (P.TABLE_W, P.TABLE_D, P.TOP_T)


def bench():
    deck_z = P.BENCH_H - P.BENCH_PAD_T - P.BENCH_DECK_T
    deck = box(P.BENCH_W, P.BENCH_D, P.BENCH_DECK_T, base='bottom'); move(deck, 0, 0, deck_z)
    bevel(deck, P.EDGE * 2, segments=2)
    legs = []
    for sx in (-1, 0, 1):
        leg = hoop(P.BENCH_D - 2 * P.LEG_INSET, deck_z, P.LEG_T, P.LEG_T)
        rotate(leg, 90, 'Z')
        move(leg, sx * (P.BENCH_W / 2 - P.LEG_INSET * 2), 0, 0)
        legs.append(leg)
    pads = []
    pad_w = P.BENCH_W / P.BENCH_PADS
    for i in range(P.BENCH_PADS):
        pad = soft_box(pad_w - 0.02, P.BENCH_D - 0.04, P.BENCH_PAD_T, 0.035)
        move(pad, -P.BENCH_W / 2 + pad_w * (i + 0.5), 0, deck_z + P.BENCH_DECK_T)
        pads.append(pad)
    d = part('Kit_Bench_Deck', deck, pearl)
    l = part('Kit_Bench_Legs', join(*legs), silver)
    c = part('Kit_Bench_Pads', join(*pads), cobalt)
    group('Bench_Fitting', d, l, c, collider(d, kind='box'), collider(l, kind='box'))
    return d, (P.BENCH_W, P.BENCH_D, P.BENCH_DECK_T)


def screen():
    core_h = P.SCREEN_H - P.SCREEN_PLINTH - P.SCREEN_CAP
    plinth = box(P.SCREEN_W, P.SCREEN_D - 0.03, P.SCREEN_PLINTH, base='bottom')
    core = box(P.SCREEN_W, P.SCREEN_D - 2 * P.SCREEN_PROUD, core_h, base='bottom'); move(core, 0, 0, P.SCREEN_PLINTH)
    cap = box(P.SCREEN_W, P.SCREEN_D + 0.02, P.SCREEN_CAP, base='bottom'); move(cap, 0, 0, P.SCREEN_H - P.SCREEN_CAP)
    bevel(cap, P.EDGE, segments=1)
    faces = []
    panel_w = P.SCREEN_W / P.SCREEN_PANELS
    for i in range(P.SCREEN_PANELS):
        for sy in (-1, 1):
            face = box(panel_w - P.SCREEN_REVEAL, P.SCREEN_PROUD, core_h - 2 * P.SCREEN_REVEAL, base='bottom')
            bevel(face, P.EDGE * 0.5, segments=1)
            move(face, -P.SCREEN_W / 2 + panel_w * (i + 0.5), sy * (P.SCREEN_D / 2 - P.SCREEN_PROUD / 2),
                 P.SCREEN_PLINTH + P.SCREEN_REVEAL)
            faces.append(face)
    paint(plinth, 0); paint(core, 0)
    dark = part('Kit_Screen_Core', join(plinth, core), navy)
    f = part('Kit_Screen_Faces', join(*faces), cobalt)
    c = part('Kit_Screen_Cap', cap, silver)
    group('Screen_Panel_2m', dark, f, c, collider(dark, kind='box'))
    return c, (P.SCREEN_W, P.SCREEN_D + 0.02, P.SCREEN_CAP)


def file_cabinet():
    front_y = -P.FILE_D / 2 + P.FILE_FRONT_T + P.FILE_HANDLE_OUT     # the fronts and handles stay inside the prop's box
    body_d = P.FILE_D / 2 - front_y
    plinth = box(P.FILE_W - 2 * P.FILE_PLINTH_IN, body_d - P.FILE_PLINTH_IN, P.FILE_PLINTH, base='bottom')
    move(plinth, 0, front_y + (body_d + P.FILE_PLINTH_IN) / 2, 0)
    body = box(P.FILE_W, body_d, P.FILE_H - P.FILE_PLINTH, base='bottom')
    move(body, 0, front_y + body_d / 2, P.FILE_PLINTH)
    bevel(body, P.EDGE, segments=1)
    slot = (P.FILE_H - P.FILE_PLINTH - P.FILE_GAP) / P.FILE_DRAWERS
    fronts, metal = [], []
    for i in range(P.FILE_DRAWERS):
        z = P.FILE_PLINTH + P.FILE_GAP + i * slot
        front = box(P.FILE_W - 2 * P.FILE_GAP, P.FILE_FRONT_T, slot - P.FILE_GAP, base='bottom')
        move(front, 0, front_y - P.FILE_FRONT_T / 2, z)
        fronts.append(front)
        handle = box(P.FILE_HANDLE_W, P.FILE_HANDLE_OUT, P.FILE_HANDLE_H, base='bottom')
        move(handle, 0, front_y - P.FILE_FRONT_T - P.FILE_HANDLE_OUT / 2, z + (slot - P.FILE_GAP) * 0.72)
        tag = box(P.FILE_TAG_W, P.FILE_HANDLE_OUT * 0.4, P.FILE_TAG_H, base='bottom')
        move(tag, 0, front_y - P.FILE_FRONT_T - P.FILE_HANDLE_OUT * 0.2, z + (slot - P.FILE_GAP) * 0.45)
        metal += [handle, tag]
    b = part('Kit_Cabinet_File_Body', body, pearl)
    p = part('Kit_Cabinet_File_Plinth', plinth, navy)
    f = part('Kit_Cabinet_File_Fronts', join(*fronts), mist)
    m = part('Kit_Cabinet_File_Handles', join(*metal), silver)
    group('Cabinet_File', b, p, f, m)
    return b, (P.FILE_W, body_d, P.FILE_H - P.FILE_PLINTH)


BUILDERS = {
    'Cabinet_File': file_cabinet,
    'Sofa_Lounge_2m': lambda: sofa(False),
    'Sofa_Lounge_Corner': lambda: sofa(True),
    'Table_Coffee': table,
    'Bench_Fitting': bench,
    'Screen_Panel_2m': screen,
}
measured, size = BUILDERS[P.PIECE]()
expect(measured, size=size)
