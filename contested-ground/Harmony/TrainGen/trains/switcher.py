"""A 1200 hp end-cab diesel yard switcher, the classic North American kind: a long low hood over
the engine with the radiator at its front, the cab at the B end, walkways along both sides of the
hood behind handrails, steps at the four corners, footboards and couplers on both ends, the fuel
tank and air reservoirs slung under the frame between two AAR type A switcher trucks.

Real proportions (after an EMD SW1200: 44 ft 5 in over the couplers = 13.54 m, 10 ft wide, 14 ft
7 in to the cab roof, truck centres 22 ft): 13.6 m over the couplers, a 12.5 m frame 3.1 m wide,
the walkway at 1.55 m, the hood 1.8 m wide and 3.5 m high, the cab roof 4.5 m, trucks 6.7 m apart.

The A end (-y) is the hood's radiator end (the locomotive's front, F); the cab and the hand brake
are at the B end (+y). The cab has ten numbered windows with a dark interior behind them (control
stand, two seats, a cabinet).
"""
import math

from trains import kit
from trains.kit import TrainBuilder, wall
from trains import truck as trucks_mod

L = 12.5            # frame over the end sills
W = 3.1             # frame width
DECK = 1.55         # walkway (frame deck plate) top above the rail
SILL_Z = 1.12       # bottom of the frame's side sills
TRUCKS = 3.35       # truck centres at +-this
HOOD_W = 1.8
HOOD_TOP = 3.5
HOOD_CH = 0.1       # chamfer along the hood's top edges
HOOD0 = -5.55       # hood front (radiator)
CAB0, CAB1 = 3.05, 5.5   # cab front and rear walls (outer faces)
CAB_W = 3.0
EAVE = 4.33         # top of the cab walls
WALL_T = 0.07
PILOT = 0.1         # pilot plate in front of each end sill
NOTCH = 0.4         # step wells cut into the frame's corners: this deep in x
NOTCH_Y = 0.5       # and this long, inboard of the end sill
END_SILL = 0.15
RAIL_Z = DECK + 1.0  # handrail height
LIVERY = dict(x=(1.5, 9.2), z=(1.85, 2.9))  # the hood side between the radiator screen and the cab

VIEWS = ((-32, 9, 60), (148, 10, 60))
LOOK = ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50))


# ---------------------------------------------------------------------------------- helpers
def extrude_y(b, prof, y0, y1, mat, skip_edges=(), caps="LR", edge_mats=None):
    """Extrude an (x, z) outline along y from y0 to y1. The outline is counter-clockwise seen
    from -y (standing at the A end, x to the right). Edge i runs from point i to i + 1; cap L is
    the y0 end, R the y1 end."""
    n = len(prof)
    rev = [(-x, z) for x, z in reversed(prof)]
    remap = lambda i: (n - 2 - i) % n  # noqa: E731  (an edge of prof -> the same edge of rev)
    with b.at((0, 0, 0), rot=(0, 0, 90)):
        b.extrude(rev, y0, y1, mat, skip_edges=tuple(remap(i) for i in skip_edges), caps=caps,
                  edge_mats={remap(i): m for i, m in (edge_mats or {}).items()})


def holed_wall(b, x0, x1, z0, z1, holes, t=WALL_T, out="paint", inn="cabin"):
    """A wall in a face frame (face at y = 0, -y out, the inside at +y) from x0..x1, z0..z1, with
    rectangular holes (xa, xb, za, zb) left open. Built of boxes, so the reveals close itself."""
    xs = sorted({x0, x1, *[h[0] for h in holes], *[h[1] for h in holes]})
    xs = [x for x in xs if x0 - 1e-6 <= x <= x1 + 1e-6]
    for ca, cb in zip(xs, xs[1:]):
        cover = sorted((h for h in holes if h[0] <= ca + 1e-6 and h[1] >= cb - 1e-6), key=lambda h: h[2])
        cur = z0
        spans = []
        for h in cover:
            if h[2] > cur + 1e-6:
                spans.append((cur, h[2]))
            cur = max(cur, h[3])
        if z1 > cur + 1e-6:
            spans.append((cur, z1))
        for za, zb in spans:
            b.box((ca, 0.0, za), (cb, t, zb), out, mats={"B": inn})


def window(b, n, xa, xb, za, zb, t=WALL_T, gasket=0.035):
    """Glass in a hole of a holed_wall, a rubber gasket round it on the outside."""
    with b.glass(n):
        b.quad((xa, t * 0.35, za), (xb, t * 0.35, za), (xb, t * 0.35, zb), (xa, t * 0.35, zb), "glass")
    g = gasket
    b.box((xa - g, -0.012, za - g), (xb + g, 0.0, za), "hose", skip="B")
    b.box((xa - g, -0.012, zb), (xb + g, 0.0, zb + g), "hose", skip="B")
    b.box((xa - g, -0.012, za), (xa, 0.0, zb), "hose", skip="B")
    b.box((xb, -0.012, za), (xb + g, 0.0, zb), "hose", skip="B")


