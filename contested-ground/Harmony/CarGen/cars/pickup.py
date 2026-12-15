"""A full-size crew-cab pickup with a short bed, proportioned on a 2021 F-150 SuperCrew 5.5 ft
(REFERENCE.md section 4): a tall blunt nose with a big grille between stacked lamps, a long flat
hood, an upright cab whose back wall drops straight to the bed rail, an open box with a tailgate,
big tyres under flared arches, chrome bumpers standing proud of the body. The styling is made up.

The shell is the body without its bumpers: it starts 5 cm behind the front bumper's face (the
whole nose "leans back" by that much) and ends at the tailgate (shell_L). The bumpers are bars
swept round the shell's nose and tail by `after`; each hides the pole its end of the shell closes
on, so nothing drawn on the shell comes near one."""
import math

import numpy as np

from cgcars import car
from cgcars.shell import rounded_rect

L = 5.885
SL = 5.80  # the tailgate's face, where the shell ends
NOSE = 0.05  # how far the shell's face sits behind the front bumper's
HW = 0.985  # the body side; the arch flares take it out to the 2.03 m of the real truck
CAB0, CAB = 3.88, 3.95  # the cab's back wall: where the roof ends and where the wall meets the bed rail
GAP = 3.985  # the gap between cab and box
BED = (4.05, 5.73, 0.87)  # the box's inside: front wall, tailgate, half width
BED_DEPTH = 0.52
RAIL = 1.42


def rrect(x0, z0, x1, z1, r, n=4):
    """A rectangle's outline with its corners rounded by r."""
    return [tuple(p) for p in rounded_rect(x0, z0, x1, z1, r, n).tolist()]


def fillet(pts, r, n=4):
    """A polygon's outline with every corner rounded by about r."""
    out = []
    m = len(pts)
    for k in range(m):
        a, p, c = pts[k - 1], pts[k], pts[(k + 1) % m]
        la, lc = math.dist(a, p), math.dist(c, p)
        t = min(r, 0.45 * la, 0.45 * lc)
        s0 = (p[0] + (a[0] - p[0]) * t / la, p[1] + (a[1] - p[1]) * t / la)
        s1 = (p[0] + (c[0] - p[0]) * t / lc, p[1] + (c[1] - p[1]) * t / lc)
        for q in range(n + 1):
            u = q / n
            out.append(tuple((1 - u) ** 2 * s0[d] + 2 * u * (1 - u) * p[d] + u * u * s1[d] for d in (0, 1)))
    return out


# ---- the bumpers: bars swept round the ends of the shell ------------------------------------------
def end_path(sh, z, rear, far, n=24):
    """The shell's outline in plan at height z round its nose (or tail), from `far` back along the
    passenger's side, round the end, to `far` along the driver's side: [(X, Y, nX, nY)] in Blender
    space, n being the outward normal."""
    cap = sh.caps[1 if rear else 0]
    ring, _ = sh.ring(np.array([sh.L - 0.3 if rear else 0.3]))
    a, c = sh.at("B", -1), sh.at("H", 0)
    r = float(np.interp(z, ring[0, a:c + 1, 1], np.arange(a, c + 1)))
    w0 = float(np.interp(r, np.arange(sh.NR), ring[0, :, 0]))
    depth, power = (float(v[0]) for v in sh.cap_shape(cap, np.array([w0]), np.array([z])))
    rho = np.linspace(0.0, 1.0, n)
    d = depth * (1 - (1 - rho ** power) ** (1 / power))
    d = np.concatenate([d, np.linspace(depth, far, 9)[1:]])
    p = sh.to_blender(sh.eval(sh.L - d if rear else d, np.full(len(d), sh.NR - 1 - r)))
    right = [(float(q[0]), float(q[1])) for q in p]
    pts = [(-x, y) for x, y in reversed(right)] + [(0.0, right[0][1])] + right
    out = []
    for i, (x, y) in enumerate(pts):
        (xa, ya), (xb, yb) = pts[max(i - 1, 0)], pts[min(i + 1, len(pts) - 1)]
        tx, ty = xb - xa, yb - ya
        ln = math.hypot(tx, ty)
        nx, ny = (-ty / ln, tx / ln) if rear else (ty / ln, -tx / ln)
        out.append((x, y, nx, ny))
    return out


