"""cg_base_mill: the Free Traders' seat (tier 5). An old timber and grain mill on open ground that the Free Traders took
over and turned into their market town: the yard's own lumber stacks walled in behind a face of galvanised sheet on
timber framing, the sawmill shed and the grain elevator standing in the wall, and inside a busy, practical trading
post: the market square with its stalls just inside the gate, the exchange where the quartermaster trades over the
counter, the assay room behind it, the grist mill and its silos, the warehouse, the caravan yard, the tavern and the
bunkhouse. Bases change hands, so the only markings are a market's and a mill's.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3; 96 x 96):
- Perimeter (WX0..WX1 x 4-91, WZ0..WZ1 z 8-91, three deep): the outer line is corrugated galvanised sheet on a
  timber sill, a black timber post every four cells standing a cell proud of the top; behind it two lines of
  lumber packs four high (sawn boards, cordwood, old timber), so the walk (WALK, feet y 7) runs on the packs' tops
  behind a waist-high sheet parapet, a timber rail on the yard edge. Plain shapes for the bulk; the only models on
  the wall are a few plank stacks and woodpiles at its foot.
- The sawmill shed (x 50-80, z 76-91) stands in the north wall: its north wall is the perimeter, and the walk runs
  through it on the lumber stacked along that wall inside, a loft gallery over the saw floor, in at one gable and
  out at the other.
- Gate (x 44-51, no door): the weighbridge on the drive with the scale house (x 53-60) beside it; outside, the
  "MILL MARKET" board, "FAIR WEIGHT FAIR PRICE" painted on the wall and trucks and a wagon waiting.
- Towers, each different, feet LOOK y 10 three steps up from the walk unless said: GW (x 38-42) a timber lookout on
  a crib of stacked logs west of the gate; GE the scale house's upper room (feet at WALK, the walk runs into it);
  NW the grain elevator's gallery; NE the top of the squat grain bin, ringed by its own round wall.
- Sentries walk GW -> west walk -> NW -> north walk and the shed's gallery -> NE -> east and south walks -> GE and
  back (the gate splits the south wall, so it isn't a loop).
- Market square (x 28-66, z 23-42, brick pavers): stalls under striped awnings (food, tools, scrap, clothes, fuel,
  grain), the well in the middle, benches, chalkboard prices, platform scales.
- The exchange (x 36-56, z 46-65): the trading hall, the counter with the quartermaster behind it (the desk,
  48, 3, 56), the ledger office, the strongroom (no lock, no loot), the radio room, and the assay room behind the
  counter where the scientist works (a working chemistry station, benches, the sample fridge). The quartermaster's
  booth is walled so the cells three out from the desk are walls or the assay room except on the hall side, so the
  scientist lands in the assay room at three of the four placements.
- The mill: the sawmill (log deck, carriage and head saw, edger, the filing shop with the workbench, forge and
  cement mixer), the log yard; the grist mill (stone, millstones, flour), its two silos and the grain elevator, the
  dry mill race with the old wheel.
- Also: the warehouse, the caravan yard (wagons, trucks, hay), the tavern, the bunkhouse, the washroom, the fuel
  point.
No sleepers, no loot room, no traps, no locked doors.
"""
import random
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import M, W                                       # noqa: E402
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

SX, SY, SZ = 96, 36, 96
SITE = FortSite("cg_base_mill", 5, (SX, SY, SZ), theme="cgfort", seat="traders")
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
WALK = G + 4               # wall-walk feet: on the lumber packs' top (y 3-6)
DECK = WALK + 2            # tower deck slab
LOOK = WALK + 3            # tower lookout feet
ST = "steelShapes:"
C = "concreteShapes:"
WOOD = W + "cube"
SHEET = M + "cube"
STAIR_W = W + "stairsFilledVerticalUV"

# paints
GALV = 57                  # Corrugated_metal: the galvanised sheet of the wall and the roofs
PATCH = (133, 15, 140)     # sheets put up later: beige, rusted, a blue one off some barn
ROUGH = 11                 # Rough_cut_wood: stairs, walk boards
BLACK = 12                 # Wood_black: posts, framing
ENDS = 10                  # Treetrunk_cut: log and cordwood ends
LOGS = 16                  # Log_cabin: log sides (crib walls only, never a square post)
BOARDS = 125               # Wood_barricade: board stacks seen from the side
OLD = 67                   # Wood_old
OSB = 32                   # Wood_osb
TAN = 38                   # Siding_tan: the exchange
YELLOW_S = 22              # Siding_yellow: the scale house
WHITE_S = 21               # Siding_white: the bunkhouse
GREEN_S = 20               # Siding_green: the tavern
RED_M = 156                # Concrete_red: the sawmill's red sheet
STONE = 33                 # stones_large: the grist mill
CHALK = 115                # Chalkboard
SHINGLE = 66
WOOD_SHINGLE = 17
RUST = P["rust"]
WHITE = P["white"]
YELLOW = P["yellow"]
RED = P["red"]
CONC = P["concrete"]
GREY = P["grey"]
AWNINGS = (7, 8, 9)        # Awning1-3: striped canvas

# the ring: outer lines of each side (each three deep, inward)
WX0, WX1, WZ0, WZ1 = 4, 91, 8, 91
GATE = (44, 51)
TOWERS = {"gw": (38, 7, 42, 11), "ge": (53, 8, 60, 14), "nw": (4, 85, 10, 91), "ne": (87, 87, 91, 91)}
SHED = (50, 76, 80, 91)    # the sawmill shed: x0, z0, x1, z1
SHED_TOP = G + 7           # its walls' top course (eaves on it)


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


def desk_safe(x, y, z, open_side, **kw):
    try:
        f.desk(b, rng, x, y, z, open_side, **kw)
        return True
    except (ValueError, AssertionError) as e:
        FAILED.append(("desk", (x, y, z), str(e)[:120]))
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


def rot_flat(name, side):
    """A rotation (8-23) that stands a flat piece (a torn sheet) upright against the `side` face of its cell."""
    i, hi_end = {"north": (2, True), "south": (2, False), "east": (0, True), "west": (0, False)}[side]
    best = None
    for r in range(8, 24):
        lo, hi = shapes.box(name, r)
        thick = hi[i] - lo[i]
        if hi[1] - lo[1] < 0.7 or thick > 0.4:
            continue
        if (hi_end and hi[i] > 0.95) or (not hi_end and lo[i] < 0.05):
            if best is None or thick < best[0]:
                best = (thick, r)
    if best is None:
        raise shapes.UnknownShape(f"{name}: no rotation flat against {side}")
    return best[1]


def rot_axis(axis):
    """The rotation that lays an upright pole (a log) along `axis`."""
    want = {"x": (1, 0, 0), "z": (0, 0, 1), "y": (0, 1, 0)}[axis]
    for r in range(24):
        if tuple(int(v) for v in shapes.ROT[r] @ np.array([0, 1, 0])) == want:
            return r
    raise ValueError(axis)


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


def prop_rot(facing):
    """Rotation for a prop whose front is north at rotation 0, to face `facing`."""
    return fronts.rot_facing("cntFridgeStainlessSteel", facing)


def letters(text, x, y, z, facing, ink):
    """Letters in a row read from `facing`, left to right as seen from there, each against whatever stands behind
    its cell."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    for j, c in enumerate(text.lower()):
        if c == " ":
            continue
        name = {"-": "signLetter_period", ".": "signLetter_period", "&": "signLetter_ampersand"}.get(c)
        shape = M + (name or ("signNumber_" + c if c.isdigit() else "signLetter_" + c))
        d.put_facing(b, x + dx * j, y, z + dz * j, shape, facing, tex=paint(ink))


def board_letters(text, x, y, z, facing, bg, ink):
    """Letters painted on a wall: each wall cell behind a letter takes the board's paint on its face."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    for j in range(-1, len(text) + 1):
        wx, wz = x + dx * j - ox, z + dz * j - oz
        if not b.is_air(wx, y, wz):
            b.set_paint(wx, y, wz, **{facing: bg})
    letters(text, x, y, z, facing, ink)


def sign_board(text, x, z, y, facing, bg=WHITE, ink=P["dark_grey"], posts=True, post_tex=BLACK):
    """A freestanding sign: letters on a painted board of plywood cubes, the board on posts every three cells."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    n = len(text)
    for j in range(-1, n + 1):
        cx, cz = x + dx * j, z + dz * j
        bxx, bzz = cx - ox, cz - oz
        b.put(bxx, y, bzz, WOOD, 0, paint(bg))
        if posts and (j in (-1, n) or (j + 1) % 3 == 0 and j < n - 1):
            for yy in range(G, y):
                put_air(bxx, yy, bzz)
                b.put(bxx, yy, bzz, W + "pillar100", 0, paint(post_tex))
    letters(text, x, y, z, facing, ink)


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    b.fill(WX0 + 3, G - 1, WZ0 + 3, WX1 - 3, G - 1, WZ1 - 3, "terrGravel")
    b.fill(GATE[0], G - 1, 0, GATE[1], G - 1, 22, "terrAsphalt")             # the drive in, to the cross road
    b.fill(9, G - 1, 19, 86, G - 1, 22, "terrAsphalt")                       # the cross road: caravan yard to tavern
    b.fill(GATE[0] + 1, G - 1, 23, GATE[1] - 1, G - 1, 45, "terrAsphalt")    # on to the exchange
    for x in range(28, 67):                                                   # the square: brick pavers
        for z in range(23, 43):
            if not GATE[0] + 1 <= x <= GATE[1] - 1:
                b.put(x, G - 1, z, C + "cube", 0, paint(CONC, top=70))


# ---- the lumber wall ------------------------------------------------------------------------------------------------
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
    dist = {"west": x - WX0, "east": WX1 - x, "south": z - WZ0, "north": WZ1 - z}
    return min(dist, key=dist.get)


def along(x, z):
    return z if outward(x, z) in ("west", "east") else x


PACKS = (BOARDS, ENDS, OSB, BOARDS, ENDS, OLD)


def pack_paint(x, z):
    """The paint of the lumber pack a wall cell belongs to: packs three cells long, seeded by side and place."""
    side = outward(x, z)
    return random.Random(f"pack{side}{along(x, z) // 3}").choice(PACKS)


def is_post(x, z):
    return along(x, z) % 4 == 0


def lumber_wall():
    """The outer line: a black post every four cells standing a cell proud, between them corrugated sheet nailed to
    the outer half of the framing on a timber sill. The two lines inside it: lumber packs four high, boards with a
    sticker gap a course up, cordwood stacked with the log ends to the yard, the walk boards on top."""
    cells = ring_cells()
    SITE.ring = cells
    for (x, z), k in cells.items():
        if in_tower(x, z):
            continue
        side = outward(x, z)
        if k == 0:
            if is_post(x, z):
                for y in range(G, WALK + 2):
                    b.put(x, y, z, W + "pillar100", 0, paint(BLACK))
            else:
                d.put_facing(b, x, G, z, W + "cubeTrimHalfSplit", side, tex=paint(BLACK))       # the sill
                r = random.Random(f"sheet{side}{along(x, z) // 4}").random()
                tex = GALV if r < 0.72 else PATCH[int((r - 0.72) / 0.28 * 3) % 3]
                for y in range(G + 1, WALK + 1):
                    d.put_toward(b, x, y, z, M + "cubeHalf", side, tex=paint(tex))
        else:
            tex = pack_paint(x, z)
            for y in range(G, WALK):
                top = y == WALK - 1
                if k == 2 and not top and tex == ENDS:
                    b.put(x, y, z, "woodLogPillar100", rot_axis("x" if side in ("west", "east") else "z"))
                elif k == 2 and y == G + 1:
                    d.put_toward(b, x, y, z, W + "cubeHalf", side, tex=paint(tex))         # the sticker gap
                else:
                    b.put(x, y, z, WOOD, 0, paint(tex, top=ROUGH if top else tex))


def fix_strips():
    """A sheet panel cut down to one cell (beside a tower, the shed, the gate) becomes framing instead: a lone
    strip of ribbed sheet up a wall reads as a banded column."""
    for (x, z), k in SITE.ring.items():
        if k != 0 or not b.name(x, G + 2, z).startswith(M + "cubeHalf"):
            continue
        side = outward(x, z)
        ax = (1, 0) if side in ("north", "south") else (0, 1)
        n = sum(b.name(x + s * ax[0], G + 2, z + s * ax[1]).startswith(M + "cubeHalf") for s in (-1, 1))
        if n == 0:
            for y in range(G, WALK + 1):
                put_air(x, y, z)
                b.put(x, y, z, W + "pillar100", 0, paint(BLACK))


NO_RAIL = set()


def walk_rails():
    """A timber rail along the yard edge of the walk's inner lane wherever it drops to the yard."""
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
        name = W + ("railing" if len(edges) == 1 else "railingCorner")
        try:
            b.put(x, WALK, z, name, shapes.rot_edges(name, edges), paint(ROUGH))
        except shapes.UnknownShape:
            FAILED.append(("rail", (x, z), str(edges)))


def wall_flight(x, z, climb, width, rail=None):
    """Three solid steps up from the walk to a tower deck, on the walk's lanes; the parapet beside them rises with
    them as sheet on the framing."""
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
    for i in range(3):                                   # the outer line beside the steps rises with them
        for w in (-1, width):
            cx, cz = x + dx * i + rx * w, z + dz * i + rz * w
            if SITE.ring.get((cx, cz)) == 0 and not in_tower(cx, cz):
                for y in range(WALK + 1, WALK + 1 + i + 1):
                    if b.is_air(cx, y, cz) or b.name(cx, y, cz) == W + "pillar100":
                        put_air(cx, y, cz)
                        b.put(cx, y, cz, W + "pillar100", 0, paint(BLACK))