def louvres(b, x0, x1, z0, z1, n, depth=0.035, frame=0.03, mat="paint"):
    """A louvred panel on a face: a dark backing, n slats sloping out at the bottom, a frame."""
    b.box((x0, -0.004, z0), (x1, 0.0, z1), "gap", skip="B")
    pitch = (z1 - z0) / n
    for k in range(n):
        za = z0 + pitch * k
        zb = za + pitch * 0.95
        # (y, z) counter-clockwise seen from +x; the edge against the face left out
        b.extrude([(-0.004, za), (-0.004, zb), (-0.004 - depth, za)], x0, x1, mat, skip_edges=(0,))
    f = frame
    b.box((x0 - f, -depth - 0.01, z0 - f), (x1 + f, 0.0, z0), mat, skip="B")
    b.box((x0 - f, -depth - 0.01, z1), (x1 + f, 0.0, z1 + f), mat, skip="B")
    b.box((x0 - f, -depth - 0.01, z0), (x0, 0.0, z1), mat, skip="B")
    b.box((x1, -depth - 0.01, z0), (x1 + f, 0.0, z1), mat, skip="B")


def screen(b, x0, x1, z0, z1, pitch=0.06, mat="frame"):
    """A wire screen over a dark opening (a radiator's side grille)."""
    b.box((x0, -0.004, z0), (x1, 0.0, z1), "gap", skip="B")
    n = max(2, int((x1 - x0) / pitch))
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        b.box((x - 0.006, -0.02, z0), (x + 0.006, -0.004, z1), mat, skip="B")
    m = max(2, int((z1 - z0) / (pitch * 2)))
    for k in range(m + 1):
        z = z0 + (z1 - z0) * k / m
        b.box((x0, -0.03, z - 0.006), (x1, -0.02, z + 0.006), mat, skip="B")
    for za, zb in ((z0 - 0.04, z0), (z1, z1 + 0.04)):
        b.box((x0 - 0.04, -0.035, za), (x1 + 0.04, 0.0, zb), "paint", skip="B")
    for xa, xb in ((x0 - 0.04, x0), (x1, x1 + 0.04)):
        b.box((xa, -0.035, z0), (xb, 0.0, z1), "paint", skip="B")


def headlight(b, x, z, gap=0.17, r=0.095, housing=0.2):
    """Twin sealed-beam headlights in a box on a face: a bright reflector behind each glass lens,
    a visor over them."""
    b.box((x - gap - r - 0.07, -housing, z - r - 0.08), (x + gap + r + 0.07, 0.0, z + r + 0.08), "paint", skip="B")
    for dx in (-gap, gap):
        with b.at((x + dx, -housing, z), rot=(90, 0, 0)):
            # the bezel ring, the reflector sunk in it, the lens over the reflector
            b.lathe([(r + 0.025, 0.0), (r + 0.025, 0.03), (r + 0.005, 0.03), (r + 0.005, 0.012)], "frame", segs=16)
            with b.at((0, 0, 0.002)):
                b.cyl(r + 0.006, 0.006, "lamp", segs=16, caps="T")
            with b.at((0, 0, 0.012)):
                b.cyl(r + 0.005, 0.01, "lens", segs=16, caps="T")
    # visor over the pair
    b.box((x - gap - r - 0.07, -housing - 0.1, z + r + 0.05), (x + gap + r + 0.07, -housing, z + r + 0.08), "paint")


def number_board(b, x0, x1, z0, z1, out=0.09):
    """A lit number board: a box with a white face."""
    b.box((x0, -out, z0), (x1, 0.0, z1), "paint", skip="B", mats={"F": "white"})


def ring(b, x, y, z, r=0.07, wire=0.016, mat="grab", axis="x"):
    """A lifting ring standing up on a lug."""
    pts = []
    for k in range(10):
        a = 2 * math.pi * k / 10
        if axis == "x":
            pts.append((x + math.cos(a) * r, y, z + r + 0.02 + math.sin(a) * r))
        else:
            pts.append((x, y + math.cos(a) * r, z + r + 0.02 + math.sin(a) * r))
    b.tube(pts, wire, mat, segs=6, closed=True)
    b.box((x - 0.04, y - 0.04, z), (x + 0.04, y + 0.04, z + 0.03), "under")


def stanchion(b, x, y, z0, z1, r=0.02):
    """A handrail post: a pipe on a little base plate."""
    b.box((x - 0.05, y - 0.05, z0), (x + 0.05, y + 0.05, z0 + 0.015), "grab", skip="D")
    kit.bar(b, [(x, y, z0), (x, y, z1)], r)


