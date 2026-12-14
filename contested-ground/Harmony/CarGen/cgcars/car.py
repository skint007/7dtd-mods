"""Builds one car body from a spec (see cars/*.py). The wheels and steering wheel are separate
models (wheel.py), placed by the Unity script from the body's `meta`.

Specs are written in the reference frame of REFERENCE.md (x back from the front bumper, height
above the ground, metres) and turned into Blender space here: the middle of the car on the
ground, the front at -y, the car's left (the driver's side) at +x.

Spec keys:

  name, title      model name (mod prefix, letters and digits) and display name
  L, W             length and width of the body; mass in kg
  axles            x of the front and rear wheel centres
  wheel_r, wheel_w tyre radius and width
  sill             height of the bottom of the body sides
  top              side outline over the top, (x, z) from the front bottom corner to the rear one;
                   the bumpers are part of it
  cabin            (x0, x1): the hollow part of the core, firewall to the back of the rear seat
  floor            cabin floor height
  gh               Greenhouse(...) keyword arguments, x positions (belt is read off `top` at ws)
  b_pillars        x of each B pillar; side_closed [(x0, x1)]: greenhouse side that is panel
  seats            [(x across, x along, kind)]: kind "bucket" or "bench"
  lights           head, tail, grille, intake: outlines for decals (see details())
  door_seams, door_handles, fuel_door   along x
  bumpers          {"front"/"rear": (z0, z1, depth, material)} for separate bumpers (trucks)
  flares           black arch trim; running_boards (z0, z1)
  bed, highroof, box   a pickup bed, a van's high roof and closed back, a moving truck's box
  wear, rust       how worn the paint is
"""
from cgarcade.build import Builder

from .body import Greenhouse, Surface, bar, decal, prism, rounded, seat, slab, z_on

SIDE_T = 0.2  # side slab thickness: covers the tyre's width inside the arch


def materials(b, spec):
    wear = spec.get("wear", 1.2)
    b.block = dict(title=spec["title"], wear=wear)
    b.material("paint", kind="paint_metal", color=(0.74, 0.74, 0.74), rough=0.42, paint=True,
               chips=0.55, scratch=0.55, rust=spec.get("rust", 0.6), dust=0.55, grime=0.65, edge_width=0.05)
    b.material("trim", kind="plastic", color=(0.035, 0.035, 0.037), rough=0.6, scratch=0.5, dust=0.6, grime=0.7)
    b.material("chrome", kind="chrome", rust=0.35)
    b.material("under", kind="paint_metal", color=(0.05, 0.048, 0.045), rough=0.8, rust=0.9, dust=0.4, grime=0.9)
    b.material("lens", kind="plexi", color=(0.55, 0.56, 0.55), rough=0.12, dust=0.8, grime=0.7)
    b.material("lamp", kind="chrome", color=(0.62, 0.63, 0.64), rust=0.1, dust=0.5)
    b.material("lens_red", kind="plexi", color=(0.34, 0.025, 0.02), rough=0.15, dust=0.7, grime=0.6)
    b.material("lens_amber", kind="plexi", color=(0.6, 0.27, 0.02), rough=0.15, dust=0.7, grime=0.6)
    b.material("glass", kind="plexi", color=(0.04, 0.05, 0.05), rough=0.08, dust=0.9, grime=0.6, scratch=0.8)
    b.material("seat", kind="vinyl", color=spec.get("seat_color", (0.16, 0.13, 0.11)), rough=0.6,
               under=(0.42, 0.36, 0.22), chips=0.5)
    b.material("dash", kind="plastic", color=(0.06, 0.055, 0.05), rough=0.65, dust=0.8, grime=0.5)
    b.material("carpet", kind="felt", color=(0.09, 0.08, 0.07), dust=0.6, grime=0.9)
    b.material("liner", kind="felt", color=(0.42, 0.39, 0.34), dust=0.25, grime=0.6, chips=0.0)
    b.material("frame", kind="paint_metal", color=(0.05, 0.05, 0.05), rust=0.6)
    b.material("bedliner", kind="rubber", color=(0.03, 0.03, 0.03), rough=0.9, dust=0.9, grime=0.6)
    b.material("plate", kind="print", image="plate.png", under="steel", rough=0.4, chips=0.4, peel=0.0, fade=0.4)


