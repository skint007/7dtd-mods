"""A three-bay covered hopper of the modern round-sided "center flow" kind (grain, plastic pellets):
no through centre sill, the body itself is the beam. Curved side sheets bulge out and roll over
into a shallow arched roof; at each end the side sheet is cut back along the slope sheet, which
runs down from a short upright end panel to the end platform. Under the body, between the
trucks, three bays narrow down to their outlet gates, each with its operating shaft and capstans
out to both sides. On the roof a long trough hatch in four lids with a grated running board
either side of it and a lateral walk at each end. Corner posts, side and end ladders, end
platforms with crossover grating and hand rails, the hand brake on a bracket on the B end's slope
sheet with the air brake gear below it, E couplers on stub sills, sill steps, reflective strips,
a tack board and the consolidated stencil panel.

Real proportions (an ACF / Trinity 5,100-5,200 cu ft three-bay covered hopper: about 17.3 m over
the strikers, 3.2 m wide over the side sheets, 4.6 m to the roof walk, truck centres 13 m).
"""
import math

from trains import kit
from trains.kit import TrainBuilder, wall

L = 17.3            # over the strikers
W = 3.2             # over the side sheets at their widest
HL = L / 2
TRUCKS = 6.5        # truck centres at +-this
ZB = 1.34           # the body's bottom (top of the side sill's band)
SILL = (0.98, 1.36)  # side sill band
KNEE = 3.6          # where the slope sheet meets the short upright end panel
YE_TOP = HL - 0.12  # the upright end panel's face
YE_BOT = 6.9        # where the slope sheet meets the body's bottom
WALK = 4.62         # top of the roof walk (the deck)
PLAT = 1.36         # top of the end platforms' grating
GATE_Y = 0.6        # half the outlet's length along the car
BAYS = ((-5.0, -1.75, -3.45), (-1.75, 1.75, 0.0), (1.75, 5.0, 3.45))  # (y0, y1, outlet y)
OUT_Z = 0.52        # bottom of the bays (top of the outlet gates)

# the right half of the body's cross-section (x, z) from the side sill up over the roof to the
# crown: the side sheet bulging out to W / 2, rolling over into the arched roof
RING = [(1.50, ZB), (1.548, 1.64), (1.578, 1.95), (1.595, 2.3), (1.60, 2.65), (1.596, 3.0), (1.584, 3.3),
        (1.565, KNEE), (1.54, 3.85), (1.505, 4.05), (1.455, 4.17), (1.38, 4.27), (1.25, 4.345), (1.05, 4.40),
        (0.8, 4.435), (0.5, 4.458), (0.2, 4.468), (0.0, 4.47)]
CROWN = RING[-1][1]
SIDE_TOP = 10       # RING index where the side sheet ends (above it the roof)

VIEWS = ((-32, 9, 60), (148, 10, 60))
LOOK = ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50))


def ye(z):
    """How far the body reaches along y at height z (the end's outline seen from the side)."""
    if z >= KNEE:
        return YE_TOP
    return YE_BOT + (z - ZB) / (KNEE - ZB) * (YE_TOP - YE_BOT)


def ring_full():
    """The whole cross-section: up the right side, over the roof, down the left side."""
    return RING + [(-x, z) for x, z in reversed(RING[:-1])]


def newell(pts):
    n = [0.0, 0.0, 0.0]
    for i in range(len(pts)):
        a, c = pts[i], pts[(i + 1) % len(pts)]
        n[0] += (a[1] - c[1]) * (a[2] + c[2])
        n[1] += (a[2] - c[2]) * (a[0] + c[0])
        n[2] += (a[0] - c[0]) * (a[1] + c[1])
    return n


def poly(b, pts, mat, hint):
    """A flat polygon facing the way `hint` points (its winding chosen to match)."""
    n = newell(pts)
    if sum(n[i] * hint[i] for i in range(3)) < 0:
        pts = list(reversed(pts))
    b.face(pts, mat)


def shell(b, rows, mat):
    """A smooth sheet over a grid of points sharing their vertices: rows[i][j]; rows run up the
    cross-section, columns along +y (so each quad faces out of the body)."""
    flip = b._flipped()
    slot = b.slot(mat)
    verts = [[b.bm.verts.new(b._p(p)) for p in row] for row in rows]
    for i in range(len(rows) - 1):
        for j in range(len(rows[i]) - 1):
            vs = [verts[i][j], verts[i][j + 1], verts[i + 1][j + 1], verts[i + 1][j]]
            if flip:
                vs.reverse()
            f = b.bm.faces.new(vs)
            f.material_index = slot
            f.smooth = True
            f[b.texel] = 1.0