# ---------------------------------------------------------------------------------- frame
def frame(b):
    """The frame: the deck plate with notches at the corners for the steps, side sills, end sills,
    the pilots with their footboards and couplers, centre sills and body bolsters underneath."""
    hw = W / 2
    ye = L / 2 - END_SILL          # inner face of each end sill
    ny = ye - NOTCH_Y               # inner end of each step well
    xn = hw - NOTCH
    # the deck: a centre strip the full length, side strips between the step wells
    b.box((-xn, -ye, DECK - 0.05), (xn, ye, DECK), "under", mats={"D": "under"})
    for sx in (-1, 1):
        x0, x1 = sorted((sx * xn, sx * hw))
        b.box((x0, -ny, DECK - 0.05), (x1, ny, DECK), "under")
        # side sill: a deep channel under the walkway's edge, painted, with a lip at the bottom
        xs0, xs1 = sorted((sx * (hw - 0.12), sx * hw))
        b.box((xs0, -ny, SILL_Z), (xs1, ny, DECK - 0.05), "paint", skip="T")
        xl0, xl1 = sorted((sx * (hw - 0.14), sx * (hw + 0.015)))
        b.box((xl0, -ny, SILL_Z - 0.02), (xl1, ny, SILL_Z + 0.04), "paint")
        b.box((xl0, -ny, DECK - 0.06), (xl1, ny, DECK + 0.01), "paint")  # the walkway's edge angle
    # centre sills under the deck
    for sx in (-1, 1):
        b.box((sx * 0.6 - 0.07, -ye, SILL_Z), (sx * 0.6 + 0.07, ye, DECK - 0.05), "under", skip="T")
    # body bolsters on the trucks' centre plates
    for y in (-TRUCKS, TRUCKS):
        b.box((-1.35, y - 0.32, SILL_Z - 0.06), (1.35, y + 0.32, DECK - 0.05), "under", skip="T")
        with b.at((0, y, trucks_mod.CENTRE_Z["switcher"])):
            b.cyl(0.24, SILL_Z - 0.06 - trucks_mod.CENTRE_Z["switcher"], "frame", segs=16, caps="D")
    for e in ("A", "B"):
        end_frame(b, e)
        steps(b, e)


def end_frame(b, e):
    """An end: the end sill, the pilot plate in front of it, footboards, the coupler, grabs."""
    hw = W / 2
    with wall(b, e, W, L):
        # end sill (inboard of the end, y 0..END_SILL)
        b.box((-hw, 0.0, 0.78), (hw, END_SILL, DECK), "paint")
        # pilot: a plate standing out in front of the end sill, sloped back at the bottom
        prof = [(-PILOT, 0.5), (0.0, 0.3), (0.0, DECK - 0.02), (-PILOT, DECK - 0.02)]  # (y, z), ccw from +x
        b.extrude(prof, -hw + 0.12, hw - 0.12, "paint")
        b.box((-hw + 0.12, -PILOT, DECK - 0.02), (hw - 0.12, END_SILL, DECK + 0.005), "under", skip="D")
        # the coupler pocket: dark round the striker
        b.box((-0.34, -PILOT - 0.004, 0.58), (0.34, -PILOT, 1.16), "gap", skip="B")
        with b.at((0, -PILOT, 0)):
            kit.coupler(b, reach=0.41)
        # footboards either side of the coupler: grating on brackets
        for sx in (-1, 1):
            xa, xb = sorted((sx * 0.45, sx * (hw - 0.18)))
            kit.end_platform_grating(b, xa, xb, -PILOT - 0.36, -PILOT, 0.56, mat="under", bars=10)
            b.box((xa, -PILOT - 0.38, 0.5), (xb, -PILOT - 0.34, 0.58), "grab")   # yellow nosing
            for x in (xa + 0.08, xb - 0.08):
                kit.bar(b, [(x, -PILOT - 0.3, 0.52), (x, -PILOT * 0.5, 0.4)], 0.018, "under", segs=6)
        # grab irons on the end sill by the steps, MU hoses, a marker of reflective tape
        for sx in (-1, 1):
            kit.grab_iron(b, sx * (hw - 0.3), DECK - 0.25, 0.4, 0.08)
            b.box((sx * 0.9 - 0.2, -PILOT - 0.006, 1.2), (sx * 0.9 + 0.2, -PILOT, 1.3), "reflect", skip="B")
            kit.bar(b, [(sx * 0.62, -PILOT, 1.0), (sx * 0.64, -PILOT - 0.12, 0.8), (sx * 0.6, -PILOT - 0.2, 0.62)],
                    0.022, "hose", segs=6)
        # lift lugs on the end sill's corners
        for sx in (-1, 1):
            b.box((sx * (hw - 0.06) - 0.04, -0.06, DECK - 0.2), (sx * (hw - 0.06) + 0.04, 0.0, DECK - 0.05), "under")


