"""A full-size high-roof cargo van, proportioned on a Transit 148 high roof (REFERENCE.md
section 5): a short sloping hood into a big windshield raked at about 43 degrees, a roof cap that
swoops up to a long flat roof, slab sides with a sliding door on the passenger's side, two tall
rear doors between lamps that run up the corners, small steel wheels. The styling is made up."""
import math

import numpy as np

from cgcars import car, parts
from cgcars.shell import Line, rounded_rect

L = 5.982
HW = 1.0325
AX = (1.024, 4.773)
R_TYRE = 0.356
ARCH = 0.045
PILLAR = ((1.04, 1.385), (1.78, 2.13))  # the A pillar in side view: its foot and its top

LINES = dict(
    zt=[(0, 1.215), (0.30, 1.265), (1.04, 1.41, 0.04), (1.78, 2.17, 0.12), (2.18, 2.555, 0.20), (2.72, 2.784, 0.35),
        (5.5, 2.784), (L, 2.775)],
    zr=[(0, 1.165), (0.30, 1.225), (1.04, 1.385, 0.04), (1.78, 2.13, 0.12), (2.18, 2.45, 0.20), (2.72, 2.62, 0.35),
        (5.5, 2.62), (L, 2.61)],
    wr=[(0, 0.80), (0.5, 0.86), (1.04, 0.925, 0.15), (1.78, 0.895), (2.72, 0.895), (L, 0.89)],
    zs=[(0, 1.02), (0.30, 1.10), (0.9, 1.15), (1.15, 1.16), (2.10, 1.325), (2.45, 1.36), (L, 1.36)],
    ws=[(0, 0.90), (0.5, 0.96), (1.1, 1.0), (2.0, 1.012), (5.2, 1.012), (L, 1.0)],
    zh=[(0, 0.94), (0.30, 1.02), (0.9, 1.07), (1.15, 1.08), (2.10, 1.245), (2.45, 1.28), (L, 1.28)],
    wh=[(0, 0.925), (0.5, 0.985), (1.1, 1.022), (2.0, 1.029), (5.2, 1.029), (L, 1.017)],
    zw=[(0, 0.72), (1.0, 0.78), (L, 0.80)],
    ww=[(0, 0.93), (0.5, 0.99), (1.1, 1.027), (2.0, HW), (5.2, HW), (L, 1.02)],
    zb=[(0, 0.34), (0.5, 0.27), (4.4, 0.27), (5.3, 0.36), (L, 0.40)],
    wb=[(0, 0.89), (0.5, 0.955), (1.1, 0.995), (2.0, 1.0), (5.2, 1.0), (L, 0.99)],
    zu=[(0, 0.34), (0.5, 0.27), (4.4, 0.27), (5.3, 0.36), (L, 0.40)],
    wu=[(0, 0.70), (L, 0.70)],
)


def pillar_x(z, back=0.0):
    """x of the A pillar's line at height z, moved back by `back`."""
    (x0, z0), (x1, z1) = PILLAR
    return x0 + (z - z0) * (x1 - x0) / (z1 - z0) + back


def arc(cx, cz, r, a0, a1, n=8):
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * k / n)), cz + r * math.sin(math.radians(a0 + (a1 - a0) * k / n)))
            for k in range(n + 1)]


def fillet(pts, r):
    """A closed outline with each corner rounded: r one radius, or one per corner (0 keeps it sharp).
    A rounded corner turns by less than 30 degrees at each of its points: the grid pins a vertex to
    every sharper turn of an outline, and two pinned a centimetre apart fold the face between them."""
    pts = [np.array(p, float) for p in pts]
    rs = list(r) if isinstance(r, (list, tuple)) else [r] * len(pts)
    out = []
    for k, p in enumerate(pts):
        a, c = pts[k - 1] - p, pts[(k + 1) % len(pts)] - p
        la, lc = float(np.linalg.norm(a)), float(np.linalg.norm(c))
        t = min(rs[k], 0.45 * la, 0.45 * lc)
        if t <= 1e-6:
            out.append(tuple(p))
            continue
        turn = 180 - math.degrees(math.acos(max(-1.0, min(1.0, float(a.dot(c)) / (la * lc)))))
        n = max(3, int(math.ceil(turn / 22)))
        a, c = p + a / la * t, p + c / lc * t
        out += [tuple((1 - u) ** 2 * a + 2 * u * (1 - u) * p + u * u * c) for u in np.linspace(0, 1, n + 1)]
    return out


