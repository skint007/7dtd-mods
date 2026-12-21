"""A general service tank car (a 30,000 US gal DOT-111 style car): a welded steel tank with dished
heads and visible girth seams, carried on stub sills at each end (no centre sill through the
middle; the tank is the car's backbone), body bolsters cradling the tank over the trucks, half
head shields over the lower heads, the protective housing over the top fittings in the middle
with a railed platform round it and a ladder up each side to it, the bottom outlet valve under
the middle in its skid, end platforms over the stub sills with side hand rails and sill steps,
the hand brake on the B end, E couplers, the air brake gear and train line hung under the tank,
placard holders on the sides and heads, reflective strips along the sides.

Real proportions (a 30,000 gal general service car): 18.0 m over the strikers, a 3.0 m tank
(119 in inside) whose straight shell is 15.0 m with 0.65 m deep heads, its bottom 1.16 m and its
top 4.16 m above the rail, the fittings housing to 4.62 m, the top platform at 4.22 m, truck
centres 13.5 m apart (44 ft 4 in) on freight trucks.
"""
import math

from trains import kit
from trains.kit import TrainBuilder, wall

L = 18.0            # over the strikers (the end sills' faces)
R = 1.5             # the tank's outside radius
AXIS = 2.66         # the tank's axis above the rail (bottom 1.16, top 4.16)
SHELL = 7.5         # the straight shell runs y -SHELL..SHELL
HEAD = 0.65         # depth of each dished head (tips at +-8.15)
TRUCKS = 6.75       # truck centres at +-this
SEGS = 40           # round the tank
SEAMS = (-5.0, -2.5, 0.0, 2.5, 5.0)  # girth seams between the shell rings

SILL_Z = (0.62, 1.2)  # stub sill bottom and top (its top welded to the tank's bottom)
SILL_W = 0.28         # half the stub sill's width
SILL_IN = 5.95        # the stub sill runs from the end sill in to here
PLAT_Z = 1.22         # end platform's top
PLAT_X = 1.45         # end platform's half width
PLAT_Y0 = 7.85        # end platform from here out to the end sill
TOP_Z = 4.22          # the top platform's floor
TOP_X = 1.05          # its half width
TOP_Y = 1.0           # its half length
HOUSING_R = 0.48
RAIL_H = 0.95         # top platform railing above its floor
LADDER_X = 1.62       # the side ladders' straight part
LADDER_BEND = 3.35    # where they bend in toward the platform
LADDER_W = 0.23       # half the ladder's width

VIEWS = ((-32, 9, 60), (148, 10, 60))
LOOK = ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50))


# ---- helpers ---------------------------------------------------------------------------------

def oface(b, pts, hint, mat):
    """A face wound so its front faces along `hint` (a direction in the current frame)."""
    pts = list(pts)
    n = [0.0, 0.0, 0.0]
    for i in range(len(pts)):
        x0, y0, z0 = pts[i]
        x1, y1, z1 = pts[(i + 1) % len(pts)]
        n[0] += (y0 - y1) * (z0 + z1)
        n[1] += (z0 - z1) * (x0 + x1)
        n[2] += (x0 - x1) * (y0 + y1)
    if sum(a * c for a, c in zip(n, hint)) < 0:
        pts.reverse()
    b.face(pts, mat)


def tank_z(x, lower=True):
    """The tank's surface height above the rail at x across the car (bottom or top)."""
    d = math.sqrt(max(0.0, R * R - x * x))
    return AXIS - d if lower else AXIS + d


def head_y(r):
    """How far out along y the head's surface is at radius r from the axis."""
    s = min(1.0, r / R)
    return SHELL + HEAD * math.sqrt(1 - s * s)


def tank_point(side, a, y, d=0.0):
    """A point on the shell (plus d out of it) at angle a (degrees up from the horizontal, on the
    side `side` = +1 / -1)."""
    r = R + d
    return (side * r * math.cos(math.radians(a)), y, AXIS + r * math.sin(math.radians(a)))


