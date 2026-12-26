"""The trucks (bogies) the cars ride on, a model of their own that the bundle sets under each car
at its truck centres (trains/kit.py: describe), and lays about loose by a wreck.

- freight: a three-piece freight truck: two wheelsets on roller bearings, cast side frames with a
  spring nest in the middle window, the bolster across them carrying the centre plate the car
  sits on, brake beams with shoes on the wheels.
- switcher: an AAR type A locomotive truck: 40 in wheels 8 ft apart, journal boxes in the pedestals of
  one cast frame with coil springs on them, an elliptic leaf spring under each end of the bolster,
  a traction motor on each axle, clasp brake shoes outside the wheels, sanding pipes.

Origin: the truck's centre on the top of the rails; axles along x; the rails are kit.GAUGE apart.
The car's body sits on the centre plate at CENTRE_Z (freight) / the bolster top (switcher).
"""
import math

from trains import kit
from trains.kit import TrainBuilder

VIEWS = ((-40, 14, 50), (130, 18, 50))
LOOK = ((-40, 14), (-90, 0), (0, 0), (-30, 60))
CENTRE_Z = {"freight": 0.86, "switcher": 1.02}

SPECS = {
    "freight": dict(r=kit.WHEEL_R, base=1.78, frame_x=1.16, frame_t=0.2, frame_h=(0.12, 0.74), motor=False,
                    title="Freight truck"),
    "switcher": dict(r=0.508, base=2.44, frame_x=1.2, frame_t=0.22, frame_h=(0.18, 0.92), motor=True,
                     title="Switcher truck"),
}


def wheel(b, side, y, r, mat="steel"):
    """A wheel on its axle at x = side * GAUGE / 2: a coned tread on the rail, the flange inside it,
    a dished plate to the hub. Built about local z (outward), turned onto x."""
    g = kit.GAUGE / 2
    with b.at((side * g, y, r), rot=(0, 90 * side, 0)):
        # local z points away from the track's centre on both sides
        prof = [(0.0, -0.1), (0.1, -0.1), (r - 0.08, -0.085), (r + 0.035, -0.08), (r + 0.035, -0.06),
                (r + 0.005, -0.045), (r, -0.03), (r - 0.012, 0.075), (r - 0.05, 0.075), (r - 0.07, 0.06),
                (0.22, 0.0), (0.13, 0.025), (0.11, 0.07), (0.0, 0.07)]
        b.lathe(prof, mat, segs=28, hard=35)


def bearing(b, side, y, r, frame_x):
    """The roller bearing on the end of the axle, its adapter under the side frame's jaw."""
    with b.at((side * (kit.GAUGE / 2 + 0.06), y, r), rot=(0, 90 * side, 0)):
        b.cyl(0.085, frame_x - kit.GAUGE / 2 + 0.05, "under", segs=14)
    x = side * (frame_x + 0.13)
    with b.at((x, y, r), rot=(0, 90 * side, 0)):
        b.cyl(0.075, 0.04, "steel", segs=14)   # the end cap and its bolts
        for k in range(3):
            a = math.radians(30 + 120 * k)
            with b.at((math.cos(a) * 0.045, math.sin(a) * 0.045, 0.04)):
                b.cyl(0.012, 0.018, "steel", segs=6)


