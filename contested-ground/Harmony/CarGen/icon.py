"""Render a car's block icon from its bakes: the body and wheels put together from
<name>.car.json the way CarBundle.cs puts them together, in a plain light paint that blocks.xml
tints per colour (CustomIconTint).

    blender -b --factory-startup --python-exit-code 1 -P icon.py -- <work_dir> <name> <out.png> [--az -38] [--el 16] [--res 480]

Writes a square transparent PNG; build_all.sh scales it to 160 x 160 for UIAtlases/ItemIconAtlas.
"""
import argparse
import math
import os
import sys

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)
sys.path.insert(0, os.path.join(here, "..", "ArcadeGen"))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

from cgcars import carbake  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("work")
ap.add_argument("name")
ap.add_argument("out")
ap.add_argument("--az", type=float, default=-38)
ap.add_argument("--el", type=float, default=16)
ap.add_argument("--res", type=int, default=480)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
scene = bpy.context.scene
objs, car = carbake.load_car(args.work, args.name, dict(paint=(0.78, 0.78, 0.78), rust=0.15, dirt=0.2, dust=0.1, gloss=0.3))
bpy.context.view_layer.update()

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 48
scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.render.resolution_x = scene.render.resolution_y = args.res
scene.view_settings.view_transform = "Standard"
world = bpy.data.worlds.new("w")
scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.8, 0.82, 0.85, 1)
bg.inputs[1].default_value = 0.5

pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
lo = Vector([min(p[i] for p in pts) for i in range(3)])
hi = Vector([max(p[i] for p in pts) for i in range(3)])
centre = (lo + hi) / 2
a, e = math.radians(args.az), math.radians(args.el)
d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
cam_d = bpy.data.cameras.new("cam")
cam_d.type = "ORTHO"
cam = bpy.data.objects.new("cam", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam
cam.location = centre + d * 12
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
right = Vector((d.y, -d.x, 0)).normalized()
up = d.cross(right) * -1
ext = max(max(abs((p - centre).dot(right)), abs((p - centre).dot(up))) for p in pts)
cam_d.ortho_scale = ext * 2 * 1.04
for loc, energy in ((d * 3 + right * 2.5 + Vector((0, 0, 3)), 230), (d * 3 - right * 3, 70)):
    ld = bpy.data.lights.new("l", "AREA")
    ld.energy, ld.size = energy * max(1.0, ext), 3.0
    lo_ = bpy.data.objects.new("l", ld)
    scene.collection.objects.link(lo_)
    lo_.location = centre + loc
    lo_.rotation_euler = (-loc).to_track_quat("-Z", "Y").to_euler()

scene.render.filepath = args.out
bpy.ops.render.render(write_still=True)
print("ICON", args.out)
