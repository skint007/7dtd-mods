"""A compact five-door hatchback, proportioned on a 2019-2022 Corolla hatchback (REFERENCE.md
section 1): a short nose with a high cowl, the windshield raked at about 24 degrees, the roof
peaking at the B pillar and running back to a spoiler over a fast tailgate glass, a belt that
kicks up into a thick rear pillar, big wheels in tight arches and a short tail. The styling is
made up."""
import numpy as np

from cgcars import car, parts

L = 4.37
HW = 0.895


def fillet(pts, r, n=3):
    """A closed outline with every corner rounded to about radius r, or one radius per corner, 0
    leaving it sharp (an outline's own `round` cuts corners in proportion to the sides, which
    turns a wide rectangle into a lozenge)."""
    pts = [np.array(p, float) for p in pts]
    rs = list(r) if isinstance(r, (list, tuple)) else [r] * len(pts)
    out = []
    for k, p in enumerate(pts):
        a, c = pts[k - 1], pts[(k + 1) % len(pts)]
        da, dc = a - p, c - p
        la, lc = np.linalg.norm(da), np.linalg.norm(dc)
        t = min(rs[k], 0.45 * la, 0.45 * lc)
        if t <= 0:
            out.append(tuple(p))
            continue
        p0, p1 = p + da / la * t, p + dc / lc * t
        for i in range(n + 1):
            u = i / n
            out.append(tuple((1 - u) ** 2 * p0 + 2 * u * (1 - u) * p + u * u * p1))
    return out


def extras(b, spec, ctx):
    """What the spec can't say: the roof spoiler, the aerial fin and the rear wiper."""
    sh = ctx["sh"]
    nr = sh.NR

    def pt(s, u):
        return sh.to_blender(sh.eval(np.array([s]), np.array([float(u)])))[0]

    def normal(s, u):
        n = np.cross(pt(s, u + 0.3) - pt(s, u - 0.3), pt(s + 0.02, u) - pt(s - 0.02, u))
        n = n / np.linalg.norm(n)
        return n if n[2] > 0 else -n

    # the spoiler: the roof's last stretch carried on over the top of the glass, thinning to the sides
    s0 = SPOILER[0]
    umax = nr - 1 - sh.at("RT", 0)
    us = np.linspace(-umax, umax, 25)
    top, tip, low, root = [], [], [], []
    for u in us:
        a = pt(s0, u)
        d = a - pt(s0 - 0.12, u)
        d = d / np.linalg.norm(d)
        d[2] += SPOILER[2]  # a little kick up
        f = 1 - (abs(u) / umax) ** 2.5
        n = normal(s0 - 0.03, u)
        t = a + d * (0.035 + (SPOILER[1] - 0.035) * f)
        top.append(a + n * 0.001)
        tip.append(t)
        low.append(t - n * 0.016 - d * 0.004)
        root.append(pt(s0 + 0.075, u) - normal(s0 + 0.09, u) * 0.004)
    sk = car.Skin(b, None)
    under = car.Skin(b, None)
    for k in range(len(us) - 1):
        sk.face([top[k], top[k + 1], tip[k + 1], tip[k]], "paint")
        mid = abs(k - (len(us) - 2) / 2) < 3  # the third brake light, set in the middle of the edge
        b.face([tuple(tip[k]), tuple(tip[k + 1]), tuple(low[k + 1]), tuple(low[k])], "lamp_stop" if mid else "paint")
        under.face([low[k], low[k + 1], root[k + 1], root[k]], "trim")
    for k, flip in ((0, True), (len(us) - 1, False)):
        tri = [tuple(top[k]), tuple(tip[k]), tuple(low[k]), tuple(root[k])]
        b.face(tri if flip else tri[::-1], "paint")  # each end cap faces out along its own side
    # the aerial: a fin on the roof ahead of the tailgate
    c = pt(FIN, 0)
    n = normal(FIN, 0)
    back = np.array([0.0, 1.0, 0.0])
    side = np.array([1.0, 0.0, 0.0])
    base = [c - back * 0.075, c - back * 0.02 + side * 0.026, c + back * 0.075 + side * 0.02, c + back * 0.075 - side * 0.02,
            c - back * 0.02 - side * 0.026]
    base = [p - n * 0.004 for p in base]
    ridge = [c + back * 0.02 + n * 0.035, c + back * 0.078 + n * 0.052]
    fin = car.Skin(b, None)
    for tri in ([base[0], ridge[0], base[1]], [base[1], ridge[0], ridge[1], base[2]], [base[2], ridge[1], base[3]],
                [base[3], ridge[1], ridge[0], base[4]], [base[4], ridge[0], base[0]]):
        fin.face(tri[::-1], "trim_gloss")  # wound to face out of the fin
    # the tail pipe, under the bumper on the passenger's side
    y1 = ctx["Y"](spec["L"])
    b.tube([(-0.47, y1 - 0.30, 0.25), (-0.47, y1 - 0.045, 0.255)], 0.028, "chrome", 10, texel=0.4)
    # the rear wiper, parked along the bottom of the glass
    s1 = spec["glass"]["backlight"][1] - 0.035
    parts.wiper(b, pt(s1, 0.6), pt(s1 - 0.01, 6.2), normal(s1, 0.6))


