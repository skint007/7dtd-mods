"""A steel cupola caboose of the 1960s-70s: a welded steel body with three windows a side, an
end door with a window at each end opening onto an end platform with railings and steps down at
the four corners, a cupola a little off the middle with windows all round, the stove's smokejack,
red marker lamps on the end corners, a running board along the roof with ladders up the body ends,
the hand brake on a staff on the B end platform, E couplers, the air brake gear, a battery box and
the stove's oil tank under the frame. Behind the glass a dark cabin: lockers, benches, a desk, the
stove, the cupola's seats, so a window never shows the sky.

Real proportions (an International-style steel caboose: about 36 ft 6 in over the end sills,
30 ft of body, 10 ft wide, 13 ft to the roof, 15 ft 6 in over the cupola), riding on freight
trucks 7.5 m apart. 12.8 m over the couplers.
"""
import math

from trains import kit
from trains.kit import TrainBuilder, wall

L = 11.2            # over the end sills (the platforms' ends)
BODY = 9.6          # the body between the end walls
W = 3.0             # over the side sheets
PLAT = (L - BODY) / 2   # each end platform's depth (0.8)
SILL = 1.02         # the side sill's bottom edge
UNDER = 1.12        # the body's underside, on the frame
FLOOR = 1.28        # cabin floor and platform deck
EAVE = 3.86         # the roof's edge
RISE = 0.12         # the roof's arch over the middle
RIDGE = EAVE + RISE
ROOF_T = 0.05       # the roof's fascia
ROOF_END = 0.2      # roof overhang past the end walls
ROOF_SIDE = 0.05
TRUCKS = 3.75       # truck centres at +-this
WALL_T = 0.06       # the sheet's depth at a window (the cabin's walls are this far in)

CUP_Y = -0.9        # the cupola's middle along the car
CUP_L = 2.0
CUP_W = 2.4
CUP_TOP = 4.64      # the cupola's eave
CUP_RISE = 0.1
WALK_Z = 4.08       # top of the running board
WALK_W = 0.52

WIN_Y = (-3.45, 1.35, 3.45)   # the side windows' middles (global y)
WIN_W = 0.62
WIN_Z = (2.24, 3.04)
DOOR_W = 0.76
DOOR_H = 1.96
DOOR_WIN = (0.46, 2.48, 3.02)  # width, bottom, top
LADDER_X = 0.95     # the end ladder, right of the door as you face the end

GLASS = dict(kind="plexi", color=(0.03, 0.04, 0.04), rough=0.06, scratch=0.5)

VIEWS = ((-32, 10, 60), (148, 12, 60))
LOOK = ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50))

_window = [0]


def next_window():
    _window[0] += 1
    return _window[0]


def roof_z(x, hw=W / 2 + ROOF_SIDE, ze=EAVE, rise=RISE):
    """Height of an arched roof's top at x across the car (a flat parabola, as rolled roofs are)."""
    return ze + rise * (1.0 - (x / hw) ** 2)


def inner_box(b, lo, hi, mat, skip="", mats=None):
    """A box seen from inside: every face turned inward (a room, a window's reveal)."""
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    mats = mats or {}
    corners = {
        "F": ((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)),
        "B": ((x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)),
        "R": ((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)),
        "L": ((x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)),
        "T": ((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)),
        "D": ((x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)),
    }
    for k, c in corners.items():
        if k not in skip:
            b.face(list(reversed(c)), mats.get(k, mat))


def sheet(b, x0, x1, z0, z1, holes, mat="paint", y=0.0):
    """A flat sheet on a face (wall frame: facing -y) from x0..x1, z0..z1 with rectangular holes
    (hx0, hx1, hz0, hz1) cut out of it: bands between the holes' edges, each split round them."""
    zs = sorted({z0, z1} | {h[2] for h in holes} | {h[3] for h in holes})
    zs = [z for z in zs if z0 <= z <= z1]
    for za, zb in zip(zs, zs[1:]):
        zm = (za + zb) / 2
        cuts = sorted((h[0], h[1]) for h in holes if h[2] < zm < h[3])
        at = x0
        spans = []
        for ha, hb in cuts:
            if ha > at:
                spans.append((at, ha))
            at = max(at, hb)
        if at < x1:
            spans.append((at, x1))
        for xa, xb in spans:
            b.face([(xa, y, za), (xb, y, za), (xb, y, zb), (xa, y, zb)], mat)