_SIDE = {k: Line(LINES[k]) for k in ("wb", "ww", "zb", "zw")}


def side_w(x, z):
    """About how far out the body side is at (x, z), from the sill up to the waist."""
    wb, ww, zb, zw = (float(_SIDE[k](x)) for k in ("wb", "ww", "zb", "zw"))
    t = min(max((z - zb) / (zw - zb), 0.0), 1.0)
    return wb + (ww - wb) * t + 0.04 * t * (1 - t)  # (the last is the bulge of that stretch)


def both(half):
    """A half outline that starts and ends on the centre line, mirrored into a whole one."""
    return half + [(-a, z) for a, z in reversed(half[1:-1])]


MOULD = 0.49  # the black wheel arch mouldings' outer radius
BUMP_F, BUMP_R = 0.74, 0.69  # the tops of the bumpers
SILL_R = 0.73  # the rear doors' lower edge
CLAD_BOT, CLAD_TOP = 0.36, 0.58  # and the strip under the doors
# the unpainted lower body, one piece per end: the bumper and the moulding round the arch behind
# (ahead of) it, drawn on the unrolled nose (tail) so it runs round the corner in one
a0 = 180 - math.degrees(math.asin((BUMP_F - R_TYRE) / MOULD))
CLAD_F = both([(0.0, BUMP_F)] + [(side_w(x, z) + x, z) for x, z in arc(AX[0], R_TYRE, MOULD, a0, -25, 18)] + [(0.0, 0.149)])
a1 = math.degrees(math.asin((BUMP_R - R_TYRE) / MOULD))
CLAD_R = both([(0.0, BUMP_R)] + [(side_w(x, z) + L - x, z) for x, z in arc(AX[1], R_TYRE, MOULD, a1, 205, 18)] + [(0.0, 0.149)])
# and the strip under the doors between them, its ends following the mouldings
a2 = [math.degrees(math.asin((z - R_TYRE) / (MOULD + 0.07))) for z in (CLAD_BOT, CLAD_TOP)]
CLAD_S = arc(AX[0], R_TYRE, MOULD + 0.07, a2[0], a2[1], 4) + arc(AX[1], R_TYRE, MOULD + 0.07, 180 - a2[1], 180 - a2[0], 4)


def end_at(ctx, w, z, front=False):
    """The point of the tail's (or nose's) face nearest (w, z), Blender space."""
    P = ctx["P"]
    off = (P[..., 1] > P[..., 1].min() + 0.3) if front else (P[..., 1] < P[..., 1].max() - 0.3)
    d = np.abs(P[..., 0] - w) + np.abs(P[..., 2] - z) + off * 9.0
    return P[np.unravel_index(int(np.argmin(d)), d.shape)]


def side_at(ctx, x, z, side):
    """The point of the body side at exactly (x, z) between the sill and the shoulder, Blender space."""
    sh = ctx["sh"]
    r = np.linspace(sh.at("B", 0), sh.at("H", 0), 60)
    p = sh.eval(np.full(60, float(x)), side * (sh.NR - 1 - r))
    return np.array([side * float(np.interp(z, p[:, 2], np.abs(p[:, 1]))), x - L / 2, z])


