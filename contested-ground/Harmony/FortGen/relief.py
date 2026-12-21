"""cg_base_relief: Whiteriver's seat (tier 5). A National Guard field hospital and relief camp on open ground that
Whiteriver runs: a line of HESCO baskets (the game's earth-filled military barriers) round the camp, razor wire on top,
a chain-link fence standing off outside it, and inside an orderly relief operation: the decontamination and intake
tents just inside the gate, the command post where supplies are handed out over the counter, the research lab behind
it where the faction's scientists work on the cure, the field hospital's white tents with their red crosses, the
isolation ward in its own fenced yard, the barracks tents, the mess tent and the washroom, the motor pool, the supply
yard, the generators, the water tank and the helipad. Bases change hands, so the only markings are medical and relief
signage.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3; 96 x 96):
- Perimeter: HESCO three deep on x 4-6 / 89-91 and z 10-12 / 89-91: the outer line three high (y 3-5), the middle
  line packed earth under barricade boards and the inner line two high (y 3-4), so the walk (WALK, feet y 5) runs on
  the baskets' top with the outer line as a waist-high parapet. Razor-wire concertina along the outer line's top, a
  pipe rail on the yard edge of the inner lane. A chain-link fence (x 1 / 94, z 5 / 94) with coils of wire in the
  strip between.
- Gate (x 44-51, no door): a vehicle checkpoint: the fence's opening, a lift-barrier boom standing open, the guard
  booth, a jersey-barrier chicane on the road, the "+ RELIEF STATION +" and "DECONTAMINATION AHEAD" boards. Inside,
  the decontamination tent (x 33-41) and the intake tent (x 23-31) off the drive, the vehicle wash pad beside it.
- Towers (5 x 5 decks, feet LOOK y 8): a plywood guard cab with a tin roof on scaffold posts, on stacked baskets where
  it stands on the wall and on posts where it reaches into the yard: two flanking the gate (GW x 39-43, GE x 52-56,
  z 9-13) and two in the back corners (NW, NE). Three solid steps up from the walk to each.
- Sentries walk GW -> south and west walks -> NW -> north walk -> NE -> east and south walks -> GE, and back (the gate
  splits the south wall, so it isn't a loop), on the walk's middle lane (the inner one carries the rail).
- Command post (a plywood B-hut, x 33-43, z 30-47): the distribution hall with the issue counter, the quartermaster
  behind it in the issue store (the desk, 35, 3, 37), the radio room. The research lab (a white hard-sided shelter,
  x 21-33) shares the store's back wall: three cells behind the desk is the lab, where the scientist stands at two of
  the four placements (at the other two, in the hall at the counter's end).
- Field hospital (white tents with red crosses, x 20-39, z 56-72): triage and the ward; the isolation ward's two yellow
  tents in a chain-link yard (x 44-67, z 73-87). Barracks (two army-green tents, west), the mess tent and the field
  kitchen trailer (north-west), the washroom hut. Motor pool (south-east, under a steel canopy: workbench, forge,
  cement mixer), the fuel point, supply yard, generators and the water tank (east), helipad (north-east).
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

SX, SY, SZ = 96, 34, 96
SITE = FortSite("cg_base_relief", 5, (SX, SY, SZ), theme="cgfort", seat="whiteriver")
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
WALK = G + 2               # wall-walk feet: on the inner baskets' top
DECK = G + 4               # tower deck slab
LOOK = G + 5               # tower lookout feet
ST = "steelShapes:"
WOOD = W + "cube"
STAIR_W = W + "stairsFilledVerticalUV"
RAIL_ONLY = ST + "catwalkV2RailOnly"
RAIL_ONLY_CORNER = ST + "catwalkV2RailOnlyCorner"
HESCO = "barrierMilitary"  # the game's HESCO basket: wire mesh and geotextile round earth, one cell

PLY = 167                  # Plywood: the B-huts and the guard cabs
ROUGH = 11                 # Rough_cut_wood: stairs
BLACK = 12                 # Wood_black: posts
OD = 160                   # olive drab (green paint): rails, scaffold, trim
TAN = 133                  # beige striped corrugated sheet
WHITE_M = 89               # white sheet metal: the lab shelter
TIN = 136                  # green metal roof: the cabs and the B-huts
RUST = P["rust"]
METAL = P["metal_base"]
RED = P["red"]
WHITE = P["white"]
YELLOW = P["yellow"]
CONC = P["concrete"]

# the ring: outer lines of each side (each three deep, inward)
WX0, WX1, WZ0, WZ1 = 4, 91, 10, 91
GATE = (44, 51)            # the gate opening in the south wall (x)
TOWERS = {"gw": (39, 9, 43, 13), "ge": (52, 9, 56, 13), "nw": (4, 87, 8, 91), "ne": (87, 87, 91, 91)}
CLOSED = {"gw": {"south"}, "ge": {"south"}, "nw": {"west", "north"}, "ne": {"east", "north"}}
FENCE = (1, 94, 5, 94)     # the chain-link fence line: x0, x1, z0, z1


def put_air(x, y, z):
    if b.inb(x, y, z) and b.name(x, y, z) not in ("air", "child"):
        b.put(x, y, z, "air")


def try_put(x, y, z, name, rot=0, tex=0):
    try:
        b.put(x, y, z, name, rot, tex)
        return True
    except (ValueError, AssertionError) as e:
        FAILED.append(("put", (x, y, z, name), str(e)[:100]))
        return False


def hang_safe(x, y, z, name, side):
    try:
        f.hang(b, x, y, z, name, side)
        return True
    except (ValueError, AssertionError) as e:
        FAILED.append(("hang", (x, y, z, name), str(e)[:120]))
        return False


def rot_box(name, lo=None, hi=None):
    """The first rotation (0-23) whose bounding box matches the given corners (None: any), to 0.05."""
    for r in range(24):
        l, h = shapes.box(name, r)
        if all(abs(l[i] - v) < 0.05 for i, v in enumerate(lo or ()) if v is not None) and \
                all(abs(h[i] - v) < 0.05 for i, v in enumerate(hi or ()) if v is not None):
            return r
    raise shapes.UnknownShape(f"{name}: no rotation with box {lo} {hi}")


def rot_thin(name, axis):
    """A rotation (0-3) that leaves the shape thinnest along `axis` ("x" or "z"), standing upright."""
    i = 0 if axis == "x" else 2
    return min(range(4), key=lambda r: (lambda lo, hi: hi[i] - lo[i])(*shapes.box(name, r)))


def in_tower(x, z, pad=0):
    return any(x0 - pad <= x <= x1 + pad and z0 - pad <= z <= z1 + pad for x0, z0, x1, z1 in TOWERS.values())


def put_vehicle(x, y, z, name, facing):
    rot = fronts.rot_facing(name, facing)
    need = [(x, y, z)] + b.other_cells(x, y, z, name, rot)
    if all(b.inb(*c) and b.is_air(*c) for c in need):
        b.put(x, y, z, name, rot)
        return True
    FAILED.append(("vehicle", (x, z, name), ""))
    return False


def keep_box(x0, z0, x1, z1, y=G):
    SITE.keep |= {(x, y, z) for x in range(x0, x1 + 1) for z in range(z0, z1 + 1)}


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    b.fill(WX0 + 3, G - 1, WZ0 + 3, WX1 - 3, G - 1, WZ1 - 3, "terrGravel")
    b.fill(GATE[0], G - 1, 0, GATE[1], G - 1, 29, "terrAsphalt")           # the drive, from the road through the gate
    b.fill(44, G - 1, 30, 58, G - 1, 50, "terrAsphalt")                    # the square in front of the command post
    b.fill(52, G - 1, 14, 60, G - 1, 24, "terrConcrete")                   # the wash pad
    b.fill(GATE[0] - 4, G - 1, 5, GATE[1] + 6, G - 1, 9, "terrGravel")     # the checkpoint between fence and wall


# ---- the HESCO ring -------------------------------------------------------------------------------------------------
def ring_cells():
    """Every wall cell: (x, z, k), k 0 the outer line, 1 the middle, 2 the inner one; the gate left out."""
    out = {}
    for x in range(WX0, WX1 + 1):
        for z in range(WZ0, WZ1 + 1):
            k = min(x - WX0, WX1 - x, z - WZ0, WZ1 - z)
            if k <= 2 and not (z <= WZ0 + 2 and GATE[0] <= x <= GATE[1]):
                out[(x, z)] = k
    return out


def outward(x, z):
    """The side of the camp a wall cell is on."""
    dist = {"west": x - WX0, "east": WX1 - x, "south": z - WZ0, "north": WZ1 - z}
    return min(dist, key=dist.get)


def basket(x, y, z):
    """One HESCO basket, turned now and then so the mesh and its seams don't repeat."""
    put_air(x, y, z)
    b.put(x, y, z, HESCO, random.Random(f"h{x}.{y}.{z}").randrange(4))


def hesco_ring():
    cells = ring_cells()
    SITE.ring = cells
    for (x, z), k in cells.items():
        if k == 1:                                        # the middle line: packed earth, under the walk's boards
            for y in (G, G + 1):
                b.put(x, y, z, "concreteShapes:cube", 0, paint(P["concrete"], top=PLANK))
        else:
            for y in range(G, G + (3 if k == 0 else 2)):
                basket(x, y, z)


PLANK = 125                # the boards laid on the middle line's top: barricade boards (a flat run, not a stair)


def walk_cell(x, z):
    return SITE.ring.get((x, z)) in (1, 2) and not in_tower(x, z)


def concertina():
    """Razor wire along the outer line's top, a coil in each cell, with a short gap here and there where a coil was
    cut out and never replaced."""
    for (x, z), k in SITE.ring.items():
        if k != 0 or in_tower(x, z) or not b.is_air(x, G + 3, z):
            continue
        side = outward(x, z)
        along = z if side in ("west", "east") else x
        if random.Random(f"cut{along}{side}").random() < 0.05:
            continue
        rot = 1 if side in ("west", "east") else 0
        b.put(x, G + 3, z, "barbedWireSpindle1m", rot if along % 2 else rot + 2)


NO_RAIL = set()


def walk_rails():
    """A steel pipe rail along the yard edge of the walk's inner lane wherever it drops to the yard."""
    for (x, z), k in SITE.ring.items():
        if k != 2 or in_tower(x, z) or (x, WALK, z) in NO_RAIL:
            continue
        edges = set()
        for side, (dx, dz) in f.STEP.items():
            nx, nz = x + dx, z + dz
            if (nx, nz) in SITE.ring or in_tower(nx, nz):
                continue
            if b.is_air(nx, WALK - 1, nz) or not f.solid(b, nx, WALK - 1, nz):
                edges.add(side)
        if not edges or not b.is_air(x, WALK, z):
            continue
        name = RAIL_ONLY if len(edges) == 1 else RAIL_ONLY_CORNER
        try:
            b.put(x, WALK, z, name, shapes.rot_edges(name, edges), paint(OD))
        except shapes.UnknownShape:
            FAILED.append(("rail", (x, z), str(edges)))


def outer_fence():
    """The chain-link fence standing off two cells outside the baskets, open at the gate."""
    x0, x1, z0, z1 = FENCE
    out = f"{GATE[0]},{GATE[1]}"
    path = [(GATE[0] - 1, z0), (x0, z0), (x0, z1), (x1, z1), (x1, z0), (GATE[1] + 1, z0)]
    import exterior
    exterior.fence(b, path, G, hand="left")
    SITE.keep |= {(x, G, z) for x in range(GATE[0], GATE[1] + 1) for z in range(0, 14)}
    return out


def wire_belt():
    """Coils of razor wire in the strip between the fence and the baskets, with gaps a man could pick through."""
    x0, x1, z0, z1 = FENCE
    cells = []
    for z in range(z0 + 1, z1):
        cells += [(x0 + 1, z), (x1 - 1, z)]
    for x in range(x0 + 1, x1):
        cells += [(x, z1 - 1)]
        if not GATE[0] - 9 <= x <= GATE[1] + 9:
            cells += [(x, z0 + 2)]
    r = random.Random(SITE.base + "belt")
    for x, z in cells:
        if b.is_air(x, G, z) and r.random() < 0.55 and (x, G, z) not in SITE.keep:
            side = "west" if x <= x0 + 1 else "east" if x >= x1 - 1 else "north"
            b.put(x, G, z, "barbedWireSpindle1m", 1 if side in ("west", "east") else 0)