SPOILER = (3.665, 0.15, 0.06)  # the station it springs from, its length on the centre line, its kick
FIN = 3.40
SHAPE = dict(
    name="cgCarHatch", title="Hatchback", mass=1350,
    L=L, W=2 * HW,
    axles=(0.935, 3.575), wheel_r=0.319, wheel_w=0.215, arch_gap=0.04, track_inset=0.005,
    lines=dict(
        zt=[(0, 0.83), (0.14, 0.86), (0.55, 0.935), (1.0, 1.005), (1.38, 1.045, 0.05), (2.12, 1.40, 0.2), (2.75, 1.443, 0.35),
            (3.3, 1.42, 0.2), (3.68, 1.35, 0.03), (4.17, 1.035, 0.05), (4.30, 0.995), (L, 0.985)],
        zr=[(0, 0.815), (0.14, 0.845), (0.55, 0.905), (1.0, 0.96), (1.33, 0.99, 0.04), (2.12, 1.345, 0.2), (2.75, 1.388, 0.35),
            (3.3, 1.365, 0.2), (3.68, 1.30, 0.03), (4.17, 1.02, 0.05), (4.30, 0.985), (L, 0.975)],
        wr=[(0, 0.66), (0.8, 0.72), (1.33, 0.745, 0.05), (2.12, 0.60, 0.2), (2.75, 0.585), (3.3, 0.585), (3.68, 0.605, 0.1),
            (4.17, 0.67, 0.08), (L, 0.70)],
        zs=[(0, 0.79), (0.14, 0.82), (0.55, 0.875), (1.0, 0.925), (1.33, 0.95), (1.58, 0.955), (2.54, 0.98), (3.08, 1.02),
            (3.48, 1.07), (3.80, 1.085), (4.17, 1.0), (L, 0.96)],
        ws=[(0, 0.79), (0.9, 0.825), (2.6, 0.832), (3.4, 0.83), (4.0, 0.80), (L, 0.775)],
        zh=[(0, 0.725), (0.14, 0.755), (0.55, 0.81), (1.0, 0.86), (1.33, 0.885), (1.58, 0.89), (2.54, 0.915), (3.08, 0.95),
            (3.6, 0.975), (4.17, 0.95), (L, 0.90)],
        wh=[(0, 0.856), (0.9, 0.878), (2.6, 0.883), (3.6, 0.883), (L, 0.85)],
        zw=[(0, 0.56), (1.0, 0.62), (3.6, 0.68), (L, 0.68)],
        ww=[(0, 0.868), (0.9, 0.89), (2.6, 0.895), (3.6, 0.895), (L, 0.863)],
        zb=[(0, 0.23), (0.45, 0.19), (3.95, 0.20), (L, 0.28)],
        wb=[(0, 0.815), (0.9, 0.835), (2.6, 0.84), (3.6, 0.84), (L, 0.805)],
        zu=[(0, 0.23), (0.45, 0.19), (3.95, 0.20), (L, 0.28)],
        wu=[(0, 0.60), (L, 0.60)],
    ),
    # more columns across the underside: they are the nose and tail below the pole line, where the
    # intake and the valance are drawn
    fracs=dict(CU=tuple(k / 12 for k in range(1, 12))),
    radius=dict(H=[(0, 0.012), (3.6, 0.012), (4.0, 0.04), (L, 0.04)],
                S=[(0, 0.04), (1.2, 0.04), (1.5, 0.015), (3.3, 0.015), (3.7, 0.09), (L, 0.09)],
                R=[(0, 0.05), (3.6, 0.05), (4.1, 0.08), (L, 0.08)], W=0.9, B=0.05),
    bulge=dict(BW=0.035, WH=0.02),
    crown=[(0, 2.2), (1.4, 2.2), (2.2, 2.0), (L, 2.0)],
    front=dict(pole=0.69, half=0.64, top=(0.10, 2.4), side=(0.24, 2.6), bottom=(0.10, 4.0)),
    rear=dict(pole=0.60, half=0.66, top=(0.07, 2.6), side=(0.22, 2.6), bottom=(0.11, 4.0)),
    bow=[(0, 0.0), (0.3, 0.0), (1.0, 0.10), (1.38, 0.13), (2.12, 0.10), (2.75, 0.0), (3.4, -0.04), (3.68, -0.07), (4.17, -0.07),
         (4.32, 0.0), (L, 0.0)],
    nose=dict(lean_up=0.04, lean_z=(0.72, 0.87), tuck=0.05, tuck_z=(0.42, 0.22), sweep=0.07, reach=0.8),
    tail=dict(lean_up=0.11, lean_z=(0.80, 1.04), tuck=0.05, tuck_z=(0.46, 0.26), sweep=0.05, reach=0.6),
    flare=0.014, pillar_black=True,
    cabin=(1.30, 4.20), floor=0.30,
    glass=dict(windshield=(1.43, 2.07), backlight=(3.72, 4.13), side=[(1.46, 2.515), (2.605, 3.22)]),
    # the door seams and the tailgate's hinge line (1.43 and 1.30 are there already, as the windshield's
    # and the cabin's: a station listed twice makes a column of slivers)
    exact=[2.56, 3.33, 3.65],
    seats=[(0.37, 2.25, "bucket"), (-0.37, 2.25, "bucket"), (0.0, 3.15, "bench")],
    mirror=dict(x=1.58, up=0.02), handles=[2.36, 3.14], wipers=[(0.60, 0.02), (-0.05, -0.60)],
    seal="rubber", wheel_style="alloy", wheel_styles=["alloy", "steel", "multi"],
    livery=dict(kind="taxi", x=(1.47, 3.30), z=(0.34, 0.88)),
    panels=dict(doors=[1.43, 2.56, 3.33], hood=(0.07, 1.30), cowl=(1.30, 1.43), trunk=(3.65, L), bumper_f=0.40, bumper_r=3.88),
)