def sweep(b, path, section, mats, flip, caps="chrome"):
    """A bar along `path`: section(i) gives its outline [(out, z)...] at path point i (out along the
    normal; ending on its first point closes it), mats(i, k) the material of the stretch from outline
    point k to k + 1 (None for none).
    Smooth along the bar, a hard edge at every outline point."""
    rings = [[(x + nx * o, y + ny * o, z) for o, z in section(i)] for i, (x, y, nx, ny) in enumerate(path)]
    m = len(rings[0])
    for k in range(m - 1):
        if all(mats(i, k) is None for i in range(len(rings) - 1)):
            continue
        row0 = [b.bm.verts.new(r[k]) for r in rings]
        row1 = [b.bm.verts.new(r[k + 1]) for r in rings]
        for i in range(len(rings) - 1):
            mat = mats(i, k)
            vs = [row0[i], row0[i + 1], row1[i + 1], row1[i]]
            if flip:
                vs.reverse()
            f = b.bm.faces.new(vs)
            f.material_index = b.slot(mat or caps)
            f.smooth = True
            f[b.texel] = 0.5
    if caps:
        # each end closed with a face looking along the bar, away from the ring before it
        for ring, prev in ((rings[0], rings[1]), (rings[-1], rings[-2])):
            if ring[0] == ring[-1]:  # a section that closes on itself
                ring, prev = ring[:-1], prev[:-1]
            c0 = [sum(q[a] for q in ring) / len(ring) for a in range(3)]
            c1 = [sum(q[a] for q in prev) / len(prev) for a in range(3)]
            nrm = [0.0, 0.0, 0.0]  # Newell's sum: the normal of the ring as it is listed
            for (x0, y0, z0), (x1, y1, z1) in zip(ring, ring[1:] + ring[:1]):
                nrm[0] += (y0 - y1) * (z0 + z1)
                nrm[1] += (z0 - z1) * (x0 + x1)
                nrm[2] += (x0 - x1) * (y0 + y1)
            out = sum(nrm[a] * (c0[a] - c1[a]) for a in range(3)) > 0
            b.face(ring if out else list(reversed(ring)), caps, texel=0.3)


def slot_depth(x, spans, deep=0.03, taper=0.05):
    """How deep the slot in a bumper's face is at X: `deep` inside each (x0, x1), fading out over `taper`."""
    x = abs(x)
    return deep * max(0.0, max(min(1.0, (x - x0) / taper + 1, (x1 - x) / taper + 1) for x0, x1 in spans))


def plate(b, y, z, fwd):
    """A licence plate in its frame, standing on a face at y that looks along fwd (-1 the nose, 1 the tail)."""
    x0, x1 = (0.155, -0.155) if fwd > 0 else (-0.155, 0.155)
    yp = y + fwd * 0.014
    b.quad((x0, yp, z - 0.078), (x1, yp, z - 0.078), (x1, yp, z + 0.078), (x0, yp, z + 0.078), "plate", art=True, texel=1.6)
    b.box((-0.17, min(y - fwd * 0.03, yp - fwd * 0.001), z - 0.09), (0.17, max(y - fwd * 0.03, yp - fwd * 0.001), z + 0.09), "trim",
          skip="F" if fwd > 0 else "B", texel=0.4)


FOG = (0.62, 0.80)  # the fog lamps' pockets in the front bumper, across
GRILLE = (0.56, 1.18)  # the grille's half width and its top (it runs down behind the bumper)