def build(spec):
    b = Builder(spec["name"])
    materials(b, spec)
    L, W = spec["L"], spec["W"]
    half = L / 2

    def Y(x):
        return x - half

    top = [(Y(x), z) for x, z in spec["top"]]
    zs = spec["sill"]
    r = spec["wheel_r"]
    fa, ra = (Y(x) for x in spec["axles"])
    arch = spec.get("arch", 0.04)
    arches = [(fa, r, r + arch), (ra, r, r + arch)]
    hw = W / 2
    xin = hw - SIDE_T
    c0, c1 = (Y(x) for x in spec["cabin"])
    zf = spec["floor"]
    meta = dict(L=L, W=W, wheel_r=r, wheel_w=spec["wheel_w"], mass=spec.get("mass", 1400))
    yf, yr = top[0][0], top[-1][0]

    # ---- side slabs: outer skin with the arches; the inside face is the door card --------------
    rad = spec.get("round", 0.06)
    # slice the panels so shape() can bend them: across the length, and up the sides
    n = int((yr - yf) / 0.22)
    cuts = [("y", yf + (yr - yf) * (i + 0.5) / n) for i in range(n)]
    ztop = max(z for _, z in top)
    cuts += [("z", zs + (ztop - zs) * k) for k in (0.2, 0.4, 0.6, 0.8)]
    for side in (-1, 1):
        x0, x1 = (xin, hw) if side > 0 else (-hw, -xin)
        rounded(b, lambda t, x0=x0, x1=x1: slab(t, top, zs, x0, x1, "paint", arches=arches, cap_mat="paint"),
                radius=rad, keep=lambda e: not all(abs(abs(v.co.x) - xin) < 1e-3 for v in e.verts), cuts=cuts)

    # ---- core: hood, cabin floor, trunk or bed; its sides are the wheel housings ----------------
    bed = spec.get("bed")
    deck = spec.get("rear_deck")
    core_top = [(y, z) for y, z in top if y < c0]
    core_top += [(c0, z_on(top, c0)), (c0 + 1e-4, zf), (c1 - 1e-4, zf)]
    if bed:
        core_top += [(c1, bed["floor"]), (yr - 0.02, bed["floor"])]
        core_top += [p for p in top if p[0] > yr - 0.02 and p[1] < bed["floor"]]
    else:
        core_top.append((c1, deck if deck is not None else z_on(top, c1)))
        core_top += [(y, z) for y, z in top if y > c1]
    eps = 0.004
    rounded(b, lambda t: slab(t, core_top, zs + 0.06, -xin + eps, xin - eps, "paint", cap_mat="under"),
            radius=rad, keep=lambda e: abs(e.verts[0].co.x - e.verts[1].co.x) > 0.1,
            cuts=[("x", (2 * i / 6 - 1) * (xin - eps)) for i in range(1, 6)] + cuts[:n])
    # underside, darker
    b.quad((-hw + 0.01, yr - 0.05, zs + 0.059), (hw - 0.01, yr - 0.05, zs + 0.059),
           (hw - 0.01, yf + 0.05, zs + 0.059), (-hw + 0.01, yf + 0.05, zs + 0.059), "under", texel=0.3)

    # ---- greenhouse ------------------------------------------------------------------------
    g = dict(spec["gh"])
    for k in ("ws", "roof_f", "roof_r", "rw"):
        g[k] = Y(g[k])
    belt = z_on(top, g["ws"]) if "belt" not in spec else spec["belt"]
    gh = Greenhouse(belt=belt, xb=hw - 0.035, **g)
    gh.roof(b, "paint", "liner")
    gh.a_pillar(b, "paint", "liner")
    for yb in spec.get("b_pillars", ()):
        gh.b_pillar(b, "paint", "liner", Y(yb))
    if spec.get("c_pillar", True):
        gh.c_pillar(b, "paint", "liner", **spec.get("c_pillar_kw", {}))
    for x0, x1 in spec.get("side_closed", ()):
        y0, y1 = Y(x0), Y(x1)
        pts = [(y0, gh.belt), (y1, gh.belt)]
        steps = 6
        pts += [(y1 - (y1 - y0) * k / steps, gh.top_z(y1 - (y1 - y0) * k / steps) - 0.002) for k in range(steps + 1)]
        gh.side_panel(b, pts, "paint", "liner")
    gh.windshield_frame(b, "trim")
    meta["roof_z"] = gh.roof_z
    meta["belt"] = belt

    # ---- cabin: dash, floor carpet, seats ------------------------------------------------------
    dash_y = c0
    b.box((-xin + 0.01, dash_y, belt - 0.34), (xin - 0.01, dash_y + 0.36, belt - 0.02), "dash", skip="D", texels={"F": 0.3})
    b.box((-xin + 0.02, dash_y + 0.05, belt - 0.02), (xin - 0.02, dash_y + 0.3, belt + 0.02), "dash", skip="D")
    b.quad((-xin + 0.01, c0 + 0.005, zf + 0.004), (xin - 0.01, c0 + 0.005, zf + 0.004), (xin - 0.01, c1 - 0.005, zf + 0.004),
           (-xin + 0.01, c1 - 0.005, zf + 0.004), "carpet", texel=0.5)
    drv_x = None
    meta["seats"] = []
    sh = spec.get("seat_h", 0.26)
    for sx, sx_along, kind in spec["seats"]:
        sy = Y(sx_along)
        if kind == "bench":
            seat(b, sx, sy, zf + sh, "seat", "frame", w=2 * xin - 0.08, bench=True, back=0.46)
        else:
            seat(b, sx, sy, zf + sh, "seat", "frame")
        meta["seats"].append((sx, sy, zf + sh, kind))
        if drv_x is None:
            drv_x = sx
    # steering column; the wheel itself is a separate model so it can turn
    steer = (drv_x, dash_y + spec.get("steer_reach", 0.42), belt + spec.get("steer_up", 0.02))
    bar(b, (drv_x, dash_y + 0.2, belt - 0.12), steer, 0.06, 0.06, "dash", up=(1, 0, 0))
    meta["steer"] = steer
    meta["steer_tilt"] = spec.get("steer_tilt", 62)

    # ---- separate bumpers (trucks), mirrors, running boards, flares -----------------------------
    for end, (z0, z1, depth, mat) in spec.get("bumpers", {}).items():
        if end == "front":
            b.rbox((-hw - 0.02, yf - 0.03, z0), (hw + 0.02, yf - 0.03 + depth, z1), 0.04, mat, segs=2)
        else:
            b.rbox((-hw - 0.02, yr + 0.03 - depth, z0), (hw + 0.02, yr + 0.03, z1), 0.04, mat, segs=2)
    my = g["ws"] + spec.get("mirror_back", 0.16)
    mz = belt + spec.get("mirror_up", 0.04)
    ms = spec.get("mirror_size", (0.2, 0.09, 0.13))
    for side in (-1, 1):
        x = side * (hw - 0.02)
        b.rbox((min(x, x + side * ms[0]), my - ms[1] / 2, mz), (max(x, x + side * ms[0]), my + ms[1] / 2, mz + ms[2]), 0.025, "trim", segs=2)
    if "running_boards" in spec:
        z0, z1 = spec["running_boards"]
        for side in (-1, 1):
            xa, xb2 = sorted((side * (hw - 0.12), side * (hw + 0.03)))
            b.box((xa, fa + r + 0.12, z0), (xb2, ra - r - 0.12, z1), "trim")
    if spec.get("flares"):
        for ay in (fa, ra):
            for side in (-1, 1):
                pts = [(side * (hw + 0.012), p[0], p[1]) for p in _arch(ay, r, r + arch + 0.03, zs + 0.02)]
                b.tube(pts, 0.035, "trim", 6)

    # ---- under: axles, exhaust ---------------------------------------------------------------
    for ay in (fa, ra):
        with b.at(loc=(-xin, ay, r), rot=(0, 90, 0)):
            b.cyl(0.045, 2 * xin, "under", 8)
    with b.at(loc=(-0.45, yr - 0.15, zs + 0.03), rot=(90, 0, 0)):
        b.cyl(0.035, 0.5, "under", 8, caps="")

    if bed:
        _bed(b, spec, gh, bed, Y(bed["start"]), yr, xin, hw)
    if "highroof" in spec:
        _closed_back(b, gh, yr, spec["highroof"].get("back_window"))
    if "box" in spec:
        _box(b, spec, Y, cuts, rad)

    shape(b, spec, belt, fa, ra, yf, yr)
    details(b, spec, meta, Y, hw, belt, zs, yf, yr)

    # colliders: the block's bounds first, then the cabin (players stand on the roof and hood)
    b.collider((-hw, yf - 0.1, zs), (hw, yr + 0.1, max(z for _, z in top)))
    b.collider((-gh.xb, g["ws"], belt), (gh.xb, g["rw"], gh.roof_z + gh.crown))
    if "box" in spec:
        bx = spec["box"]
        b.collider((-bx["w"] / 2, Y(bx["nose_x"]), bx["floor"]), (bx["w"] / 2, Y(bx["rear_x"]), bx["top"]))
    meta["wheels"] = [(side * (hw - spec["wheel_w"] / 2 - 0.02), y, r) for y in (fa, ra) for side in (1, -1)]
    meta["extra"] = {}
    b.car = meta
    return b


