"""cg_base_railyard: the tier 5 fort. A freight yard on a branch line that survivors walled in and made their
stronghold: a crib wall of stacked railway ties round the yard, a rail-iron parapet on it, and the yard's freight cars
pulled up end to end on the east siding to close that side. The walk runs on the crib wall's top and along the car
roofs, over the gate on a steel signal gantry, so the round is a loop through four towers that are each something
else: the brick signal box, the yard's water tower (the lookout on a deck under the tank), a steel floodlight tower
and a tower cribbed up out of ties. Inside: the depot (the quartermaster at the ticket window, the dispatch room, the
mess and kitchen in the old baggage room), the brick engine shed over the shed road with a switcher locomotive in for
repair (the workshop: workbench, forge, chemistry station, cement mixer), the crew bunkhouse and washroom, the goods
shed and its dock with a boxcar at it, the turntable in the middle of the yard, a caboose, stacked rails and ties, a
gantry crane, the fuel tank, the generator and the water column.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3; 96 x 96):
- Track: gauge 2 (four cells across: ties in the ballast at y 2, a rail on the west edge of the second cell and the
  east edge of the third; E-W track the same turned). The lead comes in through the gate (x 43-46) to the turntable
  (centred on 45.0, 50.0), which turns it north into the engine shed or onto the west spoke (the goods shed siding)
  and the east spoke (the caboose); the east siding (x 87-90) under the freight cars has its own buffer stops.
  Outside the gate the rails are gone (they are the parapet), only ties are left.
- Crib wall: x 4-6 west, z 8-10 south, z 89-91 north, solid ties six high (y 3-8), the walk (WALK, feet y 9) on its
  inner two cells, a parapet of rail iron and rusty sheet on the outer cell. The east side is the cars: a boxcar, a
  hopper of ballast, a tank car and a second boxcar, end to end from z 22, cribbed underneath and on the outer side
  between their wheels, the walk on their roofs (running boards, plate bridges over the couplers).
- Gate (x 41-52 on the south wall, no door): the walk crosses it on the signal gantry, a steel deck at WALK between
  lattice girders with the yard's signals hung on its road side. A barrier chicane on the road outside.
- Towers: SW the signal box (x 4-14, z 8-15: brick locking room, the operating room at WALK with the lever frame, the
  walk going through it); SE the crib tower (x 83-91, z 8-16, lookout LOOK y 12); NE the water tower (x 83-91, z 83-91,
  lookout under the tank); NW the floodlight tower (x 4-12, z 83-91, steel). Three steps up from the walk to each
  lookout; the signal box is level with it.
- Sentries walk SW -> gantry -> SE -> cars -> NE -> N wall -> NW -> W wall -> SW.

No sleepers, no loot room, no traps, no locked doors.
"""
import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import BRICK, C, M, W, sign                       # noqa: E402,F401
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

SX, SY, SZ = 96, 40, 96
SITE = FortSite("cg_base_railyard", 5, (SX, SY, SZ), theme="cgfort")
b = SITE.b
rng = SITE.rng

FAILED = []


def _noted(fn, label):
    def call(*a, **k):
        ok = fn(*a, **k)
        if not ok:
            why = ""
            if label in ("back", "face"):
                try:
                    (f.back_to if label == "back" else f.face)(b, *a, **k)
                except Exception as e:             # noqa: BLE001 - the reason, for the build log
                    why = str(e)[:120]
            FAILED.append((label, a[:5], why))
        return ok
    return call


SITE.back, SITE.face, SITE.lay = _noted(SITE.back, "back"), _noted(SITE.face, "face"), _noted(SITE.lay, "lay")

G = GROUND
WALK = G + 6               # wall-walk feet: the crib's top course is y 8
LOOK = WALK + 3            # tower lookout feet
ST = "steelShapes:"
WOOD = W + "cube"
STEELC = ST + "cube"
STAIR_W = W + "stairsFilledVerticalUV"
STAIR_C = "concreteShapes:stairsFilledVerticalUV"
RAIL_ONLY = ST + "catwalkV2RailOnly"
RAIL_ONLY_CORNER = ST + "catwalkV2RailOnlyCorner"

TIE = [86, 86, 120, 67, 86, 120]         # creosoted ties: WoodPaneling_burnt, a banded one, Wood_old
ROUGH = 11                 # Rough_cut_wood: stairs, running boards
BLACK = 12
RUST = P["rust"]
METAL = P["metal_base"]
RIVET = 18                 # Metal_rivet: the boxcars' riveted steel
ORANGE = 137               # Orange_metal_roof: the second boxcar, the switcher
GRAVEL = 5                 # Gravel: the ballast showing on the crib's top and in the hopper
YELLOW = P["yellow"]
IRON = 82                  # Wrought_iron_metal: frames, wheels, the sheet on the crib

# the ring
WX0, WZ0, WZ1 = 4, 8, 91   # outer lines of the west, south and north crib walls (each three thick, inward)
EAST_TX = 87               # the east siding's first cell: cars x 87-90
GATE = (41, 52)            # the gate opening in the south wall (x)
LEAD_TX = 43               # the lead and shed road: cells 43-46, rails on 44's west edge and 45's east edge
TT = (45.0, 50.0, 6.5)     # the turntable: centre (on cell corners) and radius
SPOKE_TZ = 48              # the E-W spokes: cells z 48-51

TOWERS = {"sw": (4, 8, 14, 15), "se": (83, 8, 91, 16), "ne": (83, 83, 91, 91), "nw": (4, 83, 12, 91)}


def put_air(x, y, z):
    if b.inb(x, y, z) and b.name(x, y, z) not in ("air", "child"):
        b.put(x, y, z, "air")


def rot_box(name, lo=None, hi=None):
    """The first rotation (0-23) whose bounding box matches the given corners (None: any), to 0.05."""
    for r in range(24):
        l, h = shapes.box(name, r)
        if all(abs(l[i] - v) < 0.05 for i, v in enumerate(lo or ()) if v is not None) and \
                all(abs(h[i] - v) < 0.05 for i, v in enumerate(hi or ()) if v is not None):
            return r
    raise shapes.UnknownShape(f"{name}: no rotation with box {lo} {hi}")


def in_tower(x, z, pad=0):
    return any(x0 - pad <= x <= x1 + pad and z0 - pad <= z <= z1 + pad for x0, z0, x1, z1 in TOWERS.values())


def tie_tex():
    return paint(rng.choice(TIE))


# ---- track ----------------------------------------------------------------------------------------------------------
RAIL = ST + "iBeamSmall"   # lying on the bottom edge of its cell: a 0.2 rail
RAIL_ROT = {s: shapes.rot_toward(RAIL, s, "bottom") for s in ("west", "east", "south", "north")}
WHEEL = ST + "plateRound"  # stood on its edge over a rail
WHEEL_ROT = {"west": rot_box(WHEEL, (0, 0, 0), (0.1, 1, 1)), "east": rot_box(WHEEL, (0.9, 0, 0), (1, 1, 1)),
             "south": rot_box(WHEEL, (0, 0, 0), (1, 1, 0.1)), "north": rot_box(WHEEL, (0, 0, 0.9), (1, 1, 1))}
TRACK_CELLS = set()        # (x, z) of every rail cell, kept clear of junk


def track(axis, c0, a0, a1, ties=True, rails=True, skip=()):
    """A length of track: along `axis` ("z": north-south, "x": east-west), across cells c0..c0+3, from a0 to a1.
    Ties every other cell in the ballast (y 2), rails at y 3 on the outer edges of the middle two cells."""
    for a in range(min(a0, a1), max(a0, a1) + 1):
        if a in skip:
            continue
        for k in range(4):
            x, z = (c0 + k, a) if axis == "z" else (a, c0 + k)
            if ties and a % 2 == 0:
                b.put(x, G - 1, z, WOOD, 0, tie_tex())
            if rails and k in (1, 2):
                edge = ("west" if k == 1 else "east") if axis == "z" else ("south" if k == 1 else "north")
                if b.is_air(x, G, z):
                    b.put(x, G, z, RAIL, RAIL_ROT[edge], paint(RUST))
                TRACK_CELLS.add((x, z))


def buffer_stop(axis, c0, a, toward):
    """A buffer stop at the end of a track: two steel posts on the rails, a beam across them at buffer height
    painted red, ties cribbed behind. `toward` is the direction the track runs into it."""
    da = 1 if toward in ("north", "east") else -1
    for k in range(4):
        x, z = (c0 + k, a) if axis == "z" else (a, c0 + k)
        put_air(x, G, z)
        if k in (1, 2):
            b.put(x, G, z, STEELC, 0, paint(RUST))
            b.put(x, G + 1, z, ST + "cubeTrimChevron", shapes.rot_facing(ST + "cubeTrimChevron", f.OPPOSITE[toward]),
                  paint(P["red"]))
        else:
            d.put_toward(b, x, G, z, ST + "cubeHalf", "bottom", tex=paint(RUST))
        bx, bz = (x, z + da) if axis == "z" else (x + da, z)
        if b.is_air(bx, G, bz):
            b.put(bx, G, bz, WOOD, 0, tie_tex())
        if k in (1, 2) and b.is_air(bx, G + 1, bz):
            d.put_toward(b, bx, G + 1, bz, W + "cubeHalf", "bottom", tex=tie_tex())


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    b.fill(WX0 + 3, G - 1, WZ0 + 3, SX - 5, G - 1, WZ1 - 3, "terrGravel")
    b.fill(48, G - 1, 0, 52, G - 1, 30, "terrAsphalt")               # the road in through the gate
    b.fill(53, G - 1, 26, 80, G - 1, 30, "terrAsphalt")              # and along the bunkhouse
    b.fill(38, G - 1, 14, 42, G - 1, 42, "terrConcrete")             # the depot platform
    b.fill(GATE[0], G - 1, 0, 47, G - 1, 7, "terrGravel")            # the old roadbed outside the gate


def tracks():
    tx = LEAD_TX
    cx, cz, r = TT
    track("z", tx, 0, int(cz - r) - 1, rails=False)                       # outside the gate the rails are gone
    track("z", tx, 0, 2, ties=False, rails=False)
    for z in range(0, 8):                                                  # some ties gone too
        if rng.random() < 0.35:
            for k in range(4):
                if b.name(tx + k, G - 1, z).startswith(W):
                    b.put(tx + k, G - 1, z, "terrGravel")
    track("z", tx, 8, int(cz - r) - 1, ties=False)                         # the lead, through the gate
    track("z", tx, int(cz + r) + 1, 84)                                    # the shed road
    track("x", SPOKE_TZ, 9, int(cx - r) - 1)                               # west spoke: the goods siding
    track("x", SPOKE_TZ, int(cx + r) + 1, 78)                              # east spoke
    track("z", EAST_TX, 17, 80)                                            # the east siding under the cars
    buffer_stop("z", tx, 85, "north")
    buffer_stop("x", SPOKE_TZ, 9, "west")
    buffer_stop("x", SPOKE_TZ, 79, "east")


def turntable():
    """A pit a block deep, a concrete coping round it, the bridge across it on the lead's line with its rails, the
    ring rail the bridge's ends run on."""
    cx, cz, r = TT
    for x in range(int(cx - r) - 2, int(cx + r) + 3):
        for z in range(int(cz - r) - 2, int(cz + r) + 3):
            dist = math.hypot(x + 0.5 - cx, z + 0.5 - cz)
            if dist <= r:
                b.put(x, G - 1, z, "air")
                b.put(x, G - 2, z, "terrConcrete")
                b.mark_inside(x, G - 1, z, x, G - 1, z)
                if r - 1 < dist:
                    d.put_toward(b, x, G - 1, z, ST + "plate", "bottom", tex=paint(RUST))      # the ring rail
            elif dist <= r + 1:
                b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(P["concrete"]))
    # the bridge: a steel girder deck flush with the ground on the lead's line, rails on it
    for z in range(int(cz - r), int(cz + r) + 1):
        for k in range(4):
            x = LEAD_TX + k
            if math.hypot(x + 0.5 - cx, z + 0.5 - cz) <= r + 0.3:
                b.put(x, G - 1, z, STEELC, 0, paint(METAL, top=P["tread"]))
                if k in (1, 2):
                    b.put(x, G, z, RAIL, RAIL_ROT["west" if k == 1 else "east"], paint(RUST))
                    TRACK_CELLS.add((x, z))
    # the operator's lever on the bridge's south end and a hand rail at each end
    SITE.keep |= {(x, G, z) for x in range(int(cx - r) - 1, int(cx + r) + 2) for z in range(int(cz - r) - 1, int(cz + r) + 2)}


# ---- the crib wall --------------------------------------------------------------------------------------------------
def crib_cells():
    """Every crib wall cell: (x, z, k) with k 0 the outer cell, 1 the middle, 2 the inner one; outside the towers and
    the gate."""
    out = []
    for k in range(3):
        for z in range(WZ0, WZ1 + 1):
            out.append((WX0 + k, z, k))
        for x in range(WX0, EAST_TX):
            out.append((x, WZ0 + k, k))
            out.append((x, WZ1 - k, k))
    seen = {}
    for x, z, k in out:
        seen[(x, z)] = min(k, seen.get((x, z), 9))
    return [(x, z, k) for (x, z), k in seen.items() if not in_tower(x, z) and not (z <= WZ0 + 2 and GATE[0] <= x <= GATE[1])]


def outward(x, z):
    if x <= WX0 + 2:
        return "west"
    if z <= WZ0 + 2:
        return "south"
    return "north"


def crib_tex(x, y, z, k):
    """The paint of one crib wall cell: courses of ties laid along the wall, a run of three or four cells one tie
    in one paint (the next course's joints break over it), the middle cell's top showing the ballast the crib
    holds."""
    side = outward(x, z)
    along = (z if side == "west" else x) + (2 if (y - G) % 2 else 0)
    r = random.Random(f"{along // 4}.{y}.{k}.{side}")
    base = r.choice([86, 86, 120, 120, 67])
    faces = {}
    if y == WALK - 1:
        faces["top"] = GRAVEL if k == 1 else base
    return paint(base, **faces)


CRIB_FACE = [W + "cubeTrimHalfSplit"] * 24 + [W + "cubeTrimHalfEdge", W + "cubeTrimHalfEdge2"] * 2 + \
    [W + f"cubeTrimDestroyed{i:02d}" for i in (1, 2, 3, 4, 5, 6, 8, 9)]


def crib_wall():
    """Ties stacked six high: the faces show the courses (a split face is two ties), a broken end now and then."""
    cells = crib_cells()
    for x, z, k in cells:
        for y in range(G, WALK):
            tex = crib_tex(x, y, z, k)
            face = outward(x, z) if k == 0 else f.OPPOSITE[outward(x, z)] if k == 2 else None
            if face and y < WALK - 1:
                r = random.Random(f"face{x}.{y}.{z}")
                name = r.choice(CRIB_FACE) if r.random() < 0.8 else WOOD
                if name != WOOD:
                    b.put(x, y, z, name, shapes.rot_facing(name, face), tex)
                    continue
            b.put(x, y, z, WOOD, 0, tex)
    SITE.crib = {(x, z): k for x, z, k in cells}


def parapet():
    """On the outer cell at WALK: rusty sheet on its outer edge; every fourth cell an old rail stood up as a post."""
    for (x, z), k in SITE.crib.items():
        if k != 0 or not b.is_air(x, WALK, z):
            continue
        side = outward(x, z)
        along = z if side == "west" else x
        if along % 4 == 0:                       # a length of rail iron set up as a post: a half-thick steel pier
            d.put_toward(b, x, WALK, z, ST + "cubeHalf", side, tex=paint(RUST))
        else:
            d.put_toward(b, x, WALK, z, ST + ("plateDestroyed" if rng.random() < 0.06 else "plate"), side,
                         tex=paint(rng.choice([IRON, IRON, METAL, 123])))


