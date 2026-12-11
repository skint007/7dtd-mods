"""Render a block icon from a baked machine: the .cgm mesh that goes into the bundle plus its
baked maps. Reading the mesh back from the .cgm also proves that file is whole.

    blender -b --factory-startup --python-exit-code 1 -P icon.py -- <work_dir>/<name> <out.png> [--az -35] [--el 18] [--res 480]

Writes a square transparent PNG; scale it to 160 x 160 for UIAtlases/ItemIconAtlas.
"""
import argparse
import math
import os
import struct
import sys

import bpy
from mathutils import Vector

ap = argparse.ArgumentParser()
ap.add_argument("src")
ap.add_argument("out")
ap.add_argument("--az", type=float, default=-35)
ap.add_argument("--el", type=float, default=18)
ap.add_argument("--res", type=int, default=480)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
name = os.path.basename(os.path.normpath(args.src))

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)

with open(os.path.join(args.src, name + ".cgm"), "rb") as f:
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
me.normals_split_custom_set_from_vertices(normals)
obj = bpy.data.objects.new(name, me)
scene = bpy.context.scene
scene.collection.objects.link(obj)

m = bpy.data.materials.new("icon")
m.use_nodes = True
nt = m.node_tree
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")


def tex(ch, srgb=False):
    n = nt.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(os.path.join(args.src, f"{name}_{ch}.png"))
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

lo = Vector([min(v[i] for v in verts) for i in range(3)])
hi = Vector([max(v[i] for v in verts) for i in range(3)])
centre = (lo + hi) / 2
a, e = math.radians(args.az), math.radians(args.el)
d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
cam_d = bpy.data.cameras.new("cam")
cam_d.type = "ORTHO"
cam = bpy.data.objects.new("cam", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam
cam.location = centre + d * 10
cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
# fit: project the bounding box corners onto the camera plane
right = Vector((d.y, -d.x, 0)).normalized()
up = d.cross(right) * -1
ext = 0.0
for cx in (lo.x, hi.x):
    for cy in (lo.y, hi.y):
        for cz in (lo.z, hi.z):
            p = Vector((cx, cy, cz)) - centre
            ext = max(ext, abs(p.dot(right)), abs(p.dot(up)))
cam_d.ortho_scale = ext * 2 * 1.06

for loc, energy in ((d * 3 + right * 2.5 + Vector((0, 0, 3)), 230), (d * 3 - right * 3, 70)):
    ld = bpy.data.lights.new("l", "AREA")
    ld.energy, ld.size = energy * max(1.0, ext), 3.0
    lo_ = bpy.data.objects.new("l", ld)
    scene.collection.objects.link(lo_)
    lo_.location = centre + loc
    lo_.rotation_euler = (-loc).to_track_quat("-Z", "Y").to_euler()

scene.render.filepath = args.out
bpy.ops.render.render(write_still=True)
print("ICON", args.out, nv, "verts", ni // 3, "tris", nb, "colliders")
