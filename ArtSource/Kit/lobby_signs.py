"""Lobby sign bodies: the frames and plates the Lobby builder writes its text on.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_signs.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Sign_Hanging_Firm, Board_Rules, Sign_Room_Header, Sign_Directory.
Front (-Y here) is Unity +Z, the side the text is on. All are symmetric in X. The text itself stays in the builder
(TextMeshPro), so every face here stops short of the depth the builder puts its text at.
"""
from modelkit import *

P = params(
    PIECE='Sign_Hanging_Firm',
    EDGE=0.006,
    # ---- Hanging firm sign (LobbySceneSetup.HangingSign: panel 4.4 x 0.8 x 0.12 centred on the pivot, text at +-0.07,
    # rods at +-0.4 of the width up to the ceiling panels, 4.87 above the panel's top)
    HANG_W=4.4, HANG_H=0.8, HANG_D=0.10, HANG_RAIL=0.04, HANG_RAIL_D=0.13, HANG_ROD_X=1.76, HANG_ROD_L=4.87,
    HANG_ROD_R=0.008, HANG_CLAMP=0.06, HANG_CLAMP_H=0.05, HANG_CUP_R=0.04, HANG_CUP_H=0.03,
    # ---- Rules board (old box: 3 x 1.8 x 0.06, pivot at its foot, text at 0.04 in front of centre)
    RULE_W=3.0, RULE_H=1.8, RULE_D=0.06, RULE_FRAME=0.05, RULE_FRAME_OUT=0.006, RULE_TRAY_D=0.07, RULE_TRAY_H=0.025,
    RULE_TAB_W=0.12, RULE_TAB_H=0.5,
    # ---- Room header plate (text 3.6 x 0.5 at 0.02 off the wall) and directory plate (text 1.6 x 1.8 at 0.02)
    HEAD_W=3.8, HEAD_H=0.8, DIR_W=1.9, DIR_H=2.1, NOTE_W=0.9, NOTE_H=0.3, PLATE_T=0.012, PLATE_FRAME=0.035, PLATE_FRAME_OUT=0.005,
)

silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)   # the hanging sign's firm colour slot


def border(w, h, bar, depth, y):
    """Four bars framing a w x h upright rectangle whose foot is at z = 0, centred on y. They butt, not overlap."""
    bars = []
    for s in (-1, 1):
        side = box(bar, depth, h, base='bottom'); move(side, s * (w - bar) / 2, y, 0)
        bars.append(side)
    for z in (0.0, h - bar):
        rail = box(w - 2 * bar, depth, bar, base='bottom'); move(rail, 0, y, z)
        bars.append(rail)
    return join(*bars)


def hanging():
    body = box(P.HANG_W - 2 * P.HANG_RAIL, P.HANG_D, P.HANG_H - 2 * P.HANG_RAIL)
    frame = border(P.HANG_W, P.HANG_H, P.HANG_RAIL, P.HANG_RAIL_D, 0.0)
    move(frame, 0, 0, -P.HANG_H / 2)
    metal = [frame]
    for s in (-1, 1):
        x = s * P.HANG_ROD_X
        clamp = box(P.HANG_CLAMP, P.HANG_CLAMP, P.HANG_CLAMP_H, base='bottom'); move(clamp, x, 0, P.HANG_H / 2)
        rod = cylinder(P.HANG_ROD_R, P.HANG_ROD_L, segments=8, base='bottom'); move(rod, x, 0, P.HANG_H / 2)
        cup = cylinder(P.HANG_CUP_R, P.HANG_CUP_H, segments=16, base='bottom')
        move(cup, x, 0, P.HANG_H / 2 + P.HANG_ROD_L - P.HANG_CUP_H)
        metal += [clamp, rod, cup]
    b = part('Kit_HangSign_Body', body, cobalt)
    f = part('Kit_HangSign_Frame', join(*metal), silver)
    group('Sign_Hanging_Firm', b, f)
    return b, (P.HANG_W - 2 * P.HANG_RAIL, P.HANG_D, P.HANG_H - 2 * P.HANG_RAIL)


def rules():
    board = box(P.RULE_W - 2 * P.RULE_FRAME, P.RULE_D, P.RULE_H - 2 * P.RULE_FRAME, base='bottom')
    move(board, 0, 0, P.RULE_FRAME)
    depth = P.RULE_D + P.RULE_FRAME_OUT
    frame = border(P.RULE_W, P.RULE_H, P.RULE_FRAME, depth, -P.RULE_FRAME_OUT / 2)
    tray = box(P.RULE_W * 0.5, P.RULE_TRAY_D, P.RULE_TRAY_H, base='bottom')
    move(tray, 0, -P.RULE_D / 2 - P.RULE_TRAY_D / 2, -P.RULE_TRAY_H)
    bevel(tray, P.EDGE, segments=1)
    tabs = []
    for s in (-1, 1):
        tab = box(P.RULE_TAB_W, P.RULE_D * 0.6, P.RULE_TAB_H, base='bottom')
        move(tab, s * (P.RULE_W / 2 + P.RULE_TAB_W / 2), 0.008, (P.RULE_H - P.RULE_TAB_H) / 2)
        tabs.append(tab)
    b = part('Kit_RulesBoard_Board', board, navy)
    f = part('Kit_RulesBoard_Frame', join(frame, tray), silver)
    t = part('Kit_RulesBoard_Tabs', join(*tabs), cobalt)
    group('Board_Rules', b, f, t, collider(b, kind='box'))
    return b, (P.RULE_W - 2 * P.RULE_FRAME, P.RULE_D, P.RULE_H - 2 * P.RULE_FRAME)


def plate(name, w, h, face_material):
    """A wall screen centred on the pivot, its back on the wall (y = 0): a face and a thin frame."""
    face = box(w - 2 * P.PLATE_FRAME, P.PLATE_T, h - 2 * P.PLATE_FRAME); move(face, 0, -P.PLATE_T / 2, 0)
    depth = P.PLATE_T + P.PLATE_FRAME_OUT
    frame = border(w, h, P.PLATE_FRAME, depth, -depth / 2)
    move(frame, 0, 0, -h / 2)
    f = part('Kit_' + name + '_Face', face, face_material)
    r = part('Kit_' + name + '_Frame', frame, silver)
    group(name, f, r)
    return f, (w - 2 * P.PLATE_FRAME, P.PLATE_T, h - 2 * P.PLATE_FRAME)


BUILDERS = {
    'Sign_Hanging_Firm': hanging,
    'Board_Rules': rules,
    'Sign_Room_Header': lambda: plate('Sign_Room_Header', P.HEAD_W, P.HEAD_H, navy),
    'Sign_Directory': lambda: plate('Sign_Directory', P.DIR_W, P.DIR_H, navy),
    'Sign_Notice': lambda: plate('Sign_Notice', P.NOTE_W, P.NOTE_H, pearl),   # a printed notice; its face is a label
}
measured, size = BUILDERS[P.PIECE]()
expect(measured, size=size)
