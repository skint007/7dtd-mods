"""Beauty renders of a car's geometry with stand-in materials (glossy paint, glass, chrome) under a
sky, to judge how real the shape looks before anything is baked.

    blender -b --factory-startup -P dev/beauty.py -- <car> <out.png> [--paint r,g,b] [--views a,b,c] [--samples 48] [--res 1280x720]
"""
import importlib
import math
import os
import sys

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, here)
sys.path.insert(0, os.path.join(here, "..", "ArcadeGen"))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]


def opt(name, default):
    return args[args.index(name) + 1] if name in args else default


name, out = args[0], os.path.abspath(args[1])
paint = tuple(float(x) for x in opt("--paint", "0.35,0.03,0.03").split(","))
samples = int(opt("--samples", "48"))
rx, ry = (int(x) for x in opt("--res", "1280x720").split("x"))
VIEWS = {"f": (-32, 9, 60), "s": (-90, 4, 80), "r": (148, 10, 60), "fr": (0, 6, 70), "re": (180, 6, 70), "t": (-50, 40, 60),
         "f2": (38, 14, 60), "hi": (-25, 25, 60), "lo": (-28, 3, 45), "in": None}
views = opt("--views", "f,s,r").split(",")

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
mod = importlib.import_module(f"cars.{name}")
b = mod.build()
obj = b.finish()
scene = bpy.context.scene

LOOKS = {
    "paint": dict(color=paint, metallic=0.35, rough=0.32, coat=1.0),
    "glass": dict(color=(0.012, 0.016, 0.016), rough=0.02, alpha=0.72, spec=1.0),
    "lens": dict(color=(0.9, 0.9, 0.9), rough=0.02, alpha=0.18, spec=1.0),
    "lens_red": dict(color=(0.5, 0.01, 0.01), rough=0.05, alpha=0.8, spec=1.0),
    "lens_amber": dict(color=(0.8, 0.3, 0.02), rough=0.05, alpha=0.8, spec=1.0),
    "chrome": dict(color=(0.9, 0.9, 0.9), metallic=1.0, rough=0.06),
    "lamp": dict(color=(0.95, 0.95, 0.95), metallic=1.0, rough=0.12),
    "trim": dict(color=(0.02, 0.02, 0.02), rough=0.5),
    "rubber": dict(color=(0.012, 0.012, 0.012), rough=0.8),
    "tyre": dict(color=(0.015, 0.015, 0.015), rough=0.85),
    "under": dict(color=(0.02, 0.02, 0.02), rough=0.9),
    "rim": dict(color=(0.75, 0.75, 0.77), metallic=1.0, rough=0.25),
    "gap": dict(color=(0.0, 0.0, 0.0), rough=1.0),
}


def material(key, spec):
    look = LOOKS.get(key, dict(color=spec.get("color", (0.3, 0.3, 0.3)), rough=spec.get("rough", 0.6) if isinstance(spec.get("rough", 0.6), float) else 0.6))
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*look["color"], 1)
    bsdf.inputs["Roughness"].default_value = look.get("rough", 0.5)
    bsdf.inputs["Metallic"].default_value = look.get("metallic", 0.0)
    if "coat" in look:
        bsdf.inputs["Coat Weight"].default_value = look["coat"]
        bsdf.inputs["Coat Roughness"].default_value = 0.03
    if "alpha" in look:
        bsdf.inputs["Alpha"].default_value = look["alpha"]
    return m


for key in b.slots:
    obj.data.materials.append(material(key, b.specs[key]))

meta = getattr(b, "car", None)
wheel_mod = importlib.import_module("cars.wheel")
if meta:
    style = meta.get("wheel_style", "wheel")
    wb = wheel_mod.build(style)
    wobj = wb.finish()
    for key in wb.slots:
        wobj.data.materials.append(material(key, wb.specs[key]))
    wr, ww = getattr(wheel_mod, "R", 0.33), getattr(wheel_mod, "WIDTH", 0.22)
    for i, (x, y, z) in enumerate(meta["wheels"]):
        o = wobj if i == 0 else bpy.data.objects.new("wheel", wobj.data)
        if i:
            scene.collection.objects.link(o)
        o.location = (x, y, z)
        s = meta["wheel_r"] / wr
        o.scale = (meta["wheel_w"] / ww * (1 if x > 0 else -1), s, s)

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"  # the HIP device crashes here
scene.cycles.samples = samples
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = rx, ry

from cgcars import carbake  # noqa: E402

carbake.studio(scene)

cam_d = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam
L = meta["L"] if meta else 4.5
centre = Vector((0, 0, 0.62))
shots = []
# --cam name:x,y,z,tx,ty,tz,lens adds a hand-placed camera (repeatable)
for k, a in enumerate(args):
    if a == "--cam":
        nm, vals = args[k + 1].split(":")
        VIEWS[nm] = tuple(float(x) for x in vals.split(","))
        views.append(nm)
for v in views:
    if VIEWS[v] is None:  # "in": from the driver's seat, looking down the road over the wheel
        if not (meta and meta.get("seats")):
            continue
        sx, sy, sz = meta["seats"][0][:3]
        VIEWS[v] = (sx, sy + 0.05, sz + 0.68, sx, sy - 3.0, sz + 0.5, 20)
    if len(VIEWS[v]) == 7:
        x, y, z, tx, ty, tz, lens = VIEWS[v]
        cam_d.lens = lens
        cam.location = (x, y, z)
        cam.rotation_euler = (Vector((tx, ty, tz)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = out.replace(".png", f"_{v}.png")
        bpy.ops.render.render(write_still=True)
        shots.append(scene.render.filepath)
        continue
    az, el, lens = VIEWS[v]
    cam_d.lens = lens
    a, e = math.radians(az), math.radians(el)
    d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
    radius = (L / 2) * (1.02 if abs(math.sin(a)) > 0.3 else 0.62) + 0.15
    dist = radius / math.tan(cam_d.angle / 2)
    cam.location = centre + d * dist
    cam.location.z = max(cam.location.z, 0.25)
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = out.replace(".png", f"_{v}.png")
    bpy.ops.render.render(write_still=True)
    shots.append(scene.render.filepath)
print("SHOTS", " ".join(shots))