def walk_rails():
    """A steel rail along the yard edge of the walk's inner lane wherever it drops to the yard."""
    for (x, z), k in SITE.crib.items():
        if k != 2:
            continue
        side = {"west": "east", "south": "north", "north": "south"}[outward(x, z)]
        nx, nz = x + f.STEP[side][0], z + f.STEP[side][1]
        if (nx, nz) in SITE.crib or in_tower(nx, nz):
            continue
        if b.is_air(x, WALK, z) and b.is_air(nx, WALK - 1, nz) and (x, WALK, z) not in NO_RAIL:
            b.put(x, WALK, z, RAIL_ONLY, shapes.rot_edges(RAIL_ONLY, {side}), paint(RUST))


NO_RAIL = set()


# ---- freight cars (along z on the east siding) ------------------------------------------------------------------------
CAR_Y0 = G + 2             # body bottom; the underframe at G + 1, the wheels at G; the roof is the body's top (y 8)
COUPLERS = set()


def at(axis, c, a):
    """(x, z) of the cell `c` across and `a` along a track running along `axis`."""
    return (c, a) if axis == "z" else (a, c)


def sides(axis):
    """(low across side, high across side, low end, high end) of a track along `axis`."""
    return ("west", "east", "south", "north") if axis == "z" else ("south", "north", "west", "east")


def bogie(c0, a, axis="z"):
    """Two axles at a and a + 1: a wheel stood on each outer cell's inner edge over the rail, the spring plank."""
    lo, hi, _, _ = sides(axis)
    for aa in (a, a + 1):
        for c, edge in ((c0, hi), (c0 + 3, lo)):
            x, z = at(axis, c, aa)
            put_air(x, G, z)
            b.put(x, G, z, WHEEL, WHEEL_ROT[edge], paint(IRON))
        for c in (c0 + 1, c0 + 2):                        # the spring plank: a dark steel half block under the frame
            x, z = at(axis, c, aa)
            put_air(x, G, z)
            d.put_toward(b, x, G, z, ST + "cubeHalf", "top", tex=paint(IRON))


def underframe(c0, a0, a1, crib=True, axis="z"):
    """The frame at G + 1 the length of the car, couplers off both ends, the outer side cribbed with ties under it
    between the bogies (the survivors closed the gap a crawler would get through)."""
    lo, hi, lo_end, hi_end = sides(axis)
    for a in range(a0, a1 + 1):
        for c in range(c0, c0 + 4):
            b.put(*_y(at(axis, c, a), G + 1), STEELC, 0, paint(IRON))
    for a, end in ((a0 - 1, lo_end), (a1 + 1, hi_end)):
        for c, toward in ((c0 + 1, hi), (c0 + 2, lo)):
            x, z = at(axis, c, a)
            if b.is_air(x, G + 1, z):
                d.put_toward(b, x, G + 1, z, ST + "cubeQuarter", toward, f.OPPOSITE[end], tex=paint(IRON))
                COUPLERS.add((x, z))
    bogie(c0, a0 + 1, axis)
    bogie(c0, a1 - 2, axis)
    if crib:
        for a in range(a0 + 3, a1 - 2):
            x, z = at(axis, c0 + 3, a)
            put_air(x, G, z)
            b.put(x, G, z, WOOD, 0, tie_tex())


def _y(xz, y):
    return xz[0], y, xz[1]


def running_board(c0, a0, a1, tex=paint(ROUGH), axis="z"):
    """Wooden running boards down the middle of the roof, a pipe rail on both outer edges."""
    lo, hi, _, _ = sides(axis)
    for a in range(a0, a1 + 1):
        for c in (c0 + 1, c0 + 2):
            x, z = at(axis, c, a)
            if b.is_air(x, WALK, z):
                d.put_toward(b, x, WALK, z, W + "plate", "bottom", tex=tex)
        for c, edge in ((c0, lo), (c0 + 3, hi)):
            x, z = at(axis, c, a)
            if b.is_air(x, WALK, z):
                b.put(x, WALK, z, RAIL_ONLY, shapes.rot_edges(RAIL_ONLY, {edge}), paint(RUST))
        SITE.car_walk.update({at(axis, c, a) for c in range(c0, c0 + 4)})


SITE.car_walk = set()


def boxcar(c0, a0, length, tex, door_open=None, axis="z", walk=True):
    """A boxcar: the body four wide and four high on its frame, riveted steel, a sliding door each side in the
    middle (on the `door_open` side slid back from the doorway), the running boards on the roof."""
    a1 = a0 + length - 1
    lo, hi, _, _ = sides(axis)
    underframe(c0, a0, a1, axis=axis, crib=walk)
    for a in range(a0, a1 + 1):
        for c in range(c0, c0 + 4):
            for y in range(CAR_Y0, WALK):
                corner = a in (a0, a1) and c in (c0, c0 + 3)
                b.put(*_y(at(axis, c, a), y), ST + "cube" if corner else M + "cube", 0, paint(IRON) if corner else tex)
    mid = (a0 + a1) // 2
    for c, face, side in ((c0 - 1, hi, lo), (c0 + 4, lo, hi)):
        opened = door_open == side
        for a in range(mid - 1, mid + 2):
            x, z = at(axis, c, a)
            for y in range(CAR_Y0, WALK - 1):
                if opened:                                # the doorway: the car's inside, two cells deep, shows
                    for k in (0, 1):
                        cx, cz = at(axis, (c0 + k) if side == lo else (c0 + 3 - k), a)
                        put_air(cx, y, cz)
                        b.mark_inside(cx, y, cz, cx, y, cz)
                elif b.is_air(x, y, z):
                    d.put_toward(b, x, y, z, M + "plate", face, tex=tex)
            if b.is_air(x, WALK - 1, z):                  # the door track over it
                d.put_toward(b, x, WALK - 1, z, ST + "iBeamSmall", face, "top", tex=paint(15))
        if opened:                                        # the door slid back along the side
            for a in range(mid + 2, mid + 5):
                x, z = at(axis, c, a)
                for y in range(CAR_Y0, WALK - 1):
                    if b.is_air(x, y, z):
                        d.put_toward(b, x, y, z, M + "plate", face, tex=tex)
    if walk:
        running_board(c0, a0, a1, axis=axis)
    return a1


def hopper(x0, z0, length):
    """An open hopper heaped with ballast: steel sides with ribs outside, the ends sloped in, the load showing
    gravel, three discharge chutes under it between the bogies, planks laid across the load for the walk."""
    z1 = z0 + length - 1
    tex = paint(133)
    underframe(x0, z0, z1, crib=True)
    for z in range(z0, z1 + 1):
        for x in range(x0, x0 + 4):
            for y in range(CAR_Y0, WALK):
                inner = x in (x0 + 1, x0 + 2) and z0 < z < z1
                b.put(x, y, z, ST + "cube", 0, paint(GRAVEL) if inner and y == WALK - 1 else tex)
    # ribs on both sides, every second cell
    for z in range(z0, z1 + 1, 2):
        for x, face in ((x0 - 1, "east"), (x0 + 4, "west")):
            for y in range(CAR_Y0, WALK):
                if b.is_air(x, y, z):
                    d.put_toward(b, x, y, z, ST + "iBeamSmall", face, "south", tex=paint(133))
    # the load heaped over the sides' top on the outer cells
    for z in range(z0 + 1, z1):
        for x in (x0, x0 + 3):
            if rng.random() < 0.5 and b.is_air(x, WALK, z):
                d.put_toward(b, x, WALK, z, "concreteShapes:cubeEighth" if rng.random() < 0.5 else
                             "concreteShapes:plate", "bottom", tex=paint(GRAVEL))
    # the chutes: the frame's middle cells between the bogies dropped to a slope
    for z in (z0 + 4, (z0 + z1) // 2, z1 - 4):
        for x in (x0 + 1, x0 + 2):
            d.put_toward(b, x, G + 1, z, ST + "cubeHalf", "top", tex=paint(133))
    for z in range(z0, z1 + 1):
        for x in (x0 + 1, x0 + 2):
            if b.is_air(x, WALK, z):
                d.put_toward(b, x, WALK, z, W + "plate", "bottom", tex=paint(ROUGH))
        for x, edge in ((x0, "west"), (x0 + 3, "east")):
            if b.is_air(x, WALK, z):
                b.put(x, WALK, z, RAIL_ONLY, shapes.rot_edges(RAIL_ONLY, {edge}), paint(RUST))
    SITE.car_walk.update({(x, z) for x in range(x0, x0 + 4) for z in range(z0, z1 + 1)})
    return z1


def tank_car(x0, z0, length):
    """A tank car: a round tank four across on cradles (rounded corners from the 3 m round pieces), a dome in the
    middle, a railed walk along its top."""
    z1 = z0 + length - 1
    tex = paint(P["dark_grey"])
    underframe(x0, z0, z1)
    corner = ST + "cube3mCorner"
    for z in range(z0, z1 + 1):
        for x in range(x0, x0 + 4):
            for y in range(CAR_Y0, WALK):
                edge_x = "west" if x == x0 else "east" if x == x0 + 3 else None
                edge_y = "bottom" if y == CAR_Y0 else "top" if y == WALK - 1 else None
                if edge_x and edge_y:
                    d.put_toward(b, x, y, z, corner, f.OPPOSITE[edge_x], "top" if edge_y == "bottom" else "bottom", tex=tex)
                else:
                    b.put(x, y, z, STEELC, 0, tex)
    # the ends: a band a shade lighter where the heads are welded on
    for z in (z0, z1):
        for x in range(x0, x0 + 4):
            for y in range(CAR_Y0, WALK):
                if b.name(x, y, z) == STEELC:
                    b.set_paint(x, y, z, **{("south" if z == z0 else "north"): METAL})
    mid = (z0 + z1) // 2
    for z in range(z0, z1 + 1):
        x = x0 + 1
        if b.is_air(x, WALK, z):
            b.put(x, WALK, z, ST + "catwalkV2Rail", shapes.rot_edges(ST + "catwalkV2Rail", {"west", "east"}),
                  paint(METAL))
    for z in (mid, mid + 1):
        b.put(x0 + 2, WALK, z, ST + "pillar100", 0, tex)                     # the dome
    b.put(x0 + 2, WALK + 1, mid, ST + "pipeFlange", shapes.rot_toward(ST + "pipeFlange", "bottom")
          if abs(shapes.lean(ST + "pipeFlange")).max() >= 0.02 else 0, tex)
    SITE.car_walk.update({(x0 + 1, z) for z in range(z0, z1 + 1)})
    return z1


def coupling_gap(x0, z):
    """Between two cars: the outer face closed with sheet to the roof, a steel bridge plate at the roof's level."""
    for y in range(G, WALK - 1):
        if b.is_air(x0 + 3, y, z) or (x0 + 3, z) in COUPLERS:
            put_air(x0 + 3, y, z)
            d.put_toward(b, x0 + 3, y, z, M + "plate", "east", tex=paint(IRON))
    for x in range(x0, x0 + 4):
        b.put(x, WALK - 1, z, STEELC, 0, paint(METAL, top=P["tread"]))
        if x in (x0, x0 + 3) and b.is_air(x, WALK, z):
            b.put(x, WALK, z, RAIL_ONLY, shapes.rot_edges(RAIL_ONLY, {"west" if x == x0 else "east"}), paint(IRON))
    SITE.car_walk.update({(x, z) for x in range(x0, x0 + 4)})


CARS = [("box", 14, paint(RIVET)), ("hopper", 11, None), ("tank", 12, None), ("box", 14, paint(ORANGE))]
CAR_Z0, CAR_Z1 = 22, 75


def east_cars():
    track("z", EAST_TX, CAR_Z0, CAR_Z1)
    z = CAR_Z0
    for i, (kind, length, tex) in enumerate(CARS):
        if kind == "box":
            end = boxcar(EAST_TX, z, length, tex)
        elif kind == "hopper":
            end = hopper(EAST_TX, z, length)
        else:
            end = tank_car(EAST_TX, z, length)
        if i < len(CARS) - 1:
            coupling_gap(EAST_TX, end + 1)
        z = end + 2
    assert z - 2 == CAR_Z1, z


# ---- stubs, flights and the lookouts' common parts -------------------------------------------------------------------
def crib_block(x0, z0, x1, z1, y0=G, y1=WALK - 1):
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(y0, y1 + 1):
                b.put(x, y, z, WOOD, 0, tie_tex())


def stubs():
    """Crib ends at each end of the car line: they carry the flights up to the corner lookouts."""
    crib_block(EAST_TX, 17, EAST_TX + 3, CAR_Z0 - 1)
    crib_block(EAST_TX, CAR_Z1 + 1, EAST_TX + 3, 82)
    for z in range(17, CAR_Z0):
        for x in range(EAST_TX, EAST_TX + 4):
            b.set_paint(x, WALK - 1, z, top=GRAVEL)
    for z in range(CAR_Z1 + 1, 83):
        for x in range(EAST_TX, EAST_TX + 4):
            b.set_paint(x, WALK - 1, z, top=GRAVEL)


def wall_flight(x, z, climb, width, rail, outer=None):
    """Three solid steps of rough timber from the walk up to a lookout, the first step at (x, WALK, z), `width`
    lanes to the right of the climb; the parapet cell beside the outer lane (`outer`: its (dx, dz) from the lane)
    rises with the steps as cribbed ties."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    for i in range(-1, 3):
        for w in range(width):
            for y in range(WALK, WALK + 4):
                if i >= 0 or y > WALK:
                    put_air(x + dx * i + rx * w, y, z + dz * i + rz * w)
    f.stair_flight(b, x, WALK, z, climb, 3, width=width, name=STAIR_W, fill=WOOD, tex=paint(ROUGH), rail=rail,
                   guard=False)
    for i in range(3):
        for w in range(width):
            NO_RAIL.add((x + dx * i + rx * w, WALK, z + dz * i + rz * w))
        if outer:
            ox, oz = x + dx * i + outer[0], z + dz * i + outer[1]
            for y in range(WALK, WALK + i + 1):
                put_air(ox, y, oz)
                b.put(ox, y, oz, WOOD, 0, tie_tex())
            put_air(ox, WALK + i + 1, oz)
            d.put_toward(b, ox, WALK + i + 1, oz, W + "cubeHalf", "bottom", tex=tie_tex())
    for w in range(width):
        NO_RAIL.add((x - dx + rx * w, WALK, z - dz + rz * w))
        SITE.keep.add((x - dx + rx * w, WALK, z - dz + rz * w))


def lookout_rails(x0, z0, x1, z1, y, open_cells, sides):
    """Pipe rails on the given sides of a lookout's edge cells, except where a flight arrives (`open_cells`)."""
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            edges = {s for s, on in (("west", x == x0), ("east", x == x1), ("south", z == z0), ("north", z == z1))
                     if on and s in sides}
            if not edges or (x, z) in open_cells or not b.is_air(x, y, z):
                continue
            name = RAIL_ONLY if len(edges) == 1 else RAIL_ONLY_CORNER
            b.put(x, y, z, name, shapes.rot_edges(name, edges), paint(RUST))


def copy_part(part, layers, dx, dy, dz, skip=("ladder",), tex=None, only_air=True):
    """Copy some layers of a vanilla part into the prefab (its cell (x, y, z) to (x + dx, y + dy, z + dz)), into empty
    cells only: the lattice of the game's own water towers under our decks."""
    from prefab_builder import Builder
    tmp = Builder(16, 20, 16)
    tmp.stamp(part, 0, 0, 0)
    for z in range(16):
        for y in layers:
            for x in range(16):
                n = tmp.name(x, y, z)
                if n in ("air", "child") or n.startswith(skip) or "Sleeper" in n or n.startswith(("sleeper", "cnt")):
                    continue
                tx, ty, tz = x + dx, y + dy, z + dz
                if not b.inb(tx, ty, tz) or (only_air and not b.is_air(tx, ty, tz)):
                    continue
                try:
                    b.put(tx, ty, tz, n, tmp.rot(x, y, z), int(tmp.textures[z, y, x]) if tex is None else tex)
                except (AssertionError, ValueError):
                    continue                     # a multi-block piece with no room here


# ---- the signal box (SW) -------------------------------------------------------------------------------------------
BOX = TOWERS["sw"]
BOX_BRICK = 64             # Brick01: the red brick locking room
BOX_WOOD = 20              # Siding_green: the timber operating room above
BOX_ROOF = WALK + 3        # roof slab


def signal_box():
    x0, z0, x1, z1 = BOX
    SITE.shell(x0, z0, x1, z1, G - 1, BOX_ROOF, {"all": BOX_BRICK, "top": P["tarpaper"]}, mat=BRICK)
    for x in range(x0, x1 + 1):                      # the operating room's walls are timber
        for z in range(z0, z1 + 1):
            if x in (x0, x1) or z in (z0, z1):
                for y in range(WALK, BOX_ROOF + 1):
                    b.put(x, y, z, WOOD, 0, paint(BOX_WOOD))
    SITE.shells.append(((x0, WALK, z0, x1, BOX_ROOF - 1, z1), BOX_WOOD, WOOD))
    SITE.room("locking_room", "storage", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=5, floor=P["concrete"],
              wall=P["brick"], ceil=P["wood_ceiling"], lights=4, dress=0.5)
    SITE.room("signal_room", "office", x0 + 1, z0 + 1, x1 - 1, z1 - 1, y=WALK, h=3, floor=P["woodfloor"],
              wall=P["wainscot_oak"], ceil=P["wood_ceiling"], lights=4, dress=0.6)
    SITE.opening(x0 + 1, z1, x0 + 2, z1, WALK, h=2)        # the west walk comes in through the north wall
    SITE.opening(x1, z0 + 1, x1, z0 + 2, WALK, h=2)        # the south walk through the east wall
    SITE.door(9, G, z1, "commercialDoorV1Grey")            # the locking room's door to the yard
    SITE.keep |= {(9, G, z1 + 1), (9, G, z1 - 1)}
    # the stair from the locking room up through the floor, along the north wall
    f.stair_flight(b, x1 - 2, G, z1 - 1, "west", 6, width=1, name=STAIR_W, fill=WOOD, tex=paint(ROUGH), rail="left")
    SITE.keep |= {(x1 - 1, G, z1 - 1), (x0 + 1, WALK, z1 - 1), (x0 + 2, WALK, z1 - 1)}
    # the operating room's windows: glazed on the yard sides, shot out on the two outer sides
    SITE.windows("signal_room", "north", [3, 5, 6, 8], rows=(1,), kind="glass", rng_broken=0.3)
    SITE.windows("signal_room", "east", [3, 5], rows=(1,), kind="glass", rng_broken=0.3)
    for x in range(x0 + 1, x1, 2):
        for y in (WALK + 1,):
            put_air(x, y, z0)
    for z in range(z0 + 2, z1, 2):
        put_air(x0, WALK + 1, z)
    SITE.windows("locking_room", "north", [3, 6], rows=(2,), kind="glass", rng_broken=0.5)
    SITE.windows("locking_room", "east", [3, 5], rows=(2,), kind="glass", rng_broken=0.5)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, BOX_ROOF + 1, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(P["shingles"]), ends="woodShapes", ends_tex=paint(BOX_WOOD), inset=1,
                 inside_tex=paint(P["wood_ceiling"]))
    SITE.after_mouldings.append(signal_box_detail)


