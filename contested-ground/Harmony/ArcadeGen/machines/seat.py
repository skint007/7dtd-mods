"""Machines for two faction seats: the Free Traders' mill market (cg_base_mill) gets its old waterwheel and the
two pairs of millstones; the Bandits' salvage yard (cg_base_scrapyard) gets the car crusher and the yard crane's
mast and jib.

No art sheet: paint, wood and metal. The crane's jib and the magnet hanging off it reach out of the block (to -x,
the left of someone facing the front) with no collider there.
"""
import math

from cgarcade.build import Builder

from . import parts

VIEWS = ((-35, 12), (145, 14))


def materials(b):
    b.material("iron", kind="paint_metal", color=(0.05, 0.055, 0.05), rust=0.75)
    b.material("yellow", kind="paint_metal", color=(0.78, 0.55, 0.06), rust=0.6)
    b.material("grey", kind="paint_metal", color=(0.3, 0.31, 0.3), rust=0.6)
    # half metallic: a fully metallic surface has little to reflect in the game and renders near black
    b.material("steel", kind="metal", color=(0.27, 0.26, 0.25), metal=0.45, rough=0.55, rust=0.8)
    b.material("chrome", kind="metal", color=(0.62, 0.62, 0.62), metal=0.45, rough=0.25, rust=0.2)
    b.material("rubber", kind="rubber")
    # old timber gone silver-grey in the weather
    b.material("oak", kind="wood", wood=((0.24, 0.2, 0.15), (0.11, 0.085, 0.06)), under=(0.3, 0.23, 0.15), rough=0.75,
               dust=0.3, scratch=0.4)
    b.material("stone", kind="plastic", color=(0.48, 0.46, 0.42), rough=0.95, dust=0.9, grime=0.7, scratch=0.15)
    b.material("concrete", kind="plastic", color=(0.42, 0.41, 0.38), rough=0.95, dust=0.8, grime=0.8, scratch=0.2)


def bar(b, a, c, w, mat, segs=4):
    """A square-ish bar from a to c (an angle iron, a strut, a strap)."""
    b.tube([a, c], w, mat, segs)


def ring(b, r0, r1, x0, x1, n, mat, skip=(), texel=0.6):
    """A flat ring about the x axis (local), from radius r0 to r1 and x0 to x1, in n straight segments. Segments
    in `skip` are left out (broken away); their neighbours get end faces."""
    for i in range(n):
        if i in skip:
            continue
        a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n
        prof = [(r0 * math.cos(a0), r0 * math.sin(a0)), (r1 * math.cos(a0), r1 * math.sin(a0)),
                (r1 * math.cos(a1), r1 * math.sin(a1)), (r0 * math.cos(a1), r0 * math.sin(a1))]
        # the outline in (y, z) is counter-clockwise seen from +x; its ends meet the neighbours unless they're gone
        ends = []
        if (i - 1) % n not in skip:
            ends.append(0)          # inner a0 to outer a0
        if (i + 1) % n not in skip:
            ends.append(2)          # outer a1 to inner a1
        b.extrude(prof, x0, x1, mat, skip_edges=ends, texel=texel)