def yard_flight(x, z, climb, width=2):
    """Four solid steps from the yard onto the walk (the packs' top); the rail opens where they arrive."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    f.stair_flight(b, x, G, z, climb, 4, width=width, name=STAIR_W, fill=WOOD, tex=paint(ROUGH))
    for w in range(width):
        lx, lz = x + dx * 4 + rx * w, z + dz * 4 + rz * w
        NO_RAIL.add((lx, WALK, lz))
        SITE.keep |= {(x - dx + rx * w, G, z - dz + rz * w), (x - 2 * dx + rx * w, G, z - 2 * dz + rz * w),
                      (lx, WALK, lz)}
    SITE.yard_flights = getattr(SITE, "yard_flights", []) + [(x, z, climb, width)]


def flights():
    wall_flight(35, 10, "east", 2)                       # GW, from the south-west walk
    wall_flight(5, 82, "north", 2)                       # NW, from the west walk (lanes x 5-6)
    wall_flight(13, 89, "west", 2)                       # NW, from the north walk (lanes z 89-90)
    wall_flight(84, 90, "east", 2)                       # NE, from the north walk
    wall_flight(89, 84, "north", 2)                      # NE, from the east walk
    yard_flight(10, 58, "west")
    yard_flight(41, 85, "north")
    yard_flight(85, 42, "east")
    yard_flight(21, 14, "south")
    yard_flight(71, 14, "south")


# ---- the towers -----------------------------------------------------------------------------------------------------
def log_crib():
    """GW: a timber lookout on a crib of stacked logs, log ends and log sides alternating course by course as the
    logs cross at the corners; a plank deck, a cab of black posts with a board breastwork and a tin roof."""
    x0, z0, x1, z1 = TOWERS["gw"]
    log = "woodLogPillar100"
    for y in range(G, DECK):
        across = y % 2                                   # this course's logs run along x (N/S faces) or z (E/W)
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                put_air(x, y, z)
                ns, ew = z in (z0, z1), x in (x0, x1)
                if across and ns:
                    b.put(x, y, z, log, rot_axis("x"))
                elif not across and ew:
                    b.put(x, y, z, log, rot_axis("z"))
                elif ns or ew:                           # the ends of the logs crossing under and over
                    b.put(x, y, z, WOOD, 0, paint(ENDS))
    b.put(x0, G - 1, z0, C + "cube", 0, paint(CONC))
    for x in range(x0, x1 + 1):                          # the deck
        for z in range(z0, z1 + 1):
            put_air(x, DECK, z)
            b.put(x, DECK, z, WOOD, 0, paint(OLD, top=ROUGH))
    for x, z in ((x0, z0), (x1, z0), (x0, z1), (x1, z1)):
        for y in range(LOOK, LOOK + 3):
            b.put(x, y, z, W + "pillar100", 0, paint(BLACK))
    b.mark_inside(x0 + 1, LOOK, z0 + 1, x1 - 1, LOOK + 2, z1 - 1)
    for x in range(x0 - 1, x1 + 2):                      # the roof: tin on the posts' heads, a narrow eave
        for z in range(z0 - 1, z1 + 2):
            inside = x0 <= x <= x1 and z0 <= z <= z1
            inward = [s for s, (dx, dz) in f.STEP.items() if x0 <= x + dx <= x1 and z0 <= z + dz <= z1]
            if inside:
                d.put_toward(b, x, LOOK + 3, z, M + "plate", "bottom", tex=paint(RUST))
            elif len(inward) == 1:
                d.put_toward(b, x, LOOK + 3, z, M + "plateHalf", "bottom", inward[0], tex=paint(RUST))
    cx, cz = (x0 + x1) // 2, (z0 + z1) // 2
    b.put(cx, LOOK + 2, cz, "lanternOld_04", 0)
    b.light_on(cx, LOOK + 2, cz)


def crib_walls():
    """The cab's breastwork: boards waist-high on the open sides, a closed wall with a window slot to the road,
    open where the steps arrive."""
    x0, z0, x1, z1 = TOWERS["gw"]
    arrive = {(x0, 9), (x0, 10)}
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if (x, z) in ((x0, z0), (x1, z0), (x0, z1), (x1, z1)) or (x, z) in arrive:
                continue
            sides = [s for s, on in (("west", x == x0), ("east", x == x1), ("south", z == z0), ("north", z == z1)) if on]
            if not sides:
                continue
            side = sides[0]
            if side == "south":
                b.put(x, LOOK, z, WOOD, 0, paint(BOARDS))
                d.put_toward(b, x, LOOK + 2, z, W + "cubeHalf", "top", tex=paint(BOARDS))
            else:
                d.put_toward(b, x, LOOK, z, W + "cubeHalf", side, tex=paint(BOARDS))


def scale_house():
    """GE: the scale house beside the weighbridge, in yellow siding: the weighmaster's office on the ground with its
    window onto the bridge, the watch room over it level with the walk, which runs in at its east wall."""
    x0, z0, x1, z1 = TOWERS["ge"]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, WALK + 4):
                put_air(x, y, z)
    SITE.shell(x0, z0, x1, z1, G - 1, WALK + 3, {"all": YELLOW_S, "top": P["tarpaper"]}, mat=WOOD)
    room = dict(floor=P["woodfloor"], wall=P["plywood"], ceil=P["wood_ceiling"])
    SITE.room("weigh office", "office", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=3, lights=0, dress=0.6, **room)
    SITE.room("watch room", "office", x0 + 1, z0 + 1, x1 - 1, z1 - 1, y=WALK, h=3, lights=0, dress=0.3, **room)
    SITE.opening(x1, z0 + 1, x1, z0 + 2, WALK, h=2)                       # the walk comes in from the east
    SITE.door(56, G, z1, "commercialDoorV1Grey")
    SITE.keep |= {(56, G, z1 + 1), (56, G, z1 - 1), (x1 - 1, WALK, z0 + 1), (x1 - 1, WALK, z0 + 2)}
    win = dict(kind="glass", rng_broken=0.08)
    SITE.windows("weigh office", "west", [2, 3], rows=(1,), **win)
    SITE.windows("weigh office", "north", [4], rows=(1,), **win)
    SITE.windows("watch room", "south", [1, 3, 4], rows=(1,), **win)
    SITE.windows("watch room", "west", [1, 2, 3], rows=(1,), **win)
    SITE.windows("watch room", "north", [1, 2, 4, 5], rows=(1,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, WALK + 4, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(WOOD_SHINGLE), ends="woodShapes", ends_tex=paint(YELLOW_S), inset=1,
                 inside_tex=paint(P["plywood"]))


def elevator():
    """NW: the grain elevator in the corner of the wall, clad in white sheet: the receiving pit on the ground (a door
    to the yard), the gallery the sentries keep watch from (feet LOOK), the bins above it and the head house on
    top. "MILL" and "MARKET" are painted high on its face toward the gate."""
    x0, z0, x1, z1 = TOWERS["nw"]
    top = LOOK + 9
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, top + 1):
                put_air(x, y, z)
    SITE.shell(x0, z0, x1, z1, G - 1, top, {"all": 89, "top": GALV}, mat=M + "cube")
    SITE.room("pit", "workshop", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=5, floor=P["steel_floor"], wall=89, ceil=89,
              lights=0, dress=0.3)
    SITE.room("gallery", "office", x0 + 1, z0 + 1, x1 - 1, z1 - 1, y=LOOK, h=3, floor=P["woodfloor"], wall=OLD,
              ceil=P["wood_ceiling"], lights=0, dress=0.2)
    b.clear(x0 + 1, LOOK + 4, z0 + 1, x1 - 1, top - 1, z1 - 1)          # the bins above: hollow
    b.mark_inside(x0 + 1, LOOK + 4, z0 + 1, x1 - 1, top - 1, z1 - 1)
    SITE.door(x1, G, 87, "commercialDoorV1Grey")
    SITE.keep |= {(x1 + 1, G, 87), (x1 - 1, G, 87), (x1 + 2, G, 87)}
    SITE.opening(5, z0, 6, z0, LOOK, h=2)                                  # from the west walk's steps
    SITE.opening(x1, 89, x1, 90, LOOK, h=2)                                # from the north walk's steps
    for x, z, side in ((7, z1, "north"), (8, z1, "north"), (6, z1, "north"), (x0, 87, "west"), (x0, 88, "west"),
                       (x0, 89, "west"), (8, z0, "south"), (x1, 87, "east")):
        b.put(x, LOOK + 1, z, M + "window01", 0 if side in ("north", "south") else 1)
    # the head house: a narrower box on the roof with a gable roof
    hx0, hx1, hz0, hz1 = x0 + 1, x1 - 1, z0 + 2, z1 - 2
    SITE.shell(hx0, hz0, hx1, hz1, top + 1, top + 3, {"all": 89, "top": GALV}, mat=M + "cube")
    d.gable_roof(b, hx0 - 1, hx1 + 1, hz0 - 1, hz1 + 1, top + 4, ridge="x", pitch="steep",
                 material="corrugatedMetalShapes", tex=paint(GALV), ends="corrugatedMetalShapes", ends_tex=paint(89),
                 inset=1)
    SITE.after_mouldings.append(lambda: board_letters("mill", 6, top - 1, z0 - 1, "south", WHITE, RED))
    SITE.after_mouldings.append(lambda: board_letters("market", 5, top - 3, z0 - 1, "south", WHITE, RED))


SILO_RING, SILO_CAP, SILO_TOP = {}, {}, {}


def _silo_patterns():
    """The round silo's layers, read from the game's farm_15 silo: the ring (5 x 5), the cap's lower and upper
    courses: {(dx, dz): (shape, rotation)}."""
    if SILO_RING:
        return
    from prefab_builder import GAME, Prefab, read_nim
    base = f"{GAME}/Data/Prefabs/POIs/farm_15"
    _, nim = read_nim(base + ".blocks.nim")
    p = Prefab(base + ".tts")
    for layer, y, out in (("ring", 8, SILO_RING), ("cap", 9, SILO_CAP), ("top", 10, SILO_TOP)):
        for dx in range(5):
            for dz in range(5):
                raw = int(p.blocks[49 + dz, y, 20 + dx])
                n = nim.get(raw & 0xFFFF, "air")
                if n == "air" or raw & (1 << 30):
                    continue
                out[(dx, dz)] = (n.split(":")[-1], (raw >> 16) & 0x1F)


def round_body(x0, z0, y0, y1, mat, tex, *, fill=True, skip=()):
    """A round 5 x 5 body from y0 to y1: the ring pieces round a solid core."""
    _silo_patterns()
    for y in range(y0, y1 + 1):
        for (dx, dz), (shape, rot) in SILO_RING.items():
            if (x0 + dx, y, z0 + dz) in skip:
                continue
            if shape == "cube" and not fill:
                continue
            put_air(x0 + dx, y, z0 + dz)
            b.put(x0 + dx, y, z0 + dz, f"{mat}:{shape}", rot, tex)


def round_cap(x0, z0, y, mat, tex):
    _silo_patterns()
    for layer, yy in ((SILO_CAP, y), (SILO_TOP, y + 1)):
        for (dx, dz), (shape, rot) in layer.items():
            put_air(x0 + dx, yy, z0 + dz)
            b.put(x0 + dx, yy, z0 + dz, f"{mat}:{shape}", rot, tex)


def grain_bin():
    """NE: the squat grain bin in the corner, galvanised; its lid is the lookout, ringed by one more course of its
    round wall as a parapet, open where the steps from the north and east walks arrive."""
    x0, z0, x1, z1 = TOWERS["ne"]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, LOOK + 2):
                put_air(x, y, z)
    round_body(x0, z0, G, DECK, "corrugatedMetalShapes", paint(GALV), fill=False)
    for x in range(x0 + 1, x1):                          # the lid: boards over the grain
        for z in range(z0 + 1, z1):
            b.put(x, DECK, z, WOOD, 0, paint(OLD, top=ROUGH))
    round_body(x0, z0, LOOK, LOOK, "corrugatedMetalShapes", paint(GALV), fill=False,
               skip={(x0, LOOK, 89), (x0, LOOK, 90), (89, LOOK, z0), (90, LOOK, z0)})
    # concrete footing ring
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, C + "cube", 0, paint(CONC))


def tower_round_out():
    log_crib()
    scale_house()
    elevator()
    grain_bin()


# ---- the sawmill shed -----------------------------------------------------------------------------------------------
def sawmill_shed():
    """The sawmill shed in the north wall: red sheet walls to the eaves, its north wall the perimeter's outer line;
    the lumber along that wall carries the walk through the shed as a loft gallery, in at one gable and out at the
    other. Three wide bays open to the log yard on the south."""
    x0, z0, x1, z1 = SHED
    # walls: north (the perimeter's outer line, up to the eaves), the gables, the south front
    for x in range(x0, x1 + 1):
        for y in range(G, SHED_TOP + 1):
            put_air(x, y, z1)
            b.put(x, y, z1, SHEET if y > G else WOOD, 0, paint(RED_M if y > G else BLACK))
            put_air(x, y, z0)
            b.put(x, y, z0, SHEET if y > G else WOOD, 0, paint(RED_M if y > G else BLACK))
    for z in range(z0, z1 + 1):
        for y in range(G, SHED_TOP + 1):
            for x in (x0, x1):
                if (x, z) in SITE.ring and SITE.ring[(x, z)] in (1, 2) and y < WALK:
                    continue                             # the lumber runs on through the gable
                put_air(x, y, z)
                b.put(x, y, z, SHEET if y > G else WOOD, 0, paint(RED_M if y > G else BLACK))
    # the posts at the corners and every five along the long walls, black timber
    for x in list(range(x0, x1 + 1, 5)) + [x1]:
        for z in (z0, z1):
            for y in range(G, SHED_TOP + 1):
                b.put(x, y, z, WOOD, 0, paint(BLACK))
    for z in (z0 + 5, z0 + 10):
        for x in (x0, x1):
            for y in range(G, SHED_TOP + 1):
                if b.name(x, y, z) == SHEET:
                    b.put(x, y, z, WOOD, 0, paint(BLACK))
    SITE.shells.append(((x0, G, z0, x1, SHED_TOP, z1), RED_M, SHEET))
    b.mark_inside(x0 + 1, G, z0 + 1, x1 - 1, SHED_TOP, z1 - 1)
    # inside, the lumber is stacked a third pack deep under the gallery, so the gallery is three lanes wide
    for x in range(x0 + 1, x1):
        tex = pack_paint(x, 89)
        for y in range(G, WALK):
            if y == G + 1:
                d.put_toward(b, x, y, 88, W + "cubeHalf", "north", tex=paint(tex))
            else:
                b.put(x, y, 88, WOOD, 0, paint(tex, top=ROUGH if y == WALK - 1 else tex))
    # the walk's way in and out through the gables
    for x in (x0, x1):
        for z in (89, 90):
            for y in (WALK, WALK + 1, WALK + 2):
                put_air(x, y, z)
            b.mark_inside(x, WALK, z, x, WALK + 2, z)
    # the bays on the south front (three wide, the wall over them on its posts)
    for bx in (61, 71):
        for x in range(bx, bx + 3):
            for y in range(G, G + 4):
                put_air(x, y, z0)
            b.mark_inside(x, G, z0, x, G + 3, z0)
    # a door in the west gable from the filing shop's side of the yard
    SITE.door(x0, G, 79, "commercialDoorV1Grey")
    SITE.keep |= {(x0 - 1, G, 79), (x0 + 1, G, 79)}
    SITE.room("saw floor", "workshop", x0 + 1, z0 + 1, x1 - 1, 87, h=SHED_TOP - G + 1, floor=P["woodfloor"],
              wall=RED_M, ceil=P["wood_ceiling"], lights=0, dress=0.3)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, SHED_TOP + 1, ridge="x", pitch="low",
                 material="corrugatedMetalShapes", tex=paint(GALV), ends="corrugatedMetalShapes", ends_tex=paint(RED_M),
                 inset=1)


# ---- the exchange: the trading hall, the counter, the assay room ----------------------------------------------------
EX = (36, 46, 56, 65)      # the exchange: x0, z0, x1, z1
EX_TOP = G + 4             # its ceiling course; the roof's eaves on it


def exchange():
    """The trading hall in tan siding under a shingle roof, its gable to the square. The counter runs between the
    hall and the quartermaster's booth; the booth is walled on every other side, and its back door opens into the
    assay room, so the cells three out from the desk are walls or the assay room except on the hall side."""
    x0, z0, x1, z1 = EX
    SITE.shell(x0, z0, x1, z1, G - 1, EX_TOP, {"all": TAN, "top": P["tarpaper"]}, mat=WOOD)
    room = dict(h=4)
    SITE.room("hall", "store", 37, 47, 55, 54, floor=P["woodfloor"], wall=P["wainscot_oak"], ceil=P["wood_ceiling"],
              lights=5, dress=0.4, crown=P["crown_oak"], **room)
    SITE.room("booth", "storage", 46, 56, 50, 57, floor=P["woodfloor"], wall=OLD, ceil=P["wood_ceiling"], lights=0,
              dress=0, **room)
    SITE.room("ledger office", "office", 37, 56, 43, 58, floor=P["carpet3"], wall=P["wallpaper2"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.6, crown=WHITE, **room)
    SITE.room("strongroom", "storage", 37, 60, 43, 64, floor=P["steel_floor"], wall=120, ceil=P["reinforced_plate"],
              lights=4, dress=0.3, **room)
    SITE.room("assay room", "lab", 45, 59, 55, 64, floor=P["tile1"], wall=WHITE, ceil=P["drop_ceiling"], lights=3,
              dress=0.2, **room)
    SITE.room("radio room", "office", 52, 56, 55, 57, floor=P["carpet3"], wall=P["wallpaper2"], ceil=P["drop_ceiling"],
              lights=3, dress=0.3, **room)
    # (the ledger office stops at x 43: the wall between it and the booth is two thick, so the assay room's corner
    # at 45, 59 has wall on the diagonal too; a one-thick corner with a room behind it let an NPC squeeze through)
    # the partition west of the counter bay, back into the hall: the booth's west wall runs on to the hall's z 53
    for z in (53, 54):
        for y in range(G, EX_TOP):
            b.put(45, y, z, WOOD, 0, paint(OLD))
    # the counter between the hall and the booth: an oak front, a worn top, open over it
    for x in range(46, 51):
        for y in (G, G + 1, G + 2, G + 3):
            put_air(x, y, 55)
        b.mark_inside(x, G, 55, x, G + 3, 55)
        b.put(x, G, 55, W + "counterBottomFiller", counter_rot("south"), paint(P["oak"], top=ROUGH))
    keep_box(46, 56, 50, 57)                             # the booth's floor: the quartermaster and the supply chest
    keep_box(45, 59, 51, 59)                             # the assay room's front row: where the scientist stands
    keep_box(46, 53, 50, 54)                             # in front of the counter
    # doors: the front double door off the square, the ledger office's, the radio room's, the strongroom's bars,
    # the booth's into the assay room, the assay room's back door to the yard
    for x in (47, 48):
        SITE.door(x, G, z0, "commercialDoorV1Grey")
    SITE.door(41, G, 55, "commercialDoorV1Grey")
    SITE.door(53, G, 55, "commercialDoorV1Grey")
    SITE.door(40, G, 59, "commercialDoorV2Grey")
    SITE.door(48, G, 58, "commercialDoorV1Grey")
    SITE.door(50, G, z1, "commercialDoorV1Grey")
    SITE.keep |= {(47, G, z0 - 1), (48, G, z0 - 1), (47, G, z0 + 1), (48, G, z0 + 1), (41, G, 54), (41, G, 56),
                  (53, G, 54), (53, G, 56), (40, G, 58), (40, G, 60), (50, G, z1 + 1), (50, G, z1 - 1)}
    win = dict(kind="glass", rng_broken=0.06)
    SITE.windows("hall", "south", [2, 4, 16, 18], **win)
    SITE.windows("hall", "west", [1, 3, 5], **win)
    SITE.windows("hall", "east", [1, 3, 5], **win)
    SITE.windows("ledger office", "west", [2], **win)
    SITE.windows("radio room", "east", [1], **win)
    SITE.windows("assay room", "north", [1, 6, 9], rows=(2,), **win)
    for z in (62,):                                      # the strongroom's one window: barred
        b.put(x0, G + 1, z, W + "window01", 1)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 2, z1 + 1, EX_TOP + 1, ridge="z", pitch="low", material="woodShapes",
                 tex=paint(SHINGLE), ends="woodShapes", ends_tex=paint(TAN), inset=1, inside_tex=paint(P["wood_ceiling"]))
    SITE.after_mouldings.append(exchange_detail)


def exchange_inside():
    x0, z0, x1, z1 = EX
    # the hall: the weighing table and a big platform scale, goods on tables, price boards, seats along the wall
    for x, z in ((39, 49), (39, 52)):
        try_put(x, G, z, "officeTable", 0)
    for x, z, n in ((39, 49, "cntStoreProduceBasketApples1"), (40, 49, "cntStoreProduceBasketGourds1"),
                    (39, 52, "cntToolBoxClosedRed"), (40, 52, "cntStoreProduceBasketMelons1")):
        SITE.lay(x, G + 1, z, n)
    for x, z, n in ((42, 47, "palletBrownBoxesTop"), (43, 47, "palletTarpBaseBrown"), (54, 50, "cntBarrelGenericSingle00"),
                    (38, 47, "wineBarrel"), (44, 50, "palletBagFlourBaseMed"), (55, 53, "cntClothesRackRoundShirts")):
        SITE.lay(x, G, z, n)
    for z in (48, 49, 50, 51, 52):
        SITE.back(37, G, z, "cntStoreShelfSingleBottomHardware01" if z % 2 else "cntStoreShelfSingleBottomFood01",
                  "west")
    for x in (53, 54):
        for z in (48, 52):
            SITE.lay(x, G, z, "palletBagFlourBaseFull" if z == 48 else "palletBagCowFeedBaseFull")
    platform_scale(51, 50)
    for z in (49, 51):
        SITE.face(55, G, z, "chairFoldingMetalUnfoldedWhite", "west")
    hang_safe(38, G + 1, 54, "signDinersMenu2m", "north")
    hang_safe(54, G + 1, 54, "signDinersMenu2m", "north")
    hang_safe(37, G + 2, 50, "signBulletinBoard01", "west")
    # the booth: the cash drawer and the ledgers on shelves at either end, the scale on the counter
    SITE.back(46, G, 57, "cntStoreShelfSingleBottomEmpty", "west")
    SITE.back(50, G, 57, "cntStoreShelfSingleBottomEmpty", "east")
    SITE.face(47, G + 1, 55, "cntCashRegister", "north")
    # the ledger office: the clerk's desks, the filing cabinets, the safe door's look without a safe
    desk_safe(38, G, 58, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(38, G + 1, 58, "decoComputerMonitor", "south")
    desk_safe(43, G, 57, "west", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    for z in (56, 57):
        SITE.back(37, G, z, "cntFileCabinetTallClosedGrey", "west")
    # the strongroom: shelves of ledgers and cash boxes, the strong table; bars on the door, no lock, nothing in it
    # worth breaking in for
    for x in (37, 38, 39):
        pt(x, G, 64, W + "cubeHalfBookshelfDouble", "north", tex=paint(OLD))
        pt(x, G + 1, 64, W + "bookcaseQuarterEmpty", "north", tex=paint(OLD))
    for z in (61, 62):
        pt(43, G, z, ST + "cubeHalf", "bottom", tex=paint(P["dark_grey"]))
    try_put(41, G, 63, "officeTable", 0)
    # the radio room
    desk_safe(55, G, 57, "west", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(55, G + 1, 57, "radioHam", "west")
    SITE.back(52, G, 57, "decoServerRackBrown", "west")


def has_front(name):
    try:
        return bool(fronts.front(name))
    except Exception:                            # noqa: BLE001 - no measured front: lay it any way round
        return False


def counter_rot(facing):
    """The turn that shows a counter's front on `facing` (as the relief station's lab benches measured it)."""
    return {"north": 0, "east": 1, "south": 2, "west": 3}[facing]


def platform_scale(x, z):
    """A platform scale: a steel deck on the floor, the beam post at its back with the dial on top."""
    pt(x, G, z, ST + "plate", "bottom", tex=paint(P["metal_base"]))
    for y in (G, G + 1):
        if b.is_air(x, y, z + 1):
            b.put(x, y, z + 1, ST + "pillar25", 0, paint(P["dark_grey"]))
    pt(x, G + 2, z + 1, ST + "plateRound", "south", tex=paint(WHITE))


def bench(x, z, back):
    turn = {"north": 0, "east": 1, "south": 2, "west": 3}[f.OPPOSITE[back]]
    b.put(x, G, z, W + "counterBottomFiller", turn, paint(WHITE, top=P["granite_black"]))


def assay_room():
    """The mill's old assay room, where the faction's scientist works: benches round the walls with the working
    chemistry station, the sample fridges, the sink, the balance; the row along its south wall kept clear."""
    x0, z0, x1, z1 = 45, 59, 55, 64
    for x in (46, 47, 49, 51, 52):
        bench(x, z1, "north")
    SITE.back(48, G, z1, "cntCounterHollowCabinet", "north")
    SITE.back(48, G + 1, z1, "counterMountedSinkCommercial", "north")
    SITE.face(46, G + 1, z1, "decoComputerMonitor", "south")
    SITE.face(51, G + 1, z1, "cntPillCaseClosed", "south")
    SITE.back(47, G + 2, z1, "hoodRangeGreyOffset", "north")
    assert SITE.back(x1, G, 62, "chemistryStation", "east"), "chemistry station"
    SITE.must_reach["chemistry station"] = (x1 - 2, G, 62)
    for z in (62, 63):
        SITE.back(x0, G, z, "cntFridgeStainlessSteel", "west", allow_pair=True)
    for x in range(48, 52):                              # the island bench
        bench(x, 61, "south")
    SITE.face(49, G + 1, 61, "decoLaptop", "north")
    SITE.face(50, G + 1, 61, "cntPillCaseClosed", "north")
    for x in (48, 50):
        SITE.face(x, G, 62, "officeChair01Black", "south")
    hang_safe(x0, G + 1, 60, "signMiscDangerHazard", "west")
    keep_box(x0 + 1, 59, x1 - 1, 60)
    keep_box(53, 61, 54, 63)


def exchange_detail():
    from story import chair_rail
    x0, z0, x1, z1 = EX
    d.course(b, x0, x1, z0, z1, G, strip=P["oak"])
    d.trim_windows(b, x0, x1, z0, z1, G, EX_TOP - 1, material="woodShapes", tex=paint(WHITE))
    chair_rail(SITE, "ledger office")
    # the porch along the front: a plank floor, black posts, a shingle lean-to laid on the posts and the wall
    for x in range(x0, x1 + 1):
        for z in (z0 - 2, z0 - 1):
            b.put(x, G - 1, z, WOOD, 0, paint(OLD, top=ROUGH))
    for x in range(x0, x1 + 1, 4):
        for y in range(G, G + 3):
            if b.is_air(x, y, z0 - 2):
                b.put(x, y, z0 - 2, W + "pillar100", 0, paint(BLACK))
    for x in range(x0, x1 + 1):
        for z in (z0 - 2, z0 - 1):
            if b.is_air(x, G + 3, z):
                d.put_toward(b, x, G + 3, z, W + "plate", "bottom", tex=paint(SHINGLE))
    # the name over the porch: "exchange" on the gable's board
    board_letters("exchange", 44, G + 2, z0 - 1, "south", P["dark_grey"], WHITE)
    # awnings over the side windows (against the wall), benches on the porch
    for x in (40, 52):
        SITE.face(x, G, z0 - 2, "parkBenchA", "south")
    SITE.lay(x0 + 1, G, z0 - 1, "cntBarrelGenericSingle00")


# ---- the market square ----------------------------------------------------------------------------------------------
STALLS = [  # (x, z) of the stall's back-left cell as seen facing out, facing, kind, awning paint
    (30, 26, "east", "food"), (30, 31, "east", "tools"), (30, 36, "east", "clothes"),
    (62, 26, "west", "scrap"), (62, 31, "west", "fuel"), (62, 36, "west", "grain"),
    (36, 40, "south", "food2"), (54, 40, "south", "hardware"),
    (40, 24, "north", "grain"), (57, 24, "north", "food"),
]


def stall(x, z, facing, kind, n):
    """A market stall four wide and three deep: black posts at the corners, a striped canvas roof laid on their heads
    with a scalloped edge, the counter in front between the posts, the trader's goods at the back with the chalk
    price board."""
    fx, fz = f.STEP[facing]
    lx, lz = -fz, fx                                     # along the front, to the stall's left as you face it... any
    back = f.OPPOSITE[facing]
    cells = {}
    for a in range(4):
        for dd in range(3):                              # 0 back row, 1 the trader, 2 the counter
            cells[(a, dd)] = (x + lx * a + fx * dd, z + lz * a + fz * dd)
    tex = paint(AWNINGS[n % 3])
    for (a, dd), (cx, cz) in cells.items():
        put_air(cx, G, cz)
        if a in (0, 3) and dd in (0, 2):
            for y in range(G, G + 3):
                b.put(cx, y, cz, W + "pillar100", 0, paint(BLACK))
    for (a, dd), (cx, cz) in cells.items():
        d.put_toward(b, cx, G + 3, cz, M + "plate", "bottom", tex=tex)
    for a in range(4):                                   # the scalloped front edge
        cx, cz = x + lx * a + fx * 3, z + lz * a + fz * 3
        pt(cx, G + 2, cz, M + "awningTip", facing, tex=tex)
    for a in (1, 2):                                     # the counter
        cx, cz = cells[(a, 2)]
        b.put(cx, G, cz, W + "counterBottomFiller", counter_rot(facing),
              paint(OLD, top=ROUGH))
    # the chalk price board: a strip hung under the roof between the back posts, the price on it facing the counter
    # (read left to right from the front: along a, the board's two cells)
    price = ["12", "25", "40", "8", "36", "50", "7", "19"][n % 8]
    for j, a in enumerate((1, 2)):
        bx, bz = cells[(a, 0)]
        b.put(bx, G + 2, bz, WOOD, 0, paint(OLD, **{facing: CHALK}))
        if j < len(price):
            d.put_facing(b, bx + fx, G + 2, bz + fz, M + "signNumber_" + price[j], facing, tex=paint(WHITE))
    # the trader's goods: the back row and the counter
    back_goods, on_counter = {
        "food": (["palletBagFlourBaseFull", "cntBarrelGenericSingle00"],
                 ["cntStoreProduceBasketApples1", "cntStoreProduceBasketMelons1"]),
        "food2": (["palletBagFlourBaseMed", "wineBarrel"], ["cntStoreProduceBasketLettuce1", "cntStoreProduceBasketGourds1"]),
        "tools": (["cntRollingToolBoxRandomLootHelperRed", "tableSaw"], ["cntToolBoxClosedRed", None]),
        "hardware": (["cntToolBoxClosedGrey", "palletBricksBase"], ["cntToolBoxOpenYellow", None]),
        "clothes": (["cntClothesRackRoundShirts", "cntClothesRackRoundPants"], [None, "cntClothesPileFloor01"]),
        "scrap": (["scrapMetalPile", "decoCarTireStack"], ["decoCarWheelFlat", None]),
        "fuel": (["cntBarrelGasSingle00", "cntBarrelOilSingle00"], [None, None]),
        "grain": (["palletBagCowFeedBaseFull", "palletBagFlourBaseFull"], [None, None]),
    }[kind]
    for a, name in zip((1, 2), back_goods):
        gx, gz = cells[(a, 0)]
        if name == "scrapMetalPile":
            b.put(gx, G, gz, name, random.Random(f"scrap{n}").randrange(4))
        elif has_front(name):
            SITE.face(gx, G, gz, name, facing) or SITE.lay(gx, G, gz, name)
        else:
            SITE.lay(gx, G, gz, name)
    for a, name in zip((1, 2), on_counter):
        if name:
            cx, cz = cells[(a, 2)]
            SITE.lay(cx, G + 1, cz, name)
    # keep the trader's row and the front clear
    for a in (1, 2):
        SITE.keep.add((*cells[(a, 1)][:1], G, cells[(a, 1)][1]))
        cx, cz = cells[(a, 2)]
        SITE.keep.add((cx + fx, G, cz + fz))
    SITE.stalls = getattr(SITE, "stalls", []) + [cells]


def market():
    for n, (x, z, facing, kind) in enumerate(STALLS):
        stall(x, z, facing, kind, n)
    # the well in the middle of the square, benches round it
    out = b.stamp("part_well_01", 46, G, 30, turns=0, replace=False)
    if not out.get("placed"):
        FAILED.append(("well", out.get("warning", ""), ""))
    for xx in range(44, 52):
        for zz in range(28, 38):
            for y in range(G, G + 5):
                n = b.name(xx, y, zz)
                if n == "woodHatch":
                    b.put(xx, y, zz, "air")
                    d.put_toward(b, xx, y, zz, W + "plate", "bottom", tex=paint(OLD))
    for x, z, toward in ((43, 32, "east"), (43, 34, "east"), (52, 32, "west"), (52, 34, "west")):
        SITE.face(x, G, z, "parkBenchA", toward)
    # platform scales and the grain merchant's sacks
    platform_scale(57, 37)
    platform_scale(38, 29)
    # crates and barrels about the square, a hand cart, the water barrel
    for x, z, n in ((42, 25, "cntBarrelGenericSingle00"), (52, 26, "cntBarrelGenericSingle45"), (52, 27, "cntBarrelPlasticSingle00"),
                    (41, 39, "palletBrownBoxesTop"), (58, 41, "palletTarpBaseBrown"), (35, 24, "cntUtilityCartFull"),
                    (59, 27, "cntBarrelPlasticSingle00"), (29, 42, "palletBrownBoxesTopSmall")):
        SITE.lay(x, G, z, n)
    keep_box(44, 23, 51, 29)
    keep_box(42, 30, 43, 37)
    keep_box(52, 30, 53, 37)
    keep_box(44, 38, 51, 45)


# ---- the grist mill, the race, the silos -----------------------------------------------------------------------------
MILL = (13, 62, 30, 77)
MILL_TOP = G + 5


def grist_mill():
    """The stone grist mill: one tall room with the two pairs of millstones on their timber hursts, flour and feed
    in sacks, the grain chute from the silos; a shingle roof; the old wheel on its west wall in the dry race."""
    x0, z0, x1, z1 = MILL
    SITE.shell(x0, z0, x1, z1, G - 1, MILL_TOP, {"all": STONE, "top": P["tarpaper"]}, mat="cobblestoneShapes:cube")
    SITE.room("millstone floor", "workshop", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=MILL_TOP - G, floor=P["woodfloor"],
              wall=STONE, ceil=P["wood_ceiling"], lights=0, dress=0.5)
    for x in (21, 22):
        SITE.door(x, G, z0, "commercialDoorV1Grey")
    SITE.door(x1, G, 70, "commercialDoorV1Grey")
    SITE.keep |= {(21, G, z0 - 1), (22, G, z0 - 1), (21, G, z0 + 1), (22, G, z0 + 1), (x1 + 1, G, 70), (x1 - 1, G, 70)}
    win = dict(kind="glass", rng_broken=0.15)
    SITE.windows("millstone floor", "south", [2, 5, 11, 14], rows=(1, 2), **win)
    SITE.windows("millstone floor", "north", [3, 8, 13], rows=(2,), **win)
    SITE.windows("millstone floor", "east", [2, 10], rows=(1, 2), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, MILL_TOP + 1, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(WOOD_SHINGLE), ends="woodShapes", ends_tex=paint(OLD), inset=1,
                 inside_tex=paint(P["wood_ceiling"]))


def millstones(cx, cz):
    """A pair of millstones on a timber hurst: the frame (3 x 3, one high), the bed stone and the runner stone as
    round half-height discs, the wooden tun round them, the hopper's post."""
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            b.put(cx + dx, G, cz + dz, WOOD, 0, paint(OLD))
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            ex = "west" if dx < 0 else "east" if dx > 0 else None
            ez = "south" if dz < 0 else "north" if dz > 0 else None
            if ex and ez:
                pt(cx + dx, G + 1, cz + dz, C + "cubeHalf3mCorner", f.OPPOSITE[ex], f.OPPOSITE[ez], "bottom",
                   tex=paint(P["grey"]))
            elif ex or ez:
                pt(cx + dx, G + 1, cz + dz, C + "cubeHalf3mCenter", "bottom", tex=paint(P["grey"]))
            else:
                pt(cx + dx, G + 1, cz + dz, C + "cubeHalf", "bottom", tex=paint(P["grey"]))