def steps(b, e):
    """The step wells at the corners of one end: an inner wall, two treads with yellow noses,
    the stringer at the well's inner end (the end sill closes the outer end)."""
    hw = W / 2
    with wall(b, e, W, L):
        for sx in (-1, 1):
            xa, xb = sorted((sx * (hw - NOTCH), sx * hw))
            xi = sx * (hw - NOTCH)
            y0, y1 = END_SILL, END_SILL + NOTCH_Y
            # inner wall of the well (faces into it) and the stringer at its inner end
            wa, wb = sorted((xi, xi - sx * 0.03))
            b.box((wa, y0, 0.52), (wb, y1, DECK - 0.05), "paint")
            b.box((xa, y1, 0.52), (xb, y1 + 0.03, DECK - 0.05), "paint")
            for z in (0.62, 1.08):
                b.box((xa, y0, z - 0.04), (xb - (0.02 if sx > 0 else -0.02), y1, z), "under")
                nose = (xb - 0.06, xb - 0.02) if sx > 0 else (xa + 0.02, xa + 0.06)
                b.box((nose[0], y0, z - 0.045), (nose[1], y1, z + 0.003), "grab")
            # a vertical grab on the stringer, beside the steps
            kit.bar(b, [(sx * (hw - 0.02), y1 + 0.03, DECK - 0.1), (sx * (hw + 0.05), y1 + 0.03, DECK - 0.15),
                        (sx * (hw + 0.05), y1 + 0.03, 0.75), (sx * (hw - 0.02), y1 + 0.03, 0.7)], 0.013)


def under_gear(b):
    """Between the trucks: the fuel tank, an air reservoir each side, the battery box, piping."""
    yt = 1.45
    prof = [(-0.85, 0.42), (0.85, 0.42), (1.02, 0.56), (1.06, SILL_Z), (-1.06, SILL_Z), (-1.02, 0.56)]
    extrude_y(b, prof, -yt, yt, "under", skip_edges=(3,))
    # bands round the tank, the filler and the sight glass on each side
    for y in (-0.9, 0.0, 0.9):
        extrude_y(b, [(-0.87, 0.41), (0.87, 0.41), (1.04, 0.555), (1.08, SILL_Z), (-1.08, SILL_Z),
                      (-1.04, 0.555)], y - 0.04, y + 0.04, "frame", skip_edges=(3,))
    for sx in (-1, 1):
        with b.at((sx * 1.05, 1.0, 0.98), rot=(0, sx * 90, 0)):
            b.cyl(0.07, 0.1, "under", segs=12)
            with b.at((0, 0, 0.1)):
                b.cyl(0.085, 0.03, "steel", segs=12)
        b.box((sx * 1.05 - 0.02 if sx > 0 else sx * 1.05 - 0.005, -0.7, 0.62), (sx * 1.05 + 0.005 if sx > 0 else sx * 1.05 + 0.02, -0.55, 1.0), "white")
    # air reservoirs outboard of the tank, hung from the side sills
    for sx in (-1, 1):
        with b.at((sx * 1.3, -yt + 0.05, 0.88), rot=(-90, 0, 0)):
            b.lathe([(0, 0), (0.12, 0.01), (0.17, 0.06), (0.17, 2 * yt - 0.16), (0.12, 2 * yt - 0.11), (0, 2 * yt - 0.1)],
                    "under", segs=16, hard=50)
        for y in (-yt + 0.4, yt - 0.4):
            b.box((sx * 1.3 - 0.04, y - 0.04, 1.0), (sx * 1.3 + 0.04, y + 0.04, SILL_Z), "frame")
        kit.bar(b, [(sx * 1.3, yt - 0.05, 0.88), (sx * 1.2, yt + 0.25, 1.0), (sx * 0.7, yt + 0.4, 1.08)], 0.02, "frame", segs=6)
    # the main air line under the frame, end to end
    kit.bar(b, [(0.35, -L / 2 + 0.2, 1.06), (0.35, L / 2 - 0.2, 1.06)], 0.022, "frame", segs=6)