def window(b, x0, x1, z0, z1, depth=WALL_T, y=0.0, frame="steel", drip=True, sash=True):
    """A window in a sheet's hole: the reveal back to the cabin wall, the pane, a frame round it
    standing proud, a drip rail over it, a sash bar across the middle."""
    n = next_window()
    inner_box(b, (x0, y, z0), (x1, y + depth, z1), "paint", skip="FB")
    g = y + depth * 0.55
    with b.glass(n):
        b.face([(x0, g, z0), (x1, g, z0), (x1, g, z1), (x0, g, z1)], "glass")
    if sash:
        zm = (z0 + z1) / 2
        b.box((x0, g - 0.02, zm - 0.02), (x1, g - 0.002, zm + 0.02), frame)
    f, t = 0.045, 0.016
    if frame:
        b.box((x0 - f, y - t, z0 - f), (x1 + f, y, z0), frame, skip="B")
        b.box((x0 - f, y - t, z1), (x1 + f, y, z1 + f), frame, skip="B")
        b.box((x0 - f, y - t, z0), (x0, y, z1), frame, skip="B")
        b.box((x1, y - t, z0), (x1 + f, y, z1), frame, skip="B")
    if drip:
        b.box((x0 - 0.08, y - 0.04, z1 + f + 0.02), (x1 + 0.08, y, z1 + f + 0.045), "paint", skip="B")
    return n


def arched_roof(b, y0, y1, hw, ze, rise, t=ROOF_T, n=10, mat="paint"):
    """A rolled roof slab along y: the arched top, a fascia down its edges, a flat underside, the
    ends closed."""
    top = [(hw - 2 * hw * k / n, roof_z(hw - 2 * hw * k / n, hw, ze, rise)) for k in range(n + 1)]
    prof = [(-hw, ze - t), (hw, ze - t)] + top
    # rotated so the extrude runs along y; the outline is symmetric, so x -> -x does not matter
    with b.at((0, 0, 0), rot=(0, 0, 90)):
        b.extrude(prof, y0, y1, mat)


def side(b, s):
    """A side: the sheet with its windows, the side sill and its reflectors, grab irons at the
    corners, the body's belt seam."""
    sign = 1 if s == "R" else -1
    hl = BODY / 2
    with wall(b, s, W, BODY):
        holes = []
        for y in WIN_Y:
            x = sign * y
            holes.append((x - WIN_W / 2, x + WIN_W / 2, WIN_Z[0], WIN_Z[1]))
        sheet(b, -hl, hl, SILL + 0.12, EAVE - ROOF_T, holes)
        for h in sorted(holes):
            window(b, *h)
        # the side sill: a heavy strip along the bottom, its inside face toward the frame
        b.box((-hl, -0.02, SILL), (hl, 0.08, SILL + 0.14), "paint")
        with b.at((0, -0.02, 0)):
            kit.reflectors(b, BODY, SILL + 0.03, n=6, size=(0.08, 0.4))
        # a welded seam (a narrow strap) along the top of the windows and under the eave
        b.box((-hl, -0.012, EAVE - 0.2), (hl, 0.0, EAVE - 0.15), "paint", skip="B")
        # corner posts: angles down the body's corners
        for x in (-hl, hl - 0.07):
            b.box((x, -0.025, SILL), (x + 0.07, 0.0, EAVE - ROOF_T), "paint", skip="B")
        # grab irons beside the step wells
        for x in (-hl + 0.16, hl - 0.16):
            kit.grab_iron(b, x, FLOOR + 0.85, 0.9, 0.07, vertical=True)
        # the builder's plate and a small placard holder high on the side, out of the lettering
        kit.stencil_block(b, sign * CUP_Y - 0.3, sign * CUP_Y + 0.3, 3.2, 3.5)
        b.box((-hl + 0.3, -0.012, 3.35), (-hl + 0.55, 0.0, 3.5), "steel", skip="B")


