"""Tailor's corner props for the Lobby: the pieces that were plain boxes in the Lobby builder.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_tailor.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Rack_Suits, Mirror_Frame, Drawers_Tailor, Plinth_Fitting.
Pivot: on the floor, centred. Front (-Y here) is Unity +Z, the side the room sees.
Every piece is symmetric in X apart from suit colour order, so the X flip on export does not matter.
"""
from modelkit import *

P = params(
    PIECE='Rack_Suits',
    EDGE=0.006,
    # ---- Suit rack (old: a 2.9 m rail at 1.7 m with five 0.4 x 0.88 boxes 0.5 m apart)
    RAIL_L=2.9, RAIL_Z=1.7, RAIL_R=0.015, POST_R=0.018, POST_IN=0.05,
    FOOT_W=0.06, FOOT_D=0.5, FOOT_H=0.03, STRETCH_Z=0.15,
    SUITS=4, SUIT_STEP=0.68,   # a jacket is 0.58 across its sleeves, so 0.68 leaves a clear gap
    SUIT_W=0.40, SUIT_D=0.10, SUIT_LEN=0.70,   # jacket body
    SHOULDER_W=0.46, SHOULDER_H=0.08,
    SLEEVE_W=0.09, SLEEVE_LEN=0.62, SLEEVE_SPLAY=3.0,   # degrees out from the body
    SHIRT_W=0.07, SHIRT_LEN=0.28, COLLAR_W=0.14, COLLAR_H=0.04,
    HOOK_R=0.006, HOOK_L=0.11,
    # ---- Mirror frame (old: a 1.2 x 2.3 x 0.06 box; the builder adds the glass, 1.05 x 2.14, 0.03 in front of centre)
    MIR_W=1.2, MIR_H=2.3, MIR_BACK_T=0.058, MIR_BAR=0.075, MIR_BAR_FRONT=0.055, MIR_BACK=0.03,
    MIR_BEAD=0.012, MIR_FOOT_W=0.16, MIR_FOOT_D=0.34, MIR_FOOT_H=0.03,
    # ---- Drawers (old: 0.55 x 0.4 x 0.6 box)
    DRW_W=0.55, DRW_D=0.38, DRW_H=0.6, DRW_PLINTH=0.06, DRW_PLINTH_IN=0.03, DRW_TOP_T=0.02, DRW_TOP_OUT=0.01,
    DRW_FRONT_T=0.012, DRW_GAP=0.015, DRW_COUNT=3, DRW_HANDLE_W=0.2, DRW_HANDLE_H=0.012, DRW_HANDLE_OUT=0.018,
    SHIRT_STACK_W=0.26, SHIRT_STACK_D=0.2, SHIRT_STACK_T=0.04,
    # ---- Fitting plinth (old: a disc 1.6 across, 0.06 high)
    PLINTH_D=1.6, PLINTH_H=0.06, PLINTH_STEP=0.05, PLINTH_BAND=0.012,
)

silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
mist = material('Accent_Mist', (0.72, 0.8, 0.9), roughness=0.4)


def suit(slot):
    """One jacket on a hanger, shoulders just under the rail, centred on x = 0. Cloth in `slot`, shirt in slot 3."""
    top = P.RAIL_Z - P.HOOK_L
    body = box(P.SUIT_W, P.SUIT_D, P.SUIT_LEN, base='bottom'); move(body, 0, 0, top - P.SUIT_LEN)
    bevel(body, 0.03, segments=2)
    shoulders = box(P.SHOULDER_W, P.SUIT_D, P.SHOULDER_H, base='bottom'); move(shoulders, 0, 0, top - P.SHOULDER_H)
    bevel(shoulders, 0.03, segments=2)
    cloth = [body, shoulders]
    for s in (-1, 1):
        sleeve = box(P.SLEEVE_W, P.SLEEVE_W, P.SLEEVE_LEN, base='bottom')
        bevel(sleeve, 0.03, segments=2)
        move(sleeve, 0, 0, -P.SLEEVE_LEN)
        rotate(sleeve, -s * P.SLEEVE_SPLAY, 'Y')
        move(sleeve, s * (P.SUIT_W / 2 + P.SLEEVE_W / 2 - 0.01), 0, top - 0.03)
        cloth.append(sleeve)
    for c in cloth:
        paint(c, slot)
    shirt = box(P.SHIRT_W, 0.012, P.SHIRT_LEN, base='bottom'); move(shirt, 0, -P.SUIT_D / 2 - 0.004, top - P.SHIRT_LEN - 0.02)
    collar = box(P.COLLAR_W, P.SUIT_D + 0.01, P.COLLAR_H, base='bottom'); move(collar, 0, 0, top - 0.005)
    bevel(collar, 0.01, segments=1)
    paint(shirt, 3); paint(collar, 3)
    return join(*cloth, shirt, collar)