def bumpers(b, sh):
    # front: a chrome bar with an intake slot in the middle and a fog lamp pocket either side
    path = end_path(sh, sh.caps[0]["pole"], False, 0.41)
    slots = [(0.0, 0.40), FOG]

    def proud(i):
        return 0.028 + 0.022 * max(0.0, -path[i][3]) ** 2

    def sec_f(i):
        p = proud(i)
        d = max(0.0, slot_depth(path[i][0], slots))
        return [(-0.05, 0.755), (p - 0.02, 0.755), (p, 0.735), (p, 0.565), (p - d, 0.555), (p - d, 0.455), (p, 0.445),
                (p - 0.04, 0.40), (-0.05, 0.395)]

    def mat_f(i, k):
        d = max(slot_depth(path[i][0], slots), slot_depth(path[i + 1][0], slots))
        return "grille" if k in (3, 4, 5) and d > 1e-4 else "chrome"

    sweep(b, path, sec_f, mat_f, flip=True)
    # the air dam under it
    nose = [q for q in path if q[3] < -0.5]
    # it hangs below the body, so its back shows from the side: the section closes on itself
    sweep(b, nose, lambda i: [(-0.06, 0.40), (-0.015, 0.40), (-0.03, 0.315), (-0.06, 0.315), (-0.06, 0.40)], lambda i, k: "trim",
          flip=True, caps="trim")
    y0 = min(q[1] for q in path)
    plate(b, y0 - 0.05, 0.655, -1)
    for side in (1, -1):
        # fog lamps
        x = side * 0.5 * (FOG[0] + FOG[1])
        i = min(range(len(path)), key=lambda k: abs(path[k][0] - x))
        q, o = path[i], proud(i) - 0.026
        c = (q[0] + q[2] * o, q[1] + q[3] * o, 0.505)
        with b.at(loc=c, scale=(1, 0.6, 1)):
            b.sphere(0.036, "proj", segs=10, rings=6)
        ring = [(c[0] + math.cos(2 * math.pi * k / 12) * 0.042, c[1] - 0.012, c[2] + math.sin(2 * math.pi * k / 12) * 0.042) for k in range(12)]
        b.tube(ring, 0.006, "chrome", 4, closed=True, texel=0.4)
    # the grille's insert: a flat back (the sunk shell is creased where its end closes), three bars, a centre post
    yg, z0 = y0 + 0.042, 0.75
    xg, z1 = GRILLE[0] - 0.012, GRILLE[1] - 0.012
    b.quad((-xg, yg, z0), (xg, yg, z0), (xg, yg, z1), (-xg, yg, z1), "grille", texel=0.5)  # facing forward
    for k in range(9):
        z = z0 + (z1 - z0) * (k + 0.5) / 9
        b.box((-xg, yg - 0.012, z - 0.006), (xg, yg, z + 0.006), "grille", skip="B", texel=0.2)
    for z in (0.86, 0.97, 1.08):
        b.rbox((-xg, yg - 0.034, z - 0.017), (xg, yg - 0.006, z + 0.017), 0.008, "chrome", segs=2, texel=0.3)
    b.rbox((-0.03, yg - 0.04, z0), (0.03, yg - 0.004, z1), 0.008, "chrome", segs=2, texel=0.3)
    # the intake's bars
    y = y0 - 0.05 + 0.018
    for z in (0.485, 0.525):
        b.tube([(-0.40, y, z), (0.40, y, z)], 0.007, "trim_gloss", 4, texel=0.2)

    # rear: a step bumper, deepest behind the tailgate
    path = end_path(sh, sh.caps[1]["pole"], True, 0.36)

    def sec_r(i):
        p = 0.028 + 0.057 * max(0.0, path[i][3]) ** 2
        return [(-0.05, 0.755), (p - 0.018, 0.755), (p, 0.738), (p, 0.60), (p - 0.05, 0.515), (-0.05, 0.505)]

    sweep(b, path, sec_r, lambda i, k: "chrome", flip=False)
    y1 = max(q[1] for q in path)
    plate(b, y1 + 0.085, 0.665, 1)
    b.rbox((-0.11, y1 - 0.01, 1.235), (0.11, y1 + 0.012, 1.295), 0.01, "trim", segs=2, texel=0.3)  # the tailgate's handle
    b.box((-0.50, y1 + 0.012, 0.755), (0.50, y1 + 0.068, 0.761), "trim", skip="D", texel=0.3)  # the step's tread
    b.box((-0.05, y1 - 0.10, 0.43), (0.05, y1 + 0.06, 0.505), "frame", texel=0.2)  # the hitch receiver
    b.tube([(-0.52, y1 - 0.55, 0.45), (-0.76, y1 - 0.36, 0.43), (-0.90, y1 - 0.26, 0.42)], 0.036, "chrome", 10, texel=0.3)  # the tail pipe


def after(b, spec, ctx):
    Y, sh = ctx["Y"], ctx["sh"]
    bumpers(b, sh)
    for side in (1, -1):
        # running boards under the doors, on three brackets
        x0, x1 = sorted((side * 0.88, side * 1.015))
        b.rbox((x0, Y(1.66), 0.305), (x1, Y(3.90), 0.35), 0.02, "trim", segs=2, texel=0.4)
        for x in (1.85, 2.78, 3.71):
            xa, xb = sorted((side * 0.80, side * 0.95))
            b.box((xa, Y(x) - 0.025, 0.32), (xb, Y(x) + 0.025, 0.44), "frame", texel=0.2)
        # the wheel houses standing in the box
        floor = RAIL - BED_DEPTH
        xa, xb = sorted((side * 0.64, side * (BED[2] + 0.005)))
        b.rbox((xa, Y(4.648 - 0.43), floor - 0.05), (xb, Y(4.648 + 0.43), floor + 0.20), 0.05, "under", segs=2, texel=0.3)
    # the high brake lamp over the cab's rear window
    b.box((-0.13, Y(CAB0) + 0.004, 1.862), (0.13, Y(CAB0) + 0.022, 1.888), "lamp_stop", skip="F", texel=0.4)


