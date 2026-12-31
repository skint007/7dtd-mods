"""Build one train car or truck: geometry, worn materials, baked textures, mesh, preview.

    blender -b --factory-startup --python-exit-code 1 -P make.py -- <model> --out <dir> [--size 2048] [--samples 16]
    blender -b --factory-startup --python-exit-code 1 -P make.py -- <model> --look <png> [--trucks]

<model> is a module in trains/ (boxcar, hopper, ...) or module:variant (truck:freight, truck:switcher).
--look renders the bare geometry, coloured by material, with back faces culled as the game draws
them, in a few seconds: use it while shaping. --trucks puts stand-in trucks under a car in --look.

A car's bake folder also gets <name>.train.json (see trains/kit.py: describe), in Unity space
(x right, y up, z toward the car's B end; metres from the middle of the car on the rails), which
bundle.sh and blocks.py read.
"""
import argparse
import importlib
import json
import math
import os
import sys

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)
sys.path.insert(0, os.path.join(here, "..", "CarGen"))
sys.path.insert(0, os.path.join(here, "..", "ArcadeGen"))

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

from cgcars import carbake  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("model")
ap.add_argument("--art", default=os.path.join(here, "art"))
ap.add_argument("--out")
ap.add_argument("--look")
ap.add_argument("--views", help="az,el;az,el;... for --look")
ap.add_argument("--trucks", action="store_true")
ap.add_argument("--size", type=int, default=2048)
ap.add_argument("--samples", type=int, default=16)
ap.add_argument("--no-preview", action="store_true")
ap.add_argument("--blend", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)

modname, _, variant = args.model.partition(":")
mod = importlib.import_module(f"trains.{modname}")
b = mod.build(variant) if variant else mod.build()


def flat_look(builder, obj):
    for key in builder.slots:
        spec = builder.specs[key]
        c = spec.get("color", (0.5, 0.5, 0.5))
        if key.startswith("paint"):
            c = (0.42, 0.16, 0.1)
        m = bpy.data.materials.new(key)
        m.diffuse_color = (*c, 1)
        obj.data.materials.append(m)


def look(builder, png):
    """Quick workbench renders, flat colours per material, back faces culled."""
    obj = builder.finish()
    flat_look(builder, obj)
    objs = [obj]
    meta = builder.car or {}
    if args.trucks and meta.get("trucks"):
        tmod = importlib.import_module("trains.truck")
        for y, kind in meta["trucks"]:
            tb = tmod.build(kind)
            tobj = tb.finish()
            flat_look(tb, tobj)
            tobj.location = (0, y, 0)
            objs.append(tobj)
    scene = bpy.context.scene
    try:
        scene.render.engine = "BLENDER_WORKBENCH"
    except TypeError as e:
        raise RuntimeError(str(e))
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.show_cavity = True
    shading.show_backface_culling = True
    shading.show_object_outline = False
    scene.render.resolution_x, scene.render.resolution_y = 1400, 800
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)])
    hi = Vector([max(p[i] for p in pts) for i in range(3)])
    centre, radius = (lo + hi) / 2, (hi - lo).length / 2
    cam_d = bpy.data.cameras.new("cam")
    cam_d.lens = 50
    cam = bpy.data.objects.new("cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam
    dist = radius / math.tan(cam_d.angle / 2) * 0.95
    views = getattr(mod, "LOOK", ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50)))
    if args.views:
        views = [tuple(float(v) for v in p.split(",")) for p in args.views.split(";")]
    out = []
    for i, view in enumerate(views):
        az, el = view[0], view[1]
        zoom = view[2] if len(view) > 2 else 1.0
        a, e = math.radians(az), math.radians(el)
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        c = centre if len(view) < 6 else Vector(view[3:6])
        cam.location = c + d * dist / zoom
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = png.replace(".png", f"_{i}.png")
        bpy.ops.render.render(write_still=True)
        out.append(scene.render.filepath)
    print("LOOK", " ".join(out))


if args.look:
    look(b, os.path.abspath(args.look))
    sys.exit(0)


def unity(p):
    return [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]


out = os.path.join(args.out, b.name)
layout = os.path.join(out, f"{b.name}.train.json")
if os.path.exists(layout):
    os.remove(layout)
meta = dict(b.car or {})
if meta.get("livery"):
    # carbake lays the livery from the front bumper back: here the A end's coupler face
    b.car = dict(meta, L=meta["L"])
info = carbake.process(b, out, args.art, size=args.size, samples=args.samples, wear=b.block.get("wear", 1.0),
                       do_preview=not args.no_preview, views=getattr(mod, "VIEWS", None),
                       look=dict(paint=(0.32, 0.12, 0.08), rust=0.55, dirt=0.5, dust=0.35, gloss=0.3))
# Unity x = -Blender x and Unity z = -Blender y, so Unity's low corner comes from Blender's high x and y
train = dict(name=b.name, size=info["size"], lo=unity((info["hi"][0], info["hi"][1], info["lo"][2])),
             hi=unity((info["lo"][0], info["lo"][1], info["hi"][2])), tris=info["tris"])
if "trucks" in meta:
    # Blender y -> Unity -z: the A end (-y) is Unity +z
    train.update(length=meta["L"], width=meta["W"], height=meta["H"],
                 trucks=[dict(z=round(-y, 4), kind=k) for y, k in meta["trucks"]],
                 livery_kind=meta.get("livery_kind", ""), palette=meta.get("palette", "freight"),
                 odd_ok=meta.get("odd_ok", 0), windows=meta.get("windows", 0), deck=meta.get("deck"),
                 wrecks=meta.get("wrecks", []), loot=meta.get("loot", False), title=b.block.get("title", b.name),
                 panels=max(b.panel_of.values()))
else:
    train.update(truck=meta.get("truck"), wheel_r=meta.get("wheel_r"), base=meta.get("base"), centre_z=meta.get("centre_z"))
with open(layout + ".tmp", "w") as f:
    json.dump(train, f, indent=1)
os.replace(layout + ".tmp", layout)
if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{b.name}.blend"))
print("DONE", info["name"], info["tris"], "tris")
