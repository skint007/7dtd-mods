"""Bake a car part for the car shader, write its mesh, and render previews the way the game
will draw it. Builds on cgarcade's bake (unwrap, the Cycles bakes) and adds what the cars need:

- the maps the shader wears a car by: "paint" (where the body is painted), "wear" (where paint
  goes first, where grime sits, where dust settles) and "glow" (lamp parts that light up);
- an occlusion bake without the glass, so the cabin isn't baked black;
- the mesh as CGM2: two index runs (opaque, then glass), a colour and a second uv per vertex:

      opaque  colour = (panel number / 255, how much of a livery shows, 0, 1)
              uv2    = 0..1 across the rectangle a livery is laid on (the spec's `livery`): front
                       to back on the driver's side, back to front on the other, so the same
                       picture reads the same way on both; (-1, -1) on a car without one
      glass   colour = tint and opacity
              uv2    = (window number, 0)

  The lighter mesh for distance has its glass in the opaque run (colour = (0, 0, window number /
  255, 1)), so the shader can still show a broken window as a dark opening.
"""
import json
import math
import os
import struct

import bmesh
import bpy
import numpy as np
from mathutils import Vector

from cgarcade import bake, mats

CHANNELS = ("color", "rough", "metal", "normal", "paint", "wear", "glow")
# tint and opacity of each see-through material
GLASS = {
    "glass": (0.035, 0.045, 0.045, 0.72),
    "lens": (0.92, 0.93, 0.93, 0.10),
    "lens_red": (0.55, 0.015, 0.015, 0.72),
    "lens_amber": (0.85, 0.36, 0.03, 0.65),
}
DUAL_GAP = 1.2  # an inner wheel sits this many tyre widths inboard of its outer one (CarBundle.cs too)
DUST = (0.36, 0.31, 0.25)
GRIME = (0.10, 0.075, 0.05)


# what a car seen from a distance can do without: the cabin, seams, seals, small brackets and lamp
# innards. A part big enough to miss wears "chassis" or "flap" instead of "frame" or "rubber".
LOD_DROP = {"gap", "rubber", "frame", "carpet", "card", "liner", "seat", "dash", "proj", "bulb_amber"}


def export_lod(obj, builder, path, ratio=0.3):
    """A lighter mesh for a car seen from a distance: no cabin, no seams or seals, the rest
    thinned out, and the glass opaque (nothing is behind it any more). Same maps, same uvs."""
    me = obj.data.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    drop = {i for i, key in enumerate(builder.slots) if key in LOD_DROP}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in drop], context="FACES")
    bm.to_mesh(me)
    bm.free()
    tmp = bpy.data.objects.new(obj.name + "_lod", me)
    bpy.context.scene.collection.objects.link(tmp)
    mod = tmp.modifiers.new("thin", "DECIMATE")
    mod.ratio = ratio
    mod.delimit = {"UV", "MATERIAL"}
    for o in bpy.context.selected_objects:
        o.select_set(False)
    tmp.select_set(True)
    bpy.context.view_layer.objects.active = tmp
    bpy.ops.object.modifier_apply(modifier=mod.name)
    out = export_mesh(tmp, builder, path, see_through=False)
    bpy.data.objects.remove(tmp)
    return out