def side_frame(b, side, s):
    """A cast side frame: the top member over both bearings, the sloping tension member under the
    window, the columns either side of it, pedestal jaws round each bearing."""
    x0 = side * s["frame_x"] - s["frame_t"] / 2
    x1 = x0 + s["frame_t"]
    r, base = s["r"], s["base"]
    hy = base / 2
    zt = r + 0.3 if s["motor"] else r + 0.24
    zb = s["frame_h"][0] + 0.12
    win = 0.42  # half the window's length
    # top member: a flat-topped beam, thinner over the jaws, from jaw to jaw
    # top member: low over the jaws, rising to the columns either side of the window
    top = [(-hy - 0.26, r + 0.1), (-hy + 0.18, r + 0.1), (-win - 0.1, zt - 0.17), (win + 0.1, zt - 0.17),
           (hy - 0.18, r + 0.1), (hy + 0.26, r + 0.1), (hy + 0.3, r + 0.2), (hy + 0.1, r + 0.24),
           (win + 0.12, zt), (-win - 0.12, zt), (-hy - 0.1, r + 0.24), (-hy - 0.3, r + 0.2)]
    b.extrude(top, x0, x1, "under")
    # tension member: from under each jaw down to the bottom of the window
    for sy in (-1, 1):
        y_j = sy * (hy - 0.18)
        y_w = sy * (win + 0.1)
        pts = [(y_j, r - 0.02), (y_w, zb), (y_w, zb + 0.13), (y_j, r + 0.12)]
        if sy > 0:  # counter-clockwise seen from +x
            pts.reverse()
        b.extrude(pts, x0 + 0.02, x1 - 0.02, "under")
        # the column beside the window
        b.box((min(x0, x1), sy * win - 0.06 if sy > 0 else sy * win - 0.04, zb),
              (max(x0, x1), sy * win + 0.04 if sy > 0 else sy * win + 0.06, zt - 0.18), "under")
        # pedestal jaws round the bearing: two legs and a cap
        for dy in (-0.13, 0.13):
            b.box((x0 - 0.01, sy * hy + dy - 0.03, r - 0.11), (x1 + 0.01, sy * hy + dy + 0.03, r + 0.12), "under")
    # the bottom of the window (the spring seat)
    b.box((x0, -win - 0.1, zb - 0.02), (x1, win + 0.1, zb + 0.06), "under")
    if not s["motor"]:
        # the spring nest in the window: a row of coils from the seat to the bolster's end
        z0, z1 = zb + 0.06, zb + 0.06 + 0.24
        for k in range(4):
            yy = -win + 0.1 + k * (2 * win - 0.2) / 3
            coil(b, side * s["frame_x"], yy, z0, z1, 0.07, 0.016, turns=4)


def coil(b, x, y, z0, z1, rad, wire, turns=4, segs=10):
    n = turns * segs
    pts = [(x + rad * math.cos(2 * math.pi * k / segs), y + rad * math.sin(2 * math.pi * k / segs), z0 + (z1 - z0) * k / n)
           for k in range(n + 1)]
    b.tube(pts, wire, "steel", segs=5)


def bolster(b, s):
    """The bolster across the truck, its ends in the side frames' windows; the centre plate on top
    and a side bearing either side of it."""
    fx = s["frame_x"] + s["frame_t"] / 2 - 0.02
    zb = s["frame_h"][0] + 0.12 + 0.3
    zt = CENTRE_Z["freight"] - 0.06
    prof = [(-0.2, zb + 0.06), (0.2, zb + 0.06), (0.24, zt), (-0.24, zt)]
    with b.at((0, 0, 0)):
        b.extrude(prof, -fx, fx, "under")
    b.box((-fx + 0.01, -0.2, zb - 0.02), (fx - 0.01, 0.2, zb + 0.06), "under")
    with b.at((0, 0, zt)):
        b.cyl(0.2, 0.06, "under", segs=20)  # the centre plate the body's bowl sits on
    for sx in (-1, 1):
        b.box((sx * 0.62 - 0.1, -0.12, zt), (sx * 0.62 + 0.1, 0.12, zt + 0.05), "steel")


def brake_beam(b, y, r, lean):
    """A brake beam across the truck inside a pair of wheels: the beam, a shoe on each wheel."""
    z = r - 0.04
    b.box((-kit.GAUGE / 2 + 0.05, y - 0.04, z - 0.05), (kit.GAUGE / 2 - 0.05, y + 0.04, z + 0.05), "under")
    for sx in (-1, 1):
        # the head and its shoe on the tread
        x = sx * kit.GAUGE / 2
        b.box((x - 0.08, y - 0.07, z - 0.18), (x + 0.08, y + 0.05 * lean, z + 0.18), "under")
    b.box((-0.04, y - 0.2 * lean - 0.03, z - 0.03), (0.04, y + 0.03, z + 0.03), "frame")  # strut toward the lever