# ---- towers ---------------------------------------------------------------------------------------------------------
def tower_base(name):
    """Baskets stacked up under the deck where it stands on the wall, scaffold posts where it reaches the yard."""
    x0, z0, x1, z1 = TOWERS[name]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if (x, z) in SITE.ring:
                k = SITE.ring[(x, z)]
                for y in range(G, DECK):
                    if k == 1 and y < G + 2:
                        continue
                    if b.is_air(x, y, z):
                        basket(x, y, z)
    for x, z in ((x0, z0), (x1, z0), (x0, z1), (x1, z1), ((x0 + x1) // 2, z0), ((x0 + x1) // 2, z1),
                 (x0, (z0 + z1) // 2), (x1, (z0 + z1) // 2)):
        if (x, z) in SITE.ring:
            continue
        b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC))
        for y in range(G, DECK):
            put_air(x, y, z)
            b.put(x, y, z, ST + "pillar50", 0, paint(OD))


def tower(name):
    x0, z0, x1, z1 = TOWERS[name]
    tower_base(name)
    for x in range(x0, x1 + 1):                          # the deck: plywood on the baskets and the posts
        for z in range(z0, z1 + 1):
            put_air(x, DECK, z)
            b.put(x, DECK, z, WOOD, 0, paint(PLY, top=PLANK))
    closed = CLOSED[name]
    posts = [(x0, z0), (x1, z0), (x0, z1), (x1, z1)]
    for x, z in posts:
        for y in range(LOOK, LOOK + 3):
            b.put(x, y, z, ST + "pillar50", 0, paint(OD))
    SITE.tower_edges = getattr(SITE, "tower_edges", {})
    SITE.tower_edges[name] = closed
    b.mark_inside(x0 + 1, LOOK, z0 + 1, x1 - 1, LOOK + 2, z1 - 1)
    # the roof: tin on the posts' heads and the cab's lintels, a narrow eave all round
    for x in range(x0 - 1, x1 + 2):
        for z in range(z0 - 1, z1 + 2):
            if not b.inb(x, LOOK + 3, z):
                continue
            inside = x0 <= x <= x1 and z0 <= z <= z1
            inward = [s for s, (dx, dz) in f.STEP.items() if x0 <= x + dx <= x1 and z0 <= z + dz <= z1]
            if inside:
                d.put_toward(b, x, LOOK + 3, z, M + "plate", "bottom", tex=paint(TIN))
            elif len(inward) == 1:
                d.put_toward(b, x, LOOK + 3, z, M + "plateHalf", "bottom", inward[0], tex=paint(TIN))
    cx, cz = (x0 + x1) // 2, (z0 + z1) // 2
    b.put(cx, LOOK + 2, cz, "lanternOld_04", 0)          # right under the roof
    b.light_on(cx, LOOK + 2, cz)


def tower_walls(name, arrivals):
    """The guard cab: plywood walls with a window band on the closed sides, a waist-high plywood parapet on the
    others, open where a flight arrives."""
    x0, z0, x1, z1 = TOWERS[name]
    closed = CLOSED[name]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if (x, z) in ((x0, z0), (x1, z0), (x0, z1), (x1, z1)) or (x, z) in arrivals:
                continue
            sides = [s for s, on in (("west", x == x0), ("east", x == x1), ("south", z == z0), ("north", z == z1)) if on]
            if not sides:
                continue
            side = sides[0]
            if side in closed:
                b.put(x, LOOK, z, WOOD, 0, paint(PLY))
                d.put_toward(b, x, LOOK + 2, z, W + "cubeHalf", "top", tex=paint(PLY))
            else:
                d.put_toward(b, x, LOOK, z, W + "cubeHalf", side, tex=paint(PLY))


def wall_flight(x, z, climb, width, rail):
    """Three solid steps up from the walk to a tower deck, on the walk's lanes; the parapet beside them rises as
    stacked baskets."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    for i in range(-1, 3):
        for w in range(width):
            for y in range(WALK, WALK + 4):
                cx, cz = x + dx * i + rx * w, z + dz * i + rz * w
                if (i >= 0 or y > WALK) and not in_tower(cx, cz):
                    put_air(cx, y, cz)
    f.stair_flight(b, x, WALK, z, climb, 3, width=width, name=STAIR_W, fill=WOOD, tex=paint(ROUGH), rail=rail,
                   guard=False)
    for i in range(-1, 3):
        for w in range(width):
            NO_RAIL.add((x + dx * i + rx * w, WALK, z + dz * i + rz * w))
    for w in range(width):
        SITE.keep.add((x - dx + rx * w, WALK, z - dz + rz * w))
    # the outer line beside the steps: baskets up to the deck
    for i in range(3):
        for w in (-1, width):
            cx, cz = x + dx * i + rx * w, z + dz * i + rz * w
            if SITE.ring.get((cx, cz)) == 0:
                for y in range(G + 3, G + 3 + (1 if i < 2 else 1)):
                    if b.is_air(cx, y, cz) or b.name(cx, y, cz).startswith("barbedWire"):
                        basket(cx, y, cz)


def yard_flight(x, z, climb, width=2):
    """Two solid steps from the yard onto the walk (the inner baskets' top); the rail opens where they arrive."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    f.stair_flight(b, x, G, z, climb, 2, width=width, name=STAIR_W, fill=WOOD, tex=paint(ROUGH))
    for w in range(width):
        lx, lz = x + dx * 2 + rx * w, z + dz * 2 + rz * w
        NO_RAIL.add((lx, WALK, lz))
        SITE.keep |= {(x - dx + rx * w, G, z - dz + rz * w), (lx, WALK, lz)}


def flights():
    wall_flight(36, 12, "east", 2, "left")               # GW, from the south-west walk
    wall_flight(59, 11, "west", 2, "right")              # GE, from the south-east walk
    wall_flight(5, 84, "north", 2, "right")              # NW, from the west walk
    wall_flight(11, 89, "west", 2, "left")               # NW, from the north walk
    wall_flight(84, 90, "east", 2, "right")              # NE, from the north walk
    wall_flight(89, 84, "north", 2, "left")              # NE, from the east walk
    yard_flight(8, 56, "west")
    yard_flight(30, 87, "north")
    yard_flight(87, 59, "east")
    yard_flight(21, 14, "south")
    yard_flight(62, 14, "south")


ARRIVALS = {"gw": {(39, 11), (39, 12)}, "ge": {(56, 11), (56, 12)}, "nw": {(5, 87), (6, 87), (8, 89), (8, 90)},
            "ne": {(87, 89), (87, 90), (89, 87), (90, 87)}}


def perimeter():
    ground()
    hesco_ring()
    for name in TOWERS:
        tower(name)
    flights()
    for name in TOWERS:
        tower_walls(name, ARRIVALS[name])
    concertina()
    outer_fence()


# ---- tents ----------------------------------------------------------------------------------------------------------
TENTS = {}


def tent(name, x0, z0, n, colour, *, logos=(), windows=(), floor=PLY, doors=("south", "north")):
    """One of the game's frame tents along z: wall panels on x0 and x0 + 8, the gable caps on z0 and
    z1 = z0 + 3n + 1 with a doorway in the middle of each, the roof in three-wide sections and the ridge. Inside
    x0+1..x0+7 by z0+1..z1-1, two cells high under the slopes and three down the middle aisle (x0 + 4). `logos`
    and `windows` are (side, panel) pairs: a red cross or a window in that wall panel. Returns the inside box."""
    z1 = z0 + 3 * n + 1
    T = "tentBiohazard"

    def put(x, y, z, piece, r):
        b.put(x, y, z, T + piece + colour, r)

    for x in range(x0, x0 + 9):                          # a plywood deck on a sill under the whole tent
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, WOOD, 0, paint(floor))
    put(x0 + 2, G, z0, "CapLeft", 0)
    put(x0 + 7, G, z0, "CapRight", 0)
    put(x0 + 4, G + 2, z0, "CapCenter", 0)
    put(x0 + 1, G, z1, "CapRight", 2)
    put(x0 + 6, G, z1, "CapLeft", 2)
    put(x0 + 4, G + 2, z1, "CapCenter", 2)
    for i in range(n):
        zc = z0 + 2 + 3 * i
        for x, side, r in ((x0, "west", 1), (x0 + 8, "east", 3)):
            piece = "WallMedicLogo" if (side, i) in logos else "Wall"
            put(x, G, zc, piece, r)
        put(x0 + 2, G + 2, zc, "Roof", 1)
        put(x0 + 6, G + 2, zc, "Roof", 3)
        put(x0 + 4, G + 3, zc, "RoofCenterSupport" if i in (0, n - 1) else "RoofCenter", 1)
        b.put(x0 + 4, G + 2, zc, "lightIndustrialHangingWhite", 0)      # right under the ridge
        if i % 2 == 0:
            b.light_on(x0 + 4, G + 2, zc)
    b.mark_inside(x0 + 1, G, z0 + 1, x0 + 7, G + 2, z1 - 1)
    for z in (z0, z1):
        b.mark_inside(x0 + 4, G, z, x0 + 4, G + 1, z)
    for side in doors:
        z = z0 if side == "south" else z1
        dz = -1 if side == "south" else 1
        SITE.keep |= {(x0 + 4, G, z + dz), (x0 + 4, G, z - dz), (x0 + 4, G, z)}
    box = (x0 + 1, z0 + 1, x0 + 7, z1 - 1)
    TENTS[name] = box
    return box


def bed_against(x, z, name, side):
    """A bed or bunk with its head on `side` (put by hand: back_to wants a real wall and takes the parent wrong)."""
    rot = fronts.rot_back_to(name, side)
    cells = [(x, G, z)] + b.other_cells(x, G, z, name, rot)
    if all(b.inb(*c) and b.is_air(*c) for c in cells):
        b.put(x, G, z, name, rot)
        return True
    FAILED.append(("bed", (x, z, name, side), str(cells)))
    return False


def bed_head_at(hx, hz, name, side):
    """A bed whose head cell is (hx, hz) against `side`: its footprint runs away from that side."""
    rot = fronts.rot_back_to(name, side)
    dx, dz = f.STEP[f.OPPOSITE[side]]
    for px, pz in ((hx, hz), (hx + dx, hz + dz)):
        cells = [(px, G, pz)] + b.other_cells(px, G, pz, name, rot)
        foot = {(c[0], c[2]) for c in cells}
        if foot == {(hx, hz), (hx + dx, hz + dz)} and all(b.is_air(*c) for c in cells):
            b.put(px, G, pz, name, rot)
            return True
    FAILED.append(("bed", (hx, hz, name, side), ""))
    return False


def prop_rot(facing):
    """Rotation for a prop whose front is north at rotation 0, to face `facing`."""
    return fronts.rot_facing("cntFridgeStainlessSteel", facing)


# ---- the gate and the checkpoint --------------------------------------------------------------------------------------
def checkpoint():
    """Between the fence and the wall: the lift-barrier boom standing open, the guard booth, sandbags; outside the
    fence the jersey-barrier chicane on the road and the signs."""
    # the boom: a post and its counterweight on the west side, the striped arm raised straight up
    bx, bz = GATE[0] - 1, 7
    b.put(bx, G - 1, bz, "concreteShapes:cube", 0, paint(CONC))
    b.put(bx, G, bz, ST + "cube", 0, paint(YELLOW))
    for i, y in enumerate(range(G + 1, G + 7)):
        b.put(bx, y, bz, ST + "pillar25", 0, paint(RED if i % 2 else WHITE))
    d.put_toward(b, bx - 1, G, bz, ST + "cubeHalf", "east", tex=paint(P["dark_grey"]))       # the counterweight
    # the catch post on the far side of the road
    b.put(GATE[1] + 1, G - 1, bz, "concreteShapes:cube", 0, paint(CONC))
    b.put(GATE[1] + 1, G, bz, ST + "pillar50", 0, paint(YELLOW))
    # the guard booth: plywood, a window each way, sandbags round its foot, a tin roof on top
    x0, z0, x1, z1 = 53, 6, 56, 8
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, WOOD, 0, paint(PLY))
            edge = x in (x0, x1) or z in (z0, z1)
            for y in range(G, G + 3):
                if edge:
                    b.put(x, y, z, WOOD, 0, paint(PLY))
            d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(TIN))
    b.mark_inside(x0 + 1, G, z0 + 1, x1 - 1, G + 2, z1 - 1)
    SITE.booth = (x0, z0, x1, z1)
    SITE.door(x0, G, 7, "commercialDoorV1Grey")
    SITE.keep |= {(x0 - 1, G, 7), (x0 + 1, G, 7)}
    for x in (x0 + 1, x0 + 2):
        b.put(x, G + 1, z0, W + "window01", 0)
    b.put(x1, G + 1, 7, W + "window01", 1)
    b.put(x0 + 1, G + 1, z1, W + "window01", 0)
    SITE.face(x0 + 2, G, 7, "chairFoldingMetalUnfoldedWhite", "west")
    b.put(x0 + 1, G + 2, 7, "lightIndustrialHangingWhite", 0)
    b.light_on(x0 + 1, G + 2, 7)
    for x, z, r in ((x1 + 1, 6, 0), (x1 + 1, 7, 0), (x1 + 1, 8, 0)):
        if b.is_air(x, G, z):
            b.put(x, G, z, "sandbagStraight01", prop_rot("east"))
    # sandbag nests either side of the opening inside the fence
    for x in (GATE[0] - 3, GATE[0] - 2):
        b.put(x, G, 6, "sandbagStraight01", prop_rot("south"))
    keep_box(GATE[0], 0, GATE[1], 13)