# ---- the mill's waterwheel ---------------------------------------------------------------------------------------
def waterwheel():
    """The mill's old overshot wheel, standing dry in its race: two rims on eight spokes a side, the buckets between
    them (some gone), the octagonal hub on an iron-banded axle that runs out of the block to the mill wall (+x)."""
    b = Builder("cgMillWaterwheelModel")
    b.block = dict(dim=(2, 5, 5), title="Waterwheel", wear=1.2)
    materials(b)
    R0, R1, W, N = 2.02, 2.45, 0.46, 24
    cz = 2.5
    gone = {3, 4, 11, 17}                                # buckets fallen out
    with b.at(loc=(0, 0, cz)):
        for sx in (-1, 1):
            broken = {14} if sx > 0 else set()           # a piece of the near rim gone
            ring(b, R0, R1, sx * W - 0.05, sx * W + 0.05, N, "oak", skip=broken)
            for k in range(8):                           # the spokes, the far side turned half a step
                a = math.degrees(2 * math.pi * (k + 0.5 * (sx > 0)) / 8)
                if sx > 0 and k == 5:
                    continue                             # a spoke gone
                with b.at(rot=(a, 0, 0)):
                    top = R0 if not (sx < 0 and k == 2) else 1.3     # one snapped short
                    b.box((sx * W - 0.06, -0.06, 0.3), (sx * W + 0.06, 0.06, top), "oak", texel=0.6)
        # the soles (the back of the buckets) and the bucket boards, cranked like an overshot wheel's
        for i in range(N):
            if i in gone:
                continue
            a = 360.0 * (i + 0.5) / N
            with b.at(rot=(a, 0, 0)):
                hw = R0 * math.tan(math.pi / N)
                b.box((-W + 0.05, -hw, R0 - 0.04), (W - 0.05, hw, R0), "oak", skip="LR", texel=0.6)
                with b.at(loc=(0, hw - 0.02, R0), rot=(-25, 0, 0)):
                    b.box((-W + 0.05, -0.018, 0), (W - 0.05, 0.018, R1 - R0 + 0.02), "oak", skip="LR", texel=0.6)
        # a bucket hanging off by one end
        with b.at(rot=(360.0 * 4.5 / N, 0, 0)):
            with b.at(loc=(W - 0.05, 0, R0), rot=(0, 35, 0)):
                b.box((-0.85, -0.12, -0.02), (0, 0.12, 0.02), "oak", texel=0.6)
        # the hub, the iron bands, the axle out to the wall
        with b.at(rot=(0, 90, 0)):
            with b.at(loc=(0, 0, -0.6)):
                b.cyl(0.36, 1.2, "oak", 8, texel=0.6)
            for z in (-0.55, 0.45):
                with b.at(loc=(0, 0, z)):
                    b.cyl(0.375, 0.1, "iron", 8, caps="", texel=0.5)
            with b.at(loc=(0, 0, -0.75)):
                b.cyl(0.17, 1.75, "iron", 12, texel=0.6)
        # iron straps where the spokes meet the rims
        for k in range(8):
            a = 2 * math.pi * k / 8
            y, z = R0 * math.cos(a), R0 * math.sin(a)
            bar(b, (-W - 0.06, y, z), (-W + 0.06, y, z), 0.03, "iron")
    for half, z0, z1 in ((2.4, -0.95, 0.95), (1.95, 0.95, 1.75), (1.95, -1.75, -0.95), (1.2, 1.75, 2.45), (1.2, -2.45, -1.75)):
        b.collider((-0.55, -half, cz + z0), (0.55, half, cz + z1))         # stepped to the round
    return b


