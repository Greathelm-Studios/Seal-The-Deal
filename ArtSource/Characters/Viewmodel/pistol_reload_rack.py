"""Build the pistol reload's gun-relative palm contact and orientation. Pass the output FBX after --."""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


def make_empty(name, parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    return obj


bpy.ops.wm.read_factory_settings(use_empty=True)
root = make_empty("PistolReloadRack")
palm = make_empty("RackPalm", root)

# Frames at 100 fps in pistol space (right, up, forward). The gripped palm drives the slide.
poses = [
    (0,   (0.000, -0.049, -0.030)),
    (66,  (0.000, -0.049, -0.030)),
    (74,  (-0.040, 0.025, -0.071)),
    (81,  (-0.020, 0.085, -0.036)),
    (85,  (0.000, 0.0877, -0.019)),
    (89,  (0.000, 0.0877, -0.019)),
    (95,  (0.000, 0.0877, -0.026)),
    (105, (0.000, 0.0877, -0.050)),
    (111, (0.000, 0.0877, -0.059)),
    (116, (0.000, 0.0877, -0.059)),
    (121, (-0.026, 0.103, -0.070)),
    (129, (-0.078, 0.057, -0.082)),
    (136, (-0.095, -0.006, -0.090)),
]

scene = bpy.context.scene
scene.name = "PistolReloadRack"
scene.frame_start, scene.frame_end = poses[0][0], poses[-1][0]
scene.render.fps = 100
game_to_blender = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))
for frame, position in poses:
    palm.location = game_to_blender @ Vector(position)
    palm.keyframe_insert(data_path="location", frame=frame)

yaw, lift, roll = map(math.radians, (65, 6, 8))
fingers = Vector((math.sin(yaw) * math.cos(lift), math.sin(lift), math.cos(yaw) * math.cos(lift)))
thumb_side = Vector((math.cos(yaw), 0, -math.sin(yaw)))
hand_frame = Matrix((thumb_side.cross(fingers), thumb_side, fingers)).transposed() @ Matrix.Rotation(roll, 3, 'Z')
# Unity imports an unrotated FBX empty with a -90 degree X turn.
hand_axes = Matrix.Rotation(math.pi / 2, 3, 'X') @ game_to_blender.transposed()
level_turn = (game_to_blender @ hand_axes).to_quaternion()
contact_turn = (game_to_blender @ hand_frame @ hand_axes).to_quaternion()
contact_turn.make_compatible(level_turn)
palm.rotation_mode = 'QUATERNION'
for frame, turn in ((66, level_turn), (81, contact_turn), (136, contact_turn)):
    palm.rotation_quaternion = turn
    palm.keyframe_insert(data_path="rotation_quaternion", frame=frame)
scene.frame_set(0)

destination = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
bpy.ops.export_scene.fbx(
    filepath=str(destination), object_types={"EMPTY"}, axis_forward="-Z", axis_up="Y",
    apply_scale_options="FBX_SCALE_ALL", bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False, bake_anim_simplify_factor=0,
)