def chicane():
    """Outside the fence: jersey barriers staggered across the road so a vehicle zig-zags in, cones and a lit
    road barricade at the mouth."""
    for x in (42, 45, 48):
        SITE.lay(x, G, 3, "barrierConcrete", 0)
    for x in (47, 50, 53):
        SITE.lay(x, G, 1, "barrierConcrete", 0)
    for x, z in ((40, 1), (55, 3), (39, 4)):
        SITE.lay(x, G, z, "coneConstruction")
    for x, z in ((57, 1), (58, 2)):
        SITE.lay(x, G, z, "coneConstruction")


def letters(text, x, y, z, facing, ink):
    """Letters (a "+" is the red cross) in a row read from `facing`, left to right as seen from there, each against
    whatever stands behind its cell."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    for j, c in enumerate(text.lower()):
        if c == " ":
            continue
        shape = M + ("signNumber_" + c if c.isdigit() else "signLetter_" + ("cross" if c == "+" else c))
        d.put_facing(b, x + dx * j, y, z + dz * j, shape, facing, tex=paint(RED if c == "+" else ink))


def sign_board(text, x, z, y, facing, bg=WHITE, ink=RED, posts=True):
    """A freestanding sign: letters on a painted board of plywood cubes, the board on two posts."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    n = len(text)
    for j in range(-1, n + 1):
        cx, cz = x + dx * j, z + dz * j
        bxx, bzz = cx - ox, cz - oz
        b.put(bxx, y, bzz, WOOD, 0, paint(bg))
        if posts and (j in (-1, n) or (j + 1) % 3 == 0 and j < n - 1):      # a post every three cells carries it
            for yy in range(G, y):
                if b.is_air(bxx, yy, bzz):
                    b.put(bxx, yy, bzz, ST + "pillar50", 0, paint(OD))
    letters(text, x, y, z, facing, ink)


# ---- the decontamination tent ----------------------------------------------------------------------------------------
DECON = (33, 15, 3)        # x0, z0, panels: x 33-41, z 15-25


def decon():
    x0, z0, n = DECON
    ix0, iz0, ix1, iz1 = tent("decon", x0, z0, n, "White", windows={("west", 1), ("east", 1)})
    # the way people come in: through the gate, along a lane of white plastic barriers to the tent's south door
    for z in (17, 21):                                   # the drive's edge: people go west to the tent, vehicles on
        SITE.lay(43, G, z, "barrierPlasticWhite", 1)
    # the shower bay in the middle: a grate floor, a pipe overhead the length of the aisle, shower heads hanging
    # off it on both sides, a drain
    mx = x0 + 4
    for z in range(iz0 + 2, iz1 - 1):
        for x in range(ix0, ix1 + 1):
            b.set_paint(x, G - 1, z, top=P["steel_floor"])
    for z in range(iz0 + 3, iz1 - 2):
        b.put(mx, G + 2, z, ST + "pipeStraight", 0, paint(P["grey"]))
    SITE.decon_pipe = (mx, iz0 + 3, iz1 - 3)
    # screens between the undress, shower and dress bays
    for x, z in ((ix0 + 1, iz0 + 2), (ix1 - 1, iz0 + 2), (ix0 + 1, iz1 - 2), (ix1 - 1, iz1 - 2)):
        try_put(x, G, z, "screenCurtainDividerWhite", 1)
    # undress bay (south): benches, the bins clothes go in, the warning sign
    for z in (iz0, iz0 + 1):
        SITE.face(ix0, G, z, "chairFoldingMetalUnfoldedWhite", "east")
    for x, z in ((ix1, iz0), (ix1, iz0 + 1)):
        SITE.lay(x, G, z, "cntBarrelPlasticSingle00")
    # dress bay (north): clean clothes and towels on shelves, a basin
    SITE.back(ix0, G, iz1, "cntStoreShelfSingleBottomEmpty", "west")
    SITE.back(ix1, G, iz1, "utilitySink", "east")
    SITE.lay(ix1, G, iz1 - 1, "cntBarrelPlasticSingle00")
    keep_box(mx - 1, iz0, mx + 1, iz1)


def wash_pad():
    """Beside the drive: the vehicle wash pad, a kerb round it, the hose stand and the water bladder that feeds it."""
    x0, z0, x1, z1 = 53, 15, 59, 23
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if x in (x0, x1) or z in (z0, z1):
                b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC))
            else:
                b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC, top=P["steel_floor"] if x == 56 else CONC))
    for x in range(x0, x1 + 1):
        if b.is_air(x, G, z1):
            d.put_toward(b, x, G, z1, "concreteShapes:cubeQuarter", "bottom", "north", tex=paint(YELLOW))
    # the hose stand: a pipe up from the bladder, a gantry of pipe over the pad with nozzles
    for y in range(G, G + 4):                            # the riser from the bladder, a post at the far end
        b.put(x1 + 1, y, 19, ST + "pipeStraight", 8, paint(P["grey"]))
        b.put(x0, y, 19, ST + "pillar25", 0, paint(OD))
    b.put(x1 + 1, G + 4, 19, ST + "pipeCorner", rot_box(ST + "pipeCorner", (0, 0, 0.19), (0.81, 0.81, 0.81)),
          paint(P["grey"]))                              # the riser turns west into the bar
    for x in range(x0, x1 + 1):                          # the spray bar on the riser and the post
        b.put(x, G + 4, 19, ST + "pipeStraight", 1, paint(P["grey"]))
    for x in (x0 + 2, x0 + 4):
        b.put(x, G + 3, 19, ST + "pipeStraightOpenEnded",
              rot_box(ST + "pipeStraightOpenEnded", (None, 0, None), (None, 1, None)), paint(P["grey"]))
    water_bladder(61, 17, 63, 21, P["blue"])


def water_bladder(x0, z0, x1, z1, tex):
    """A collapsible fuel or water bladder: a low rubber pillow on the ground, its edges rounded down."""
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            edge = [s for s, on in (("west", x == x0), ("east", x == x1), ("south", z == z0), ("north", z == z1)) if on]
            if len(edge) == 2:
                d.put_toward(b, x, G, z, "concreteShapes:cubeQuarter", "bottom", edge[0], tex=paint(tex))
            elif edge:
                d.put_facing(b, x, G, z, "concreteShapes:ramp", edge[0], tex=paint(tex))
            else:
                d.put_toward(b, x, G, z, "concreteShapes:cubeHalf", "bottom", tex=paint(tex))
            SITE.keep.add((x, G, z))


# ---- the command post and the lab -----------------------------------------------------------------------------------
CP = (33, 30, 43, 47)
LAB = (21, 31, 33, 46)
DESK = (35, G, 37)
CROOF = G + 4              # the B-hut's ceiling slab


def command_post():
    x0, z0, x1, z1 = CP
    lx0, lz0, lx1, lz1 = LAB
    SITE.shell(lx0, lz0, lx1, lz1, G - 1, CROOF, {"all": WHITE_M, "top": P["tarpaper"]}, mat=M + "cube")
    SITE.shell(x0, z0, x1, z1, G - 1, CROOF, {"all": PLY, "top": P["tarpaper"]}, mat=WOOD)
    room = dict(h=4)
    SITE.room("hall", "store", 37, 31, 42, 41, floor=P["woodfloor"], wall=PLY, ceil=P["wood_ceiling"], lights=4,
              dress=0.5, **room)
    SITE.room("issue", "storage", 34, 33, 35, 41, floor=P["woodfloor"], wall=PLY, ceil=P["wood_ceiling"], lights=3,
              dress=0, **room)
    SITE.room("radio", "office", 34, 43, 42, 46, floor=P["carpet3"], wall=P["wallpaper2"], ceil=P["drop_ceiling"],
              lights=4, dress=0.7, crown=WHITE, **room)
    SITE.room("lab", "lab", 22, 32, 32, 45, floor=P["tile1"], wall=WHITE, ceil=P["drop_ceiling"], lights=3,
              dress=0.3, **room)
    # the issue counter between the hall and the store: an oak front, a steel top, the supply hatch
    for z in range(34, 41):
        for y in (G, G + 1, G + 2):
            put_air(36, y, z)
        b.mark_inside(36, G, z, 36, G + 2, z)
        b.put(36, G, z, W + "counterBottomFiller", 1, paint(P["oak"], top=P["steel_floor"]))
    SITE.desk = DESK
    keep_box(34, 34, 35, 40)
    keep_box(37, 34, 38, 40)
    # doors: the front double door off the square, the radio room's, the store's into the lab, the lab's own
    for z in (36, 37):
        SITE.door(x1, G, z, "commercialDoorV1Grey")
    SITE.door(40, G, 42, "commercialDoorV1Grey")
    SITE.door(33, G, 39, "commercialDoorV1Grey")
    SITE.door(27, G, lz0, "commercialDoorV1Grey")
    SITE.door(lx0, G, 42, "commercialDoorV1Grey")
    SITE.keep |= {(x1 + 1, G, 36), (x1 + 1, G, 37), (42, G, 36), (42, G, 37), (40, G, 41), (40, G, 43), (34, G, 39),
                  (32, G, 39), (27, G, lz0 - 1), (27, G, lz0 + 1), (lx0 - 1, G, 42), (lx0 + 1, G, 42)}
    win = dict(kind="glass", rng_broken=0.08)
    SITE.windows("hall", "south", [1, 4], **win)
    SITE.windows("hall", "east", [1, 3, 8], **win)
    SITE.windows("radio", "north", [2, 5, 7], **win)
    SITE.windows("radio", "east", [1], **win)
    SITE.windows("lab", "north", [2, 5, 8], kind="steel", rng_broken=0.05)
    SITE.windows("lab", "west", [1, 6, 11], kind="steel", rng_broken=0.05)
    SITE.windows("lab", "south", [2, 8], kind="steel", rng_broken=0.05)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, CROOF + 1, ridge="z", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(TIN), ends="woodShapes", ends_tex=paint(PLY), inset=1, inside_tex=paint(P["wood_ceiling"]))
    SITE.after_mouldings.append(command_post_detail)