# ---- the millstones ----------------------------------------------------------------------------------------------
def millstones():
    """A pair of millstones on their timber hurst: the frame, the wooden tun round the stones (a stave gone, the
    runner stone showing), the horse with the hopper over it, the shoe, the meal spout on the front with a sack
    hung under it."""
    b = Builder("cgMillStonesModel")
    b.block = dict(dim=(3, 2, 3), title="Millstones", wear=1.15)
    materials(b)
    H = 0.75                                              # the hurst's floor
    for sx in (-1, 1):                                    # posts and the frame, all under the planks
        for sy in (-1, 1):
            b.box((sx * 1.3 - 0.11, sy * 1.3 - 0.11, 0), (sx * 1.3 + 0.11, sy * 1.3 + 0.11, H - 0.03), "oak", skip="T",
                  texel=0.6)
        b.box((sx * 1.3 - 0.1, -1.18, H - 0.23), (sx * 1.3 + 0.1, 1.18, H - 0.03), "oak", skip="FBT", texel=0.6)
    for sy in (-1, 1):
        b.box((-1.42, sy * 1.3 - 0.12, H - 0.25), (1.42, sy * 1.3 + 0.12, H - 0.03), "oak", texel=0.6)
    for k in range(5):                                    # the deck planks, out to the frame's edge on every side
        x = -1.42 + 0.568 * (k + 0.5)
        b.box((x - 0.279, -1.42, H - 0.03), (x + 0.279, 1.42, H), "oak", texel=0.6)

    # the bed stone just shows under the tun, the tun's staves round the runner
    with b.at(loc=(0, 0, H)):
        b.cyl(0.78, 0.12, "stone", 24, texel=0.6)
        n = 16
        for i in range(n):
            if i == 13:
                continue                                  # a stave gone: the runner shows
            a = 2 * math.pi * (i + 0.5) / n
            with b.at(loc=(0.73 * math.cos(a), 0.73 * math.sin(a), 0.12), rot=(0, 0, math.degrees(a))):
                b.box((-0.025, -0.15, 0), (0.025, 0.15, 0.42), "oak", texel=0.5)
        for z in (0.2, 0.47):                             # iron hoops round the tun
            with b.at(loc=(0, 0, 0.12 + z)):
                b.tube(parts.ring_pts(0.765, 20), 0.012, "iron", 4, closed=True)
        with b.at(loc=(0, 0, 0.14)):
            b.cyl(0.68, 0.24, "stone", 24, texel=0.6)     # the runner
        with b.at(loc=(0, 0, 0.54)):                      # the tun's lid boards, a hole in the middle for the feed
            for x in (-0.45, -0.15, 0.15, 0.45):
                half = math.sqrt(max(0.0, 0.73 ** 2 - (abs(x) + 0.15) ** 2))
                if abs(x) < 0.2:
                    for s in (-1, 1):
                        b.box((x - 0.15, s * 0.14 if s > 0 else -half, 0), (x + 0.15, half if s > 0 else -0.14, 0.03),
                              "oak", texel=0.5)
                else:
                    b.box((x - 0.15, -half, 0), (x + 0.15, half, 0.03), "oak", texel=0.5)
        # the horse: two A-frames on the lid carrying the hopper
        for x in (-0.5, 0.5):
            bar(b, (x, -0.45, 0.57), (x, -0.25, 1.05), 0.03, "oak")
            bar(b, (x, 0.45, 0.57), (x, 0.25, 1.05), 0.03, "oak")
        bar(b, (-0.55, 0, 1.05), (0.55, 0, 1.05), 0.035, "oak")
        # the hopper: an upside-down pyramid of boards
        top, bot, z0, z1 = 0.42, 0.08, 0.75, 1.2
        for k in range(4):
            with b.at(rot=(0, 0, 90 * k)):
                b.quad((-bot, -bot, z0), (bot, -bot, z0), (top, -top, z1), (-top, -top, z1), "oak", texel=0.5)
                b.quad((-top, -top + 0.03, z1), (top, -top + 0.03, z1), (bot, -bot + 0.03, z0), (-bot, -bot + 0.03, z0),
                       "oak", texel=0.5)
        # the shoe from the hopper's mouth down to the eye
        b.box((-0.06, -0.3, 0.6), (0.06, 0.0, 0.66), "oak", texel=0.4)
        # the meal spout out of the tun's front, down past the deck's edge
        b.tube([(0, -0.72, 0.2), (0, -1.3, 0.06), (0, -1.435, -0.06), (0, -1.435, -0.28)], 0.06, "oak", 6)
    b.collider((-1.42, -1.42, 0), (1.42, 1.42, H))                         # the hurst: its deck can be stood on
    for hx, hy in ((0.76, 0.32), (0.55, 0.55), (0.32, 0.76)):
        b.collider((-hx, -hy, H), (hx, hy, H + 0.57))                      # the tun, stepped to the round
    b.collider((-0.42, -0.42, H + 0.57), (0.42, 0.42, H + 1.2))            # the hopper on its horse
    return b


