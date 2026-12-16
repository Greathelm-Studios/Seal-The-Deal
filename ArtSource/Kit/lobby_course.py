"""Wellness-suite course pieces for the Lobby: the look of the platform, the steps, the slide bar and the poster.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_course.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Course_Platform, Course_Step_085, Course_Step_070, Course_Step_055, Course_Step_040, Course_SlideBar,
Poster_Stretching.
Pivot: on the floor (the poster: its underside), centred. Front (-Y here) is Unity +Z. All are symmetric in X.
WHY no colliders: players jump on the course, so the Lobby builder keeps its own boxes as the colliders, unchanged,
and these models only replace what is drawn. Each model's outer size matches its box.
"""
from modelkit import *

P = params(
    PIECE='Course_Platform',
    EDGE=0.008,
    # ---- Platform and steps (LobbySceneSetup.Course: platform 4 x 2 x 1; steps 1.4 square, tops below)
    PLAT_W=4.0, PLAT_D=2.0, PLAT_H=1.0, STEP_W=1.4,
    VAULT_W=2.0, VAULT_D=0.6, VAULT_H=1.1,     # the vault box: the footprint of the kit cover block it replaces
    KICK_H=0.06, KICK_IN=0.04,                 # dark recessed kick
    MAT_T=0.03,                                # grip mat on top; its top is the box's top
    NOSE=0.05, NOSE_T=0.012,                   # aluminium nosing round the mat
    PANEL_IN=0.08, PANEL_T=0.01,               # side panels, standing this far off a body that is that much slimmer
    # ---- Slide bar (boxes: a 2 m bar 0.05 square at 0.75 to 0.8, legs 0.05 square at each end)
    BAR_L=2.0, BAR_Z=0.775, TUBE_R=0.025, BASE_W=0.2, BASE_T=0.01, COLLAR_H=0.08, COLLAR_R=0.032,
    # ---- Poster (box: 1.2 wide, 1.8 high, 0.02 thick)
    POST_W=1.2, POST_H=1.8, POST_T=0.035, POST_FRAME=0.05, POST_FRAME_OUT=0.014,   # the print inside is 1.1 x 1.7
    POST_LAMP_W=0.8, POST_LAMP_UP=0.07, POST_LAMP_OUT=0.1, POST_LAMP_D=0.035, POST_LAMP_H=0.022,
)

silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)
pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
mist = material('Accent_Mist', (0.72, 0.8, 0.9), roughness=0.4)
glow = material('Light_Strip', (1.0, 1.0, 1.0), roughness=0.5)

STEPS = {'Course_Step_085': 0.85, 'Course_Step_070': 0.70, 'Course_Step_055': 0.55, 'Course_Step_040': 0.40}


def block(name, w, d, h):
    """A plyo-style block w x d x h: kick, body with inset side panels, nosing and a grip mat whose top is at h."""
    body_h = h - P.KICK_H - P.MAT_T
    kick = box(w - 2 * P.KICK_IN, d - 2 * P.KICK_IN, P.KICK_H, base='bottom')
    body = box(w - 2 * P.PANEL_T, d - 2 * P.PANEL_T, body_h, base='bottom'); move(body, 0, 0, P.KICK_H)
    bevel(body, P.EDGE, segments=1)
    nosing = box(w, d, P.NOSE_T, base='bottom'); move(nosing, 0, 0, h - P.MAT_T)
    grip = box(w - 2 * P.NOSE, d - 2 * P.NOSE, P.MAT_T, base='bottom'); move(grip, 0, 0, h - P.MAT_T)
    panels = []
    panel_h = body_h - 2 * P.PANEL_IN
    if panel_h > 0.05:
        for s in (-1, 1):
            a = box(w - 2 * P.PANEL_IN, P.PANEL_T, panel_h, base='bottom')
            move(a, 0, s * (d / 2 - P.PANEL_T / 2), P.KICK_H + P.PANEL_IN)
            b = box(P.PANEL_T, d - 2 * P.PANEL_IN, panel_h, base='bottom')
            move(b, s * (w / 2 - P.PANEL_T / 2), 0, P.KICK_H + P.PANEL_IN)
            panels += [a, b]
    parts = [
        part('Kit_Course_Kick', kick, navy),
        part('Kit_Course_Body', body, pearl),
        part('Kit_Course_Nosing', nosing, silver),
        part('Kit_Course_Mat', grip, cobalt),
    ]
    if panels:
        parts.append(part('Kit_Course_Panels', join(*panels), mist))
    group(name, *parts)
    return parts[3], (w - 2 * P.NOSE, d - 2 * P.NOSE, P.MAT_T)


