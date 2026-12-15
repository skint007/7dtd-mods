"""Build one car body or shared part: geometry, worn materials, baked textures, mesh, preview.

    blender -b --factory-startup --python-exit-code 1 -P make.py -- <model> --out <dir> [--size 2048] [--samples 16]
    blender -b --factory-startup --python-exit-code 1 -P make.py -- <model> --look <png>

<model> is a module in cars/ (sedan, pickup, ...) or module:variant (wheel:wheel, wheel:steer).
--look renders the bare geometry, coloured by material, in a few seconds: use it while shaping.

A body's bake folder also gets <name>.car.json: where the wheels, seats, steering wheel and lights
are, in Unity space (x right, y up, z forward; metres from the middle of the car on the ground),
for the Unity script and for the vehicle XML.
"""
import argparse
import importlib
import json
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
ap.add_argument("model")
ap.add_argument("--art", default=os.path.join(here, "art"))
ap.add_argument("--out")
ap.add_argument("--look")
ap.add_argument("--size", type=int, default=2048)
ap.add_argument("--samples", type=int, default=16)
ap.add_argument("--no-preview", action="store_true")
ap.add_argument("--blend", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)

modname, _, variant = args.model.partition(":")
mod = importlib.import_module(f"cars.{modname}")
b = mod.build(variant) if variant else mod.build()


def unity(p):
    return [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]


def look(builder, png):
    """Quick workbench renders from four sides, flat colours per material."""
    obj = builder.finish()
    palette = {}
    for i, key in enumerate(builder.slots):
        spec = builder.specs[key]
        c = spec.get("color", (0.5, 0.5, 0.5))
        m = bpy.data.materials.new(key)
        m.diffuse_color = (*c, 1)
        obj.data.materials.append(m)
        palette[key] = c
    scene = bpy.context.scene
    meta = getattr(builder, "car", None)
    if meta:
        tyre = bpy.data.materials.new("tyre")
        tyre.diffuse_color = (0.02, 0.02, 0.02, 1)
        for x, y, z in meta["wheels"]:
            bpy.ops.mesh.primitive_cylinder_add(radius=meta["wheel_r"], depth=meta["wheel_w"], vertices=40, location=(x, y, z),
                                                rotation=(0, math.pi / 2, 0))
            bpy.context.object.data.materials.append(tyre)
    try:
        scene.render.engine = "BLENDER_WORKBENCH"
    except TypeError as e:
        raise RuntimeError(str(e))
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.show_cavity = True
    shading.show_object_outline = False
    scene.render.resolution_x, scene.render.resolution_y = 1000, 700
    bb = [Vector(c) for c in obj.bound_box]
    lo = Vector((min(c.x for c in bb), min(c.y for c in bb), min(c.z for c in bb)))
    hi = Vector((max(c.x for c in bb), max(c.y for c in bb), max(c.z for c in bb)))
    centre, radius = (lo + hi) / 2, (hi - lo).length / 2
    cam_d = bpy.data.cameras.new("cam")
    cam_d.lens = 50
    cam = bpy.data.objects.new("cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam
    dist = radius / math.tan(cam_d.angle / 2) * 1.0
    views = getattr(mod, "LOOK", ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50)))
    out = []
    for i, (az, el) in enumerate(views):
        a, e = math.radians(az), math.radians(el)
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        cam.location = centre + d * dist
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = png.replace(".png", f"_{i}.png")
        bpy.ops.render.render(write_still=True)
        out.append(scene.render.filepath)
    print("LOOK", " ".join(out))


if args.look:
    look(b, os.path.abspath(args.look))
    sys.exit(0)

out = os.path.join(args.out, b.name)
# the layout is written last, once the mesh and textures are done: a bake that stops part way
# leaves no layout, which vehicles.py and the bundle refuse, rather than an old layout beside
# a new mesh
layout = os.path.join(out, f"{b.name}.car.json")
if os.path.exists(layout):
    os.remove(layout)
info = carbake.process(b, out, args.art, size=args.size, samples=args.samples, wear=b.block.get("wear", 1.0),
                       do_preview=not args.no_preview, views=getattr(mod, "VIEWS3", None))
meta = getattr(b, "car", None)
if meta is not None:
    car = dict(name=b.name, length=meta["L"], width=meta["W"], wheel_r=meta["wheel_r"], wheel_w=meta["wheel_w"], mass=meta["mass"],
               wheels=[unity(w) for w in meta["wheels"]],
               steer=unity(meta["steer"]), steer_tilt=meta["steer_tilt"],
               seats=[dict(pos=unity((x, y, z)), kind=k) for x, y, z, k in meta["seats"]],
               head=[unity(p) for p in meta["lights"]["head"]], tail=[unity(p) for p in meta["lights"]["tail"]],
               roof=round(info["hi"][2], 4), belt=meta["belt"], extra=meta.get("extra", {}),
               wheel_styles="+".join(meta.get("wheel_styles") or [meta.get("wheel_style", "alloy")]),
               panels=meta.get("panels", 0), odd_ok=meta.get("odd_ok", 0), windows=meta.get("windows", 0))
    liv = meta.get("livery")
    if liv:
        # where a livery sits on the side, in the mesh's side-on uv (carbake.export_mesh): x0, x1 back
        # from the front bumper, z0, z1 up from the ground
        y0, y1, zmax = info["lo"][1], info["hi"][1], info["hi"][2]
        u0 = (liv["x"][0] - meta["L"] / 2 - y0) / (y1 - y0)
        u1 = (liv["x"][1] - meta["L"] / 2 - y0) / (y1 - y0)
        car["livery_kind"] = liv["kind"]
        car["livery_rect"] = [round(u0, 4), round(liv["z"][0] / zmax, 4), round(u1 - u0, 4), round((liv["z"][1] - liv["z"][0]) / zmax, 4)]
    with open(layout + ".tmp", "w") as f:
        json.dump(car, f, indent=1)
    os.replace(layout + ".tmp", layout)
if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{b.name}.blend"))
print("DONE", info["name"], info["tris"], "tris")