def body(b):
    """The shell (side sheets and roof, one smooth sheet), the slope sheets and upright end panels,
    the underside; the weld seams down the sides, the rib under the roof's edge, the side sheet's
    flanged edge along each slope."""
    ring = ring_full()
    stations = [-6.6 + 13.2 * k / 8 for k in range(9)]
    rows = []
    for x, z in ring:
        e = ye(z)
        rows.append([(x, y, z) for y in [-e] + stations + [e]])
    shell(b, rows, "paint")
    for sy in (-1, 1):
        # the upright end panel over the slope sheet
        up = [(x, sy * YE_TOP, z) for x, z in ring if z >= KNEE - 1e-6]
        poly(b, up, "paint", (0, sy, 0))
        # the slope sheet: the lower part of the cross-section laid on the sloped plane
        lo = [(x, sy * ye(z), z) for x, z in ring if z <= KNEE + 1e-6]
        poly(b, lo, "paint", (0, sy, 0.6))
        # stiffener angles across the upright end panel
        for z in (3.82, 4.12):
            hx = next(x for x, zz in reversed(RING) if zz <= z) - 0.06
            ya, yc = sorted((sy * YE_TOP, sy * (YE_TOP + 0.05)))
            b.box((-hx, ya, z - 0.04), (hx, yc, z + 0.03), "paint", skip="F" if sy > 0 else "B")
    poly(b, [(-1.5, -YE_BOT, ZB), (1.5, -YE_BOT, ZB), (1.5, YE_BOT, ZB), (-1.5, YE_BOT, ZB)], "under", (0, 0, -1))
    for sx in (-1, 1):
        side_pts = RING[:SIDE_TOP + 1]
        # weld seams down the side sheet
        for y in stations[1:-1]:
            kit.bar(b, [(sx * (x + 0.002), y, z) for x, z in side_pts], 0.011, "paint", segs=4)
        # the rib under the roof's edge
        xr, zr = RING[9]
        kit.bar(b, [(sx * (xr + 0.006), -YE_TOP, zr), (sx * (xr + 0.006), YE_TOP, zr)], 0.024, "paint", segs=6)
        # the side sheet's flanged edge along the slope sheet and up the end panel
        for sy in (-1, 1):
            edge = [(sx * (x + 0.004), sy * (ye(z) - 0.01), z) for x, z in RING[:SIDE_TOP + 1]]
            kit.bar(b, edge, 0.02, "paint", segs=5)


def bays(b):
    """The three bays under the body, narrowing from the side sills down to their outlets; an
    outlet gate under each with its operating shaft, capstans and pinion housings."""
    # the bay's sides drop nearly straight from the sill to a knuckle, then taper to the outlet;
    # its ends are single slope sheets from the body's bottom to the outlet
    tx, mx, mz, bx, by = 1.47, 1.40, 0.9, 0.6, GATE_Y
    t = (ZB - mz) / (ZB - OUT_Z)
    for y0, y1, o in BAYS:
        ya, yc = y0 + (o - by - y0) * t, y1 + (o + by - y1) * t
        for sx in (-1, 1):
            hint = (sx, 0, 0)
            poly(b, [(sx * tx, y0, ZB), (sx * tx, y1, ZB), (sx * mx, yc, mz), (sx * mx, ya, mz)], "paint", hint)
            poly(b, [(sx * mx, ya, mz), (sx * mx, yc, mz), (sx * bx, o + by, OUT_Z), (sx * bx, o - by, OUT_Z)],
                 "paint", hint)
        for sy, yt, ym, yb in ((-1, y0, ya, o - by), (1, y1, yc, o + by)):
            poly(b, [(-tx, yt, ZB), (tx, yt, ZB), (mx, ym, mz), (bx, yb, OUT_Z), (-bx, yb, OUT_Z), (-mx, ym, mz)],
                 "paint", (0, sy, 0))
        # a stiffener angle round the bay at the knuckle
        for sx in (-1, 1):
            kit.bar(b, [(sx * (mx + 0.01), ya + 0.02, mz), (sx * (mx + 0.01), yc - 0.02, mz)], 0.022, "paint", segs=5)
        gate(b, o)