def signal_box_inside():
    x0, z0, x1, z1 = BOX
    # the lever frame along the south windows: a row of levers in their colours, a shelf of block instruments over
    lever = {0: P["red"], 1: P["red"], 2: YELLOW, 3: P["red"], 4: 12, 5: P["blue"]}
    for i, x in enumerate(range(x0 + 2, x0 + 8)):
        b.put(x, WALK, z0 + 1, ST + "pillar0.05Centered", 0, paint(lever[i]))
    SITE.face(x0 + 4, WALK, z0 + 3, "officeChair01Black", "south")
    SITE.back(x1 - 1, WALK, z1 - 2, "cntWoodBurningStove", "east")
    f.desk(b, rng, x0 + 7, WALK, z0 + 4, "south", chair="chairWood01", name="cntDeskWoodRandomLootHelper")
    SITE.face(x0 + 7, WALK + 1, z0 + 4, "radioHam", "south")
    SITE.keep |= {(x, WALK, z) for x in range(x0 + 1, x1) for z in (z0 + 2,)} | \
                 {(x1 - 1, WALK, z) for z in range(z0 + 1, z1)} | {(x, WALK, z1 - 2) for x in range(x0 + 1, x0 + 4)}
    # the locking room: the interlocking under the levers, cable runs, a bench
    for x in range(x0 + 2, x0 + 8):
        for y in (G, G + 1):
            d.put_toward(b, x, y, z0 + 1, ST + "iBeamSmall", "south", "west", tex=paint(RUST))
    SITE.back(x1 - 1, G, z0 + 1, "cntRollingToolBoxRandomLootHelperRed", "east")
    SITE.lay(x0 + 1, G, z0 + 3, "cntBarrelOilSingle00")
    SITE.lay(x0 + 1, G, z0 + 4, "palletBrownBoxesTop")


def signal_box_detail():
    x0, z0, x1, z1 = BOX
    d.course(b, x0, x1, z0, z1, G, strip=P["dark_grey"])
    d.course(b, x0, x1, z0, z1, WALK - 1, strip=P["white"])           # the floor line between brick and timber
    d.trim_windows(b, x0, x1, z0, z1, G, BOX_ROOF - 1, material="woodShapes", tex=paint(P["white"]))
    sign(SITE, "yard", x0 + 4, BOX_ROOF + 1, z1 + 1, facing="north", bg=P["white"], ink=12, board=False)


# ---- the crib tower (SE) -------------------------------------------------------------------------------------------
def crib_tower():
    x0, z0, x1, z1 = TOWERS["se"]
    crib_block(x0, z0, x1, z1, G, LOOK - 1)
    SITE.room("tie_store", "storage", x0 + 2, z0 + 2, x1 - 2, z1 - 2, h=4, floor=P["concrete"], wall=BLACK,
              ceil=BLACK, lights=0, dress=0.5)
    SITE.opening(x0 + 3, z1 - 1, x0 + 3, z1, G, h=3)                      # the way in from the yard
    SITE.keep |= {(x0 + 3, G, z1 + 1)}
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.set_paint(x, LOOK - 1, z, top=ROUGH)
    # tie breastwork on the two outer sides, rail-iron posts carrying the tin roof
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            out = "east" if x == x1 else "south" if z == z0 else None
            if out:
                d.put_toward(b, x, LOOK, z, W + "cubeHalf", out, tex=tie_tex())
    posts = [(x0, z0), (x1, z0), (x0, z1), (x1, z1), (x0 + 4, z0), (x1, z0 + 4), (x0 + 4, z1)]
    for x, z in posts:
        for y in (LOOK, LOOK + 1):
            put_air(x, y, z)
            b.put(x, y, z, ST + "pillar100", 0, paint(RUST))
    for x in range(x0 - 1, x1 + 2):
        for z in range(z0 - 1, z1 + 2):
            if not b.inb(x, LOOK + 2, z):
                continue
            inside = x0 <= x <= x1 and z0 <= z <= z1
            inward = [s for s, (dx, dz) in f.STEP.items() if x0 <= x + dx <= x1 and z0 <= z + dz <= z1]
            if inside:
                d.put_toward(b, x, LOOK + 2, z, M + "plate", "bottom", tex=paint(RUST))
            elif inward:
                d.put_toward(b, x, LOOK + 2, z, M + "plateHalf", "bottom", inward[0], tex=paint(RUST))
    b.put(x0 + 4, LOOK + 1, z0 + 4, "lanternOld_04", 0)
    b.light_on(x0 + 4, LOOK + 1, z0 + 4)


# ---- the water tower (NE) ------------------------------------------------------------------------------------------
TANK_FLOOR = LOOK + 3      # the tank's timber grillage (the lookout's roof)
SPOUT_ROT = rot_box(ST + "pipeStraight", (0, None, None), (1, None, None))       # a pipe along x


def water_tower():
    x0, z0, x1, z1 = TOWERS["ne"]
    for x in range(x0, x1 + 1):                          # the crib goes on under the tower on its outer sides
        for z in range(z0, z1 + 1):
            if x >= x1 - 2 or z >= z1 - 2:
                for y in range(G, WALK):
                    b.put(x, y, z, WOOD, 0, tie_tex())
    legs = [(x0 + 1, z0 + 1), (x0 + 1, z0 + 5), (x0 + 5, z0 + 1), (x0 + 5, z0 + 5)]
    for x, z in legs:
        b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(P["concrete"]))
        for y in range(G, LOOK - 1):
            b.put(x, y, z, WOOD, 0, paint(BLACK))
    # the trestle round them: the timber frame of the game's railway water tower
    copy_part("part_tower_water_02", range(0, 8), x0 + 1, G, z0 + 1, skip=("ladder", "corrugatedMetalShapes:pipe",
                                                                          "metalPipe"))
    for x in range(x0, x1 + 1):                          # the deck
        for z in range(z0, z1 + 1):
            b.put(x, LOOK - 1, z, WOOD, 0, paint(ROUGH, top=ROUGH))
    # the lookout's breastwork on the outer sides
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            out = "east" if x == x1 else "north" if z == z1 else None
            if out:
                d.put_toward(b, x, LOOK, z, W + "cubeHalf", out, tex=paint(ROUGH))
    # the tank: a square timber grillage on four posts, the round tank and its cone roof from the game's water tower
    tx0, tz0 = x0 + 2, z0 + 2                            # the tank's 5 x 5 cells
    for x, z in ((tx0, tz0), (tx0 + 4, tz0), (tx0, tz0 + 4), (tx0 + 4, tz0 + 4), (tx0 + 2, tz0), (tx0 + 2, tz0 + 4),
                 (tx0, tz0 + 2), (tx0 + 4, tz0 + 2)):           # posts at the corners and the middle of each side
        for y in range(LOOK, TANK_FLOOR):
            b.put(x, y, z, WOOD, 0, paint(BLACK))
    for x in range(tx0, tx0 + 5):
        for z in range(tz0, tz0 + 5):
            b.put(x, TANK_FLOOR, z, WOOD, 0, paint(BLACK))
    from prefab_builder import Builder
    tmp = Builder(12, 20, 12)
    tmp.stamp("part_5m_water_tower", 0, 0, 0)
    for y in range(10, 16):
        for x in range(1, 6):
            for z in range(2, 7):
                n = tmp.name(x, y, z)
                if n in ("air", "child") or n.startswith("ladder"):
                    continue
                shape = n.split(":", 1)[1] if ":" in n else n
                roof = "Roof" in shape
                b.put(tx0 + x - 1, TANK_FLOOR + 1 + y - 10, tz0 + z - 2, ("woodShapes:" if not roof else M) + shape,
                      tmp.rot(x, y, z), paint(17 if roof else 56))
    for y in range(TANK_FLOOR + 1, TANK_FLOOR + 6):     # a post up the middle of the tank carries the roof's crown
        if b.is_air(tx0 + 2, y, tz0 + 2):
            b.put(tx0 + 2, y, tz0 + 2, WOOD, 0, paint(56))
    # the spout swung out over the yard
    b.put(tx0 - 1, TANK_FLOOR + 2, tz0 + 2, ST + "pipeStraight", SPOUT_ROT, paint(RUST))
    b.put(tx0 - 2, TANK_FLOOR + 2, tz0 + 2, ST + "pipeCorner", rot_box(ST + "pipeCorner", (0.19, 0, 0.19), (1, 0.81, 0.81)),
          paint(RUST))                                    # the spout turns down over the yard
    # the lantern hangs from the grillage: in the cell right under it (a cell lower, its hook ended in the air)
    b.put(tx0 + 2, TANK_FLOOR - 1, tz0 + 2, "lanternOld_04", 0)
    b.light_on(tx0 + 2, TANK_FLOOR - 1, tz0 + 2)


# ---- the floodlight tower (NW) -------------------------------------------------------------------------------------
def floodlight_tower():
    x0, z0, x1, z1 = TOWERS["nw"]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if x <= x0 + 2 or z >= z1 - 2:
                for y in range(G, WALK):
                    b.put(x, y, z, WOOD, 0, tie_tex())
    legs = [(x1, z0), (x0 + 3, z0), (x1, z0 + 5)]
    for x, z in legs:
        b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(P["concrete"]))
        for y in range(G, LOOK - 1):
            b.put(x, y, z, ST + "pillar100", 0, paint(METAL))
    # the lattice between them: the frame of the game's steel water tower
    copy_part("part_tower_water_01", range(0, 9), x0 + 3, G - 1, z0 + 1, tex=paint(METAL),
              skip=("ladder", "corrugatedMetalShapes:poleCross", "corrugatedMetalShapes:pipe", "metalPipe"))
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.put(x, LOOK - 1, z, STEELC, 0, paint(METAL, top=P["tread"]))
            out = "west" if x == x0 else "north" if z == z1 else None
            if out:
                d.put_toward(b, x, LOOK, z, ST + "plate", out, tex=paint(RUST))
    # the light mast in the middle of the deck: a square steel column, the lamp frame on top
    mx, mz = x0 + 3, z0 + 5
    for y in range(LOOK, LOOK + 9):
        b.put(mx, y, mz, ST + "pillar100", 0, paint(METAL))
    top = LOOK + 9
    for x in range(mx - 1, mx + 2):
        for z in range(mz - 1, mz + 2):
            d.put_toward(b, x, top, z, ST + "plate", "bottom", tex=paint(METAL))
    for x, z, side in ((mx - 1, mz - 1, "south"), (mx + 1, mz - 1, "south"), (mx + 1, mz + 1, "east"),
                       (mx - 1, mz + 1, "east")):
        b.put(x, top + 1, z, "spotlightDownStraight_POI", 0)
        b.light_on(x, top + 1, z)
    for y in range(LOOK, top):
        b.put(mx, y, mz - 1, "ladderMetal", f.BACK_TO["north"])


# ---- the signal gantry over the gate ---------------------------------------------------------------------------------
def gantry():
    """A steel deck at the walk's level across the gate, between two lattice girders, the signals on its road
    side over the lead and the road."""
    for x in range(GATE[0], GATE[1] + 1):
        for z in (WZ0 + 1, WZ0 + 2):
            b.put(x, WALK - 1, z, STEELC, 0, paint(METAL, top=P["tread"]))
        for z in (WZ0, WZ0 + 3):
            for y in (WALK - 1, WALK):
                b.put(x, y, z, "metalTrussingCentered", 1 if (x + y) % 2 else 3, paint(METAL))
    for z in (WZ0 + 1, WZ0 + 2):                    # a steel pier between the lead and the road carries the middle
        b.put(47, G - 1, z, "concreteShapes:cube", 0, paint(P["concrete"]))
        for y in range(G, WALK - 1):
            b.put(47, y, z, ST + "pillar100", 0, paint(METAL))
    for x in (GATE[0] - 1, GATE[1] + 1):            # the girders' bearings on the crib ends: steel caps
        for z in range(WZ0, WZ0 + 3):
            b.set_paint(x, WALK - 1, z, top=P["tread"])
    # the signals hung on the road side, over the lead and the road
    for x in (44, 45, 50):
        b.put(x, WALK - 1, WZ0 - 1, "signTrafficLight", SIGNAL_ROT)
    SITE.keep |= {(x, G, z) for x in range(GATE[0], GATE[1] + 1) for z in range(0, 14)}