def _arch(ay, za, rr, zs, n=10):
    from .body import arch_points

    return arch_points(ay, za, rr, zs, n)


def _bed(b, spec, gh, bed, y0, yr, xin, hw):
    """A pickup's bed: the floor between the wheel housings, the tailgate, and the cab's back wall
    with its little rear window, all behind the greenhouse."""
    zf, rail = bed["floor"], bed["rail"]
    b.quad((-xin + 0.005, y0 + 0.05, zf + 0.006), (xin - 0.005, y0 + 0.05, zf + 0.006), (xin - 0.005, yr - 0.08, zf + 0.006),
           (-xin + 0.005, yr - 0.08, zf + 0.006), "bedliner", texel=0.5)
    # tailgate across the rear, between the side slabs
    t = 0.06
    yt = yr - 0.02
    b.box((-xin, yt - t, zf), (xin, yt, rail - 0.01), "paint", texels={"B": 1.0, "F": 0.6})
    b.box((-xin - 0.01, yt - t - 0.01, rail - 0.02), (xin + 0.01, yt + 0.005, rail + 0.01), "trim", skip="D")
    # rail caps
    for side in (-1, 1):
        xa, xb2 = sorted((side * xin, side * hw))
        b.box((xa, y0, rail - 0.005), (xb2, yt, rail + 0.02), "trim", skip="D")
    # cab back wall from the bed floor to the roof, with a window
    yb = y0 + 0.01
    zt = gh.top_z(yb - 0.02)
    wz0, wz1 = gh.belt + 0.08, zt - 0.08
    ww = gh.xr * 0.62
    b.box((-hw + 0.03, yb - 0.06, zf), (hw - 0.03, yb, gh.belt + 0.08), "paint", skip="D")
    b.box((-gh.xr, yb - 0.06, wz1), (gh.xr, yb, zt), "paint", skip="")
    for side in (-1, 1):
        xa, xb2 = sorted((side * ww, side * gh.x_at(gh.belt + 0.1)))
        b.box((xa, yb - 0.06, wz0), (xb2, yb, wz1), "paint", skip="")


