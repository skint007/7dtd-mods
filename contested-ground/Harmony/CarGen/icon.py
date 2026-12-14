"""Render a car's block icon from its bakes: the body .cgm and the shared wheel .cgm, put
together from <name>.car.json the way CarBundle.cs puts them together. The paint is left at the
baked light grey; blocks.xml tints the icon per colour (CustomIconTint).

    blender -b --factory-startup --python-exit-code 1 -P icon.py -- <work_dir> <name> <out.png> [--az -35] [--el 16] [--res 480]

Writes a square transparent PNG; icons.sh scales it to 160 x 160 for UIAtlases/ItemIconAtlas.
"""
import argparse
import json
import math
import os
import struct
import sys

import bpy
from mathutils import Vector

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


def load(name):
    src = os.path.join(args.work, name)
    with open(os.path.join(src, name + ".cgm"), "rb") as f:
        assert f.read(4) == b"CGM1"
        nv, ni, nb = struct.unpack("<III", f.read(12))
        raw = struct.unpack(f"<{nv * 12}f", f.read(nv * 48))
        idx = struct.unpack(f"<{ni}I", f.read(ni * 4))
    # back from Unity space: (x, y, z) -> (-x, -z, y), and the winding flips again
    verts = [(-raw[i * 12], -raw[i * 12 + 2], raw[i * 12 + 1]) for i in range(nv)]
    uvs = [(raw[i * 12 + 10], raw[i * 12 + 11]) for i in range(nv)]
    normals = [(-raw[i * 12 + 3], -raw[i * 12 + 5], raw[i * 12 + 4]) for i in range(nv)]
    faces = [(idx[i], idx[i + 2], idx[i + 1]) for i in range(0, ni, 3)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name="atlas")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = uvs[me.loops[li].vertex_index]
    # a bake can carry a sliver triangle or two; drop them first (custom normals crash on them)
    if not me.validate(clean_customdata=False) and len(me.vertices) == nv:
        me.normals_split_custom_set_from_vertices(normals)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(ch, srgb=False):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(os.path.join(src, f"{name}_{ch}.png"))
        n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        return n

    nt.links.new(tex("color", True).outputs[0], bsdf.inputs["Base Color"])
    nt.links.new(tex("rough").outputs[0], bsdf.inputs["Roughness"])
    nt.links.new(tex("metal").outputs[0], bsdf.inputs["Metallic"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.uv_map = "atlas"
    nt.links.new(tex("normal").outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    me.materials.append(m)
    return me


body = load(args.name)
wheel = load("cgCarWheel")
car = json.load(open(os.path.join(args.work, args.name, args.name + ".car.json")))
objs = [bpy.data.objects.new("body", body)]
s = car["wheel_r"] / 0.33
sx = car["wheel_w"] / 0.22
for ux, uy, uz in car["wheels"]:
    o = bpy.data.objects.new("wheel", wheel)
    # Unity (x, y, z) -> Blender (-x, -z, y); the wheel's hubcap faces Blender +x, so the
    # wheels on Blender -x are mirrored (Unity +x, as CarBundle.cs does)
    bx, by, bz = -ux, -uz, uy
    o.location = (bx, by, bz)
    o.scale = (sx * (1 if bx > 0 else -1), s, s)
    objs.append(o)
for o in objs:
    scene.collection.objects.link(o)
bpy.context.view_layer.update()

scene.render.engine = "CYCLES"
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