def grist_mill_inside():
    x0, z0, x1, z1 = MILL
    millstones(17, 71)
    millstones(24, 71)
    for x in (16, 18, 23, 25):
        pt(x, G, 68, W + "cubeHalf", "bottom", tex=paint(OLD))
    # flour and feed in sacks along the walls, a sack truck, the scale
    for x in range(x0 + 1, x0 + 6):
        SITE.lay(x, G, z1 - 1, "palletBagFlourBaseFull")
    for z in (64, 65, 66):
        SITE.lay(x1 - 1, G, z, "palletBagCowFeedBaseFull")
    SITE.lay(x1 - 1, G, 74, "palletBagFlourBaseMed")
    platform_scale(27, 64)
    # the grain chute coming in through the north wall from the silos
    for z in range(z1 - 3, z1):
        b.put(20, G + 4, z, ST + "pipeStraight", rot_axis("z"), paint(RUST))
    hang_safe(x0 + 1, G + 2, 67, "signBulletinBoard02", "west")
    keep_box(19, 63, 22, 69)
    keep_box(14, 67, 28, 67)
    SITE.must_reach["millstones"] = (20, G, 71)


def race_and_wheel():
    """The dry mill race along the mill's west wall, stone-sided, and the old wheel standing in it on its axle."""
    x0, z0, x1, z1 = MILL
    for z in range(z0, z1 + 1):
        for x in (8, 9, 10, 11):
            if x in (8, 11):
                b.put(x, G - 1, z, "cobblestoneShapes:cube", 0, paint(STONE))
            else:
                b.put(x, G - 1, z, "air")
                b.put(x, G - 2, z, "cobblestoneShapes:cube", 0, paint(STONE, top=P["concrete"]))
        b.put(12, G - 1, z, "cobblestoneShapes:cube", 0, paint(STONE))
    for x in (9, 10):                                    # the race runs out under the wall at either end
        for z in (z0 - 1, z1 + 1):
            b.put(x, G - 1, z, "cobblestoneShapes:cube", 0, paint(STONE))
    # the wheel: the round ring turned on its side in the y-z plane, its axle into the mill wall
    _silo_patterns()
    tip = None
    for r in range(24):
        m = shapes.ROT[r]
        if tuple(m @ np.array([1, 0, 0])) == (0, 1, 0) and tuple(m @ np.array([0, 0, 1])) == (0, 0, 1):
            tip = m
    assert tip is not None
    cy, cz = G + 1, 70                                   # the hub: one over the ground, in the race at x 9-10
    wx = 10
    for (dx, dz), (shape, rot) in SILO_RING.items():
        if shape == "cube":
            continue
        ox, oy, oz = (int(v) for v in tip @ np.array([dx - 2, 0, dz - 2]))
        r2 = shapes._INDEX[(tip @ shapes.ROT[rot]).tobytes()]
        y = cy + oy
        put_air(wx, y, cz + oz)
        b.put(wx, y, cz + oz, f"woodShapes:{shape}", r2, paint(OLD))
    b.put(wx, cy, cz, "woodLogPillar100", rot_axis("x"))
    b.put(11, cy, cz, "woodLogPillar100", rot_axis("x"))
    b.put(12, cy, cz, "woodLogPillar100", rot_axis("x")) if b.is_air(12, cy, cz) else None
    for dy in (-1, 1):
        put_air(wx, cy + dy, cz)
        b.put(wx, cy + dy, cz, W + "pillar50", 0, paint(OLD))
    for dz in (-1, 1):
        put_air(wx, cy, cz + dz)
        b.put(wx, cy, cz + dz, W + "pillar50", rot_axis("z"), paint(OLD))
    SITE.wheel = (wx, cy, cz)


