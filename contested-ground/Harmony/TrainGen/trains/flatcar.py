"""A 60 ft bulkhead flatcar for lumber or pipe: a wooden plank deck between steel edge angles, a
steel bulkhead standing on each end with tapered posts braced outward, a cap channel along its
top and rungs up its outer face, a deep fish-belly centre sill under the middle, crossbearers
tapering out to the side sills, a row of stake pockets along both side sills and tie-down winches
hung under them, the hand brake on the B end's bulkhead, E couplers, sill steps and grab irons at
the corners, reflective strips, the air brake gear beside the centre sill. No load: the yard may
stack blocks on the deck.

Real proportions (a 60 ft bulkhead flat: 18.6 m over the end sills, the deck 2.9 m wide and
1.13 m above the rail, bulkheads 2.7 m tall over the deck, the centre sill's belly 0.36 m above
the rail at its deepest), riding on freight trucks 14 m apart.
"""
import random

from trains import kit
from trains.kit import TrainBuilder, wall

L = 18.6            # over the end sills
W = 2.9             # over the side sills (the deck's width)
HW = W / 2
DECK = 1.13         # the planks' top: the deck
SILL_Z = 0.69       # the side sill web's bottom (its flange hangs 0.03 below)
EDGE = 0.12         # the steel edge angle's width on the deck
END_SILL = 0.24     # the end sill's depth in from the end
BI = 0.5            # the bulkhead's outer face, in from the end sill's face
BT = 0.03           # the bulkhead sheet
TOP = DECK + 2.7    # the bulkhead's top
TRUCKS = 7.0        # truck centres at +-this
CW = 0.28           # half the centre sill's width
SUB = DECK - 0.07   # under the planks: the deck's sub plate top
POCKET_PITCH = 1.12
N_POCKETS = 13
POCKETS = [(k - (N_POCKETS - 1) / 2) * POCKET_PITCH for k in range(N_POCKETS)]
GAPS = [(POCKETS[k] + POCKETS[k + 1]) / 2 for k in range(N_POCKETS - 1)]
TRUCK_ZONE = (TRUCKS - 1.45, TRUCKS + 1.45)
# the bulkhead's posts (x across the end, its frame) and the bays between
POSTS = (-(HW - 0.06), -0.48, 0.48, HW - 0.06)
POST_HW = 0.06
BAY = 0.935         # the middle of the outer bays: rungs on the right, the brake wheel on the left (B)

# the centre sill's bottom edge along the car (y, z): shallow over the trucks and draft gear,
# the fish belly deep between the bolsters
BELLY = [(-(L / 2 - END_SILL), 0.64), (-8.5, 0.64), (-8.42, 0.86), (-5.5, 0.86), (-3.3, 0.36), (3.3, 0.36),
         (5.5, 0.86), (8.42, 0.86), (8.5, 0.64), (L / 2 - END_SILL, 0.64)]

VIEWS = ((-32, 12, 60), (148, 14, 60))
LOOK = ((-35, 14), (-90, 2), (145, 16), (0, 5), (180, 5), (-30, 50))


def belly_z(y):
    for (ya, za), (yb, zb) in zip(BELLY, BELLY[1:]):
        if ya <= y <= yb:
            return za + (zb - za) * (y - ya) / (yb - ya)
    return BELLY[0][1]


def across(b, y, prof, t, mat):
    """A member across the car at y, t either side of it: prof is its (x, z) outline,
    counter-clockwise seen from -y (x to the right, z up)."""
    with b.at((0, y, 0), rot=(0, 0, 90)):
        # turned: the extrude runs along y, the outline is drawn across the car
        b.extrude([(-x, z) for x, z in prof][::-1], -t, t, mat)


def side(b, s):
    """One side: the side sill with its flange and steel edge angle, stake pockets, winches hung
    under the sill, reflective strips, the COTS panel, steps and grab irons at the corners."""
    with wall(b, s, W, L):
        # the sill: a deep web the full length (its top under the edge angle, its foot on the flange)
        b.box((-L / 2, 0.0, SILL_Z), (L / 2, 0.1, DECK - 0.03), "paint", skip="TD")
        b.box((-L / 2, -0.04, SILL_Z - 0.03), (L / 2, 0.1, SILL_Z), "paint")
        # the steel edge angle wrapped over the sill's top edge, its leg on the deck
        b.box((-L / 2, -0.012, DECK - 0.03), (L / 2, EDGE, DECK + 0.012), "steel")
        # stake pockets: open boxes on the web, flush with the deck, a gusset under each
        for x in POCKETS:
            b.box((x - 0.08, -0.11, DECK - 0.34), (x + 0.08, -0.012, DECK - 0.004), "paint", mats={"T": "gap"})
            b.box((x - 0.05, -0.08, DECK - 0.44), (x + 0.05, 0.0, DECK - 0.34), "paint")
        # tie-down winches hung under the sill between the pockets, clear of the trucks
        for x in GAPS:
            if TRUCK_ZONE[0] < abs(x) < TRUCK_ZONE[1]:
                continue
            winch(b, x)
        # reflective strips low on the web
        for k in (0, 3, 6, 8, 11):
            x = GAPS[k]
            b.box((x - 0.18, -0.006, SILL_Z + 0.04), (x + 0.18, 0.0, SILL_Z + 0.13), "reflect", skip="B")
        # the COTS / load panel between two pockets
        kit.stencil_block(b, GAPS[4] - 0.2, GAPS[4] + 0.2, SILL_Z + 0.16, DECK - 0.07)
        # corner steps and the grab irons over them
        for sx in (-1, 1):
            x = sx * (L / 2 - 0.35)
            kit.sill_step(b, x, SILL_Z - 0.03, drop=0.28)
            kit.grab_iron(b, sx * (L / 2 - 0.3), 0.93, 0.36)


