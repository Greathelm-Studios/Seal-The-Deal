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

# Frames at 100 fps in pistol space (right, up, forward). The gripped palm drives the slide.
poses = [
    (0,   (0.000, -0.049, -0.030)),
    (66,  (0.000, -0.049, -0.030)),
    (74,  (-0.040, 0.025, -0.071)),
    (81,  (-0.020, 0.072, -0.045)),
    (85,  (0.000, 0.074, -0.028)),
    (89,  (0.000, 0.074, -0.028)),
    (95,  (0.000, 0.074, -0.035)),
    (105, (0.000, 0.074, -0.059)),
    (111, (0.000, 0.074, -0.068)),
    (116, (0.000, 0.074, -0.068)),
    (121, (-0.026, 0.090, -0.079)),
    (129, (-0.078, 0.050, -0.091)),
    (136, (-0.095, -0.006, -0.099)),
]

scene = bpy.context.scene
scene.name = "PistolReloadRack"
scene.frame_start, scene.frame_end = poses[0][0], poses[-1][0]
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