def door(b):
    """An end door in the end wall's hole: recessed, its own window, hinges, a handle, a kick
    plate."""
    x0, x1 = -DOOR_W / 2, DOOR_W / 2
    z0, z1 = FLOOR, FLOOR + DOOR_H
    rec = 0.03
    inner_box(b, (x0, 0.0, z0), (x1, rec, z1), "paint", skip="FBD")
    ww, wz0, wz1 = DOOR_WIN
    sheet(b, x0, x1, z0, z1, [(-ww / 2, ww / 2, wz0, wz1)], "paint", y=rec)
    window(b, -ww / 2, ww / 2, wz0, wz1, depth=WALL_T - rec, y=rec, drip=False, sash=False)
    # a frame round the opening, standing proud of the end sheet
    f = 0.05
    b.box((x0 - f, -0.02, z1), (x1 + f, 0.0, z1 + f), "paint", skip="B")
    for xa, xb in ((x0 - f, x0), (x1, x1 + f)):
        b.box((xa, -0.02, z0), (xb, 0.0, z1), "paint", skip="B")
    # hinges on the left, the handle and lock on the right, a kick plate low
    for z in (z0 + 0.3, z1 - 0.3):
        b.box((x0 - 0.02, rec - 0.03, z - 0.07), (x0 + 0.12, rec, z + 0.07), "frame", skip="B")
    b.box((x1 - 0.14, rec - 0.04, z0 + 0.95), (x1 - 0.08, rec, z0 + 1.1), "steel", skip="B")
    kit.bar(b, [(x1 - 0.11, rec, z0 + 1.0), (x1 - 0.11, rec - 0.06, z0 + 1.0), (x1 - 0.24, rec - 0.06, z0 + 1.0)],
            0.012, "steel", segs=6)
    b.box((x0 + 0.04, rec - 0.008, z0 + 0.02), (x1 - 0.04, rec, z0 + 0.28), "steel", skip="B")


def end_wall(b, e):
    """An end of the body: the sheet round the door, the door, the ladder to the roof, grab irons,
    the marker lamps on the corners, a placard holder."""
    hw = W / 2
    with wall(b, e, W, BODY):
        sheet(b, -hw, hw, UNDER, EAVE - ROOF_T,
              [(-DOOR_W / 2, DOOR_W / 2, FLOOR, FLOOR + DOOR_H)])
        door(b)
        # corner angles
        for x in (-hw, hw - 0.07):
            b.box((x, -0.025, FLOOR), (x + 0.07, 0.0, EAVE - ROOF_T), "paint", skip="B")
        end_ladder(b)
        # grab irons: one each side of the door, a pair high on the left
        kit.grab_iron(b, -DOOR_W / 2 - 0.2, FLOOR + 1.25, 0.8, 0.07, vertical=True)
        kit.grab_iron(b, DOOR_W / 2 + 0.17, FLOOR + 1.25, 0.6, 0.07, vertical=True)
        kit.grab_iron(b, -hw + 0.45, FLOOR + 1.55, 0.46, 0.07)
        # marker lamps on brackets at the corners
        for sx in (-1, 1):
            marker(b, sx * (hw - 0.17), 3.3)
        kit.stencil_block(b, -hw + 0.22, -hw + 0.62, 2.1, 2.4)


