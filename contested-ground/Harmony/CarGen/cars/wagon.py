"""A midsize estate, proportioned on a 2019-2022 V60 (REFERENCE.md section 3): a long dash-to-axle
nose, a long nearly flat roof that drops about 0.1 m to a spoiler, a tailgate raked at some 50
degrees with its glass, a tapering quarter window and tall lamps up the D pillars. The styling is
made up.

The tail is shaped by the top profile, not by the cap: zt / zr run down the rake from the roof's end
to the top of the upright part at z 0.98, and the rear cap only rolls that last edge over. Its side
depth is small (the corners come from `sweep`) so that sections stay flat far enough back for the
cabin and the tailgate glass."""
import numpy as np

from cgcars import car, parts
from cgcars.shell import rounded_rect

L = 4.761
HW = 0.925


def box(x0, z0, x1, z1, r=0.02):
    """A rectangle with its corners rounded by r, as an outline."""
    return [tuple(p) for p in rounded_rect(x0, z0, x1, z1, r, n=3)]


GRILLE = [(-0.30, 0.515), (0.30, 0.515), (0.43, 0.62), (0.42, 0.725), (-0.42, 0.725), (-0.43, 0.62)]


def extras(b, spec, ctx):
    """What the spec can't say: roof rails, the spoiler over the tailgate glass, the belt moulding, the rear
    wiper and the grille's surround."""
    sh, grid, P, N = ctx["sh"], ctx["grid"], ctx["P"], ctx["N"]
    c = sh.NR - 1
    sc = grid.S[:, c]
    # roof rails: a bar just inboard of each roof edge, its ends sunk into the roof
    k = c - sh.at("RT", 2)
    rows = [i for i in range(len(sc)) if 2.42 <= sc[i] <= 4.26]
    for j in (c - k, c + k):
        pts = []
        for n, i in enumerate(rows):
            lift = 0.022 * min(1.0, n / 2.0, (len(rows) - 1 - n) / 2.0) - 0.004
            pts.append(tuple(P[i, j] + N[i, j] * lift))
        b.tube(pts, 0.011, "chrome", 6, texel=0.3)
    # the spoiler: the roof carried on past the top of the glass, and its underside back to the glass
    ih = int(np.argmin(np.abs(sc - spec["panels"]["trunk"][0])))
    iu = int(np.argmin(np.abs(sc - (spec["glass"]["backlight"][0] + 0.06))))
    k = c - sh.at("R", 3)
    cols = list(range(c - k, c + k + 1))
    xmax = abs(P[ih, cols[0], 0])
    top, low = car.Skin(b, None), car.Skin(b, None)
    a, t, u = [], [], []
    for j in cols:
        p = P[ih, j]
        d = p - P[ih - 2, j]
        d = d / np.linalg.norm(d)
        reach = 0.105 * (1 - 0.75 * (abs(p[0]) / xmax) ** 3)
        a.append(p)
        t.append(p + d * reach + np.array([0.0, 0.0, -0.006]))
        u.append(P[iu, j] + N[iu, j] * 0.002)
    for n in range(len(cols) - 1):
        top.face([a[n], a[n + 1], t[n + 1], t[n]], "paint")
        low.face([t[n], t[n + 1], u[n + 1], u[n]], "trim")
    for n, pts in ((0, [a[0], t[0], u[0]]), (-1, [a[-1], u[-1], t[-1]])):
        b.face([tuple(p) for p in pts], "trim")
    # a bright moulding along the belt under the side windows
    k = c - sh.at("S", 1)
    rows = [i for i in range(len(sc)) if 1.60 <= grid.S[i, c + k] <= 4.27]
    for j in (c - k, c + k):
        b.tube([tuple(P[i, j] + N[i, j] * 0.002) for i in rows], 0.0065, "chrome", 5, texel=0.3)
    # the rear wiper, parked along the foot of the glass
    iw = int(np.argmin(np.abs(sc - (spec["glass"]["backlight"][1] - 0.03))))
    jw = c + int(np.argmin(np.abs(P[iw, c:, 0] - 0.40)))
    parts.wiper(b, P[iw + 1, c], P[iw, jw], N[iw, c])
    # a bright surround on the grille
    nose = P[grid.S[:, c] < 0.3].reshape(-1, 3)
    ring = []
    pts = np.array(GRILLE + GRILLE[:1])
    for p0, p1 in zip(pts[:-1], pts[1:]):
        for f in np.linspace(0, 1, max(2, int(np.linalg.norm(p1 - p0) / 0.04) + 1))[:-1]:
            w, z = p0 + (p1 - p0) * f
            q = nose[np.argmin((nose[:, 0] - w) ** 2 + (nose[:, 2] - z) ** 2)]
            ring.append((float(w), float(q[1]) - 0.002, float(z)))
    b.tube(ring, 0.008, "chrome", 6, closed=True, texel=0.3)