def plate(b, cx, y, z, fwd):
    """A licence plate in its frame, facing forward (fwd -1) or back (1), its face at y."""
    x0, x1 = (cx + 0.155, cx - 0.155) if fwd > 0 else (cx - 0.155, cx + 0.155)
    b.quad((x0, y, z - 0.078), (x1, y, z - 0.078), (x1, y, z + 0.078), (x0, y, z + 0.078), "plate", art=True, texel=1.6)
    b.box((cx - 0.17, min(y - fwd * 0.001, y - fwd * 0.02), z - 0.09), (cx + 0.17, max(y - fwd * 0.001, y - fwd * 0.02), z + 0.09), "trim",
          skip="F" if fwd < 0 else "B", texel=0.4)


def after(b, spec, ctx):
    on_side = ctx["on_side"]
    # the sliding door: its handle, and the track it runs back along
    p, n = on_side(2.50, 1.17, -1)
    parts.handle(b, p, n, -1, mat="trim")
    track = []
    for x in np.linspace(3.80, 5.12, 12):
        p, n = on_side(float(x), 1.22, -1)
        track.append(tuple(p - n * 0.004))
    b.tube(track, 0.013, "gap", 6, texel=0.2)
    # the rear doors: hinges on the pillars, a handle by the seam, the plate on the left door
    for side in (1, -1):
        for z in (0.93, 1.80, 2.36):
            p = end_at(ctx, side * 0.835, z)
            b.tube([(p[0], p[1] + 0.012, z - 0.055), (p[0], p[1] + 0.012, z + 0.055)], 0.015, "trim", 6, texel=0.2)
    p = end_at(ctx, -0.12, 1.16)
    b.rbox((-0.19, p[1] - 0.005, 1.10), (-0.05, p[1] + 0.028, 1.19), 0.012, "trim", segs=2, texel=0.3)
    plate(b, 0.40, float(end_at(ctx, 0.40, 0.98)[1]) + 0.018, 0.98, 1)
    p = end_at(ctx, 0.0, 2.575)
    b.rbox((-0.15, p[1] - 0.006, 2.558), (0.15, p[1] + 0.012, 2.592), 0.008, "lens_red", segs=2, texel=0.4)  # the high stop lamp
    # the shut lines the two doors share: under them along the tail's pole line, and between them
    # down the middle column of the grid
    P, N = ctx["P"], ctx["N"]
    mid = P.shape[1] // 2
    rows = [i for i in range(P.shape[0]) if P[i, mid, 1] > 0 and SILL_R + 0.004 < P[i, mid, 2] < 2.498]
    rows.sort(key=lambda i: P[i, mid, 2])
    pts = [np.array([0.0, float(np.interp(z, P[rows, mid, 2], P[rows, mid, 1])), z]) for z in (SILL_R + 0.001, 2.499)]
    pts = [pts[0]] + [P[i, mid] for i in rows] + [pts[1]]
    for q0, q1 in zip(pts[:-1], pts[1:]):
        b.quad((0.004, q0[1] + 0.0015, q0[2]), (-0.004, q0[1] + 0.0015, q0[2]), (-0.004, q1[1] + 0.0015, q1[2]),
               (0.004, q1[1] + 0.0015, q1[2]), "gap", texel=0.08)
    xs = np.linspace(-0.80, 0.80, 9)
    ys = [float(end_at(ctx, x, SILL_R)[1]) + 0.0015 for x in xs]
    for (x0, y0), (x1, y1) in zip(zip(xs[:-1], ys[:-1]), zip(xs[1:], ys[1:])):
        b.quad((x1, y1, SILL_R - 0.004), (x0, y0, SILL_R - 0.004), (x0, y0, SILL_R + 0.004), (x1, y1, SILL_R + 0.004), "gap", texel=0.08)
    plate(b, 0.0, float(end_at(ctx, 0.0, 0.64, front=True)[1]) - 0.018, 0.64, -1)
    # the cladding's three pieces can't touch as drawn shapes: cover the strips of paint between them
    # (and well onto the strip under the doors, whose pinned corners cut its ends short)
    for ax, sgn in ((AX[0], 1), (AX[1], -1)):
        for side in (1, -1):
            rows = []
            for z in np.linspace(CLAD_BOT - 0.001, CLAD_TOP + 0.001, 6):
                xs = [ax + sgn * math.sqrt(r * r - (z - R_TYRE) ** 2) for r in np.linspace(MOULD - 0.04, MOULD + 0.16, 5)]
                rows.append([side_at(ctx, x, z, side) + (side * 0.002, 0, 0) for x in xs])
            skin = car.Skin(b, None)
            for lo, hi in zip(rows[:-1], rows[1:]):
                for k in range(4):
                    pts = [lo[k], lo[k + 1], hi[k + 1], hi[k]]
                    skin.face([tuple(q) for q in (pts if sgn * side > 0 else pts[::-1])], "trim", texel=0.4)