def end_ladder(b):
    """The ladder up the end wall beside the door to the roof: flat stiles on brackets standing off
    past the roof's overhang, round rungs, the stiles carried up over the roof's edge as grabs."""
    x, h = LADDER_X, 0.21
    so = ROOF_END + 0.07
    z0, z1 = FLOOR + 0.32, EAVE - 0.22
    n = 8
    for sx in (x - h, x + h):
        b.box((sx - 0.025, -so - 0.012, FLOOR + 0.05), (sx + 0.025, -so + 0.012, z1 + 0.1), "grab")
        for z in (FLOOR + 0.5, (FLOOR + z1) / 2, z1):
            b.box((sx - 0.02, -so, z - 0.025), (sx + 0.02, 0.0, z + 0.025), "grab")
        # carried up over the roof's edge and back down onto it
        rz = roof_z(sx)
        kit.bar(b, [(sx, -so, z1 + 0.08), (sx, -so, rz + 0.42), (sx, -so + 0.14, rz + 0.5),
                    (sx, 0.08, rz + 0.5), (sx, 0.2, rz + 0.25), (sx, 0.24, rz - 0.01)], 0.016, "grab", segs=6)
    for k in range(n):
        z = z0 + (z1 - z0) * k / (n - 1)
        kit.bar(b, [(x - h, -so, z), (x + h, -so, z)], 0.0125, "grab", segs=6)


def marker(b, x, z):
    """A marker lamp: a bracket off the end wall, the lamp body, a red lens to the rear, a small
    one to the side."""
    sx = 1 if x > 0 else -1
    b.box((x - 0.03, -0.14, z - 0.12), (x + 0.03, 0.0, z - 0.08), "frame")
    b.box((x - 0.1, -0.3, z - 0.11), (x + 0.1, -0.14, z + 0.13), "under")
    with b.at((x, -0.3, z + 0.01), rot=(90, 0, 0)):
        b.cyl(0.075, 0.025, "frame", segs=12, caps="D")
        with b.at((0, 0, 0.025)):
            b.cyl(0.065, 0.02, "lens_red", segs=12)
    with b.at((x + sx * 0.1, -0.22, z + 0.01), rot=(0, 90 * sx, 0)):
        b.cyl(0.045, 0.015, "lens_red", segs=10)
    with b.at((x, -0.22, z + 0.13)):
        b.cyl(0.05, 0.08, "under", segs=8, r_top=0.03)  # the vent cap


def platform(b, e):
    """An end platform beyond the end wall: the deck with its grating, the end sill, the coupler,
    the railing across the end with a gap in the middle and a chain over it, steps down at both
    corners; on the B end the hand brake staff."""
    hw = W / 2
    with wall(b, e, W, L):
        b.box((-hw, 0.0, FLOOR - 0.2), (hw, PLAT, FLOOR), "under", mats={"T": "steel"}, skip="B")
        kit.end_platform_grating(b, -hw + 0.06, hw - 0.06, 0.04, PLAT - 0.02, FLOOR + 0.03, mat="under", bars=16)
        # end sill: a deep plate across the end, the coupler out of it
        b.box((-hw - 0.02, -0.14, 0.9), (hw + 0.02, 0.0, FLOOR + 0.03), "under")
        b.box((-0.32, -0.1, 0.62), (0.32, 0.0, 0.9), "under", skip="T")   # the draft gear's pocket under it
        with b.at((0, -0.14, 0)):
            kit.coupler(b)
        # railing: posts, top and middle rails, the gap in the middle with its chain
        top, mid = FLOOR + 1.02, FLOOR + 0.52
        y = 0.06
        xs = (-hw + 0.06, -0.4, 0.4, hw - 0.06)
        for x in xs:
            kit.bar(b, [(x, y, FLOOR + 0.03), (x, y, top)], 0.024, "grab", segs=8)
            b.box((x - 0.05, y - 0.05, FLOOR + 0.03), (x + 0.05, y + 0.05, FLOOR + 0.05), "grab")
        for z in (top, mid):
            kit.bar(b, [(xs[0], y, z), (xs[1], y, z)], 0.02, "grab", segs=8)
            kit.bar(b, [(xs[2], y, z), (xs[3], y, z)], 0.02, "grab", segs=8)
        kit.bar(b, [(-0.4, y, top - 0.05), (-0.2, y, top - 0.17), (0.0, y, top - 0.2), (0.2, y, top - 0.17),
                    (0.4, y, top - 0.05)], 0.01, "frame", segs=5)
        for sx in (-1, 1):
            step(b, sx)
        if e == "B":
            brake_staff(b, -0.75, 0.2)
        # the train line and its angle cock on the end sill's face
        kit.bar(b, [(0.55, -0.15, 1.0), (0.75, -0.15, 1.0)], 0.03, "frame", segs=6)