def gate(b, o):
    g = OUT_Z
    gy = GATE_Y + 0.08
    # the gate's frame, its flange to the bay, the discharge spout under it
    b.box((-0.66, o - gy, g - 0.15), (0.66, o + gy, g + 0.01), "under")
    b.box((-0.7, o - gy - 0.04, g - 0.02), (0.7, o + gy + 0.04, g + 0.03), "under", skip="T")
    b.box((-0.44, o - gy + 0.16, g - 0.25), (0.44, o + gy - 0.16, g - 0.15), "under", skip="T")
    for sx in (-1, 1):
        b.box((sx * 0.44 - 0.02, o - gy + 0.16, g - 0.27), (sx * 0.44 + 0.02, o + gy - 0.16, g - 0.23), "frame")  # spout lip
    # the slide gate's rack along the frame and the operating shaft across the car
    ys = o + gy + 0.12
    zs = g - 0.07
    for x in (-0.45, 0.45):
        b.box((x - 0.04, o - gy, g - 0.17), (x + 0.04, o + gy, g - 0.14), "frame")
        b.box((x - 0.09, o + gy, g - 0.15), (x + 0.09, o + gy + 0.22, g + 0.01), "under")  # pinion housing
    kit.bar(b, [(-1.42, ys, zs), (1.42, ys, zs)], 0.035, "frame", segs=8)
    for sx in (-1, 1):
        # a bearing bracket hung off the bay's side, the capstan on the shaft's end
        b.box((sx * 1.05 - 0.03, ys - 0.06, zs - 0.05), (sx * 1.05 + 0.03, ys + 0.06, g + 0.42), "under")
        with b.at((sx * 1.32, ys, zs), rot=(0, 90 * sx, 0)):
            b.cyl(0.08, 0.16, "frame", segs=12)
            for k in range(4):
                with b.at((0, 0, 0), rot=(0, 0, 45 + 90 * k)):
                    b.box((0.07, -0.022, 0.05), (0.086, 0.022, 0.11), "gap")
        # the gate's lock and seal tab beside the capstan
        b.box((sx * 0.72, ys - 0.05, g - 0.1), (sx * 0.72 + sx * 0.08, ys + 0.05, g - 0.04), "grab")


def underframe(b):
    """Stub centre sills from the end sills back past the bolsters, the body bolsters on the
    trucks' centre plates, the side sills the full length, the train line along the left sill."""
    for sy in (-1, 1):
        def yy(a, c):
            return (min(sy * a, sy * c), max(sy * a, sy * c))
        y0, y1 = yy(5.7, HL - 0.14)
        b.box((-0.28, y0, 0.86), (0.28, y1, ZB), "under")                      # stub sill
        y0, y1 = yy(7.7, HL - 0.14)
        b.box((-0.24, y0, 0.66), (0.24, y1, 0.86), "under")                    # draft gear pocket
        y0, y1 = yy(TRUCKS - 0.22, TRUCKS + 0.22)
        b.box((-0.45, y0, 0.86), (0.45, y1, 1.0), "under", skip="T")           # bolster centre
        b.box((-1.45, y0, 1.0), (1.45, y1, ZB), "under", skip="T")             # bolster arms
        with b.at((0, sy * TRUCKS, 0.86)):
            b.cyl(0.2, 0.04, "frame", segs=16)                                 # centre bowl
        for sx in (-1, 1):
            # bolster's diagonal braces up into the body
            kit.bar(b, [(sx * 0.45, sy * (TRUCKS + 0.15), 0.95), (sx * 1.4, sy * (TRUCKS + 0.15), 1.25)], 0.03,
                    "under", segs=6)
    for sx in (-1, 1):
        x0, x1 = (1.44, 1.60) if sx > 0 else (-1.60, -1.44)
        b.box((x0, -HL, SILL[0]), (x1, HL, SILL[1]), "paint")
        lx0, lx1 = (1.58, 1.625) if sx > 0 else (-1.625, -1.58)
        b.box((lx0, -HL, SILL[0] - 0.02), (lx1, HL, SILL[0] + 0.035), "paint")  # the sill's bottom lip
    # train line and a brake rod along under the sills
    kit.bar(b, [(-1.52, -HL + 0.3, 0.93), (-1.52, HL - 0.3, 0.93)], 0.022, "frame", segs=6)
    kit.bar(b, [(1.5, -5.4, 0.94), (1.5, 5.4, 0.94)], 0.018, "frame", segs=6)