def winch(b, x):
    """A strap winch under the side sill: two hanger plates, the drum between them, the ratchet
    wheel and the square head for the winch bar on one end, the pawl over the ratchet."""
    z = SILL_Z - 0.15
    for dx in (-0.2, 0.18):
        b.box((x + dx, -0.07, z - 0.09), (x + dx + 0.02, 0.09, SILL_Z - 0.03), "frame")
    with b.at((x - 0.18, 0.0, z), rot=(0, 90, 0)):
        b.cyl(0.06, 0.36, "steel", segs=12, caps="")
    with b.at((x - 0.18, 0.0, z), rot=(0, 90, 0)):
        b.cyl(0.075, 0.05, "hose", segs=12, caps="T")  # a few turns of strap left on it
    with b.at((x + 0.2, 0.0, z), rot=(0, 90, 0)):
        b.cyl(0.085, 0.035, "frame", segs=12)        # ratchet
        with b.at((0, 0, 0.035)):
            b.cyl(0.035, 0.07, "frame", segs=4)      # the head
    b.box((x + 0.2, -0.03, z + 0.07), (x + 0.235, 0.03, SILL_Z - 0.03), "frame")  # pawl


def bulkhead(b, e):
    """A bulkhead in an end's frame: the sheet, tapered posts braced out toward the end, a cap
    channel along the top, stiffeners across the bays, rungs on the right; the hand brake on the
    left on the B end. Its origin is the sheet's outer face."""
    with b.at((0, BI, 0)):
        b.box((-HW, 0.0, DECK), (HW, BT, TOP - 0.14), "paint", skip="TD")
        # the posts: deep where they meet the deck, shallow at the top
        prof = [(-0.42, DECK), (0.0, DECK), (0.0, TOP - 0.14), (-0.12, TOP - 0.14)]
        for x in POSTS:
            b.extrude(prof, x - POST_HW, x + POST_HW, "paint", skip_edges=(0, 1))
            # a foot plate on the end platform
            b.box((x - POST_HW - 0.03, -0.45, DECK), (x + POST_HW + 0.03, 0.0, DECK + 0.015), "paint", skip="D")
        # the top cap: a channel over the sheet and the posts' tops
        b.box((-HW, -0.16, TOP - 0.14), (HW, BT + 0.05, TOP), "paint")
        b.box((-HW, BT + 0.05, TOP - 0.24), (HW, BT + 0.07, TOP), "paint", skip="F")  # its inner flange
        # stiffeners across the bays
        for z in (DECK + 0.68, DECK + 1.6):  # between the rungs
            for xa, xb in zip(POSTS, POSTS[1:]):
                b.box((xa + POST_HW, -0.07, z - 0.04), (xb - POST_HW, 0.0, z + 0.04), "paint", skip="B")
        # rungs up the right-hand bay
        kit.ladder(b, BAY, DECK + 0.45, DECK + 2.29, width=0.4, standoff=0.12, stiles=False)
        if e == "B":
            kit.brake_wheel(b, -BAY, DECK + 1.5, standoff=0.3)
            # the chain from the housing down through the deck
            kit.bar(b, [(-BAY, -0.1, DECK + 1.0), (-BAY, -0.1, DECK)], 0.012, "frame", segs=5)
            b.box((-BAY - 0.05, -0.15, DECK), (-BAY + 0.05, -0.05, DECK + 0.03), "frame", skip="D")  # chain guide
        # the inner face: a load notice board
        with b.at((0, BT, 0), rot=(0, 0, 180)):
            kit.stencil_block(b, -0.45, 0.45, DECK + 1.55, DECK + 1.95)
            # wear strips the loads have rubbed bright
            for z in (DECK + 0.35, DECK + 1.1):
                b.box((-HW + 0.1, -0.012, z), (HW - 0.1, 0.0, z + 0.1), "steel", skip="B")