# ---------------------------------------------------------------------------------- hood
def hood(b):
    """The long hood: chamfered box on the deck, doors and louvres along its sides, the radiator
    at its front with shutters, number boards and the headlight, the fan, stack and filter box on
    top, sand fillers, lift rings, the bell."""
    hw = HOOD_W / 2
    prof = [(-hw, DECK), (hw, DECK), (hw, HOOD_TOP - HOOD_CH), (hw - HOOD_CH, HOOD_TOP),
            (-hw + HOOD_CH, HOOD_TOP), (-hw, HOOD_TOP - HOOD_CH)]
    extrude_y(b, prof, HOOD0, CAB0, "paint", skip_edges=(0,), caps="L")
    for s in ("R", "L"):
        hood_side(b, s)
    hood_front(b)
    # on top: the radiator fan at the front, the exhaust stack, the air filter box by the cab
    zt = HOOD_TOP
    with b.at((0, HOOD0 + 0.75, zt)):
        b.cyl(0.62, 0.1, "paint", segs=24, caps="")
        with b.at((0, 0, 0.1)):
            b.lathe([(0.62, 0.0), (0.56, 0.0), (0.56, -0.06), (0.0, -0.06)], "paint", segs=24)
        with b.at((0, 0, 0.042)):
            b.cyl(0.56, 0.0, "gap", segs=24, caps="T")
        for k in range(-4, 5):
            c = 0.56 * math.sqrt(max(0.0, 1 - (k / 4.6) ** 2))
            b.box((k * 0.12 - 0.008, -c, 0.06), (k * 0.12 + 0.008, c, 0.1), "frame", skip="D")
        b.box((-0.56, -0.012, 0.06), (0.56, 0.012, 0.1), "frame", skip="D")
        b.box((-0.08, -0.08, 0.05), (0.08, 0.08, 0.1), "frame")  # the fan's hub
    with b.at((0, -0.9, zt)):
        b.box((-0.32, -0.26, 0.0), (0.32, 0.26, 0.05), "paint", skip="D")
        with b.at((0, 0, 0.05), scale=(1.0, 1.5, 1.0)):
            b.lathe([(0.15, 0.0), (0.15, 0.34), (0.125, 0.36), (0.105, 0.36), (0.105, 0.3), (0.0, 0.3)],
                    "under", segs=16, hard=50)
    # the dynamic air filter box: a raised box with louvres on its sides
    fy0, fy1 = 1.6, 2.75
    b.box((-0.62, fy0, zt), (0.62, fy1, zt + 0.22), "paint", skip="D")
    for s in ("R", "L"):
        x = 0.62 if s == "R" else -0.62
        with b.at((x, 0, 0), rot=(0, 0, 90 if s == "R" else -90)):
            a, c = (fy0, fy1) if s == "R" else (-fy1, -fy0)
            louvres(b, a + 0.08, c - 0.08, zt + 0.04, zt + 0.18, 3, depth=0.02, frame=0.015)
    # hatches and handles along the top, a lift ring at each corner
    for y in (-3.4, -2.2, 0.2, 1.3):
        b.box((-0.55, y - 0.4, zt), (0.55, y + 0.4, zt + 0.012), "paint", skip="D")
        kit.bar(b, [(-0.2, y + 0.3, zt), (-0.2, y + 0.3, zt + 0.06), (0.2, y + 0.3, zt + 0.06), (0.2, y + 0.3, zt)],
                0.012, "frame", segs=6)
    for y in (HOOD0 + 0.3, CAB0 - 0.25):
        for sx in (-1, 1):
            ring(b, sx * 0.62, y, zt, axis="y")
    # sand fillers at the front corners of the hood top
    for sx in (-1, 1):
        with b.at((sx * 0.68, HOOD0 + 0.22, zt)):
            b.cyl(0.1, 0.05, "under", segs=12)
            with b.at((0, 0, 0.05)):
                b.cyl(0.08, 0.035, "grab", segs=12)
    # the bell on a bracket at the front left, the horn on the cab roof (cab())
    with b.at((-0.62, HOOD0 + 1.45, zt)):
        b.box((-0.03, -0.03, 0.0), (0.03, 0.03, 0.28), "under")
        b.box((-0.03, -0.03, 0.26), (0.16, 0.03, 0.3), "under")
        with b.at((0.16, 0, 0.06)):
            b.lathe([(0.0, 0.03), (0.08, 0.008), (0.13, 0.0), (0.12, 0.05), (0.095, 0.13), (0.075, 0.2), (0.0, 0.215)],
                    "brass", segs=16, hard=70)


def hood_side(b, s):
    """One side of the hood: radiator screen at the front, the row of access doors with louvres
    up top and handles, grab irons."""
    hw = HOOD_W / 2
    sgn = 1 if s == "R" else -1
    loc, rot = ((hw, 0, 0), (0, 0, 90)) if s == "R" else ((-hw, 0, 0), (0, 0, -90))

    def X(y):  # world y -> local x along this side
        return y * sgn

    with b.at(loc, rot):
        # radiator side grille near the front
        a, c = sorted((X(HOOD0 + 0.12), X(HOOD0 + 0.72)))
        screen(b, a, c, DECK + 0.4, HOOD_TOP - 0.3)
        # the access doors: outlines in dark seams, hinges, a handle each; louvres on the top of most
        y0, y1, n = -4.75, CAB0 - 0.1, 9
        pitch = (y1 - y0) / n
        dz0, dz1 = DECK + 0.15, HOOD_TOP - 0.2
        for k in range(n):
            ya, yb = y0 + pitch * k + 0.02, y0 + pitch * (k + 1) - 0.02
            xa, xb = sorted((X(ya), X(yb)))
            g = 0.012
            for p in ((xa - g, dz0 - g, xb + g, dz0), (xa - g, dz1, xb + g, dz1 + g), (xa - g, dz0, xa, dz1),
                      (xb, dz0, xb + g, dz1)):
                b.box((p[0], -0.003, p[1]), (p[2], 0.0, p[3]), "gap", skip="B")
            # hinges on the door's front edge, a latch handle at the back edge
            hx = xa + 0.03 if sgn > 0 else xb - 0.03
            lx = xb - 0.09 if sgn > 0 else xa + 0.09
            for z in (dz0 + 0.2, dz1 - 0.25):
                b.box((hx - 0.025, -0.025, z - 0.06), (hx + 0.025, 0.0, z + 0.06), "paint")
            b.box((lx - 0.03, -0.02, 2.45), (lx + 0.03, 0.0, 2.6), "frame")
            kit.bar(b, [(lx, -0.02, 2.5), (lx, -0.06, 2.5), (lx, -0.06, 2.3)], 0.01, "frame", segs=5)
            if k not in (4, 8):
                louvres(b, xa + 0.1, xb - 0.1, dz1 - 0.34, dz1 - 0.06, 5)
        # battery box vents low on the last door
        ya, yb = y1 - pitch + 0.15, y1 - 0.15
        xa, xb = sorted((X(ya), X(yb)))
        louvres(b, xa, xb, dz0 + 0.03, dz0 + 0.12, 2, depth=0.015, frame=0.015)
        # grab iron near the front of the hood side, by the step
        x = X(HOOD0 + 0.95)
        kit.grab_iron(b, x, DECK + 1.0, 0.5, 0.07, vertical=True)