def rack():
    rail = cylinder(P.RAIL_R, P.RAIL_L, segments=12, axis='X'); move(rail, 0, 0, P.RAIL_Z)
    frame = [rail]
    post_x = P.RAIL_L / 2 - P.POST_IN
    for s in (-1, 1):
        post = cylinder(P.POST_R, P.RAIL_Z, segments=12, base='bottom'); move(post, s * post_x, 0, 0)
        foot = box(P.FOOT_W, P.FOOT_D, P.FOOT_H, base='bottom'); move(foot, s * post_x, 0, 0)
        bevel(foot, P.EDGE, segments=1)
        frame += [post, foot]
    stretch = cylinder(P.RAIL_R, 2 * post_x, segments=12, axis='X'); move(stretch, 0, 0, P.STRETCH_Z)
    frame.append(stretch)
    suits = []
    colours = (1, 2, 0, 1)                     # navy, cobalt, pale grey, navy
    for i in range(P.SUITS):
        x = (i - (P.SUITS - 1) / 2) * P.SUIT_STEP
        s = suit(colours[i % len(colours)]); move(s, x, 0, 0)
        suits.append(s)
        hook = cylinder(P.HOOK_R, P.HOOK_L, segments=8, base='bottom'); move(hook, x, 0, P.RAIL_Z - P.HOOK_L)
        frame.append(hook)
    f = part('Kit_Rack_Frame', join(*frame), silver)
    c = part('Kit_Rack_Suits', join(*suits), [mist, navy, cobalt, pearl])
    group('Rack_Suits', f, c)
    return f, None


def mirror():
    back = box(P.MIR_W - 0.02, P.MIR_BACK_T, P.MIR_H - 0.02, base='bottom'); move(back, 0, P.MIR_BACK - P.MIR_BACK_T / 2, 0.01)
    depth = P.MIR_BAR_FRONT + P.MIR_BACK
    y = (P.MIR_BACK - P.MIR_BAR_FRONT) / 2
    bars = []
    for s in (-1, 1):
        side = box(P.MIR_BAR, depth, P.MIR_H, base='bottom'); move(side, s * (P.MIR_W - P.MIR_BAR) / 2, y, 0)
        bars.append(side)
    for z in (0.0, P.MIR_H - P.MIR_BAR):
        rail = box(P.MIR_W - 2 * P.MIR_BAR, depth, P.MIR_BAR, base='bottom'); move(rail, 0, y, z)
        bars.append(rail)
    beads = []
    inner_w = P.MIR_W - 2 * P.MIR_BAR
    for s in (-1, 1):
        bead = box(P.MIR_BEAD, 0.01, P.MIR_H - 2 * P.MIR_BAR, base='bottom')
        move(bead, s * (inner_w - P.MIR_BEAD) / 2, -P.MIR_BAR_FRONT + 0.012, P.MIR_BAR)
        beads.append(bead)
    for s in (-1, 1):
        foot = box(P.MIR_FOOT_W, P.MIR_FOOT_D, P.MIR_FOOT_H, base='bottom'); move(foot, s * (P.MIR_W / 2 - P.MIR_FOOT_W / 2), 0, 0)
        bevel(foot, P.EDGE, segments=1)
        beads.append(foot)
    b = part('Kit_Mirror_Back', back, navy)
    f = part('Kit_Mirror_Bars', join(*bars), navy)
    s = part('Kit_Mirror_Trim', join(*beads), silver)
    group('Mirror_Frame', b, f, s, collider(b, kind='box'))
    return b, (P.MIR_W - 0.02, P.MIR_BACK_T, P.MIR_H - 0.02)