SPEC = dict(
    name="cgCarWagon", title="Station Wagon", mass=1650,
    L=L, W=2 * HW,
    axles=(0.848, 3.720), wheel_r=0.335, wheel_w=0.235, arch_gap=0.045,
    lines=dict(
        zt=[(0, 0.79), (0.30, 0.842), (0.9, 0.925), (1.59, 1.02, 0.05), (2.26, 1.35, 0.22), (2.85, 1.418, 0.35),
            (3.7, 1.392, 0.4), (4.40, 1.32, 0.05), (4.72, 0.985, 0.02), (L, 0.975)],
        zr=[(0, 0.78), (0.3, 0.836), (0.9, 0.91), (1.52, 0.965, 0.04), (2.26, 1.30, 0.22), (2.85, 1.365, 0.35),
            (3.7, 1.342, 0.4), (4.36, 1.275, 0.06), (4.72, 0.965, 0.02), (L, 0.955)],
        wr=[(0, 0.70), (0.9, 0.75), (1.52, 0.775, 0.05), (2.26, 0.625, 0.2), (2.85, 0.615), (3.7, 0.62),
            (4.36, 0.64, 0.1), (4.72, 0.74, 0.03), (L, 0.74)],
        zs=[(0, 0.755), (0.30, 0.806), (0.9, 0.88), (1.45, 0.935), (1.75, 0.945), (2.62, 0.98), (3.31, 1.02),
            (4.17, 1.085), (4.38, 1.085), (4.72, 0.945, 0.03), (L, 0.935)],
        ws=[(0, 0.82), (0.9, 0.855), (2.6, 0.86), (4.0, 0.85), (L, 0.82)],
        zh=[(0, 0.695), (0.30, 0.746), (0.9, 0.82), (1.45, 0.875), (1.75, 0.885), (2.62, 0.92), (3.31, 0.96),
            (4.17, 1.025), (4.38, 1.025), (4.72, 0.885, 0.03), (L, 0.875)],
        wh=[(0, 0.893), (0.9, 0.918), (2.6, 0.922), (4.0, 0.918), (L, 0.888)],
        zw=[(0, 0.52), (1.0, 0.54), (3.8, 0.60), (L, 0.64)],
        ww=[(0, 0.895), (0.9, 0.92), (2.6, 0.925), (4.0, 0.92), (L, 0.89)],
        zb=[(0, 0.24), (0.45, 0.19), (4.30, 0.21), (L, 0.30)],
        wb=[(0, 0.84), (0.9, 0.865), (2.6, 0.87), (4.0, 0.865), (L, 0.83)],
        zu=[(0, 0.24), (0.45, 0.19), (4.30, 0.21), (L, 0.30)],
        wu=[(0, 0.60), (L, 0.60)],
    ),
    radius=dict(H=0.012, S=0.015, W=0.9, B=0.05),
    bulge=dict(BW=0.035, WH=0.0),
    crown=[(0, 2.2), (1.5, 2.2), (2.4, 2.0), (L, 2.0)],
    front=dict(pole=0.50, half=0.70, top=(0.07, 3.0), side=(0.34, 2.3), bottom=(0.10, 4.0)),
    rear=dict(pole=0.73, half=0.62, top=(0.04, 3.0), side=(0.12, 2.4), bottom=(0.10, 4.0)),
    bow=[(0, 0.0), (0.3, 0.0), (1.2, 0.10), (1.59, 0.13), (2.26, 0.10), (2.85, 0.0), (4.0, 0.0), (4.40, -0.05), (4.60, -0.04),
         (4.72, -0.015), (L, 0.0)],
    nose=dict(lean_up=0.03, lean_z=(0.60, 0.78), tuck=0.04, tuck_z=(0.32, 0.20), sweep=0.13, reach=0.8),
    tail=dict(lean_up=0.04, lean_z=(0.62, 0.82), tuck=0.06, tuck_z=(0.52, 0.30), sweep=0.09, reach=0.7),
    flare=0.014, pillar_black=True,
    cabin=(1.50, 4.66), floor=0.30,  # the back wall behind the foot of the tailgate glass
    glass=dict(windshield=(1.64, 2.21), backlight=(4.43, 4.65), side=[(1.72, 2.575), (2.665, 3.52), (3.61, 3.92)]),
    exact=[1.48, 2.62, 3.57, 1.55, 4.40],
    fine=[(4.15, 4.36)],
    seats=[(0.38, 2.38, "bucket"), (-0.38, 2.38, "bucket"), (0.0, 3.33, "bench")],
    mirror=dict(x=1.70, up=0.02), handles=[2.40, 3.36], handle_drop=0.12, handle_mat="paint",
    wipers=[(0.62, 0.02), (-0.05, -0.62)],
    seal="rubber", wheel_style="multi", wheel_styles=["multi", "alloy", "steel"],
    # the tailgate stops one ring short of the tail's pole line: there is no seam along the pole line itself
    panels=dict(doors=[1.48, 2.62, 3.57], hood=(0.06, 1.55), cowl=(1.55, 1.64), trunk=(4.40, L - 3e-5), bumper_f=0.555,
                bumper_r=4.06),
    features=[
        dict(kind="glass", name="quarter", view="side", window=20, round=1, ring_min="SR", ring_max="SR",
             outline=[(3.86, 0.95), (4.22, 0.95), (4.29, 1.10), (4.28, 1.15), (4.20, 1.21), (3.98, 1.31), (3.92, 1.45),
                      (3.86, 1.45)]),
        dict(kind="lamp", name="head", view="wrapf", round=1, depth=0.06, mat="trim_gloss",
             outline=[(0.50, 0.705), (0.60, 0.672), (0.76, 0.668), (1.02, 0.688), (1.20, 0.722), (1.23, 0.748), (1.02, 0.758),
                      (0.76, 0.75), (0.60, 0.744)],
             inner=[(0.62, 0.708, 0.024, "proj"), (0.73, 0.71, 0.022, "proj"), (0.84, 0.72, 0.016, "bulb_amber")]),
        dict(kind="recess", name="grille", view="front", sides=None, depth=0.035, mat="grille", push=(0, 1, 0),
             outline=GRILLE, bars=5, bar_mat="trim_gloss", bar_r=0.006),
        # the intake and the valance are drawn as two halves: an outline that crosses the centre line
        # under the pole leaves a notch there
        dict(kind="recess", name="intake", view="front", depth=0.05, mat="grille", push=(0, 1, 0),
             outline=box(0.10, 0.235, 0.54, 0.425, 0.03), bars=4, plate=0.33),
        dict(kind="recess", name="fog", view="wrapf", round=1, depth=0.03, mat="grille",
             outline=box(0.72, 0.30, 1.04, 0.395, 0.02), inner=[(0.79, 0.35, 0.024, "proj")]),
        dict(kind="lamp", name="tail", view="wrapr", round=1, depth=0.035, lens="lens_red", mat="lamp_red",
             outline=[(0.80, 0.79), (1.00, 0.79), (1.05, 0.84), (1.05, 0.95), (1.07, 1.03), (1.10, 1.12), (1.10, 1.20),
                      (1.06, 1.22), (1.03, 1.17), (0.98, 1.09), (0.93, 1.02), (0.86, 0.95), (0.77, 0.84)]),
        dict(kind="trim", name="reflector", view="wrapr", mat="lens_red",
             outline=box(0.68, 0.50, 0.92, 0.55, 0.01)),
        dict(kind="recess", name="plate_r", view="rear", sides=None, depth=0.016, mat="paint", push=(0, -1, 0),
             outline=box(-0.31, 0.785, 0.31, 0.955, 0.02), plate=0.87, plate_proud=False),
        dict(kind="trim", name="valance", view="rear", round=1, mat="trim", reach=0.4,
             outline=[(0.10, 0.20), (0.68, 0.20), (0.68, 0.36), (0.61, 0.44), (0.10, 0.44)]),
        dict(kind="recess", name="exhaust", view="rear", depth=0.05, mat="gap", wall="chrome", push=(0, -1, 0),
             outline=box(0.36, 0.285, 0.54, 0.35, 0.02)),
        # the body side has grid lines only every 8 cm here (z 0.75, 0.83, 0.91) and every 2.8 cm along: the
        # door's edges sit just inside one of each, so that line is the one that moves onto the outline
        dict(kind="panel", name="fuel", view="side", sides=(-1,), outline=box(3.778, 0.765, 3.998, 0.93, 0.03)),
    ],
    after=extras,
)


def build():
    return car.build(SPEC)
