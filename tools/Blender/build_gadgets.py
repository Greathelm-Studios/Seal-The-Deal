import math
import os
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "../../Assets/_Project/Art/Items/Models"))
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, rgba):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
    return mat


def finish_mesh(obj, smooth=True, bevel_width=0.0, bevel_segs=2):
    if bevel_width > 0.0:
        bev = obj.modifiers.new("Bevel", "BEVEL")
        bev.width = bevel_width
        bev.segments = bevel_segs
        bev.limit_method = "ANGLE"
        bev.angle_limit = math.radians(32.0)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=bev.name)
    if smooth:
        for poly in obj.data.polygons:
            poly.use_smooth = True


def add_box(bm, size, center=(0, 0, 0), rot_deg=(0, 0, 0)):
    sx, sy, sz = size
    mat = (
        Matrix.Translation(center)
        @ Euler(tuple(math.radians(a) for a in rot_deg), "XYZ").to_matrix().to_4x4()
        @ Matrix.Diagonal((sx, sy, sz, 1.0))
    )
    bmesh.ops.create_cube(bm, size=1.0, matrix=mat)


def make_mesh_obj(name, bm, mat, loc=(0, 0, 0)):
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    bpy.context.scene.collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def export_fbx(filename):
    path = os.path.join(OUT_DIR, filename)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )
    print(f"Exported {path}")


def build_wet_floor_sign():
    clear_scene()
    m_yellow = make_mat("WetFloorYellow", (0.98, 0.82, 0.05, 1.0))
    m_dark = make_mat("GrenadeCaseDark", (0.08, 0.08, 0.09, 1.0))

    # Two angled A-frame boards with top carry-handle bridge and moulded feet
    bm = bmesh.new()
    tilt = 14.0
    tan_t = math.tan(math.radians(tilt))

    def y_board(sign_v, z_v):
        return sign_v * max(0.012, 0.148 - z_v * tan_t)

    for sign in (1.0, -1.0):
        add_box(bm, (0.30, 0.018, 0.50), center=(0.0, y_board(sign, 0.255), 0.255), rot_deg=(sign * tilt, 0.0, 0.0))
        add_box(bm, (0.055, 0.018, 0.095), center=(-0.1225, y_board(sign, 0.55), 0.55), rot_deg=(sign * tilt, 0.0, 0.0))
        add_box(bm, (0.055, 0.018, 0.095), center=(0.1225, y_board(sign, 0.55), 0.55), rot_deg=(sign * tilt, 0.0, 0.0))
        add_box(bm, (0.30, 0.020, 0.036), center=(0.0, y_board(sign, 0.608), 0.608), rot_deg=(sign * tilt, 0.0, 0.0))
        add_box(bm, (0.052, 0.038, 0.026), center=(-0.124, y_board(sign, 0.013), 0.013))
        add_box(bm, (0.052, 0.038, 0.026), center=(0.124, y_board(sign, 0.013), 0.013))
    body = make_mesh_obj("SignBody", bm, m_yellow)
    finish_mesh(body, smooth=True, bevel_width=0.004, bevel_segs=2)

    # Dark trim: hinged top cap, inner spreader latches, and crisp caution exclamation mark on both faces
    bm_trim = bmesh.new()
    add_box(bm_trim, (0.31, 0.036, 0.024), center=(0.0, 0.0, 0.625))
    add_box(bm_trim, (0.016, 0.16, 0.014), center=(-0.146, 0.0, 0.28))
    add_box(bm_trim, (0.016, 0.16, 0.014), center=(0.146, 0.0, 0.28))
    for sign in (1.0, -1.0):
        dy_off = sign * 0.010
        add_box(bm_trim, (0.042, 0.008, 0.165), center=(0.0, y_board(sign, 0.38) + dy_off, 0.38), rot_deg=(sign * tilt, 0.0, 0.0))
        add_box(bm_trim, (0.042, 0.008, 0.042), center=(0.0, y_board(sign, 0.25) + dy_off, 0.25), rot_deg=(sign * tilt, 0.0, 0.0))
    trim = make_mesh_obj("SignTrim", bm_trim, m_dark)
    finish_mesh(trim, smooth=False, bevel_width=0.002, bevel_segs=1)

    export_fbx("WetFloorSign.fbx")