def roof(b):
    """The trough hatch along the roof in four lids, grated running boards either side on
    brackets, a lateral walk at each end."""
    hy = 7.95
    b.box((-0.32, -hy, 4.38), (0.32, hy, 4.56), "paint", skip="D")             # the coaming
    n = 4
    gap = 0.06
    seg = (2 * hy - gap * (n - 1)) / n
    for k in range(n):
        y0 = -hy + k * (seg + gap)
        y1 = y0 + seg
        b.box((-0.37, y0, 4.555), (0.37, y1, 4.6), "paint")                    # the lid
        for j in range(5):                                                     # its stiffening ribs
            y = y0 + 0.3 + (seg - 0.6) * j / 4
            b.box((-0.3, y - 0.03, 4.6), (0.3, y + 0.03, 4.625), "paint", skip="D")
        for f in (0.2, 0.8):                                                   # hinges on the left
            y = y0 + seg * f
            with b.at((-0.38, y - 0.09, 4.57), rot=(-90, 0, 0)):
                b.cyl(0.022, 0.18, "frame", segs=8)
        for f in (0.12, 0.37, 0.63, 0.88):                                     # latches on the right
            y = y0 + seg * f
            b.box((0.36, y - 0.04, 4.5), (0.42, y + 0.04, 4.6), "frame")
            kit.bar(b, [(0.42, y - 0.06, 4.59), (0.47, y - 0.06, 4.59), (0.47, y + 0.06, 4.59), (0.42, y + 0.06, 4.59)],
                    0.01, "frame", segs=5)
    # running boards on brackets
    for sx in (-1, 1):
        x0, x1 = sorted((sx * 0.52, sx * 1.0))
        kit.end_platform_grating(b, x0, x1, -8.0, 8.0, WALK, bars=6)
        y = -7.8
        while y < 7.9:
            b.box((x0, y - 0.012, WALK - 0.03), (x1, y + 0.012, WALK - 0.004), "frame")
            y += 0.35
        for k in range(13):
            y = -7.7 + 15.4 * k / 12
            for x, zr in ((sx * 0.97, 4.38), (sx * 0.55, 4.44)):
                b.box((x - 0.02, y - 0.025, zr), (x + 0.02, y + 0.025, WALK - 0.035), "frame")
    # lateral walks at the ends, out to the ladders at the corners
    for sy in (-1, 1):
        y0, y1 = sorted((sy * 8.03, sy * 8.45))
        kit.end_platform_grating(b, -1.3, 1.3, y0, y1, WALK, bars=22)
        for x in (-1.22, -0.6, 0.6, 1.22):
            zr = 4.28 if abs(x) > 1 else 4.43
            b.box((x - 0.02, y0 + 0.05, zr), (x + 0.02, y1 - 0.05, WALK - 0.035), "frame")


def side(b, s):
    """One side: reflective strips on the sill, the side ladders at both ends, sill steps, the
    tack board and the consolidated stencil panel standing off the sheet."""
    with wall(b, s, W, L):
        kit.reflectors(b, L - 0.6, SILL[0] + 0.07, n=10, size=(0.1, 0.32))
        for sx in (-1, 1):
            # the side ladder at the corner: stiles from the sill to the roof's edge, rungs between
            xa, xc = sx * (HL - 0.12), sx * (HL - 0.56)
            for x in (xa, xc):
                b.box((x - 0.025, -0.085, SILL[1]), (x + 0.025, -0.06, 4.12), "grab")
                b.box((x - 0.025, -0.06, SILL[1]), (x + 0.025, 0.0, SILL[1] + 0.05), "grab")       # foot
                b.box((x - 0.025, -0.06, 3.98), (x + 0.025, 0.09, 4.03), "grab")                    # top bracket
            for k in range(7):
                z = 1.62 + (3.95 - 1.62) * k / 6
                kit.bar(b, [(xc, -0.072, z), (xa, -0.072, z)], 0.0125, "grab", segs=6)
            kit.sill_step(b, sx * (HL - 0.34), SILL[0])
        # tack board and the consolidated stencil panel on stand-offs
        for x0, x1, z0, z1 in ((6.95, 7.35, 2.2, 2.6), (-7.3, -6.9, 2.25, 2.6)):
            b.box((x0, -0.025, z0), (x1, -0.012, z1), "white")
            for x in (x0 + 0.06, x1 - 0.06):
                b.box((x - 0.015, -0.012, z0 + 0.05), (x + 0.015, 0.03, z1 - 0.05), "frame", skip="B")


