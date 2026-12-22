"""Rail kit for the rail yard (cg_base_railyard): a semaphore signal, a water column, a colour-light
signal head for the gate gantry, the signal box's lever frame and a loose wheelset.

No labels and no art sheet: everything is paint and metal. The semaphore's and the water column's
arms reach out of their cell (to -x, the left of someone facing the front) with no collider there,
so they hang over the platform and the road without blocking them.
"""
import math

from cgarcade.build import Builder

from . import parts

VIEWS = ((-35, 12), (145, 14))


def materials(b):
    b.material("iron", kind="paint_metal", color=(0.05, 0.055, 0.05), rust=0.7)
    b.material("black", kind="paint_metal", color=(0.03, 0.03, 0.03), rust=0.35)
    b.material("red", kind="paint_metal", color=(0.55, 0.06, 0.04), rust=0.35)
    b.material("white", kind="paint_metal", color=(0.78, 0.78, 0.74), rust=0.35)
    b.material("yellow", kind="paint_metal", color=(0.78, 0.55, 0.06), rust=0.35)
    b.material("blue", kind="paint_metal", color=(0.07, 0.17, 0.42), rust=0.3)
    # half metallic: a fully metallic surface has little to reflect in the game and renders near black
    b.material("steel", kind="metal", color=(0.27, 0.26, 0.25), metal=0.45, rough=0.55, rust=0.75)
    b.material("bright", kind="metal", color=(0.66, 0.66, 0.66), metal=0.45, rough=0.3, rust=0.1)
    b.material("concrete", kind="plastic", color=(0.42, 0.41, 0.38), rough=0.95, dust=0.8, grime=0.8, scratch=0.2)


def bar(b, a, c, w, mat, segs=4):
    """A square-ish bar from a to c (an angle iron or a strap)."""
    b.tube([a, c], w, mat, segs)