def step(b, sx):
    """The steps down at a platform's corner: two treads between flat stringers hung from the deck."""
    hw = W / 2
    xo, xi = sx * (hw - 0.02), sx * (hw - 0.44)
    x0, x1 = min(xo, xi), max(xo, xi)
    ya, yb = 0.1, 0.62
    zb = 0.44
    for y in (ya, yb - 0.025):
        b.box((x0, y, zb), (x1, y + 0.025, FLOOR - 0.2), "under")
    for z, inset in ((zb + 0.02, 0.0), (zb + 0.44, 0.1)):
        xa, xb = (x0 + inset, x1) if sx < 0 else (x0, x1 - inset)
        b.box((xa, ya + 0.025, z), (xb, yb - 0.025, z + 0.04), "under", mats={"T": "steel"})
        # the yellow nosing along the tread's outer edge
        xn = (xb - 0.04, xb) if sx > 0 else (xa, xa + 0.04)
        b.box((xn[0], ya + 0.025, z + 0.04), (xn[1], yb - 0.025, z + 0.05), "grab", skip="D")


def brake_staff(b, x, y):
    """The hand brake: a vertical staff up beside the railing, a horizontal wheel on top, the
    ratchet on the deck, the chain down under it."""
    zt = FLOOR + 1.12
    kit.bar(b, [(x, y, FLOOR - 0.3), (x, y, zt)], 0.022, "frame", segs=8)
    b.box((x - 0.09, y - 0.09, FLOOR + 0.03), (x + 0.09, y + 0.09, FLOOR + 0.18), "frame")  # the ratchet
    b.box((x - 0.04, y - 0.14, FLOOR + 0.06), (x + 0.04, y - 0.09, FLOOR + 0.14), "frame")  # the pawl
    kit.bar(b, [(x, y, FLOOR + 0.7), (x, 0.06, FLOOR + 0.7)], 0.014, "frame", segs=6)       # bracket to the post
    r = 0.24
    with b.at((x, y, zt)):
        rim = [(r - 0.022, -0.016), (r, -0.006), (r, 0.006), (r - 0.022, 0.016)]
        b.lathe(rim + [(r - 0.022, -0.016)], "frame", segs=24, hard=60)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            kit.bar(b, [(0, 0, -0.03), (math.cos(a) * (r - 0.015), math.sin(a) * (r - 0.015), 0.0)], 0.012, "frame", segs=6)
        with b.at((0, 0, -0.05)):
            b.cyl(0.045, 0.07, "frame", segs=10)
    kit.bar(b, [(x, y, FLOOR - 0.3), (x + 0.2, y + 0.4, FLOOR - 0.45)], 0.012, "frame", segs=5)


def roof(b):
    """The rolled roof, seam caps across it, the running board on its saddles with the lateral
    boards out to the ladders, the smokejack."""
    hw = W / 2 + ROOF_SIDE
    y0, y1 = -BODY / 2 - ROOF_END, BODY / 2 + ROOF_END
    arched_roof(b, y0, y1, hw, EAVE, RISE)
    # seam caps across the roof (not under the cupola)
    yc0, yc1 = CUP_Y - CUP_L / 2, CUP_Y + CUP_L / 2
    for y in [y0 + 0.5 + 0.95 * i for i in range(11)]:
        if yc0 - 0.05 < y < yc1 + 0.05 or y > y1 - 0.2:
            continue
        pts = [(hw - 2 * hw * j / 8, y, roof_z(hw - 2 * hw * j / 8) + 0.004) for j in range(9)]
        kit.bar(b, pts, 0.014, "paint", segs=4)
    # the running board: grating on saddles, from each roof end to the cupola
    zb = WALK_Z - 0.035
    for ya, yb in ((y0 + 0.02, yc0 - 0.02), (yc1 + 0.02, y1 - 0.02)):
        kit.end_platform_grating(b, -WALK_W / 2, WALK_W / 2, ya, yb, WALK_Z, mat="under", bars=7)
        b.box((-WALK_W / 2, ya, zb - 0.01), (WALK_W / 2, yb, zb), "under", skip="T")
        n = max(2, int((yb - ya) / 0.9) + 1)
        for i in range(n):
            y = ya + 0.12 + (yb - ya - 0.24) * i / (n - 1)
            b.box((-WALK_W / 2 + 0.03, y - 0.04, RIDGE - 0.02), (WALK_W / 2 - 0.03, y + 0.04, zb - 0.01), "under")
    # lateral boards at the roof's ends, from the running board out to the ladders
    for e, sy in (("A", -1), ("B", 1)):
        lx = LADDER_X if e == "A" else -LADDER_X
        xa, xb = (WALK_W / 2, lx + 0.35) if lx > 0 else (lx - 0.35, -WALK_W / 2)
        ya, yb = (y0 + 0.02, y0 + 0.5) if sy < 0 else (y1 - 0.5, y1 - 0.02)
        kit.end_platform_grating(b, xa, xb, ya, yb, WALK_Z, mat="under", bars=6)
        b.box((xa, ya, zb - 0.01), (xb, yb, zb), "under", skip="T")
        for x in (xa + 0.1, xb - 0.1):
            b.box((x - 0.04, ya + 0.05, roof_z(x) - 0.02), (x + 0.04, yb - 0.05, zb - 0.01), "under")
    smokejack(b, -0.85, 2.3)