def silos():
    """Two tall silos behind the mill, a concrete stave one and a steel one, each with its cap."""
    for x0, mat, tex in ((14, "concreteShapes", paint(P["white"])), (20, "corrugatedMetalShapes", paint(GALV))):
        z0 = 80
        round_body(x0, z0, G, G + 11, mat, tex, fill=False)
        round_cap(x0, z0, G + 12, mat, tex)
        for x in range(x0, x0 + 5):
            for z in range(z0, z0 + 5):
                b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
        for y in range(G, G + 12):                       # the ladder cage up the south side
            pt(x0 + 2, y, z0 - 1, M + "ladderRails", "north", tex=paint(GREY))


# ---- the sawmill inside, the log yard ------------------------------------------------------------------------------
def sawmill_inside():
    x0, z0, x1, z1 = SHED
    log = "woodLogPillar100"
    # the log deck at the east end: logs lying side by side across the deck, a second layer on part of it
    for x in range(71, 79):
        for z in range(79, 87):
            b.put(x, G, z, log, rot_axis("z")) if x % 1 == 0 and z == 79 else None
    for x in range(71, 79):
        b.put(x, G - 1, 83, C + "cube", 0, paint(CONC))
    for x in range(71, 79):
        for z in range(80, 87):
            if x % 2 == 0 or z in (80, 86):
                continue
    for z in (80, 81, 82, 84, 85, 86):                    # logs along x, one deck high, rolled toward the carriage
        for x in range(72, 79):
            b.put(x, G, z, log, rot_axis("x"))
    for z in (81, 82, 85):
        for x in range(73, 78):
            b.put(x, G + 1, z, log, rot_axis("x"))
    for x in range(71, 79):
        if b.name(x, G, 79) == log:
            b.put(x, G, 79, "air")
    # the carriage track along the saw floor, the carriage with a log dogged on it, the head saw
    for x in range(53, 71):                              # the carriage's rails: 82's north edge, 84's south edge
        for z, lo, hi in ((82, (0, 0, 0.8), (1, 0.2, 1)), (84, (0, 0, 0), (1, 0.2, 0.2))):
            if b.is_air(x, G, z):
                b.put(x, G, z, ST + "iBeamSmall", rot_box(ST + "iBeamSmall", lo, hi), paint(RUST))
    for x in (60, 61, 62):
        pt(x, G, 83, ST + "cubeHalf", "bottom", tex=paint(P["dark_grey"]))
    for x in (60, 61, 62):
        put_air(x, G + 1, 83)
        b.put(x, G + 1, 83, log, rot_axis("x"))
    for z in (80, 86):                                   # the head rig's frame and the blade between
        for y in range(G, G + 4):
            b.put(65, y, z, ST + "pillar100", 0, paint(GREY))
    for z in range(80, 87):
        b.put(65, G + 4, z, ST + "iBeamCentered", rot_axis("z"), paint(GREY))
    for y in (G, G + 1):
        for z in (83,):
            put_air(65, y, z)
            b.put(65, y, z, ST + "plateRound", 8, paint(P["metal_base"]))       # the blade, on edge
    pt(65, G + 2, 83, ST + "cubeHalf", "top", tex=paint(YELLOW))       # the blade guard
    # the green chain and rollers out of the saw toward the edger, sawdust about
    for x in range(53, 60):
        pt(x, G, 86, ST + "pillar25", tex=paint(RUST)) if x % 2 else None
    try_put(56, G, 86, "tableSaw", prop_rot("south"))
    for x, z, s in ((63, 81, "woodDebris01"), (66, 85, "woodDebris02"), (58, 81, "woodDebris03"), (68, 87, "woodDebris01")):
        pt(x, G, z, W + s, "bottom", tex=paint(0))
    # the filing shop at the west end: the working stations the garrison's side can use
    for name, xs in (("workbench", (52, 53)), ("forge", (56, 57))):
        assert any(SITE.back(x, G, z0 + 1, name, "south") for x in xs), name
    SITE.must_reach["workbench"] = (52, G, z0 + 3)
    SITE.must_reach["forge"] = (56, G, z0 + 3)
    SITE.face(59, G, z0 + 1, "cementMixer", "north")
    SITE.must_reach["cement mixer"] = (59, G, z0 + 3)
    SITE.back(x0 + 1, G, 81, "cntRollingToolBoxRandomLootHelperRed", "west")
    if all(b.is_air(x0 + 1, G, z) for z in (84, 85, 86)):
        b.put(x0 + 1, G, 84, "woodPlanksStack", 0)
    keep_box(x0 + 1, z0 + 2, x1 - 1, z0 + 3)
    keep_box(53, 85, 70, 85)
    # wall lamps on the posts inside
    for x in (55, 65, 75):
        if b.is_air(x, G + 3, z0 + 1):
            if SITE.back(x, G + 3, z0 + 1, "lightWallGooseneckBlack", "south"):
                b.light_on(x, G + 3, z0 + 1)


def log_yard():
    """South of the shed: the log yard, logs stacked in decks on skids, a loader and a cut-off pile."""
    log = "woodLogPillar100"
    for x0, z0, n, h in ((56, 66, 9, 3), (56, 71, 7, 2), (70, 66, 10, 3), (72, 71, 8, 2)):
        for level in range(h):
            for z in range(z0 + level, z0 + 3 - level):
                for x in range(x0 + level, x0 + n - level):
                    if b.is_air(x, G + level, z):
                        b.put(x, G + level, z, log, rot_axis("x"))
    SITE.lay(66, G, 72, "forkliftYellow")
    for x in range(52, 87):
        for z in range(63, 76):
            if b.name(x, G - 1, z) == "terrGravel":
                b.put(x, G - 1, z, "terrDirt")


# ---- the warehouse, the caravan yard, the fuel point ---------------------------------------------------------------
WH = (9, 32, 26, 56)