def export_mesh(obj, builder, path, see_through=True):
    """Write the mesh as CGM2, in Unity space (y up, left-handed, front +z). see_through=False
    puts the glass in with the rest, opaque."""
    me = obj.data.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.calc_tangents(uvmap="atlas")
    uvl = me.uv_layers["atlas"].data
    panel = me.attributes.get("panel")
    window = me.attributes.get("window")
    car = getattr(builder, "car", None) or {}
    spot = car.get("livery")  # where a livery sits: x=(x0, x1) back from the front bumper, z=(z0, z1)
    verts = {}
    out_v = []
    idx = {False: [], True: []}
    for poly in me.polygons:
        key = builder.slots[poly.material_index]
        is_glass = see_through and key in GLASS
        if is_glass:
            col = GLASS[key]
            wid = float(window.data[poly.index].value) if window else 0.0
        elif key in GLASS:
            col = (0.0, 0.0, (window.data[poly.index].value if window else 0) / 255.0, 1.0)
        else:
            pid = panel.data[poly.index].value if panel else 0
            # a livery lies on the painted sides, fading out as they turn toward the top or the ends
            nx = abs(poly.normal.x)
            liv = max(0.0, min(1.0, (nx - 0.55) / 0.2)) if pid else 0.0
            col = (pid / 255.0, liv, 0.0, 1.0)
        tri = []
        for li in poly.loop_indices:
            lp = me.loops[li]
            co = me.vertices[lp.vertex_index].co
            n, t, s, uv = lp.normal, lp.tangent, lp.bitangent_sign, uvl[li].uv
            if is_glass:
                uv2 = (wid, 0.0)
            elif spot:
                # x back from the front bumper = Blender y + half the car's length
                u = (co.y + car["L"] / 2 - spot["x"][0]) / (spot["x"][1] - spot["x"][0])
                uv2 = (u if co.x > 0 else 1.0 - u, (co.z - spot["z"][0]) / (spot["z"][1] - spot["z"][0]))
            else:
                uv2 = (-1.0, -1.0)
            rec = (-co.x, co.z, -co.y, -n.x, n.z, -n.y, -t.x, t.z, -t.y, -s, uv.x, uv.y, *col, *uv2)
            k = tuple(round(v, 5) for v in rec)
            i = verts.get(k)
            if i is None:
                i = verts[k] = len(out_v)
                out_v.append(rec)
            tri.append(i)
        idx[is_glass] += [tri[0], tri[2], tri[1]]  # the mirror into Unity space flips the winding
    bpy.data.meshes.remove(me)
    with open(path, "wb") as f:
        f.write(b"CGM2")
        f.write(struct.pack("<IIII", len(out_v), len(idx[False]), len(idx[True]), len(builder.colliders)))
        f.write(np.array(out_v, dtype="<f4").tobytes())
        f.write(np.array(idx[False] + idx[True], dtype="<u4").tobytes())
        for lo, hi in builder.colliders:
            c = [(a + b) / 2 for a, b in zip(lo, hi)]
            s = [abs(b - a) for a, b in zip(lo, hi)]
            f.write(struct.pack("<6f", -c[0], c[2], -c[1], s[0], s[2], s[1]))
    return len(out_v), (len(idx[False]) + len(idx[True])) // 3


def bake_ao(obj, builder, made, out_dir, size, samples):
    """Occlusion with the glass out of the way (it is see-through in the game)."""
    me = obj.data
    glass = {i for i, key in enumerate(builder.slots) if key in GLASS}
    moved = set()
    for poly in me.polygons:
        if poly.material_index in glass:
            moved.update(poly.vertices)
    keep = {i: me.vertices[i].co.copy() for i in moved}
    for i in moved:
        me.vertices[i].co.z += 500.0
    me.update()
    paths = bake.bake(obj, made, out_dir, size=size, samples=samples, channels=("ao",))
    for i, co in keep.items():
        me.vertices[i].co = co
    me.update()
    return paths