def tank_patch(b, side, y0, y1, a0, a1, d, mat, n=3):
    """A thin curved plate lying on the shell: from y0 to y1, from angle a0 to a1, standing d
    proud of it, its edges closed down into the shell."""
    angs = [a0 + (a1 - a0) * k / n for k in range(n + 1)]
    for k in range(n):
        p = [tank_point(side, angs[k], y0, d), tank_point(side, angs[k], y1, d),
             tank_point(side, angs[k + 1], y1, d), tank_point(side, angs[k + 1], y0, d)]
        am = math.radians((angs[k] + angs[k + 1]) / 2)
        oface(b, p, (side * math.cos(am), 0, math.sin(am)), mat)
        for y, hy in ((y0, -1), (y1, 1)):
            q = [tank_point(side, angs[k], y, -0.004), tank_point(side, angs[k + 1], y, -0.004),
                 tank_point(side, angs[k + 1], y, d), tank_point(side, angs[k], y, d)]
            oface(b, q, (0, hy, 0), mat)
    for a, s in ((a0, -1), (a1, 1)):
        t = math.radians(a)
        q = [tank_point(side, a, y0, -0.004), tank_point(side, a, y1, -0.004), tank_point(side, a, y1, d),
             tank_point(side, a, y0, d)]
        oface(b, q, (-side * math.sin(t) * s, 0, math.cos(t) * s), mat)


def bar(b, pts, r=0.02, mat="grab", segs=6):
    kit.bar(b, pts, r, mat, segs=segs)


# ---- the tank --------------------------------------------------------------------------------

def tank(b):
    """The shell and both heads in one lathe about the car's axis, the girth seams raised on it."""
    ts = [0, 14, 27, 39, 50, 60, 69, 77, 84, 90]
    prof = [(R * math.sin(math.radians(t)), -(SHELL + HEAD * math.cos(math.radians(t)))) for t in ts]
    seams = [-SHELL + 0.04] + list(SEAMS) + [SHELL - 0.04]
    for y in seams:
        prof += [(R, y - 0.026), (R + 0.009, y - 0.018), (R + 0.009, y + 0.018), (R, y + 0.026)]
    prof += [(R * math.sin(math.radians(t)), SHELL + HEAD * math.cos(math.radians(t))) for t in reversed(ts)]
    with b.at((0, 0, AXIS), rot=(-90, 0, 0)):
        b.lathe(prof, "paint", segs=SEGS, hard=30)


