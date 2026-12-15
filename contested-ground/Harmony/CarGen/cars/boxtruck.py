"""A light moving truck: a cutaway van cab on a 158 in wheelbase carrying a 15 ft cargo box with
an attic over the cab, proportioned on a rental 15-footer on an E-series cutaway (REFERENCE.md
section 6). The lofted shell is the cab alone (a short sloped hood, a wrapped windshield, one door
a side); everything behind it (the box, its roll-up door, the chassis, the rear axle) is built by
`after`. The styling is made up."""
import math

import bmesh
import numpy as np
from mathutils import Vector

from cgarcade.build import Builder
from cgcars import car
from cgcars.shell import rounded_rect

L = 6.38  # bumper to rear step
SL = 2.40  # the cab: the shell ends here, the box's front wall stands just behind it
HW = 1.0  # the cab's half width
BW = 1.215  # the box's half width
AX_F, AX_R = 0.879, 4.892
TYRE_R, TYRE_W = 0.372, 0.225
TRACK_F, TRACK_R = 0.975, 1.165  # centre line to the tyres' outer face (the rear ones are duals)
BOX0, BOX1 = 2.45, 6.28  # the box's front wall and rear frame
DECK, TOP = 0.838, 3.05  # the box's floor and roof
ATTIC = 2.28  # the attic's underside, above the cab roof
SKIRT = 0.40  # the bottom of the box's side skirts
RAIL = 0.07  # radius of the box's rounded rails and corner posts
FRAME_Z = (0.46, 0.66)  # the chassis rails, bottom and top
RAIL_W = 0.43  # centre line to the middle of a chassis rail

SPEC = dict(
    name="cgCarBoxTruck", title="Box Truck", mass=4200,
    L=L, W=2 * BW, shell_L=SL,
    axles=(AX_F, AX_R), half_track=[TRACK_F, TRACK_R], wheel_r=TYRE_R, wheel_w=TYRE_W, arch_gap=0.07,
    wheel_style="truck", wheel_styles=["truck"],
    livery=dict(kind="box", x=(BOX0 + 0.25, BOX1 - 0.25), z=(1.05, 2.75)),
    lines=dict(
        zt=[(0, 1.155), (0.10, 1.175), (0.7, 1.285), (1.27, 1.355, 0.03), (1.54, 1.955, 0.06), (2.0, 2.04, 0.25), (SL, 2.04)],
        zr=[(0, 1.125), (0.10, 1.145), (0.7, 1.255), (1.27, 1.37, 0.03), (1.54, 1.915, 0.06), (2.0, 1.985, 0.25), (SL, 1.985)],
        wr=[(0, 0.76), (0.5, 0.81), (1.27, 0.875, 0.05), (1.54, 0.84, 0.08), (SL, 0.84)],
        zs=[(0, 1.085), (0.10, 1.105), (0.7, 1.21), (1.27, 1.31, 0.06), (2.2, 1.35), (SL, 1.35)],
        ws=[(0, 0.90), (0.4, 0.945), (1.27, 0.965), (SL, 0.965)],
        zh=[(0, 1.025), (0.10, 1.045), (0.7, 1.15), (1.27, 1.25, 0.06), (2.2, 1.29), (SL, 1.29)],
        wh=[(0, 0.955), (0.4, 0.985), (1.27, 0.995), (SL, 0.995)],
        zw=[(0, 0.80), (SL, 0.82)],
        ww=[(0, 0.975), (0.5, 1.0), (SL, 1.0)],
        zb=[(0, 0.43), (0.5, 0.40), (SL, 0.40)],
        wb=[(0, 0.94), (0.5, 0.97), (SL, 0.97)],
        zu=[(0, 0.43), (0.5, 0.40), (SL, 0.40)],
        wu=[(0, 0.60), (SL, 0.60)],
    ),
    radius=dict(H=0.02, S=0.02, W=0.5, B=0.04, R=[(0, 0.035), (1.27, 0.035), (1.54, 0.07), (SL, 0.07)]),
    bulge=dict(BW=0.012, WH=0.004, SR=0.01),
    crown=[(0, 2.4), (1.2, 2.4), (1.6, 2.2), (2.0, 2.8), (SL, 2.8)],
    # the nose closes on a line low down behind the bumper bar, so the whole face above the bar is one even fan
    # and nothing drawn on it comes near the line (an outline snaps badly within a few rows of it)
    front=dict(pole=0.45, half=0.72, top=(0.10, 3.0), side=(0.22, 3.0), bottom=(0.06, 4.0)),
    rear=dict(pole=1.2, half=0.9, top=(0.03, 4.0), side=(0.03, 4.0), bottom=(0.03, 4.0)),
    bow=[(0.15, 0.0), (0.9, 0.22), (1.27, 0.36), (1.54, 0.10), (1.9, 0.0)],
    # the body steps back above the bumper: the shell below the step is the core the bumper bar wraps
    nose=dict(lean_up=0.11, lean_z=(0.52, 0.60), tuck=0.0, tuck_z=(0.40, 0.30), sweep=0.03, reach=0.6),
    flare=0.016,
    fine=[(1.22, 1.60)],
    cabin=(1.27, 2.32), floor=0.62, seat_h=0.32, steer_tilt=48, steer_reach=0.36, steer_up=0.06,
    glass=dict(windshield=(1.30, 1.51), side=[(1.40, 2.22)]),
    exact=[1.23, 2.29, 1.21],
    seats=[(0.42, 1.98, "bucket"), (-0.42, 1.98, "bucket")],
    handles=[2.12], handle_drop=0.17, handle_mat="trim", wipers=[(0.62, 0.06), (-0.08, -0.62)],
    seal="rubber", wear=1.35, rust=0.6,
    panels=dict(doors=[1.23, 2.29], hood=(0.14, 1.21), cowl=(1.21, 1.30)),
    features=[
        dict(kind="recess", name="grille", view="front", sides=None, depth=0.045, mat="grille", push=(0, 1, 0),
             outline=rounded_rect(-0.51, 0.60, 0.51, 1.06, 0.035, 3), bars=5, bar_mat="chrome", bar_r=0.012),
        dict(kind="lamp", name="head", view="wrapf", depth=0.055, mat="lamp", wall="trim_gloss",
             outline=rounded_rect(0.72, 0.725, 1.17, 1.05, 0.03, 3),
             inner=[(0.74, 0.93, 0.058, "proj"), (0.75, 0.795, 0.036, "bulb_amber")]),
    ],
)