def hood_front(b):
    """The radiator end of the hood: the shutters behind a frame, number boards, the headlight
    on top, grab irons and a step-light."""
    hw = HOOD_W / 2
    with b.at((0, HOOD0, 0)):
        louvres(b, -0.72, 0.72, DECK + 0.2, HOOD_TOP - 0.55, 16, depth=0.03, frame=0.05, mat="paint")
        # the shutter's operating rod down the middle
        b.box((-0.015, -0.06, DECK + 0.2), (0.015, -0.035, HOOD_TOP - 0.55), "frame")
        for sx in (-1, 1):
            number_board(b, *sorted((sx * 0.58, sx * 0.86)), HOOD_TOP - 0.45, HOOD_TOP - 0.17, out=0.08)
            kit.grab_iron(b, sx * (hw - 0.07), DECK + 0.85, 0.6, 0.07, vertical=True)
        kit.grab_iron(b, 0.0, HOOD_TOP - 0.1, 0.8, 0.07)
    # the headlight on the hood top, facing forward over the radiator
    with b.at((0, HOOD0 + 0.02, HOOD_TOP)):
        b.box((-0.38, 0.0, 0.0), (0.38, 0.35, 0.34), "paint", skip="D")
        headlight(b, 0.0, 0.17, gap=0.16, r=0.085, housing=0.06)


# ---------------------------------------------------------------------------------- cab
WIN = []  # filled by cab(): window numbers in order