def command_post_inside():
    for z in (31, 32):
        SITE.face(42, G, z, "chairFoldingMetalUnfoldedWhite", "west")
    for x in (38, 39, 40):
        SITE.face(x, G, 31, "chairFoldingMetalUnfoldedWhite", "north")
    SITE.back(42, G, 40, "cntWaterCoolerFull", "east")
    hang_safe(39, G + 1, 41, "signBulletinBoard01", "north")
    # the store: shelves of supplies along its back wall (the lab's wall), the quartermaster in front of the counter
    for z in (34, 35, 40, 41):
        SITE.back(34, G, z, "cntStoreShelfSingleBottomEmpty", "west")
        SITE.back(34, G + 1, z, "cntStoreShelfSingleTopEmpty", "west")
    SITE.lay(34, G, 33, "palletCartonMilitaryTileCovered")
    SITE.lay(35, G, 33, "palletBagBlankBaseFullGreen")
    SITE.lay(35, G, 41, "cntBarrelPlasticSingle00")
    # the radio room: the radio desks on the north wall, the map table, server rack, the duty officer's desk
    f.desk(b, rng, 36, G, 45, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(36, G + 1, 45, "radioHam", "south")
    SITE.face(35, G + 1, 45, "microphoneDesk", "south")
    f.desk(b, rng, 40, G, 46, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(40, G + 1, 46, "radioHam", "south")
    SITE.face(41, G + 1, 46, "decoLaptop", "south")
    SITE.back(42, G, 46, "decoServerRackArmyGreen", "east")
    SITE.back(34, G, 46, "cntFileCabinetTallClosedGrey", "west")
    SITE.back(34, G, 43, "cntFileCabinetTallClosedGrey", "west")
    try_put(38, G, 44, "officeTable", 0)
    SITE.keep |= {(40, G, 43), (41, G, 43), (42, G, 43), (40, G, 44)}
    hang_safe(42, G + 1, 44, "signBulletinBoard01", "east")


def bench(x, z, back):
    """A lab bench: a white cabinet front with a black worktop (a shape, so it holds nothing)."""
    turn = {"north": 0, "east": 1, "south": 2, "west": 3}[f.OPPOSITE[back]]
    b.put(x, G, z, W + "counterBottomFiller", turn, paint(WHITE, top=P["granite_black"]))


def lab_inside():
    """The research lab: benches round the walls with the chemistry station, sample fridges and the fume hood, an
    island bench down the middle, the computer desk, the isolation cot and the sharps bins."""
    lx0, lz0, lx1, lz1 = LAB
    ix0, iz0, ix1, iz1 = lx0 + 1, lz0 + 1, lx1 - 1, lz1 - 1      # x 22-32, z 32-45
    # the north wall: a bench run with the fume hood and the sink
    for x in (22, 23, 24, 26, 29):
        bench(x, iz1, "north")
    SITE.back(27, G, iz1, "cntMiniBeverageCoolerUnderCounter", "north")
    bench(28, iz1, "north")
    SITE.back(25, G, iz1, "cntCounterHollowCabinet", "north")
    SITE.back(25, G + 1, iz1, "counterMountedSinkCommercial", "north")
    SITE.back(23, G + 2, iz1, "hoodRangeGreyOffset", "north")
    SITE.face(26, G + 1, iz1, "decoComputerMonitor", "south")
    SITE.face(29, G + 1, iz1, "decoLaptop", "south")
    # the west wall: the chemistry station (a working one), the fridges
    assert SITE.back(ix0, G, 35, "chemistryStation", "west"), "chemistry station"
    SITE.must_reach["chemistry station"] = (ix0 + 2, G, 35)
    for z in (40, 41):
        SITE.back(ix0, G, z, "cntFridgeStainlessSteel", "west", allow_pair=True)
    # the island bench down the middle: counters back to back, instruments on top
    for x in range(25, 30):
        for z, side in ((38, "south"), (39, "north")):
            bench(x, z, side)
    for x, z, n, toward in ((26, 38, "decoComputerMonitor", "south"), (28, 39, "decoLaptop", "north"),
                            (25, 39, "cntPillCaseClosed", "north")):
        SITE.face(x, G + 1, z, n, toward)
    # the south wall: the records desk, the isolation cot behind a screen
    f.desk(b, rng, 24, G, iz0, "north", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(24, G + 1, iz0, "decoComputerMonitor", "north")
    bed_head_at(30, iz0, "gurneyBed", "south")
    try_put(29, G, iz0 + 1, "screenCurtainDividerWhite", 0)
    SITE.lay(ix1, G, iz0 + 3, "cntBarrelPlasticSingle00")
    SITE.lay(ix1, G, 44, "cntBarrelPlasticSingle00")
    b.put(31, G, 42, "standIV", 0)
    hang_safe(ix1 + 1 - 1, G + 1, 41, "signMiscDangerHazard", "east")
    keep_box(26, 34, 31, 36)
    keep_box(26, 41, 31, 43)
    keep_box(32, 37, 32, 41)
    keep_box(23, 33, 24, 44)


def command_post_detail():
    from story import chair_rail
    x0, z0, x1, z1 = CP
    d.course(b, x0, x1, z0, z1, G, strip=OD)
    d.trim_windows(b, x0, x1, z0, z1, G, CROOF - 1, material="woodShapes", tex=paint(OD))
    lx0, lz0, lx1, lz1 = LAB
    d.course(b, lx0, lx1, lz0, lz1, G, strip=P["grey"])
    d.course(b, lx0, lx1, lz0, lz1, CROOF, strip=P["grey"])
    d.trim_windows(b, lx0, lx1, lz0, lz1, G, CROOF - 1, material="steelShapes", tex=paint(P["grey"]))
    chair_rail(SITE, "radio")
    # the lab's flat roof: a parapet, the air units, the vent stack
    d.parapet(b, lx0, lx1 - 1, lz0, lz1, CROOF + 1, tex=paint(WHITE))
    for x in range(lx0 + 1, lx1 - 1):
        for z in range(lz0 + 1, lz1):
            if b.is_air(x, CROOF + 1, z):
                d.put_toward(b, x, CROOF + 1, z, "concreteShapes:plate", "bottom", tex=paint(P["tarpaper"]))
    for x, z in ((24, 35), (24, 42)):
        put_air(x, CROOF + 1, z)
        b.put(x, CROOF + 1, z, "airConditioner", 0)
    for y in range(CROOF + 1, CROOF + 4):
        put_air(30, y, 44)
        b.put(30, y, 44, ST + "pipeStraight", 8, paint(P["grey"]))
    b.put(30, CROOF + 4, 44, ST + "pipeCap", 0, paint(P["grey"]))
    # signs: the command post's name over its door, the lab's
    letters("supply", x1 + 1, CROOF, 34, "east", BLACK)
    letters("+ lab", 25, CROOF, lz0 - 1, "south", BLACK)
    letters("wash", WASH[2] + 1, G + 3, 50, "east", BLACK)
    letters("motor pool", 82, G + 3, POOL[1] + 1, "north", BLACK)


# ---- the field hospital ---------------------------------------------------------------------------------------------
TRIAGE = (20, 56, 3)       # x 20-28, z 56-66
WARD = (31, 56, 5)         # x 31-39, z 56-72


def hospital():
    tri = tent("triage", *TRIAGE, "White", logos={("west", 1), ("east", 1)})
    ward = tent("ward", *WARD, "White", logos={("west", 2), ("east", 2)}, windows={("west", 0), ("west", 4),
                                                                                    ("east", 0), ("east", 4)})
    # triage: gurneys along both walls, the IV stands between them, the treatment trolleys
    ix0, iz0, ix1, iz1 = tri                             # x 21-27, z 57-65
    for z in (iz0, iz0 + 3, iz0 + 6):
        bed_head_at(ix0, z, "gurneyBed", "west")
        try_put(ix0, G, z + 1, "standIV", 0)
    for z in (iz0 + 1, iz0 + 4, iz0 + 7):
        bed_head_at(ix1, z, "gurneyBed", "east")
        try_put(ix1, G, z + 1 if z + 1 <= iz1 else z - 1, "standIV", 0)
    SITE.lay(ix0 + 2, G, iz1, "wheelchairWhite")
    b.put(ix1 - 2, G, iz0, "rustyIronTable", 0)                           # the dressing trolley
    SITE.face(ix1 - 2, G + 1, iz0, "cntPillCaseClosed", "north")
    # the ward: hospital beds down both sides with screens between, the nurses' desk at the north end
    ix0, iz0, ix1, iz1 = ward                            # x 32-38, z 57-71
    for k, z in enumerate(range(iz0, iz1 - 2, 3)):
        bed_head_at(ix0, z, "hospitalBed", "west")
        bed_head_at(ix1, z, "hospitalBed", "east")
        try_put(ix0, G, z + 1, "standIV", 0)
        try_put(ix1, G, z + 1, "standIV", 0)
    f.desk(b, rng, 36, G, iz1, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(36, G + 1, iz1, "decoLaptop", "south")
    SITE.lay(ix1, G, iz1, "cntBarrelPlasticSingle00")
    SITE.lay(ix0, G, iz1, "wheelchairWhite")
    keep_box(ix0 + 2, iz0, ix1 - 2, iz1 - 1)


# ---- barracks, mess and the washroom ------------------------------------------------------------------------------
BARRACKS = [("bunks_a", 8, 16, 4), ("bunks_b", 8, 33, 3)]      # x 8-16: z 16-29 and z 33-43
MESS = ("mess", 8, 60, 3)                                        # x 8-16, z 60-70


def barracks():
    for name, x0, z0, n in BARRACKS:
        ix0, iz0, ix1, iz1 = tent(name, x0, z0, n, "ArmyGreen", windows={("west", 1), ("east", n - 2)})
        for z in range(iz0, iz1, 2):
            if z + 1 > iz1:
                break
            bed_head_at(ix0, z, "bunkBedMade" if (z // 2) % 3 else "bunkBedMessy", "west")
            bed_head_at(ix1, z, "bunkBedMessy" if (z // 2) % 3 else "bunkBedMade", "east")
        keep_box(ix0 + 2, iz0, ix1 - 2, iz1)
    ix0, iz0, ix1, iz1 = tent(*MESS, "Brown", windows={("west", 0), ("east", 2)})
    for z in (iz0 + 1, iz0 + 5):
        b.put(ix0 + 1, G, z, "diningTable01", 0)
        b.put(ix1 - 2, G, z, "diningTable01", 0)
        for cx in (ix0 + 1, ix0 + 2, ix1 - 2, ix1 - 1):
            for cz, toward in ((z - 1, "north"), (z + 1, "south")):
                SITE.face(cx, G, cz, "chairFoldingMetalUnfoldedWhite", toward)
    SITE.back(ix0, G, iz1, "cntCabinetBottom", "west")
    SITE.back(ix1, G, iz0, "cntWaterCoolerFull", "east")
    keep_box(ix0 + 3, iz0, ix1 - 3, iz1)


WASH = (8, 46, 17, 53)     # the washroom hut


def washroom():
    x0, z0, x1, z1 = WASH
    SITE.shell(x0, z0, x1, z1, G - 1, G + 4, {"all": PLY, "top": P["tarpaper"]}, mat=WOOD)
    SITE.room("washroom", "bath", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=4, floor=P["tile1"], wall=P["tile5"],
              ceil=P["drywall_ceiling"], lights=4, dress=0)
    SITE.door(x1, G, 49, "commercialDoorV1Grey")
    SITE.keep |= {(x1 + 1, G, 49), (x1 - 1, G, 49)}
    SITE.windows("washroom", "north", [2, 6], rows=(2,), kind="glass", rng_broken=0.05)
    SITE.windows("washroom", "south", [2, 6], rows=(2,), kind="glass", rng_broken=0.05)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 5, ridge="x", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(TIN), ends="woodShapes", ends_tex=paint(PLY), inset=1, inside_tex=paint(P["wood_ceiling"]))
    SITE.after_mouldings.append(washroom_detail)


def washroom_inside():
    x0, z0, x1, z1 = WASH
    try:
        f.stall_row(b, x0 + 2, G, z1 - 1, back="north", count=3)
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("stalls", (x0, z1), str(e)[:150]))
    for x in (x0 + 2, x0 + 3, x0 + 4):
        SITE.back(x, G, z0 + 1, "pedestalSink", "south", allow_pair=True)
    SITE.back(x0 + 3, G + 1, z0 + 1, "cntMedicineCabinetClosed", "south")
    for z in (z0 + 1, z0 + 2):
        SITE.back(x1 - 1, G + 2, z, "showerHead", "east")


def washroom_detail():
    x0, z0, x1, z1 = WASH
    d.course(b, x0, x1, z0, z1, G, strip=OD)
    d.trim_windows(b, x0, x1, z0, z1, G, G + 3, material="woodShapes", tex=paint(OD))
    # the porta-potties along the hut's east side
    for z in (51, 52, 53):
        try_put(x1 + 1, G, z, "portaPottyWhite", prop_rot("east"))


# ---- the motor pool, the supply yard, the generators and the helipad ----------------------------------------------------
POOL = (66, 15, 86, 27)    # the canopy


def motor_pool():
    x0, z0, x1, z1 = POOL
    b.fill(x0, G - 1, z0, x1, G - 1, z1, "terrConcrete")
    posts = [(x, z1) for x in range(x0, x1 + 1, 5)] + [(x0, (z0 + z1) // 2)]
    for x, z in posts:
        for y in range(G, G + 5):
            b.put(x, y, z, ST + "pillar50", 0, paint(OD))
    # the back wall and the east end: sheet on a sill, the canopy resting on them
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if z == z0 or (x == x1 and z <= z0 + 6):
                for y in range(G, G + 5):
                    b.put(x, y, z, M + "cube", 0, paint(TAN))
    SITE.shells.append(((x0, G, z0, x1, G + 4, z0), TAN, M + "cube"))
    for x in range(x0, x1 + 1):                         # the canopy: sheet on purlins on the posts' heads
        for z in range(z0, z1 + 1):
            d.put_toward(b, x, G + 5, z, M + "plate", "bottom", tex=paint(TIN))
    for x in range(x0, x1 + 1, 5):
        for z in range(z0 + 1, z1):
            if b.is_air(x, G + 4, z):
                b.put(x, G + 4, z, M + "iBeamCentered", 8, paint(OD))
    # the workshop along the back: working stations the garrison's side can use
    for name, xs in (("workbench", (69, 70)), ("forge", (73, 74))):
        assert any(SITE.back(x, G, z0 + 1, name, "south") for x in xs), name
    SITE.must_reach["workbench"] = (69, G, z0 + 3)
    SITE.must_reach["forge"] = (73, G, z0 + 3)
    SITE.face(78, G, z0 + 1, "cementMixer", "north")
    SITE.must_reach["cement mixer"] = (78, G, z0 + 3)
    SITE.back(81, G, z0 + 1, "cntRollingToolBoxRandomLootHelperRed", "south")
    SITE.back(82, G, z0 + 1, "tableSaw", "south")
    for x, n in ((84, "decoCarTireStack"), (85, "cntBarrelOilSingle00")):
        SITE.lay(x, G, z0 + 1, n)
    # the vehicles: the ambulance and an army truck nosed in
    put_vehicle(70, G, 24, "cntAmbulanceTruck01", "north")
    put_vehicle(80, G, 24, "cntArmyTruckClosed", "north")
    b.put(75, G + 4, 21, "lightIndustrialHangingWhite", 0)
    b.light_on(75, G + 4, 21)
    keep_box(x0 + 1, z0 + 2, x1 - 1, z0 + 3)
    # the fuel point beside it: a fuel bladder in a sandbag berm, jerry cans
    water_bladder(66, 30, 71, 33, 148)
    for x in range(65, 73):
        for z in (29, 34):
            if b.is_air(x, G, z):
                b.put(x, G, z, "sandbagStraight01", prop_rot("north" if z == 34 else "south"))
    for x, z in ((73, 31), (73, 32)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")


def supply_yard():
    """Pallets of relief supplies under tarps, water, the generators and the solar bank."""
    stacks = [(64, 40), (67, 40), (70, 40), (64, 44), (67, 44), (73, 44), (64, 48), (70, 48), (73, 48)]
    pieces = ["palletCartonMilitaryBase", "palletTarpBaseGreen", "palletBagBlankBaseFullGreen", "palletCartonMilitaryTileCovered",
              "palletTarpBaseArmyGreen", "palletBrownBoxesTop"]
    r = random.Random(SITE.base + "supply")
    for x, z in stacks:
        for dx in (0, 1):
            for dz in (0, 1):
                SITE.lay(x + dx, G, z + dz, r.choice(pieces))
    for x in (77, 78):
        for z in (40, 41, 44, 45):
            SITE.lay(x, G, z, "cntBarrelPlasticQuadA" if (x + z) % 2 else "cntBarrelPlasticQuadB")
    SITE.lay(81, G, 47, "forkliftYellow")
    # the generator bank under its own small canopy, the solar panels beside it
    for x, z in ((80, 52), (86, 52), (80, 56), (86, 56)):
        for y in range(G, G + 3):
            b.put(x, y, z, ST + "pillar50", 0, paint(OD))
    for x in range(80, 87):
        for z in range(52, 57):
            d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(TIN))
    for x in (81, 83, 85):
        SITE.lay(x, G, 54, "generatorbank", 0)
    SITE.lay(82, G, 56, "cntBarrelGasSingle00")
    for z in (60, 62, 64):
        try_put(84, G, z, "solarbank", prop_rot("south"))


def helipad():
    """The landing pad: a concrete square with a yellow border and the H painted on, red lights at the corners."""
    x0, z0, s = 68, 66, 17
    cx, cz = x0 + s // 2, z0 + s // 2
    for x in range(x0, x0 + s):
        for z in range(z0, z0 + s):
            dx, dz = x - cx, z - cz
            h = (abs(dx) in (2, 3) and abs(dz) <= 4) or (abs(dx) <= 2 and dz == 0)
            edge = x in (x0, x0 + s - 1) or z in (z0, z0 + s - 1)
            top = WHITE if h else YELLOW if edge else CONC
            b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC, top=top))
    for x, z in ((x0, z0), (x0 + s - 1, z0), (x0, z0 + s - 1), (x0 + s - 1, z0 + s - 1)):
        b.put(x, G, z, "lightIndustrialRed", 0)
        b.light_on(x, G, z)
    keep_box(x0, z0, x0 + s - 1, z0 + s - 1)
    # a stretcher trolley and the fire extinguisher cart waiting by the pad
    SITE.lay(x0 - 2, G, z0 + 2, "gurneyBed")
    SITE.lay(x0 - 2, G, z0 + 6, "cntBarrelPlasticSingle00")


def light_tower(x, z, facing):
    """A portable light tower: a trailer box, a mast, a bar of lamps on top."""
    b.put(x, G, z, ST + "cubeTrimChevron", 0, paint(YELLOW))
    for y in range(G + 1, G + 7):
        b.put(x, y, z, ST + "pillar25", 0, paint(P["grey"]))
    b.put(x, G + 7, z, ST + "pillar25x25x25Tee", 0, paint(P["grey"]))
    dx, dz = (1, 0) if facing in ("north", "south") else (0, 1)
    for k in (-1, 1):
        b.put(x + dx * k, G + 7, z + dz * k, ST + "pillar50", 0, paint(P["grey"]))
        b.put(x + dx * k, G + 8, z + dz * k, "spotlightDownStraight_POI", prop_rot(facing))
        b.light_on(x + dx * k, G + 8, z + dz * k)
        side = [s_ for s_, v in f.STEP.items() if v == (dx * k, dz * k)][0]
        pt(x + dx * k, G, z + dz * k, ST + "poleSideCentered", f.OPPOSITE[side], tex=paint(YELLOW))


def yard():
    # the square in front of the command post: the queue lanes to its door, the distribution tables under a fly
    for z in (34, 39):
        for x in (46, 49):
            SITE.lay(x, G, z, "barrierPlasticWhite", 0)
    for x, z in ((53, 42), (53, 46)):
        try_put(x, G, z, "officeTable", 0)
    for x, z in ((54, 44), (55, 44)):
        SITE.lay(x, G, z, "palletCartonMilitaryTileCovered")
    for x, z in ((50, 42), (50, 46), (56, 42), (56, 46)):
        for y in range(G, G + 3):
            b.put(x, y, z, ST + "pillar25", 0, paint(OD))
    for x in range(49, 58):
        for z in range(41, 48):
            d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(WHITE_M))
    # lights round the yard
    light_tower(47, 52, "north")
    light_tower(20, 50, "west")
    light_tower(42, 76, "east")
    light_tower(52, 27, "south")
    for x, z in ((30, 27), (58, 55), (26, 75)):
        b.stamp("part_streetlight", x, G, z, replace=True)
    # the dew collectors and water by the mess, a picnic table and grill
    b.put(20, G, 82, "cntDewCollector", 0)
    b.put(24, G, 82, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (22, G, 79)
    SITE.lay(21, G, 75, "decoPicnicTable", 0)
    SITE.face(18, G, 76, "cntCharcoalGrillClosed", "east")
    # parked: a pickup and the supply truck
    put_vehicle(55, G, 58, "cntBoxTruckWhite", "north")
    put_vehicle(47, G, 60, "cntPickupTruck01White", "north")
    SITE.lot_junk(30)


def paths():
    """The camp's roads and walks: the drive from the gate to the square and on north, the cross road between the
    command post and the hospital, concrete walks to the tents."""
    b.fill(44, G - 1, 30, 51, G - 1, 72, "terrAsphalt")
    b.fill(18, G - 1, 53, 88, G - 1, 55, "terrAsphalt")
    for x0, z0, x1, z1 in ((26, 47, 27, 52), (17, 44, 20, 46), (17, 30, 20, 31), (19, 14, 20, 52), (35, 26, 36, 29),
                           (58, 56, 66, 57), (55, 70, 56, 72)):
        b.fill(x0, G - 1, z0, x1, G - 1, z1, "terrConcrete")


INTAKE = (23, 15, 2)       # x 23-31, z 15-22: where people are registered and screened after the showers
ISOLATION = [("iso_a", 46, 75, 3), ("iso_b", 57, 75, 3)]        # x 46-54 / 57-65, z 75-85
ISO_FENCE = (44, 67, 73, 87)


def intake():
    ix0, iz0, ix1, iz1 = tent("intake", *INTAKE, "White", windows={("west", 0), ("east", 1)})
    # two registration tables with a clerk's chair behind and a seat in front, a thermometer gun and forms
    for z in (iz0 + 1, iz0 + 4):
        b.put(ix0 + 1, G, z, "diningTable01", 0)
        SITE.face(ix0 + 1, G, z + 1, "chairFoldingMetalUnfoldedWhite", "south")
        SITE.face(ix0 + 1, G, z - 1, "chairFoldingMetalUnfoldedWhite", "north")
        SITE.face(ix0 + 1, G + 1, z, "decoLaptop", "south")
    SITE.lay(ix1, G, iz0, "cntBarrelPlasticSingle00")
    b.put(ix1, G, iz1, "standIV", 0)
    SITE.lay(ix1 - 1, G, iz1, "wheelchairWhite")
    keep_box(ix0 + 3, iz0, ix0 + 5, iz1)


def isolation():
    """The isolation ward for the sick: two yellow tents in their own chain-link yard north of the lab, beds behind
    screens, the way in past a hazard board."""
    import exterior
    x0, x1, z0, z1 = ISO_FENCE
    gap = [(55, z0), (56, z0)]
    exterior.fence(b, [(x0, z0), (x1, z0), (x1, z1), (x0, z1), (x0, z0)], G, openings=gap)
    for name, tx, tz, n in ISOLATION:
        ix0, iz0, ix1, iz1 = tent(name, tx, tz, n, "Yellow", windows={("west", 1), ("east", 1)}, doors=("south",))
        for z in (iz0, iz0 + 4):
            bed_head_at(ix0, z, "hospitalBed", "west")
            bed_head_at(ix1, z + 1, "hospitalBed", "east")
            try_put(ix0, G, z + 1, "standIV", 0)
            try_put(ix1, G, z + 2, "standIV", 0)
        try_put(ix0 + 1, G, iz0 + 2, "screenCurtainDividerWhite", 1)
        SITE.lay(ix1, G, iz1, "cntBarrelPlasticSingle00")
        keep_box(ix0 + 2, iz0, ix1 - 2, iz1)
    SITE.lay(57, G, z0 - 3, "barrierPlasticWhite", 1)
    sign_board("isolation", 45, z0 - 2, G + 2, "south", bg=YELLOW, ink=BLACK)
    keep_box(55, z0 - 3, 56, z0 + 2)


def field_kitchen():
    """By the mess tent: the kitchen trailer and the water point."""
    out = b.stamp("part_kiosk_foodtrailer_01", 7, G, 74, turns=0, replace=False)
    if not out.get("placed"):
        FAILED.append(("kitchen trailer", out.get("warning", ""), ""))
    for x in range(7, 18):                                 # its larder goes to the mess: nothing to loot in a trailer
        for z in range(74, 81):
            for y in range(G, G + 4):
                if b.name(x, y, z).startswith(("cntFoodPile", "cntMedicLootPile")):
                    b.put(x, y, z, "air")
    for x, z in ((19, 72), (20, 72)):
        SITE.lay(x, G, z, "cntBarrelPlasticQuadA")


# ---- detail: small parts, wear, the dressing of the tents (after the mouldings) ----------------------------------------
def pt(x, y, z, shape, *sides, tex=0, air=True):
    """A shape by where its bulk goes (details.put_toward), only into an empty cell unless air=False."""
    if not b.inb(x, y, z) or (air and not b.is_air(x, y, z)):
        return False
    try:
        if sides:
            d.put_toward(b, x, y, z, shape, *sides, tex=tex)
        else:
            b.put(x, y, z, shape, 0, tex)
        return True
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("shape", (x, y, z, shape), str(e)[:80]))
        return False


def pf(x, y, z, shape, side, tex=0, air=True):
    """A shape by the side its face or low side turns to (details.put_facing)."""
    if not b.inb(x, y, z) or (air and not b.is_air(x, y, z)):
        return False
    try:
        d.put_facing(b, x, y, z, shape, side, tex=tex)
        return True
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("shape", (x, y, z, shape), str(e)[:80]))
        return False


def wreck(x, z, name, tex=0, y=G):
    if b.is_air(x, y, z) and (x, y, z) not in SITE.keep and f.clear_of_steps(b, x, y, z):
        try:
            f.put_wreck(b, x, y, z, name, tex=tex)
        except (AssertionError, ValueError, shapes.UnknownShape) as e:
            FAILED.append(("wreck", (x, z, name), str(e)[:60]))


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


def door_trim(x, y, z, face, tex=0, material=W, top=False):
    """Trim boards up both jambs of the door at (x, y, z) on the `face` side of its wall, a head board over it."""
    dx, dz = f.STEP[face]
    along = ("east", "west") if face in ("north", "south") else ("north", "south")
    for side in along:
        sx, sz = f.STEP[side]
        jx, jz = x + dx - sx, z + dz - sz
        for yy in (y, y + 1):
            pt(jx, yy, jz, material + "doorTrim1m", f.OPPOSITE[face], side, tex=tex)
    if top:
        pt(x + dx, y + 2, z + dz, material + "doorTrimTop", f.OPPOSITE[face], tex=tex)


def dress_tents():
    """The tents' floors: a little litter and the odd loose bag, cobwebs up in the frame's corners, and in the
    medical ones the sharps and waste bins with their signs."""
    for name, (x0, z0, x1, z1) in TENTS.items():
        r = random.Random(SITE.base + "tent" + name)
        keep = {(x, z) for x, y, z in SITE.keep if y == G}
        f.dress_room(b, r, x0, x1, z0, z1, G, floor_rate=0.05, wall_every=0, loot_rate=0.02, keep_clear=keep)
        for x, z in ((x0, z0), (x1, z1), (x0, z1), (x1, z0)):
            if b.is_air(x, G + 1, z):
                b.put(x, G + 1, z, "cobweb", r.randrange(4))
    for name in ("triage", "ward", "iso_a", "iso_b", "decon", "intake"):
        x0, z0, x1, z1 = TENTS[name]
        for x, z in ((x1, z1 - 1), (x0, z1 - 1), (x1, z0 + 1)):
            if b.is_air(x, G, z) and b.is_air(x, G + 1, z) and (x, G, z) not in SITE.keep:
                b.put(x, G, z, "signNoHazardousWaste", prop_rot("north" if z > z0 + 1 else "south"))
                break


def detail():
    r = random.Random(SITE.base + "detail")
    # towers: knee braces from the yard posts up under the deck, a joist under its edge, a whip antenna on the gate
    # towers' roofs
    for name, (x0, z0, x1, z1) in TOWERS.items():
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if (x, z) in SITE.ring or not b.is_air(x, DECK - 1, z):
                    continue
                post = [s for s, (dx, dz) in f.STEP.items() if b.name(x + dx, DECK - 1, z + dz) == ST + "pillar50"]
                if post:
                    try_put(x, DECK - 1, z, ST + "poleSupport", rot_thin(ST + "poleSupport", "z" if post[0] in ("east", "west") else "x"),
                            paint(OD))
                elif x in (x0, x1) or z in (z0, z1):
                    pt(x, DECK - 1, z, W + "floorJoist", "top", tex=paint(PLY))
    for name in ("gw", "ge"):
        x0, z0, x1, z1 = TOWERS[name]
        put_air(x0, LOOK + 3, z0)
        b.put(x0, LOOK + 3, z0, ST + "pillar50", 0, paint(OD))
        for y in range(LOOK + 4, LOOK + 7):
            b.put(x0, y, z0, ST + ("pillar0.05Centered" if y < LOOK + 6 else "pillar0.025Centered"), 0, paint(METAL))
    # the checkpoint: chevrons on the boom's base, a speed bump and road markings on the drive, the booth's awning
    bx = GATE[0] - 1
    put_air(bx, G, 7)
    b.put(bx, G, 7, ST + "cubeTrimChevron", shapes.rot_facing(ST + "cubeTrimChevron", "south"), paint(YELLOW))
    put_air(GATE[1] + 1, G + 1, 7)
    b.put(GATE[1] + 1, G + 1, 7, ST + "halfLengthPillar50", 0, paint(YELLOW))
    for x in range(GATE[0], GATE[1] + 1):
        pt(x, G, 14, "concreteShapes:cube0.25m", "bottom", tex=paint(YELLOW))
    for z in range(17, 30, 3):
        pt(47, G, z, "concreteShapes:roadPaintDashCNTR", "bottom", tex=paint(WHITE))
    try:
        b.put(49, G, 25, "concreteShapes:roadPaintArrowStraight", shapes.rot_facing("roadPaintArrowStraight", "north"),
              paint(WHITE))
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("arrow", "", str(e)[:60]))
    for x in range(53, 57):
        pt(x, G + 2, 5, M + "awningTip", "north", tex=paint(OD))
    pt(57, G + 1, 7, W + "bracket", "west", tex=paint(OD))
    # the command post: eave brackets, gable vents, downpipes at the corners, concrete bollards at its door
    x0, z0, x1, z1 = CP
    for z in range(z0 + 2, z1 - 1, 4):
        if b.is_air(x0 - 1, CROOF, z):
            try_put(x0 - 1, CROOF, z, W + "bracketDouble", shapes.rot_facing("bracketDouble", "west"), paint(OD))
    for z, face in ((z0, "south"), (z1, "north")):
        mx = (x0 + x1) // 2
        for y in range(CROOF + 1, CROOF + 4):
            if b.name(mx, y, z).startswith("woodShapes:cube"):
                b.put(mx, y, z, M + "cubeHeatVent", 0, paint(OD))
                break
    for x, z in ((x1 + 1, z0 - 1), (x1 + 1, z1 + 1)):
        for y in range(G, CROOF):
            if b.is_air(x, y, z):
                b.put(x, y, z, ST + "pipeThin", 8, paint(OD))
        if b.is_air(x, CROOF, z):
            b.put(x, CROOF, z, ST + "pipeThinCornerDown", rot_box(ST + "pipeThinCornerDown", (0, 0, 0.34), (0.66, None, 0.66)),
                  paint(OD))
    for z in (34, 39):
        pt(x1 + 2, G, z, "concreteShapes:halfPillar1m", "bottom", tex=paint(YELLOW))
    # the lab shelter: steel skids along its foot, heat vents, the lab's door hood
    lx0, lz0, lx1, lz1 = LAB
    for x in range(lx0, lx1):
        if (x, G, lz0 - 1) not in SITE.keep:
            pt(x, G, lz0 - 1, ST + "iBeamSmall", "north", "bottom", tex=paint(P["dark_grey"]))
    for z in (34, 44):
        n = b.name(lx0, G + 2, z)
        if n == M + "cube":
            b.put(lx0, G + 2, z, M + "cubeHeatVent", 1, paint(WHITE_M))
    for x in (26, 27, 28):
        pt(x, G + 2, lz0 - 1, M + "awningTip", "north", tex=paint(WHITE_M))
    # the wash pad's drain down its middle
    for z in range(16, 23):
        put_air(56, G - 1, z)
        b.put(56, G - 1, z, "concreteShapes:" + ("cubeDrainEndCap" if z in (16, 22) else "cubeDrainStraight"),
              0 if z != 22 else 2, paint(CONC))
    # the decon tent: a floor drain under the showers
    dx0, dz0, n = DECON
    for z in (dz0 + 4, dz0 + 6):
        put_air(dx0 + 4, G - 1, z)
        b.put(dx0 + 4, G - 1, z, "woodShapes:cubeDrainCentered", 0, paint(P["steel_floor"]))
    # the motor pool: knee braces at the posts, wheel chocks, sheets off the back wall lying where they fell
    px0, pz0, px1, pz1 = POOL
    for x in range(px0, px1 + 1, 5):
        cx = x - 1 if x > px0 else x + 1
        if b.is_air(cx, G + 4, pz1):
            b.put(cx, G + 4, pz1, ST + "poleSupport2", rot_thin(ST + "poleSupport2", "z"), paint(OD))
    for x, z in ((69, 22), (71, 22), (79, 22), (81, 22)):
        pt(x, G, z, ST + "wedgeNarrowLow", "bottom", tex=paint(YELLOW))
    for x, z, s in ((84, 13, "plateDestroyed02"), (77, 13, "plateDestroyed03"), (69, 13, "plateDestroyed")):
        pt(x, G, z, M + s, "bottom", tex=paint(TAN))
    # the salvage pile behind the pool: bent beams, a buckled catwalk, broken pallets
    for x, z, s, sides in ((60, 26, ST + "iBeamBent", ("bottom",)), (61, 26, ST + "trussingBent", ()),
                           (61, 27, ST + "catwalkV2Bent", ("bottom",)), (60, 27, ST + "iBeamHalfBroken", ("bottom",)),
                           (62, 26, W + "woodDebris01", ("bottom",)), (62, 27, W + "woodDebris02", ("bottom",)),
                           (60, 28, W + "woodDebris03", ("bottom",))):
        pt(x, G, z, s, *sides, tex=paint(RUST if s.startswith(ST) else 0))
    for x, z, s in ((59, 31, "woodDestroyed07"), (61, 32, "woodDestroyed08"), (59, 33, "woodDestroyed09"),
                    (62, 30, "woodHalfDestroyed07Left")):
        wreck(x, z, s)
    # the slab of a building that stood here before the camp, broken up in the north-west yard
    for x, z, s in ((22, 78, "concreteDestroyed05"), (23, 78, "concreteDestroyed06"), (24, 79, "concreteDestroyed07"),
                    (22, 79, "concreteDestroyed08"), (25, 80, "concreteDestroyed09"), (23, 80, "*concreteHalfDestroyed06"),
                    (26, 79, "*concreteHalfDestroyed07Left"), (24, 81, "*concreteHalfDestroyed08"),
                    (27, 80, "concreteDestroyedFiller01"), (21, 80, "concreteDestroyedFiller02"),
                    (25, 78, "concreteDestroyedFiller03"), (28, 79, "pillar50Destroyed")):
        wreck(x, z, s[1:] if s[0] == "*" else "concreteShapes:" + s, tex=paint(CONC))
    for x in range(21, 29):
        for z in range(77, 82):
            if b.name(x, G - 1, z).startswith("terr"):
                b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC))
    # the water tank by the supply yard: a round green tank on a pad, a ladder up its side
    water_tank(79, 31)
    # broken paving on the walks, kerbs at the square
    for x, z, s in ((18, 40, "plateSidewalkCrooked"), (19, 22, "plateSidewalkBroke01"), (17, 33, "plateSidewalkBroke02")):
        pt(x, G, z, "concreteShapes:" + s, "bottom", tex=paint(CONC))
    for x in range(52, 59):
        if b.is_air(x, G, 51) and (x, G, 51) not in SITE.keep:
            pt(x, G, 51, "concreteShapes:sidewalkCurb", "bottom", tex=paint(CONC))
    pt(59, G, 51, "concreteShapes:sidewalkCurbCorner", "bottom", tex=paint(CONC))
    # traffic cones round the helipad's corners, a fuel nozzle post by it
    for x, z in ((67, 65), (85, 65), (67, 83)):
        pt(x, G, z, "concreteShapes:cone", tex=paint(P["orange"]))
    for y in range(G, G + 2):
        b.put(66, y, 64, ST + "pillar25", 0, paint(YELLOW))
    pt(66, G + 2, 64, ST + "polePlateHalf", "bottom", tex=paint(YELLOW))
    # sheet, plate and trim variety on the B-huts' bases and the lab's corners
    for room, shape in (("hall", "cubeTrimHalfEdge"), ("radio", "cubeTrimHalfEdge2"), ("lab", "cubeTrimHalfSplit"),
                        ("washroom", "cubeTrimHalfSplit"), ("issue", "cubeTrimHalfEdge2")):
        try:
            wall_band(room, G + 2, shape)
            wall_band(room, G + 1, "cubeTrimHalfSplit" if shape != "cubeTrimHalfSplit" else "cubeTrimHalfEdge")
        except Exception as e:                   # noqa: BLE001
            FAILED.append(("band", room, str(e)[:80]))
    for x, z in ((LAB[0], LAB[1]), (LAB[0], LAB[3])):
        if b.name(x, CROOF, z).startswith(M):
            b.put(x, CROOF, z, M + "cubeTrimQuarterEdgeRound", shapes.rot_facing(M + "cubeTrimQuarterEdgeRound", "west"),
                  paint(WHITE_M))
    # door trim and the heads over the huts' doors
    door_trim(x1, G, 36, "east", tex=paint(OD), top=False)
    door_trim(WASH[2], G, 49, "east", tex=paint(OD), top=True)
    door_trim(27, G, lz0, "south", tex=paint(P["grey"]), material=ST, top=True)
    door_trim(lx0, G, 42, "west", tex=paint(P["grey"]), material=ST)
    # the hall: a rounded end on the counter, cracked floor tiles in the hall and the lab
    put_air(36, G, 41)
    for name, k in (("hall", 3), ("lab", 4)):
        room = SITE.rooms[name]
        cells = [(x, z) for x, z in room.cells if b.name(x, room.y - 1, z).endswith(":cube") and b.is_air(x, room.y, z)]
        for x, z in r.sample(cells, k):
            b.put(x, room.y - 1, z, b.name(x, room.y - 1, z).split(":")[0] + ":cubeTileBroken", 0,
                  int(b.textures[z, room.y - 1, x]))


def variety():
    """More of the small parts a camp collects (after the mouldings): road markings, kerbs, a burn pit, ducts and a
    mast on the lab's roof, a queue rail in the hall, loopholes in the cabs, the burst basket on the north wall."""
    r = random.Random(SITE.base + "variety")
    # hatching on the drive inside the gate where nobody parks, the stop line
    for x in range(GATE[0], GATE[1] + 1):
        pt(x, G, 13, "concreteShapes:roadPaintQuarterCentered", "bottom", tex=paint(WHITE))
    for x, z in ((52, 26), (53, 27), (52, 28)):
        pt(x, G, z, "concreteShapes:roadPaintDiagonal", "bottom", tex=paint(YELLOW))
    pt(53, G, 25, "concreteShapes:roadPaintWedge", "bottom", tex=paint(YELLOW))
    # kerbs round the square's west edge where it meets the gravel
    for z in range(42, 51):
        if b.name(43, G - 1, z).startswith("terr") and b.is_air(43, G, z):
            b.put(43, G - 1, z, "concreteShapes:cubeTrimQuarterEdge", 3, paint(CONC))       # the trim edge to the west
    for x, z, s in ((43, 51, "cubeQuarterRoundOutside"), (58, 51, "cubeTrimQuarterEdgeTwoSided")):
        if b.name(x, G - 1, z).startswith("terr"):
            try_put(x, G - 1, z, "concreteShapes:" + s, 0, paint(CONC))
    # the burn pit for the hospital's waste: a ring of half blocks, charred wood and ash, burn barrels by it
    px, pz = 30, 82
    for x in range(px - 1, px + 2):
        for z in range(pz - 1, pz + 2):
            if (x, z) == (px, pz):
                b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(P["dark_grey"]))
                continue
            side = "west" if x < px else "east" if x > px else "south" if z < pz else "north"
            pt(x, G, z, "concreteShapes:cubeHalf", "bottom", tex=paint(CONC)) if (x + z) % 2 else \
                pt(x, G, z, "concreteShapes:cubeQuarter", "bottom", side, tex=paint(CONC))
    for (x, z), s in zip(((px, pz), (px + 2, pz + 1), (px - 2, pz - 1), (px + 2, pz - 2)),
                         ("burntWoodBlock1", "burntWoodBlock3", "burntWoodRamp7", "burntWoodWedge7")):
        if b.is_air(x, G, z):
            try_put(x, G, z, s, r.randrange(4))
    for x, z in ((px + 3, pz), (px + 3, pz + 1)):
        SITE.lay(x, G, z, "cntBarrelGenericSingle00")
    # a radio mast and the air ducts on the lab's flat roof
    lx0, lz0, lx1, lz1 = LAB
    mx, mz = 23, 44
    put_air(mx, CROOF + 1, mz)
    for y in range(CROOF + 1, CROOF + 6):
        b.put(mx, y, mz, ST + "pillar0.05Double", 0, paint(P["grey"]))
    b.put(mx, CROOF + 6, mz, ST + "pillar0.0125Centered", 0, paint(P["grey"]))
    for x, s in ((25, "airDuctHalf"), (26, "airDuctHalf"), (27, "airDuctHalfRampEnd")):
        put_air(x, CROOF + 1, 35)
        try_put(x, CROOF + 1, 35, M + s, 1, paint(P["grey"]))
    # the hall: a queue rail in front of the counter
    for z in range(33, 40):
        name = ST + ("railingCorner" if z == 33 else "railing")
        edges = {"east"} | ({"south"} if z == 33 else set())
        if b.is_air(38, G, z) and (38, G, z) not in SITE.keep:
            try_put(38, G, z, name, shapes.rot_edges(ST + ("railingCorner" if z == 33 else "railing"), edges), paint(OD))
    # the radio room's wall map and the duty board
    for x, s in ((38, "billboardHalf"), (39, "billboardHalf"), (37, "billboardQuarter")):
        pt(x, G + 2, 46, W + s, "north", tex=paint(WHITE))
    # the lab: a wall shelf over the bench, bookshelves of binders
    for x in (31, 32):
        pt(x, G + 2, 45, W + "counterWallMount", "north", tex=paint(WHITE))
    pt(32, G, 33, W + "cubeHalfBookshelfDouble", "east", tex=paint(WHITE))
    pt(32, G + 1, 33, W + "bookcaseQuarterEmpty", "east", tex=paint(WHITE))
    # the gate towers' cabs: loopholes in the closed wall's lower course beside the corners
    for name in ("gw", "ge"):
        x0, z0, x1, z1 = TOWERS[name]
        for x in (x0 + 1, x1 - 1):
            put_air(x, LOOK, z0)
            pt(x, LOOK, z0, W + "arrowSlitHalf", "south", tex=paint(PLY))
    # a burst basket on the north wall, its earth spilled at the foot outside
    for y in (G + 2,):
        put_air(30, y, WZ1)
        b.put(30, y, WZ1, "concreteHalfDestroyed05Left", shapes.rot_facing("concreteHalfDestroyed05Left", "north")
              if shapes.known("concreteHalfDestroyed05Left") else 0, paint(P["brick_brown"]))
    put_air(30, G + 3, WZ1)
    for x, s in ((30, "concreteDestroyedFiller04"), (31, "concreteDestroyedFiller05"), (29, "concreteHalfDestroyed09")):
        if b.is_air(x, G, WZ1 + 1):
            wreck(x, WZ1 + 1, s if s.startswith("concreteHalf") else "concreteShapes:" + s, tex=paint(P["brick_brown"]))
    # the generators: concrete plinths, fuel line from the fuel point along the ground to them
    for x in (81, 83, 85):
        for dz in (-1, 1):
            if b.is_air(x, G, 54 + dz) and b.name(x, G - 1, 54 + dz).startswith("terr"):
                b.put(x, G - 1, 54 + dz, "concreteShapes:cube", 0, paint(CONC))
    for z in range(35, 52):
        if b.is_air(74, G, z) and (74, G, z) not in SITE.keep:
            b.put(74, G, z, ST + ("pipeJoint" if z % 5 == 0 else "pipeStraight"), 0, paint(YELLOW))
    if b.is_air(74, G, 52):
        b.put(74, G, 52, ST + "pipeCorner", 0, paint(YELLOW))
    for x in range(75, 80):
        if b.is_air(x, G, 52):
            b.put(x, G, 52, ST + "pipeStraight", 1, paint(YELLOW))
    # guy lines from the tents' sides
    for name, (x0, z0, x1, z1) in TENTS.items():
        for x in (x0 - 2, x1 + 2):
            for z in (z0 + 1, z1 - 1):
                if b.is_air(x, G, z) and (x, G, z) not in SITE.keep and b.name(x, G - 1, z).startswith(("terr", "wood")):
                    b.put(x, G, z, "tentBiohazardWire01", 1 if x < x0 else 3)
    # bollards along the square's east side, a manhole on the drive
    for z in (31, 35, 39):
        pt(59, G, z, "concreteShapes:quarterPillar1m", "bottom", tex=paint(YELLOW))
    pt(48, G, 33, ST + "plateRound", "bottom", tex=paint(RUST))
    # lamp posts' bases on the light towers' trailers: cinder blocks under the trailer tongues
    for x, z in ((46, 50), (21, 48), (43, 76), (53, 25)):
        pt(x, G, z, "concreteShapes:cubeEighth", "bottom", tex=paint(CONC))
    # the booth's service window and the bars over it
    put_air(56, G + 1, 7)
    try_put(56, G + 1, 7, W + "windowStoreOneSidedFull", shapes.rot_facing(W + "windowStoreOneSidedFull", "east"))
    # the motor pool: a manhole and a tool board on the back wall
    for x in (84, 85):
        pt(x, G + 2, POOL[1] + 1, ST + "billboard", "south", tex=paint(P["grey"]))