def motor(b, y, r, sy):
    """A traction motor hung between the axle and the transom (switcher): the motor's barrel, its
    gear case over the gear on one end of the axle, the nose lug resting on the transom."""
    with b.at((0, y + sy * 0.28, r - 0.02), rot=(0, 90, 0)):
        with b.at((0, 0, -0.62)):
            b.cyl(0.34, 1.24, "under", segs=20)
        for z in (-0.5, 0.42):  # bands round the frame
            with b.at((0, 0, z)):
                b.cyl(0.352, 0.08, "frame", segs=20, caps="")
    # the gear case: a slab round the axle's gear between the wheel and the motor
    ya, yb = sorted((y - sy * 0.26, y + sy * 0.5))
    prof = [(ya, 0.16), (yb, 0.22), (yb, r + 0.24), (ya, r + 0.2)]  # (y, z), counter-clockwise from +x
    if sy < 0:
        prof = [(ya, 0.22), (yb, 0.16), (yb, r + 0.2), (ya, r + 0.24)]
    b.extrude(prof, -0.79, -0.63, "under")
    # the nose lug from the motor's back onto the transom
    ya, yb = sorted((y + sy * 0.5, y + sy * 0.86))
    b.box((-0.18, ya, r + 0.12), (0.18, yb, r + 0.3), "under")


def switcher_frame(b, side, s):
    """One side of an AAR type A switcher truck frame (the two sides are cast in one with the
    transoms): a straight top chord the full length, pedestal jaws round each journal box with a
    tie bar under it, the journal box with its lid and two coil springs on it under the chord,
    the bolster window between columns in the middle with an elliptic leaf spring in it, sloping
    tension members from the pedestals down to the window."""
    r, hy = s["r"], s["base"] / 2
    fx, ft = side * s["frame_x"], s["frame_t"]
    x0, x1 = fx - ft / 2, fx + ft / 2
    E = hy + 0.6
    zc0, zc1 = 0.86, 1.0      # the top chord
    win = 0.46                # the bolster window's half length
    # top chord: (y, z) counter-clockwise seen from +x, its ends tapered down
    b.extrude([(-E, 0.9), (-E + 0.14, zc0), (E - 0.14, zc0), (E, 0.9), (E, 0.97), (E - 0.08, zc1), (-E + 0.08, zc1),
               (-E, 0.97)], x0, x1, "under")
    # a raised rib along the chord's outer face
    xr0, xr1 = (x1, x1 + 0.025) if side > 0 else (x0 - 0.025, x0)
    b.box((xr0, -E + 0.15, 0.91), (xr1, E - 0.15, 0.95), "under")
    for sy in (-1, 1):
        yb = sy * hy
        # pedestal jaws: two legs and the tie bar under the box
        for dy in (-0.23, 0.23):
            b.box((x0 - 0.01, yb + dy - 0.04, 0.27), (x1 + 0.01, yb + dy + 0.04, zc0), "under", skip="T")
        b.box((x0 - 0.02, yb - 0.29, 0.21), (x1 + 0.02, yb + 0.29, 0.27), "under")
        journal_box(b, side, yb, r, fx)
        for dy in (-0.1, 0.1):
            coil(b, fx, yb + dy, r + 0.15, zc0, 0.06, 0.016, turns=4)
        # tension member: from the inner pedestal leg down to the window's foot
        ya, yw = sy * (hy - 0.27), sy * (win + 0.1)
        pts = [(yw, 0.3), (ya, 0.5), (ya, 0.66), (yw, 0.45)]
        if sy < 0:
            pts = [(ya, 0.5), (yw, 0.3), (yw, 0.45), (ya, 0.66)]
        b.extrude(pts, x0 + 0.02, x1 - 0.02, "under")
        # the column beside the window
        ca, cb = sorted((sy * win, sy * (win + 0.1)))
        b.box((x0, ca, 0.28), (x1, cb, zc0), "under", skip="T")
    # the window's foot (spring seat) and the leaf spring standing on it
    b.box((x0, -win - 0.1, 0.27), (x1, win + 0.1, 0.36), "under")
    leaf_spring(b, fx, 0.36, 0.68, win - 0.04)
    # a brake cylinder on the frame's outer face, one per side (diagonally opposite)
    yc = side * 0.72
    xo = x1 + 0.12 if side > 0 else x0 - 0.12
    with b.at((xo, yc - 0.16, 0.7), rot=(-90, 0, 0)):
        b.cyl(0.1, 0.24, "under", segs=14)
        with b.at((0, 0, 0.24)):
            b.cyl(0.03, 0.14, "steel", segs=8)
    xa, xb = sorted((xo, x1 if side > 0 else x0))
    b.box((xa, yc - 0.12, 0.62), (xb, yc + 0.05, 0.78), "under")