SPEC = dict(
    name="cgCarVan", title="Cargo Van", mass=2500,
    L=L, W=2 * HW,
    axles=AX, wheel_r=R_TYRE, wheel_w=0.235, arch_gap=ARCH, track_inset=0.045,
    lines=LINES,
    radius=dict(H=0.03, S=0.03, W=0.9, B=0.05, R=[(0, 0.07), (0.9, 0.05), (1.1, 0.035), (1.8, 0.035), (2.72, 0.12), (L, 0.12)]),
    bulge=dict(BW=0.02, WH=0.0, SR=0.008),
    fracs=dict(SR=(0.035, 0.08, 0.16, 0.24, 0.32, 0.40, 0.48, 0.56, 0.64, 0.72, 0.80, 0.88, 0.95)),
    crown=[(0, 2.4), (1.0, 2.4), (1.8, 2.4), (2.72, 4.5), (L, 4.5)],
    front=dict(pole=BUMP_F, half=0.74, top=(0.08, 3.0), side=(0.36, 2.6), bottom=(0.12, 3.5)),
    rear=dict(pole=SILL_R, half=0.90, top=(0.14, 3.2), side=(0.13, 3.0), bottom=(0.12, 3.5)),
    bow=[(0, 0.0), (0.2, 0.0), (0.7, 0.14), (1.04, 0.20), (1.78, 0.13), (2.6, 0.0), (L, 0.0)],
    nose=dict(lean_up=0.05, lean_z=(0.80, 1.25), tuck=0.06, tuck_z=(0.60, 0.34), sweep=0.06, reach=0.9),
    tail=dict(lean_up=0.06, lean_z=(1.3, 2.6), tuck=0.03, tuck_z=(0.70, 0.40), sweep=0.02, reach=0.6),
    flare=0.010,
    cabin=(1.06, L), floor=0.76, seat_h=0.30,
    glass=dict(windshield=(1.10, 1.72)),
    step=0.08,
    exact=[1.10, 2.30, 2.37, 3.72],
    seats=[(0.45, 2.02, "bucket"), (-0.45, 2.02, "bucket")],
    steer_tilt=50, steer_reach=0.60, steer_up=0.08,
    mirror=dict(x=1.24, up=0.16, size=(0.17, 0.11, 0.32), mat="trim"),
    handles=[2.17], handle_drop=0.17, handle_mat="trim",
    wipers=[(0.70, 0.08), (0.02, -0.60)],
    seal="rubber", wheel_style="steel", wheel_styles=["steel", "truck"], wear=1.3, rust=0.6,
    exhaust=[-0.62],
    # behind the sliding door and above its track, where the side is one plain panel on both sides
    livery=dict(kind="van", x=(3.86, 5.40), z=(1.46, 2.26)),
    panels=dict(hood=(0.10, 1.02), cowl=(1.02, 1.10)),
    after=after,
    features=[
        # the front door, cut round the wheel arch, and its window: steeper at the front than the
        # A pillar, so a sail of door frame is left for the mirror
        dict(kind="panel", name="door_f", view="side",
             outline=fillet([(2.30, 0.66), (2.30, 2.08), (pillar_x(2.08, 0.05), 2.08), (pillar_x(1.40, 0.05), 1.40), (1.10, 1.32)]
                            + arc(AX[0], R_TYRE, MOULD + 0.07, 82, 33, 6), [0.05, 0.07, 0.06, 0.05, 0.0] + [0.0] * 6 + [0.04])),
        dict(kind="glass", name="glass_f", view="side", window=20,
             outline=fillet([(1.23, 1.215), (2.225, 1.38), (2.225, 2.01), (1.80, 2.01)], [0.025, 0.05, 0.06, 0.05])),
        dict(kind="panel", name="door_s", view="side", sides=(-1,), outline=rounded_rect(2.37, 0.66, 3.72, 2.08, 0.06, 3)),
        dict(kind="panel", name="fuel", view="side", sides=(1,), outline=[(2.44, 0.95), (2.61, 0.95), (2.61, 1.12), (2.44, 1.12)]),
        dict(kind="trim", name="clad_s", view="side", mat="trim", outline=CLAD_S),
        # the nose
        dict(kind="trim", name="clad_f", view="wrapf", sides=None, mat="trim", reach=2.7, outline=CLAD_F),
        dict(kind="lamp", name="head", view="wrapf", depth=0.07, mat="trim_gloss",
             outline=fillet([(0.67, 0.955), (1.27, 0.95), (1.40, 1.12), (1.34, 1.15), (1.04, 1.145), (0.74, 1.10)],
                            [0.03, 0.05, 0.03, 0.03, 0.08, 0.03]), push=(0, 1, 0),
             inner=[(0.69, 1.03, 0.042, "proj"), (0.80, 1.04, 0.034, "proj"), (0.90, 1.09, 0.02, "bulb_amber")]),
        dict(kind="recess", name="grille", view="front", sides=None, depth=0.04, mat="grille", push=(0, 1, 0),
             outline=fillet([(-0.43, 0.85), (0.43, 0.85), (0.52, 1.11), (-0.52, 1.11)], 0.04), bars=4, bar_mat="trim_gloss",
             bar_r=0.009),
        dict(kind="recess", name="intake", view="front", sides=None, depth=0.04, mat="grille", push=(0, 1, 0),
             outline=fillet([(-0.56, 0.40), (0.56, 0.40), (0.52, 0.54), (-0.52, 0.54)], 0.03), bars=2),
        dict(kind="recess", name="fog", view="wrapf", depth=0.03, mat="grille", outline=rounded_rect(0.84, 0.42, 1.03, 0.56, 0.04, 3),
             inner=[(0.86, 0.49, 0.036, "proj")]),
        # the tail: two doors with a window each, lamps up the corners, the bumper
        # the doors come down onto the tail's pole line, the row of the grid every ring closes on.
        # They are one panel: two panels can't share an edge (the second can't take the vertices
        # the first has placed, and loses a triangle at each shared corner), so `after` draws the
        # seam between them
        dict(kind="panel", name="door_r", view="rear", sides=None, reach=0.5,
             outline=fillet([(-0.80, SILL_R + 0.0005), (0.80, SILL_R + 0.0005), (0.80, 2.50), (-0.80, 2.50)], [0.0, 0.0, 0.08, 0.08])),
        dict(kind="glass", name="glass_r", view="rear", window=22, reach=0.5, outline=rounded_rect(0.14, 1.60, 0.66, 2.14, 0.025, 2)),
        dict(kind="lamp", name="tail", view="wrapr", depth=0.035, lens="lens_red", mat="lamp_red", reach=0.6,
             outline=fillet([(0.88, 1.04), (1.12, 1.04), (1.12, 1.72), (0.88, 1.72)], 0.035),
             inner=[(0.93, 1.16, 0.04, "bulb_amber")]),
        dict(kind="trim", name="clad_r", view="wrapr", sides=None, mat="trim", reach=2.9, outline=CLAD_R),
    ],
)


def build():
    return car.build(SPEC)