def smokejack(b, x, y):
    """The stove's chimney: a flange on the roof, the pipe, a wide collar and a cone cap on legs,
    a brace to the roof."""
    zr = roof_z(x)
    with b.at((x, y, zr - 0.03)):
        b.cyl(0.16, 0.05, "frame", segs=12)
        b.cyl(0.075, 0.68, "under", segs=12)
        with b.at((0, 0, 0.6)):
            b.cyl(0.13, 0.12, "under", segs=14)
        with b.at((0, 0, 0.8)):
            b.cyl(0.2, 0.08, "under", segs=14, r_top=0.03)
        for k in range(3):
            a = math.radians(30 + 120 * k)
            kit.bar(b, [(math.cos(a) * 0.11, math.sin(a) * 0.11, 0.7), (math.cos(a) * 0.13, math.sin(a) * 0.13, 0.82)],
                    0.008, "frame", segs=4)
    kit.bar(b, [(x, y, zr + 0.45), (x - 0.35, y, roof_z(x - 0.35) + 0.01)], 0.01, "frame", segs=4)


def cupola(b):
    """The cupola: four sheets with two windows each, corner posts, its own rolled roof with grab
    irons along the eaves, the seats inside it."""
    hw, hl = CUP_W / 2, CUP_L / 2
    z0, z1 = EAVE - ROOF_T, CUP_TOP - ROOF_T
    wz = (4.1, 4.5)
    with b.at((0, CUP_Y, 0)):
        for s in ("R", "L", "A", "B"):
            span = hl if s in "RL" else hw
            xs = (-0.48, 0.48) if s in "RL" else (-0.55, 0.55)
            ww = 0.62 if s in "RL" else 0.66
            with wall(b, s, CUP_W, CUP_L):
                holes = [(x - ww / 2, x + ww / 2, wz[0], wz[1]) for x in xs]
                sheet(b, -span, span, z0, z1, holes)
                for h in holes:
                    window(b, *h, depth=0.05)
                for x in (-span, span - 0.06):
                    b.box((x, -0.02, z0), (x + 0.06, 0.0, z1), "paint", skip="B")
                # flashing where the cupola meets the roof
                b.box((-span, -0.015, RIDGE - 0.03), (span, 0.0, RIDGE + 0.07), "paint", skip="B")
                if s in "AB":
                    kit.grab_iron(b, 0.0, (wz[0] + wz[1]) / 2, 0.4, 0.06, vertical=True)
        arched_roof(b, -hl - 0.06, hl + 0.06, hw + 0.06, CUP_TOP, CUP_RISE)
        # grab irons along the cupola roof's eaves
        for sx in (-1, 1):
            x = sx * (hw - 0.05)
            z = roof_z(x, hw + 0.06, CUP_TOP, CUP_RISE)
            kit.bar(b, [(x, -0.5, z), (x, -0.47, z + 0.06), (x, 0.47, z + 0.06), (x, 0.5, z)], 0.0125, "grab", segs=6)
        # the cupola's room and its seats
        inner_box(b, (-hw + 0.05, -hl + 0.05, RIDGE + 0.01), (hw - 0.05, hl - 0.05, CUP_TOP - ROOF_T - 0.01), "under",
                  mats={"D": "gap"})
        for sx in (-1, 1):
            xa, xb = sorted((sx * (hw - 0.1), sx * (hw - 0.62)))
            b.box((xa, -0.6, RIDGE + 0.01), (xb, 0.6, RIDGE + 0.12), "wood")            # the seat
            xa, xb = sorted((sx * 0.25, sx * 0.4))
            b.box((xa, -0.55, RIDGE + 0.01), (xb, 0.55, RIDGE + 0.35), "frame")         # its back
        b.box((-0.2, -hl + 0.06, RIDGE + 0.01), (0.2, -hl + 0.3, RIDGE + 0.2), "frame")  # a lamp box
        # the radio's whip antenna on its base on the cupola roof
        zr = roof_z(0.55, hw + 0.06, CUP_TOP, CUP_RISE)
        with b.at((0.55, 0.45, zr - 0.01)):
            b.cyl(0.06, 0.06, "frame", segs=10)
            b.cyl(0.012, 0.6, "steel", segs=6, r_top=0.005)