def end(b, e):
    """An end: the end sill under the steel end platform, the coupler, grab irons, the lift lever's
    bracket, and the bulkhead."""
    with wall(b, e, W, L):
        # end sill between the side sills, under the platform
        b.box((-HW + 0.1, 0.0, SILL_Z - 0.03), (HW - 0.1, END_SILL, DECK - 0.03), "paint", skip="LRT")
        # the edge angle across the end and the steel end platform out to the bulkhead
        b.box((-HW + EDGE, -0.012, DECK - 0.03), (HW - EDGE, EDGE, DECK + 0.012), "steel")
        # (it runs on under the bulkhead sheet to the planks' ends)
        b.box((-HW + EDGE, EDGE, DECK - 0.03), (HW - EDGE, BI + BT, DECK), "steel", skip="LRF", mats={"D": "under"})
        with b.at((0, 0, 0)):
            kit.coupler(b)
        # a bracket the uncoupling lever's end rests in, on the end sill
        b.box((-1.33, -0.05, DECK - 0.15), (-1.2, -0.012, DECK + 0.1), "frame")
        # end grab irons on the sill at both corners
        kit.grab_iron(b, HW - 0.4, 0.92, 0.4, 0.08)
        kit.grab_iron(b, -HW + 0.3, 0.8, 0.3, 0.08)
        bulkhead(b, e)


def deck(b):
    """The plank deck between the bulkheads: lengthwise planks in staggered lengths, a little
    worn and uneven, one piece gone, on a dark sub plate that shows through the joints."""
    y1 = L / 2 - BI - BT
    b.box((-HW + 0.1, -y1, SUB - 0.03), (HW - 0.1, y1, SUB), "under", mats={"T": "gap"})
    rng = random.Random(60)
    x0, x1 = -HW + EDGE, HW - EDGE
    n = 14
    pitch = (x1 - x0) / n
    for i in range(n):
        xa, xb = x0 + pitch * i + 0.006, x0 + pitch * (i + 1) - 0.006
        joints = sorted(rng.uniform(-y1 + 1.5, y1 - 1.5) for _ in range(rng.choice((2, 3))))
        ys = [-y1] + joints + [y1]
        for j, (ya, yb) in enumerate(zip(ys, ys[1:])):
            if i == 9 and j == 1:
                # a broken plank: a piece gone out of the middle of it
                mid = (ya + yb) / 2
                for a, c in ((ya, mid - 0.45), (mid + 0.45, yb)):
                    b.box((xa, a + 0.004, SUB), (xb, c - 0.004, DECK - rng.uniform(0.0, 0.008)), "wood", skip="D")
                continue
            b.box((xa, ya + 0.004, SUB), (xb, yb - 0.004, DECK - rng.uniform(0.0, 0.008)), "wood", skip="D")