# ---- the salvage yard's car crusher ------------------------------------------------------------------------------
def crusher():
    """A car crusher, the press head held up: the steel bed with a car flattened in it, four yellow posts, the
    beams and crosshead over the bed, the platen hung under it, two rams standing on top, the hoses down to the
    pump on the right end wall, the control box on the front right post. The front (-y) is the yard side, open to
    load from."""
    b = Builder("cgYardCrusherModel")
    b.block = dict(dim=(7, 7, 3), title="Car Crusher", wear=1.4)
    materials(b)
    b.material("car", kind="paint_metal", color=(0.12, 0.25, 0.4), rust=0.9)
    b.material("glass", kind="plastic", color=(0.12, 0.15, 0.15), rough=0.05, dust=0.6, grime=0.5)
    X, Y = 3.45, 1.45
    # the bed: a thick plate, the back and the end walls
    b.box((-X, -Y, 0), (X, Y, 0.3), "steel", texel=0.6)
    b.box((-X, Y - 0.25, 0.3), (X, Y, 0.95), "yellow", texel=0.6)
    for sx in (-1, 1):
        b.box((sx * X - (0.25 if sx > 0 else 0), -Y + 0.3, 0.3), (sx * X + (0 if sx > 0 else 0.25), Y - 0.25, 0.95),
              "yellow", texel=0.6)
    b.box((-X, -Y, 0.3), (X, -Y + 0.3, 0.45), "yellow", texel=0.6)              # the low lip on the yard side
    # the car, a slab now: the body squashed down, a wheel rim showing at each corner, a bit of glass
    cx0, cx1, cy0, cy1 = -2.6, 2.4, -0.95, 0.95
    b.box((cx0, cy0, 0.3), (cx1, cy1, 0.62), "car", texel=0.6)
    b.box((cx0 + 1.0, cy0 + 0.2, 0.62), (cx1 - 1.2, cy1 - 0.2, 0.71), "car", skip="D", texel=0.6)   # the roof, flat
    for sx, x in ((-1, cx0 + 0.75), (1, cx1 - 0.75)):
        for sy in (-1, 1):
            with b.at(loc=(x, sy * (cy1 + 0.01), 0.46), rot=(-90 * sy, 0, 0)):
                b.cyl(0.24, 0.06, "rubber", 16, texel=0.5)
                b.cyl(0.14, 0.07, "steel", 10, texel=0.5)
    for x0, x1 in ((-1.2, -0.3), (0.4, 1.1)):
        b.box((x0, cy0 - 0.005, 0.52), (x1, cy0, 0.6), "glass", skip="B", texel=0.4)
    bar(b, (cx1 - 0.2, cy0, 0.62), (cx1 + 0.45, cy0 - 0.25, 0.9), 0.04, "car")   # a bumper sprung loose
    # the frame: four posts (a hair inside the bed's walls, up to the beams), the beams front and back, a tie across
    # each end, the crosshead between the ties
    PZ, HX = 4.0, X - 0.41
    posts = [(sx * (X - 0.21), sy * (Y - 0.21)) for sx in (-1, 1) for sy in (-1, 1)]
    for px, py in posts:
        b.box((px - 0.2, py - 0.2, 0.3), (px + 0.2, py + 0.2, PZ - 0.5), "yellow", skip="TD", texel=0.6)
    beams = [((-X, sy * (Y - 0.2) - 0.22, PZ - 0.5), (X, sy * (Y - 0.2) + 0.22, PZ)) for sy in (-1, 1)]
    ties = [((min(sx * HX, sx * (X - 0.02)), -Y + 0.42, PZ - 0.48), (max(sx * HX, sx * (X - 0.02)), Y - 0.42, PZ - 0.02))
            for sx in (-1, 1)]
    cross = ((-HX, -0.4, PZ - 0.45), (HX, 0.4, PZ - 0.01))
    for lo, hi in beams:
        b.box(lo, hi, "yellow", texel=0.6)
    for lo, hi in ties:
        b.box(lo, hi, "yellow", skip="FB", texel=0.6)
    b.box(*cross, "yellow", skip="LR", texel=0.6)
    # the platen, held up, its guides on the posts
    b.box((-X + 0.25, -Y + 0.25, 2.3), (X - 0.25, Y - 0.25, 2.62), "steel", texel=0.6)
    for sx in (-1, 1):
        gx = sorted((sx * (X - 0.45), sx * (X - 0.25)))
        b.box((gx[0], -0.5, 2.62), (gx[1], 0.5, 3.0), "steel", texel=0.5)
    # the rams: cylinders standing on the crosshead, rods down through it to the platen
    for x in (-1.6, 1.6):
        with b.at(loc=(x, 0, PZ)):
            b.cyl(0.28, 2.4, "yellow", 16, texel=0.6)
            with b.at(loc=(0, 0, 2.4)):
                b.cyl(0.32, 0.12, "yellow", 16, texel=0.5)
            with b.at(loc=(0, 0, -0.05)):
                b.cyl(0.36, 0.1, "yellow", 16, texel=0.5)
        with b.at(loc=(x, 0, 2.62)):
            b.cyl(0.11, PZ - 0.45 - 2.62, "chrome", 12, texel=0.5)
        hy = 0.6 if x < 0 else 0.45                      # the hose to the manifold on the right tie
        b.tube([(x + 0.25, 0.15, PZ + 2.25), (x + 0.5, hy, PZ + 1.9), (X - 0.25, hy, PZ + 0.6), (X - 0.22, hy, PZ + 0.2)],
               0.035, "rubber", 6)
    b.box((X - 0.35, 0.3, PZ - 0.02), (X - 0.08, 0.75, PZ + 0.22), "grey", skip="D", texel=0.5)      # the manifold
    # the pump on the right end wall, a hose up to the tie; the control box on the front right post's inner side
    b.box((X - 0.23, 0.2, 0.95), (X - 0.03, 0.8, 1.6), "grey", skip="D", texel=0.5)
    b.tube([(X - 0.12, 0.5, 1.6), (X - 0.12, 0.5, PZ - 0.48)], 0.035, "rubber", 6, caps=False)
    b.box((X - 0.71, -Y + 0.05, 1.2), (X - 0.41, -Y + 0.3, 1.7), "grey", skip="R", texel=0.5)
    for i, z in enumerate((1.35, 1.52)):
        with b.at(loc=(X - 0.56, -Y + 0.05, z), rot=(90, 0, 0)):
            b.cyl(0.035, 0.03, "rubber" if i else "yellow", 8)
    # the colliders follow the machine, so the bay is open and nothing invisible hangs between the beams
    b.collider((-X, -Y, 0), (X, Y, 0.45))                                  # the bed and its lip
    b.collider((cx0, cy0, 0.45), (cx1, cy1, 0.7))                          # the car
    b.collider((-X, Y - 0.25, 0.45), (X, Y, 0.95))                         # the back and the end walls
    for sx in (-1, 1):
        ex = sorted((sx * X, sx * (X - 0.25)))
        b.collider((ex[0], -Y + 0.3, 0.45), (ex[1], Y - 0.25, 0.95))
    for px, py in posts:
        b.collider((px - 0.2, py - 0.2, 0.45), (px + 0.2, py + 0.2, PZ - 0.5))
    for lo, hi in (*beams, *ties, cross):
        b.collider(lo, hi)
    b.collider((-X + 0.25, -Y + 0.25, 2.3), (X - 0.25, Y - 0.25, 2.62))    # the platen
    for x in (-1.6, 1.6):
        b.collider((x - 0.36, -0.36, PZ), (x + 0.36, 0.36, PZ + 2.52))     # the rams
    return b


