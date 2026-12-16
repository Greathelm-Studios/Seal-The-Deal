"""Lobby wall and ceiling detail: pieces laid over the plain kit walls and ceiling panels of the atrium.

Build one piece:
  node <skill>/scripts/mdl.mjs build ArtSource/Kit/lobby_shell.py --out ArtSource/Kit/build/<PIECE>.blend --set PIECE=<PIECE>

Pieces: Wall_Pilaster_Lobby, Wall_Skirting_Lobby_4m, Wall_Cornice_Lobby_4m, Ceiling_Coffer_4x4.
Wall pieces: pivot on the wall face at the floor (or the piece's underside), centred on X; the detail stands off the
wall toward -Y, which is Unity +Z. The coffer's pivot is the centre of a 4 m bay on the ceiling; it hangs down.
All are symmetric in X, so the X flip on export does not matter. No colliders: none stands more than 0.15 m off a wall.
"""
from modelkit import *

P = params(
    PIECE='Wall_Pilaster_Lobby',
    EDGE=0.008,
    BAY=4.0,                                   # kit bay (LobbySceneSetup.Bay)
    # ---- Pilaster: floor to the underside of the hall's ceiling panels (LobbySceneSetup.PanelUnderside = 8.58)
    PIL_H=8.58, PIL_W=0.3, PIL_D=0.1,
    PIL_BASE_H=0.3, PIL_BASE_OUT=0.03,         # dark foot, this much wider and deeper than the shaft
    PIL_STRIP_W=0.05, PIL_STRIP_D=0.012,       # aluminium line down the shaft's face
    PIL_COLLAR_Z=4.3, PIL_COLLAR_H=0.2,        # cobalt collar across the storey band (walls are 4.3, storeys 4.5)
    PIL_CAP_H=0.12, PIL_CAP_OUT=0.05,
    # ---- Skirting
    SKIRT_H=0.12, SKIRT_D=0.025, SKIRT_LINE=0.015,
    # ---- Cornice: 0.2 high so it covers the storey band exactly
    CORN_H=0.2, CORN_D=0.06, CORN_LIP_H=0.06, CORN_LIP_D=0.11, CORN_LINE=0.012,
    # ---- Coffer: a stepped frame round one ceiling bay. WHY 0.14 deep: the ceiling ribbons hang 0.16 below the panels
    # and must pass under it.
    COF_BEAM_W=0.3, COF_BEAM_H=0.14, COF_STEP_W=0.1, COF_STEP_H=0.07, COF_LINE_W=0.03, COF_LINE_T=0.004,
)

pearl = material('Wall_PaperWhite', (0.96, 0.97, 0.97), roughness=0.3)
navy = material('Trim_Navy', (0.07, 0.1, 0.2), roughness=0.5)
silver = material('Frame_Aluminium', (0.78, 0.82, 0.85), metallic=0.85, roughness=0.35)
cobalt = material('Accent_Cobalt', (0.14, 0.31, 0.73), roughness=0.5)


def off_wall(w, d, h, z=0.0):
    """A box w wide and h high standing d off the wall face (y = 0), its underside at z."""
    bm = box(w, d, h, base='bottom')
    move(bm, 0, -d / 2, z)
    return bm