def underframe(b):
    """The fish-belly centre sill with its bottom cover plate and web stiffeners, the body
    bolsters, crossbearers tapering out to the side sills, cross ties past the bolsters, and the
    air brake gear."""
    top = SUB - 0.03
    # the centre sill: its side outline extruded across the car, up under the end platforms
    prof = BELLY + [(BELLY[-1][0], DECK - 0.03), (BELLY[0][0], DECK - 0.03)]
    b.extrude(prof, -CW, CW, "under")
    # the cover plate under the belly, a little wider than the webs
    for (ya, za), (yb, zb) in zip(BELLY[3:6], BELLY[4:7]):
        b.extrude([(ya, za - 0.025), (yb, zb - 0.025), (yb, zb), (ya, za)], -CW - 0.04, CW + 0.04, "under")
    # web stiffeners
    y = -5.2
    while y <= 5.21:
        z = belly_z(y)
        for sx in (-1, 1):
            xa, xb = (CW, CW + 0.03) if sx > 0 else (-CW - 0.03, -CW)
            b.box((xa, y - 0.04, z + 0.02), (xb, y + 0.04, top), "under", skip="T")
        y += 0.8
    # body bolsters over the trucks
    for sy in (-1, 1):
        across(b, sy * TRUCKS, [(-HW + 0.1, DECK - 0.26), (-CW - 0.02, 0.86), (CW + 0.02, 0.86), (HW - 0.1, DECK - 0.26),
                                (HW - 0.1, top), (-HW + 0.1, top)], 0.24, "under")
        with b.at((0, sy * TRUCKS, 0.86)):
            b.cyl(0.21, 0.04, "frame", segs=16, caps="D")  # the centre bowl
        for sx in (-1, 1):
            b.box((sx * 0.62 - 0.1, sy * TRUCKS - 0.13, 0.86), (sx * 0.62 + 0.1, sy * TRUCKS + 0.13, DECK - 0.24),
                  "frame", skip="T")  # side bearings
    # crossbearers: deep at the centre sill, tapering out to the side sills
    for y in (-3.9, -1.7, 1.7, 3.9):
        zc = max(belly_z(y) + 0.12, 0.45)
        across(b, y, [(-HW + 0.1, SILL_Z + 0.02), (-CW, zc), (CW, zc), (HW - 0.1, SILL_Z + 0.02), (HW - 0.1, top),
                      (-HW + 0.1, top)], 0.05, "under")
        # a bottom flange along each arm
        for sx in (-1, 1):
            xa, xb = (CW, HW - 0.1) if sx > 0 else (-HW + 0.1, -CW)
            za, zb = (zc, SILL_Z + 0.02) if sx > 0 else (SILL_Z + 0.02, zc)
            across(b, y, [(xa, za - 0.02), (xb, zb - 0.02), (xb, zb), (xa, za)], 0.09, "under")
    # cross ties: shallow channels between the crossbearers, and past the bolsters
    for y in (0.0, -5.0, 5.0):
        b.box((-HW + 0.1, y - 0.05, top - 0.16), (HW - 0.1, y + 0.05, top), "frame", skip="T")
    for y in (-8.65, 8.65):
        b.box((-HW + 0.1, y - 0.05, DECK - 0.19), (HW - 0.1, y + 0.05, DECK - 0.03), "frame", skip="T")
    # the air brake gear, beside the centre sill on the car's left
    with b.at((-0.82, -3.65, 0.8), rot=(-90, 0, 0)):
        b.cyl(0.21, 1.55, "under", segs=18)                       # the reservoir
    for y in (-3.35, -2.35):
        b.box((-1.06, y - 0.03, 0.8), (-1.02, y + 0.03, top), "frame", skip="T")  # its hangers
        b.box((-0.62, y - 0.03, 0.8), (-0.58, y + 0.03, top), "frame", skip="T")
    b.box((-0.84, -1.25, 0.68), (-0.54, -0.85, 1.0), "under")      # the control valve
    b.box((-0.88, -1.2, 0.74), (-0.84, -0.9, 0.86), "frame")       # its pipe bracket
    with b.at((-0.62, 2.3, 0.82), rot=(-90, 0, 0)):
        b.cyl(0.17, 0.5, "under", segs=16)                        # the brake cylinder
    with b.at((-0.62, 2.8, 0.82), rot=(-90, 0, 0)):
        b.cyl(0.03, 0.35, "frame", segs=6)                        # its push rod
    kit.bar(b, [(-0.62, 3.15, 0.82), (-0.45, 3.3, 0.8), (-0.45, 5.5, 0.8)], 0.02, "frame", segs=6)  # to the B truck
    kit.bar(b, [(-0.62, 2.3, 0.82), (-0.45, 1.5, 0.78), (-0.45, -5.5, 0.8)], 0.02, "frame", segs=6)  # to the A truck
    kit.bar(b, [(-0.82, -2.08, 0.88), (-0.66, -1.25, 0.88)], 0.018, "frame", segs=6)  # reservoir to valve
    kit.bar(b, [(-0.54, -1.05, 0.96), (-0.52, 2.3, 0.96)], 0.016, "frame", segs=6)  # valve to cylinder
    kit.bar(b, [(-0.34, -(L / 2 - 0.3), 0.95), (-0.34, L / 2 - 0.3, 0.95)], 0.02, "frame", segs=6)  # train line
    # the brake chain from the B end's bulkhead under the deck to the rigging
    kit.bar(b, [(0.935, L / 2 - BI + 0.1, DECK - 0.05), (0.935, L / 2 - BI + 0.1, 0.98), (0.62, 5.6, 0.82),
                (-0.45, 5.5, 0.8)], 0.012, "frame", segs=5)


def build():
    b = TrainBuilder("cgTrainFlatcar")
    kit.materials(b, dict(title="Bulkhead flatcar", rust=0.9))
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        end(b, e)
    deck(b)
    underframe(b)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    # colliders: the deck and its sills, the two bulkheads, the belly under the middle
    b.collider((-HW, -L / 2, SILL_Z), (HW, L / 2, DECK))
    for sy in (-1, 1):
        ya, yb = sorted((sy * (L / 2 - BI + 0.06), sy * (L / 2 - BI - BT)))
        b.collider((-HW, ya, DECK), (HW, yb, TOP))
    b.collider((-CW, -3.3, 0.36), (CW, 3.3, SILL_Z))
    kit.describe(b, L, W + 0.22, TOP, trucks, livery=dict(x=(0.55, L - 0.55), z=(SILL_Z + 0.01, DECK - 0.03)),
                 kind="flatcar", palette="flatcar", deck=DECK, wrecks=("derailed",), loot=False)
    return b
