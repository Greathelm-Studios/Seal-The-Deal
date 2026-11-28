"""Build the pistol reload's gun-relative left palm guide. Pass the output FBX after --."""
import sys
from pathlib import Path

import bpy


def make_empty(name, parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.parent = parent
    return obj


bpy.ops.wm.read_factory_settings(use_empty=True)
root = make_empty("PistolReloadRack")
palm = make_empty("RackPalm", root)

# Fractions of the existing reload, in the resting pistol's space (right, up, forward).
# The arm solver follows the moving slide from contact until release.
poses = [
    (0,   (0.000, -0.049, -0.030)),
    (60,  (0.000, -0.049, -0.030)),
    (66,  (-0.037, 0.012, -0.074)),
    (70,  (-0.026, 0.063, -0.057)),
    (74,  (0.000, 0.074, -0.028)),
    (85,  (0.000, 0.074, -0.028)),
    (89,  (-0.030, 0.090, -0.041)),
    (95,  (-0.083, 0.042, -0.070)),
    (100, (-0.095, -0.006, -0.081)),
]

scene = bpy.context.scene
scene.name = "PistolReloadRack"
scene.frame_start, scene.frame_end = 0, 100
scene.render.fps = 100
for frame, (right, up, forward) in poses:
    palm.location = (-right, -forward, up)
    palm.keyframe_insert(data_path="location", frame=frame)
scene.frame_set(0)

destination = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
bpy.ops.export_scene.fbx(
    filepath=str(destination), object_types={"EMPTY"}, axis_forward="-Z", axis_up="Y",
    apply_scale_options="FBX_SCALE_ALL", bake_anim_use_nla_strips=False,
    bake_anim_use_all_actions=False, bake_anim_simplify_factor=0,
)