def pilaster():
    shaft = off_wall(P.PIL_W, P.PIL_D, P.PIL_H)
    bevel(shaft, 0.02, segments=2)
    base = off_wall(P.PIL_W + 2 * P.PIL_BASE_OUT, P.PIL_D + P.PIL_BASE_OUT, P.PIL_BASE_H)
    bevel(base, P.EDGE, segments=1)
    strip_h = P.PIL_H - P.PIL_BASE_H - P.PIL_CAP_H
    strip = box(P.PIL_STRIP_W, P.PIL_STRIP_D, strip_h, base='bottom')
    move(strip, 0, -P.PIL_D - P.PIL_STRIP_D / 2, P.PIL_BASE_H)
    collar = off_wall(P.PIL_W + 2 * P.PIL_BASE_OUT, P.PIL_D + P.PIL_BASE_OUT, P.PIL_COLLAR_H, P.PIL_COLLAR_Z)
    bevel(collar, P.EDGE, segments=1)
    cap = off_wall(P.PIL_W + 2 * P.PIL_CAP_OUT, P.PIL_D + P.PIL_CAP_OUT, P.PIL_CAP_H, P.PIL_H - P.PIL_CAP_H)
    bevel(cap, P.EDGE, segments=1)
    s = part('Kit_Pilaster_Shaft', join(shaft, cap), pearl)
    b = part('Kit_Pilaster_Base', base, navy)
    l = part('Kit_Pilaster_Strip', strip, silver)
    c = part('Kit_Pilaster_Collar', collar, cobalt)
    group('Wall_Pilaster_Lobby', s, b, l, c)
    return b, (P.PIL_W + 2 * P.PIL_BASE_OUT, P.PIL_D + P.PIL_BASE_OUT, P.PIL_BASE_H)


def skirting():
    body = off_wall(P.BAY, P.SKIRT_D, P.SKIRT_H)
    line = off_wall(P.BAY, P.SKIRT_D + 0.006, P.SKIRT_LINE, P.SKIRT_H)
    b = part('Kit_Skirting_Body', body, navy)
    l = part('Kit_Skirting_Line', line, silver)
    group('Wall_Skirting_Lobby_4m', b, l)
    return b, (P.BAY, P.SKIRT_D, P.SKIRT_H)


def cornice():
    band = off_wall(P.BAY, P.CORN_D, P.CORN_H - P.CORN_LIP_H)
    lip = off_wall(P.BAY, P.CORN_LIP_D, P.CORN_LIP_H, P.CORN_H - P.CORN_LIP_H)
    line = off_wall(P.BAY, P.CORN_D + 0.006, P.CORN_LINE, 0.04)
    b = part('Kit_Cornice_Band', join(band, lip), pearl)
    l = part('Kit_Cornice_Line', line, silver)
    group('Wall_Cornice_Lobby_4m', b, l)
    return l, (P.BAY, P.CORN_D + 0.006, P.CORN_LINE)


def ring(outer, width, depth, z_top):
    """A square frame of four beams, outer side `outer`, hanging from z_top. The beams butt, they do not overlap."""
    along_x = box(outer, width, depth)
    across = box(width, outer - 2 * width, depth)
    pieces = []
    for s in (-1, 1):
        a = along_x.copy(); move(a, 0, s * (outer - width) / 2, z_top - depth / 2); pieces.append(a)
        c = across.copy(); move(c, s * (outer - width) / 2, 0, z_top - depth / 2); pieces.append(c)
    return join(*pieces)


def coffer():
    # Half a beam each side of the bay line, so neighbouring bays make one full beam.
    half = P.COF_BEAM_W / 2
    frame = ring(P.BAY, half, P.COF_BEAM_H, 0.0)
    step = ring(P.BAY - 2 * half, P.COF_STEP_W, P.COF_STEP_H, 0.0)
    line = ring(P.BAY - half, P.COF_LINE_W, P.COF_LINE_T, -P.COF_BEAM_H)
    f = part('Kit_Coffer_Frame', join(frame, step), pearl)
    l = part('Kit_Coffer_Line', line, navy)
    group('Ceiling_Coffer_4x4', f, l)
    return f, (P.BAY, P.BAY, P.COF_BEAM_H)


BUILDERS = {
    'Wall_Pilaster_Lobby': pilaster,
    'Wall_Skirting_Lobby_4m': skirting,
    'Wall_Cornice_Lobby_4m': cornice,
    'Ceiling_Coffer_4x4': coffer,
}
measured, size = BUILDERS[P.PIECE]()
expect(measured, size=size)