def cabin(b):
    """What is seen through the windows: the room's walls, lockers at the A end, benches down the
    sides, the conductor's desk, the stove under the smokejack, a water cooler, a bunk."""
    hw, hl = W / 2 - WALL_T, BODY / 2 - WALL_T
    zc = EAVE - ROOF_T - 0.01
    inner_box(b, (-hw, -hl, FLOOR), (hw, hl, zc), "under", mats={"D": "gap"})
    for sx in (-1, 1):
        # tall lockers in the A end corners
        xa, xb = sorted((sx * hw, sx * (hw - 0.5)))
        b.box((xa, -hl, FLOOR), (xb, -hl + 0.55, FLOOR + 1.9), "frame")
        # a bench/locker under the A end window, a padded top
        b.box((xa, -hl + 0.6, FLOOR), (xb, -2.4, FLOOR + 0.45), "frame")
        b.box((xa, -hl + 0.6, FLOOR + 0.45), (xb, -2.4, FLOOR + 0.52), "wood")
    # the bunk on the left under the cupola
    b.box((-hw, -2.2, FLOOR), (-hw + 0.7, 0.2, FLOOR + 0.5), "frame")
    b.box((-hw, -2.2, FLOOR + 0.5), (-hw + 0.7, 0.2, FLOOR + 0.62), "wood")
    # the conductor's desk under the right side's middle window, a chair, a shelf over it
    b.box((hw - 0.6, 0.85, FLOOR), (hw, 1.85, FLOOR + 0.78), "frame")
    b.box((hw - 0.66, 0.8, FLOOR + 0.78), (hw, 1.9, FLOOR + 0.82), "wood")
    b.box((hw - 1.05, 1.15, FLOOR), (hw - 0.7, 1.55, FLOOR + 0.48), "wood")
    b.box((hw - 1.05, 1.15, FLOOR + 0.48), (hw - 0.98, 1.55, FLOOR + 0.95), "wood")
    b.box((hw - 0.3, 0.85, 3.2), (hw, 1.85, 3.25), "wood")
    # the stove under the smokejack, its pipe to the roof, a coal box
    with b.at((-0.85, 2.3, FLOOR)):
        b.cyl(0.26, 0.08, "under", segs=14)
        with b.at((0, 0, 0.08)):
            b.cyl(0.24, 0.7, "steel", segs=14)
        with b.at((0, 0, 0.78)):
            b.cyl(0.26, 0.06, "under", segs=14)
            b.cyl(0.075, zc - FLOOR - 0.78, "under", segs=10, caps="")
    b.box((-hw, 2.75, FLOOR), (-hw + 0.5, 3.25, FLOOR + 0.6), "wood")
    # benches along both sides toward the B end, a water cooler in the corner
    for sx in (-1, 1):
        xa, xb = sorted((sx * hw, sx * (hw - 0.5)))
        ya = 3.0 if sx > 0 else 3.4
        b.box((xa, ya, FLOOR), (xb, hl - 0.05, FLOOR + 0.45), "frame")
        b.box((xa, ya, FLOOR + 0.45), (xb, hl - 0.05, FLOOR + 0.52), "wood")
    with b.at((hw - 0.25, hl - 0.3, FLOOR + 0.52)):
        b.cyl(0.16, 0.55, "steel", segs=10)