# ---- helpers for the pieces `after` adds (all in Blender space) -----------------------------------
def face_out(b, pts, toward, mat, **kw):
    """A flat polygon that faces along `toward`, whichever way round its points were given."""
    pts = [Vector(p) for p in pts]
    n = (pts[1] - pts[0]).cross(pts[-1] - pts[0])
    if n.dot(Vector(toward)) < 0:
        pts.reverse()
    return b.face([tuple(p) for p in pts], mat, **kw)


def loft(b, rings, mat, closed=True, texel=1.0, caps=False):
    """Sections (lists of points, all the same length) joined into smooth quads that face away
    from the middle of their sections."""
    sk = car.Skin(b, None)
    rings = [[np.asarray(p, float) for p in r] for r in rings]
    n = len(rings[0])
    mids = [np.mean(r, axis=0) for r in rings]
    for (r0, r1), (c0, c1) in zip(zip(rings[:-1], rings[1:]), zip(mids[:-1], mids[1:])):
        c = (c0 + c1) / 2
        for j in range(n if closed else n - 1):
            k = (j + 1) % n
            q = [r0[j], r0[k], r1[k], r1[j]]
            nrm = np.cross(q[1] - q[0], q[3] - q[0]) + np.cross(q[2] - q[1], q[0] - q[1])
            if np.dot(nrm, np.mean(q, axis=0) - c) < 0:
                q.reverse()
            sk.face([tuple(float(v) for v in p) for p in q], mat, texel)
    if caps:
        for ring, c, other in ((rings[0], mids[0], mids[1]), (rings[-1], mids[-1], mids[-2])):
            face_out(b, [tuple(float(v) for v in p) for p in ring], c - other, mat, texel=texel * 0.5)


def solid(b, build, radius=0.0, segs=4, pick=None, round_mat=None, panel=0):
    """Build a closed piece with build(scratch builder), weld it and round its convex edges (the
    ones pick(edge) allows). The flat faces keep vertices of their own, so a big panel stays dead
    flat beside a rounded rail; the rounds shade smooth and take round_mat. panel: the panel number
    for painted faces that look sideways, so a livery lies on them."""
    tmp = Builder(b.name + "_tmp")
    tmp.specs = b.specs
    build(tmp)
    bm = tmp.bm
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    new = set()
    if radius > 0:
        edges = []
        for e in bm.edges:
            if len(e.link_faces) != 2:
                continue
            f1, f2 = e.link_faces
            if f1.normal.angle(f2.normal, 0.0) < math.radians(25):
                continue
            if (f2.calc_center_median() - f1.calc_center_median()).dot(f1.normal) > 1e-6:
                continue  # a concave edge
            if pick is not None and not pick(e):
                continue
            edges.append(e)
        res = bmesh.ops.bevel(bm, geom=edges, offset=radius, segments=segs, profile=0.5, affect="EDGES", clamp_overlap=True)
        new = set(res["faces"])
        bm.normal_update()
    texel = bm.faces.layers.float.get("texel")
    panels = b.bm.faces.layers.int.get("panel")
    shared = {}
    for f in bm.faces:
        rnd = f in new
        if rnd:
            vs = []
            for v in f.verts:
                nv = shared.get(v)
                if nv is None:
                    nv = shared[v] = b.bm.verts.new(b._p(v.co))
                vs.append(nv)
        else:
            vs = [b.bm.verts.new(b._p(v.co)) for v in f.verts]
        try:
            nf = b.bm.faces.new(vs)
        except ValueError:
            continue
        key = round_mat if rnd and round_mat else tmp.slots[f.material_index]
        nf.material_index = b.slot(key)
        nf.smooth = rnd
        nf[b.texel] = f[texel]
        if panel and panels is not None and not rnd and key == "paint" and abs(f.normal.x) > 0.9:
            nf[panels] = panel
    bm.free()


def arc(cx, cy, r, a0, a1, n):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cy + r * math.sin(math.radians(a0 + (a1 - a0) * k / n)))
            for k in range(n + 1)]