def _closed_back(b, gh, yr, window):
    """A van's rear doors: a closed panel across the back of the greenhouse."""
    yb = gh.rw - 0.005
    z0, z1 = gh.belt - 0.02, gh.roof_end_r - 0.01
    x0, x1 = gh.x_at(z0) - 0.01, gh.x_at(z1) - 0.01
    outer = [(-x0, yb, z0), (x0, yb, z0), (x1, yb, z1), (-x1, yb, z1)]
    inner = [(x, y - 0.05, z) for x, y, z in outer]
    from mathutils import Vector
    outer_v = [Vector(p) for p in outer]
    # faces the back (+y): counter-clockwise seen from behind is right to left in x
    prism(b, [outer_v[1], outer_v[0], outer_v[3], outer_v[2]], [Vector(p) for p in (inner[1], inner[0], inner[3], inner[2])], "paint",
          inner_mat="liner")


def _box(b, spec, Y, cuts, rad):
    """A moving truck's box: an extruded side outline (the raked nose of the attic over the cab,
    the flat top, the back) across the box's own width, rounded like the body."""
    bx = spec["box"]
    pts = [(Y(x), z) for x, z in bx["outline"]]
    w = bx["w"] / 2
    zc = [("z", bx["floor"] + (bx["top"] - bx["floor"]) * k) for k in (0.25, 0.5, 0.75)]
    yc = [("y", Y(x)) for x in [bx["nose_x"] + (bx["rear_x"] - bx["nose_x"]) * (i + 0.5) / 14 for i in range(14)]]
    rounded(b, lambda t: t.extrude(pts, -w, w, "paint", cap_mat="paint"), radius=0.07, cuts=zc + yc + [("x", 0.0)])
    # roll-up door ribs on the back, and the frame rails under the box
    yb = Y(bx["rear_x"])
    for k in range(9):
        z = bx["floor"] + 0.15 + k * (bx["top"] - bx["floor"] - 0.4) / 8
        b.box((-w + 0.12, yb, z - 0.008), (w - 0.12, yb + 0.012, z + 0.008), "trim", skip="F", texel=0.4)
    for side in (-1, 1):
        b.box((side * 0.45 - 0.05, Y(bx["nose_x"]) + 0.6, bx["floor"] - 0.22), (side * 0.45 + 0.05, yb, bx["floor"]), "under")