def underneath(b, trucks):
    """The frame and brake gear, the battery box and the stove's oil tank."""
    kit.underframe(b, L, trucks, W, sill_z=(0.62, UNDER), deck_z=UNDER)
    # the body's underside between the side sills
    b.face([(-W / 2, BODY / 2, UNDER), (W / 2, BODY / 2, UNDER), (W / 2, -BODY / 2, UNDER), (-W / 2, -BODY / 2, UNDER)],
           "under")
    # battery box on the right, its lid and hinges
    b.box((1.0, -1.0, 0.66), (1.42, 0.3, UNDER), "under")
    b.box((1.42, -0.98, 0.98), (1.45, 0.28, 1.02), "frame")
    for y in (-0.7, 0.0):
        b.box((1.42, y - 0.05, 0.7), (1.45, y + 0.05, 0.98), "frame")
    for y in (-0.95, 0.25):
        b.box((0.9, y - 0.02, 0.62), (1.0, y + 0.02, UNDER), "under")
    # the oil tank for the stove on the left, on straps
    with b.at((-1.0, 2.45, 0.84), rot=(90, 0, 0)):
        b.cyl(0.2, 0.8, "under", segs=16)
    for y in (2.3, 1.8):
        kit.bar(b, [(-1.2, y, UNDER), (-1.2, y, 0.7), (-0.95, y, 0.58), (-0.7, y, 0.7), (-0.7, y, UNDER)], 0.012,
                "frame", segs=4)


def build():
    _window[0] = 0
    b = TrainBuilder("cgTrainCaboose")
    kit.materials(b, dict(title="Caboose", rust=0.75, extra={"glass": GLASS}))
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        end_wall(b, e)
        platform(b, e)
    roof(b)
    cupola(b)
    cabin(b)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    underneath(b, trucks)
    windows = _window[0]
    # colliders: the body, the platforms and their railings, the cupola, the running board, the
    # frame and couplers under it
    hw = W / 2
    b.collider((-hw - 0.02, -BODY / 2, SILL), (hw + 0.02, BODY / 2, EAVE + 0.06))
    for sy in (-1, 1):
        ya, yb = sorted((sy * BODY / 2, sy * L / 2))
        b.collider((-hw, ya, FLOOR - 0.2), (hw, yb, FLOOR + 0.03))
        yr = sy * (L / 2 - 0.06)
        b.collider((-hw, yr - 0.03, FLOOR + 0.03), (hw, yr + 0.03, FLOOR + 1.04))
    b.collider((-CUP_W / 2, CUP_Y - CUP_L / 2, EAVE), (CUP_W / 2, CUP_Y + CUP_L / 2, CUP_TOP + CUP_RISE))
    b.collider((-WALK_W / 2, -BODY / 2 - ROOF_END, EAVE), (WALK_W / 2, BODY / 2 + ROOF_END, WALK_Z))
    b.collider((-0.3, -L / 2 - 0.7, 0.62), (0.3, L / 2 + 0.7, UNDER))
    # the livery: the flat side under the windows, clear of the corner grab irons
    x0 = PLAT + 0.1
    kit.describe(b, L, W + 0.14, 4.8, trucks,
                 livery=dict(x=(x0, L - x0), z=(SILL + 0.14, WIN_Z[0] - 0.1)),
                 kind="caboose", palette="caboose", windows=windows, deck=WALK_Z, wrecks=("derailed",), loot=True)
    return b