def slide_bar():
    bar = cylinder(P.TUBE_R, P.BAR_L, segments=16, axis='X'); move(bar, 0, 0, P.BAR_Z)
    tubes, plates, collars = [bar], [], []
    for s in (-1, 1):
        x = s * P.BAR_L / 2
        post = cylinder(P.TUBE_R, P.BAR_Z, segments=16, base='bottom'); move(post, x, 0, 0)
        tubes.append(post)
        plate = box(P.BASE_W, P.BASE_W, P.BASE_T, base='bottom'); move(plate, x, 0, 0)
        plates.append(plate)
        collar = cylinder(P.COLLAR_R, P.COLLAR_H, segments=16, base='bottom'); move(collar, x, 0, P.BAR_Z - P.COLLAR_H - P.TUBE_R)
        collars.append(collar)
    t = part('Kit_SlideBar_Tubes', join(*tubes), silver)
    b = part('Kit_SlideBar_Bases', join(*plates), navy)
    c = part('Kit_SlideBar_Collars', join(*collars), cobalt)
    group('Course_SlideBar', t, b, c)
    return b, (P.BAR_L + P.BASE_W, P.BASE_W, P.BASE_T)


def poster():
    """A framed print with a picture light over it. The print itself is a label (KitSigns.cs), so the board is blank."""
    board = box(P.POST_W, P.POST_T, P.POST_H, base='bottom')
    front = -P.POST_T / 2
    bars = []
    for s in (-1, 1):
        side = box(P.POST_FRAME, P.POST_FRAME_OUT, P.POST_H, base='bottom')
        move(side, s * (P.POST_W - P.POST_FRAME) / 2, front - P.POST_FRAME_OUT / 2, 0)
        bars.append(side)
    for z in (0.0, P.POST_H - P.POST_FRAME):
        rail = box(P.POST_W - 2 * P.POST_FRAME, P.POST_FRAME_OUT, P.POST_FRAME, base='bottom')
        move(rail, 0, front - P.POST_FRAME_OUT / 2, z)
        bars.append(rail)
    lamp_z = P.POST_H + P.POST_LAMP_UP
    lamp_y = front - P.POST_LAMP_OUT
    lamp = box(P.POST_LAMP_W, P.POST_LAMP_D, P.POST_LAMP_H); move(lamp, 0, lamp_y, lamp_z)
    bevel(lamp, 0.004, segments=1)
    arms = []
    reach = P.POST_T / 2 - lamp_y
    for s in (-1, 1):
        arm = box(0.012, reach, 0.012); move(arm, s * P.POST_LAMP_W * 0.36, P.POST_T / 2 - reach / 2, lamp_z)
        arms.append(arm)
    strip = box(P.POST_LAMP_W - 0.04, P.POST_LAMP_D - 0.012, 0.003); move(strip, 0, lamp_y, lamp_z - P.POST_LAMP_H / 2 - 0.0015)
    b = part('Kit_Poster_Board', board, pearl)
    f = part('Kit_Poster_Frame', join(*bars), silver)
    l = part('Kit_Poster_Lamp', join(lamp, *arms), silver)
    g = part('Kit_Poster_Glow', strip, glow)
    group('Poster_Stretching', b, f, l, g)
    return b, (P.POST_W, P.POST_T, P.POST_H)


if P.PIECE == 'Course_Platform':
    measured, size = block('Course_Platform', P.PLAT_W, P.PLAT_D, P.PLAT_H)
elif P.PIECE in STEPS:
    measured, size = block(P.PIECE, P.STEP_W, P.STEP_W, STEPS[P.PIECE])
elif P.PIECE == 'Course_Vault':
    measured, size = block('Course_Vault', P.VAULT_W, P.VAULT_D, P.VAULT_H)
elif P.PIECE == 'Course_SlideBar':
    measured, size = slide_bar()
else:
    measured, size = poster()
expect(measured, size=size)