# ---- the semaphore -------------------------------------------------------------------------------
def semaphore():
    """An upper-quadrant semaphore at stop: a tapered lattice mast on a concrete footing, the blade out to the left
    with its spectacle, the lamp behind the red glass, the mechanism case, a ladder up the back to a small platform,
    a finial on top."""
    b = Builder("cgRailSemaphoreModel")
    b.block = dict(dim=(1, 8, 1), title="Semaphore Signal", wear=1.2)
    materials(b)
    b.material("lens_red", kind="plastic", color=(0.75, 0.05, 0.03), rough=0.05, dust=0.4)
    b.material("lens_yellow", kind="plastic", color=(0.7, 0.42, 0.04), rough=0.05, dust=0.4)
    b.material("lens_green", kind="plastic", color=(0.05, 0.32, 0.2), rough=0.05, dust=0.4)

    b.box((-0.38, -0.38, 0), (0.38, 0.38, 0.28), "concrete", texel=0.6)
    top = 7.2
    for sx in (-1, 1):                                   # four angle legs, tapering from 0.26 to 0.12 off the middle
        for sy in (-1, 1):
            bar(b, (sx * 0.26, sy * 0.26, 0.28), (sx * 0.12, sy * 0.12, top), 0.028, "iron")
    n = 12
    for i in range(n):                                  # zigzag bracing on each face
        z0 = 0.28 + (top - 0.28) * i / n
        z1 = 0.28 + (top - 0.28) * (i + 1) / n
        w0 = 0.26 - 0.14 * i / n
        w1 = 0.26 - 0.14 * (i + 1) / n
        s = 1 if i % 2 else -1
        for face in range(4):
            def p(u, w, z):
                return [(u * w, -w, z), (w, u * w, z), (-u * w, w, z), (-w, -u * w, z)][face]
            bar(b, p(-s, w0, z0), p(s, w1, z1), 0.012, "iron")
            if i % 3 == 0:
                bar(b, p(-1, w0, z0), p(1, w0, z0), 0.012, "iron")
    b.box((-0.15, -0.15, top), (0.15, 0.15, top + 0.05), "iron", texel=0.4)
    with b.at(loc=(0, 0, top + 0.05)):                   # the finial
        b.cyl(0.04, 0.12, "iron", 8)
        with b.at(loc=(0, 0, 0.12)):
            b.cyl(0.07, 0.18, "iron", 8, r_top=0.0)

    # the ladder up the back, the platform under the arm
    pz = 5.7
    for x in (-0.2, 0.2):
        bar(b, (x, 0.3, 0.3), (x, 0.3, pz + 1.0), 0.018, "iron")
        bar(b, (x, 0.3, 0.3), (x, 0.2, 0.3), 0.012, "iron")
    z = 0.55
    while z < pz:
        b.tube([(-0.2, 0.3, z), (0.2, 0.3, z)], 0.011, "iron", 6)
        z += 0.3
    for z in (2.0, 4.0, 5.5):                            # standoffs from the ladder to the tapering mast
        w = 0.26 - 0.14 * (z - 0.28) / (top - 0.28)
        for x in (-0.2, 0.2):
            bar(b, (x, 0.3, z), (math.copysign(w, x), w, z), 0.012, "iron")
    b.box((-0.42, -0.5, pz - 0.05), (0.42, 0.25, pz), "steel", texel=0.5)
    for x0, y0, x1, y1 in ((-0.42, -0.5, 0.42, -0.5), (-0.42, -0.5, -0.42, 0.25), (0.42, -0.5, 0.42, 0.25)):
        b.tube([(x0, y0, pz + 0.95), (x1, y1, pz + 0.95)], 0.015, "iron", 6)
    for x, y in ((-0.42, -0.5), (0.42, -0.5), (-0.42, 0.25), (0.42, 0.25)):
        bar(b, (x, y, pz), (x, y, pz + 0.95), 0.015, "iron")

    # the mechanism case on the front of the mast, right of the middle, the shaft out of it to the blade's hub
    az = 6.45
    b.box((0.0, -0.42, az - 0.35), (0.34, -0.17, az + 0.3), "black", texel=0.5)
    b.box((-0.02, -0.44, az + 0.3), (0.36, -0.15, az + 0.34), "black", texel=0.5)
    with b.at(loc=(0.0, -0.3, az), rot=(0, -90, 0)):
        b.cyl(0.03, 0.1, "steel", 10)
    b.box((-0.32, -0.36, az - 0.05), (-0.1, -0.3, az + 0.05), "black", texel=0.4)
    # the blade at stop: red with a white band, pointed end; the back white with a black band
    bx0, bx1, bh = -0.3, -1.85, 0.12
    with b.at(loc=(0, -0.33, az)):
        outline = [(bx0, -bh), (bx1 + 0.12, -bh), (bx1, 0), (bx1 + 0.12, bh), (bx0, bh)]
        b.face([(x, -0.012, z) for x, z in reversed(outline)], "red", texel=0.6)
        b.face([(x, 0.012, z) for x, z in outline], "white", texel=0.6)
        for i in range(len(outline)):
            (xa, za), (xc, zc) = outline[i], outline[(i + 1) % len(outline)]
            b.quad((xa, 0.012, za), (xa, -0.012, za), (xc, -0.012, zc), (xc, 0.012, zc), "red", texel=0.6)
        b.box((-1.42, -0.016, -bh - 0.002), (-1.27, -0.012, bh + 0.002), "white", skip="B", texel=0.4)
        b.box((-1.42, 0.012, -bh - 0.002), (-1.27, 0.016, bh + 0.002), "black", skip="F", texel=0.4)
        # the spectacle: a casting with three glasses, hanging under the pivot at stop the red one in front of the lamp
        b.box((-0.3, -0.008, -0.62), (-0.2, 0.008, 0), "black", texel=0.4)
        for i, (mat, zz) in enumerate((("lens_red", -0.18), ("lens_yellow", -0.38), ("lens_green", -0.58))):
            with b.at(loc=(-0.13, 0, zz), rot=(90, 0, 0)):
                b.lathe([(0.075, 0.0), (0.085, 0.0), (0.085, 0.02), (0.075, 0.02), (0.075, 0.0)], "black", 16, texel=0.4)
                with b.at(loc=(0, 0, -0.01)):
                    b.cyl(0.075, 0.025, mat, 16, texel=0.4)
            b.box((-0.2, -0.008, zz - 0.02), (-0.05, 0.008, zz + 0.02), "black", texel=0.4)
    # the lamp behind the spectacle: a round housing on a bracket, its lens toward the front
    with b.at(loc=(-0.13, -0.29, az - 0.18), rot=(-90, 0, 0)):
        b.cyl(0.09, 0.14, "black", 14)
        with b.at(loc=(0, 0, 0.14)):
            b.cyl(0.11, 0.015, "black", 14)
    with b.at(loc=(-0.13, -0.18, az - 0.09)):
        b.cyl(0.03, 0.12, "black", 8)
        with b.at(loc=(0, 0, 0.12)):
            b.cyl(0.05, 0.04, "black", 8, r_top=0.0)
    bar(b, (-0.13, -0.2, az - 0.28), (-0.12, -0.12, az - 0.28), 0.02, "black")

    b.collider((-0.4, -0.42, 0), (0.42, 0.4, top + 0.35))
    return b


