"""Build one arcade machine: geometry, worn materials, baked textures, mesh, preview.

    blender -b --factory-startup --python-exit-code 1 -P make.py -- <machine> --out <dir> [--art <dir>] [--size 2048] [--samples 24]

<machine> is a module in machines/ with a build() that returns a cgarcade.build.Builder, or
module:variant for a module that builds several (upright:gator).
"""
import argparse
import importlib
import os
import sys

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, here)

import bpy  # noqa: E402

from cgarcade import bake  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("machine")
ap.add_argument("--art", default=os.path.join(here, "art"))
ap.add_argument("--out", required=True)
ap.add_argument("--size", type=int, default=2048)
ap.add_argument("--samples", type=int, default=24)
ap.add_argument("--gpu", action="store_true")
ap.add_argument("--no-preview", action="store_true")
ap.add_argument("--blend", action="store_true", help="also save the .blend for a look by hand")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)

modname, _, variant = args.machine.partition(":")
mod = importlib.import_module(f"machines.{modname}")
b = mod.build(variant) if variant else mod.build()
out = os.path.join(args.out, b.name)
# A builder may ask for more maps than the usual five (channels: "glow" for a part that lights up) and its own
# preview angles (views); otherwise the module's VIEWS.
info = bake.process(b, out, args.art, size=args.size, samples=args.samples, wear=b.block.get("wear", 1.0),
                    gpu=args.gpu, do_preview=not args.no_preview,
                    views=getattr(b, "views", None) or getattr(mod, "VIEWS", None),
                    channels=getattr(b, "channels", None) or bake.CHANNELS)
if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, f"{b.name}.blend"))
print("DONE", info["name"], info["tris"], "tris")