def head_shield(b, e):
    """A half head shield: a dished plate over the lower half of a head, standing off it, wrapping
    back over the shell's end; closed along its top edge."""
    t_out, t = 0.05, 0.014
    ts = [90, 82, 72, 60, 46, 30, 15, 0]
    y_back = SHELL - 0.32

    def ell(rr, hh):
        return [(rr * math.sin(math.radians(a)), SHELL + hh * math.cos(math.radians(a))) for a in ts]

    outer = [(R + t_out, y_back)] + ell(R + t_out, HEAD + t_out)
    inner = [(R + t_out - t, y_back)] + ell(R + t_out - t, HEAD + t_out - t)
    prof = outer + list(reversed(inner)) + [outer[0]]
    scale = (1, 1, 1) if e == "B" else (1, 1, -1)
    with b.at((0, 0, AXIS), rot=(-90, 0, 0), scale=scale):
        b.lathe(prof, "paint", segs=SEGS // 2, sweep=180.0, hard=30)
        # the top edge on both sides (the plane local y = 0 is the axis' height; up is local -y)
        for sgn in (1, -1):
            for i in range(len(outer) - 1):
                (ro0, z0), (ro1, z1) = outer[i], outer[i + 1]
                (ri0, w0), (ri1, w1) = inner[i], inner[i + 1]
                q = [(sgn * ro0, 0, z0), (sgn * ro1, 0, z1), (sgn * ri1, 0, w1), (sgn * ri0, 0, w0)]
                if abs(ro0 - ri0) + abs(ro1 - ri1) < 1e-6:
                    continue
                oface(b, q, (0, -1, 0), "paint")


def housing(b):
    """The protective housing over the top fittings: a round housing on the tank's top, its lid
    with a hinge and a hasp, a bolt ring, a vent on the lid."""
    with b.at((0, 0, AXIS + R - 0.2)):
        b.cyl(HOUSING_R, (4.55 - (AXIS + R - 0.2)), "paint", segs=24, caps="T")
    with b.at((0, 0, 4.55)):
        b.cyl(HOUSING_R + 0.035, 0.07, "paint", segs=24)
    # a band round the housing's foot (the nozzle's flange)
    with b.at((0, 0, TOP_Z - 0.02)):
        b.cyl(HOUSING_R + 0.03, 0.05, "frame", segs=24, caps="T")
    for k in range(10):
        a = math.radians(18 + 36 * k)
        with b.at(((HOUSING_R + 0.01) * math.cos(a), (HOUSING_R + 0.01) * math.sin(a), 4.53)):
            b.cyl(0.018, 0.04, "frame", segs=6, caps="T")
    # hinge on the A side, hasp and handle on the B side
    b.box((-0.2, -HOUSING_R - 0.08, 4.5), (0.2, -HOUSING_R + 0.02, 4.6), "frame")
    with b.at((-0.22, -HOUSING_R - 0.05, 4.57), rot=(0, 90, 0)):
        b.cyl(0.025, 0.44, "frame", segs=8)
    b.box((-0.06, HOUSING_R - 0.02, 4.42), (0.06, HOUSING_R + 0.06, 4.6), "frame")
    bar(b, [(-0.14, HOUSING_R + 0.02, 4.64), (-0.14, HOUSING_R + 0.14, 4.6), (0.14, HOUSING_R + 0.14, 4.6),
            (0.14, HOUSING_R + 0.02, 4.64)], 0.012, "frame")
    with b.at((0.24, 0.1, 4.62)):
        b.cyl(0.05, 0.05, "frame", segs=10)  # a vacuum relief vent on the lid


def top_platform(b):
    """The grating platform round the housing on brackets off the tank, the railing round it with
    an opening each side where the ladder comes up."""
    hx, hy, z = TOP_X, TOP_Y, TOP_Z
    g = HOUSING_R + 0.07
    kit.end_platform_grating(b, -hx, -g, -hy, hy, z, bars=4)
    kit.end_platform_grating(b, g, hx, -hy, hy, z, bars=4)
    for y0, y1 in ((-hy, -g), (g, hy)):
        kit.end_platform_grating(b, -g, g, y0, y1, z, bars=8)
    # bearers across under it, down to the tank, and posts from its corners to the shell
    for y in (-hy + 0.06, hy - 0.06, -0.4, 0.4):
        b.box((-hx, y - 0.04, z - 0.11), (hx, y + 0.04, z - 0.035), "frame")
    for sx in (-1, 1):
        for y in (-hy + 0.06, hy - 0.06, -0.4, 0.4):
            x = sx * (hx - 0.06)
            b.box((x - 0.035, y - 0.035, tank_z(abs(x) + 0.06, False) - 0.04), (x + 0.035, y + 0.035, z - 0.11), "frame")
        # a diagonal brace from the outer bearer down to the shell
        for y in (-hy + 0.06, hy - 0.06):
            bar(b, [(sx * (hx - 0.1), y, z - 0.1), (sx * 0.55, y, tank_z(0.55, False) - 0.02)], 0.02, "frame")
    # railing: posts, a top rail and a knee rail, open at the ladders
    zt, zm = z + RAIL_H, z + RAIL_H * 0.5
    op = LADDER_W + 0.1
    for sy in (-1, 1):
        for zz in (zt, zm):
            bar(b, [(hx, sy * op, zz), (hx, sy * hy, zz), (-hx, sy * hy, zz), (-hx, sy * op, zz)], 0.021)
        for x, y in ((hx, sy * op), (hx, sy * hy), (0, sy * hy), (-hx, sy * hy), (-hx, sy * op)):
            bar(b, [(x, y, z - 0.01), (x, y, zt)], 0.021)


def ladder(b, side):
    """A side ladder from low on the side straight up, bent in over the shoulder to the top
    platform's edge, its stiles going on up as hand holds; braced back to the shell."""
    xs = side * LADDER_X
    xt = side * (TOP_X + 0.03)
    z0 = 0.5
    for y in (-LADDER_W, LADDER_W):
        bar(b, [(xs, y, z0), (xs, y, LADDER_BEND), (xt, y, TOP_Z + 0.02), (xt, y, TOP_Z + RAIL_H - 0.05),
                (side * (TOP_X - 0.12), y, TOP_Z + RAIL_H - 0.05)], 0.022)
        # stand-offs to the shell and a brace from the foot back under the tank
        for z in (2.2, 3.05):
            x_in = side * (math.sqrt(R * R - (z - AXIS) ** 2) - 0.03)
            bar(b, [(xs, y, z), (x_in, y, z)], 0.018, "grab")
        bar(b, [(xs, y, 0.95), (side * 0.85, y, tank_z(0.85) + 0.03)], 0.02, "grab")
        bar(b, [(xs, y, 1.75), (side * 1.0, y, tank_z(1.0) + 0.03)], 0.018, "grab")
    # rungs: up the straight part, then on the bent part
    n = 8
    for k in range(n):
        z = 0.6 + (LADDER_BEND - 0.25 - 0.6) * k / (n - 1)
        bar(b, [(xs, -LADDER_W, z), (xs, LADDER_W, z)], 0.0135)
    for f in (0.3, 0.68):
        x = xs + (xt - xs) * f
        z = LADDER_BEND + (TOP_Z + 0.02 - LADDER_BEND) * f
        bar(b, [(x, -LADDER_W, z), (x, LADDER_W, z)], 0.0135)


def side(b, s):
    """What sits on one side of the tank: the ladder, the placard holder, the reflective strips,
    the pads where the bolsters' saddles meet the shell."""
    sx = 1 if s == "R" else -1
    ladder(b, sx)
    # placard holder low on the side on two brackets, the same way along the lettering on both
    # sides (the livery's u runs from the A end on the right side, from the B end on the left)
    y = -1.3 * sx
    x = sx * 1.34
    hw, z0, z1 = 0.21, 1.4, 1.82
    b.box((min(x, x + sx * 0.02), y - hw, z0), (max(x, x + sx * 0.02), y + hw, z1), "frame")
    zc, yc, d = (z0 + z1) / 2, y, 0.16
    oface(b, [(x + sx * 0.025, yc - d, zc), (x + sx * 0.025, yc, zc - d), (x + sx * 0.025, yc + d, zc),
              (x + sx * 0.025, yc, zc + d)], (sx, 0, 0), "white")
    for zb in (z0 + 0.08, z1 - 0.08):
        xin = sx * (math.sqrt(R * R - (zb - AXIS) ** 2) - 0.04)
        b.box((min(xin, x), y - 0.03, zb - 0.025), (max(xin, x), y + 0.03, zb + 0.025), "frame")
    # reflective strips along the lower side, under the lettering
    for yy in (-6.6, -4.4, -2.2, 2.2, 4.4, 6.6):
        tank_patch(b, sx, yy - 0.05, yy + 0.05, -40, -27, 0.006, "reflect", n=2)


def bolster(b, y):
    """A body bolster across the car at a truck: sitting on the truck's centre plate, its top a
    saddle following the tank's bottom; the centre bowl under it; side bearings."""
    hx = 1.22
    prof = [(-hx, 1.0), (-0.32, 0.86), (0.32, 0.86), (hx, 1.0)]
    n = 10
    for k in range(n + 1):
        x = hx - 2 * hx * k / n
        prof.append((x, tank_z(x) + 0.03))
    with b.at((0, y, 0), rot=(0, 0, 90)):
        b.extrude([(-p[0], p[1]) for p in prof][::-1], -0.22, 0.22, "under")
    with b.at((0, y, 0.86)):
        b.cyl(0.2, 0.08, "frame", segs=16)
    for sx in (-1, 1):
        b.box((sx * 0.64 - 0.1, y - 0.12, 0.88), (sx * 0.64 + 0.1, y + 0.12, 0.95), "frame")
    # the reinforcing pad on the shell over the saddle
    tank_patch(b, 1, y - 0.42, y + 0.42, -125, -55, 0.012, "paint", n=6)


def stub_sill(b, e):
    """A stub sill from the end sill in past the bolster: a box girder whose top is welded to a
    pad on the tank's bottom; the end sill across the end; the end platform over it with its side
    sills, hand rails and sill steps; the coupler."""
    sy = -1 if e == "A" else 1
    ye, yi = sy * L / 2, sy * SILL_IN
    z0, z1 = SILL_Z
    b.box((-SILL_W, min(ye, yi), z0), (SILL_W, max(ye, yi), z1), "under")
    # a flange along the sill's bottom and a few stiffeners up its side
    b.box((-SILL_W - 0.05, min(ye, yi), z0), (SILL_W + 0.05, max(ye, yi), z0 + 0.03), "under")
    for k in range(4):
        y = sy * (SILL_IN + 0.5 + k * 0.75)
        for sx in (-1, 1):
            b.box((sx * SILL_W - 0.02, y - 0.03, z0 + 0.03), (sx * SILL_W + 0.02, y + 0.03, z1 - 0.02), "under")
    # the pad on the tank's bottom the sill is welded to
    tank_patch(b, 1, min(sy * SILL_IN, sy * (SHELL - 0.05)), max(sy * SILL_IN, sy * (SHELL - 0.05)), -112, -68, 0.014,
               "paint", n=4)
    # end sill: a deep plate right across under the platform
    ye_in = ye - sy * 0.16
    b.box((-PLAT_X - 0.02, min(ye, ye_in), 0.68), (PLAT_X + 0.02, max(ye, ye_in), PLAT_Z - 0.04), "under")
    # platform outriggers and side sills (angles along the platform's sides)
    for y in (sy * (PLAT_Y0 + 0.05),):
        b.box((-PLAT_X, y - 0.06, PLAT_Z - 0.2), (PLAT_X, y + 0.06, PLAT_Z - 0.04), "under")
    for sx in (-1, 1):
        x = sx * (PLAT_X - 0.04)
        b.box((x - 0.04, min(sy * PLAT_Y0, ye_in), PLAT_Z - 0.18), (x + 0.04, max(sy * PLAT_Y0, ye_in), PLAT_Z - 0.04), "under")
        # a brace from the outrigger's end down to the stub sill's foot
        bar(b, [(sx * (PLAT_X - 0.1), sy * (PLAT_Y0 + 0.05), PLAT_Z - 0.2), (sx * SILL_W, sy * (PLAT_Y0 + 0.05), z0 + 0.1)],
            0.025, "under")
    y0, y1 = sorted((sy * PLAT_Y0, ye - sy * 0.02))
    kit.end_platform_grating(b, -PLAT_X, PLAT_X, y0, y1, PLAT_Z, bars=16)
    # hand rails up both sides of the platform
    ya, yb = sy * (PLAT_Y0 + 0.1), sy * (L / 2 - 0.08)
    for sx in (-1, 1):
        x = sx * (PLAT_X - 0.04)
        bar(b, [(x, ya, PLAT_Z), (x, ya, PLAT_Z + 1.0), (x, yb, PLAT_Z + 1.0), (x, yb, PLAT_Z)], 0.021)
        bar(b, [(x, ya, PLAT_Z + 0.5), (x, yb, PLAT_Z + 0.5)], 0.018)
    # sill steps under the platform's corners
    for s in ("R", "L"):
        with wall(b, s, 2 * PLAT_X, L):
            kit.sill_step(b, sy * (L / 2 - 0.3) * (1 if s == "R" else -1), PLAT_Z - 0.18,
                          drop=PLAT_Z - 0.18 - kit.SILL_STEP_Z, depth=0.14)
    with wall(b, e, 2 * PLAT_X, L):
        kit.coupler(b)
        # grab irons on the end sill's face either side of the coupler
        kit.grab_iron(b, 0.95, 0.88, 0.42, 0.07)
        kit.grab_iron(b, -0.85, 0.78, 0.36, 0.07)
        # reflective strips on the end sill's corners
        for x in (-PLAT_X + 0.12, PLAT_X - 0.32):
            b.box((x, -0.006, 0.74), (x + 0.2, 0.0, 0.84), "reflect", skip="B")


def head(b, e):
    """On a head: the half head shield, a placard holder above it, the hand brake (B end)."""
    head_shield(b, e)
    sy = -1 if e == "A" else 1
    # placard holder standing off the head on two brackets
    x0, x1, z0, z1 = 0.32, 0.74, 2.88, 3.3
    if e == "A":
        x0, x1 = -x1, -x0
    yf = sy * 8.17
    b.box((x0, min(yf, yf + sy * 0.02), z0), (x1, max(yf, yf + sy * 0.02), z1), "frame")
    xc, zc, d = (x0 + x1) / 2, (z0 + z1) / 2, 0.16
    yw = yf + sy * 0.025
    oface(b, [(xc - d, yw, zc), (xc, yw, zc - d), (xc + d, yw, zc), (xc, yw, zc + d)], (0, sy, 0), "white")
    for x in (x0 + 0.06, x1 - 0.06):
        for z in (z0 + 0.06, z1 - 0.06):
            r = math.hypot(x, z - AXIS)
            yb = sy * (head_y(r) - 0.03)
            b.box((x - 0.025, min(yb, yf), z - 0.025), (x + 0.025, max(yb, yf), z + 0.025), "frame")
    if e == "B":
        # the hand brake on a pedestal off the platform, braced back to the head shield
        with wall(b, "B", 2 * PLAT_X, L):
            with b.at((0, 0.55, 0)):
                bx, bz = 0.9, 2.5
                kit.brake_wheel(b, bx, bz, standoff=0.22)
                b.box((bx - 0.07, -0.11, PLAT_Z), (bx + 0.07, -0.01, bz - 0.5), "frame")
                b.box((bx - 0.16, -0.16, PLAT_Z), (bx + 0.16, 0.04, PLAT_Z + 0.06), "frame")
                for z in (bz - 0.35, bz + 0.1):
                    bar(b, [(bx, -0.02, z), (bx, 0.48, z)], 0.025, "frame")
                # the chain from the housing down to the platform and the brake rigging under it
                bar(b, [(bx - 0.1, -0.08, bz - 0.5), (bx - 0.1, -0.08, PLAT_Z + 0.02)], 0.012, "frame", segs=5)


def bottom_outlet(b):
    """The bottom outlet under the middle: the sump nozzle off the tank, its flange, the valve
    body, the outlet cap; a skid round it; the operating handle stowed up the side."""
    with b.at((0, 0, 0.88)):
        b.cyl(0.21, tank_z(0) + 0.08 - 0.88, "paint", segs=18, caps="")
    with b.at((0, 0, 0.92)):
        b.cyl(0.29, 0.05, "frame", segs=18)
        for k in range(8):
            a = math.radians(22.5 + 45 * k)
            with b.at((0.25 * math.cos(a), 0.25 * math.sin(a), 0.05)):
                b.cyl(0.018, 0.03, "frame", segs=6, caps="T")
    with b.at((0, 0, 0.66)):
        b.cyl(0.17, 0.26, "under", segs=16, caps="")
    with b.at((0, 0, 0.6)):
        b.cyl(0.14, 0.07, "steel", segs=16)
    for k in range(3):  # the cap's lugs
        a = math.radians(30 + 120 * k)
        b.box((0.13 * math.cos(a) - 0.03, 0.13 * math.sin(a) - 0.03, 0.6), (0.17 * math.cos(a) + 0.03, 0.17 * math.sin(a) + 0.03, 0.66),
              "steel")
    # the skid: a frame of flat bar round the outlet below the valve on four legs to the tank
    s, zs = 0.42, 0.56
    for a, c in (((-s, -s), (s, -s + 0.06)), ((-s, s - 0.06), (s, s)), ((-s, -s), (-s + 0.06, s)), ((s - 0.06, -s), (s, s))):
        b.box((a[0], a[1], zs), (c[0], c[1], zs + 0.1), "under")
    for x in (-s + 0.03, s - 0.03):
        for y in (-s + 0.03, s - 0.03):
            b.box((x - 0.03, y - 0.03, zs + 0.1), (x + 0.03, y + 0.03, tank_z(abs(x) + 0.03) + 0.05), "under")
    # the operating rod from the valve out along the tank's bottom to its handle at the side
    bar(b, [(0.12, 0.0, 0.76), (0.6, 0.12, 0.78), (1.02, 0.42, tank_z(1.02) - 0.06)], 0.018, "frame")
    zh = tank_z(1.02) - 0.06
    bar(b, [(1.02, 0.42, zh), (1.02, 0.8, zh), (0.98, 0.86, zh + 0.04)], 0.018, "frame")
    for y in (0.36, 0.78):  # stow clips on the shell
        b.box((0.98, y - 0.03, zh - 0.04), (1.06, y + 0.03, tank_z(1.02) + 0.05), "frame")


def brake_gear(b):
    """The air brake gear hung under the tank: reservoir and control valve on the left, the brake
    cylinder by the B end on the right, the rods to both trucks, the train line end to end."""
    # the reservoir on straps
    xr, zr = -0.62, 0.98
    with b.at((xr, 2.7, zr), rot=(-90, 0, 0)):
        b.cyl(0.2, 1.5, "under", segs=16)
    for y in (2.95, 3.95):
        b.box((xr - 0.21, y - 0.03, zr - 0.02), (xr + 0.21, y + 0.03, tank_z(-0.62) + 0.04), "frame")
    # the control valve on its bracket
    b.box((-0.75, 1.75, 0.82), (-0.42, 2.2, 1.12), "under")
    b.box((-0.66, 1.85, 1.12), (-0.5, 2.1, tank_z(0.6) + 0.04), "frame")
    bar(b, [(-0.58, 2.2, 0.98), (-0.62, 2.7, 0.98)], 0.022, "frame")
    # the brake cylinder near the B end, and its lever
    xc, zc = 0.55, 1.0
    with b.at((xc, 4.2, zc), rot=(-90, 0, 0)):
        b.cyl(0.17, 0.42, "under", segs=16)
    b.box((xc - 0.12, 4.25, zc + 0.1), (xc + 0.12, 4.55, tank_z(0.55) + 0.04), "frame")
    bar(b, [(xc, 4.62, zc), (xc, 5.0, zc)], 0.025, "frame")
    b.box((xc - 0.25, 4.98, zc - 0.04), (xc + 0.25, 5.06, zc + 0.04), "frame")  # the cylinder lever
    # rods to each truck's brake beam
    bar(b, [(xc + 0.2, 5.02, zc), (0.3, TRUCKS - 1.05, 0.82)], 0.02, "frame")
    bar(b, [(xc - 0.2, 5.02, zc), (0.25, 3.0, 0.95), (0.25, -3.0, 0.95), (0.3, -TRUCKS + 1.05, 0.82)], 0.02, "frame")
    for y in (-3.0, 0.9, 3.0):
        b.box((0.22, y - 0.03, 0.95), (0.28, y + 0.03, tank_z(0.28) + 0.04), "frame")
    # the train line along the bottom, hangers up to the tank; pipes to the valve
    xt, zt = -0.38, 1.08
    bar(b, [(xt, -L / 2 + 0.2, 0.95), (xt, -SILL_IN + 0.2, zt), (xt, SILL_IN - 0.2, zt), (xt, L / 2 - 0.2, 0.95)],
        0.025, "frame")
    for y in (-4.5, -1.5, 1.5, 4.5):
        b.box((xt - 0.025, y - 0.025, zt), (xt + 0.025, y + 0.025, tank_z(0.38) + 0.04), "frame")
    bar(b, [(xt, 1.95, zt), (-0.45, 1.95, 1.0)], 0.018, "frame")
    bar(b, [(-0.42, 1.95, 0.92), (0.2, 2.6, 0.9), (xc, 4.2, zc - 0.1)], 0.016, "frame")


def build():
    b = TrainBuilder("cgTrainTank")
    kit.materials(b, dict(title="Tank car", rust=0.7))
    tank(b)
    housing(b)
    top_platform(b)
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        stub_sill(b, e)
        head(b, e)
    for y in (-TRUCKS, TRUCKS):
        bolster(b, y)
    bottom_outlet(b)
    brake_gear(b)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    # colliders: the tank as three boxes inside its round, the heads, the top platform, the end
    # platforms over the stub sills
    c = R * 0.707
    b.collider((-c, -SHELL, AXIS - c), (c, SHELL, AXIS + c))
    b.collider((-R + 0.05, -SHELL, AXIS - 0.38), (R - 0.05, SHELL, AXIS + 0.38))
    b.collider((-0.5, -SHELL, AXIS - R + 0.08), (0.5, SHELL, AXIS + R - 0.08))
    b.collider((-0.75, -head_y(1.06), AXIS - 0.75), (0.75, head_y(1.06), AXIS + 0.75))
    b.collider((-TOP_X, -TOP_Y, AXIS + R - 0.1), (TOP_X, TOP_Y, TOP_Z))
    b.collider((-HOUSING_R * 0.7, -HOUSING_R * 0.7, TOP_Z), (HOUSING_R * 0.7, HOUSING_R * 0.7, 4.6))
    for sy in (-1, 1):
        y0, y1 = sorted((sy * PLAT_Y0, sy * L / 2))
        b.collider((-PLAT_X, y0, 0.68), (PLAT_X, y1, PLAT_Z))
        y0, y1 = sorted((sy * SILL_IN, sy * PLAT_Y0))
        b.collider((-SILL_W, y0, SILL_Z[0]), (SILL_W, y1, SILL_Z[1]))
    W = 2 * (LADDER_X + 0.03)
    kit.describe(b, L, W, TOP_Z + RAIL_H + 0.02, trucks, livery=dict(x=(2.0, 16.0), z=(2.0, 3.6)), kind="tank",
                 palette="tank", deck=TOP_Z, wrecks=("tipped",), loot=False)
    return b