# ---- helpers shared by the buildings ------------------------------------------------------------------------------
def door_trim(x, y, z, face, tex=0, material=W):
    """Trim boards up both jambs of the door at (x, y, z), in the cells beside it on the `face` side of its wall."""
    dx, dz = f.STEP[face]
    along = ("east", "west") if face in ("north", "south") else ("north", "south")
    for side in along:
        sx, sz = f.STEP[side]
        jx, jz = x + dx - sx, z + dz - sz
        for yy in (y, y + 1):
            if b.is_air(jx, yy, jz):
                d.put_toward(b, jx, yy, jz, material + "doorTrim1m", f.OPPOSITE[face], side, tex=tex)


def trim_inside(room, material="woodShapes", tex=0):
    """Sill, lintel and jambs round each window of a room, on the room's side of the wall."""
    r = SITE.rooms[room]
    for side in ("north", "south", "east", "west"):
        cells = r.side_cells(side)
        run = []
        for x, z in cells + [(None, None)]:
            win = x is not None and any("window" in b.name(x, y, z).lower() for y in (r.y + 1, r.y + 2))
            if win:
                run.append((x, z))
                continue
            if run:
                ys = [y for y in range(r.y, r.y + r.h) if "window" in b.name(run[0][0], y, run[0][1]).lower()]
                lo, hi = (run[0][0], ys[0], run[0][1]), (run[-1][0], ys[-1], run[-1][1])
                try:
                    d.window_trim(b, lo, hi, f.OPPOSITE[side], material=material, tex=tex)
                except Exception as e:                   # noqa: BLE001
                    FAILED.append(("trim", (room, side), str(e)[:80]))
                run = []


def clear_over_stairs():
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if "crown" in b.name(x, y, z) and any("stairs" in b.name(x, y - k, z) for k in (1, 2, 3)):
            b.put(x, y, z, "air")


def put_vehicle(x, z, name, facing):
    rot = fronts.rot_facing(name, facing)
    need = [(x, G, z)] + b.other_cells(x, G, z, name, rot)
    if all(b.inb(*c) and b.is_air(*c) for c in need):
        b.put(x, G, z, name, rot)
        return True
    FAILED.append(("vehicle", (x, z, name), ""))
    return False


# ---- the depot ------------------------------------------------------------------------------------------------------
DEPOT = (24, 16, 37, 40)
DROOF = G + 4              # the ceiling slab; the gable roof sits on it
DEPOT_WALL = 22            # Siding_yellow: the railroad's depot colour
DEPOT_TRIM = 12            # Wood_black: its brown-black trim
DESK = (34, G, 26)