SPEC = dict(
    name="cgCarPickup", title="Pickup Truck", mass=2300,
    L=L, W=2.03, shell_L=SL,
    axles=(0.955, 4.648), wheel_r=0.407, wheel_w=0.275, arch_gap=0.065, track_inset=-0.005,
    lines=dict(
        zt=[(0, 1.21), (0.10, 1.255, 0.05), (0.9, 1.335), (1.66, 1.405, 0.04), (2.14, 1.915, 0.10), (3.0, 1.96, 0.4),
            (CAB0, 1.925, 0.02), (CAB, RAIL, 0.015), (SL, RAIL)],
        zr=[(0, 1.19), (0.10, 1.23, 0.05), (0.9, 1.305), (1.60, 1.36, 0.04), (2.14, 1.85, 0.10), (3.0, 1.885, 0.4),
            (CAB0, 1.855, 0.02), (CAB, RAIL, 0.015), (SL, RAIL)],
        wr=[(0, 0.83), (0.9, 0.85), (1.60, 0.87, 0.05), (2.14, 0.805, 0.12), (3.0, 0.80), (CAB0, 0.805, 0.02),
            (CAB, 0.955, 0.015), (SL, 0.955)],
        zs=[(0, 1.16), (0.10, 1.20, 0.05), (0.9, 1.27), (1.6, 1.325), (2.0, 1.335), (2.35, 1.38, 0.1), (CAB, 1.385), (SL, 1.385)],
        ws=[(0, 0.90), (0.9, 0.93), (1.6, 0.95), (2.4, 0.955), (CAB0, 0.955, 0.03), (CAB, 0.975, 0.03), (SL, 0.975)],
        zh=[(0, 1.02), (0.10, 1.06, 0.05), (0.9, 1.13), (1.6, 1.185), (2.0, 1.195), (2.35, 1.24, 0.1), (SL, 1.245)],
        wh=[(0, 0.955), (0.9, 0.98), (2.6, HW), (SL, HW - 0.003)],
        zw=[(0, 0.78), (SL, 0.80)],
        ww=[(0, 0.958), (0.9, 0.983), (2.6, HW), (SL, HW - 0.003)],
        zb=[(0, 0.40), (0.5, 0.42), (5.0, 0.44), (SL, 0.50)],
        wb=[(0, 0.925), (0.9, 0.95), (2.6, 0.955), (SL, 0.95)],
        zu=[(0, 0.40), (0.5, 0.42), (5.0, 0.44), (SL, 0.50)],
        wu=[(0, 0.66), (SL, 0.66)],
    ),
    radius=dict(H=0.015, S=0.02, W=0.9, B=0.06,
                R=[(0, 0.03), (1.6, 0.03), (2.1, 0.08), (CAB0, 0.08), (CAB, 0.02), (SL, 0.02)]),
    bulge=dict(BW=0.01, WH=0.004, SR=0.008),
    crown=[(0, 2.6), (1.6, 2.6), (2.2, 2.2), (3.8, 2.2), (CAB, 2.0), (SL, 2.0)],
    # ten points on B-W, not four: car takes the cabin's side wall up to ring point NR - 1 - at("W", 1),
    # which is only the belt (and not the top of the side glass) when B-W has ten
    fracs=dict(BW=tuple(k / 11 for k in range(1, 11)), WH=(0.125, 0.25, 0.375, 0.5, 0.625, 0.75, 0.875)),
    top_fracs=(0.045, 0.10, 0.17, 0.25, 0.33, 0.42, 0.51, 0.6, 0.7, 0.8, 0.9, 1.0),
    # the poles lie level with the lamps, so the grid there runs square to a lamp's edges
    front=dict(pole=1.0, half=0.40, top=(0.07, 3.2), side=(0.20, 3.0), bottom=(0.08, 2.6)),
    rear=dict(pole=1.05, half=0.55, top=(0.04, 3.0), side=(0.10, 3.0), bottom=(0.06, 2.6)),
    bow=[(0.3, 0.0), (1.2, 0.10), (1.66, 0.15), (2.14, 0.14), (2.9, 0.03), (3.4, 0.0), (SL, 0.0)],
    nose=dict(lean_up=NOSE, lean_z=(-2.0, -1.0), tuck=0.03, tuck_z=(0.50, 0.40), sweep=0.04, reach=0.8),
    tail=dict(lean_up=0.0, lean_z=(0.9, 1.1), tuck=0.03, tuck_z=(0.58, 0.50), sweep=0.0, reach=0.6),
    flare=0.012, pillar_black=True,
    cabin=(1.62, CAB), floor=0.62, seat_h=0.30, steer_up=-0.08, steer_tilt=58,
    glass=dict(windshield=(1.70, 2.10), backlight=(3.897, 3.94), side=[(1.80, 2.80), (2.92, 3.74)]),
    exact=[1.56, 1.60, 2.86, 3.84, 3.86, 3.87, 3.88, 3.897, 3.908, 3.918, 3.928, 3.95, 3.96, GAP - 0.012, GAP, GAP + 0.012, BED[0]],
    seats=[(0.42, 2.55, "bucket"), (-0.42, 2.55, "bucket"), (0.0, 3.45, "bench")],
    mirror=dict(x=1.88, up=0.06, size=(0.22, 0.11, 0.26), mat="trim"),
    handles=[2.62, 3.60], handle_drop=0.11, handle_mat="trim",
    wipers=[(0.70, 0.05), (-0.02, -0.68)],
    seal="rubber", wheel_style="steel", wheel_styles=["steel", "alloy", "truck"],
    livery=dict(kind="door", x=(1.68, 2.76), z=(0.72, 1.17)),
    panels=dict(doors=[1.56, 2.86, 3.84], hood=(0.10, 1.60), cowl=(1.60, 1.70)),
    after=after,
    features=[
        # the box, sunk into the flat top behind the cab
        dict(kind="recess", name="bed", view="top", sides=None, depth=BED_DEPTH, mat="under", push=(0, 0, -1), ring_min="R",
             outline=[(BED[0], -BED[2]), (BED[1], -BED[2]), (BED[1], BED[2]), (BED[0], BED[2])]),
        # the gap between cab and box
        dict(kind="recess", name="cabgap", view="side", depth=0.02, mat="gap",
             outline=[(GAP - 0.008, -1.0), (GAP + 0.008, -1.0), (GAP + 0.008, 3.0), (GAP - 0.008, 3.0)]),
        # nose: the grille between stacked lamps (wrapf's across is w plus the distance back from x = 0)
        dict(kind="recess", name="grille", view="front", sides=None, depth=0.05, mat="grille", push=(0, 1, 0), ring_min=0,
             outline=rrect(-GRILLE[0], 0.70, GRILLE[0], GRILLE[1], 0.05)),
        dict(kind="lamp", name="head", view="wrapf", depth=0.035, mat="lamp",
             outline=fillet([(0.63 + NOSE, 0.83), (1.03 + NOSE, 0.83), (1.09 + NOSE, 0.95), (1.09 + NOSE, 1.165), (0.63 + NOSE, 1.165)], 0.035),
             inner=[(0.77, 1.09, 0.042, "proj"), (0.77, 0.94, 0.042, "proj"), (0.91, 1.015, 0.028, "bulb_amber")]),
        # tail: the tailgate's shut line and latch, tall lamps on the corners
        dict(kind="panel", name="tailgate", view="rear", sides=None, reach=0.11, ring_min=0,
             outline=fillet([(-0.78, 0.70), (0.78, 0.70), (0.78, 1.60), (-0.78, 1.60)], 0.03)),
        dict(kind="lamp", name="tail", view="wrapr", depth=0.035, lens="lens_red", mat="lamp_red",
             outline=fillet([(0.86, 0.88), (1.08, 0.88), (1.08, 1.34), (0.86, 1.34)], 0.03), inner=[(0.92, 0.97, 0.032, "lamp_red")]),
        dict(kind="panel", name="fuel", view="side", sides=(1,), outline=rrect(4.21, 1.03, 4.39, 1.20, 0.025)),
    ],
)


def build():
    return car.build(SPEC)