def journal_box(b, side, y, r, fx):
    """A journal box on the end of the axle, in the pedestal: the box, its hinged lid on the
    outside, ribs, the spring seat wings on top."""
    xa, xb = sorted((side * (kit.GAUGE / 2 + 0.12), fx + side * 0.14))
    b.box((xa, y - 0.18, r - 0.18), (xb, y + 0.18, r + 0.13), "under")
    b.box((xa, y - 0.2, r + 0.1), (xb, y + 0.2, r + 0.15), "under")              # the spring seat
    xo = xb if side > 0 else xa
    la, lb = sorted((xo, xo + side * 0.03))
    b.box((la, y - 0.15, r - 0.15), (lb, y + 0.15, r + 0.08), "under")           # the lid
    hz = r + 0.1
    with b.at((xo + side * 0.03, y, hz), rot=(-90, 0, 0)):
        with b.at((0, 0, -0.08)):
            b.cyl(0.02, 0.16, "under", segs=8)                                  # its hinge
    for dy in (-0.09, 0.09):
        ra, rb = sorted((xo + side * 0.03, xo + side * 0.045))
        b.box((ra, y + dy - 0.015, r - 0.13), (rb, y + dy + 0.015, r + 0.04), "under")


def leaf_spring(b, x, z0, z1, half):
    """An elliptic leaf spring: two stacks of leaves, longest at the middle, a band round both."""
    zm = (z0 + z1) / 2
    n = 4
    t = (zm - z0 - 0.02) / n
    for k in range(n):
        h = half * (1 - 0.2 * k)
        b.box((x - 0.08, -h, zm - 0.012 - t * (k + 1)), (x + 0.08, h, zm - 0.012 - t * k), "steel")
        b.box((x - 0.08, -h, zm + 0.012 + t * k), (x + 0.08, h, zm + 0.012 + t * (k + 1)), "steel")
    b.box((x - 0.1, -0.06, z0 + 0.02), (x + 0.1, 0.06, z1 - 0.02), "under")       # the band
    for sy in (-1, 1):  # the leaves' eyes joined at the ends
        b.box((x - 0.06, sy * half - 0.04, zm - 0.03), (x + 0.06, sy * half + 0.04, zm + 0.03), "under")