def warehouse():
    x0, z0, x1, z1 = WH
    SITE.shell(x0, z0, x1, z1, G - 1, G + 5, {"all": 140, "top": P["tarpaper"]}, mat=SHEET)
    SITE.room("warehouse", "warehouse", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=5, floor=P["concrete"], wall=140,
              ceil=P["wood_ceiling"], lights=6, dress=0.5)
    for z in range(z0, z1 + 1, 4):
        for y in range(G, G + 6):
            for x in (x0, x1):
                b.put(x, y, z, WOOD, 0, paint(BLACK))
    for zz in (39, 47):                                  # the loading doors on the east side, onto the dock
        for z in range(zz, zz + 3):
            for y in range(G, G + 3):
                put_air(x1, y, z)
            b.mark_inside(x1, G, z, x1, G + 2, z)
    SITE.door(17, G, z0, "commercialDoorV1Grey")
    SITE.keep |= {(17, G, z0 - 1), (17, G, z0 + 1)}
    SITE.windows("warehouse", "west", [3, 9, 15, 21], rows=(3,), kind="steel", rng_broken=0.1)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 6, ridge="z", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(RUST), ends="corrugatedMetalShapes", ends_tex=paint(140), inset=1)
    # the dock: raised concrete along the east side, steps at its ends
    for z in range(36, 54):
        b.put(x1 + 1, G, z, C + "cube", 0, paint(CONC, top=P["tread"] if z in (36, 53) else CONC))
        b.put(x1 + 2, G, z, C + "cube", 0, paint(CONC))
    for x in (x1 + 1, x1 + 2):
        pf(x, G, 35, C + "ramp", "south", tex=paint(CONC))
        pf(x, G, 54, C + "ramp", "north", tex=paint(CONC))
    keep_box(x1 + 1, 35, x1 + 3, 54, y=G + 1)


def warehouse_inside():
    x0, z0, x1, z1 = WH
    pieces = ["palletBrownBoxesBase", "palletTarpBaseBrown", "palletBagFlourBaseFull", "palletBrownBoxesTop",
              "palletBricksBase", "palletBagCowFeedBaseFull"]
    r = random.Random(SITE.base + "wh")
    for z in range(z0 + 2, z1 - 1):
        if z % 4 == 0:
            continue
        for x in (x0 + 1, x0 + 2, x0 + 6, x0 + 7, x0 + 11, x0 + 12):
            if r.random() < 0.8:
                SITE.lay(x, G, z, r.choice(pieces))
    SITE.lay(x1 - 2, G, 44, "forkliftYellow")
    keep_box(x0 + 3, z0 + 1, x0 + 5, z1 - 1)
    keep_box(x0 + 8, z0 + 1, x0 + 10, z1 - 1)
    keep_box(x0 + 13, z0 + 1, x1 - 1, z1 - 1)


def caravan_yard():
    """The caravan yard by the west wall: covered wagons, the traders' trucks, hay for the teams, a hitching rail."""
    put_vehicle(10, G, 13, "decoWildWestWagon", "east")
    put_vehicle(17, G, 14, "decoWildWestWagon", "east")
    put_vehicle(12, G, 25, "cntBoxTruckWhite", "east")
    put_vehicle(20, G, 26, "cntPickupTruck01White", "east")
    for x, z in ((24, 12), (24, 14), (26, 12)):
        SITE.lay(x, G, z, "hayBaleSquare")
    SITE.lay(26, G, 16, "hayBaleRound")
    for x in (9, 15):
        for y in (G, G + 1):
            b.put(x, y, 18, W + "pillar100", 0, paint(BLACK)) if b.is_air(x, y, 18) else None
    for x in range(10, 15):
        if b.is_air(x, G + 1, 18):
            b.put(x, G + 1, 18, W + "pillar25", rot_axis("x"), paint(OLD))
    keep_box(19, 11, 22, 16)