def cab(b):
    """The cab: walls with windows all round (glass, numbered), doors in the front wall onto the
    walkways, an arched roof with gutters, the horn, the rear headlight and number boards, the
    hand brake on the rear wall; inside, the control stand, two seats and a cabinet."""
    hw = CAB_W / 2
    n = 0

    def nxt():
        nonlocal n
        n += 1
        return n

    z0, z1 = DECK, EAVE
    # front wall: two windows over the hood, a door each side of it with a window in the door
    fw = [(-0.82, -0.1, 3.62, 4.18), (0.1, 0.82, 3.62, 4.18)]
    dw = [(-1.38, -1.04, 2.85, 3.55), (1.04, 1.38, 2.85, 3.55)]
    with b.at((0, CAB0, 0)):
        holed_wall(b, -hw, hw, z0, z1, fw + dw)
        for h in fw + dw:
            window(b, nxt(), *h)
        for sx in (-1, 1):
            # the door: seams round it, hinges, a handle and a kick plate
            xa, xb = sorted((sx * 0.95, sx * 1.46))
            for p in ((xa, DECK + 0.02, xb, DECK + 0.035), (xa, 3.7, xb, 3.715), (xa, DECK, xa + 0.014, 3.715),
                      (xb - 0.014, DECK, xb, 3.715)):
                b.box((p[0], -0.003, p[1]), (p[2], 0.0, p[3]), "gap", skip="B")
            hx = sx * 1.43
            for z in (2.0, 3.3):
                b.box((hx - 0.02, -0.03, z - 0.07), (hx + 0.02, 0.0, z + 0.07), "frame")
            lx = sx * 1.0
            b.box((lx - 0.025, -0.05, 2.45), (lx + 0.025, 0.0, 2.6), "frame")
            # wipers on the front windows
            wx = sx * 0.46
            kit.bar(b, [(wx, -0.03, 3.66), (wx + sx * 0.25, -0.03, 4.0)], 0.008, "frame", segs=4)
        # a grab iron across the top of each door
        for sx in (-1, 1):
            kit.grab_iron(b, sx * 1.2, 3.85, 0.4, 0.07)
    # side walls (between the front and rear walls), two windows each
    sw = [(CAB0 + 0.2, CAB0 + 1.2, 2.75, 3.75), (CAB0 + 1.4, CAB1 - 0.22, 2.75, 3.75)]
    for s in ("R", "L"):
        sgn = 1 if s == "R" else -1
        with b.at((sgn * hw, 0, 0), rot=(0, 0, 90 * sgn)):
            holes = [tuple(sorted((sgn * h[0], sgn * h[1]))) + h[2:] for h in sw]
            ya, yb = sorted((sgn * (CAB0 + WALL_T), sgn * (CAB1 - WALL_T)))
            holed_wall(b, ya, yb, z0, z1, holes)
            for h in holes:
                window(b, nxt(), *h)
            # the sliding window's track and an arm rest, grab irons by the rear corner, a sun shade
            b.box((min(holes[0][0], holes[1][0]) - 0.05, -0.04, 2.66), (max(holes[0][1], holes[1][1]) + 0.05, 0.0, 2.7), "paint")
            sx_ = holes[0]
            b.box((sx_[0] - 0.05, -0.14, 3.82), (sx_[1] + 0.05, 0.0, 3.85), "paint")
            gx = sgn * (CAB1 - 0.12)
            kit.grab_iron(b, gx, DECK + 0.95, 1.1, 0.07, vertical=True)
            kit.stencil_block(b, *sorted((sgn * (CAB0 + 0.25), sgn * (CAB0 + 0.95))), DECK + 0.45, DECK + 0.75)
    # rear wall: two windows, the headlight and number boards over them, the hand brake
    rw = [(-0.85, -0.15, 2.75, 3.7), (0.15, 0.85, 2.75, 3.7)]
    with b.at((0, CAB1, 0), rot=(0, 0, 180)):
        holed_wall(b, -hw, hw, z0, z1, rw)
        for h in rw:
            window(b, nxt(), *h)
        headlight(b, 0.0, 4.05, gap=0.13, r=0.075, housing=0.16)
        for sx in (-1, 1):
            number_board(b, *sorted((sx * 0.5, sx * 0.95)), 3.9, 4.18, out=0.08)
            kit.grab_iron(b, sx * (hw - 0.08), DECK + 0.9, 0.9, 0.07, vertical=True)
        kit.brake_wheel(b, 0.72, 2.42, standoff=0.2)
        kit.bar(b, [(0.72, -0.1, 1.92), (0.72, -0.1, DECK + 0.02)], 0.012, "frame", segs=5)
        kit.stencil_block(b, -1.35, -0.95, 2.0, 2.4)
    # the roof: arched, overhanging, with gutters along the sides; the ceiling inside
    rp = [(-hw - 0.06, EAVE), (hw + 0.06, EAVE), (hw + 0.06, EAVE + 0.06), (hw - 0.3, EAVE + 0.14),
          (hw - 0.9, EAVE + 0.18), (-hw + 0.9, EAVE + 0.18), (-hw + 0.3, EAVE + 0.14), (-hw - 0.06, EAVE + 0.06)]
    extrude_y(b, rp, CAB0 - 0.08, CAB1 + 0.08, "paint")
    for sx in (-1, 1):
        xa, xb = sorted((sx * (hw + 0.06), sx * (hw + 0.1)))
        b.box((xa, CAB0 - 0.08, EAVE + 0.02), (xb, CAB1 + 0.08, EAVE + 0.075), "paint")
    b.quad((-hw, CAB1, EAVE - 0.002), (hw, CAB1, EAVE - 0.002), (hw, CAB0, EAVE - 0.002), (-hw, CAB0, EAVE - 0.002), "cabin")
    # the horn: a pair of trumpets on a stand at the front of the roof, one each way
    with b.at((0.55, CAB0 + 0.35, EAVE + 0.16)):
        b.box((-0.04, -0.04, 0.0), (0.04, 0.04, 0.12), "under")
        b.box((-0.06, -0.08, 0.1), (0.06, 0.08, 0.16), "under")
        with b.at((-0.03, -0.06, 0.13), rot=(90, 0, 0)):
            b.cyl(0.025, 0.32, "under", r_top=0.065, segs=12, caps="D")
            with b.at((0, 0, 0.31)):
                b.cyl(0.058, 0.0, "gap", segs=12, caps="T")
        with b.at((0.03, 0.06, 0.13), rot=(-90, 0, 0)):
            b.cyl(0.025, 0.24, "under", r_top=0.055, segs=12, caps="D")
            with b.at((0, 0, 0.23)):
                b.cyl(0.048, 0.0, "gap", segs=12, caps="T")
    # roof vent, lift rings, and the rear sand boxes on the platform behind the cab
    b.box((-0.25, CAB1 - 0.9, EAVE + 0.17), (0.25, CAB1 - 0.5, EAVE + 0.25), "paint", skip="D")
    for sx in (-1, 1):
        for y in (CAB0 + 0.2, CAB1 - 0.2):
            ring(b, sx * 1.0, y, EAVE + 0.13, r=0.05, wire=0.012, axis="y")
    for sx in (1,):  # the hand brake takes the other side
        xa, xb = sorted((sx * 0.6, sx * 1.04))
        b.box((xa, CAB1, DECK), (xb, CAB1 + 0.32, DECK + 0.55), "paint", skip="D")
        with b.at(((xa + xb) / 2, CAB1 + 0.16, DECK + 0.55)):
            b.cyl(0.08, 0.05, "under", segs=12)
            with b.at((0, 0, 0.05)):
                b.cyl(0.065, 0.03, "grab", segs=12)
    interior(b)
    return n