def car_material(paths, look, uv="atlas"):
    """The car shader, near enough, as Cycles nodes: paint over what is underneath, then grime and
    dust, each to the degree `look` asks for."""
    m = bpy.data.materials.new("car")
    m.use_nodes = True
    nt = m.node_tree
    g = mats.G(m)
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")

    def tex(ch, srgb=False):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(paths[ch], check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
        return n

    col = tex("color", True).outputs[0]
    wear = g.new("ShaderNodeSeparateColor")
    g.put(wear.inputs[0], tex("wear").outputs[0])
    paint = tex("paint").outputs[0]
    th = 1.02 - 0.60 * look.get("rust", 0.3)
    gone = g.smooth(wear.outputs[0], th, th + 0.06)
    left = g.mul(paint, g.sub(1.0, gone))
    body = look.get("paint", (0.5, 0.5, 0.5))
    if look.get("odd") or look.get("livery"):
        vc = g.new("ShaderNodeVertexColor", layer_name="Col")
        rgb = g.new("ShaderNodeSeparateColor")
        g.put(rgb.inputs[0], vc.outputs["Color"])
    if look.get("odd"):
        # one panel in another paint: the panel number is the vertex colour's red
        pid = g.mul(rgb.outputs[0], 255.0)
        is_odd = g.smooth(g.math("ABSOLUTE", g.sub(pid, float(look["odd"]))), 0.6, 0.4)
        body = g.mix(is_odd, body, look.get("paint2", (0.35, 0.35, 0.34)))
    if look.get("livery"):
        lv = look["livery"]  # dict(image=path): one livery's picture; uv2 already runs 0..1 over its panel
        uv2 = g.new("ShaderNodeUVMap", uv_map="side")
        img = g.new("ShaderNodeTexImage", extension="CLIP")
        img.image = bpy.data.images.load(lv["image"], check_existing=True)
        g.put(img.inputs["Vector"], uv2.outputs[0])
        body = g.mix(g.mul(img.outputs["Alpha"], rgb.outputs[1]), body, img.outputs["Color"])
    albedo = g.mix(left, col, body)
    rough = g.mixf(left, tex("rough").outputs[0], look.get("gloss", 0.25))
    rough = g.mixf(g.mul(paint, gone), rough, 0.85)
    metal = g.mul(tex("metal").outputs[0], g.sub(1.0, g.mul(paint, gone)))
    grime = g.sat(g.mul(wear.outputs[1], look.get("dirt", 0.5) * 1.6))
    albedo = g.mix(g.mul(grime, 0.85), albedo, GRIME)
    rough = g.mixf(grime, rough, 0.9)
    dust = g.sat(g.mul(wear.outputs[2], look.get("dust", 0.5) * 1.1))
    albedo = g.mix(g.mul(dust, 0.6), albedo, DUST)
    rough = g.mixf(dust, rough, 0.95)
    metal = g.mul(metal, g.sub(1.0, g.sat(g.add(grime, dust))))
    ao = tex("ao").outputs[0]
    albedo = g.tint(albedo, ao, 0.8)
    g.put(bsdf.inputs["Base Color"], albedo)
    g.put(bsdf.inputs["Roughness"], rough)
    g.put(bsdf.inputs["Metallic"], metal)
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nm.uv_map = uv
    nt.links.new(tex("normal").outputs[0], nm.inputs["Color"])
    nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    return m


def glass_material(key, paths, look):
    m = bpy.data.materials.new("glass_" + key)
    m.use_nodes = True
    nt = m.node_tree
    g = mats.G(m)
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    r, gg, b, a = GLASS[key]
    n = nt.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(paths["wear"], check_existing=True)
    n.image.colorspace_settings.name = "Non-Color"
    wear = g.new("ShaderNodeSeparateColor")
    g.put(wear.inputs[0], n.outputs[0])
    film = g.sat(g.add(g.mul(wear.outputs[2], look.get("dust", 0.5) * 0.35), g.mul(wear.outputs[1], look.get("dirt", 0.5) * 0.3)))
    g.put(bsdf.inputs["Base Color"], g.mix(g.mul(film, 0.8), (r, gg, b), DUST))
    g.put(bsdf.inputs["Alpha"], g.mixf(film, a, 0.92))
    g.put(bsdf.inputs["Roughness"], g.mixf(film, 0.03, 0.7))
    return m


def load_baked(work, name, look=None):
    """A baked model back from its .cgm and maps (what the Unity script reads), dressed in `look`."""
    src = os.path.join(work, name)
    with open(os.path.join(src, name + ".cgm"), "rb") as f:
        if f.read(4) != b"CGM2":
            raise ValueError(f"{name}.cgm is not CGM2: bake it again")
        nv, n_opaque, n_glass, _ = struct.unpack("<IIII", f.read(16))
        v = np.frombuffer(f.read(nv * 18 * 4), dtype="<f4").reshape(nv, 18)
        idx = np.frombuffer(f.read((n_opaque + n_glass) * 4), dtype="<u4")
    # back from Unity space: (x, y, z) -> (-x, -z, y), and the winding flips again
    verts = np.stack([-v[:, 0], -v[:, 2], v[:, 1]], -1)
    tris = idx.reshape(-1, 3)[:, [0, 2, 1]]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts.tolist(), [], tris.tolist())
    atlas = me.uv_layers.new(name="atlas")
    side = me.uv_layers.new(name="side")
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    loop_v = np.array([lp.vertex_index for lp in me.loops])
    atlas.data.foreach_set("uv", v[loop_v, 10:12].ravel())
    side.data.foreach_set("uv", v[loop_v, 16:18].ravel())
    col.data.foreach_set("color", v[loop_v, 12:16].ravel())
    paths = {ch: os.path.join(src, f"{name}_{ch}.png") for ch in CHANNELS + ("ao",)}
    look = look or {}
    me.materials.append(car_material(paths, look))
    if n_glass:
        me.materials.append(glass_vertex_material(paths, look))
        mi = np.zeros(len(tris), dtype=np.int32)
        mi[n_opaque // 3:] = 1
        me.polygons.foreach_set("material_index", mi)
    me.polygons.foreach_set("use_smooth", np.ones(len(tris), dtype=bool))
    normals = np.stack([-v[:, 3], -v[:, 5], v[:, 4]], -1)
    if me.validate(clean_customdata=False) is False and len(me.vertices) == nv:
        me.normals_split_custom_set_from_vertices(normals.tolist())
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def glass_vertex_material(paths, look):
    """Glass whose tint and opacity come from the vertex colours, as the glass shader reads them."""
    m = bpy.data.materials.new("glass")
    m.use_nodes = True
    nt = m.node_tree
    g = mats.G(m)
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    vc = g.new("ShaderNodeVertexColor", layer_name="Col")
    n = nt.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(paths["wear"], check_existing=True)
    n.image.colorspace_settings.name = "Non-Color"
    wear = g.new("ShaderNodeSeparateColor")
    g.put(wear.inputs[0], n.outputs[0])
    film = g.sat(g.add(g.mul(wear.outputs[2], look.get("dust", 0.5) * 0.35), g.mul(wear.outputs[1], look.get("dirt", 0.5) * 0.3)))
    g.put(bsdf.inputs["Base Color"], g.mix(g.mul(film, 0.8), vc.outputs["Color"], DUST))
    g.put(bsdf.inputs["Alpha"], g.mixf(film, vc.outputs["Alpha"], 0.92))
    g.put(bsdf.inputs["Roughness"], g.mixf(film, 0.03, 0.7))
    return m


def load_car(work, name, look=None, wheel=None):
    """A whole baked car: the body and its four wheels, placed as the Unity script places them.
    wheel: which of the car's wheel styles (an index); look: see car_material."""
    car = json.load(open(os.path.join(work, name, name + ".car.json")))
    objs = [load_baked(work, name, look)]
    styles = car.get("wheel_styles", "alloy").split("+")
    style = styles[(wheel or 0) % len(styles)]
    wname = {"multi": "cgCarWheelMulti", "steel": "cgCarWheelSteel", "truck": "cgCarWheelTruck",
             "trucka": "cgCarWheelTruckAlu"}.get(style, "cgCarWheel")
    wobj = load_baked(work, wname, look)
    s = car["wheel_r"] / 0.33
    sx = car["wheel_w"] / 0.22
    for i, (ux, uy, uz) in enumerate(car["wheels"]):
        o = wobj if i == 0 else bpy.data.objects.new("wheel", wobj.data)
        if i:
            bpy.context.scene.collection.objects.link(o)
        # Unity (x, y, z) -> Blender (-x, -z, y); the wheel's face is on Blender +x, so the wheels
        # on Blender -x are mirrored
        bx, by, bz = -ux, -uz, uy
        o.location = (bx, by, bz)
        o.scale = (sx * (1 if bx > 0 else -1), s, s)
        objs.append(o)
        if str(i // 2) in car.get("dual_axles", "").split("+"):
            # the inner wheel of a pair, as CarBundle.cs hangs it: one tyre's width and a gap inboard
            inner = bpy.data.objects.new("wheel", wobj.data)
            bpy.context.scene.collection.objects.link(inner)
            inner.location = (bx - (1 if bx > 0 else -1) * DUAL_GAP * car["wheel_w"], by, bz)
            inner.scale = o.scale
            objs.append(inner)
    return objs, car


def dress(obj, builder, paths, look):
    """Swap an object's materials for the baked look."""
    me = obj.data
    keys = list(builder.slots)
    # which material each face had, read before the slots go (clearing them resets every index)
    was = [keys[p.material_index] if p.material_index < len(keys) else "" for p in me.polygons]
    me.materials.clear()
    me.materials.append(car_material(paths, look))
    slot = {}
    for key in keys:
        if key in GLASS:
            slot[key] = len(me.materials)
            me.materials.append(glass_material(key, paths, look))
    for p, key in zip(me.polygons, was):
        p.material_index = slot.get(key, 0)
    # material indices now mean the new slots; remember the mapping so a second look can re-dress
    obj["cg_slots"] = json.dumps(["car"] + [k for k in keys if k in GLASS])


def studio(scene, sun=(38, 205), strength=0.06):
    world = bpy.data.worlds.new("sky")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = next(n for n in nt.nodes if n.type == "BACKGROUND")
    sky = nt.nodes.new("ShaderNodeTexSky")
    kinds = [i.identifier for i in sky.bl_rna.properties["sky_type"].enum_items]
    sky.sky_type = next(k for k in ("MULTIPLE_SCATTERING", "NISHITA", "HOSEK_WILKIE") if k in kinds)
    for attr, val in (("sun_elevation", math.radians(sun[0])), ("sun_rotation", math.radians(sun[1])), ("sun_intensity", 0.4)):
        if hasattr(sky, attr):
            setattr(sky, attr, val)
    nt.links.new(sky.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = strength if sky.sky_type != "HOSEK_WILKIE" else 1.0
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
    gm = bpy.data.materials.new("ground")
    gm.use_nodes = True
    gb = next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    gb.inputs["Base Color"].default_value = (0.11, 0.105, 0.1, 1)
    gb.inputs["Roughness"].default_value = 0.85
    bpy.context.object.data.materials.append(gm)
    scene.cycles.use_denoising = True
    names = [i.identifier for i in type(scene.view_settings).bl_rna.properties["view_transform"].enum_items]
    scene.view_settings.view_transform = "Standard"


def shoot(scene, centre, radius, out_png, views, res=(1100, 620), samples=48):
    cam_d = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_d)
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.cycles.samples = samples
    shots = []
    for i, (az, el, lens) in enumerate(views):
        cam_d.lens = lens
        a, e = math.radians(az), math.radians(el)
        d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        dist = radius / math.tan(cam_d.angle / 2)
        cam.location = Vector(centre) + d * dist
        cam.location.z = max(cam.location.z, 0.25)
        cam.rotation_euler = (Vector(centre) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = out_png.replace(".png", f"_{i}.png")
        bpy.ops.render.render(write_still=True)
        shots.append(scene.render.filepath)
    bpy.data.objects.remove(cam)
    return shots


def process(builder, out_dir, art_dir, size=2048, samples=16, wear=1.0, do_preview=True, views=None, look=None):
    os.makedirs(out_dir, exist_ok=True)
    # The mesh is written last and marks a finished bake (bundle.sh looks for it), so a bake that
    # stops half way never leaves an old mesh beside new maps.
    mesh_path = os.path.join(out_dir, f"{builder.name}.cgm")
    if os.path.exists(mesh_path):
        os.remove(mesh_path)
    scene = bake.setup_cycles(False)
    obj = builder.finish()
    made = bake.assign_materials(obj, builder, wear, art_dir)
    bake.unwrap(obj)
    paths = bake.bake(obj, made, out_dir, size=size, samples=samples, channels=CHANNELS)
    paths.update(bake_ao(obj, builder, made, out_dir, size, samples))
    nv, nt = export_mesh(obj, builder, mesh_path)
    lod = None
    if nt > 12000:
        lod = export_lod(obj, builder, os.path.join(out_dir, f"{builder.name}_lod1.cgm"))
    co = np.array([v.co for v in obj.data.vertices])
    lo, hi = [float(x) for x in co.min(0)], [float(x) for x in co.max(0)]
    info = dict(name=builder.name, verts=nv, tris=nt, size=[round(h - l, 3) for l, h in zip(lo, hi)],
                lo=[round(x, 3) for x in lo], hi=[round(x, 3) for x in hi], block=builder.block, materials=builder.slots,
                lod1_tris=lod[1] if lod else 0)
    with open(os.path.join(out_dir, f"{builder.name}.json"), "w") as f:
        json.dump(info, f, indent=1)
    print("mesh", info, flush=True)
    if do_preview:
        look = look or dict(paint=(0.30, 0.035, 0.03), rust=0.45, dirt=0.4, dust=0.3, gloss=0.22)
        dress(obj, builder, paths, look)
        studio(scene)
        centre = [(a + b) / 2 for a, b in zip(lo, hi)]
        radius = max(hi[1] - lo[1], hi[0] - lo[0], hi[2] - lo[2]) / 2 * 1.05 + 0.1
        shoot(scene, centre, radius, os.path.join(out_dir, f"{builder.name}_preview.png"),
              views or ((-32, 9, 60), (148, 10, 60)), samples=48)
    return info