def drawers():
    body_h = P.DRW_H - P.DRW_PLINTH - P.DRW_TOP_T
    plinth = box(P.DRW_W - 2 * P.DRW_PLINTH_IN, P.DRW_D - 2 * P.DRW_PLINTH_IN, P.DRW_PLINTH, base='bottom')
    body = box(P.DRW_W, P.DRW_D, body_h, base='bottom'); move(body, 0, 0, P.DRW_PLINTH)
    top = box(P.DRW_W + 2 * P.DRW_TOP_OUT, P.DRW_D + 2 * P.DRW_TOP_OUT, P.DRW_TOP_T, base='bottom'); move(top, 0, 0, P.DRW_H - P.DRW_TOP_T)
    bevel(top, P.EDGE * 0.6, segments=1)
    paint(body, 0); paint(top, 0)
    fronts, handles = [], []
    slot_h = (body_h - P.DRW_GAP) / P.DRW_COUNT
    for i in range(P.DRW_COUNT):
        z = P.DRW_PLINTH + P.DRW_GAP + i * slot_h
        front = box(P.DRW_W - 2 * P.DRW_GAP, P.DRW_FRONT_T, slot_h - P.DRW_GAP, base='bottom')
        move(front, 0, -P.DRW_D / 2 - P.DRW_FRONT_T / 2, z)
        fronts.append(front)
        handle = box(P.DRW_HANDLE_W, P.DRW_HANDLE_OUT, P.DRW_HANDLE_H, base='bottom')
        move(handle, 0, -P.DRW_D / 2 - P.DRW_FRONT_T - P.DRW_HANDLE_OUT / 2, z + (slot_h - P.DRW_GAP) * 0.7)
        handles.append(handle)
    stack = []
    for i, (slot, dx) in enumerate(((0, 0.0), (1, 0.015))):
        shirt = box(P.SHIRT_STACK_W, P.SHIRT_STACK_D, P.SHIRT_STACK_T, base='bottom')
        bevel(shirt, 0.012, segments=2)
        move(shirt, -0.1 + dx, 0.02, P.DRW_H + i * P.SHIRT_STACK_T)
        paint(shirt, slot)
        stack.append(shirt)
    b = part('Kit_Drawers_Body', join(body, top), pearl)
    p = part('Kit_Drawers_Plinth', plinth, navy)
    f = part('Kit_Drawers_Fronts', join(*fronts), mist)
    h = part('Kit_Drawers_Handles', join(*handles), silver)
    s = part('Kit_Drawers_Shirts', join(*stack), [cobalt, pearl])
    group('Drawers_Tailor', b, p, f, h, s, collider(b, kind='box'))
    return p, (P.DRW_W - 2 * P.DRW_PLINTH_IN, P.DRW_D - 2 * P.DRW_PLINTH_IN, P.DRW_PLINTH)


def plinth():
    r = P.PLINTH_D / 2
    lower_h = P.PLINTH_H / 2
    lower = cylinder(r, lower_h, segments=48, base='bottom')
    band = cylinder(r - P.PLINTH_STEP + P.PLINTH_BAND, lower_h / 2, segments=48, base='bottom'); move(band, 0, 0, lower_h)
    upper = cylinder(r - P.PLINTH_STEP, P.PLINTH_H - lower_h, segments=48, base='bottom'); move(upper, 0, 0, lower_h)
    l = part('Kit_Plinth_Lower', lower, navy)
    b = part('Kit_Plinth_Band', band, silver)
    u = part('Kit_Plinth_Upper', upper, pearl)
    group('Plinth_Fitting', l, b, u)
    return l, (P.PLINTH_D, P.PLINTH_D, lower_h)


BUILDERS = {'Rack_Suits': rack, 'Mirror_Frame': mirror, 'Drawers_Tailor': drawers, 'Plinth_Fitting': plinth}
measured, size = BUILDERS[P.PIECE]()
if size:
    expect(measured, size=size)