# ---- the water column ----------------------------------------------------------------------------
def water_column():
    """A cast-iron water column: the plinth, the fluted column, the turning head with its arm out to the left over
    the track and the leather bag hanging off the end, a counterweight behind the head, the valve wheel low on the
    front."""
    b = Builder("cgRailWaterColumnModel")
    b.block = dict(dim=(1, 4, 1), title="Water Column", wear=1.3)
    materials(b)
    b.material("leather", kind="rubber", color=(0.07, 0.04, 0.025), rough=0.75, dust=0.35)

    b.lathe([(0, 0), (0.36, 0), (0.36, 0.12), (0.3, 0.18), (0.28, 0.42), (0.22, 0.5), (0.2, 0.52), (0, 0.52)], "iron",
            segs=8, texel=0.6)
    b.lathe([(0.19, 0.52), (0.16, 3.2), (0.2, 3.26), (0.2, 3.34), (0.16, 3.38)], "iron", segs=16, texel=0.6)
    for k in range(8):                                   # the flutes: thin ribs up the column
        a = 2 * math.pi * k / 8
        bar(b, (0.19 * math.cos(a), 0.19 * math.sin(a), 0.55), (0.165 * math.cos(a), 0.165 * math.sin(a), 3.15),
            0.012, "iron")
    hz = 3.38
    b.lathe([(0.17, hz), (0.17, hz + 0.32), (0.21, hz + 0.34), (0.21, hz + 0.4), (0, hz + 0.42)], "iron", segs=14,
            texel=0.5)
    # the arm: a pipe out to the left, its end turned down, the bag hanging from it
    az = hz + 0.2
    reach = -2.95
    b.tube([(-0.15, 0, az), (reach + 0.18, 0, az), (reach + 0.02, 0, az - 0.08), (reach, 0, az - 0.24)], 0.085,
           "iron", 12)
    with b.at(loc=(reach, 0, az - 0.24), rot=(180, 0, 0)):
        b.cyl(0.11, 0.06, "iron", 12)
    bag = [(reach, 0, az - 0.3), (reach + 0.02, 0.01, az - 0.6), (reach + 0.08, 0.03, az - 0.95),
           (reach + 0.1, 0.02, az - 1.25), (reach + 0.06, -0.02, az - 1.5)]
    b.tube(bag, 0.09, "leather", 10)
    b.tube([(reach + 0.06, -0.02, az - 1.5), (reach + 0.04, -0.03, az - 1.58)], 0.075, "iron", 10)
    # a stay rod from the head's top to the arm, the counterweight on a short arm behind
    b.tube([(0, 0, hz + 0.42), (-1.4, 0, az + 0.06)], 0.02, "iron", 6)
    b.tube([(0.15, 0, az), (0.3, 0, az)], 0.05, "iron", 8)
    b.box((0.27, -0.12, az - 0.22), (0.48, 0.12, az + 0.14), "iron", texel=0.5)      # inside the block
    # the valve wheel on its spindle on the front, low
    vz = 1.0
    with b.at(loc=(0, -0.17, vz), rot=(90, 0, 0)):
        b.cyl(0.03, 0.12, "steel", 8)
        with b.at(loc=(0, 0, 0.12)):
            b.tube(parts.ring_pts(0.16, 16), 0.014, "red", 6, closed=True)
            for k in range(4):
                a = math.pi / 4 + k * math.pi / 2
                b.tube([(0, 0, 0), (0.16 * math.cos(a), 0.16 * math.sin(a), 0)], 0.01, "red", 5)
    b.box((-0.08, -0.24, vz - 0.5), (0.08, -0.16, vz - 0.08), "iron", texel=0.5)   # the valve's chest

    b.collider((-0.36, -0.36, 0), (0.36, 0.36, hz + 0.42))
    return b