def more_parts():
    """Clocks, posters and conduit in the huts, and the last of the small parts: the service ramp and the engine
    hoist in the motor pool, the hand-wash table at the isolation yard, rubble at the old slab, the clothesline."""
    r = random.Random(SITE.base + "more")
    for x, y, z, n, side in ((40, G + 3, 31 - 1 + 1, "wallClockWorking", "south"), (38, G + 3, 46, "wallClockWorking", "north"),
                             (22, G + 3, 39, "wallClockWorking", "west"), (13, G + 3, 52, "wallClockWorking", "north"),
                             (41, G + 1, 46, "posterCalendarWorkingStiff", "north"), (32, G + 1, 43, "posterSparky", "east"),
                             (42, G + 1, 33, "posterCats", "east"), (22, G + 1, 43, "signBulletinBoard01", "west")):
        hang_safe(x, y, z, n, side)
    # conduit runs down the walls of the lab, the radio room and the issue store
    for room, every in (("lab", 4), ("radio", 3), ("hall", 4), ("washroom", 3)):
        rm = SITE.rooms[room]
        for side in ("north", "east", "south", "west"):
            for i, (x, z) in enumerate(rm.inner(side)):
                if i % every != 1:
                    continue
                col = range(rm.y + 1, rm.y + 3)
                wx, wz = x + f.STEP[side][0], z + f.STEP[side][1]
                if not all(b.is_air(x, y, z) and (x, y, z) not in SITE.keep and f.closes(b, wx, y, wz, f.OPPOSITE[side])
                           for y in col) or f.by_door(b, x, rm.y, z) or f.at_window(b, [(wx, y, wz) for y in col]) \
                        or not b.is_air(x, rm.y, z):
                    continue
                for y in col:
                    SITE.back(x, y, z, "conduit01" if y < col[-1] else "conduit01End", side)
    # the motor pool's service ramp: two steel ramps up onto a low deck, and the engine hoist beside it
    for x in (83, 85):
        pf(x, G, 19, ST + "rampIncline", "south", tex=paint(METAL))
        pf(x, G, 23, ST + "rampIncline", "north", tex=paint(METAL))
        for z in (20, 21, 22):
            pt(x, G, z, ST + "cubeHalf", "bottom", tex=paint(METAL))
    for z in (24, 27):
        if b.is_air(67, G, z):
            b.put(67, G, z, ST + "iBeamCenteredFoundation", 0, paint(YELLOW))
            for y in (G + 1, G + 2):
                b.put(67, y, z, ST + "iBeamCentered", 0, paint(YELLOW))
    for z in (24, 25, 26, 27):
        if b.is_air(67, G + 3, z):
            b.put(67, G + 3, z, ST + "iBeamTCentered" if z in (24, 27) else ST + "iBeamSmall", 0, paint(YELLOW))
    # the hand-wash table at the isolation yard's way in
    for x in (53, 54):
        pt(x, G, 71, ST + "table", "bottom", tex=paint(WHITE))
    # rubble at the old slab: broken posts and beams
    for x, z, s in ((27, 77, "concreteShapes:cubeQuarterBroken"), (21, 77, "concretePillar100Destroyed"),
                    (28, 81, "concreteShapes:pillar50CornerDestroyed"), (26, 82, "steelShapes:iBeamHalfCenterBroken"),
                    (23, 82, "concreteShapes:poleQuarterCenteredBroken")):
        wreck(x, z, s, tex=paint(CONC if s.startswith("concrete") else RUST))
    # the CP: a rounded end on the counter, the door canopy on brackets
    put_air(36, G, 40)
    try_put(36, G, 40, W + "counterRound1m", 1, paint(P["oak"], top=P["steel_floor"]))
    for z in (35, 38):
        pt(CP[2] + 1, G + 2, z, W + "bracketCentered", "west", tex=paint(OD))
    # the lab: industrial sashes in its north wall, stools at the island
    for x in range(LAB[0], LAB[2] + 1):
        if b.name(x, G + 1, LAB[3]).startswith(M + "window01"):
            b.put(x, G + 1, LAB[3], M + "windowIndustrial01Full", b.rot(x, G + 1, LAB[3]))
    # brackets under the towers' outer deck edge
    for name, (x0, z0, x1, z1) in TOWERS.items():
        side = "south" if z0 < 50 else "north"
        zz = z0 if side == "south" else z1
        for x in range(x0 + 1, x1):
            if b.is_air(x, DECK - 1, zz):
                pt(x, DECK - 1, zz, ST + "plateBracketCentered", "top", tex=paint(OD))
    # the wash pad: a side channel off the drain
    if b.name(56, G - 1, 19).endswith("cubeDrainStraight"):
        b.put(56, G - 1, 19, "concreteShapes:cubeDrainTee", 0, paint(CONC))