def tyre(b, x, y, z, r, w, segs=28):
    """A plain tyre with its wheel blanked off, the axle along x (the inner one of a pair of duals)."""
    hw = w / 2
    with b.at(loc=(x, y, z), rot=(0, 90, 0)):
        b.lathe([(0.0, -hw + 0.03), (r * 0.58, -hw + 0.03), (r * 0.6, -hw + 0.004), (r * 0.82, -hw - 0.008), (r * 0.95, -hw + 0.008),
                 (r, -hw + 0.03), (r, hw - 0.03), (r * 0.95, hw - 0.008), (r * 0.82, hw + 0.008), (r * 0.6, hw - 0.004),
                 (r * 0.58, hw - 0.03), (0.0, hw - 0.03)], "rubber", segs, hard=50, texel=0.5)


def after(b, spec, ctx):
    Y = ctx["Y"]
    meta = ctx["meta"]
    b.material("alu", kind="metal", live=True, color=(0.60, 0.61, 0.62), rough=0.36, rust=0.12, scratch=0.5)
    panels = b.bm.faces.layers.int.get("panel")
    box_panel = max((f[panels] for f in b.bm.faces), default=0) + 1  # the box is one more painted panel

    def side_view(pts):
        """(x, z) points of the reference side view as an outline for Builder.extrude."""
        return [(Y(x), z) for x, z in pts]

    # ================= the cargo box =================
    # side view, counter-clockwise with the truck facing left: floor, rear frame, roof, the attic's
    # raked nose and the lip under it, the attic's underside, the front wall
    nose_t, nose_b = (1.87, TOP), (1.54, ATTIC)
    outline = [(BOX1, 0.80), (BOX1, TOP), nose_t, nose_b, (BOX0, ATTIC), (BOX0, 0.80)]
    door_w, door_z0, door_z1 = 1.105, DECK + 0.012, 2.80

    def body(t):
        t.extrude(side_view(outline), -BW, BW, "paint", texel=0.55, skip_edges=(0,),
                  edge_mats={3: "under", 5: "under"})
        # the rear wall: a frame round the door opening
        y = Y(BOX1)
        o = [(BW, 0.80), (-BW, 0.80), (-BW, TOP), (BW, TOP)]  # seen from behind, counter-clockwise
        i = [(door_w, door_z0), (-door_w, door_z0), (-door_w, door_z1), (door_w, door_z1)]
        for k in range(4):
            k2 = (k + 1) % 4
            t.face([(o[k][0], y, o[k][1]), (o[k2][0], y, o[k2][1]), (i[k2][0], y, i[k2][1]), (i[k][0], y, i[k][1])], "alu", texel=0.5)

    def pick(e):
        a, c = e.verts[0].co, e.verts[1].co
        return max(a.z, c.z) > 0.9  # the floor's edges stay square: the rub rail and the sill cover them

    solid(b, body, radius=RAIL, segs=4, pick=pick, round_mat="alu", panel=box_panel)

    def fairing(t):
        # the nose's raked face carried on down to the cab roof, as wide as the roof: it closes the
        # space between the roof and the attic
        slope = (nose_t[0] - nose_b[0]) / (nose_t[1] - nose_b[1])
        lip = (nose_b[0] - slope * (ATTIC - 2.0) - 0.004, 2.0)
        t.extrude(side_view([(nose_b[0] - 0.004, ATTIC + 0.02), lip, (lip[0] + 0.06, 1.975), (BOX0 + 0.02, 1.975), (BOX0 + 0.02, ATTIC + 0.02)]),
                  -0.86, 0.86, "paint", texel=0.5)

    solid(b, fairing, radius=0.05, segs=3, pick=lambda e: min(e.verts[0].co.z, e.verts[1].co.z) < ATTIC and abs(e.verts[0].co.x - e.verts[1].co.x) < 0.1,
          round_mat="paint")
    b.collider((-BW, Y(BOX0), DECK), (BW, Y(BOX1), TOP))
    b.collider((-BW, Y(1.62), ATTIC), (BW, Y(BOX0), TOP))

    # the roll-up door, set back in its frame: plywood sections with a hinge strip between each
    yd = Y(BOX1) - 0.045
    for sx in (-1, 1):
        face_out(b, [(sx * door_w, Y(BOX1), door_z0), (sx * door_w, yd, door_z0), (sx * door_w, yd, door_z1), (sx * door_w, Y(BOX1), door_z1)],
                 (-sx, 0, 0), "alu", texel=0.3)
    face_out(b, [(-door_w, Y(BOX1), door_z1), (door_w, Y(BOX1), door_z1), (door_w, yd, door_z1), (-door_w, yd, door_z1)], (0, 0, -1), "alu", texel=0.3)
    face_out(b, [(-door_w, Y(BOX1), door_z0), (door_w, Y(BOX1), door_z0), (door_w, yd, door_z0), (-door_w, yd, door_z0)], (0, 0, 1), "alu", texel=0.3)
    sections = 6
    sec_h = (door_z1 - door_z0) / sections
    for k in range(sections):
        z0 = door_z0 + k * sec_h
        b.box((-door_w, yd - 0.02, z0 + 0.012), (door_w, yd, z0 + sec_h), "paint", skip="FLR", texel=0.5)
        b.box((-door_w, yd - 0.02, z0), (door_w, yd + 0.007, z0 + 0.03), "alu", skip="FLR", texel=0.3)  # hinge strip / bottom rail
        for sx in (-1, 1):
            for n in range(4):
                x = sx * (0.14 + n * 0.3)
                b.box((x - 0.022, yd, z0 + 0.04), (x + 0.022, yd + 0.006, z0 + 0.075), "alu", skip="F", texel=0.15)  # hinge leaves
    for sx in (-1, 1):  # the tracks' seals down each side
        b.box((sx * door_w - 0.02, yd - 0.01, door_z0), (sx * door_w + 0.02, yd + 0.012, door_z1), "rubber", skip="F", texel=0.2)
    # latch and pull strap
    b.box((0.30, yd, door_z0 + 0.035), (0.62, yd + 0.016, door_z0 + 0.15), "alu", skip="F", texel=0.3)
    b.tube([(0.36, yd + 0.035, door_z0 + 0.07), (0.56, yd + 0.035, door_z0 + 0.07)], 0.011, "chrome", 6, texel=0.3)
    for x in (0.36, 0.56):
        b.tube([(x, yd + 0.012, door_z0 + 0.07), (x, yd + 0.035, door_z0 + 0.07)], 0.008, "chrome", 5, texel=0.2)
    b.box((0.44, yd + 0.012, door_z0 + 0.10), (0.50, yd + 0.03, door_z0 + 0.14), "frame", texel=0.2)
    b.box((-0.50, yd + 0.008, door_z0 + 0.03), (-0.46, yd + 0.014, door_z0 + 0.42), "rubber", skip="F", texel=0.2)  # the strap
    b.box((-0.52, yd + 0.006, door_z0 + 0.40), (-0.44, yd + 0.02, door_z0 + 0.45), "alu", skip="F", texel=0.2)
    # a grab handle on the frame
    b.tube([(-BW + 0.055, Y(BOX1) + 0.004, 1.30), (-BW + 0.055, Y(BOX1) + 0.05, 1.33), (-BW + 0.055, Y(BOX1) + 0.05, 1.62),
            (-BW + 0.055, Y(BOX1) + 0.004, 1.65)], 0.011, "chrome", 6, texel=0.3)

    # rails laid on the sides: the top rail's flange, the rub rail at the floor, the corner posts' flanges
    def rivets(p0, p1, n, out, size=0.008):
        p0, p1, out = Vector(p0), Vector(p1), Vector(out)
        for k in range(n):
            c = p0 + (p1 - p0) * ((k + 0.5) / n)
            lo = c - Vector((size, size, size))
            hi = c + Vector((size, size, size))
            b.box(tuple(lo + out * 0.004), tuple(hi + out * 0.004), "alu", texel=0.08)

    x_top0 = 1.93
    for sx in (-1, 1):
        s0, s1 = sorted((sx * (BW - 0.004), sx * (BW + 0.006)))
        skip = "L" if sx > 0 else "R"
        # top rail flange, from the attic's nose to the rear frame
        b.box((s0, Y(x_top0), TOP - RAIL - 0.075), (s1, Y(BOX1 - RAIL), TOP - RAIL + 0.004), "alu", skip=skip, texel=0.4)
        rivets((sx * BW, Y(x_top0 + 0.1), TOP - RAIL - 0.04), (sx * BW, Y(BOX1 - 0.2), TOP - RAIL - 0.04), 16, (sx, 0, 0))
        # rear frame's side flange, front corner post's flange
        b.box((s0, Y(BOX1 - RAIL - 0.085), 0.80), (s1, Y(BOX1 - RAIL + 0.004), TOP - RAIL - 0.075), "alu", skip=skip, texel=0.4)
        rivets((sx * BW, Y(BOX1 - RAIL - 0.045), 1.0), (sx * BW, Y(BOX1 - RAIL - 0.045), TOP - 0.2), 9, (sx, 0, 0))
        b.box((s0, Y(BOX0 + RAIL - 0.004), 0.80), (s1, Y(BOX0 + RAIL + 0.07), ATTIC), "alu", skip=skip, texel=0.4)
        rivets((sx * BW, Y(BOX0 + RAIL + 0.035), 1.0), (sx * BW, Y(BOX0 + RAIL + 0.035), ATTIC - 0.05), 6, (sx, 0, 0))
        # the attic's bottom rail
        b.box((s0, Y(1.62), ATTIC), (s1, Y(BOX0 + RAIL + 0.07), ATTIC + 0.06), "alu", skip=skip, texel=0.4)
        # rub rail at the floor line: a deep section standing proud
        r0, r1 = sorted((sx * (BW - 0.004), sx * (BW + 0.022)))
        b.box((r0, Y(BOX0 + 0.02), 0.80), (r1, Y(BOX1 - 0.005), 0.955), "alu", skip=skip, texel=0.45)
        r0, r1 = sorted((sx * (BW + 0.01), sx * (BW + 0.032)))
        b.box((r0, Y(BOX0 + 0.02), 0.85), (r1, Y(BOX1 - 0.005), 0.905), "alu", skip=skip, texel=0.3)
        rivets((sx * (BW + 0.024), Y(BOX0 + 0.15), 0.93), (sx * (BW + 0.024), Y(BOX1 - 0.1), 0.93), 14, (sx, 0, 0))

    # side skirts under the floor, cut away round the rear wheels
    cut = 0.50  # half length of the wheel opening
    rr = 0.17
    front = [(BOX0 + 0.05, SKIRT), (AX_R - cut, SKIRT), (AX_R - cut, 0.80 - rr)] + arc(AX_R - cut + rr, 0.80 - rr, rr, 180, 90, 5)[1:] + \
            [(BOX0 + 0.05, 0.80)]
    rear = [(AX_R + cut, SKIRT + 0.04), (BOX1 - 0.01, SKIRT + 0.04), (BOX1 - 0.01, 0.80)] + arc(AX_R + cut - rr, 0.80 - rr, rr, 90, 0, 5)
    for sx in (-1, 1):
        x0, x1 = sorted((sx * (BW - 0.03), sx * (BW - 0.004)))
        for poly in (front, rear):
            b.extrude(side_view(poly), x0, x1, "paint", cap_mat="paint", texel=0.6)
        xr0, xr1 = sorted((sx * (BW - 0.004), sx * (BW + 0.006)))
        for z in (0.47, 0.57, 0.67):  # pressed ribs along the skirts, as on the rental trucks
            b.box((xr0, Y(BOX0 + 0.14), z), (xr1, Y(AX_R - cut - 0.10), z + 0.045), "paint", skip="L" if sx > 0 else "R", texel=0.3)
            b.box((xr0, Y(AX_R + cut + 0.08), z + 0.03), (xr1, Y(BOX1 - 0.12), z + 0.075), "paint", skip="L" if sx > 0 else "R", texel=0.3)

    # marker lamps: amber toward the front, red toward the rear
    def marker(c, out, mat, wide=(0.055, 0.02)):
        c, out = Vector(c), Vector(out)
        along = Vector((0, 1, 0)) if abs(out.x) > 0.5 else Vector((1, 0, 0))
        up = out.cross(along)
        ext = Vector([abs(v) for v in along * wide[0] + up * wide[1] + out * 0.009])  # half size: along, across, and out of the panel
        b.box(tuple(c - ext * 1.15), tuple(c + ext * 1.15 - Vector([abs(v) for v in out]) * 0.004), "trim", texel=0.15)
        b.rbox(tuple(c - ext + out * 0.008), tuple(c + ext + out * 0.008), 0.008, mat, segs=2, texel=0.3)

    zl = TOP - RAIL - 0.04
    for sx in (-1, 1):
        marker((sx * (BW + 0.006), Y(x_top0 + 0.30), zl), (sx, 0, 0), "lens_amber")
        marker((sx * (BW + 0.006), Y(BOX1 - 0.30), zl), (sx, 0, 0), "lens_red")
        marker((sx * (BW + 0.032), Y(BOX0 + 0.45), 0.878), (sx, 0, 0), "lens_amber", wide=(0.05, 0.016))
        marker((sx * (BW + 0.032), Y(BOX1 - 0.25), 0.878), (sx, 0, 0), "lens_red", wide=(0.05, 0.016))
    for x in (-0.20, 0.0, 0.20, -BW + 0.22, BW - 0.22):
        marker((x, Y(BOX1) + 0.002, TOP - 0.125), (0, 1, 0), "lens_red")
    # the attic's nose cone: one moulded panel down the raked face, from under the top rail to the
    # fairing's lip, with the clearance lamps on it
    slope = (nose_t[0] - nose_b[0]) / (nose_t[1] - nose_b[1])
    lean = math.degrees(math.atan(slope))

    def on_nose(x, z, proud):
        """A point of the raked face at height z, moved `proud` out along its normal."""
        c, sn = math.cos(math.radians(lean)), math.sin(math.radians(lean))
        return (x, Y(nose_b[0] + slope * (z - ATTIC)) - proud * c, z - proud * sn)

    cone = [(-0.86, 2.004), (0.86, 2.004), (0.86, 2.22), (BW - 0.10, 2.36), (BW - 0.10, TOP - RAIL - 0.035), (-BW + 0.10, TOP - RAIL - 0.035),
            (-BW + 0.10, 2.36), (-0.86, 2.22)]
    front_n = (0.0, -math.cos(math.radians(lean)), -math.sin(math.radians(lean)))
    face_out(b, [on_nose(x, z, 0.014) for x, z in cone], front_n, "paint", texel=0.55)
    for (xa, za), (xb, zb) in zip(cone, cone[1:] + cone[:1]):
        pa, pb, qa, qb = on_nose(xa, za, 0.014), on_nose(xb, zb, 0.014), on_nose(xa, za, -0.004), on_nose(xb, zb, -0.004)
        out = Vector(((xa + xb) / 2, 0, (za + zb) / 2 - 2.5))
        if abs(za - zb) < 1e-6:
            out = Vector((0, 0, 1 if za > 2.5 else -1))
        elif abs(xa - xb) < 1e-6:
            out = Vector((xa, 0, 0))
        face_out(b, [pa, pb, qb, qa], out, "paint", texel=0.3)
    zn = TOP - RAIL - 0.12
    for x in (-0.20, 0.0, 0.20, -BW + 0.26, BW - 0.26):
        with b.at(loc=on_nose(x, zn, 0.014), rot=(-lean, 0, 0)):
            marker((0, -0.002, 0), (0, -1, 0), "lens_amber")

    # ================= the rear: sill, lamps, step bumper =================
    ys = Y(BOX1)
    b.box((-BW + 0.01, ys - 0.10, 0.60), (BW - 0.01, ys - 0.004, 0.80), "frame", skip="F", texel=0.4)  # the rear sill channel
    b.box((-0.42, ys - 0.004, 0.655), (0.42, ys + 0.004, 0.775), "gap", skip="F", texel=0.2)  # the ramp's slot
    b.box((-0.40, ys - 0.03, 0.675), (0.40, ys + 0.012, 0.735), "alu", skip="F", texel=0.3)  # the ramp's end
    b.tube([(-0.10, ys + 0.012, 0.705), (-0.10, ys + 0.04, 0.705), (0.10, ys + 0.04, 0.705), (0.10, ys + 0.012, 0.705)], 0.008, "frame", 5, texel=0.2)
    for sx in (-1, 1):
        # a housing each side with three round lamps: stop, turn, reverse
        b.rbox((sx * 0.85 - 0.30, ys - 0.02, 0.625), (sx * 0.85 + 0.30, ys + 0.012, 0.775), 0.012, "trim", segs=2, texel=0.3)
        for k, mat in enumerate(("lens_red", "lens_red", "lens")):
            cx = sx * (1.05 - 0.2 * k)
            with b.at(loc=(cx, ys + 0.012, 0.70), rot=(-90, 0, 0)):
                b.lathe([(0.062, 0.0), (0.062, 0.008), (0.05, 0.012)], "rubber", 14, hard=30, texel=0.2)
                b.lathe([(0.05, 0.004), (0.0, 0.004)], "lamp", 14, texel=0.2)
                b.lathe([(0.05, 0.012), (0.03, 0.018), (0.0, 0.02)], mat, 14, hard=60, texel=0.3)
            if k == 0:
                meta["lights"]["tail"].append((cx * 0.8, ys, 0.70))
    # the step bumper on two brackets off the chassis
    b.rbox((-BW + 0.03, ys, 0.40), (BW - 0.03, Y(L), 0.50), 0.014, "frame", segs=2, texel=0.5)
    b.box((-BW + 0.10, ys + 0.012, 0.50), (BW - 0.10, Y(L) - 0.012, 0.506), "alu", skip="D", texel=0.4)  # tread plate
    for sx in (-1, 1):
        b.box((sx * RAIL_W - 0.04, ys - 0.20, 0.44), (sx * RAIL_W + 0.04, ys + 0.004, 0.62), "frame", texel=0.3)
    # licence plate under the sill, with its lamp
    zp = 0.555
    b.box((-0.17, ys - 0.012, zp - 0.09), (0.17, ys + 0.0, zp + 0.09), "trim", texel=0.3)
    b.quad((0.155, ys + 0.002, zp - 0.078), (-0.155, ys + 0.002, zp - 0.078), (-0.155, ys + 0.002, zp + 0.078), (0.155, ys + 0.002, zp + 0.078),
           "plate", art=True, texel=1.6)
    b.box((-0.05, ys - 0.004, zp + 0.092), (0.05, ys + 0.02, zp + 0.112), "trim", texel=0.15)

    # ================= the chassis under the box =================
    z0, z1 = FRAME_Z
    for sx in (-1, 1):
        b.box((sx * RAIL_W - 0.04, Y(1.95), z0), (sx * RAIL_W + 0.04, ys - 0.02, z1), "frame", texel=0.3)  # frame rail
        b.box((sx * RAIL_W - 0.05, Y(BOX0 + 0.02), z1), (sx * RAIL_W + 0.05, ys - 0.02, z1 + 0.07), "under", texel=0.25)  # the box's long sill
    for x in (2.62, 3.35, 4.20, 5.55, 6.10):
        b.box((-RAIL_W + 0.04, Y(x) - 0.035, z0 + 0.03), (RAIL_W - 0.04, Y(x) + 0.035, z1 - 0.03), "frame", texel=0.25)
    x = BOX0 + 0.10
    while x < BOX1 - 0.05:  # the floor's cross sills
        b.box((-BW + 0.03, Y(x) - 0.025, z1 + 0.07), (BW - 0.03, Y(x) + 0.025, 0.80), "under", skip="T", texel=0.2)
        x += 0.42
    # rear axle: tube, differential, leaf springs, shock absorbers
    ya = Y(AX_R)
    b.tube([(-0.80, ya, TYRE_R), (0.80, ya, TYRE_R)], 0.055, "under", 10, texel=0.3)
    with b.at(loc=(0.0, ya, TYRE_R), scale=(0.85, 1.0, 1.0)):
        b.sphere(0.17, "under", segs=12, rings=8, texel=0.4)
    with b.at(loc=(0.0, ya - 0.14, TYRE_R), rot=(90, 0, 0)):
        b.cyl(0.075, 0.16, "under", 10, r_top=0.05, texel=0.3)
    b.tube([(0.0, ya - 0.28, TYRE_R + 0.005), (0.0, Y(3.55), 0.50), (0.0, Y(2.25), 0.53)], 0.042, "frame", 8, texel=0.3)  # propeller shaft
    b.box((-0.07, Y(3.55) - 0.05, 0.50), (0.07, Y(3.55) + 0.05, z1 - 0.02), "frame", texel=0.2)  # its centre bearing
    for sx in (-1, 1):
        xs = sx * 0.56
        pts = [(xs, ya - 0.68, 0.52), (xs, ya - 0.34, 0.455), (xs, ya, 0.44), (xs, ya + 0.34, 0.455), (xs, ya + 0.68, 0.52)]
        for (p0, p1) in zip(pts[:-1], pts[1:]):
            dy, dz = p1[1] - p0[1], p1[2] - p0[2]
            with b.at(loc=p0, rot=(math.degrees(math.atan2(dz, dy)), 0, 0)):
                b.box((-0.035, 0.0, -0.022), (0.035, math.hypot(dy, dz) + 0.004, 0.022), "frame", texel=0.25)
        b.box((xs - 0.05, ya - 0.06, TYRE_R + 0.05), (xs + 0.05, ya + 0.06, 0.47), "frame", texel=0.2)  # the spring's seat on the axle
        for dy in (-0.68, 0.68):
            h0, h1 = sorted((sx * (RAIL_W + 0.04), xs + sx * 0.05))
            b.box((h0, ya + dy - 0.035, 0.49), (h1, ya + dy + 0.035, z1 - 0.04), "frame", texel=0.2)  # hangers
        b.tube([(sx * 0.50, ya + 0.10, TYRE_R - 0.03), (sx * (RAIL_W + 0.02), ya + 0.30, z1 - 0.03)], 0.028, "frame", 7, texel=0.25)
        # the inner tyre of each pair, and the brake drum behind it
        tyre(b, sx * (TRACK_R - TYRE_W - 0.045 - TYRE_W / 2), ya, TYRE_R, TYRE_R, TYRE_W)
        with b.at(loc=(sx * 0.60, ya, TYRE_R), rot=(0, 90 * sx, 0)):
            b.cyl(0.17, 0.10, "under", 12, texel=0.3)
        # mud flaps behind the rear wheels
        f0, f1 = sorted((sx * 0.62, sx * (BW - 0.035)))
        b.box((f0, ya + 0.56, 0.20), (f1, ya + 0.575, 0.74), "rubber", texel=0.5)
        b.box((f0, ya + 0.555, 0.72), (f1, ya + 0.585, 0.80), "frame", texel=0.25)
    # the fuel tank behind the axle, between the rails; exhaust down the passenger's side
    b.rbox((-RAIL_W + 0.06, ya + 0.36, 0.33), (RAIL_W - 0.06, ya + 1.10, 0.60), 0.035, "under", segs=2, texel=0.4)
    for dy in (0.50, 0.95):
        b.box((-RAIL_W + 0.04, ya + dy - 0.02, 0.318), (RAIL_W - 0.04, ya + dy + 0.02, 0.33), "frame", texel=0.15)
    ex = -0.72
    b.tube([(-0.30, Y(1.9), 0.42), (ex, Y(2.5), 0.41), (ex, Y(2.9), 0.41)], 0.032, "under", 7, texel=0.25)
    with b.at(loc=(ex, Y(2.9), 0.41), rot=(-90, 0, 0)):
        b.lathe([(0.0, 0.0), (0.085, 0.0), (0.10, 0.03), (0.10, 0.62), (0.085, 0.65), (0.0, 0.65)], "under", 12, hard=30, texel=0.35)
    b.tube([(ex, Y(3.55), 0.41), (ex, Y(4.15), 0.43), (-0.50, Y(4.45), 0.56), (-0.50, Y(5.25), 0.56), (-0.80, Y(5.52), 0.40), (-BW + 0.10, Y(5.60), 0.36)],
           0.03, "under", 7, texel=0.25)

    # ================= the cab's fittings =================
    # under the cab: front axle beam, engine sump and gearbox, so there is no daylight through the arches
    yf = Y(AX_F)
    # a pan under the cab floor, facing down (the shell's own belly strip faces up into the cab)
    face_out(b, [(-0.60, Y(0.30), 0.397), (0.60, Y(0.30), 0.397), (0.60, Y(SL - 0.04), 0.397), (-0.60, Y(SL - 0.04), 0.397)], (0, 0, -1), "under",
             texel=0.15)
    b.tube([(-0.82, yf, TYRE_R - 0.04), (-0.35, yf + 0.02, 0.27), (0.35, yf + 0.02, 0.27), (0.82, yf, TYRE_R - 0.04)], 0.045, "under", 8, texel=0.3)
    b.rbox((-0.26, Y(0.50), 0.25), (0.26, Y(1.25), 0.45), 0.04, "under", segs=2, texel=0.35)
    b.rbox((-0.17, Y(1.25), 0.30), (0.17, Y(2.25), 0.52), 0.05, "under", segs=2, texel=0.35)
    for sx in (-1, 1):
        b.box((sx * RAIL_W - 0.04, Y(0.30), 0.40), (sx * RAIL_W + 0.04, Y(1.95), z1), "frame", skip="T", texel=0.25)
        with b.at(loc=(sx * 0.62, yf, TYRE_R), rot=(0, 90 * sx, 0)):
            b.cyl(0.16, 0.10, "under", 12, texel=0.3)

    # the front bumper: a bar wrapped round the nose, a valance under it, the plate
    def plan(xf, a, d, w_end, x_end, n=9):
        """The bar's line in plan view from the passenger's side round the nose: (x back, w)."""
        half = [(x_end, w_end)]
        for k in range(n + 1):
            t = math.radians(90 * k / n)
            half.append((xf + d * (1 - math.sin(t) ** (2 / 3)), 0.70 + a * math.cos(t) ** (2 / 3)))
        half += [(xf, 0.35), (xf, 0.0)]
        return [(x, -w) for x, w in half] + [(x, w) for x, w in reversed(half[:-1])]

    def sweep(path, prof, mat, texel=0.5):
        """A section (out, z) carried along a plan-view line, kept square to it."""
        rings = []
        for k, (x, w) in enumerate(path):
            x0, w0 = path[max(k - 1, 0)]
            x1, w1 = path[min(k + 1, len(path) - 1)]
            t = Vector((w1 - w0, x1 - x0, 0.0)).normalized()  # Blender (X, Y)
            out = Vector((t.y, -t.x, 0.0))
            if out.dot(Vector((w, x - 0.8, 0.0))) < 0:
                out = -out
            rings.append([(w + out.x * u, Y(x) + out.y * u, z) for u, z in prof])
        loft(b, rings, mat, closed=True, texel=texel, caps=True)

    bar = [(-0.10, 0.415), (-0.035, 0.405), (-0.012, 0.415), (0.0, 0.44), (0.0, 0.50), (0.008, 0.515), (0.008, 0.545), (0.0, 0.56),
           (0.0, 0.615), (-0.012, 0.64), (-0.035, 0.65), (-0.13, 0.652)]
    sweep(plan(-0.018, 0.325, 0.27, 1.025, 0.43), bar, "trim")
    sweep(plan(0.015, 0.30, 0.25, 1.0, 0.40), [(-0.05, 0.27), (-0.012, 0.275), (0.0, 0.29), (0.0, 0.42), (-0.05, 0.42)], "trim", texel=0.4)
    b.box((-0.17, Y(-0.026), 0.44), (0.17, Y(-0.012), 0.62), "trim", texel=0.3)
    b.quad((-0.155, Y(-0.028), 0.452), (0.155, Y(-0.028), 0.452), (0.155, Y(-0.028), 0.608), (-0.155, Y(-0.028), 0.608), "plate", art=True, texel=1.6)

    # the fuel filler in the driver's side skirt behind the wheel (the tank hangs behind the axle)
    xf_, zf_ = BW - 0.004, 0.64
    b.box((xf_, Y(5.78) - 0.075, zf_ - 0.075), (xf_ + 0.008, Y(5.78) + 0.075, zf_ + 0.075), "alu", skip="L", texel=0.2)
    with b.at(loc=(xf_ + 0.008, Y(5.78), zf_), rot=(0, 90, 0)):
        b.lathe([(0.05, 0.0), (0.05, 0.018), (0.04, 0.026), (0.0, 0.028)], "trim", 12, hard=40, texel=0.2)
    # a whip aerial on the passenger's fender
    p, n = ctx["on_side"](1.02, 1.24, -1)
    b.tube([(p[0] + 0.03, p[1], p[2] + 0.0), (p[0] + 0.03, p[1], p[2] + 0.06)], 0.011, "trim", 6, texel=0.1)
    b.tube([(p[0] + 0.03, p[1], p[2] + 0.06), (p[0] + 0.03, p[1] + 0.10, p[2] + 0.72)], 0.004, "chrome", 4, texel=0.1)

    # an amber marker on each front fender, over the arch
    for sx in (-1, 1):
        p, n = ctx["on_side"](0.50, 0.93, sx)
        c = Vector(p)
        b.box((c.x - 0.006, c.y - 0.085, c.z - 0.03), (c.x + 0.006, c.y + 0.085, c.z + 0.03), "trim", texel=0.15)
        lo, hi = sorted((c.x + sx * 0.002, c.x + sx * 0.016))
        b.rbox((lo, c.y - 0.075, c.z - 0.022), (hi, c.y + 0.075, c.z + 0.022), 0.008, "lens_amber", segs=2, texel=0.3)

    # truck mirrors: a tall head on a pair of arms off the door
    on_side = ctx["on_side"]
    for sx in (-1, 1):
        xm, zm = sx * 1.185, 1.42
        ym = Y(1.40)
        b.rbox((xm - 0.10, ym - 0.045, zm - 0.20), (xm + 0.10, ym + 0.045, zm + 0.20), 0.03, "trim", segs=3, texel=0.5)
        face_out(b, [(xm - 0.08, ym + 0.047, zm - 0.18), (xm + 0.08, ym + 0.047, zm - 0.18), (xm + 0.08, ym + 0.047, zm + 0.18),
                     (xm - 0.08, ym + 0.047, zm + 0.18)], (0, 1, 0), "chrome", texel=0.5)
        for zd, za in ((-0.23, 1.20), (0.23, 1.56)):
            p, n = on_side(1.335, za, sx)
            foot = Vector(p) - Vector(n) * 0.01
            b.tube([tuple(foot), tuple(Vector(p) + Vector(n) * 0.05), (xm - sx * 0.02, ym, zm + zd), (xm - sx * 0.02, ym, zm + zd * 0.8)],
                   0.012, "trim", 6, texel=0.25)


SPEC["after"] = after


def build():
    return car.build(SPEC)