# ---- the colour-light signal head --------------------------------------------------------------------
def signal_head():
    """A three-aspect colour-light signal head: green over yellow over red on a black target, hooded, on a bracket
    reaching back to bolt to what it hangs from (the gantry girder behind it)."""
    b = Builder("cgRailSignalHeadModel")
    b.block = dict(dim=(1, 1, 1), title="Rail Signal Head", wear=1.1)
    materials(b)
    b.material("lens_red", kind="plastic", color=(0.85, 0.07, 0.03), rough=0.05, dust=0.35)
    b.material("lens_yellow", kind="plastic", color=(0.45, 0.28, 0.03), rough=0.05, dust=0.35)
    b.material("lens_green", kind="plastic", color=(0.03, 0.2, 0.13), rough=0.05, dust=0.35)

    b.rbox((-0.28, -0.08, 0.05), (0.28, -0.04, 0.95), 0.1, "black", texel=0.6)          # the target
    b.rbox((-0.16, -0.04, 0.1), (0.16, 0.16, 0.9), 0.04, "black", texel=0.6)            # the lamp case behind
    for mat, z in (("lens_green", 0.77), ("lens_yellow", 0.5), ("lens_red", 0.23)):
        with b.at(loc=(0, -0.08, z), rot=(90, 0, 0)):
            b.lathe([(0.09, 0.0), (0.1, 0.0), (0.1, 0.012), (0.09, 0.012), (0.09, 0.0)], "black", 18, texel=0.4)
            with b.at(loc=(0, 0, 0.004)):
                b.cyl(0.092, 0.012, mat, 18, texel=0.4)
            # the hood: a half tube over the lens's top, drawn inside and out
            with b.at(loc=(0, 0, 0.0)):
                b.lathe([(0.12, 0), (0.12, 0.2)], "black", segs=10, sweep=180, texel=0.4)
                b.lathe([(0.11, 0.2), (0.11, 0)], "black", segs=10, sweep=180, texel=0.4)
                b.lathe([(0.12, 0.2), (0.11, 0.2)], "black", segs=10, sweep=180, texel=0.4)
    # the bracket back to the girder, its bolting plate: it reaches 0.4 into the cell behind, where a centred truss's
    # face is (against a full block it ends inside it)
    b.box((-0.05, 0.16, 0.42), (0.05, 0.87, 0.54), "black", texel=0.5)
    b.box((-0.16, 0.87, 0.32), (0.16, 0.9, 0.64), "black", texel=0.5)
    for x in (-0.1, 0.1):
        for z in (0.38, 0.58):
            with b.at(loc=(x, 0.87, z), rot=(90, 0, 0)):
                b.cyl(0.015, 0.02, "steel", 6)
    # a cable gland and conduit up into the girder
    with b.at(loc=(0.08, 0.06, 0.9)):
        b.cyl(0.025, 0.1, "steel", 8)
    b.tube([(0.08, 0.06, 1.0), (0.08, 0.3, 1.0)], 0.018, "steel", 6, caps=False)

    b.collider((-0.28, -0.3, 0.05), (0.28, 0.5, 0.95))   # the bracket past the cell has none
    return b


# ---- the lever frame ---------------------------------------------------------------------------------
LEVERS = "yrrkkbkrryWkbkry"           # by colour: r home, y distant, k points, b locks, W spare
PULLED = {1, 2, 4, 7, 12}