def switcher_rest(b, s):
    """What a switcher truck carries besides its side frames: transoms tying them, the bolster on
    the leaf springs with the centre plate, the motors, clasp brake shoes outside the wheels on
    beams, sanding pipes to the rail."""
    r, hy, fx = s["r"], s["base"] / 2, s["frame_x"]
    xi = fx - s["frame_t"] / 2
    for sy in (-1, 1):
        ya, yb = sorted((sy * 0.34, sy * 0.46))
        b.box((-xi, ya, 0.58), (xi, yb, 0.88), "under")                               # transom
        # the brake beam outside each pair of wheels, a shoe on each tread, hangers from the chord
        yo = sy * (hy + r + 0.05)
        b.box((-kit.GAUGE / 2 - 0.02, yo - 0.03, r - 0.04), (kit.GAUGE / 2 + 0.02, yo + 0.03, r + 0.04), "under")
        for sx in (-1, 1):
            x = sx * kit.GAUGE / 2
            sa, sb = sorted((yo, yo - sy * 0.06))
            b.box((x - 0.07, sa, r - 0.2), (x + 0.07, sb, r + 0.2), "under")         # the shoe
            kit.bar(b, [(sx * (xi - 0.02), yo + sy * 0.04, 0.9), (sx * (kit.GAUGE / 2 + 0.06), yo + sy * 0.04, r + 0.15)],
                    0.02, "under", segs=6)
            # sand pipe from the frame down to the rail ahead of the wheel
            kit.bar(b, [(sx * (xi + 0.02), sy * (hy + 0.66), 0.9), (sx * (kit.GAUGE / 2 + 0.02), sy * (hy + 0.66), 0.3),
                        (sx * kit.GAUGE / 2, sy * (hy + r - 0.02), 0.07)], 0.018, "frame", segs=6)
    # the bolster: its ends on the leaf springs inside the frames, the middle raised to the plate
    zc = CENTRE_Z["switcher"]
    b.box((-fx - 0.06, -0.3, 0.68), (fx + 0.06, 0.3, 0.84), "under")
    prof = [(-0.3, 0.84), (0.3, 0.84), (0.26, zc - 0.05), (-0.26, zc - 0.05)]
    b.extrude(prof, -0.88, 0.88, "under")
    with b.at((0, 0, zc - 0.05)):
        b.cyl(0.24, 0.05, "under", segs=20)                                             # centre plate
    for sx in (-1, 1):
        b.box((sx * 0.62 - 0.1, -0.12, zc - 0.05), (sx * 0.62 + 0.1, 0.12, zc - 0.01), "steel")  # side bearings


def build(variant="freight"):
    s = SPECS[variant]
    name = "cgTrainTruck" if variant == "freight" else "cgTrainTruckSwitcher"
    b = TrainBuilder(name)
    kit.materials(b, dict(title=s["title"], wear=1.0))
    r, hy = s["r"], s["base"] / 2
    for y in (-hy, hy):
        for side in (-1, 1):
            wheel(b, side, y, r)
            if not s["motor"]:
                bearing(b, side, y, r, s["frame_x"])
        with b.at((-kit.GAUGE / 2 + 0.05, y, r), rot=(0, 90, 0)):
            b.cyl(0.09, kit.GAUGE - 0.1, "steel", segs=12)   # the axle between the wheels
    if s["motor"]:
        # AAR type A: one cast frame, journal boxes in pedestals, coils on the boxes, leaf springs
        # under the bolster, a motor on each axle, clasp brakes outside the wheels
        for side in (-1, 1):
            switcher_frame(b, side, s)
        switcher_rest(b, s)
        for y, sy in ((-hy, 1), (hy, -1)):
            motor(b, y, r, sy)
        b.collider((-s["frame_x"] - 0.15, -hy - 0.6, 0.0), (s["frame_x"] + 0.15, hy + 0.6, CENTRE_Z["switcher"]))
    else:
        for side in (-1, 1):
            side_frame(b, side, s)
        bolster(b, s)
        brake_beam(b, -hy + r + 0.02, r, 1)
        brake_beam(b, hy - r - 0.02, r, -1)
        b.collider((-s["frame_x"] - 0.15, -hy - 0.5, 0.0), (s["frame_x"] + 0.15, hy + 0.5, CENTRE_Z["freight"]))
    b.car = dict(truck=variant, wheel_r=r, base=s["base"], centre_z=CENTRE_Z[variant])
    return b