def last_parts():
    """Tarps over the pallet stacks, a canvas fly over the burn barrels, X-braces on the gate towers' legs, the
    scaffold against the water tank, chocks at the ambulance, footings and posts."""
    # tarps thrown over two of the supply stacks, weighted at the corners
    for x, z in ((64, 48), (70, 48)):
        for dx, dz, sh, side in ((0, -1, "slopePlate01", "south"), (1, -1, "slopePlate02", "south"),
                                 (0, 2, "slopePlate03", "north"), (1, 2, "slopePlate01", "north")):
            if b.is_air(x + dx, G, z + dz):
                try_put(x + dx, G, z + dz, M + sh, {"north": 0, "east": 1, "south": 2, "west": 3}[side], paint(OD))
    # a canvas fly over the burn barrels: a pitched sheet on two poles
    px, pz = 33, 82
    for z in (81, 84):
        for y in range(G, G + 2):
            b.put(px + 1, y, z, ST + "pillar0.05Half" if y == G + 1 else ST + "pillar25", 0, paint(OD))
    for z in range(81, 85):
        pt(px + 1, G + 2, z, M + ("gablePlateEnd" if z in (81, 84) else "gablePlate"), "bottom", tex=paint(OD))
    # X-braces between the gate towers' yard legs
    for name in ("gw", "ge"):
        x0, z0, x1, z1 = TOWERS[name]
        for x in (x0 + 1, x1 - 1):
            for y in (G + 1,):
                if b.is_air(x, y, z1):
                    try_put(x, y, z1, ST + "poleCross", rot_thin(ST + "poleCross", "z"), paint(OD))
            if b.is_air(x, G + 2, z1):
                try_put(x, G + 2, z1, ST + "poleCrossHalf", rot_thin(ST + "poleCrossHalf", "z"), paint(OD))
    # a scaffold against the water tank: two lifts of planks on rails, a ladder up it
    tx, tz = 79, 31
    for y in (G + 1, G + 2):
        pt(tx + 3, y, tz + 1, ST + "scaffoldingRails", "west", tex=paint(P["grey"]))
    pt(tx + 3, G + 3, tz + 1, W + "scaffoldingPlank", "top", tex=paint(ROUGH))
    pt(tx + 3, G, tz + 2, M + "scaffoldingLadder", "west", tex=paint(P["grey"]))
    # chocks at the ambulance's and the truck's wheels
    for x, z, sh in ((69, 27, "wedgeNarrowMid"), (81, 27, "wedgeNarrowTip")):
        pt(x, G, z, ST + sh, "bottom", tex=paint(YELLOW))
    # the light towers' jacks
    for x, z in ((47, 51), (20, 49)):
        pt(x, G, z, ST + "cubeQuarterCenter", tex=paint(YELLOW))
    # footings and markers
    for x, z in ((67, 64), (85, 64)):
        pt(x, G, z, "concreteShapes:halfPillar50", "bottom", tex=paint(YELLOW))
    for x, z in ((80, 50), (86, 50)):
        pt(x, G, z, "concreteShapes:plateCentered", tex=paint(CONC))
    pt(52, G, 30, "concreteShapes:cubeEighthCentered", "bottom", tex=paint(CONC))
    pt(51, G, 49, "concreteShapes:roadPaintArrowLeft", "bottom", tex=paint(WHITE))
    # a crate frame and a stool or two
    pt(76, G, 48, W + "cubeFrame", tex=paint(PLY))
    for x, z in ((34, 22), (40, 22)):
        pt(x, G, z, W + "cubeHalfCentered", "bottom", tex=paint(PLY))
    # the clothesline between the barracks tents
    for x in (10, 14):
        for y in (G, G + 1):
            if b.is_air(x, y, 31):
                b.put(x, y, 31, ST + "pillar0.025Double", 0, paint(P["grey"]))
    # the downpipes' shoes, the CP's double door head and the hall's baseboard corner
    for x, z in ((CP[2] + 1, CP[1] - 1), (CP[2] + 1, CP[3] + 1)):
        if b.name(x, G, z) == ST + "pipeThin":
            b.put(x, G, z, ST + "pipeThinCornerUp", rot_box(ST + "pipeThinCornerUp", (0, None, 0.34), (0.66, None, 0.66)),
                  paint(OD))
    pt(CP[2] + 1, G + 2, 36, W + "doorTrim1mDouble", "west", tex=paint(OD))
    pt(40, G + 2, 43, W + "doorTrimTwoSided", "south", tex=paint(WHITE))
    # a steel grating over the wash pad's soakaway
    for x, z in ((60, 23),):
        pt(x, G, z, ST + "catwalkV2", "bottom", tex=paint(RUST))
    # the generator canopy's braces and corner beams
    for x, z in ((81, 52), (85, 52)):
        try_put(x, G + 2, z, ST + "trussingUncentered", rot_thin(ST + "trussingUncentered", "z"), paint(OD))
    for x, z in ((81, 56), (85, 56)):
        try_put(x, G + 2, z, ST + "trussing", rot_thin(ST + "trussing", "z"), paint(OD))
    for x, z in ((POOL[0] + 1, POOL[3] - 1),):
        pt(x, G + 4, z, ST + "iBeamCorner", "top", tex=paint(OD))
    # the lab: a stub of partition by the records desk
    pt(31, G, 34, W + "quarterCenteredWall", "bottom", tex=paint(WHITE))
    # the square's kerb corner
    if b.name(59, G - 1, 30).startswith("terr"):
        try_put(59, G - 1, 30, "concreteShapes:cornerRound", 0, paint(CONC))
    # antenna tops on the gate towers
    for name in ("gw",):
        x0, z0, x1, z1 = TOWERS[name]
        if b.name(x0, LOOK + 6, z0).endswith("pillar0.025Centered"):
            b.put(x0, LOOK + 7, z0, ST + "pillar0.025Half", 0, paint(METAL))
    # bars outside the booth's road-side windows, louvred vents in the B-hut's gables
    for x in (54, 55):
        pt(x, G + 1, 5, ST + "bars", "north", tex=paint(P["dark_grey"]))
    for z, side in ((CP[1], "south"), (CP[3], "north")):
        for x in (37, 39):
            for y in range(CROOF + 1, CROOF + 4):
                if b.name(x, y, z) == WOOD:
                    b.put(x, y, z, W + "windowPanel", shapes.rot_toward(W + "windowPanel", f.OPPOSITE[side]), paint(OD))
                    break
    # the tower decks' outer corners trimmed, the lab parapet's corners, a hatch ring on the water tank
    for name, (x0, z0, x1, z1) in TOWERS.items():
        for x, z, r in ((x0, z0, 2), (x1, z0, 1), (x1, z1, 0), (x0, z1, 3)):
            if b.name(x, DECK, z) == WOOD:
                b.put(x, DECK, z, W + "cubeTrimQuarterCornerOutside", r, paint(PLY, top=PLANK))
    for x, z, r in ((LAB[0], LAB[1], 2), (LAB[0], LAB[3], 3)):
        if b.name(x, CROOF + 1, z).startswith("concreteShapes:cubeHalf"):
            put_air(x, CROOF + 1, z)
            try_put(x, CROOF + 1, z, "concreteShapes:cubeTrimQuarterCornerOutsideTwoSided", r, paint(WHITE))
    if b.name(80, G + 3, 32) == ST + "cubeHalf":          # the tank's top: a hatch in the middle of its lid
        put_air(80, G + 3, 32)
        pt(80, G + 3, 32, ST + "cubeHalfCornerRound1m", "bottom", tex=paint(OD))