def lever_frame():
    """A mechanical lever frame for the signal box floor, six cells long: the cast-iron bed, the quadrant top, and
    sixteen levers in their colours with bright handles, most standing back (normal) and a few pulled toward the
    signalman (reversed). The front faces the signalman."""
    b = Builder("cgRailLeverFrameModel")
    b.block = dict(dim=(6, 2, 1), title="Lever Frame", wear=1.15)
    materials(b)
    b.material("lino", kind="vinyl", color=(0.2, 0.16, 0.12), under=(0.3, 0.25, 0.2), rough=0.6)

    X = 2.92
    b.box((-X, -0.12, 0), (X, 0.4, 0.08), "iron", texel=0.5)                 # the bed on the floor
    b.box((-X, -0.06, 0.08), (X, 0.34, 0.3), "iron", texel=0.5)
    b.box((-X - 0.04, -0.09, 0.3), (X + 0.04, 0.37, 0.34), "iron", texel=0.5)  # the quadrant top
    b.box((-X, -0.22, 0), (X, -0.12, 0.012), "lino", texel=0.5)                # the worn mat where he stands
    for x in (-X, X):                                    # the end standards
        b.box((x - 0.03, -0.1, 0), (x + 0.03, 0.38, 0.95), "iron", texel=0.5)
    b.box((-X - 0.02, 0.3, 0.92), (X + 0.02, 0.37, 0.98), "iron", texel=0.5)   # the rail along the back
    b.box((-X, 0.34, 0.98), (X, 0.4, 1.3), "white", texel=0.5)                  # the shelf board for the instruments
    n = len(LEVERS)
    paints = {"r": "red", "y": "yellow", "k": "black", "b": "blue", "W": "white"}
    for i, c in enumerate(LEVERS):
        x = -X + 0.18 + (2 * X - 0.36) * i / (n - 1)
        lean = math.radians(-24 if i in PULLED else 9)    # pulled toward the front (-y), normal leaning back
        py, pz = 0.14, 0.3
        L = 1.2

        def at(t, d=0.0):
            return (x + d, py + math.sin(lean) * t, pz + math.cos(lean) * t)

        b.tube([at(0), at(L - 0.24)], 0.022, paints[c], 4)
        b.tube([at(L - 0.24), at(L)], 0.018, "bright", 8)
        # the catch handle along the front of the grip, its rod down the lever
        cy = -0.04
        b.tube([(x, at(L - 0.2)[1] + cy, at(L - 0.2)[2]), (x, at(L - 0.06)[1] + cy, at(L - 0.06)[2])], 0.01, "bright", 6)
        b.tube([(x, at(0.2)[1] + cy * 0.6, at(0.2)[2]), (x, at(L - 0.2)[1] + cy, at(L - 0.2)[2])], 0.006, "bright", 4)
        # the number plate: a small white plate on the lever's front
        nx, ny, nz = at(0.62)
        b.box((x - 0.028, ny - 0.03, nz - 0.03), (x + 0.028, ny - 0.022, nz + 0.03), "white", texel=0.3)
        # the slot in the quadrant
        b.box((x - 0.03, 0.0, 0.34), (x + 0.03, 0.3, 0.342), "black", skip="D", texel=0.3)

    b.collider((-X - 0.05, -0.3, 0), (X + 0.05, 0.45, 1.5))
    return b


# ---- the wheelset ----------------------------------------------------------------------------------
GAUGE = 1.435


def wheelset():
    """A freight-car wheelset off its truck: the axle with its journals, two wheels with their flanges inside,
    lying on the floor with the axle across (x)."""
    b = Builder("cgRailWheelsetModel")
    b.block = dict(dim=(2, 1, 1), title="Wheelset", wear=1.4)
    materials(b)
    r = 0.46
    fl = 0.495                                          # the flange: stays inside a 1-block depth
    cz = fl                                             # the axle's height, so the flanges stand on the floor
    for sx in (-1, 1):
        # local z along the axle, outward; the flange on the inside (local -z)
        with b.at(loc=(sx * (GAUGE / 2 + 0.07), 0, cz), rot=(0, 90, 0), scale=(1, 1, sx)):
            b.lathe([(0, -0.07), (fl - 0.005, -0.07), (fl, -0.05), (0.465, -0.035), (r, 0.0), (0.452, 0.065),
                     (0.4, 0.07), (0.33, 0.06), (0.2, 0.03), (0.14, 0.09), (0, 0.09)], "steel", segs=28, texel=0.6)
            with b.at(loc=(0, 0, 0.09)):
                b.cyl(0.085, 0.09, "steel", 14, texel=0.5)          # the journal, short of the block's side
            with b.at(loc=(0, 0, 0.18)):
                b.cyl(0.075, 0.02, "steel", 14, texel=0.5)          # the end cap
                for k in range(3):
                    a = 2 * math.pi * k / 3
                    with b.at(loc=(0.045 * math.cos(a), 0.045 * math.sin(a), 0.02)):
                        b.cyl(0.012, 0.012, "steel", 6)
    with b.at(loc=(-GAUGE / 2, 0, cz), rot=(0, 90, 0)):
        b.cyl(0.09, GAUGE, "steel", 14, caps="", texel=0.6)
    b.collider((-1.0, -fl, 0), (1.0, fl, 2 * fl))
    return b


MODELS = {"semaphore": semaphore, "water_column": water_column, "signal_head": signal_head,
          "lever_frame": lever_frame, "wheelset": wheelset}


def build(variant="semaphore"):
    return MODELS[variant]()