def build_fire_extinguisher():
    clear_scene()
    m_red = make_mat("ExtinguisherRed", (0.80, 0.08, 0.06, 1.0))
    m_dark = make_mat("GrenadeCaseDark", (0.08, 0.08, 0.09, 1.0))
    m_label = make_mat("ExtinguisherLabel", (0.93, 0.92, 0.86, 1.0))

    # Pressurized tank with domed shoulder & rolled base skirt (using bmesh lathe-style UV sphere + cylinder blend)
    bm = bmesh.new()
    # Lower skirt & main cylinder body (z: 0.0 .. 0.37)
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=28,
        radius1=0.096, radius2=0.096, depth=0.35,
        matrix=Matrix.Translation((0.0, 0.0, 0.185))
    )
    # Domed top shoulder (z: 0.35 .. 0.445)
    bmesh.ops.create_uvsphere(
        bm, u_segments=28, v_segments=14, radius=0.096,
        matrix=Matrix.Translation((0.0, 0.0, 0.355)) @ Matrix.Diagonal((1.0, 1.0, 0.85, 1.0))
    )
    # Base protector foot ring
    bmesh.ops.create_cone(
        bm, cap_ends=True, cap_tris=False, segments=28,
        radius1=0.099, radius2=0.099, depth=0.025,
        matrix=Matrix.Translation((0.0, 0.0, 0.0125))
    )
    tank = make_mesh_obj("Tank", bm, m_red)
    finish_mesh(tank, smooth=True, bevel_width=0.003, bevel_segs=2)

    # Instruction band label wrapped round the mid-body
    bm_lbl = bmesh.new()
    bmesh.ops.create_cone(
        bm_lbl, cap_ends=False, cap_tris=False, segments=28,
        radius1=0.0975, radius2=0.0975, depth=0.145,
        matrix=Matrix.Translation((0.0, 0.0, 0.23))
    )
    lbl = make_mesh_obj("Label", bm_lbl, m_label)
    finish_mesh(lbl, smooth=True)

    # Valve neck, carry handle, squeeze lever, pressure gauge pod, curved discharge horn (Z-up, +Y forward)
    bm_dark = bmesh.new()
    # Collar + valve block
    bmesh.ops.create_cone(bm_dark, cap_ends=True, cap_tris=False, segments=20, radius1=0.036, radius2=0.032, depth=0.065, matrix=Matrix.Translation((0.0, 0.0, 0.46)))
    add_box(bm_dark, (0.044, 0.065, 0.045), center=(0.0, 0.0, 0.495))
    # Carry handle & trigger lever angled back
    add_box(bm_dark, (0.024, 0.11, 0.016), center=(0.0, -0.055, 0.505), rot_deg=(4.0, 0.0, 0.0))
    add_box(bm_dark, (0.020, 0.115, 0.014), center=(0.0, -0.058, 0.535), rot_deg=(-12.0, 0.0, 0.0))
    # Pressure gauge housing facing front/side
    bmesh.ops.create_cone(bm_dark, cap_ends=True, cap_tris=False, segments=16, radius1=0.018, radius2=0.018, depth=0.018, matrix=Matrix.Translation((0.03, 0.02, 0.495)) @ Euler((0.0, math.radians(90.0), 0.0), "XYZ").to_matrix().to_4x4())
    # Discharge tube & flared horn pointing forward (+Y)
    bmesh.ops.create_cone(bm_dark, cap_ends=True, cap_tris=False, segments=16, radius1=0.016, radius2=0.014, depth=0.10, matrix=Matrix.Translation((0.0, 0.075, 0.488)) @ Euler((math.radians(90.0), 0.0, 0.0), "XYZ").to_matrix().to_4x4())
    bmesh.ops.create_cone(bm_dark, cap_ends=True, cap_tris=False, segments=18, radius1=0.015, radius2=0.034, depth=0.105, matrix=Matrix.Translation((0.0, 0.17, 0.482)) @ Euler((math.radians(98.0), 0.0, 0.0), "XYZ").to_matrix().to_4x4())
    hardware = make_mesh_obj("ValveHardware", bm_dark, m_dark)
    finish_mesh(hardware, smooth=True, bevel_width=0.002, bevel_segs=1)

    export_fbx("FireExtinguisher.fbx")