def fuel_point():
    """The fuel point east of the scale house: two pumps on an island, the tank on its cradle, drums."""
    for x in range(62, 69):
        for z in range(12, 18):
            b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
    for x in (64, 66):
        b.put(x, G - 1, 15, C + "cube", 0, paint(CONC, top=YELLOW))
        SITE.face(x, G, 15, "cntGasPumpFull", "north")
    for x, z in ((62, 12), (63, 12), (62, 13)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    keep_box(63, 16, 68, 18)


# ---- the tavern, the bunkhouse, the washroom --------------------------------------------------------------------------
TAV = (70, 24, 86, 40)
BUNK = (70, 44, 86, 58)
WASH = (59, 47, 67, 56)


def tavern():
    x0, z0, x1, z1 = TAV
    SITE.shell(x0, z0, x1, z1, G - 1, G + 4, {"all": GREEN_S, "top": P["tarpaper"]}, mat=WOOD)
    SITE.room("taproom", "break", x0 + 1, z0 + 1, x1 - 1, 34, floor=P["woodfloor"], wall=P["wainscot_oak"],
              ceil=P["wood_ceiling"], lights=5, dress=0.6, crown=P["crown_oak"], h=4)
    SITE.room("kitchen", "kitchen", x0 + 1, 36, 79, z1 - 1, floor=P["tile2"], wall=P["tile5"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.5, h=4)
    SITE.room("larder", "storage", 81, 36, x1 - 1, z1 - 1, floor=P["concrete"], wall=OLD, ceil=P["wood_ceiling"],
              lights=4, dress=0.4, h=4)
    for z in (29, 30):
        SITE.door(x0, G, z, "commercialDoorV1Grey")
    SITE.door(75, G, 35, "commercialDoorV1Grey")
    SITE.door(82, G, 35, "commercialDoorV1Grey")
    SITE.door(77, G, z0, "commercialDoorV1Grey")
    SITE.keep |= {(x0 - 1, G, 29), (x0 - 1, G, 30), (x0 + 1, G, 29), (x0 + 1, G, 30), (75, G, 34), (75, G, 36),
                  (82, G, 34), (82, G, 36), (77, G, z0 - 1), (77, G, z0 + 1)}
    win = dict(kind="glass", rng_broken=0.1)
    SITE.windows("taproom", "west", [2, 7], **win)
    SITE.windows("taproom", "south", [3, 10, 13], **win)
    SITE.windows("taproom", "east", [2, 5, 8], **win)
    SITE.windows("kitchen", "north", [1, 3], rows=(2,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 5, ridge="z", pitch="low", material="woodShapes",
                 tex=paint(55), ends="woodShapes", ends_tex=paint(GREEN_S), inset=1, inside_tex=paint(P["wood_ceiling"]))
    SITE.after_mouldings.append(tavern_detail)


def tavern_inside():
    x0, z0, x1, z1 = TAV
    # the bar along the east wall, stools before it, the back bar
    for z in range(26, 33):
        b.put(83, G, z, W + "counterBottomFiller", counter_rot("west"),
              paint(P["oak"], top=P["granite_black"]))
        if z % 2:
            SITE.face(82, G, z, "barStoolBrown", "east")
    for z in (26, 28, 30, 32):
        SITE.back(85, G, z, "cntCabinetBottom", "east")
    SITE.face(83, G + 1, 27, "cntCashRegister", "west")
    for z in (33, 34):
        SITE.back(85, G, z, "wineBarrel", "east")
    keep_box(84, 26, 84, 32)
    # tables with chairs
    for x, z in ((73, 27), (73, 32), (78, 27), (78, 32)):
        try_put(x, G, z, "diningTable01", 0)
        for cz, toward in ((z - 1, "north"), (z + 1, "south")):
            SITE.face(x, G, cz, "woodChair1",
                      toward)
            SITE.face(x + 1, G, cz, "woodChair1",
                      toward)
    keep_box(71, 29, 81, 30)
    keep_box(75, 25, 76, 34)
    # the kitchen: the stove, the counter, the sink; the larder's sacks and barrels
    SITE.back(72, G, 39, "cntWoodBurningStove", "north")
    SITE.back(74, G, 39, "cntCabinetBottom", "north")
    SITE.back(75, G, 39, "cntCounterHollowCabinet", "north")
    SITE.back(75, G + 1, 39, "counterMountedSinkCommercial", "north")
    SITE.back(77, G, 39, "cntFridgeStainlessSteel", "north")
    try_put(73, G, 37, "officeTable", 0)
    for x in (82, 83, 84):
        SITE.lay(x, G, 39, "palletBagFlourBaseFull")
    SITE.lay(85, G, 37, "wineBarrel")
    keep_box(72, 36, 78, 36)
    hang_safe(x0 + 1, G + 1, 33, "signDinersMenu2m", "west")


def tavern_detail():
    x0, z0, x1, z1 = TAV
    d.course(b, x0, x1, z0, z1, G, strip=OLD)
    d.trim_windows(b, x0, x1, z0, z1, G, G + 3, material="woodShapes", tex=paint(WHITE))
    for z in (27, 32):                                   # awnings over the front windows, on the wall
        for zz in (z - 1, z, z + 1):
            if b.is_air(x0 - 1, G + 3, zz) and not b.is_air(x0, G + 3, zz):
                SITE.back(x0 - 1, G + 3, zz, "awningStraightGreen", "east")


def bunkhouse():
    x0, z0, x1, z1 = BUNK
    SITE.shell(x0, z0, x1, z1, G - 1, G + 4, {"all": WHITE_S, "top": P["tarpaper"]}, mat=WOOD)
    SITE.room("bunk room", "bedroom", x0 + 1, z0 + 1, x1 - 1, 52, floor=P["woodfloor"], wall=P["plywood"],
              ceil=P["wood_ceiling"], lights=5, dress=0.6, h=4)
    SITE.room("common room", "break", x0 + 1, 54, x1 - 1, z1 - 1, floor=P["woodfloor"], wall=P["plywood"],
              ceil=P["wood_ceiling"], lights=5, dress=0.6, h=4)
    SITE.door(x0, G, 49, "commercialDoorV1Grey")
    SITE.door(x0, G, 56, "commercialDoorV1Grey")
    SITE.door(78, G, 53, "commercialDoorV1Grey")
    SITE.keep |= {(x0 - 1, G, 49), (x0 + 1, G, 49), (x0 - 1, G, 56), (x0 + 1, G, 56), (78, G, 52), (78, G, 54)}
    win = dict(kind="glass", rng_broken=0.12)
    SITE.windows("bunk room", "east", [1, 4, 7], **win)
    SITE.windows("bunk room", "south", [3, 7, 11], **win)
    SITE.windows("common room", "north", [2, 6, 10], **win)
    SITE.windows("common room", "east", [1], **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 5, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(SHINGLE), ends="woodShapes", ends_tex=paint(WHITE_S), inset=1,
                 inside_tex=paint(P["wood_ceiling"]))


def bed_head_at(hx, hz, name, side):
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


def bunkhouse_inside():
    x0, z0, x1, z1 = BUNK
    for x in range(72, 86, 2):
        if x in (78,):
            continue
        bed_head_at(x, 45, "bunkBedMade" if x % 4 else "bunkBedMessy", "south")
    for x in (72, 74, 80, 82, 84):
        bed_head_at(x, 52, "bunkBedMessy" if x % 4 else "bunkBedMade", "north")
    keep_box(71, 47, 85, 50)
    keep_box(77, 51, 79, 52)
    # the common room: a table, the stove, lockers
    try_put(74, G, 56, "diningTable01", 0)
    for x in (74, 75):
        SITE.face(x, G, 55, "chairFoldingMetalUnfoldedWhite", "north")
        SITE.face(x, G, 57, "chairFoldingMetalUnfoldedWhite", "south")
    SITE.back(85, G, 57, "cntWoodBurningStove", "east")
    for x in (82, 83):
        SITE.back(x, G, 57, "cntLockersTallClosed", "north")
    keep_box(71, 55, 72, 57)
    keep_box(77, 54, 79, 57)


def washroom():
    x0, z0, x1, z1 = WASH
    SITE.shell(x0, z0, x1, z1, G - 1, G + 4, {"all": OLD, "top": P["tarpaper"]}, mat=WOOD)
    SITE.room("washroom", "bath", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=4, floor=P["tile1"], wall=P["tile5"],
              ceil=P["drywall_ceiling"], lights=4, dress=0)
    SITE.door(63, G, z0, "commercialDoorV1Grey")
    SITE.keep |= {(63, G, z0 - 1), (63, G, z0 + 1)}
    SITE.windows("washroom", "west", [2, 6], rows=(2,), kind="glass", rng_broken=0.05)
    SITE.windows("washroom", "east", [2, 6], rows=(2,), kind="glass", rng_broken=0.05)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, G + 5, ridge="z", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(GALV), ends="woodShapes", ends_tex=paint(OLD), inset=1, inside_tex=paint(P["wood_ceiling"]))


def washroom_inside():
    x0, z0, x1, z1 = WASH
    try:
        f.stall_row(b, x0 + 2, G, z1 - 1, back="north", count=3)
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("stalls", (x0, z1), str(e)[:150]))
    for z in (z0 + 2, z0 + 3, z0 + 4):
        SITE.back(x0 + 1, G, z, "pedestalSink", "west", allow_pair=True)
    SITE.back(x0 + 1, G + 1, z0 + 3, "cntMedicineCabinetClosed", "west")
    for z in (z0 + 2, z0 + 3):
        SITE.back(x1 - 1, G + 2, z, "showerHead", "east")


# ---- outside the gate, the walls' foot, the yard ---------------------------------------------------------------------
def approach():
    """Outside: the "MILL MARKET" board, "FAIR WEIGHT - FAIR PRICE" painted on the wall, trucks and a wagon waiting
    their turn on the scale, the weighbridge on the drive inside the gate."""
    sign_board("mill market", 22, 2, G + 2, "south", bg=P["red"], ink=WHITE)
    board_letters("fair weight - fair price", 62, G + 2, WZ0 - 1, "south", WHITE, P["dark_grey"])
    put_vehicle(56, G, 2, "cntPickupTruck01White", "west")
    put_vehicle(36, G, 4, "decoWildWestWagon", "east")
    SITE.lay(40, G, 2, "hayBaleSquare")
    # the weighbridge: a steel deck flush with the drive, kerbed, its pit edge in yellow
    for x in range(45, 51):
        for z in range(11, 19):
            edge = x in (45, 50) or z in (11, 18)
            b.put(x, G - 1, z, ST + "cube", 0, paint(P["metal_base"], top=YELLOW if edge else P["tread"]))
    keep_box(44, 0, 51, 22)


def wall_foot():
    """At the wall's foot inside: plank stacks, woodpiles and the odd bundle of boards waiting to go up."""
    r = random.Random(SITE.base + "foot")
    spots = []
    for (x, z), k in SITE.ring.items():
        if k != 2 or in_tower(x, z, 1):
            continue
        side = outward(x, z)
        ox, oz = f.STEP[f.OPPOSITE[side]]
        cx, cz = x + ox, z + oz
        if b.inb(cx, G, cz) and b.is_air(cx, G, cz) and (cx, G, cz) not in SITE.keep and \
                b.name(cx, G - 1, cz).startswith("terr"):
            spots.append((cx, cz, side))
    r.shuffle(spots)
    n = 0
    for cx, cz, side in spots:
        if n >= 22:
            break
        if not b.is_air(cx, G, cz):                      # a plank stack laid along the wall took it
            continue
        name = r.choice(["modularFireWoodStackA", "modularFireWoodStackB", "modularFireWoodStackC", "woodPlanksStack"])
        if name == "woodPlanksStack":
            rot = 1 if side in ("north", "south") else 0
            cells = [(cx, G, cz)] + b.other_cells(cx, G, cz, name, rot)
            if all(b.inb(*c) and b.is_air(*c) and c not in SITE.keep for c in cells):
                b.put(cx, G, cz, name, rot)
                n += 1
        elif SITE.back(cx, G, cz, name, side):
            n += 1


def yard():
    # lamp posts along the cross road and the square
    for x, z in ((30, 21), (60, 21), (40, 43), (58, 43)):
        b.stamp("part_streetlight", x, G, z, replace=True)


def shed_walk_keep():
    for x in range(SHED[0], SHED[2] + 1):
        for z in (88, 89, 90):
            SITE.keep.add((x, WALK, z))


def shed_rail():
    """The gallery's rail along its edge over the saw floor."""
    for x in range(SHED[0] + 1, SHED[2]):
        if b.is_air(x, WALK, 88):
            name = W + "railing"
            b.put(x, WALK, 88, name, shapes.rot_edges(name, {"south"}), paint(ROUGH))


# ---- detail: outside trim, small parts, wear (after the mouldings) -----------------------------------------------------
def thin_walls(box, mat, ylo, yhi):
    """Sheet walls are sheet: each plain wall cube of `mat` with open air on one side becomes a half block on that
    side (the sheet on the outer half of its framing), its paint kept."""
    x0, z0, x1, z1 = box
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if not (x in (x0, x1) or z in (z0, z1)):
                continue
            for y in range(ylo, yhi + 1):
                if b.name(x, y, z) != mat + "cube" or b.rot(x, y, z):
                    continue
                out = [s for s, (dx, dz) in f.STEP.items() if b.inb(x + dx, y, z + dz) and b.is_air(x + dx, y, z + dz)
                       and not b.inside[z + dz, y, x + dx]]
                if len(out) != 1:
                    continue
                tex = int(b.textures[z, y, x]) & 0xFF
                face = f.FACE_OF[out[0]] if hasattr(f, "FACE_OF") else None
                old = int(b.textures[z, y, x])
                outer = (old >> (8 * ("top", "bottom", "north", "west", "south", "east").index(out[0]))) & 0xFF
                b.put(x, y, z, "air")
                d.put_toward(b, x, y, z, mat + "cubeHalf", out[0], tex=paint(outer or tex))


def door_trim(x, y, z, face, tex=0, material=W, top=False):
    """Trim boards up both jambs of the door at (x, y, z) on the `face` side of its wall, a head board over it."""
    dx, dz = f.STEP[face]
    sides = ("east", "west") if face in ("north", "south") else ("north", "south")
    for side in sides:
        sx, sz = f.STEP[side]
        jx, jz = x + dx - sx, z + dz - sz
        for yy in (y, y + 1):
            pt(jx, yy, jz, material + "doorTrim1m", f.OPPOSITE[face], side, tex=tex)
    if top:
        pt(x + dx, y + 2, z + dz, material + "doorTrimTop", f.OPPOSITE[face], tex=tex)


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


def downpipe(x, z, top, tex):
    for y in range(G, top):
        if b.is_air(x, y, z):
            b.put(x, y, z, ST + "pipeThin", 8, paint(tex))
    if b.is_air(x, top, z):
        try:
            b.put(x, top, z, ST + "pipeThinCornerDown", rot_box(ST + "pipeThinCornerDown", (0, 0, 0.34), (0.66, None, 0.66)),
                  paint(tex))
        except shapes.UnknownShape:
            pass


def buildings_outside():
    """Courses, window trim, door trim, downpipes and brackets on the buildings; the sheet walls thinned."""
    thin_walls(SHED, M, G + 1, SHED_TOP - 1)
    thin_walls(WH, M, G + 1, G + 4)
    thin_walls(TOWERS["nw"], M, LOOK + 4, LOOK + 8)
    for box, top, strip, trim in ((BUNK, G + 3, OLD, WHITE), (WASH, G + 3, BLACK, WHITE), (MILL, MILL_TOP - 1, None, OLD),
                                  ((53, 8, 60, 14), WALK + 2, OLD, WHITE)):
        x0, z0, x1, z1 = box
        if strip is not None:
            d.course(b, x0, x1, z0, z1, G, strip=strip)
        d.trim_windows(b, x0, x1, z0, z1, G, top, material="woodShapes", tex=paint(trim))
    d.course(b, MILL[0], MILL[2], MILL[1], MILL[3], G, shape="cubeTrimHalfSplit", strip=P["concrete"])
    d.trim_windows(b, WH[0], WH[2], WH[1], WH[3], G, G + 4, material="steelShapes", tex=paint(GREY))
    # door trim and heads
    door_trim(56, G, 14, "north", tex=paint(WHITE), top=True)
    door_trim(BUNK[0], G, 49, "west", tex=paint(WHITE), top=True)
    door_trim(BUNK[0], G, 56, "west", tex=paint(WHITE))
    door_trim(63, G, WASH[1], "south", tex=paint(WHITE), top=True)
    door_trim(TAV[0], G, 29, "west", tex=paint(WHITE))
    door_trim(77, G, TAV[1], "south", tex=paint(WHITE), top=True)
    door_trim(50, G, EX[3], "north", tex=paint(WHITE), top=True)
    door_trim(MILL[2], G, 70, "east", tex=paint(OLD), top=True)
    door_trim(17, G, WH[1], "south", material=ST, tex=paint(GREY), top=True)
    pt(TAV[0] - 1, G + 2, 29, W + "doorTrim1mDouble", "east", tex=paint(WHITE))
    # downpipes at the corners of the timber buildings
    for x, z in ((EX[2] + 1, EX[1] - 1), (TAV[0] - 1, TAV[1] - 1), (BUNK[2] + 1, BUNK[1] - 1), (WASH[2] + 1, WASH[1] - 1)):
        downpipe(x, z, G + 4, WHITE)
    for x, z in ((WH[2] + 1, WH[3] + 1), (SHED[0] - 1, SHED[1] - 1)):
        downpipe(x, z, G + 5 if x < 40 else SHED_TOP, GREY)
    # eave brackets under the exchange's and the tavern's eaves
    for z in range(EX[1] + 2, EX[3] - 1, 4):
        for x, side in ((EX[0] - 1, "west"), (EX[2] + 1, "east")):
            if b.is_air(x, EX_TOP, z):
                try_put(x, EX_TOP, z, W + "bracketDouble", shapes.rot_facing("bracketDouble", side), paint(WHITE))
    for z in range(TAV[1] + 2, TAV[3] - 1, 4):
        if b.is_air(TAV[0] - 1, G + 4, z):
            try_put(TAV[0] - 1, G + 4, z, W + "bracket", shapes.rot_facing("bracket", "west"), paint(WHITE))
    # louvres in the gables
    for x, z, side in ((46, EX[1], "south"), (46, EX[3], "north"), (78, TAV[1], "south"), (78, TAV[3], "north")):
        for y in range(EX_TOP + 1, EX_TOP + 6):
            if b.name(x, y, z) == WOOD:
                b.put(x, y, z, W + "windowPanel", shapes.rot_toward(W + "windowPanel", f.OPPOSITE[side]), paint(WHITE))
                break
    # the grist mill: stone quoins at the corners, a sack hoist over its loading door
    for x, z in ((MILL[0], MILL[1]), (MILL[2], MILL[1]), (MILL[0], MILL[3]), (MILL[2], MILL[3])):
        for y in range(G, MILL_TOP, 2):
            if b.name(x, y, z).startswith("cobblestoneShapes"):
                b.set_paint(x, y, z, north=P["concrete"], south=P["concrete"], east=P["concrete"], west=P["concrete"])
    try_put(22, MILL_TOP - 1, MILL[1] - 1, "decoHoistTopMount", prop_rot("south"))
    try_put(22, MILL_TOP - 2, MILL[1] - 1, "decoHoistChainSingleCenter", 0)
    try_put(22, MILL_TOP - 3, MILL[1] - 1, "decoHoistHook", 0)
    # the scale house's window box and the bars on the weigh window
    for z in (11, 12):
        pt(52, G + 1, z, ST + "bars", "east", tex=paint(P["dark_grey"]))


def tower_detail():
    """Knee braces under the crib lookout's roof, the elevator's leg up its side and a scaffold against its face
    where someone was mending the sheet."""
    x0, z0, x1, z1 = TOWERS["gw"]
    for x in range(x0 + 1, x1):
        for z in (z0, z1):
            if b.is_air(x, LOOK + 2, z):
                try_put(x, LOOK + 2, z, W + "poleSupport", rot_thin(W + "poleSupport", "z"), paint(BLACK))
    # the elevator's leg: a square steel trunk up its east face, the head pulley housing, a spout to each silo
    ex = TOWERS["nw"][2] + 1
    for y in range(G, LOOK + 9):
        if b.is_air(ex, y, 86):
            b.put(ex, y, 86, ST + "pillar50", 0, paint(RUST))
    # scaffold against the elevator's south face: two lifts of planks on rails, a ladder up it
    for y in (G, G + 1, G + 2, G + 3):
        pt(8, y, 84, ST + "scaffoldingRails", "north", tex=paint(GREY))
        pt(9, y, 84, ST + "scaffoldingRails", "north", tex=paint(GREY))
    pt(8, G + 4, 84, W + "scaffoldingPlank", "bottom", tex=paint(ROUGH))
    pt(9, G + 4, 84, W + "scaffoldingPlank", "bottom", tex=paint(ROUGH))


def variety():
    """The small parts a working yard collects: drains and road markings, kerbs, bollards, the sawdust heap, chocks,
    a burn barrel, a corral by the tavern, braces and trusses."""
    r = random.Random(SITE.base + "variety")
    # the weighbridge's drain and its markings, the stop line, arrows on the cross road
    for x in range(45, 51):
        pt(x, G, 19, C + "roadPaintQuarterCentered", "bottom", tex=paint(WHITE))
    for x in (47,):
        for z in range(1, 10, 3):
            pt(x, G, z, C + "roadPaintDashCNTR", "bottom", tex=paint(WHITE))
    for x in range(14, 84, 6):
        if not 43 <= x <= 52:
            pt(x, G, 20, C + "roadPaintDash", "bottom", tex=paint(YELLOW))
    try:
        b.put(47, G, 21, C + "roadPaintArrowStraight", shapes.rot_facing("roadPaintArrowStraight", "north"), paint(WHITE))
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("arrow", "", str(e)[:60]))
    pt(30, G, 20, C + "roadPaintArrowLeft", "bottom", tex=paint(WHITE))
    for z in (12, 17):
        put_air(44, G - 1, z)
        b.put(44, G - 1, z, C + ("cubeDrainEndCap" if z == 12 else "cubeDrainStraight"), 0, paint(CONC))
    # kerbs round the square's south edge and its corners
    pt(28, G, 23, C + "sidewalkCurbCorner", "bottom", tex=paint(CONC))
    pt(66, G, 23, C + "sidewalkCurbCorner", "bottom", tex=paint(CONC))
    for x, z, s in ((33, 43, "plateSidewalkCrooked"), (60, 43, "plateSidewalkBroke01"), (51, 44, "plateSidewalkBroke02")):
        pt(x, G, z, C + s, "bottom", tex=paint(CONC))
    # bollards by the fuel point, a cone or two
    for x, z in ((60, 19), (70, 19)):
        pt(x, G, z, C + "halfPillar50", "bottom", tex=paint(YELLOW))
    for x, z in ((43, 3), (52, 3)):
        pt(x, G, z, C + "cone", tex=paint(P["orange"]))
    # the sawdust heap off the shed's west end: chips in a rough cone, a wheelbarrow's worth spilled
    sx, sz = 46, 80
    heap = {(0, 0): ("cubeHalf", ("bottom",)), (1, 0): ("ramp", "east"), (-1, 0): ("ramp", "west"),
            (0, 1): ("ramp", "north"), (0, -1): ("ramp", "south"), (1, 1): ("wedge60", "north"),
            (-1, -1): ("cubeQuarter", ("bottom", "south")), (1, -1): ("cubeEighth", ("bottom",)),
            (-1, 1): ("cornerRound", None), (2, 0): ("wedgeNarrowLow", ("bottom",))}
    for (dx, dz), (shape, how) in heap.items():
        if isinstance(how, tuple):
            pt(sx + dx, G, sz + dz, W + shape, *how, tex=paint(OSB))
        elif how:
            pf(sx + dx, G, sz + dz, W + shape, how, tex=paint(OSB))
        else:
            pt(sx + dx, G, sz + dz, W + shape, tex=paint(OSB))
    pt(sx, G + 1, sz, W + "cubeEighth", "bottom", tex=paint(OSB))
    # chocks at the trucks' wheels, a jack under the wagon outside
    for x, z, sh in ((11, 24, "wedgeNarrowMid"), (21, 25, "wedgeNarrowTip"), (55, 1, "wedgeNarrowHigh")):
        pt(x, G, z, ST + sh, "bottom", tex=paint(YELLOW))
    # burn barrels by the bunkhouse and the caravan yard
    for x, z in ((68, 60), (27, 26)):
        if b.is_air(x, G, z):
            try_put(x, G, z, "burningBarrel", 0)
    # the corral behind the square: a hitching rail, a trough, hay
    for x in (64, 69):
        for z in (32, 38):
            for y in (G, G + 1):
                if b.is_air(x, y, z):
                    b.put(x, y, z, W + "pillar50", 0, paint(OLD))
    for z in range(33, 38):                              # the rails: poles laid between the posts
        for x in (64, 69):
            if b.is_air(x, G + 1, z):
                b.put(x, G + 1, z, W + "pillar25", rot_axis("z"), paint(OLD))
    for x in range(65, 69):
        for z in (32, 38):
            if b.is_air(x, G + 1, z):
                b.put(x, G + 1, z, W + "pillar25", rot_axis("x"), paint(OLD))
    SITE.lay(66, G, 34, "hayBaleSquare")
    SITE.lay(66, G, 36, "hayBaleRound")
    for x in (65, 66, 67):
        pt(x, G, 37, W + "cubeHalf", "bottom", tex=paint(OLD))
    # broken pallets and offcuts by the warehouse dock, a pile of slabwood at the shed
    for x, z, s in ((29, 37, "woodDebris01"), (29, 52, "woodDebris02"), (48, 83, "woodDebris03"), (47, 86, "woodDebris01")):
        pt(x, G, z, W + s, "bottom", tex=paint(0))
    for x, z, s in ((48, 78, "woodDestroyed07"), (47, 77, "woodDestroyed08"), (85, 47, "woodHalfDestroyed07Left")):
        wreck(x, z, s)
    # a manhole on the cross road, a grate at the fuel point
    pt(36, G, 21, ST + "plateRound", "bottom", tex=paint(RUST))
    pt(65, G, 13, ST + "catwalkV2", "bottom", tex=paint(RUST))
    # a tarp thrown over a stack in the caravan yard, weighted at the corners
    for dx, dz, sh, side in ((0, -1, "slopePlate01", "south"), (1, -1, "slopePlate02", "south"),
                             (0, 2, "slopePlate03", "north"), (1, 2, "slopePlate04", "north")):
        x, z = 24 + dx, 24 + dz
        if b.is_air(x, G, z):
            try_put(x, G, z, M + sh, {"north": 0, "east": 1, "south": 2, "west": 3}[side], paint(160))
    for x, z in ((24, 24), (25, 24), (24, 25), (25, 25)):
        SITE.lay(x, G, z, "palletTarpBaseBrown")