def interior(b):
    """Inside the cab, dark: the control stand at the front right, the engineer's seat behind it,
    the fireman's seat on the left, a cabinet on the rear wall, the heater under the front
    windows."""
    f = DECK
    # control stand: a desk with a sloped top, its handles
    x0, x1, y0, y1 = 0.35, 1.05, CAB0 + 0.12, CAB0 + 0.6
    kit.prism(b, [(x0, y0), (x1, y0), (x1, y1), (x0, y1)], f, f + 0.9, "dash")
    extrude_y(b, [(x0, f + 0.9), (x1, f + 0.9), (x1, f + 1.15), (x0, f + 1.15)], y0, y0 + 0.2, "dash")
    for k, (x, zz) in enumerate(((0.5, 0.18), (0.7, 0.12), (0.9, 0.2))):
        kit.bar(b, [(x, y1 - 0.05, f + 0.9), (x, y1 + 0.05, f + 0.9 + zz)], 0.015, "frame", segs=5)
    # the engineer's and fireman's seats: pedestal, cushion, back
    for x in (0.75, -0.85):
        y = CAB0 + 1.25
        b.box((x - 0.05, y - 0.05, f), (x + 0.05, y + 0.05, f + 0.45), "frame")
        b.box((x - 0.24, y - 0.22, f + 0.45), (x + 0.24, y + 0.22, f + 0.56), "seat")
        b.box((x - 0.24, y + 0.18, f + 0.56), (x + 0.24, y + 0.26, f + 1.15), "seat")
    # a cabinet and the heater
    b.box((-1.43, CAB1 - 0.55, f), (-0.95, CAB1 - WALL_T, f + 1.4), "cabin")
    b.box((-0.9, CAB0 + WALL_T, f), (0.3, CAB0 + 0.35, f + 0.45), "dash")
    # the brake valve stand by the engineer
    b.box((1.15, CAB0 + 0.5, f), (1.38, CAB0 + 0.8, f + 1.0), "dash")


# ---------------------------------------------------------------------------------- build
def walkway_rails(b):
    """Handrails along both walkways and across both end platforms."""
    hw = W / 2
    xe = hw - NOTCH - 0.05
    ye = L / 2 - 0.08
    for sx in (-1, 1):
        x = sx * (hw - 0.05)
        posts = [HOOD0, -4.0, -2.3, -0.6, 1.1, CAB0 - 0.1]
        for y in posts:
            stanchion(b, x, y, DECK, RAIL_Z)
        kit.bar(b, [(x, HOOD0, RAIL_Z), (x, CAB0, RAIL_Z)], 0.02)
        kit.bar(b, [(x, HOOD0, DECK + 0.5), (x, CAB0, DECK + 0.5)], 0.016)  # a knee rail
    for sy in (-1, 1):
        yi = sy * (L / 2 - END_SILL - NOTCH_Y - 0.03)
        pts = [(xe, yi, RAIL_Z - 0.05), (xe, sy * ye, RAIL_Z), (-xe, sy * ye, RAIL_Z), (-xe, yi, RAIL_Z - 0.05)]
        kit.bar(b, pts, 0.02)
        for x, y in ((xe, yi), (xe, sy * ye), (-xe, sy * ye), (-xe, yi)):
            stanchion(b, x, y, DECK, RAIL_Z if y == sy * ye else RAIL_Z - 0.05)


def build():
    b = TrainBuilder("cgTrainSwitcher")
    kit.materials(b, dict(title="Switcher", rust=0.75, extra={
        "glass": dict(kind="plexi", color=(0.03, 0.04, 0.04), rough=0.06, scratch=0.5),
        "lens": dict(kind="plexi", color=(0.55, 0.56, 0.55), rough=0.1),
        "lamp": dict(kind="chrome", color=(0.62, 0.63, 0.64), rust=0.1),
        "cabin": dict(kind="paint_metal", color=(0.08, 0.09, 0.085), rough=0.8, rust=0.4, chips=0.3),
        "dash": dict(kind="paint_metal", color=(0.05, 0.05, 0.05), rough=0.7, rust=0.3, chips=0.3),
        "seat": dict(kind="vinyl", color=(0.12, 0.1, 0.08), rough=0.6, under=(0.42, 0.36, 0.22), chips=0.4),
        "brass": dict(kind="metal", color=(0.5, 0.38, 0.16), rough=0.4, rust=0.6),
    }))
    frame(b)
    under_gear(b)
    hood(b)
    windows = cab(b)
    walkway_rails(b)
    hw = W / 2
    trucks = [(-TRUCKS, "switcher"), (TRUCKS, "switcher")]
    # colliders: the frame and deck, the hood, the cab, the fuel tank, the pilots
    b.collider((-hw, -L / 2, SILL_Z), (hw, L / 2, DECK))
    b.collider((-HOOD_W / 2, HOOD0, DECK), (HOOD_W / 2, CAB0, HOOD_TOP))
    b.collider((-CAB_W / 2, CAB0, DECK), (CAB_W / 2, CAB1, EAVE + 0.15))
    b.collider((-1.0, -1.45, 0.45), (1.0, 1.45, SILL_Z))
    for sy in (-1, 1):
        y0, y1 = sorted((sy * L / 2, sy * (L / 2 + PILOT)))
        b.collider((-hw + 0.12, y0, 0.35), (hw - 0.12, y1, DECK))
    kit.describe(b, L, W, EAVE + 0.2, trucks, livery=LIVERY, kind="switcher", palette="switcher",
                 windows=windows, deck=DECK, wrecks=("derailed",), loot=False)
    return b