def build_grenade_case():
    clear_scene()
    m_red = make_mat("GrenadeCaseRed", (0.78, 0.10, 0.08, 1.0))
    m_hazard = make_mat("GrenadeCaseHazard", (0.98, 0.80, 0.05, 1.0))
    m_dark = make_mat("GrenadeCaseDark", (0.08, 0.08, 0.09, 1.0))
    m_lamp = make_mat("GrenadeCaseLamp", (0.25, 0.03, 0.02, 1.0))

    # Main clam-shell tactical case with chamfered lid ribs
    bm_shell = bmesh.new()
    add_box(bm_shell, (0.45, 0.33, 0.078), center=(0.0, 0.0, 0.040))
    add_box(bm_shell, (0.455, 0.335, 0.048), center=(0.0, 0.0, 0.104))
    # Lid structural ribs
    for rx in (-0.15, -0.05, 0.05, 0.15):
        add_box(bm_shell, (0.022, 0.29, 0.008), center=(rx, 0.0, 0.130))
    shell = make_mesh_obj("Shell", bm_shell, m_red)
    finish_mesh(shell, smooth=True, bevel_width=0.007, bevel_segs=2)

    # Central yellow hazard stripe collar
    bm_haz = bmesh.new()
    add_box(bm_haz, (0.085, 0.342, 0.132), center=(0.0, 0.0, 0.067))
    hazard = make_mesh_obj("HazardBand", bm_haz, m_hazard)
    finish_mesh(hazard, smooth=True, bevel_width=0.004, bevel_segs=2)

    # Dark hardware: perimeter gasket, ergonomic grip handle, twin front latches, keypad bezel & keys
    bm_dark = bmesh.new()
    # Seam gasket between base & lid
    add_box(bm_dark, (0.460, 0.340, 0.012), center=(0.0, 0.0, 0.080))
    # Carry handle posts + grip bar (-Y front)
    add_box(bm_dark, (0.024, 0.045, 0.026), center=(-0.068, -0.185, 0.065))
    add_box(bm_dark, (0.024, 0.045, 0.026), center=(0.068, -0.185, 0.065))
    add_box(bm_dark, (0.160, 0.028, 0.028), center=(0.0, -0.205, 0.065))
    # Dual tactical latches
    for lx in (-0.14, 0.14):
        add_box(bm_dark, (0.045, 0.020, 0.055), center=(lx, -0.172, 0.082))
    # Keypad block (+X, +Y top-right)
    add_box(bm_dark, (0.115, 0.135, 0.018), center=(0.138, 0.045, 0.135))
    # Status LED collar bezel (-X, +Y)
    bmesh.ops.create_cone(bm_dark, cap_ends=True, cap_tris=False, segments=16, radius1=0.032, radius2=0.028, depth=0.014, matrix=Matrix.Translation((-0.14, 0.05, 0.133)))
    hardware = make_mesh_obj("CaseHardware", bm_dark, m_dark)
    finish_mesh(hardware, smooth=True, bevel_width=0.002, bevel_segs=1)

    # Separate WarningLight object so GrenadeCase._light Renderer blinks ONLY the LED lens!
    bm_lamp = bmesh.new()
    bmesh.ops.create_uvsphere(bm_lamp, u_segments=16, v_segments=10, radius=0.023, matrix=Matrix.Translation((-0.14, 0.05, 0.140)) @ Matrix.Diagonal((1.0, 1.0, 0.72, 1.0)))
    lamp = make_mesh_obj("Warning light", bm_lamp, m_lamp)
    finish_mesh(lamp, smooth=True)

    export_fbx("GrenadeCase.fbx")


if __name__ == "__main__":
    build_wet_floor_sign()
    build_fire_extinguisher()
    build_grenade_case()