def inside_detail():
    """Dados and picture rails in the rooms, ceiling joists in the bunkhouse, cracked tiles, broken boards."""
    r = random.Random(SITE.base + "inside")
    for room, a, c in (("hall", "cubeTrimHalfEdge", "cubeTrimHalfSplit"), ("taproom", "cubeTrimHalfEdge2", "cubeTrimHalfSplit"),
                       ("bunk room", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("common room", "cubeTrimHalfSplit", "cubeTrimHalfEdge"),
                       ("assay room", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("ledger office", "cubeTrimHalfEdge2", "cubeTrimHalfSplit"),
                       ("kitchen", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("radio room", "cubeTrimHalfEdge", "cubeTrimHalfSplit"),
                       ("weigh office", "cubeTrimHalfEdge", "cubeTrimHalfSplit"), ("larder", "cubeTrimHalfSplit", "cubeTrimHalfEdge"),
                       ("washroom", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("strongroom", "cubeTrimHalfEdge2", "cubeTrimHalfSplit")):
        try:
            wall_band(room, G + 2, a)
            wall_band(room, G + 1, c)
        except Exception as e:                   # noqa: BLE001
            FAILED.append(("band", room, str(e)[:80]))
    from story import chair_rail
    for room in ("taproom", "radio room"):
        chair_rail(SITE, room)
    # joists across the bunk room's ceiling
    rm = SITE.rooms["bunk room"]
    top = rm.y + rm.h - 1
    for x in range(rm.x0 + 1, rm.x1, 3):
        for z in range(rm.z0, rm.z1 + 1):
            if b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
                pt(x, top, z, W + "floorJoist", "top", tex=paint(OLD))
    # cracked tiles and worn boards
    for name, k in (("hall", 3), ("assay room", 3), ("taproom", 4), ("washroom", 2)):
        room = SITE.rooms[name]
        cells = [(x, z) for x, z in room.cells if b.name(x, room.y - 1, z).endswith(":cube") and b.is_air(x, room.y, z)]
        for x, z in r.sample(cells, min(k, len(cells))):
            b.put(x, room.y - 1, z, b.name(x, room.y - 1, z).split(":")[0] + ":cubeTileBroken", 0,
                  int(b.textures[z, room.y - 1, x]))
    # the hall's counter: a rounded end where the bay opens, a brass rail in front
    # conduit runs in the warehouse and the saw floor
    for room, every in (("warehouse", 6), ("assay room", 4), ("weigh office", 3), ("kitchen", 3)):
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


def wall_decor():
    """Clocks, posters, boards and lamps on the walls, the gallery's lamps and its lumber tags."""
    for x, y, z, n, side in ((46, G + 3, 54, "wallClockWorking", "north"), (79, G + 3, 34, "wallClockWorking", "north"),
                             (85, G + 3, 50, "wallClockWorking", "east"), (37, G + 1, 47, "posterCalendarWorkingStiff", "west"),
                             (71, G + 1, 57, "posterCats", "west"), (85, G + 1, 55, "signBulletinBoard01", "east"),
                             (71, G + 1, 46, "signBulletinBoard02", "west"), (37, G + 1, 62, "signBulletinBoard01", "west"),
                             (55, G + 1, 47, "posterSparky", "east"), (59 + 1, G + 1, 54, "posterCats", "west"),
                             (52, G + 1, 56, "posterCalendarWorkingStiff", "west"), (29, G + 2, 66, "signBulletinBoard02", "east"),
                             (25, G + 2, 46, "signBulletinBoard01", "east"), (71, G + 1, 26, "posterSparky", "west")):
        hang_safe(x, y, z, n, side)


TORN = {}                  # torn sheets left in a wall: cell -> the side they hang flat against (for tidy)
_tidy = f.tidy
f.tidy = lambda b_, toward=None, **k: _tidy(b_, toward={**TORN, **(toward or {})}, **k)


def salvage_and_ruins():
    """The scrap dealer's salvage pile behind the square, the slab of the mill's old office broken up in the
    north-east corner, the slabwood burn pit, torn sheets on the wall."""
    # the salvage pile: bent beams, a buckled catwalk, torn sheet, tyres
    for x, z, s, sides in ((30, 45, ST + "iBeamBent", ("bottom",)), (31, 45, ST + "trussingBent", ()),
                           (31, 46, ST + "catwalkV2Bent", ("bottom",)), (30, 46, ST + "iBeamHalfBroken", ("bottom",)),
                           (32, 46, M + "plateDestroyed", ("bottom",)), (32, 45, M + "plateDestroyed02", ("bottom",)),
                           (30, 47, M + "plateDestroyed03", ("bottom",)), (33, 45, ST + "iBeamHalfCenterBroken", ("bottom",)),
                           (31, 47, ST + "pipeJoint", ())):
        pt(x, G, z, s, *sides, tex=paint(RUST))
    SITE.lay(33, G, 47, "decoCarTireStack")
    SITE.lay(34, G, 46, "decoCarTirePile")
    # the old office's slab, broken up
    for x, z, s in ((82, 78, "concreteDestroyed05"), (83, 78, "concreteDestroyed06"), (84, 79, "concreteDestroyed07"),
                    (82, 79, "concreteDestroyed08"), (85, 80, "concreteDestroyed09"), (83, 80, "*concreteHalfDestroyed06"),
                    (86, 79, "*concreteHalfDestroyed07Left"), (84, 81, "*concreteHalfDestroyed08"),
                    (87 - 1, 81, "concreteDestroyedFiller01"), (81, 80, "concreteDestroyedFiller02"),
                    (85, 78, "concreteDestroyedFiller03"), (82, 82, "concreteDestroyedFiller04"),
                    (81, 78, "*concretePillar100Destroyed"), (85, 82, "pillar50CornerDestroyed"),
                    (83, 82, "poleQuarterCenteredBroken"), (86, 77, "cubeQuarterBroken")):
        wreck(x, z, s[1:] if s[0] == "*" else C + s, tex=paint(CONC))
    for x in range(81, 88):
        for z in range(77, 83):
            if b.name(x, G - 1, z).startswith("terr"):
                b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
    # the slabwood burn pit: a ring of stones, charred offcuts and ash
    px, pz = 84, 69
    for x in range(px - 1, px + 2):
        for z in range(pz - 1, pz + 2):
            if (x, z) == (px, pz):
                b.put(x, G - 1, z, C + "cube", 0, paint(P["dark_grey"]))
                continue
            side = "west" if x < px else "east" if x > px else "south" if z < pz else "north"
            if (x + z) % 2:
                pt(x, G, z, "cobblestoneShapes:cubeHalf", "bottom", tex=paint(STONE))
            else:
                pt(x, G, z, "cobblestoneShapes:cubeQuarter", "bottom", side, tex=paint(STONE))
    for (x, z), s in zip(((px, pz), (px + 2, pz + 1), (px - 2, pz - 1), (px + 2, pz - 2)),
                         ("burntWoodBlock1", "burntWoodBlock3", "burntWoodRamp7", "burntWoodWedge7")):
        if b.is_air(x, G, z):
            try_put(x, G, z, s, random.Random(s).randrange(4))
    # torn and missing sheets on the wall's outer face (shot, rusted through, pulled off for something else)
    r = random.Random(SITE.base + "torn")
    cand = [(x, z) for (x, z), k in SITE.ring.items() if k == 0 and b.name(x, G + 2, z).startswith(M + "cubeHalf")]
    r.shuffle(cand)
    for x, z in cand[:34]:
        y = r.choice((G + 1, G + 2, G + 3))
        side = outward(x, z)
        put_air(x, y, z)                                 # what's left hangs against the packs behind
        name = M + r.choice(("plateDestroyed", "plateDestroyed02", "plateDestroyed03"))
        b.put(x, y, z, name, rot_flat(name, f.OPPOSITE[side]), paint(GALV))
        TORN[(x, y, z)] = f.OPPOSITE[side]
    # the shed and the warehouse: a few torn panels too
    for x, y, z, side in ((58, G + 2, SHED[1], "south"), (67, G + 4, SHED[1], "south"), (WH[0], G + 2, 44, "west"),
                          (WH[0], G + 3, 50, "west"), (SHED[2], G + 3, 82, "east")):
        if b.name(x, y, z).startswith(M + "cubeHalf"):
            put_air(x, y, z)
            b.put(x, y, z, M + "plateDestroyed02", rot_flat(M + "plateDestroyed02", f.OPPOSITE[side]),
                  paint(RED_M if z == SHED[1] or x == SHED[2] else 140))
            TORN[(x, y, z)] = f.OPPOSITE[side]


def water_tank(x0, z0, tex):
    """A round tank three across and two high on a concrete pad, a hatch on its lid."""
    for x in range(x0 - 1, x0 + 4):
        for z in range(z0 - 1, z0 + 4):
            if b.name(x, G - 1, z).startswith("terr"):
                b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
    for y in range(G, G + 3):
        for x in range(x0, x0 + 3):
            for z in range(z0, z0 + 3):
                ex = "west" if x == x0 else "east" if x == x0 + 2 else None
                ez = "south" if z == z0 else "north" if z == z0 + 2 else None
                if y == G + 2:
                    if ex and ez:
                        pt(x, y, z, W + "cubeHalf3mCorner", f.OPPOSITE[ex], f.OPPOSITE[ez], "bottom", tex=tex)
                    elif ex or ez:
                        pt(x, y, z, W + "cubeHalf3mCenter", "bottom", tex=tex)
                    else:
                        pt(x, y, z, W + "cubeHalf", "bottom", tex=tex)
                elif ex and ez:
                    pt(x, y, z, W + "cube3mCorner", f.OPPOSITE[ex], f.OPPOSITE[ez], tex=tex)
                else:
                    b.put(x, y, z, WOOD, 0, tex)
    keep_box(x0 - 1, z0 - 1, x0 + 3, z0 - 1)


def roofs_and_pipes():
    """Stove pipes up the tavern's and the bunkhouse's walls with caps over the eaves, the washroom's cistern,
    vents on the gables, industrial sashes high in the shed's front, the fuel point's chain-link cage."""
    for x, z in ((72, TAV[3] + 1), (BUNK[2] + 1, 57)):
        for y in range(G + 1, G + 7):
            if b.is_air(x, y, z):
                b.put(x, y, z, ST + "pipeStraight", 8, paint(P["dark_grey"]))
        if b.is_air(x, G + 7, z):
            b.put(x, G + 7, z, ST + "pipeCap", 0, paint(P["dark_grey"]))
        if b.is_air(x, G, z):
            b.put(x, G, z, ST + "pipeFlange", 8, paint(P["dark_grey"])) if shapes.known("pipeFlange") else None
    water_tank(65, 58, paint(OLD))
    for z in range(57, 58):
        if b.is_air(66, G, z):
            b.put(66, G, z, ST + "pipeStraight", rot_axis("z"), paint(GREY))
    for x, z in ((SHED[0] + 15, SHED[1]), (SHED[0] + 15, SHED[3])):
        for y in range(SHED_TOP + 1, SHED_TOP + 5):
            if b.name(x, y, z).startswith(M) and b.name(x, y, z).endswith(":cube"):
                b.put(x, y, z, M + "cubeHeatVent", 0, paint(RED_M))
                break
    for x in (52, 54, 57, 59, 66, 68, 74, 77):
        if b.name(x, G + 4, SHED[1]).startswith(M + "cubeHalf"):
            put_air(x, G + 4, SHED[1])
            b.put(x, G + 4, SHED[1], M + "windowIndustrial01Full", 0)
    import exterior
    try:
        exterior.fence(b, [(61, 11), (61, 18), (69, 18), (69, 11)], G, openings=[(x, 18) for x in range(63, 68)])
    except Exception as e:                       # noqa: BLE001
        FAILED.append(("fuel fence", "", str(e)[:120]))


def counters_and_shelves():
    """The tavern bar's rounded end and back shelf, the assay room's wall shelves, crates in the warehouse."""
    put_air(83, G, 25)
    try_put(83, G, 25, W + "counterRound1m", counter_rot("west"), paint(P["oak"], top=P["granite_black"]))
    for z in (27, 29, 31):
        pt(86 - 1, G + 2, z, W + "counterWallMount", "east", tex=paint(P["oak"]))
    for x in (53, 54):
        pt(x, G + 2, 64, W + "counterWallMount", "north", tex=paint(WHITE))
    for x, z in ((WH[0] + 3, WH[1] + 2), (WH[0] + 3, WH[3] - 2)):
        pt(x, G, z, W + "cubeFrame", tex=paint(OLD))
    pt(WH[0] + 3, G + 1, WH[1] + 2, W + "cubeFrame", tex=paint(OLD))
    # the exchange: a wall map of the trade routes, the radio room's duty board
    for x, s in ((40, "billboardHalf"), (41, "billboardHalf"), (39, "billboardQuarter")):
        pt(x, G + 2, 58, W + s, "north", tex=paint(WHITE))
    # the hall's queue rail before the counter bay
    for z in (51, 52):
        if b.is_air(45, G, z) and (45, G, z) not in SITE.keep:
            try_put(45, G, z, ST + "railing", shapes.rot_edges(ST + "railing", {"east"}), paint(BLACK))


def gallery_decor():
    """Up in the shed's gallery: lamps and tally boards on the wall over the walk, out of the sentries' way."""
    for x in range(SHED[0] + 3, SHED[2] - 1, 6):
        if b.is_air(x, WALK + 2, 90) and SITE.back(x, WALK + 2, 90, "lightWallGooseneckBlack", "north"):
            b.light_on(x, WALK + 2, 90)
    for x in (SHED[0] + 6, SHED[0] + 15, SHED[0] + 24):
        hang_safe(x, WALK + 2, 90, "signBulletinBoard02", "north")
    for x in (SHED[0] + 9, SHED[0] + 20):
        hang_safe(x, WALK + 2, 90, "posterCalendarWorkingStiff", "north")
    hang_safe(SHED[0] + 12, WALK + 2, 90, "wallClockWorking", "north")


def safe_letters(text, x, y, z, facing, ink, bg=None):
    """Letters on a building's wall, read from `facing`: only where the letter's cell is empty and a wall stands
    behind it (painted `bg` as a board when given)."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    cells = [(x + dx * j, z + dz * j, c) for j, c in enumerate(text.lower())]
    if not all(c == " " or (b.is_air(cx, y, cz) and not b.is_air(cx - ox, y, cz - oz)) for cx, cz, c in cells):
        FAILED.append(("letters", text, [(cx, y, cz) for cx, cz, c in cells if c != " " and (not b.is_air(cx, y, cz)
                                          or b.is_air(cx - ox, y, cz - oz))][:4]))
        return False
    if bg is not None:
        for j in range(-1, len(text) + 1):
            wx, wz = x + dx * j - ox, z + dz * j - oz
            if not b.is_air(wx, y, wz) and b.rot(wx, y, wz) == 0:
                b.set_paint(wx, y, wz, **{facing: bg})
    letters(text, x, y, z, facing, ink)
    return True


def trade_signs():
    """The yard's painted signs: the tavern, the goods shed, the mill's flour and feed, the bunks, the washroom,
    the fuel point."""
    safe_letters("tavern", 75, G + 3, TAV[1] - 1, "south", WHITE, bg=P["dark_grey"])
    safe_letters("goods", 15, G + 4, WH[1] - 1, "south", WHITE, bg=P["dark_grey"])
    safe_letters("flour & feed", 15, MILL_TOP, MILL[1] - 1, "south", P["dark_grey"], bg=WHITE)
    safe_letters("bunks", BUNK[0] - 1, G + 3, 54, "west", P["dark_grey"], bg=WHITE)
    safe_letters("wash", 61, G + 3, WASH[1] - 1, "south", P["dark_grey"], bg=WHITE)
    safe_letters("fuel", 61, G + 2, 11, "east", RED, bg=WHITE)


def yard_parts():
    """Sawhorses and a half-built stud wall, the sawdust blower's duct, the radio mast, bollards and markers, the
    silos' ladders, a picket fence that fell down, the hoist beam over the mill's door."""
    for x, z in ((53, 80), (54, 81), (57, 70), (68, 70)):
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep:
            try_put(x, G, z, W + "sawhorse", 0, paint(OLD))
    # a stud partition going up in the warehouse's north-west corner for a goods office
    for x in (WH[0] + 1, WH[0] + 2, WH[0] + 3):
        for y in (G, G + 1, G + 2):
            if b.is_air(x, y, WH[3] - 3) and (x, y, WH[3] - 3) not in SITE.keep:
                try_put(x, y, WH[3] - 3, W + ("wallStudBroken" if (x, y) == (WH[0] + 3, G + 2) else "wallStud"),
                        rot_thin(W + "wallStud", "z"), paint(ROUGH))
    # the sawdust blower: a duct out of the shed's west gable on a pole, blowing onto the heap
    for y in range(G, G + 4):
        if b.is_air(49, y, 81):
            b.put(49, y, 81, ST + "pillar50", 0, paint(RUST))
    for x in (46, 47, 48, 49):
        name = M + ("airDuctHalfRampCap" if x == 46 else "airDuctHalf")
        if b.is_air(x, G + 4, 81):
            try:
                b.put(x, G + 4, 81, name, 1, paint(GREY))
            except Exception as e:               # noqa: BLE001
                FAILED.append(("duct", x, str(e)[:60]))
    # the radio mast beside the exchange's radio room
    for y in range(G, G + 9):
        if b.is_air(57, y, 57):
            b.put(57, y, 57, ST + ("pillar0.05Double" if y < G + 8 else "pillar0.0125Centered"), 0, paint(GREY))
    if b.is_air(57, G + 9, 57):
        b.put(57, G + 9, 57, ST + "pillar0.025Half", 0, paint(GREY))
    b.put(57, G - 1, 57, C + "cube", 0, paint(CONC))
    # bollards at the porch ends and the weighbridge, markers on the drive
    for x, z, s in ((35, 44, "halfPillar1m"), (57, 44, "halfPillar1m"), (43, 11, "quarterPillar1m"),
                    (52, 18, "quarterPillar1m")):
        pt(x, G, z, C + s, "bottom", tex=paint(YELLOW))
    pt(52, G, 30, C + "cubeEighthCentered", "bottom", tex=paint(CONC))
    pt(43, G, 26, C + "plateCentered", tex=paint(CONC))
    if b.name(44, G - 1, 17).endswith("cubeDrainStraight"):
        b.put(44, G - 1, 17, C + "cubeDrainTee", 0, paint(CONC))
    # ladders up the silos, the vanilla silos' round rungs
    for x0 in (14, 20):
        for y in range(G, G + 12):
            if b.name(x0 + 2, y, 79).endswith("ladderRails"):
                b.put(x0 + 2, y, 79, "air")
            pt(x0 + 2, y, 79, M + "ladderRound", "north", tex=paint(GREY))
    # a picket fence that once kept the tavern's garden, fallen and broken
    for x, z, s in ((66, 42, "fencePicketFallen"), (67, 42, "fencePicketBroken02"), (68, 42, "fencePicketBroken04")):
        pt(x, G, z, W + s, "bottom", tex=paint(WHITE))
    # rubble left from the scale house's old sheds, a broken board wall at the log yard
    wreck(86, 72, "woodDestroyed09")
    # a heat vent in the warehouse's back wall, the arrow slits in the crib cab's front
    if b.name(WH[0], G + 4, 40).startswith(M):
        put_air(WH[0], G + 4, 40)
        pt(WH[0], G + 4, 40, M + "heatVentIndustrial", "west", tex=paint(GREY)) or \
            b.put(WH[0], G + 4, 40, M + "cubeHeatVent", 1, paint(140))
    x0, z0, x1, z1 = TOWERS["gw"]
    for x in (x0 + 1, x1 - 1):
        if b.name(x, LOOK, z0) == WOOD:
            put_air(x, LOOK, z0)
            pt(x, LOOK, z0, W + "arrowSlitHalf", "south", tex=paint(BOARDS))
    # knee braces under the exchange porch roof and the weigh office's eave
    for x in range(EX[0] + 1, EX[2], 4):
        if b.is_air(x, G + 2, EX[1] - 2):
            try_put(x, G + 2, EX[1] - 2, W + "poleSupport2", rot_thin(W + "poleSupport2", "z"), paint(BLACK))
    # a trussed frame over the log yard's loading bay: two posts, a truss, the beam's T
    for x in (63, 69):
        for y in range(G, G + 5):
            if b.is_air(x, y, 75):
                b.put(x, y, 75, ST + "pillar50", 0, paint(RUST))
    for x in range(64, 69):
        if b.is_air(x, G + 4, 75):
            b.put(x, G + 4, 75, ST + "iBeamCentered", rot_axis("x"), paint(RUST))
    for x in (64, 68):
        if b.is_air(x, G + 3, 75):
            try_put(x, G + 3, 75, ST + "trussingUncentered", rot_thin(ST + "trussingUncentered", "z"), paint(RUST))
    for x in (65, 67):
        if b.is_air(x, G + 3, 75):
            try_put(x, G + 3, 75, ST + "trussingCentered", rot_thin(ST + "trussingCentered", "z"), paint(RUST))
    try_put(66, G + 3, 75, "decoHoistChainSingleCenter", 0)
    # the strongroom's bars on its window
    pt(EX[0] - 1, G + 1, 62, ST + "bars", "east", tex=paint(P["dark_grey"]))


def more_decor():
    for x, y, z, n, side in ((71, G + 2, 39, "wallClockWorking", "west"), (80, G + 1, 37, "posterCats", "east"),
                             (WH[0] + 1, G + 2, 36, "signBulletinBoard01", "west"), (MILL[2] - 1, G + 2, 74, "posterSparky", "east"),
                             (54, WALK + 1, 13, "signBulletinBoard02", "north"), (59, G + 1, 9, "posterCalendarWorkingStiff", "east"),
                             (85, G + 2, 37, "signBulletinBoard02", "east"), (60, G + 2, 55, "wallClockWorking", "north"),
                             (SHED[0] + 1, G + 2, 82, "signBulletinBoard01", "west"), (SHED[0] + 1, G + 2, 86, "posterSparky", "west"),
                             (45, G + 2, 62, "wallClockWorking", "west"), (43, G + 1, 63, "posterCalendarWorkingStiff", "east"),
                             (71, G + 1, 50, "posterSparky", "west"), (8, G + 2, 88, "signBulletinBoard02", "west"),
                             (WH[2] - 1, G + 2, 34, "posterCats", "east"), (WH[0] + 1, G + 2, 52, "wallClockWorking", "west")):
        hang_safe(x, y, z, n, side)


def finishing_parts():
    """The last of the small parts: brackets under the porch roof, kerbs at the square and the porch, cornice brackets on the tavern, the cistern's pipe, braces by the scaffold."""
    # brackets under the exchange porch roof's front edge, between its posts
    for x in range(EX[0] + 1, EX[2]):
        if x % 4 and b.is_air(x, G + 2, EX[1] - 2):
            pt(x, G + 2, EX[1] - 2, ST + "plateBracketCentered", "top", tex=paint(BLACK))
    # kerbs: along the square's south edge where nothing stands, rounded at the porch ends
    for x in list(range(29, 43)) + list(range(53, 66)):
        if b.is_air(x, G, 23) and (x, G, 23) not in SITE.keep and b.is_air(x, G + 1, 23):
            pt(x, G, 23, C + "sidewalkCurb", "bottom", tex=paint(CONC))
    for x, z, s in ((EX[0] - 1, EX[1] - 2, "cubeQuarterRoundOutside"), (EX[2] + 1, EX[1] - 2, "cubeTrimQuarterEdgeTwoSided")):
        if b.name(x, G - 1, z).startswith("terr"):
            try_put(x, G - 1, z, C + s, 0, paint(CONC))
    # cornice brackets under the tavern's south eave
    for x in range(TAV[0] + 2, TAV[2] - 1, 4):
        if b.is_air(x, G + 4, TAV[1] - 1):
            pt(x, G + 4, TAV[1] - 1, W + "corniceBracketHalfCentered", "north", "top", tex=paint(WHITE))
    # the cistern's pipe turns into the washroom
    if b.name(66, G, 57).endswith("pipeStraight") and b.is_air(65, G, 57):
        try_put(65, G, 57, ST + "pipeCorner", 0, paint(GREY))
    # braces beside the elevator's scaffold
    for y in (G + 1, G + 2):
        if b.is_air(7, y, 84):
            try_put(7, y, 84, ST + ("poleCross" if y == G + 1 else "poleCrossHalf"), rot_thin(ST + "poleCross", "x"),
                    paint(GREY))
    # the log yard frame's middle: a tee in the beam
    if b.name(66, G + 4, 75).endswith("iBeamCentered"):
        b.put(66, G + 4, 75, ST + "iBeamTCentered", rot_axis("x"), paint(RUST))
    # broken boards at the log yard's back fence
    for x, z, s in ((86, 73, "woodHalfDestroyed08"), (86, 71, "woodHalfDestroyed05Left"), (86, 70, "woodHalfDestroyedFiller01")):
        wreck(x, z, s)
    # more on the walls of the big rooms
    for x, y, z, n, side in ((WH[0] + 1, G + 2, 46, "posterSparky", "west"), (WH[2] - 1, G + 2, 50, "signBulletinBoard02", "east"),
                             (WH[2] - 1, G + 2, 44, "posterCalendarWorkingStiff", "east"), (55, G + 2, 50, "wallClockWorking", "east"),
                             (37, G + 1, 52, "posterCats", "west"), (MILL[0] + 1, G + 2, 74, "posterCalendarWorkingStiff", "west"),
                             (MILL[0] + 1, G + 2, 64, "wallClockWorking", "west"), (SHED[2] - 1, G + 2, 79, "posterCats", "east")):
        hang_safe(x, y, z, n, side)


def lights_on():
    """Switch on about two lamps in five, seeded, as a lived-in place has them."""
    r = random.Random(SITE.base + "lights")
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        n = b.name(x, y, z)
        if n in ("air", "child") or b.game.props(n).get("Class") != "Light":
            continue
        if r.random() < 0.42:
            try:
                b.light_on(x, y, z)
            except ValueError:
                pass


def more_junk():
    SITE.lot_junk(60)
    r = random.Random(SITE.base + "junk")
    cells = [(x, z) for x in range(8, 88) for z in range(12, 88) if b.name(x, G - 1, z).startswith("terr")
             and b.is_air(x, G, z) and (x, G, z) not in SITE.keep and b.is_air(x, G + 1, z)]
    r.shuffle(cells)
    for x, z in cells[:14]:
        SITE.lay(x, G, z, r.choice(["cntTrashPile01", "cntTrashPile04", "cntTrashPile07", "garbage_decor1",
                                     "garbage_decor2", "garbage_decor3"]))


# ---- the round --------------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, y, z: ("T", (x, y, z))           # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = False
    SITE.route = [
        T(40, LOOK, 9),                                                  # the log lookout west of the gate
        Wk(38, 9, LOOK), Wk(34, 9), Wk(5, 9), Wk(5, 81), Wk(5, 85, LOOK),
        T(7, LOOK, 88),                                                  # the elevator gallery
        Wk(10, 90, LOOK), Wk(14, 90), Wk(49, 90), Wk(81, 90), Wk(83, 90), Wk(87, 90, LOOK),
        T(89, LOOK, 89),                                                 # the grain bin's lid
        Wk(90, 87, LOOK), Wk(90, 83), Wk(90, 9), Wk(61, 9), Wk(60, 9),
        T(56, WALK, 11),                                                 # the scale house's watch room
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
        room = next((n for n, rm in SITE.rooms.items() if found and (found[0], found[2]) in rm.cells
                     and rm.y == G), None)
        out.append((r, found, room))
    return out


def check_walk():
    pts = [c for _, c in SITE.route]
    for a, c in zip(pts, pts[1:]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < WALK)
        assert c in seen, ("hop off the walk", a, c)


def no_sleepers():
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest", "questGenerator")):
            b.put(x, y, z, "air")


DESK = (48, G, 56)


def perimeter():
    ground()
    lumber_wall()
    sawmill_shed()
    tower_round_out()
    flights()
    crib_walls()


BUILD = [approach, exchange, market, grist_mill, race_and_wheel, silos, warehouse, caravan_yard, fuel_point,
         tavern, bunkhouse, washroom, exchange_inside, assay_room, grist_mill_inside, sawmill_inside, log_yard,
         warehouse_inside, tavern_inside, bunkhouse_inside, washroom_inside, shed_walk_keep]
AFTER = [wall_foot, yard, fix_strips, shed_rail, buildings_outside, tower_detail, variety, inside_detail, wall_decor,
         more_junk, salvage_and_ruins, roofs_and_pipes, counters_and_shelves, gallery_decor, trade_signs, yard_parts,
         more_decor, finishing_parts]
_lights = SITE.lights
SITE.lights = lambda: (_lights(), lights_on())


def quick():
    """Build what there is and save it raw, without the checks (for renders while building)."""
    perimeter()
    for fn in BUILD:
        fn()
    SITE.merge_doors()
    SITE.paint_pass()
    SITE.mouldings()
    for fn in SITE.after_mouldings + AFTER + [walk_rails]:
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
    SITE.after_mouldings += AFTER + [walk_rails, no_sleepers]
    round_()
    SITE.desk = DESK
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