# ---- the salvage yard's crane ------------------------------------------------------------------------------------
def crane():
    """The yard crane's mast and jib, to stand on the NE tower's deck by its cab: a lattice mast two wide and one
    deep, the tower head over it, a lattice jib out to the left (-x) with the hook block at its end and the magnet
    hanging under it on its chains, the counter-jib with its concrete weights to the right, pendants from the head."""
    b = Builder("cgYardCraneModel")
    b.block = dict(dim=(2, 10, 1), title="Yard Crane", wear=1.35)
    materials(b)
    MX, MY, MZ = 0.85, 0.4, 8.6
    # the mast: four chords, braced zigzag on every face, a plate on top
    for sx in (-1, 1):
        for sy in (-1, 1):
            bar(b, (sx * MX, sy * MY, 0), (sx * MX, sy * MY, MZ), 0.05, "yellow")
            b.box((sx * MX - 0.12, sy * MY - 0.12, 0), (sx * MX + 0.12, sy * MY + 0.12, 0.04), "steel", texel=0.4)
    n = 10
    for i in range(n):
        z0, z1 = MZ * i / n, MZ * (i + 1) / n
        s = 1 if i % 2 else -1
        for y in (-MY, MY):
            bar(b, (-s * MX, y, z0), (s * MX, y, z1), 0.022, "yellow")
            bar(b, (-MX, y, z1), (MX, y, z1), 0.022, "yellow")
        for x in (-MX, MX):
            bar(b, (x, -s * MY, z0), (x, s * MY, z1), 0.022, "yellow")
    b.box((-MX - 0.1, -MY - 0.1, MZ), (MX + 0.1, MY + 0.1, MZ + 0.12), "steel", texel=0.5)
    # the jib: a triangular girder out to the left, its two bottom chords and the top chord
    JZ, JX = MZ + 0.12, -6.9
    JH = 0.75
    for y in (-0.35, 0.35):
        bar(b, (-MX, y, JZ + 0.05), (JX, y, JZ + 0.05), 0.04, "yellow")
    bar(b, (-MX, 0, JZ + JH), (JX + 0.3, 0, JZ + 0.25), 0.04, "yellow")
    k = 9
    for i in range(k + 1):
        x = -MX + (JX + 0.3 + MX) * i / k
        h = JH + (0.2 - JH) * i / k
        bar(b, (x, -0.35, JZ + 0.05), (x, 0.35, JZ + 0.05), 0.018, "yellow")
        if i < k:
            xn = -MX + (JX + 0.3 + MX) * (i + 1) / k
            for y in (-0.35, 0.35):
                bar(b, (x, y, JZ + 0.05), (xn, 0, JZ + h + (0.2 - JH) / k), 0.018, "yellow")
    # the counter-jib to the right with its weights
    for y in (-0.35, 0.35):
        bar(b, (MX, y, JZ + 0.05), (2.3, y, JZ + 0.05), 0.04, "yellow")
    b.box((MX + 0.2, -0.4, JZ + 0.05), (2.3, 0.4, JZ + 0.1), "steel", texel=0.5)
    for i, x in enumerate((1.25, 1.75)):
        b.box((x - 0.22, -0.45, JZ - 0.55), (x + 0.22, 0.45, JZ + 0.05), "concrete", texel=0.6)
    # the tower head and its pendants out to the jib's end and the counter-jib
    HZ = 9.85
    for sy in (-1, 1):
        bar(b, (-MX, sy * MY, MZ), (0, 0, HZ), 0.035, "yellow")
        bar(b, (MX, sy * MY, MZ), (0, 0, HZ), 0.035, "yellow")
    b.tube([(0, 0, HZ), (JX + 0.6, 0, JZ + 0.25)], 0.012, "steel", 5)
    b.tube([(0, 0, HZ), (2.2, 0, JZ + 0.1)], 0.012, "steel", 5)
    # the hook block at the jib's end, the wire down, the chains and the magnet
    hx = -6.5
    b.box((hx - 0.15, -0.2, JZ - 0.3), (hx + 0.15, 0.2, JZ + 0.05), "yellow", texel=0.4)
    with b.at(loc=(hx, -0.2, JZ - 0.15), rot=(90, 0, 0)):
        b.cyl(0.14, 0.03, "steel", 12, caps="T")
    MAG = 3.0
    b.tube([(hx, 0, JZ - 0.3), (hx, 0, MAG + 1.1)], 0.015, "steel", 5)
    b.box((hx - 0.08, -0.08, MAG + 0.95), (hx + 0.08, 0.08, MAG + 1.1), "steel", texel=0.3)
    for k_ in range(3):
        a = 2 * math.pi * k_ / 3
        b.tube([(hx, 0, MAG + 0.95), (hx + 0.45 * math.cos(a), 0.45 * math.sin(a), MAG + 0.38)], 0.012, "steel", 4)
    with b.at(loc=(hx, 0, MAG)):
        b.lathe([(0, 0), (0.72, 0), (0.74, 0.04), (0.74, 0.3), (0.6, 0.38), (0.12, 0.4), (0, 0.4)], "grey", segs=24,
                texel=0.6)
        for k_ in range(3):
            a = 2 * math.pi * k_ / 3
            with b.at(loc=(0.45 * math.cos(a), 0.45 * math.sin(a), 0.36)):
                b.cyl(0.05, 0.06, "steel", 8)
    b.collider((-MX - 0.15, -0.5, 0), (MX + 0.15, 0.5, MZ + 0.15))
    return b


MODELS = {"waterwheel": waterwheel, "millstones": millstones, "crusher": crusher, "crane": crane}


def build(variant="waterwheel"):
    return MODELS[variant]()
