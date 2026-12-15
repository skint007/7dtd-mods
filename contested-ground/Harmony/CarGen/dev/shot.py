"""Render baked cars the way the game will draw them, each in a look of its own.

    blender -b --factory-startup -P dev/shot.py -- <work_dir> <out.png> <name>[:key=value,...] ... [--views f,r] [--res 1100x620]

Each car is name:paint=r/g/b,rust=0.4,dirt=0.4,dust=0.3,gloss=0.25,wheel=1,odd=3,paint2=r/g/b,
livery=<png>@u0/v0/du/dv. Several cars are parked side by side.
"""
import math
import os
import sys

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, here)
sys.path.insert(0, os.path.join(here, "..", "ArcadeGen"))

import bpy  # noqa: E402

from cgcars import carbake  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:]


def opt(name, default):
    if name in args:
        i = args.index(name)
        v = args[i + 1]
        del args[i:i + 2]
        return v
    return default


views = opt("--views", "f,r").split(",")
rx, ry = (int(x) for x in opt("--res", "1100x620").split("x"))
samples = int(opt("--samples", "48"))
gap = float(opt("--gap", "0.9"))
work, out = args[0], os.path.abspath(args[1])
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
x = 0.0
lo_all, hi_all = [1e9] * 3, [-1e9] * 3
for item in args[2:]:
    name, _, rest = item.partition(":")
    look = dict(paint=(0.3, 0.035, 0.03), rust=0.35, dirt=0.4, dust=0.3, gloss=0.25)
    wheel = 0
    for kv in filter(None, rest.split(",")):
        k, v = kv.split("=")
        if k in ("paint", "paint2"):
            look[k] = tuple(float(c) for c in v.split("/"))
        elif k == "wheel":
            wheel = int(v)
        elif k == "odd":
            look[k] = int(v)
        elif k == "livery":
            img, rect = v.split("@")
            look[k] = dict(image=img, rect=tuple(float(c) for c in rect.split("/")))
        else:
            look[k] = float(v)
    objs, car = carbake.load_car(work, name, look, wheel)
    w = car["width"]
    x += w / 2
    for o in objs:
        o.location.x += x
    for i, (a, b) in enumerate(((x - w / 2, x + w / 2), (-car["length"] / 2, car["length"] / 2), (0.0, car["roof"]))):
        lo_all[i], hi_all[i] = min(lo_all[i], a), max(hi_all[i], b)
    x += w / 2 + gap
carbake.studio(scene)
centre = [(a + b) / 2 for a, b in zip(lo_all, hi_all)]
centre[2] = 0.65
radius = max(hi_all[0] - lo_all[0], (hi_all[1] - lo_all[1]) * 0.8) / 2 + 0.3
VIEWS = {"f": (-32, 9, 60), "s": (-90, 4, 80), "r": (148, 10, 60), "fr": (0, 6, 70), "re": (180, 6, 70), "t": (-50, 40, 60), "f2": (30, 12, 60)}
shots = carbake.shoot(scene, centre, radius, out, [VIEWS[v] for v in views], res=(rx, ry), samples=samples)
print("SHOTS", " ".join(shots))