def _rows(spec):
    """Heights of the grid rows on the centre line below each pole, nose and tail."""
    sh = car.make_shell(spec)
    grid = car.make_grid(spec, sh)
    p = sh.eval(grid.S[:, 0], grid.U[:, 0])
    return p[p[:, 0] < 0.2, 2], p[p[:, 0] > spec["L"] - 0.2, 2]


ROWS = _rows(SHAPE)


def row(end, z):
    """The height of the grid row nearest z under the nose (0) or tail (1). An outline that
    crosses the centre line down there should do it on a row: the vertex on the centre line
    can't be moved onto it, and leaves a tooth as tall as the distance."""
    zs = ROWS[end]
    return float(zs[np.argmin(np.abs(zs - z))])


# The intake is drawn through grid vertices where it is close under the nose's pole line: the
# columns there stand 5 cm apart (fracs CU, wu = 0.60) and FR[k] is the height of row k below the
# pole. The first rows sit within microns of the pole along the car, where an outline can't pull
# a vertex up or down without it jumping (ears on the outline's corners).
FR = [float(z) for z in ROWS[0][:9]]
IN0 = row(0, 0.27)  # the intake's lower edge
VA0, VA1 = row(1, 0.30), row(1, 0.45)  # the valance's edges
SPEC = dict(
    SHAPE,
    features=[
        # the rear door's glass runs on into the pillar and ends on a slope (the same window, 5 / 6)
        dict(kind="glass", name="quarter", view="side", window=5, ring_min="SR", ring_max="SR",
             outline=[(3.12, 0.90), (3.57, 0.90), (3.57, 1.04), (3.22, 1.40), (3.12, 1.40)]),
        dict(kind="lamp", name="head", view="wrapf", depth=0.06, mat="trim_gloss",
             outline=fillet([(0.37, 0.745), (0.70, 0.735), (1.05, 0.785), (1.28, 0.85), (1.0, 0.86), (0.60, 0.815), (0.37, 0.80)], 0.02),
             inner=[(0.45, 0.772, 0.022, "proj"), (0.55, 0.772, 0.02, "proj"), (0.66, 0.782, 0.015, "bulb_amber")]),
        # the front bumper's seam runs from the lamp's tip down and back into the wheel arch
        dict(kind="panel", name="bumper_f", view="side", replace=["body"], ring_max="S",
             outline=[(0.38, 0.10), (0.66, 0.10), (0.66, 0.50), (0.41, 0.83), (0.38, 0.83)]),
        dict(kind="recess", name="grille", view="front", sides=None, depth=0.03, mat="grille", push=(0, 1, 0),
             outline=fillet([(-0.27, 0.75), (0.27, 0.75), (0.28, 0.795), (-0.28, 0.795)], 0.015), bars=1, bar_mat="chrome", bar_r=0.006),
        dict(kind="recess", name="intake", view="front", sides=None, ring_min=0, depth=0.05, mat="grille", push=(0, 1, 0),
             outline=fillet([(-0.36, IN0), (0.36, IN0), (0.50, FR[7]), (0.50, FR[2]), (0.45, FR[1]), (-0.45, FR[1]), (-0.50, FR[2]),
                             (-0.50, FR[7])], [0.04, 0.04, 0, 0, 0, 0, 0, 0]),
             bars=5, plate=0.45),
        dict(kind="recess", name="fog", view="wrapf", depth=0.03, mat="grille",
             outline=fillet([(0.70, 0.31), (0.82, 0.29), (0.93, 0.50), (0.83, 0.52)], 0.02), inner=[(0.70, 0.36, 0.024, "proj")]),
        dict(kind="trim", name="rocker", view="side", mat="trim", ring_min="B", ring_max="W",
             outline=fillet([(1.37, 0.15), (3.14, 0.15), (3.14, 0.29), (1.37, 0.29)], 0.02)),
        dict(kind="lamp", name="tail", view="wrapr", depth=0.035, lens="lens_red", mat="lamp_red",
             outline=fillet([(0.48, 0.88), (0.95, 0.865), (1.25, 0.90), (1.40, 0.935), (1.25, 0.955), (0.48, 0.965)], 0.02)),
        # the tailgate is the top between the rails right down the tail (panels.trunk); the bumper
        # takes its foot, so the gate's lower edge shows, rising a little toward the middle
        dict(kind="panel", name="bumper_r", view="rear", sides=None, replace=["body", "trunk"], reach=0.3, ring_min="B",
             outline=[(-1.0, 0.50), (1.0, 0.50), (1.0, 0.60), (0.86, 0.60), (0.67, 0.665), (-0.67, 0.665), (-0.86, 0.60), (-1.0, 0.60)]),
        dict(kind="recess", name="plate_r", view="rear", sides=None, depth=0.018, mat="paint", push=(0, -1, 0),
             outline=fillet([(-0.32, 0.725), (0.32, 0.725), (0.32, 0.90), (-0.32, 0.90)], 0.025), plate=0.81, plate_proud=False),
        dict(kind="trim", name="valance", view="rear", sides=None, mat="trim", reach=0.4, ring_min=0,
             outline=fillet([(-0.66, VA0), (0.66, VA0), (0.58, VA1), (-0.58, VA1)], 0.03)),
        dict(kind="panel", name="fuel", view="side", sides=(-1,), round=2,
             outline=[(3.78, 0.72), (3.93, 0.72), (3.93, 0.84), (3.78, 0.84)]),
    ],
    after=extras,
)


def build():
    return car.build(SPEC)