def depot():
    x0, z0, x1, z1 = DEPOT
    SITE.shell(x0, z0, x1, z1, G - 1, DROOF, {"all": DEPOT_WALL, "top": P["tarpaper"]}, mat=WOOD)
    SITE.shell(x1, 25, x1 + 1, 29, G - 1, DROOF, {"all": DEPOT_WALL, "top": P["tarpaper"]}, mat=WOOD)   # the bay
    room = dict(h=4)
    SITE.room("waiting", "waiting", 25, 17, 36, 24, floor=P["polished_wood"], wall=P["wainscot_oak"],
              ceil=P["wood_ceiling"], lights=4, dress=0.8, crown=P["crown_oak"], **room)
    SITE.room("parcels", "storage", 25, 26, 30, 28, floor=P["woodfloor"], wall=P["plywood"], ceil=P["wood_ceiling"],
              lights=3, dress=0.6, **room)
    SITE.room("ticket", "ticket", 32, 26, x1, 28, floor=P["woodfloor"], wall=P["wallpaper2"], ceil=P["wood_ceiling"],
              lights=3, dress=0.6, crown=P["crown_oak"], **room)
    SITE.room("dispatch", "office", 32, 30, 36, 33, floor=P["carpet3"], wall=P["wallpaper1"], ceil=P["drop_ceiling"],
              lights=4, dress=0.8, crown=P["white"], **room)
    SITE.room("mess", "diner", 25, 30, 30, 39, floor=P["tile2"], wall=P["wallpaper3"], ceil=P["drywall_ceiling"],
              lights=4, dress=0.8, crown=P["crown_oak"], **room)
    SITE.room("kitchen", "kitchen", 32, 35, 36, 39, floor=P["tile4"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=4, dress=0.5, **room)
    door = "commercialDoorV1Grey"
    for x in (30, 31):
        SITE.door(x, G, z0, "exteriorHouseDoorOldWhite")          # the front double door, off the road
    for x, z in ((x1, 20), (27, 25), (33, 29), (26, 29), (31, 31), (x1, 32), (31, 37), (x1, 37)):
        SITE.door(x, G, z, door)
    SITE.door(27, G, z1, "exteriorHouseDoorOldWhite")              # the mess's back door
    # the ticket window: a counter in the wall between the waiting room and the ticket office, a grille over it
    for x in (33, 34, 35):
        for y in (G, G + 1):
            put_air(x, y, 25)
        b.mark_inside(x, G, 25, x, G + 1, 25)
        b.put(x, G, 25, W + "counterBottomFiller", 2, paint(P["oak"], top=P["granite_black"]))
        d.put_toward(b, x, G + 1, 25, ST + "bars", "north", tex=paint(BLACK))
    SITE.desk = DESK
    SITE.keep |= {(x, G, z) for x in range(32, 37) for z in (26, 27)} | {(x, G, 24) for x in range(32, 37)}
    win = dict(kind="glass", rng_broken=0.3)
    SITE.windows("waiting", "south", [1, 3, 9, 11], **win)
    SITE.windows("waiting", "west", [1, 3, 5], **win)
    SITE.windows("waiting", "east", [1, 5], **win)
    SITE.windows("ticket", "east", [0, 1, 2], **win)
    SITE.bay = True
    SITE.windows("parcels", "west", [1], rows=(2,), **win)
    SITE.windows("mess", "west", [1, 4, 7], **win)
    SITE.windows("mess", "north", [1, 4], **win)
    SITE.windows("kitchen", "east", [3], **win)
    SITE.windows("kitchen", "north", [2], **win)
    d.gable_roof(b, x0 - 1, x1 + 2, z0 - 1, z1 + 1, DROOF + 1, ridge="z", pitch="low", material="woodShapes",
                 tex=paint(P["shingles"]), ends="woodShapes", ends_tex=paint(DEPOT_WALL), inset=1,
                 inside_tex=paint(P["wood_ceiling"]))
    SITE.keep |= {(x1 + 1, G, z) for z in (20, 32, 37)} | {(x, G, z0 - 1) for x in (30, 31)} | {(27, G, z1 + 1)}


def depot_inside():
    # the waiting room: pews in two rows facing the ticket window, a stove, the timetable board and a clock
    for z in (19, 21):
        for i, x in enumerate((27, 28, 29)):
            SITE.face(x, G, z, "churchPew" + ("Left" if i == 0 else "Center" if i == 1 else "Right") + "Brown", "north")
    SITE.back(25, G, 23, "cntWoodBurningStove", "west")
    SITE.back(36, G, 23, "cntWaterCoolerFull", "east")
    hang_safe(35, G + 1, 24, "signBulletinBoard01", "north")
    hang_safe(30, G + 3, 24, "wallClockWorking", "north")
    for x, z, n in ((33, 21, "cntLuggageBigRandomLootHelper"), (34, 21, "cntLuggageMediumRandomLootHelper")):
        SITE.lay(x, G, z, n)
    # the ticket office: the quartermaster at the window, the telegraph desk in the bay, the ticket case
    f.desk(b, rng, x_bay := DEPOT[2], G, 27, "west", chair="officeChair01Black", name="cntDeskWoodRandomLootHelper")
    SITE.face(x_bay, G + 1, 27, "radioHam", "west")
    SITE.back(32, G, 28, "cntFileCabinetTallClosedBrown", "west")
    for y in (G, G + 1):
        b.put(35, y, 28, W + "bookcaseEmpty", 16, paint(P["oak"]))   # the ticket case on the north wall
    # the parcels room: shelving, sacks, a hand cart, a crate or two
    for z in (26, 27):
        SITE.back(25, G, z, "cntStoreShelfSingleBottomEmpty", "west")
        SITE.back(25, G + 1, z, "cntStoreShelfSingleTopEmpty", "west")
    for x, z, n in ((30, 26, "palletBagFlourBaseFull"), (30, 28, "cntBarrelGenericSingle00"),
                    (29, 28, "cntLuggagePileBRandomLootHelper")):
        SITE.lay(x, G, z, n)
    # dispatch: the radio desk on the north wall, the yard's train register, cabinets
    f.desk(b, rng, 34, G, 33, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(34, G + 1, 33, "radioHam", "south")
    SITE.face(33, G + 1, 33, "microphoneDesk", "south")
    SITE.back(36, G, 33, "cntFileCabinetTallClosedBrown", "east")
    SITE.back(32, G, 30, "cntFileCabinetTallClosedBrown", "west")
    SITE.keep |= {(33, G, 30), (36, G, 31), (36, G, 32), (35, G, 32), (32, G, 31)}
    # the mess: two tables and their chairs, room to get by
    for x, z in ((27, 33), (30, 36)):
        b.put(x, G, z, "diningTable01", 0)
        for cx in (x - 1, x):
            for cz, toward in ((z - 1, "north"), (z + 1, "south")):
                if (cx, cz) in ((30, 37), (29, 37)):
                    continue
                SITE.face(cx, G, cz, rng.choice(["chairWood01", "woodChair1", "chairWood01"]), toward)
    SITE.keep |= {(x, G, z) for x in range(25, 31) for z in (30, 31, 38, 39)} | {(28, G, z) for z in range(30, 40)}
    # the kitchen: the range, sinks and fridge round the walls
    for x, n in ((32, "cntFridgeStainlessSteel"), (33, "cntCabinetBottom"), (35, "cntStoveOldVer1Closed"),
                 (36, "cntCabinetBottom")):
        SITE.back(x, G, 39, n, "north")
    SITE.back(34, G, 39, "cntCounterHollowCabinet", "north")
    SITE.back(34, G + 1, 39, "counterMountedSinkCommercial", "north")
    SITE.back(35, G + 2, 39, "hoodRangeGreyOffset", "north")
    SITE.back(36, G + 1, 39, "cntMicrowaveOvenVer1Closed", "north")
    for z in (35, 36):
        SITE.back(32, G, z, "cntCabinetBottom", "west")
    b.put(34, G, 36, "rustyIronTable", 0)
    SITE.keep |= {(32, G, 37), (33, G, 37), (36, G, 37), (35, G, 37), (36, G, 38)}
    SITE.after_mouldings.append(depot_detail)


def hang_safe(x, y, z, name, side):
    try:
        f.hang(b, x, y, z, name, side)
        return True
    except (ValueError, AssertionError) as e:
        FAILED.append(("hang", (x, y, z, name), str(e)[:120]))
        return False


def depot_detail():
    from story import chair_rail
    x0, z0, x1, z1 = DEPOT
    d.course(b, x0, x1, z0, z1, G, strip=DEPOT_TRIM)
    d.course(b, x0, x1, z0, z1, DROOF, strip=DEPOT_TRIM)
    d.trim_windows(b, x0, x1 + 1, z0, z1, G, DROOF - 1, material="woodShapes", tex=paint(DEPOT_TRIM))
    for room in ("waiting", "ticket", "mess", "dispatch"):
        trim_inside(room, tex=paint(DEPOT_TRIM))
    for room in ("waiting", "dispatch"):
        chair_rail(SITE, room)
    clear_over_stairs()
    sign(SITE, "depot", 29, DROOF + 1, z0 - 2, facing="south", bg=DEPOT_TRIM, ink=P["white"], board=False)
    for x in range(28, 35):
        if b.is_air(x, DROOF + 1, z0 - 1):
            d.put_toward(b, x, DROOF + 1, z0 - 1, W + "plate", "south", tex=paint(DEPOT_TRIM))
    for x, z, face in ((30, z0, "south"), (x1, 20, "east"), (x1, 32, "east"), (x1, 37, "east"), (27, z1, "north")):
        door_trim(x, G, z, face, tex=paint(DEPOT_TRIM))
    # the platform canopy along the track side: posts with braces, a half-block roof on their heads and the wall
    for z in range(z0, z1 + 1, 4):
        for y in range(G, DROOF - 1):
            b.put(41, y, z, W + "pillar100", 0, paint(DEPOT_TRIM))
    for x in range(x1 + 1, 43):
        for z in range(z0 - 1, z1 + 2):
            if b.is_air(x, DROOF - 1, z) and not (x1 <= x <= x1 + 1 and 25 <= z <= 29):
                d.put_toward(b, x, DROOF - 1, z, W + "cubeHalf", "bottom", tex=paint(DEPOT_TRIM, top=P["shingles"]))


# ---- the engine shed ------------------------------------------------------------------------------------------------
SHED = (39, 63, 57, 88)
SH_TOP = G + 8             # the ceiling slab; the roof over it
SHED_BRICK = 84            # Brick_decayed: a century of smoke on the brick
ANNEX = (57, 72, 64, 82)
TIE_CELLS = []             # ties inside rooms: the floor paint would cover them


def engine_shed():
    x0, z0, x1, z1 = SHED
    ax0, az0, ax1, az1 = ANNEX
    SITE.shell(ax0, az0, ax1, az1, G - 1, G + 4, {"all": SHED_BRICK, "top": P["tarpaper"]}, mat=BRICK)
    SITE.shell(x0, z0, x1, z1, G - 1, SH_TOP, {"all": SHED_BRICK, "top": P["tarpaper"]}, mat=BRICK)
    SITE.room("shed", "workshop", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=SH_TOP - G, floor=P["concrete"],
              wall=SHED_BRICK, ceil=RUST, lights=5, dress=1)
    SITE.room("stores", "storage", ax0 + 1, az0 + 1, ax1 - 1, az1 - 1, h=4, floor=P["concrete"], wall=P["steel_wall"],
              ceil=RUST, lights=4, dress=0.6)
    SITE.opening(LEAD_TX - 1, z0, LEAD_TX + 4, z0, G, h=6)        # the shed door over the road, open
    SITE.door(x1, G, 68, "commercialDoorV1Grey")                   # the side door to the yard
    SITE.door(x1, G, 77, "commercialDoorV1Grey")                   # into the stores
    SITE.door(ax1, G, 75, "commercialDoorV1Grey")                  # the stores' yard door
    win = dict(kind="steel", rng_broken=0.4)
    SITE.windows("shed", "west", [2, 6, 10, 14, 18, 22], rows=(4, 5), **win)
    SITE.windows("shed", "east", [2, 22], rows=(4, 5), **win)
    SITE.windows("shed", "south", [1, 13, 15], rows=(4, 5), **win)
    for x in range(x0, x1 + 1):                          # the shed's are multi-pane industrial sashes
        for z in range(z0, z1 + 1):
            for y in (G + 4, G + 5):
                n = b.name(x, y, z)
                if n.startswith(M + "window01"):
                    b.put(x, y, z, M + "windowIndustrial01Full", b.rot(x, y, z))
    SITE.windows("stores", "north", [2], rows=(2,), **win)
    SITE.windows("stores", "east", [5], rows=(2,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, SH_TOP + 1, ridge="z", pitch="steep",
                 material="corrugatedMetalShapes", tex=paint(15), ends="brickShapes", ends_tex=paint(SHED_BRICK),
                 inset=1, inside_tex=paint(RUST))
    for x in range(ax0 + 1, ax1 + 2):                               # the stores' lean-to roof: sheet on its walls
        for z in range(az0 - 1, az1 + 2):
            if b.is_air(x, G + 5, z):
                d.put_toward(b, x, G + 5, z, M + "plate", "bottom", tex=paint(57))
    SITE.keep |= {(x1 + 1, G, 68), (x1 - 1, G, 68), (x1 - 1, G, 77), (ax1 + 1, G, 75), (ax1 - 1, G, 75)}
    SITE.keep |= {(x, G, z) for x in range(LEAD_TX - 1, LEAD_TX + 5) for z in range(z0 - 2, z0 + 3)}
    # the ties of the shed road show through the floor
    for z in range(z0 + 1, 85):
        if z % 2 == 0:
            TIE_CELLS.extend((LEAD_TX + k, z) for k in range(4))


def switcher(c0, a0, a1):
    """A diesel switcher in for repair on the shed road: the long hood forward, the cab, the short hood, railed
    walkways along the frame, one hood door off and a radiator panel lying by it."""
    underframe(c0, a0, a1, crib=False)
    orange = paint(ORANGE)
    cab = (a1 - 5, a1 - 2)
    for a in range(a0, a1 + 1):
        for c in (c0 + 1, c0 + 2):
            top = G + 4 if a < cab[0] or a > cab[1] else G + 5
            for y in range(G + 2, top + 1):
                b.put(c, y, a, M + "cube", 0, orange)
        for c in (c0, c0 + 3):
            if cab[0] <= a <= cab[1]:
                for y in range(G + 2, G + 6):
                    b.put(c, y, a, M + "cube", 0, orange)
            else:                                    # the hood's side panels, set in from the frame's edge
                top = G + 4 if a < cab[0] else G + 3
                for y in range(G + 2, top + 1):
                    d.put_toward(b, c, y, a, M + "cubeHalf", "east" if c == c0 else "west", tex=orange)
    # the cab: windows all round, the roof a shade darker
    for a in (cab[0], cab[1]):
        for c in (c0 + 1, c0 + 2):
            b.put(c, G + 4, a, M + "window01", 0)
    for a in range(cab[0] + 1, cab[1]):
        for c in (c0, c0 + 3):
            b.put(c, G + 4, a, M + "window01", 1)
    for a in range(cab[0], cab[1] + 1):
        for c in range(c0, c0 + 4):
            b.put(c, G + 6, a, M + "plate", 0, paint(15))
    # hood vents along the long hood, the radiator grille at the front
    for a in range(a0 + 1, cab[0] - 1, 2):
        for c, out in ((c0 + 1, "west"), (c0 + 2, "east")):
            b.put(c, G + 3, a, M + "cubeHeatVent", 0, orange)
    for c in (c0 + 1, c0 + 2):
        b.put(c, G + 3, a0, M + "cubeHeatVent", 0, orange)
    # the hood door off: the engine shows; tools and rags left on the hood top
    for a in (a0 + 4, a0 + 5):
        put_air(c0 + 1, G + 3, a)
        put_air(c0 + 1, G + 2, a)
    b.put(c0 + 2, G + 5, a0 + 3, "cntToolBoxRandomLootHelperRed", 0)
    for a, n in ((a0 + 6, "rubbishDecor03"), (a0 + 8, "garbage_decor2"), (a0 + 2, "newspaperDecor02")):
        b.put(c0 + 1, G + 5, a, n, rng.randrange(4))
    for a in (a0 + 7, a0 + 1):                          # the exhaust stack and the horn
        b.put(c0 + 2, G + 5, a, ST + "pillar25", 0, paint(15))


def shed_inside():
    x0, z0, x1, z1 = SHED
    switcher(LEAD_TX, 67, 81)
    # the workshop along the east wall: working stations the owners can use
    for name, zs in (("workbench", (65, 66)), ("forge", (71, 72)), ("chemistryStation", (74, 75))):
        assert any(SITE.back(x1 - 1, G, z, name, "east") for z in zs), name
    SITE.must_reach["workbench"] = (x1 - 2, G, 65)
    SITE.must_reach["forge"] = (x1 - 2, G, 71)
    SITE.face(x1 - 1, G, 82, "cementMixer", "west")
    SITE.must_reach["cement mixer"] = (x1 - 3, G, 82)
    SITE.back(x1 - 1, G, 79, "tableSaw", "east")
    for z in (85, 86):
        SITE.back(x1 - 1, G, z, "cntRollingToolBoxRandomLootHelperRed", "east", allow_pair=True)
    for x in (49, 50, 52, 53):
        SITE.back(x, G, z1 - 1, "cntStoreShelfSingleBottomEmpty", "north")
        SITE.back(x, G + 1, z1 - 1, "cntStoreShelfSingleTopEmpty", "north")
    # the bench in the bay: a steel table with an engine block by it, wheels and parts
    for z in (73, 74):
        b.put(50, G, z, "rustyIronTable", 0)
    for x, z, n in ((51, 70, "decoCarMotorFlat"), (48, 80, "cntBarrelOilSingle00"), (48, 81, "cntBarrelOilSingle00"),
                    (52, 78, "generatorbank"), (41, 66, "cntBarrelOilSingle00"), (41, 75, "palletEmptyStack"),
                    (40, 86, "decoCarTireStack"), (48, 66, "decoHandTruck")):
        SITE.lay(x, G, z, n)
    # wheelsets stood against the west wall
    for z in (79, 80, 82, 83):
        for x, edge in ((40, "east"), (41, "west")):
            b.put(x, G, z, WHEEL, WHEEL_ROT[edge], paint(15))
    # lanterns on the beams, a chain hoist over the bench
    for z in (70, 78):
        for x in (44, 50):
            b.put(x, SH_TOP - 1, z, "lanternOld_04", 0)
            b.light_on(x, SH_TOP - 1, z)
    SITE.keep |= {(x, G, z) for x in range(x0 + 1, LEAD_TX) for z in range(z0 + 1, 76)}
    SITE.keep |= {(x, G, z) for x in range(LEAD_TX + 4, LEAD_TX + 6) for z in range(z0 + 1, z1)}
    # the stores: shelving down both long walls, crates, spares
    ax0, az0, ax1, az1 = ANNEX
    for z in (73, 74, 79, 80, 81):
        SITE.back(ax0 + 1, G, z, "cntStoreShelfSingleBottomEmpty", "west")
    for z in (78, 79, 80):
        SITE.back(ax1 - 1, G, z, "cntStoreShelfSingleBottomEmpty", "east")
        SITE.back(ax1 - 1, G + 1, z, "cntStoreShelfSingleTopEmpty", "east")
    for x, z, n in ((61, 73, "palletBrownBoxesTop"), (62, 81, "cntBarrelGenericSingle00"), (60, 81, "decoCarTirePile")):
        SITE.lay(x, G, z, n)
    SITE.keep |= {(ax0 + 1, G, 77), (ax0 + 2, G, 77), (ax1 - 1, G, 75), (ax1 - 1, G, 76), (ax1 - 1, G, 74)}
    SITE.after_mouldings.append(shed_detail)


def shed_detail():
    x0, z0, x1, z1 = SHED
    SITE.facade((x0, G - 1, z0, x1, SH_TOP, z1), plinth=True, cornice=True, pilasters=4, accent=P["dark_grey"],
                parapet=False)
    d.trim_windows(b, x0, x1, z0, z1, G, SH_TOP - 1, material="concreteShapes", tex=paint(P["concrete"]))
    for x in range(LEAD_TX - 1, LEAD_TX + 5):                         # a steel lintel over the shed door
        if b.is_air(x, G + 6, z0 - 1):
            d.put_toward(b, x, G + 6, z0 - 1, ST + "iBeam", "north", "bottom", tex=paint(RUST))
    sign(SITE, "engine shed", 43, SH_TOP, z0 - 1, facing="south", bg=SHED_BRICK, ink=P["white"], board=False)
    # smoke jacks along the ridge
    for z in (68, 75, 82):
        for y in range(SH_TOP + 7, SH_TOP + 10):
            if b.is_air(48, y, z):
                b.put(48, y, z, ST + "pillar100", 0, paint(15))
    for x, z in TIE_CELLS:
        b.put(x, G - 1, z, WOOD, 0, tie_tex())
    for x, z, face in ((x1, 68, "east"), (ANNEX[2], 75, "east")):
        door_trim(x, G, z, face, tex=paint(P["dark_grey"]), material="steelShapes:")


# ---- the crew bunkhouse ---------------------------------------------------------------------------------------------
BUNK = (58, 13, 80, 24)
BUNK_WALL = 38             # Siding_tan


def bunkhouse():
    x0, z0, x1, z1 = BUNK
    SITE.shell(x0, z0, x1, z1, G - 1, G + 4, {"all": BUNK_WALL, "top": P["tarpaper"]}, mat=WOOD)
    room = dict(h=4, floor=P["woodfloor"], ceil=P["wood_ceiling"], lights=4)
    SITE.room("bunks_w", "bunk", 59, 14, 66, 23, wall=P["plywood"], dress=1, **room)
    SITE.room("washroom", "bath", 68, 14, 71, 23, h=4, floor=P["tile1"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=4, dress=0)
    SITE.room("bunks_e", "bunk", 73, 14, 79, 23, wall=P["wallpaper1"], dress=1, crown=P["crown_oak"], **room)
    door = "commercialDoorV1Grey"
    for x in (62, 69, 76):
        SITE.door(x, G, z1, door)
        SITE.keep |= {(x, G, z1 + 1), (x, G, z1 - 1)}
    for x, z in ((67, 22), (72, 19)):
        SITE.door(x, G, z, door)
        SITE.keep |= {(x - 1, G, z), (x + 1, G, z)}
    win = dict(kind="glass", rng_broken=0.35)
    SITE.windows("bunks_w", "north", [1, 6], **win)
    SITE.windows("bunks_w", "west", [2, 7], **win)
    SITE.windows("bunks_e", "north", [1, 5], **win)
    SITE.windows("bunks_e", "east", [2, 7], **win)
    SITE.windows("washroom", "north", [3], rows=(2,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 5, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(P["green_roof"]), ends="woodShapes", ends_tex=paint(BUNK_WALL), inset=1,
                 inside_tex=paint(P["wood_ceiling"]))


def bunkhouse_inside():
    bunk = lambda: rng.choice(["bunkBedMade", "bunkBedMessy"])          # noqa: E731
    for x in (59, 61, 63, 65):
        b.put(x, G, 15, bunk(), fronts.rot_back_to("bunkBedMade", "south"))
    for x in (59, 65):
        b.put(x, G, 22, bunk(), fronts.rot_back_to("bunkBedMade", "north"))
    for x in (74, 76, 78):
        b.put(x, G, 15, bunk(), fronts.rot_back_to("bunkBedMade", "south"))
    for x in (74, 78):
        b.put(x, G, 22, bunk(), fronts.rot_back_to("bunkBedMade", "north"))
    for z in (19, 20):
        SITE.back(59, G, z, "cntLockersTallClosed", "west", allow_pair=True)
        SITE.back(79, G, z, "cntLockersTallClosed", "east", allow_pair=True)
    b.put(63, G, 19, "rustyIronTable", 0)
    SITE.face(63, G, 18, "chairCampingGreen", "north")
    SITE.face(64, G, 19, "chairWood01", "west")
    SITE.face(63, G + 1, 19, "radioHam", "south")
    b.put(76, G, 19, "diningTable01", 0)
    SITE.face(75, G, 20, "chairWood01", "south")
    SITE.face(76, G, 18, "woodChair1", "north")
    # the washroom: stalls along the west wall, sinks and showers on the east wall
    try:
        f.stall_row(b, 68, G, 15, back="west", count=3)
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("stalls", (68, 15), str(e)[:150]))
    for z in (22, 23):
        SITE.back(71, G, z, "pedestalSink", "east", allow_pair=True)
    SITE.back(71, G + 1, 22, "cntMedicineCabinetClosed", "east")
    for z in (15, 16):
        SITE.back(71, G + 2, z, "showerHead", "east")
        b.put(71, G + 3, z, ST + "pipeThinCornerDown", 0, paint(P["grey"]))
    SITE.after_mouldings.append(bunkhouse_detail)


def bunkhouse_detail():
    x0, z0, x1, z1 = BUNK
    d.course(b, x0, x1, z0, z1, G, strip=DEPOT_TRIM)
    d.course(b, x0, x1, z0, z1, G + 4, strip=DEPOT_TRIM)
    d.trim_windows(b, x0, x1, z0, z1, G, G + 3, material="woodShapes", tex=paint(P["white"]))
    for room in ("bunks_w", "bunks_e"):
        trim_inside(room, tex=paint(P["white"]))
    for x in (62, 69, 76):
        door_trim(x, G, z1, "north", tex=paint(P["white"]))
    # the porch along the front: a plank floor, posts and a half-block roof on their heads
    for x in range(x0, x1 + 1):
        b.put(x, G - 1, z1 + 1, WOOD, 0, paint(ROUGH))
    for x in range(x0, x1 + 1, 4):
        for y in range(G, G + 3):
            if b.is_air(x, y, z1 + 2):
                b.put(x, y, z1 + 2, W + "pillar100", 0, paint(DEPOT_TRIM))
    for x in range(x0, x1 + 1):
        for z in (z1 + 1, z1 + 2):
            if b.is_air(x, G + 3, z):
                d.put_toward(b, x, G + 3, z, W + "cubeHalf", "bottom", tex=paint(DEPOT_TRIM, top=P["green_roof"]))


# ---- the goods shed and its dock -------------------------------------------------------------------------------------
GOODS = (10, 54, 30, 64)
DOCK = G + 1               # the dock's and the shed floor's feet


def goods_shed():
    x0, z0, x1, z1 = GOODS
    SITE.shell(x0, z0, x1, z1, G - 1, DOCK + 4, {"all": 133, "top": P["tarpaper"]}, mat=M + "cube")
    SITE.room("goods", "warehouse", x0 + 1, z0 + 1, x1 - 1, z1 - 1, y=DOCK, h=4, floor=P["oak"],
              wall=P["steel_wall"], ceil=RUST, lights=5, dress=0.9)
    for xa in (14, 23):
        SITE.opening(xa, z0, xa + 2, z0, DOCK, h=3)
        SITE.keep |= {(x, DOCK, z) for x in range(xa, xa + 3) for z in (z0 - 1, z0 + 1, z0 - 2)}
    SITE.door(x0, DOCK, 59, "commercialDoorV1Grey")
    SITE.keep |= {(x0 + 1, DOCK, 59)}
    # the dock along the siding: concrete a block high, a step at its east end, the yard's steps at the door
    for x in range(x0, x1 + 1):
        for z in (z0 - 2, z0 - 1):
            b.put(x, G, z, "concreteShapes:cube", 0, paint(P["concrete"]))
    f.stair_flight(b, x1 + 1, G, z0 - 1, "west", 1, width=2, name=STAIR_C, tex=paint(P["concrete"]))
    f.stair_flight(b, x0 - 1, G, 59, "east", 1, width=1, name=STAIR_C, tex=paint(P["concrete"]))
    win = dict(kind="steel", rng_broken=0.4)
    SITE.windows("goods", "north", [3, 8, 13], rows=(2,), **win)
    SITE.windows("goods", "west", [2, 6], rows=(2,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 3, z1 + 1, DOCK + 5, ridge="x", pitch="low",
                 material="corrugatedMetalShapes", tex=paint(57), ends="corrugatedMetalShapes", ends_tex=0, inset=1,
                 inside_tex=paint(P["steel_wall"]))
    SITE.keep |= {(x1 + 2, G, z) for z in (z0 - 1, z0 - 2)} | {(x0 - 2, G, 59)}


def goods_inside():
    x0, z0, x1, z1 = GOODS
    for x, z, n in ((12, 62, "palletBrownBoxesTop"), (13, 62, "palletBagFlourBaseFull"), (19, 62, "palletEmptyStack"),
                    (20, 61, "palletBrownBoxesTop"), (27, 62, "cntBarrelGenericSingle00"),
                    (28, 62, "cntBarrelGenericSingle00"), (25, 58, "palletBagCowFeedBaseFull"),
                    (17, 57, "decoHandTruck"), (12, 56, "cntLuggagePileARandomLootHelper")):
        SITE.lay(x, DOCK, z, n)
    put_vehicle_at(21, DOCK, 58, "forkliftYellow", "west")
    # on the dock: a crate or two waiting for the car, a hand truck
    for x, z, n in ((19, z0 - 1, "palletBrownBoxesTop"), (28, z0 - 2, "decoHandTruck")):
        SITE.lay(x, G + 1, z, n)
    # the boxcar at the dock, its door open on it
    boxcar(SPOKE_TZ, 13, 14, paint(RIVET), door_open="north", axis="x", walk=False)
    for x, n in ((19, "palletBrownBoxesTop"), (20, "palletEmptyStack")):
        SITE.lay(x, CAR_Y0, SPOKE_TZ + 2, n)


def put_vehicle_at(x, y, z, name, facing):
    rot = fronts.rot_facing(name, facing)
    need = [(x, y, z)] + b.other_cells(x, y, z, name, rot)
    if all(b.inb(*c) and b.is_air(*c) for c in need):
        b.put(x, y, z, name, rot)
        return True
    FAILED.append(("vehicle", (x, z, name), ""))
    return False


# ---- the caboose ------------------------------------------------------------------------------------------------------
def caboose(c0, a0, a1):
    """The yard's caboose on the east spoke: red boards on its frame, the end platforms railed, a cupola on the
    roof, the stove pipe."""
    underframe(c0, a0, a1, crib=False, axis="x")
    red = paint(156)
    for a in range(a0 + 1, a1):
        for c in range(c0, c0 + 4):
            for y in range(CAR_Y0, WALK - 1):
                b.put(a, y, c, WOOD, 0, red)
    for a in range(a0 + 1, a1):                       # the roof: a shallow curve of half blocks
        for c in range(c0, c0 + 4):
            d.put_toward(b, a, WALK - 1, c, W + "cubeHalf", "bottom", tex=paint(15))
    for a in (a0 + 2, a0 + 4, a1 - 4, a1 - 2):         # windows down both sides, boarded up
        for c in (c0, c0 + 3):
            b.put(a, CAR_Y0 + 1, c, W + "windowBoarded", 0)
    mid = (a0 + a1) // 2
    for a in range(mid - 1, mid + 2):                  # the cupola
        for c in (c0 + 1, c0 + 2):
            for y in (WALK - 1, WALK):
                b.put(a, y, c, WOOD, 0, red)
            d.put_toward(b, a, WALK + 1, c, W + "cubeHalf", "bottom", tex=paint(15))
    for c in (c0 + 1, c0 + 2):
        b.put(mid, WALK, c, W + "window01", 0)
    for y in range(WALK - 1, WALK + 2):
        b.put(a1 - 2, y, c0 + 1, ST + "pipeStraight", 8, paint(15))
    for a, edge in ((a0, "west"), (a1, "east")):       # the end platforms: railed on three sides
        for c in range(c0, c0 + 4):
            edges = {edge} | ({"south"} if c == c0 else {"north"} if c == c0 + 3 else set())
            name = RAIL_ONLY if len(edges) == 1 else RAIL_ONLY_CORNER
            b.put(a, CAR_Y0, c, name, shapes.rot_edges(name, edges), paint(15))


# ---- the yard -------------------------------------------------------------------------------------------------------
def yard_flight(x, z, climb, rail, lane):
    """Six solid steps of rough timber from the yard up to the walk along the inner face of a wall; the walk's rail
    opens beside the top steps (`lane`: the step from a flight cell to the lane beside it)."""
    dx, dz = f.STEP[climb]
    f.stair_flight(b, x, G, z, climb, 6, width=1, name=STAIR_W, fill=WOOD, tex=paint(ROUGH), rail=rail)
    for i in (3, 4, 5, 6):
        NO_RAIL.add((x + dx * i + lane[0], WALK, z + dz * i + lane[1]))
    lx, lz = x + dx * 6, z + dz * 6                       # the landing at the head: ties cribbed up to the walk
    for y in range(G, WALK):
        put_air(lx, y, lz)
        b.put(lx, y, lz, WOOD, 0, tie_tex())
    SITE.keep |= {(x - dx, G, z - dz), (lx, WALK, lz)}


def yard():
    import exterior
    # the depot platform's edge: a yellow line, the semaphore at its south end
    for z in range(14, 43):
        if b.is_air(42, G, z):
            b.put(42, G, z, "concreteShapes:roadPaintDash", 1, paint(north=YELLOW))
    for y in range(G, G + 7):
        b.put(41, y, 13, ST + "pillar25", 0, paint(METAL))
    for x, tex in ((40, P["red"]), (39, P["white"])):
        d.put_toward(b, x, G + 6, 13, ST + "plate", "south", tex=paint(tex))
    b.put(41, G + 7, 13, "lightIndustrialRed", 0)
    b.light_on(41, G + 7, 13)
    # the water column by the shed road
    for y in range(G, G + 5):
        b.put(48, y, 58, ST + "pipeStraight", 8, paint(P["grey"]))
    for x in (45, 46, 47, 48):
        b.put(x, G + 5, 58, ST + "pipeStraight", 1, paint(P["grey"]))
    b.put(45, G + 4, 58, ST + "pipeStraightOpenEnded", rot_box(ST + "pipeStraightOpenEnded", (None, 0, None), (None, 1, None)),
          paint(P["grey"]))                                   # the column's hose end over the shed road
    b.put(48, G + 6, 58, ST + "pipeCap", 0, paint(P["grey"]))
    # the fuel tank and the generator by the shed
    out = b.stamp("part_industrial_tank_vertical", 60, G, 57, replace=True)
    assert out["placed"], out
    out = b.stamp("part_generator_01", 70, G, 36, replace=True)
    assert out["placed"], out
    for x, z in ((66, 58), (66, 59), (67, 58)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    # dew collectors and water behind the depot, a grill and a picnic table by the bunkhouse
    b.put(31, G, 44, "cntDewCollector", 0)
    b.put(34, G, 44, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (32, G, 46)
    for x in (29, 30):
        SITE.lay(x, G, 44, "cntBarrelWhiteSingle00")
    SITE.lay(66, G, 33, "decoPicnicTable", 0)
    SITE.face(63, G, 33, "cntCharcoalGrillClosed", "north")
    # the rail stacks and the gantry crane over them (north-west)
    for x in range(14, 26):
        for z in (72, 73, 74):
            if x in (14, 19, 25):
                b.put(x, G, z, WOOD, 0, tie_tex())
            else:
                d.put_toward(b, x, G, z, ST + "iBeam", "bottom", "south", tex=paint(RUST))
        for z in (72, 73):
            if x in range(15, 25) and x % 2:
                d.put_toward(b, x, G + 1, z, ST + "iBeam", "bottom", "north", tex=paint(RUST))
    crib_block(15, 78, 18, 79, G, G + 2)
    crib_block(21, 78, 24, 79, G, G + 1)
    for x in (12, 27):
        for z in (71, 81):
            for y in range(G, G + 7):
                b.put(x, y, z, ST + "pillar100", 0, paint(YELLOW))
        for z in range(71, 82):
            b.put(x, G + 7, z, STEELC, 0, paint(YELLOW))
    for x in range(13, 27):                             # the bridge girders between the legs' heads
        for z in (71, 81):
            b.put(x, G + 7, z, STEELC, 0, paint(YELLOW))
    for z in range(72, 81):                            # the trolley across the bridge, the hook block under it
        b.put(20, G + 7, z, ST + "iBeam", shapes.rot_toward(ST + "iBeam", "bottom", "west"),
              paint(RUST))
    # lamps round the yard
    for x, z in ((47, 32), (20, 45), (55, 44), (76, 40), (33, 66)):
        out = b.stamp("part_streetlight", x, G, z, replace=True)
    # a pickup and the yard truck by the bunkhouse, a junked car by the goods shed
    put_vehicle(54, 32, "cntPickupTruck01Grey", "north")
    put_vehicle(82, 34, "cntBoxTruckWhite", "north")
    # flights up to the walk
    yard_flight(7, 40, "north", "right", (-1, 0))
    yard_flight(60, WZ1 - 3, "east", "right", (0, 1))
    yard_flight(18, WZ0 + 3, "east", "left", (0, -1))
    yard_flight(EAST_TX - 1, 73, "north", "left", (1, 0))
    for (x, z) in list(TRACK_CELLS) + list(COUPLERS):
        SITE.keep.add((x, G, z))
    SITE.keep |= {(x, G, z) for x in range(48, 53) for z in range(0, 31)}
    SITE.lot_junk(40)
    for x, z in ((58, 46), (58, 40), (12, 44), (72, 60)):
        SITE.lay(x, G, z, "decoCarTirePile")


def flatcar(c0, a0, a1):
    """A flatcar on the east spoke loaded with new ties, two stacks chained down."""
    underframe(c0, a0, a1, crib=False, axis="x")
    for a in range(a0, a1 + 1):
        for c in range(c0, c0 + 4):
            d.put_toward(b, a, G + 2, c, W + "plate", "bottom", tex=paint(ROUGH))
    for a_lo in (a0 + 1, a0 + 6):
        for a in range(a_lo, a_lo + 3):
            for c in range(c0, c0 + 4):
                for y in range(G + 2, G + 4):
                    put_air(a, y, c)
                    b.put(a, y, c, WOOD, 0, tie_tex())


def chicane():
    for x in (46, 49, 52):
        SITE.lay(x, G, 6, "barrierConcrete", 0)
    for x in (51, 54, 57):
        SITE.lay(x, G, 3, "barrierConcrete", 0)
    for x in (38, 58):
        SITE.lay(x, G, 6, "barbedWireSpindle", 0)
    for x in range(WX0 + 2, SX - 6, 3):                 # razor wire along the foot of the south wall
        if not GATE[0] - 4 <= x <= GATE[1] + 6 and b.is_air(x, G, WZ0 - 1):
            b.put(x, G, WZ0 - 1, "barbedWireSpindle1m", 0)


# ---- detail: wear, trim, braces, pipes (after the mouldings) --------------------------------------------------------
def rot_thin(name, axis):
    """A rotation (0-3) that leaves the shape thinnest along `axis` ("x" or "z"), standing upright."""
    i = 0 if axis == "x" else 2
    return min(range(4), key=lambda r: (lambda lo, hi: hi[i] - lo[i])(*shapes.box(name, r)))


def try_put(x, y, z, name, rot, tex=0):
    try:
        b.put(x, y, z, name, rot, tex)
        return True
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("put", (x, y, z, name), str(e)[:80]))
        return False


def wall_band(room, y, shape, tex=None):
    """One course of a room's walls as a trim cube facing into the room (a dado or picture rail), paint kept."""
    r = SITE.rooms[room]
    for side in ("north", "south", "east", "west"):
        face = f.OPPOSITE[side]
        for x, z in r.side_cells(side):
            n = b.name(x, y, z)
            if not n.endswith(":cube") or b.rot(x, y, z) != 0 or (x, z) in r.cells:
                continue
            mat = n.split(":")[0]
            rot = shapes.rot_facing(shape, face)
            old = int(b.textures[z, y, x])
            b.put(x, y, z, f"{mat}:{shape}", rot, d.turn_paint(old, rot, 0) if tex is None else tex)


def breach(cells, out, patch_tex=RUST):
    """A stretch of crib that was blown in and patched: the outer ties broken back, rusty sheet over the hole on
    the outside, the splinters at its foot."""
    dx, dz = f.STEP[out]
    pieces = ["woodHalfDestroyed05Left", "woodHalfDestroyed06", "woodHalfDestroyed07Right", "woodHalfDestroyed08",
              "woodHalfDestroyed09", "woodDestroyed05", "woodDestroyed06"]
    for i, (x, z) in enumerate(cells):
        for y in range(G + 2, WALK - 1):
            put_air(x, y, z)
            f.put_wreck(b, x, y, z, pieces[(i + y) % len(pieces)], tex=tie_tex(), toward=f.OPPOSITE[out])
            ox, oz = x + dx, z + dz
            if b.inb(ox, y, oz) and b.is_air(ox, y, oz):
                d.put_toward(b, ox, y, oz, ST + ("plateDestroyed02" if y == WALK - 2 and i == 1 else "plate"),
                             f.OPPOSITE[out], tex=paint(patch_tex))
        ox, oz = x + dx * 2, z + dz * 2
        if b.inb(ox, G, oz) and b.is_air(ox, G, oz):
            f.put_wreck(b, ox, G, oz, ["woodDestroyed07", "woodDestroyed08", "woodDestroyed09"][i % 3],
                        tex=tie_tex())


def detail():
    r = random.Random(SITE.base + "detail")
    # the crib: two breaches patched with sheet, one on the west wall and one on the north
    breach([(WX0, z) for z in (31, 32, 33)], "west")
    breach([(x, WZ1) for x in (58, 59, 60)], "north", patch_tex=METAL)
    # the turntable's coping edged
    cx, cz, rad = TT
    for x in range(int(cx - rad) - 2, int(cx + rad) + 3):
        for z in range(int(cz - rad) - 2, int(cz + rad) + 3):
            dist = math.hypot(x + 0.5 - cx, z + 0.5 - cz)
            if rad < dist <= rad + 1 and b.name(x, G - 1, z) == "concreteShapes:cube":
                vx, vz = cx - (x + 0.5), cz - (z + 0.5)
                side = ("east" if vx > 0 else "west") if abs(vx) >= abs(vz) else ("north" if vz > 0 else "south")
                b.put(x, G - 1, z, "concreteShapes:cubeTrimQuarterEdgeTwoSided",
                      shapes.rot_facing("concreteShapes:cubeTrimQuarterEdgeTwoSided", side), paint(P["concrete"]))
    # the engine shed: string courses inside, worn and broken brick outside, rubble at the foot of its west wall
    x0, z0, x1, z1 = SHED
    for y in (G + 2, G + 4, G + 6):
        wall_band("shed", y, "cubeTrimHalfSplit")
    spots = [(x, y, z, side) for side, cells in (("west", [(x0, z) for z in range(z0 + 1, z1)]),
                                                  ("east", [(x1, z) for z in range(z0 + 1, z1)]))
             for x, z in cells for y in range(G + 1, SH_TOP - 1)
             if b.name(x, y, z) == BRICK and b.is_air(x + f.STEP[side][0], y, z + f.STEP[side][1])]
    for x, y, z, side in r.sample(spots, 14):
        d.put_facing(b, x, y, z, "brickShapes:cubeTrimDestroyed" + r.choice(["01", "02", "03", "04", "05", "06", "08", "09"]),
                     side, tex=paint(SHED_BRICK))
    for z, n in ((85, "brickHalfDestroyed06"), (86, "brickHalfDestroyed07"), (84, "brickHalfDestroyed08"),
                 (70, "brickHalfDestroyed02"), (71, "brickHalfDestroyed08")):
        if b.is_air(x0 - 1, G, z):
            f.put_wreck(b, x0 - 1, G, z, "brickShapes:" + n, tex=paint(SHED_BRICK))
    for x, z, n in ((x0 - 2, 85, "brickDestroyed03"), (x1 + 1, 84, "brickHalfDestroyed03"),
                    (x1 + 1, 85, "brickDestroyed05")):
        if b.is_air(x, G, z):
            f.put_wreck(b, x, G, z, "brickShapes:" + n, tex=paint(SHED_BRICK))
    # brackets under the shed's eaves, its corners rounded where the walls meet the plinth
    for z in range(z0 + 2, z1 - 1, 4):
        for x, face in ((x0 - 1, "west"), (x1 + 1, "east")):
            if b.is_air(x, SH_TOP, z):
                try_put(x, SH_TOP, z, "brickShapes:corniceBracketHalfCentered",
                        shapes.rot_facing("corniceBracketHalfCentered", face), paint(P["dark_grey"]))
    # steel columns down the shed's long walls, steam pipe along the east wall over the workshop
    for z in range(z0 + 3, z1 - 1, 6):
        for x in (x0 + 1, x1 - 1):
            if all(b.is_air(x, y, z) for y in range(G, SH_TOP)) and (x, G, z) not in SITE.keep:
                for y in range(G, SH_TOP):
                    try_put(x, y, z, ST + ("iBeamCenteredFoundation" if y == G else "iBeamCentered"), 0, paint(RUST))
    for z in range(z0 + 1, z1):
        if b.is_air(x1 - 1, G + 5, z):
            b.put(x1 - 1, G + 5, z, ST + ("pipeFlange" if z % 5 == 0 else "pipeStraight"), 0, paint(P["grey"]))
    # the depot: eave brackets along its long walls, a brick chimney on the west wall from the waiting room stove
    dx0, dz0, dx1, dz1 = DEPOT
    for z in range(dz0 + 1, dz1, 3):
        x = dx0 - 1
        if b.is_air(x, DROOF, z):
            try_put(x, DROOF, z, W + "bracketDouble", shapes.rot_facing("bracketDouble", "west"), paint(DEPOT_TRIM))
    for y in range(G, DROOF + 6):
        put_air(dx0 - 1, y, 23)
        b.put(dx0 - 1, y, 23, BRICK if y not in (G, DROOF + 5) else "brickShapes:cubeTrimHalfSplit",
              0 if y not in (G, DROOF + 5) else shapes.rot_facing("brickShapes:cubeTrimHalfSplit", "west"),
              paint(P["brick_brown"]))
    d.put_toward(b, dx0 - 1, DROOF + 6, 23, "brickShapes:cubeHalf", "bottom", tex=paint(P["dark_grey"]))
    # the platform canopy: knee braces from each post up to the canopy, a broken board or two
    for z in range(dz0, dz1 + 1, 4):
        if b.is_air(40, DROOF - 2, z):
            try_put(40, DROOF - 2, z, W + "poleSupport", rot_thin(W + "poleSupport", "z"), paint(DEPOT_TRIM))
    # the bunkhouse porch: rails between the posts, one kicked in, a stove pipe through the roof
    bx0, bz0, bx1, bz1 = BUNK
    for x in range(bx0, bx1 + 1):
        if b.is_air(x, G, bz1 + 2) and x not in (62, 69, 76):
            name = W + ("railingBroke01" if x in (66, 73) else "railing")
            b.put(x, G, bz1 + 2, name, shapes.rot_edges(W + "railing", {"north"}), paint(DEPOT_TRIM))
    # the fuel line from the tank to the water column's stand, on the ground
    for x in range(49, 60):
        if b.is_air(x, G, 59):
            b.put(x, G, 59, ST + ("pipeJoint" if x % 4 == 0 else "pipeStraight"), 1, paint(P["yellow"]))
    # kerbs along the road from the gate, bollards at the depot's front
    for z in range(12, 26):
        for x in (47, 53):
            if b.is_air(x, G, z) and b.name(x, G - 1, z).startswith("terr") and (x, G, z) not in SITE.keep:
                b.put(x, G, z, "concreteShapes:cube0.25m", 0, paint(P["concrete"]))
    for x in (28, 33):
        if b.is_air(x, G, dz0 - 2):
            b.put(x, G, dz0 - 2, "concreteShapes:pillar50", 0, paint(YELLOW))
    # bands round the rooms: a picture rail or dado
    for room, shape in (("waiting", "cubeTrimHalfSplit"), ("mess", "cubeTrimHalfSplit"), ("dispatch", "cubeTrimHalfEdge2"),
                        ("ticket", "cubeTrimHalfEdge2"), ("parcels", "cubeTrimHalfSplit"), ("kitchen", "cubeTrimHalfSplit"),
                        ("bunks_w", "cubeTrimHalfSplit"), ("bunks_e", "cubeTrimHalfEdge2"), ("washroom", "cubeTrimHalfSplit"),
                        ("stores", "cubeTrimHalfSplit"), ("goods", "cubeTrimHalfSplit"), ("locking_room", "cubeTrimHalfSplit"),
                        ("signal_room", "cubeTrimHalfEdge2"), ("tie_store", "cubeTrimHalfSplit")):
        rm = SITE.rooms[room]
        try:
            wall_band(room, rm.y + rm.h - 1, shape)
        except Exception as e:                   # noqa: BLE001
            FAILED.append(("band", room, str(e)[:80]))


def extras():
    """The yard's utilities and the wear on its edges: telegraph poles along the lead, the yard's power pole and
    its switch house, a stack of pipe, ballast spilled at the crib's foot, broken concrete at the platform's end."""
    r = random.Random(SITE.base + "extras")
    for z in (16, 30, 44):                               # the telegraph line along the lead
        out = b.stamp("part_utility_pole", 47, G, z, replace=False)
    out = b.stamp("part_electrical_tower_01", 66, G - 4, 85, replace=False)
    out = b.stamp("part_generator_02", 66, G, 64, replace=False)
    for x in range(66, 72):
        for z in range(64, 71):
            for y in range(G, G + 4):
                if b.name(x, y, z) in ("breakerBoxClosed", "commercialDistributionBox"):
                    b.put(x, y, z, "air")
            if b.name(x, G, z).endswith("cubeTrimHalfSplit4Sided"):         # posts at its corners carry the roof
                for y in (G + 1, G + 2):
                    if b.is_air(x, y, z) or "window" in b.name(x, y, z).lower() or "Grate" in b.name(x, y, z):
                        put_air(x, y, z)
                        b.put(x, y, z, M + "cube", 0, paint(P["grey"]))
    out = b.stamp("part_pipestack_01", 70, G, 70, replace=False)
    # ballast spilled at the inner foot of the crib in a few places
    for (x, z), k in SITE.crib.items():
        if k != 2 or r.random() > 0.08:
            continue
        side = {"west": "east", "south": "north", "north": "south"}[outward(x, z)]
        nx, nz = x + f.STEP[side][0], z + f.STEP[side][1]
        if b.is_air(nx, G, nz) and (nx, G, nz) not in SITE.keep and b.name(nx, G - 1, nz) == "terrGravel" \
                and f.clear_of_steps(b, nx, G, nz) and not in_tower(nx, nz, 1):
            name = r.choice(["concreteShapes:ramp", "concreteShapes:wedge60", "concreteShapes:cubeHalf"])
            if name.endswith("cubeHalf"):
                d.put_toward(b, nx, G, nz, name, "bottom", tex=paint(GRAVEL))
            else:
                d.put_facing(b, nx, G, nz, name, side, tex=paint(GRAVEL))
            SITE.keep.add((nx, G, nz))
    # the platform's south end broken up, its kerb gone to rubble
    for x, z, n in ((39, 14, "concreteDestroyed07"), (40, 14, "concreteDestroyed08"), (38, 15, "concreteDestroyed09"),
                    (42, 43, "concreteDestroyed06"), (41, 43, "concreteDestroyed05")):
        if b.is_air(x, G, z):
            f.put_wreck(b, x, G, z, "concreteShapes:" + n, tex=paint(P["concrete"]))
    # signs on the buildings
    sign(SITE, "freight", 17, DOCK + 4, GOODS[1] - 1, facing="south", bg=0, ink=P["white"], board=False)
    sign(SITE, "bunks", BUNK[2] + 1, G + 3, 16, facing="east", bg=BUNK_WALL, ink=DEPOT_TRIM, board=False)
    sign(SITE, "fuel", 60, G + 5, 56, facing="south", bg=0, ink=P["red"], board=True)


def partitions():
    """Inside walls between two rooms as half-thick stud walls on their sill (flush on the side of the bigger
    room, where the pictures go), the junctions and door frames left full."""
    walls = [("z", 25, range(25, 37)), ("x", 31, range(26, 40)), ("z", 29, range(25, 37)), ("z", 34, range(32, 37)),
             ("x", 67, range(14, 24)), ("x", 72, range(14, 24))]
    flush = {("z", 25): "south", ("x", 31): "west", ("z", 29): "north", ("z", 34): "north", ("x", 67): "west",
             ("x", 72): "east"}
    for axis, at, span in walls:
        side = flush[(axis, at)]
        for a in span:
            x, z = (at, a) if axis == "x" else (a, at)
            across = [(x - 1, z), (x + 1, z)] if axis == "x" else [(x, z - 1), (x, z + 1)]
            for y in range(G + 1, G + 4):
                n = b.name(x, y, z)
                if not n.endswith(":cube") or b.rot(x, y, z) != 0:
                    continue
                if not all(b.is_air(cx, y, cz) or not f.solid(b, cx, y, cz) for cx, cz in across):
                    continue
                mat = n.split(":")[0]
                rot = shapes.rot_toward(mat + ":cubeHalf", side)
                old = int(b.textures[z, y, x])
                b.put(x, y, z, mat + ":cubeHalf", rot, d.turn_paint(old, rot % 4, 0) if rot < 4 else old)


def shed_panels():
    """The engine shed's walls are piers and panels inside: between brick piers every fourth cell the wall is half a
    brick thick, set back from the inside face."""
    x0, z0, x1, z1 = SHED
    runs = [((x0, z), "west", z) for z in range(z0 + 1, z1)] + [((x1, z), "east", z) for z in range(z0 + 1, z1)] + \
           [((x, z0), "south", x) for x in range(x0 + 1, x1)] + [((x, z1), "north", x) for x in range(x0 + 1, x1)]
    for (x, z), out, a in runs:
        if a % 4 == 0:
            continue                                     # a pier
        for y in range(G + 1, SH_TOP - 1):
            if b.name(x, y, z) != BRICK or b.rot(x, y, z) != 0:
                continue
            ox, oz = x - f.STEP[out][0], z - f.STEP[out][1]          # the cell inside
            if not b.is_air(ox, y, oz) or f.by_door(b, ox, G, oz):
                continue
            rot = shapes.rot_toward("brickShapes:cubeHalf", out)
            b.put(x, y, z, "brickShapes:cubeHalf", rot, d.turn_paint(int(b.textures[z, y, x]), rot % 4, 0))


def gable_ends():
    """The gable-end walls of the roofs, seen from the attics inside: their cubes take a trim face toward the attic
    (the boards' joint line), the outside face and paint as they were."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if y < G + 4 or b.rot(x, y, z) != 0 or not b.name(x, y, z).endswith(":cube"):
            continue
        for side, (dx, dz) in f.STEP.items():
            ix, iz = x + dx, z + dz
            ox, oz = x - dx, z - dz
            if b.inb(ix, y, iz) and b.inb(ox, y, oz) and b.is_air(ix, y, iz) and b.inside[iz, y, ix] \
                    and b.is_air(ox, y, oz) and not b.inside[oz, y, ox]:
                mat = b.name(x, y, z).split(":")[0]
                rot = shapes.rot_facing("cubeTrimHalfSplit", side)
                b.put(x, y, z, mat + ":cubeTrimHalfSplit", rot, d.turn_paint(int(b.textures[z, y, x]), rot, 0))
                break


def variety():
    """Worn edges and small parts round the yard (after the mouldings)."""
    r = random.Random(SITE.base + "variety")
    partitions()
    shed_panels()
    gable_ends()
    # rubble: brick at the shed's stores, concrete by the turntable's broken coping, splintered ties by the stacks
    for x, z, n in ((65, 80, "brickShapes:brickDestroyed01"), (65, 79, "brickShapes:brickHalfDestroyed04"),
                    (65, 74, "brickShapes:brickDestroyed02"), (38, 66, "brickShapes:brickHalfDestroyed05"),
                    (38, 67, "brickShapes:brickDestroyed04"), (58, 87, "brickShapes:brickHalfCenteredDestroyed01"),
                    (53, 57, "concreteHalfDestroyed05Left"), (52, 58, "concreteHalfDestroyed06"),
                    (37, 57, "concreteHalfDestroyed07Left"), (38, 56, "concreteHalfDestroyed08"),
                    (38, 44, "concreteDestroyedFiller01"), (36, 57, "concreteDestroyedFiller02"),
                    (13, 76, "woodHalfDestroyed07Left"), (19, 76, "woodHalfDestroyed08"), (25, 77, "woodHalfDestroyed09"),
                    (13, 80, "woodDestroyedFiller01"), (20, 80, "woodDestroyedFiller02"), (26, 80, "woodHalfDestroyedFiller01")):
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep and not f.by_door(b, x, G, z):
            try:
                f.put_wreck(b, x, G, z, n, tex=paint(SHED_BRICK if "brick" in n else 0))
            except AssertionError:
                FAILED.append(("wreck", (x, z, n), ""))
    # more of it: outside the gate where the barriers were rammed, along the shed, at the tie stacks
    for x, z, n in ((44, 4, "concreteDestroyed01"), (45, 3, "concreteDestroyed03"), (55, 5, "concreteDestroyed02"),
                    (58, 4, "concreteDestroyed04"), (56, 2, "concreteDestroyedFiller03"), (47, 5, "concreteDestroyedFiller04"),
                    (36, 58, "concreteHalfDestroyed07Right"), (52, 57, "concreteHalfDestroyed05Right"),
                    (58, 88, "brickShapes:brickHalfCenteredDestroyed02"), (64, 72, "brickShapes:brickHalfCenteredDestroyed03"),
                    (38, 68, "brickShapes:brickHalfCenteredDestroyed04"), (38, 86, "brickShapes:brickDestroyed04"),
                    (17, 76, "woodDestroyedFiller03"), (23, 76, "woodDestroyedFiller04"), (27, 74, "woodPillar50Destroyed"),
                    (11, 77, "woodPillar50CornerDestroyed"), (8, 33, "woodCTRQuarterBroken")):
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep and not f.by_door(b, x, G, z) and f.clear_of_steps(b, x, G, z):
            try:
                f.put_wreck(b, x, G, z, n, tex=paint(SHED_BRICK if "brick" in n else 0))
            except AssertionError:
                FAILED.append(("wreck", (x, z, n), ""))
    # awnings over the goods shed's dock doors and the bunkhouse's end door, the platform's edge coping
    for xa in (14, 23):
        for x in range(xa, xa + 3):
            if b.is_air(x, DOCK + 3, GOODS[1] - 1):
                d.put_facing(b, x, DOCK + 3, GOODS[1] - 1, M + "awningTip", "south", tex=paint(RUST))
    for z in range(15, 42):
        if b.name(42, G - 1, z) == "terrConcrete":
            b.put(42, G - 1, z, "concreteShapes:cubeTrimQuarterEdgeDouble", 1, paint(P["concrete"]))
    # small parts: grab irons and brake rods on the boxcars, finials on the signal box, the woodpile's log ends,
    # the gantry crane's trolley truss, brackets under the gantry, the turntable's coping corners
    for z in range(CAR_Z0 + 2, CAR_Z0 + 12, 4):
        if b.is_air(EAST_TX - 1, G + 2, z):
            b.put(EAST_TX - 1, G + 2, z, ST + "pillar0.05", 0, paint(15))
        if b.is_air(EAST_TX - 1, G + 1, z + 1):
            try_put(EAST_TX - 1, G + 1, z + 1, ST + "pillar0.025Middle", shapes.rot_facing("pillar0.025Middle", "west"),
                    paint(15))
    for x in (BOX[0] - 1, BOX[2] + 1):
        for y in range(BOX_ROOF + 1, BOX_ROOF + 8):
            if b.name(x, y, 11).startswith("woodShapes:") and b.is_air(x, y + 1, 11):
                b.put(x, y + 1, 11, W + "cone", 0, paint(BLACK))
                break
    for z in (31, 33, 35):
        if b.is_air(DEPOT[0] - 1, G + 2, z):
            b.put(DEPOT[0] - 1, G + 2, z, "woodLogPillar100", 0)
    for z in range(72, 81):
        if b.is_air(20, G + 6, z):
            b.put(20, G + 6, z, M + "trussingCentered", 1, paint(YELLOW))
    for x in (GATE[0] + 2, GATE[1] - 2):
        if b.is_air(x, WALK - 2, WZ0 + 1):
            try_put(x, WALK - 2, WZ0 + 1, ST + "plateBracketCentered", shapes.rot_facing("plateBracketCentered", "south"),
                    paint(METAL))
    for x in (12, 27):
        for z in (72, 80):
            if b.is_air(x, G + 6, z):
                try_put(x, G + 6, z, ST + "polePlateHalf", shapes.rot_facing("polePlateHalf", "south" if z == 72 else "north"),
                        paint(YELLOW))
    for z in (72, 73):
        for x in (13, 26):
            if b.is_air(x, G, z):
                b.put(x, G, z, ST + "halfLengthPillar50", 0, paint(RUST))
    for x in (BUNK[0], BUNK[2]):
        if b.is_air(x, G, BUNK[3] + 2) or b.name(x, G, BUNK[3] + 2).endswith("railing"):
            put_air(x, G, BUNK[3] + 2)
            b.put(x, G, BUNK[3] + 2, W + "railingCorner", shapes.rot_edges(W + "railingCorner", {"north",
                  "west" if x == BUNK[0] else "east"}), paint(DEPOT_TRIM))
    # posters, boards and clocks on the walls the dressing leaves bare
    for x, y, z, n, side in ((56, G + 1, 77, "signBulletinBoard01", "east"), (40, G + 1, 69, "posterCalendarWorkingStiff", "west"),
                             (56, G + 3, 81, "wallClockWorking", "east"), (19, DOCK + 1, 63, "signBulletinBoard01", "north"),
                             (26, DOCK + 3, 63, "wallClockWorking", "north"), (60, G + 1, 81, "posterSparky", "north"),
                             (63, G + 1, 23, "posterCats", "north"), (77, G + 1, 23, "posterCat", "north"),
                             (12, WALK + 1, 14, "posterCalendarWorkingStiff", "north"), (8, G + 1, 14, "posterCats", "north"),
                             (36, G + 1, 30, "posterCalendarWorkingStiff", "south"), (25, G + 1, 38, "posterSparky", "west"),
                             (12, G + 3, 63, "wallClockWorking", "north"), (88, G + 1, 14, "signBulletinBoard01", "north")):
        hang_safe(x, y, z, n, side)
    wall_band("signal_room", WALK + 1, "cubeTrimHalfSplit")
    for room in ("ticket", "bunks_e", "dispatch"):           # under a crown or a drop ceiling the body is the low course
        wall_band(room, SITE.rooms[room].y + 1, "cubeTrimHalfSplit")
    for room in ("goods", "washroom", "kitchen", "stores", "locking_room", "tie_store", "parcels", "dispatch", "bunks_w",
                 "bunks_e", "ticket"):
        rm = SITE.rooms[room]
        try:
            wall_band(room, rm.y + 2, "cubeTrimHalfSplit")
        except Exception as e:                   # noqa: BLE001
            FAILED.append(("band", room, str(e)[:80]))
    # pipe supports under the fuel line, the dock's and the platform's corners rounded, plumbing in the washroom
    for x in range(50, 59, 3):
        if b.name(x, G, 59).startswith(ST + "pipe") and b.name(x, G - 1, 59).startswith("terr"):
            b.put(x, G - 1, 59, "concreteShapes:quarterPillar1m", 1, paint(P["concrete"]))
    for x, face in ((GOODS[0], "west"), (GOODS[2], "south")):
        if b.name(x, G, GOODS[1] - 2).startswith("concreteShapes:"):
            b.put(x, G, GOODS[1] - 2, "concreteShapes:cubeTrimQuarterEdgeRound",
                  shapes.rot_facing("cubeTrimQuarterEdgeRound", face), paint(P["concrete"]))
    for x in (38, 42):
        if b.name(x, G - 1, 14).startswith("terr"):
            b.put(x, G - 1, 14, "concreteShapes:cubeQuarterRoundOutside", 0 if x == 42 else 1, paint(P["concrete"]))
    # conduit down the walls of the work rooms
    for room, every in (("shed", 5), ("goods", 5), ("stores", 4), ("locking_room", 4), ("tie_store", 3), ("parcels", 3),
                        ("signal_room", 4), ("dispatch", 4)):
        rm = SITE.rooms[room]
        n = 0
        for side in ("north", "east", "south", "west"):
            for i, (x, z) in enumerate(rm.inner(side)):
                if i % every != 2:
                    continue
                col = range(rm.y + 1, min(rm.y + rm.h - 1, rm.y + 4))
                wx, wz = x + f.STEP[side][0], z + f.STEP[side][1]
                if not all(b.is_air(x, y, z) and (x, y, z) not in SITE.keep and f.closes(b, wx, y, wz, f.OPPOSITE[side])
                           for y in col) or f.by_door(b, x, rm.y, z) or not f.clear_of_steps(b, x, rm.y, z) \
                        or f.at_window(b, [(wx, y, wz) for y in col]):
                    continue
                for y in col:
                    SITE.back(x, y, z, "conduit01" if y < col[-1] else "conduit01End", side)
                n += 1
    # the SE lookout's roof corners rounded, the dock's edge trimmed, a torn sheet on the goods shed
    x0, z0, x1, z1 = TOWERS["se"]
    for x, z, face in ((x0 - 1, z0 - 1, "south"), (x1 + 1, z0 - 1, "east"), (x1 + 1, z1 + 1, "north"),
                       (x0 - 1, z1 + 1, "west")):
        if b.inb(x, LOOK + 2, z) and not b.is_air(x, LOOK + 2, z):
            b.put(x, LOOK + 2, z, M + "cubeTrimQuarterEdgeRound", shapes.rot_facing("cubeTrimQuarterEdgeRound", face),
                  paint(RUST))
    gx0, gz0, gx1, gz1 = GOODS
    for x in range(gx0, gx1 + 1):
        if b.name(x, G, gz0 - 2) == "concreteShapes:cube":
            b.put(x, G, gz0 - 2, "concreteShapes:cubeTrimQuarterEdge", 2, int(b.textures[gz0 - 2, G, x]))
    if b.is_air(gx1 + 1, DOCK + 2, 60):
        d.put_toward(b, gx1 + 1, DOCK + 2, 60, M + "plateDestroyed03", "west")
    # grab irons and ladders on the cars' yard-side ends
    for z in (CAR_Z0, CAR_Z1):
        for y in range(CAR_Y0, WALK - 1):
            x = EAST_TX - 1
            over_steps = any("stairs" in b.name(x, y - k, z) for k in (1, 2))     # not across a flight beside the car
            if b.is_air(x, y, z) and not over_steps:
                b.put(x, y, z, M + "ladderRails", shapes.rot_facing("ladderRails", "west"), paint(15))
    # the fuel line's ends: a bend up into the column's stand and a flange at the tank
    if b.is_air(48, G, 59):
        b.put(48, G, 59, ST + "pipeCorner", 0, paint(YELLOW))
    if b.is_air(59, G + 1, 59):
        b.put(59, G + 1, 59, ST + "pipeFlangeBottom", 0, paint(YELLOW))
    # brick arches in the shed door's top corners, the bunkhouse porch's corner rails
    for x, face in ((LEAD_TX - 1, "south"), (LEAD_TX + 4, "south")):
        if b.is_air(x, G + 5, SHED[1]):
            b.put(x, G + 5, SHED[1], "brickShapes:arch", shapes.rot_toward("brickShapes:arch", "north",
                                                                           "west" if x < LEAD_TX else "east"),
                  paint(SHED_BRICK))


def garden_and_gallery():
    """The crew's vegetable patch in a picket fence by the bunkhouse, firewood against the depot, and the steel
    gallery in the engine shed's north-west corner the shed hands reach the high windows from."""
    x0, z0, x1, z1 = 54, 13, 57, 22
    fence = W + "fencePicketFull"
    corner = W + "fencePicketCorner"
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            edges = {s_ for s_, on in (("south", z == z0), ("north", z == z1), ("west", x == x0), ("east", x == x1)) if on}
            if not edges or (x, z) == (x0, 18):
                continue
            name = fence if len(edges) == 1 else corner
            b.put(x, G, z, name, shapes.rot_edges(name, edges), paint(P["white"]))
    for x in (55, 56):
        for z in range(z0 + 1, z1):
            b.put(x, G, z, "farmPlotBlockRaised", 0)
            if (x + z) % 3:
                b.put(x, G + 1, z, "plantedPotato3Harvest" if x == 55 else "plantedCorn3Harvest", rng.randrange(4))
    SITE.keep |= {(x0 - 1, G, 18), (x0 + 1, G, 18)}
    for z in range(31, 36):
        for y, n in ((G, "logsWall01"), (G + 1, "logsHalf")):
            if b.is_air(DEPOT[0] - 1, y, z):
                b.put(DEPOT[0] - 1, y, z, W + n, shapes.rot_facing(n, "west"), paint(P["oak"]))
    f.thin_flight(b, 42, G, 76, "north", 4)
    f.platform(b, 40, 42, 80, 86, G + 4, open_edges=[(42, 80, "south")] + [(40, z, "west") for z in range(80, 87)])


SIGNAL_ROT = fronts.rot_facing("signTrafficLight", "south")


# ---- the round -------------------------------------------------------------------------------------------------------
def flights():
    # SE lookout: from the south walk (climb east) and from the car line's south stub (climb south)
    wall_flight(80, WZ0 + 2, "east", 2, "left", outer=(0, -2))
    wall_flight(EAST_TX + 2, 19, "south", 3, "right", outer=(1, 0))
    # NE water tower: from the car line's north stub (climb north) and the north walk (climb east)
    wall_flight(EAST_TX, 80, "north", 3, "left", outer=(3, 0))
    wall_flight(80, WZ1 - 1, "east", 2, "right", outer=(0, 1))
    # NW floodlight tower: from the north walk (climb west) and the west walk (climb north)
    wall_flight(15, WZ1 - 2, "west", 2, "left", outer=(0, 2))
    wall_flight(WX0 + 1, 80, "north", 2, "right", outer=(-1, 0))


def round_():
    T = lambda x, z: ("T", (x, LOOK, z))          # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = True
    SITE.route = [
        ("T", (9, WALK, 11)),                                            # the signal box's operating room
        Wk(13, 10), Wk(16, 10), Wk(40, 10), Wk(53, 10), Wk(78, 10),      # out through its east wall, over the gantry
        Wk(79, 10), Wk(83, 10, LOOK),                                    # up to the crib tower
        T(87, 12),
        Wk(88, 16, LOOK), Wk(88, 20), Wk(88, 40), Wk(88, 60), Wk(88, 79),  # down to the cars, north along their roofs
        Wk(88, 83, LOOK),
        T(87, 87),                                                       # under the water tank
        Wk(83, 89, LOOK), Wk(79, 89), Wk(16, 89),                        # down to the north walk, west
        Wk(12, 89, LOOK),
        T(9, 86),                                                        # the floodlight tower
        Wk(6, 83, LOOK), Wk(6, 79), Wk(6, 16),                           # down to the west walk, south
        Wk(6, 14),                                                       # into the signal box
    ]


def check_walk():
    pts = [c for _, c in SITE.route]
    for a, c in zip(pts, pts[1:] + pts[:1]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < WALK)
        assert c in seen, ("hop off the walk", a, c)


def no_sleepers():
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest", "questGenerator")):
            b.put(x, y, z, "air")


def perimeter():
    ground()
    tracks()
    turntable()
    crib_wall()
    stubs()
    east_cars()
    signal_box()
    crib_tower()
    water_tower()
    floodlight_tower()
    gantry()
    flights()
    lookout_rails(83, 8, 91, 16, LOOK, {(83, 9), (83, 10), (87, 16), (88, 16), (89, 16)}, {"west", "north"})
    lookout_rails(83, 83, 91, 91, LOOK, {(83, 89), (83, 90), (87, 83), (88, 83), (89, 83)}, {"west", "south"})
    lookout_rails(4, 83, 12, 91, LOOK, {(12, 89), (12, 90), (5, 83), (6, 83)}, {"east", "south"})
    parapet()
    walk_rails()
    signal_box_inside()


def quick():
    """Build what there is and save it raw, without the checks (for renders while building)."""
    perimeter()
    for fn in BUILD:
        fn()
    SITE.merge_doors()
    SITE.paint_pass()
    SITE.mouldings()
    for fn in SITE.after_mouldings + [detail, variety]:
        fn()
    SITE.lights()
    RAW.mkdir(exist_ok=True)
    b.save(str(RAW / SITE.base))
    print("QUICK", SITE.base)
    for x in FAILED:
        print("FAILED", *x)


BUILD = [depot, engine_shed, bunkhouse, goods_shed, depot_inside, shed_inside, bunkhouse_inside, goods_inside,
         lambda: caboose(SPOKE_TZ, 65, 74), lambda: flatcar(SPOKE_TZ, 53, 62), yard, chicane, extras, garden_and_gallery]


def main():
    perimeter()
    for fn in BUILD:
        fn()
    no_sleepers()
    SITE.after_mouldings.append(detail)
    SITE.after_mouldings.append(variety)
    SITE.after_mouldings.append(no_sleepers)
    round_()
    check_walk()
    SITE.entry = (50, G, 1)
    SITE.road_exit(48, 0, w=5)
    SITE.finish(RAW)
    for x in FAILED:
        print("FAILED", *x)
    import numpy as np
    names = {b.name(int(x), int(y), int(z)) for z, y, x in np.argwhere(b.blocks != 0)}
    used = sorted({n.split(":")[1] if ":" in n else n for n in names if ":" in n or shapes.known(n)})
    print("SHAPES", len(used))
    if "--shapes" in sys.argv:
        print(" ".join(used))


if __name__ == "__main__":
    quick() if "--quick" in sys.argv else main()