def water_tank(x0, z0):
    """A round water tank three across and three high on a concrete pad, a hatch on top and a ladder up its side."""
    tex = paint(OD)
    for x in range(x0 - 1, x0 + 4):
        for z in range(z0 - 1, z0 + 4):
            b.put(x, G - 1, z, "concreteShapes:cube", 0, paint(CONC))
    for y in range(G, G + 4):
        for x in range(x0, x0 + 3):
            for z in range(z0, z0 + 3):
                ex = "west" if x == x0 else "east" if x == x0 + 2 else None
                ez = "south" if z == z0 else "north" if z == z0 + 2 else None
                if y == G + 3:
                    if ex and ez:
                        pt(x, y, z, ST + "cubeHalf3mCorner", f.OPPOSITE[ex], f.OPPOSITE[ez], "bottom", tex=tex)
                    elif ex or ez:
                        pt(x, y, z, ST + "cubeHalf3mCenter", "bottom", tex=tex)
                    else:
                        pt(x, y, z, ST + "cubeHalf", "bottom", tex=tex)
                elif ex and ez:
                    pt(x, y, z, ST + "cube3mCorner", f.OPPOSITE[ex], f.OPPOSITE[ez], tex=tex)
                else:
                    b.put(x, y, z, ST + "cube", 0, tex)
    for y in range(G, G + 4):
        pt(x0 + 1, y, z0 - 1, M + "ladderRails", "north", tex=paint(P["grey"]))
    keep_box(x0 - 1, z0 - 2, x0 + 3, z0 - 1)