def end(b, e):
    """An end: end sill and coupler, the platform with its crossover grating, corner posts and
    hand rails, the end ladder on the right; on the B end the hand brake on a bracket off the
    slope sheet and the air brake gear on the platform under it."""
    with wall(b, e, W, L):
        def d(z):  # how far in from the end face the body is at height z
            return HL - ye(z)
        hw = 1.5
        # end sill under the platform, the coupler out of it
        b.box((-hw, 0.0, 0.96), (hw, 0.16, PLAT - 0.04), "under")
        kit.reflectors(b, 2.6, 1.02, n=2, size=(0.1, 0.3))
        with b.at((0, 0.0, 0)):
            kit.coupler(b)
        # the platform: grating from the slope sheet's foot out to the end sill, on two angles
        kit.end_platform_grating(b, -1.46, 1.46, 0.02, d(ZB) - 0.25, PLAT, bars=16)
        for y in (0.6, 1.25):
            b.box((-1.46, y - 0.04, PLAT - 0.12), (1.46, y + 0.04, PLAT - 0.035), "under")
        # corner posts from the platform to under the roof's edge
        for sx in (-1, 1):
            x = sx * 1.47
            b.box((x - 0.04, 0.04, PLAT - 0.04), (x + 0.04, 0.12, 4.02), "paint")
            # hand rail across the platform's outer edge, leaving the middle open for the coupler
            kit.hand_rail(b, [(x, 0.06, 2.25), (sx * 0.55, 0.06, 2.25), (sx * 0.55, 0.06, PLAT)],
                          posts=[], r=0.018)
            kit.bar(b, [(x, 0.06, 1.8), (sx * 0.55, 0.06, 1.8)], 0.016, "grab", segs=6)
        # end ladder on the right: stiles off the platform up to the end panel
        xs = (0.92, 1.36)
        for x in xs:
            b.box((x - 0.025, 0.0, PLAT), (x + 0.025, 0.03, 4.12), "grab")
            b.box((x - 0.025, 0.03, 3.98), (x + 0.025, 0.13, 4.03), "grab")
        for k in range(7):
            z = 1.62 + (3.95 - 1.62) * k / 6
            kit.bar(b, [(xs[0], 0.015, z), (xs[1], 0.015, z)], 0.0125, "grab", segs=6)
        # a grab iron on the upright end panel for stepping onto the roof
        with b.at((0, 0.12, 0)):
            kit.grab_iron(b, -0.6, 4.2, 0.5, 0.07)
        if e == "B":
            bx, bz = -0.75, 2.85
            # the bracket off the slope sheet the hand brake hangs on
            prof = [(0.3, 2.15), (d(2.15) + 0.03, 2.15), (d(3.2) + 0.03, 3.2), (0.3, 3.2)]
            b.extrude(prof, bx - 0.17, bx + 0.17, "paint")
            with b.at((0, 0.3, 0)):
                kit.brake_wheel(b, bx, bz, standoff=0.2)
            kit.bar(b, [(bx, 0.26, 2.33), (bx + 0.05, 0.55, 1.8), (bx + 0.1, 0.9, PLAT + 0.04)], 0.012, "frame", segs=5)
            # the air brake gear on the platform at the slope's foot: reservoir, control valve,
            # brake cylinder, the pipes between them
            with b.at((0.0, 1.2, 1.58), rot=(0, 90, 0)):
                b.cyl(0.2, 0.82, "under", segs=16)
            b.box((-0.48, 1.05, PLAT + 0.02), (-0.12, 1.4, 1.74), "under")
            with b.at((-1.32, 1.22, 1.55), rot=(0, 90, 0)):
                b.cyl(0.16, 0.42, "under", segs=14)
            kit.bar(b, [(-0.9, 1.15, 1.55), (-0.62, 1.0, 1.55), (-0.48, 1.0, 1.55)], 0.016, "frame", segs=6)
            kit.bar(b, [(-0.12, 1.1, 1.6), (0.0, 1.0, 1.6)], 0.016, "frame", segs=6)
            kit.bar(b, [(-1.32, 1.3, 1.45), (-1.4, 1.5, PLAT - 0.06)], 0.02, "frame", segs=6)  # rod to the truck


def build():
    b = TrainBuilder("cgTrainHopper")
    kit.materials(b, dict(title="Covered hopper", rust=0.75))
    body(b)
    bays(b)
    underframe(b)
    roof(b)
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        end(b, e)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    # colliders: the body in steps following the slope sheets, the platforms, the roof walk and
    # the coaming, the outlets
    b.collider((-1.6, -YE_BOT, SILL[0]), (1.6, YE_BOT, 4.4))
    b.collider((-1.5, -YE_TOP, KNEE), (1.5, YE_TOP, 4.4))
    b.collider((-1.5, -7.6, 2.4), (1.5, 7.6, KNEE))
    b.collider((-1.5, -HL, SILL[0]), (1.5, HL, PLAT))
    b.collider((-1.0, -8.0, 4.4), (1.0, 8.0, WALK))
    for _, _, o in BAYS:
        b.collider((-0.55, o - 0.4, 0.45), (0.55, o + 0.4, ZB))
    kit.describe(b, L, W + 0.16, WALK, trucks, livery=dict(x=(1.85, L - 1.85), z=(1.45, 3.95)),
                 kind="hopper", palette="hopper", deck=WALK, wrecks=("tipped",), loot=False)
    return b