def shape(b, spec, belt, fa, ra, yf, yr):
    """Bend the finished body the way a modern car's surfaces curve, which straight extrusions
    don't: the nose and tail narrow in plan view ahead of the front axle and behind the rear one,
    and the sides swell out at mid height, tucking in at the sill and the shoulder. Everything
    moves together (bumpers and lights with the panels), so nothing pokes out."""
    kf, kr = spec.get("taper", (0.11, 0.07))
    zs = spec["sill"]
    zmid = spec.get("swell_z", zs + (belt - zs) * 0.55)
    swell = spec.get("swell", 0.035)
    zlimit = spec.get("shape_below", 99.0)
    for v in b.bm.verts:
        x, y, z = v.co
        if z > zlimit:
            continue
        t = 0.0
        if y < fa:
            u = min(1.0, (fa - y) / (fa - yf))
            t = kf * u ** 2.2
        elif y > ra:
            u = min(1.0, (y - ra) / (yr - ra))
            t = kr * u ** 2.2
        f = 1.0 - t
        if z < belt + 0.02:
            h = (z - zmid) / max(zmid - zs, belt - zmid)
            f *= 1.0 - swell * min(1.0, h * h)
        v.co.x = x * f


def details(b, spec, meta, Y, hw, belt, zs, yf, yr):
    """Lamps, grilles, plates, seams and handles laid onto the shaped body."""
    surf = Surface(b)
    front, rear = -(abs(yf) + 1.5), abs(yr) + 1.5
    lights = spec.get("lights", {})
    hl = lights.get("head")
    meta["lights"] = dict(head=[], tail=[])
    if hl:
        # (x_in, z_in_bottom, z_in_top), (x_out, z_out_bottom, z_out_top): the lamp runs from near
        # the middle out to the corner, where the rays wrap it round onto the wing
        (xi, zi0, zi1), (xo, zo0, zo1) = hl["in"], hl["out"]
        for side in (1, -1):
            out = [(side * xi, zi0), (side * xo, zo0), (side * xo, zo1), (side * xi, zi1)]
            grow = [(side * (xi - 0.015), zi0 - 0.015), (side * (xo + 0.01), zo0 - 0.015), (side * (xo + 0.01), zo1 + 0.012),
                    (side * (xi - 0.015), zi1 + 0.012)]
            decal(b, surf, grow, "y", -1, "trim", lift=0.003, start=-front)
            decal(b, surf, out, "y", -1, "lens", lift=0.008, start=-front, texel=1.6)
            # the lamp's reflector, a bright strip inside the lens
            mid = [(side * (xi + 0.04), zi0 + 0.02), (side * (xi + (xo - xi) * 0.45), zo0 + 0.02),
                   (side * (xi + (xo - xi) * 0.45), (zo1 + zi1) / 2 - 0.015), (side * (xi + 0.04), zi1 - 0.015)]
            decal(b, surf, mid, "y", -1, "lamp", lift=0.006, start=-front, grid=(4, 2))
            loc, _ = surf.hit((side * (xi + 0.08), front, (zi0 + zi1) / 2), (0, 1, 0), 6)
            if loc is not None:
                meta["lights"]["head"].append((loc.x, loc.y - 0.03, loc.z))
    gr = lights.get("grille")
    if gr:
        x, z0, z1 = gr
        decal(b, surf, [(-x, z0), (x, z0), (x, z1), (-x, z1)], "y", -1, "trim", lift=0.004, start=-front, grid=(8, 2))
        bars = spec.get("grille_bars", 3)
        for k in range(bars):
            zb = z0 + (z1 - z0) * (k + 0.5) / bars
            decal(b, surf, [(-x + 0.03, zb - 0.008), (x - 0.03, zb - 0.008), (x - 0.03, zb + 0.008), (-x + 0.03, zb + 0.008)],
                  "y", -1, spec.get("grille_mat", "chrome"), lift=0.007, start=-front, grid=(8, 1))
    it = lights.get("intake")
    if it:
        (xt, zt), (xb, zb) = it
        decal(b, surf, [(-xb, zb), (xb, zb), (xt, zt), (-xt, zt)], "y", -1, "trim", lift=0.004, start=-front, grid=(10, 3))
    fog = lights.get("fog")
    if fog:
        x, z, s = fog
        for side in (1, -1):
            decal(b, surf, [(side * (x - s), z - s / 2), (side * (x + s), z - s / 2), (side * (x + s), z + s / 2), (side * (x - s), z + s / 2)],
                  "y", -1, "lens", lift=0.006, start=-front, grid=(2, 1))
    tl = lights.get("tail")
    if tl:
        (xi, zi0, zi1), (xo, zo0, zo1) = tl["in"], tl["out"]
        for side in (1, -1):
            grow = [(side * (xi - 0.012), zi0 - 0.012), (side * (xo + 0.01), zo0 - 0.012), (side * (xo + 0.01), zo1 + 0.012),
                    (side * (xi - 0.012), zi1 + 0.012)]
            decal(b, surf, grow, "y", 1, "trim", lift=0.003, start=rear)
            decal(b, surf, [(side * xi, zi0), (side * xo, zo0), (side * xo, zo1), (side * xi, zi1)], "y", 1, "lens_red",
                  lift=0.008, start=rear, texel=1.6)
            loc, _ = surf.hit((side * (xi + xo) / 2, rear, (zi0 + zi1) / 2), (0, -1, 0), 6)
            if loc is not None:
                meta["lights"]["tail"].append((loc.x, loc.y + 0.03, loc.z))
    # plates
    for end, (z, sign) in (("front", (lights.get("plate_front", zs + 0.2), -1)), ("rear", (lights.get("plate_rear", zs + 0.45), 1))):
        if z is None:
            continue
        # left to right as seen by someone standing at that end (from behind, +x is on their left)
        xl = -0.16 if sign < 0 else 0.16
        decal(b, surf, [(xl, z - 0.075), (-xl, z - 0.075), (-xl, z + 0.075), (xl, z + 0.075)], "y", sign, "plate",
              lift=0.01, start=(-front if sign < 0 else rear), grid=(1, 1), art=True, texel=2.0)
    # door seams and handles, both sides
    seam_top = belt - 0.015
    for side in (1, -1):
        for x in spec.get("door_seams", ()):
            y = Y(x)
            decal(b, surf, [(y - 0.005, zs + 0.06), (y + 0.005, zs + 0.06), (y + 0.005, seam_top), (y - 0.005, seam_top)],
                  "x", side, "trim", lift=0.002, start=hw + 1.0, grid=(1, 6), texel=0.2)
        for x in spec.get("door_handles", ()):
            y = Y(x)
            hz = belt - spec.get("handle_drop", 0.08)
            decal(b, surf, [(y - 0.075, hz - 0.018), (y + 0.075, hz - 0.018), (y + 0.075, hz + 0.018), (y - 0.075, hz + 0.018)],
                  "x", side, "chrome", lift=0.012, start=hw + 1.0, grid=(3, 1), texel=0.4)
        # a side marker by each corner
        for x, mat in ((spec["axles"][0] - spec["wheel_r"] - 0.15, "lens_amber"), (spec["axles"][1] + spec["wheel_r"] + 0.2, "lens_red")):
            y = Y(x)
            z = zs + 0.32
            decal(b, surf, [(y - 0.05, z - 0.02), (y + 0.05, z - 0.02), (y + 0.05, z + 0.02), (y - 0.05, z + 0.02)], "x", side, mat,
                  lift=0.004, start=hw + 1.0, grid=(1, 1))
    if "fuel_door" in spec:
        x, z = spec["fuel_door"]
        y = Y(x)
        decal(b, surf, [(y - 0.09, z - 0.07), (y + 0.09, z - 0.07), (y + 0.09, z + 0.07), (y - 0.09, z + 0.07)], "x", 1, "trim",
              lift=0.002, start=hw + 1.0, grid=(2, 2))
        decal(b, surf, [(y - 0.08, z - 0.06), (y + 0.08, z - 0.06), (y + 0.08, z + 0.06), (y - 0.08, z + 0.06)], "x", 1, "paint",
              lift=0.004, start=hw + 1.0, grid=(2, 2))
    # the hood's shut lines, seen from above
    if spec.get("hood"):
        x0, x1, half = spec["hood"]
        y0, y1 = Y(x0), Y(x1)
        for sx in (half, -half):
            decal(b, surf, [(sx - 0.004, y0), (sx + 0.004, y0), (sx + 0.004, y1), (sx - 0.004, y1)], "z", 1, "trim", lift=0.002,
                  start=4.0, grid=(1, 8), texel=0.2)