BUILD = [paths, checkpoint, chicane, decon, wash_pad, intake, command_post, washroom, hospital, barracks,
         isolation, command_post_inside, lab_inside, washroom_inside, motor_pool, supply_yard, helipad, field_kitchen,
         yard,
         lambda: sign_board("+ relief station +", 24, 1, G + 2, "south", ink=BLACK),
         lambda: sign_board("+ triage", 28, 52, G + 2, "north", ink=BLACK),
         lambda: sign_board("bunks 1", 18, 19, G + 2, "east", bg=OD, ink=WHITE),
         lambda: sign_board("bunks 2", 18, 35, G + 2, "east", bg=OD, ink=WHITE),
         lambda: sign_board("decontamination ahead", 17, 8, G + 2, "south", bg=YELLOW, ink=BLACK)]


# ---- the round ------------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, z: ("T", (x, LOOK, z))          # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = False
    SITE.route = [                                                       # walk points on the middle lane: no rail
        T(41, 11),                                                       # the west gate tower
        Wk(39, 11, LOOK), Wk(35, 11), Wk(5, 11), Wk(5, 83), Wk(5, 87, LOOK),
        T(6, 89),                                                        # the north-west corner
        Wk(8, 90, LOOK), Wk(12, 90), Wk(83, 90), Wk(87, 90, LOOK),
        T(89, 89),                                                       # the north-east corner
        Wk(90, 87, LOOK), Wk(90, 83), Wk(90, 11), Wk(60, 11), Wk(56, 11, LOOK),
        T(54, 11),                                                       # the east gate tower
    ]


def scientist_spots():
    """Where NpcSpawner.ScientistSpot puts the scientist at each of the four placements: the first cell with room to
    stand on the ground floor in the ring three cells out from the desk, scanned in world order (x, then z)."""
    def to_world(x, z, r):
        sx, sz = SX, SZ
        for _ in range(r):
            x, z = sz - 1 - z, x
            sx, sz = sz, sx
        return x, z

    def to_local(wx, wz, r):
        for x in range(SX):
            for z in range(SZ):
                if to_world(x, z, r) == (wx, wz):
                    return x, z
        return None

    def blocked(x, y, z):
        return f.kind(b, x, y, z) not in ("free", "ladder", "catwalk")

    out = []
    for r in range(4):
        cx, cz = to_world(DESK[0], DESK[2], r)
        found = None
        for dx in range(-3, 4):
            for dz in range(-3, 4):
                if max(abs(dx), abs(dz)) != 3 or found:
                    continue
                loc = to_local(cx + dx, cz + dz, r)
                if not loc:
                    continue
                x, z = loc
                for y in range(G - 2, G + 3):
                    if not blocked(x, y, z) and not blocked(x, y + 1, z) and blocked(x, y - 1, z):
                        found = (x, y, z)
                        break
        room = next((n for n, rm in SITE.rooms.items() if found and (found[0], found[2]) in rm.cells), None)
        out.append((r, found, room))
    return out


def check_walk():
    pts = [c for _, c in SITE.route]
    for a, c in zip(pts, pts[1:]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < WALK)
        assert c in seen, ("hop off the walk", a, c)


def no_sleepers():
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest", "questGenerator")):
            b.put(x, y, z, "air")


def quick():
    """Build what there is and save it raw, without the checks (for renders while building)."""
    perimeter()
    for fn in BUILD:
        fn()
    SITE.merge_doors()
    SITE.paint_pass()
    SITE.mouldings()
    for fn in SITE.after_mouldings + [detail, variety, more_parts, last_parts, dress_tents, walk_rails]:
        fn()
    SITE.lights()
    RAW.mkdir(exist_ok=True)
    b.save(str(RAW / SITE.base))
    print("QUICK", SITE.base)
    for x in FAILED:
        print("FAILED", *x)


def main():
    perimeter()
    for fn in BUILD:
        fn()
    no_sleepers()
    SITE.after_mouldings += [detail, variety, more_parts, last_parts, dress_tents, walk_rails, no_sleepers]
    round_()
    SITE.entry = (47, G, 1)
    SITE.road_exit(GATE[0], 0, w=GATE[1] - GATE[0] + 1)
    SITE.finish(RAW)
    check_walk()
    for r, spot, room in scientist_spots():
        print("SCIENTIST rot", r, spot, room)
    for x in FAILED:
        print("FAILED", *x)


if __name__ == "__main__":
    quick() if "--quick" in sys.argv else main()
