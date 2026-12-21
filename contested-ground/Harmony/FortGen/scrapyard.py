"""cg_base_scrapyard: the Bandits' seat (tier 5). An auto salvage yard on open ground that the Bandits took and
fortified from its own junk: a wall of crushed car bales stacked four high, a scrap-steel walk behind a parapet of
odd sheet with rebar along its top, and inside a raider stronghold that still runs like a yard: the parts counter
where the quartermaster deals through a barred window, Doc's back-room lab behind it, the garage and chop shop,
rows of sorted wrecks, the crusher and its bales, the trailer camp with the fire-barrel mess, the holding pen.
Bases change hands, so the only markings are a junkyard's and graffiti that names nobody.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3; 96 x 96):
- Perimeter (WX0..WX1 x 4-91, WZ0..WZ1 z 8-91, five deep): the outer two lines are crushed cars stacked four high
  (the game's crushed car models, 5 x 2, colours mixed), a rusted steel post every six cells standing two proud of
  the stack, and here and there a fifth car thrown on top; the inner three lines are scrap-steel bales (plain steel
  cubes in mixed metal paints). The walk (WALK, feet y 7) runs on the bales' inner two lines behind a parapet of
  odd corrugated sheet on the third, rebar standing along its top, a pipe rail on the yard edge. About 280 car
  models in the wall; plain shapes for the rest.
- Gate (x 45-50, no door): a steel bridge carries the walk over it, its outer board painted "KEEP OUT"; the two
  gate leaves stand open against the wall inside. Outside: the "SALVAGE YARD" board, tyre stacks, barbed wire at the
  wall's foot, a burnt-out car. Inside: a school bus parked as the checkpoint, the dog's kennel.
- Towers in the four corners, each different, deck feet LOOK y 10, three steps up from the walk: SW a stack of
  crushed cars crossed course by course with a sheet hut on top; SE a short school bus up on a deck on steel stilts,
  a tarp lean-to over the sentry's side; NW the baler's control cab on its yellow steel body, the crusher's bed out
  in the yard below it; NE the yard crane: its cab on a base of concrete counterweights, a lattice mast and a short
  jib with the magnet.
- The round is a loop: SW -> west walk -> NW -> north walk -> NE -> east walk -> SE -> south walk over the bridge.
- The office (x 39-57, z 34-58, cinder block): the parts room off the drive, a steel door into the cage in front of
  the counter, the quartermaster behind it (the desk, 48, 3, 48), the yard office and the radio room in the west
  wing, the stockroom, and Doc's lab behind the booth. The booth is walled so every cell three out from the desk is a
  wall, the cage's (closed) door or the lab's front row, so the scientist lands in the lab at all four placements.
  The counter is a one-block slot under a steel header (nobody stands on it), and a steel door at its west end lets
  the quartermaster from the cage back to his desk without going round through the lab.
- The garage (x 62-84, z 32-56): the chop shop (a car on column lifts, its parts laid out) and the salvage shop with
  the workbench, forge and cement mixer.
- Also: the wreck rows (burnt cars, wrecks, parts, bales) in the west, the crusher's bed and the bale stacks, the
  trailer camp (two trailers of bunks, the bunk bus, the cookhouse and the fire-barrel mess), the latrine (porta
  potties and a shower shack), the fuel point, the holding pen (an open cage), the scrap mountain under the crane.
No sleepers, no loot room, no traps, no locked doors.
"""
import random
import re
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import M, W                                       # noqa: E402
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

SX, SY, SZ = 96, 34, 96
SITE = FortSite("cg_base_scrapyard", 5, (SX, SY, SZ), theme="cgfort", seat="bandits")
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
WALK = G + 4               # wall-walk feet: on the bales' top (y 3-6)
DECK = WALK + 2            # tower deck
LOOK = WALK + 3            # tower lookout feet
ST = "steelShapes:"
C = "concreteShapes:"
STEEL = ST + "cube"
SHEET = M + "cube"
WOOD = W + "cube"
STAIR_S = ST + "stairsFilledVerticalUV"

# paints
RUST = 15                  # Rust_black
GALV = 57                  # Corrugated
BEIGE = 133                # beige metal, striped
BLUE_M = 140               # Blue_metal_roof
COOLER = 54                # Beercooler_sides
WHITE_M = 89               # Smokestack_white
METAL_ROOF = 183
TREAD = P["tread"]         # 143
BASE = P["metal_base"]     # 144
BLOCK = 6                  # Concrete_block: cinder block
CONC = P["concrete"]
WHITE = P["white"]
YELLOW = P["yellow"]
RED = P["red"]
ORANGE = P["orange"]
GREY = P["grey"]
DGREY = P["dark_grey"]
GREEN = P["green"]
BLUE = P["blue"]
ROUGH = 11
OLD = 67
TAR = P["tarpaper"]
BALES = (RUST, BEIGE, BLUE_M, COOLER, RUST, WHITE_M, METAL_ROOF, RUST, RED, RUST, GREEN, DGREY)
SHEETS = (GALV, RUST, RUST, BEIGE, BLUE_M, METAL_ROOF, RED)
CAR_COLOURS = ("Red", "Blue", "White", "Grey", "Black", "Brown", "Green", "Yellow", "Orange", "Grey", "White", "Blue")

# the ring: outer lines of each side, five deep inward
WX0, WX1, WZ0, WZ1 = 4, 91, 8, 91
DEPTH = 5
GATE = (45, 50)
TOWERS = {"sw": (4, 8, 10, 14), "se": (85, 8, 91, 14), "nw": (4, 85, 10, 91), "ne": (85, 85, 91, 91)}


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
    """The rotation that lays an upright pole along `axis`."""
    want = {"x": (1, 0, 0), "z": (0, 0, 1), "y": (0, 1, 0)}[axis]
    for r in range(24):
        if tuple(int(v) for v in shapes.ROT[r] @ np.array([0, 1, 0])) == want:
            return r
    raise ValueError(axis)


def in_tower(x, z, pad=0):
    return any(x0 - pad <= x <= x1 + pad and z0 - pad <= z <= z1 + pad for x0, z0, x1, z1 in TOWERS.values())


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
        name = {"-": "signLetter_period", ".": "signLetter_period", "&": "signLetter_ampersand",
                "!": "signLetter_exclamation"}.get(c)
        shape = M + (name or ("signNumber_" + c if c.isdigit() else "signLetter_" + c))
        d.put_facing(b, x + dx * j, y, z + dz * j, shape, facing, tex=paint(ink))


def sign_board(text, x, z, y, facing, bg=WHITE, ink=DGREY, post_tex=RUST):
    """A freestanding sign: letters on a painted board of sheet cubes, the board on steel posts every three cells."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    n = len(text)
    for j in range(-1, n + 1):
        cx, cz = x + dx * j, z + dz * j
        bxx, bzz = cx - ox, cz - oz
        b.put(bxx, y, bzz, SHEET, 0, paint(bg))
        if j in (-1, n) or (j + 1) % 3 == 0 and j < n - 1:
            for yy in range(G, y):
                put_air(bxx, yy, bzz)
                b.put(bxx, yy, bzz, ST + "pillar100", 0, paint(post_tex))
    letters(text, x, y, z, facing, ink)


def safe_letters(text, x, y, z, facing, ink, bg=None):
    """Letters on a building's wall, read from `facing`: only where the letter's cell is empty and a wall stands
    behind it (painted `bg` as a board when given)."""
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    cells = [(x + dx * j, z + dz * j, c) for j, c in enumerate(text.lower())]
    def model(x_, y_, z_):
        x_, y_, z_ = b.reserved.get((x_, y_, z_), (x_, y_, z_))
        return b.game.props(b.name(x_, y_, z_)).get("Shape") == "ModelEntity"
    bad = [(cx, y, cz) for cx, cz, c in cells if c != " " and (not b.is_air(cx, y, cz) or b.is_air(cx - ox, y, cz - oz)
                                                              or model(cx - ox, y, cz - oz))]
    if bad:
        FAILED.append(("letters", text, bad[:4]))
        return False
    if bg is not None:
        for j in range(-1, len(text) + 1):
            wx, wz = x + dx * j - ox, z + dz * j - oz
            if not b.is_air(wx, y, wz) and b.rot(wx, y, wz) == 0:
                b.set_paint(wx, y, wz, **{facing: bg})
    letters(text, x, y, z, facing, ink)
    return True


# ---- vehicles and other big models ------------------------------------------------------------------------------
VEHICLE_CELLS = set()


def over_cells(name, x, y, z, rot):
    """The cells a model with OversizedBounds takes at (x, y, z), rotation rot (x/z about the cell's centre, y from its
    floor, as OversizedBlockUtils reads them), from y up: the cells it hangs into below are its floor."""
    ob = b.game.props(name).get("OversizedBounds")
    if not ob:
        return [(x, y, z)] + b.other_cells(x, y, z, name, rot)
    v = [float(t) for t in re.findall(r"-?\d+(?:\.\d+)?", ob)]
    c, s = v[:3], v[3:6]
    xs, zs = [], []
    for sx_ in (-1, 1):
        for sz_ in (-1, 1):
            dx, dz = c[0] + sx_ * s[0] / 2, c[2] + sz_ * s[2] / 2
            for _ in range(rot % 4):
                dx, dz = dz, -dx
            xs.append(x + 0.5 + dx)
            zs.append(z + 0.5 + dz)
    y0, y1 = y + c[1] - s[1] / 2, y + c[1] + s[1] / 2
    cells = []
    for cx in range(int(np.floor(min(xs) + 0.05)), int(np.floor(max(xs) - 0.05)) + 1):
        for cz in range(int(np.floor(min(zs) + 0.05)), int(np.floor(max(zs) - 0.05)) + 1):
            for cy in range(max(y, int(np.floor(y0 + 0.05))), int(np.floor(y1 - 0.05)) + 1):
                cells.append((cx, cy, cz))
    return cells


def put_vehicle(x, y, z, name, facing=None, rot=None):
    """A vehicle (or any oversized model) where its whole box is empty and the cells under it carry it; its box is
    kept clear of dressing."""
    rot = fronts.rot_facing(name, facing) if rot is None else rot
    cells = over_cells(name, x, y, z, rot)
    floor = {(cx, cz) for cx, _, cz in cells}
    if all(b.inb(*c) and b.is_air(*c) and c not in VEHICLE_CELLS for c in cells) and \
            all(not b.is_air(cx, y - 1, cz) for cx, cz in floor):
        b.put(x, y, z, name, rot)
        VEHICLE_CELLS.update(cells)
        SITE.keep.update(cells)
        return True
    FAILED.append(("vehicle", (x, y, z, name), [c for c in cells if not (b.inb(*c) and b.is_air(*c))][:3]))
    return False


def put_fp(name, cells_xz, y, r=None):
    """A multi-block (a crushed car, 5 x 2) laid so its footprint is exactly cells_xz at height y, at a seeded
    choice of the turns that fit."""
    want = set(cells_xz)
    opts = []
    for rot in range(4):
        for px, pz in sorted(want):
            fp = {(px, pz)} | {(c[0], c[2]) for c in b.other_cells(px, y, pz, name, rot)}
            if fp == want:
                opts.append((rot, px, pz))
    if not opts:
        raise ValueError(f"{name}: no turn fits {sorted(want)}")
    rot, px, pz = (r or rng).choice(opts)
    for cx, cz in want:
        put_air(cx, y, cz)
    b.put(px, y, pz, name, rot)


def crushed(r):
    return f"crushedCars0{r.choice('12')}{r.choice(CAR_COLOURS)}"


# ---- ground -------------------------------------------------------------------------------------------------------
def ground():
    b.fill(WX0 + DEPTH, G - 1, WZ0 + DEPTH, WX1 - DEPTH, G - 1, WZ1 - DEPTH, "terrGravel")
    b.fill(GATE[0], G - 1, 0, GATE[1], G - 1, 33, "terrAsphalt")            # the drive in, to the office
    b.fill(9, G - 1, 26, 86, G - 1, 29, "terrAsphalt")                       # the cross lane: wreck rows to garage
    r = random.Random(SITE.base + "dirt")
    for x in range(WX0 + DEPTH, WX1 - DEPTH + 1):                           # oil-soaked dirt in patches
        for z in range(WZ0 + DEPTH, WZ1 - DEPTH + 1):
            if b.name(x, G - 1, z) == "terrGravel" and r.random() < 0.18:
                b.put(x, G - 1, z, "terrDirt")


# ---- the car-bale wall --------------------------------------------------------------------------------------------
def ring_cells():
    """Every wall cell: (x, z) -> k, 0 the outer line ... 4 the inner one; the gate left out."""
    out = {}
    for x in range(WX0, WX1 + 1):
        for z in range(WZ0, WZ1 + 1):
            k = min(x - WX0, WX1 - x, z - WZ0, WZ1 - z)
            if k < DEPTH and not (z < WZ0 + DEPTH and GATE[0] <= x <= GATE[1]):
                out[(x, z)] = k
    return out


def outward(x, z):
    dist = {"west": x - WX0, "east": WX1 - x, "south": z - WZ0, "north": WZ1 - z}
    return min(dist, key=dist.get)


def along(x, z):
    return z if outward(x, z) in ("west", "east") else x


def bale_paint(x, z, k, y=G):
    """The paint of the scrap bale a wall cell belongs to: bales two or three cells long and two high, seeded by line
    and place."""
    side = outward(x, z)
    a = along(x, z)
    return random.Random(f"bale{side}{k}{(a + k + (y - G) // 2) // 3}{(y - G) // 2}").choice(BALES)


def runs():
    """The straight runs of the outer two lines: (side, a0, a1) in along-coordinates, towers and the gate left out."""
    out = []
    for side in ("south", "north"):
        spans = [(11, GATE[0] - 1), (GATE[1] + 1, 84)] if side == "south" else [(11, 84)]
        out += [(side, a0, a1) for a0, a1 in spans]
    out += [("west", 15, 84), ("east", 15, 84)]
    return out


def line_cells(side, a, k):
    return {"south": (a, WZ0 + k), "north": (a, WZ1 - k), "west": (WX0 + k, a), "east": (WX1 - k, a)}[side]


POSTS = []


def car_wall():
    """The outer two lines: crushed cars four high between rusted steel posts every six cells; a run's leftover
    cells are steel bales. A car thrown on top here and there."""
    r = random.Random(SITE.base + "cars")
    for side, a0, a1 in runs():
        a = a0
        while a <= a1:
            # the post: a steel pillar on the outer line two above the stack, a bale behind it
            px, pz = line_cells(side, a, 0)
            for y in range(G, WALK + 2):
                b.put(px, y, pz, ST + "pillar100", 0, paint(RUST))
            qx, qz = line_cells(side, a, 1)
            for y in range(G, WALK):
                b.put(qx, y, qz, STEEL, 0, paint(bale_paint(qx, qz, 1), top=RUST))
            POSTS.append((px, pz, side))
            a += 1
            if a + 4 <= a1:
                cells = [line_cells(side, a + i, k) for i in range(5) for k in (0, 1)]
                for y in range(G, WALK):
                    put_fp(crushed(r), cells, y, r)
                if r.random() < 0.22:
                    put_fp(crushed(r), cells, WALK, r)
                a += 5
            else:
                while a <= a1:
                    for k in (0, 1):
                        cx, cz = line_cells(side, a, k)
                        for y in range(G, WALK):
                            b.put(cx, y, cz, STEEL, 0, paint(bale_paint(cx, cz, k), top=RUST))
                    a += 1


def bale_lines():
    """The inner three lines: scrap-steel bales four high, the walk's tread plate on top of the inner two, the
    parapet of odd sheet on the third with rebar standing along its top."""
    for (x, z), k in SITE.ring.items():
        if k < 2 or in_tower(x, z):
            continue
        side = outward(x, z)
        for y in range(G, WALK):
            top = y == WALK - 1
            b.put(x, y, z, STEEL, 0, paint(bale_paint(x, z, k, y), top=TREAD if top and k > 2 else RUST))
        if k == 2:
            t = random.Random(f"sheet{side}{along(x, z) // 3}").choice(SHEETS)
            d.put_toward(b, x, WALK, z, M + "cubeHalf", side, tex=paint(t))


def parapet_rebar():
    r = random.Random(SITE.base + "rebar")
    for (x, z), k in SITE.ring.items():
        if k != 2 or in_tower(x, z) or not b.name(x, WALK, z).startswith(M + "cubeHalf"):
            continue
        if r.random() < 0.55 and b.is_air(x, WALK + 1, z):
            try:
                f.put_wreck(b, x, WALK + 1, z, C + "rebar", tex=paint(RUST), toward=outward(x, z))
            except (ValueError, AssertionError, shapes.UnknownShape) as e:
                FAILED.append(("rebar", (x, z), str(e)[:60]))


NO_RAIL = set()


def walk_rails():
    """A pipe rail along the yard edge of the walk's inner lane wherever it drops to the yard."""
    for (x, z), k in SITE.ring.items():
        if k != DEPTH - 1 or in_tower(x, z) or (x, WALK, z) in NO_RAIL:
            continue
        edges = set()
        for side, (dx, dz) in f.STEP.items():
            nx, nz = x + dx, z + dz
            if (nx, nz) in SITE.ring or in_tower(nx, nz) or (GATE[0] <= nx <= GATE[1] and nz < WZ0 + DEPTH):
                continue
            if b.is_air(nx, WALK - 1, nz) or not f.solid(b, nx, WALK - 1, nz):
                edges.add(side)
        if not edges or not b.is_air(x, WALK, z):
            continue
        name = ST + ("railing" if len(edges) == 1 else "railingCorner")
        try:
            b.put(x, WALK, z, name, shapes.rot_edges(name, edges), paint(RUST))
        except shapes.UnknownShape:
            FAILED.append(("rail", (x, z), str(edges)))


def gate_bridge():
    """The steel bridge that carries the walk over the gate: a girder deck at the bales' top, a board on its outer
    edge painted KEEP OUT, a rail on the yard edge."""
    x0, x1 = GATE
    for x in range(x0, x1 + 1):
        for z in range(WZ0, WZ0 + DEPTH):
            b.put(x, WALK - 1, z, STEEL, 0, paint(RUST, top=TREAD))
        for y in (WALK, WALK + 1):
            b.put(x, y, WZ0, SHEET, 0, paint(DGREY))
        name = ST + "railing"
        b.put(x, WALK, WZ0 + DEPTH - 1, name, shapes.rot_edges(name, {"north"}), paint(RUST))
    for x in (x0 - 1, x1 + 1):                            # the board's ends stand on the posts' line
        for y in (WALK, WALK + 1):
            if b.is_air(x, y, WZ0):
                b.put(x, y, WZ0, SHEET, 0, paint(DGREY))
    SITE.after_mouldings.append(lambda: safe_letters("keep out", x0 - 1, WALK, WZ0 - 1, "south", WHITE))
    # the gate leaves, swung open flat against the wall's inner face either side: sheet on a pipe frame
    for xs in (range(x0 - 5, x0 - 1), range(x1 + 2, x1 + 6)):
        for x in xs:
            for y in (G, G + 1, G + 2):
                t = random.Random(f"leaf{x}{y}").choice((RUST, GALV, RUST, BEIGE))
                pt(x, y, WZ0 + DEPTH, M + "plate", "south", tex=paint(t))
    keep_box(x0 - 1, WZ0 + DEPTH, x1 + 1, WZ0 + DEPTH + 3)


def wall_flight(x, z, climb, width=2):
    """Three solid steps up from the walk to a tower deck, on the walk's lanes; the parapet beside them rises with
    them."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    for i in range(-1, 3):
        for w in range(width):
            for y in range(WALK, WALK + 4):
                cx, cz = x + dx * i + rx * w, z + dz * i + rz * w
                if (i >= 0 or y > WALK) and not in_tower(cx, cz):
                    put_air(cx, y, cz)
    f.stair_flight(b, x, WALK, z, climb, 3, width=width, name=STAIR_S, fill=STEEL, tex=paint(TREAD), rail=None,
                   guard=False)
    for i in range(-1, 3):
        for w in range(width):
            NO_RAIL.add((x + dx * i + rx * w, WALK, z + dz * i + rz * w))
    for w in range(width):
        SITE.keep.add((x - dx + rx * w, WALK, z - dz + rz * w))
    for i in range(3):                                   # the parapet beside the steps rises with them
        for w in (-1, width):
            cx, cz = x + dx * i + rx * w, z + dz * i + rz * w
            if SITE.ring.get((cx, cz)) == 2 and not in_tower(cx, cz):
                side = outward(cx, cz)
                for y in range(WALK + 1, WALK + 1 + i + 1):
                    if b.is_air(cx, y, cz):
                        d.put_toward(b, cx, y, cz, M + "cubeHalf", side, tex=paint(RUST))
                if b.name(cx, WALK + 1, cz).endswith("rebar") or b.name(cx, WALK + 1, cz) == "rebarDestroyed":
                    put_air(cx, WALK + 1, cz)


def yard_flight(x, z, climb, width=2):
    """Four solid steps from the yard onto the walk; the rail opens where they arrive."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    f.stair_flight(b, x, G, z, climb, 4, width=width, name=STAIR_S, fill=STEEL, tex=paint(TREAD))
    for w in range(width):
        lx, lz = x + dx * 4 + rx * w, z + dz * 4 + rz * w
        NO_RAIL.add((lx, WALK, lz))
        SITE.keep |= {(x - dx + rx * w, G, z - dz + rz * w), (x - 2 * dx + rx * w, G, z - 2 * dz + rz * w),
                      (lx, WALK, lz)}
        for i in range(4):
            SITE.keep.add((x + dx * i + rx * w, G + i + 1, z + dz * i + rz * w))


def flights():
    wall_flight(8, 17, "south")                          # SW, from the west walk (lanes x 7-8)
    wall_flight(13, 11, "west")                          # SW, from the south walk (lanes z 11-12)
    wall_flight(7, 82, "north")                          # NW, from the west walk
    wall_flight(13, 87, "west")                          # NW, from the north walk (lanes z 87-88)
    wall_flight(82, 88, "east")                          # NE, from the north walk
    wall_flight(87, 82, "north")                         # NE, from the east walk (lanes x 87-88)
    wall_flight(88, 17, "south")                         # SE, from the east walk
    wall_flight(82, 12, "east")                          # SE, from the south walk
    yard_flight(12, 69, "west")
    yard_flight(58, 83, "north")
    yard_flight(83, 61, "east")
    yard_flight(37, 16, "south")
    yard_flight(59, 16, "south")


# ---- the towers -------------------------------------------------------------------------------------------------------
def clear_tower(name, top):
    x0, z0, x1, z1 = TOWERS[name]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, top + 1):
                put_air(x, y, z)


def deck(name, tex_side=RUST, mat=STEEL):
    x0, z0, x1, z1 = TOWERS[name]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            put_air(x, DECK, z)
            b.put(x, DECK, z, mat, 0, paint(tex_side, top=TREAD))


def deck_rails(name, skip=()):
    """A pipe rail round the deck's edge, open where the steps arrive and where a wall or a model stands."""
    x0, z0, x1, z1 = TOWERS[name]
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if (x, z) in skip or not b.is_air(x, LOOK, z) or (x, LOOK, z) in VEHICLE_CELLS:
                continue
            edges = {s for s, on in (("west", x == x0), ("east", x == x1), ("south", z == z0), ("north", z == z1)) if on}
            if not edges:
                continue
            name_ = ST + ("railing" if len(edges) == 1 else "railingCorner")
            try:
                b.put(x, LOOK, z, name_, shapes.rot_edges(name_, edges), paint(RUST))
            except shapes.UnknownShape:
                FAILED.append(("deck rail", (x, z), str(edges)))


def sheet_hut(x0, z0, x1, z1, y, h, doors, windows, tex_choice, roof_tex=RUST):
    """A hut of odd corrugated sheet: walls on the edge cells from y for h courses, doorways and window holes, a tin
    roof laid on the walls' heads with a narrow eave."""
    r = random.Random(f"hut{x0}{z0}")
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if not (x in (x0, x1) or z in (z0, z1)):
                continue
            for yy in range(y, y + h):
                if (x, z) in doors and yy < y + 2:
                    continue
                if (x, z) in windows and yy == y + 1:
                    side = "south" if z == z0 else "north" if z == z1 else "west" if x == x0 else "east"
                    b.put(x, yy, z, M + r.choice(("window01", "window01Broken", "window01Broken02")),
                          0 if side in ("north", "south") else 1)
                    continue
                b.put(x, yy, z, SHEET, 0, paint(r.choice(tex_choice)))
    b.mark_inside(x0 + 1, y, z0 + 1, x1 - 1, y + h - 1, z1 - 1)
    for x, z in doors:
        b.mark_inside(x, y, z, x, y + 1, z)
    for x in range(x0 - 1, x1 + 2):
        for z in range(z0 - 1, z1 + 2):
            inside = x0 <= x <= x1 and z0 <= z <= z1
            inward = [s for s, (dx, dz) in f.STEP.items() if x0 <= x + dx <= x1 and z0 <= z + dz <= z1]
            if not b.is_air(x, y + h, z):
                continue
            if inside:
                d.put_toward(b, x, y + h, z, M + "plate", "bottom", tex=paint(roof_tex))
            elif len(inward) == 1:
                d.put_toward(b, x, y + h, z, M + "plateHalf", "bottom", inward[0], tex=paint(roof_tex))


def car_stack():
    """SW: a lookout on a stack of crushed cars crossed course by course (along x, then along z), the odd corners
    filled with steel bales; a steel deck on top and a sheet hut, its window holes onto the road and the west."""
    name = "sw"
    x0, z0, x1, z1 = TOWERS[name]
    clear_tower(name, LOOK + 3)
    r = random.Random(SITE.base + "stack")
    for y in range(G, DECK):
        if (y - G) % 2 == 0:
            for zz in (z0, z0 + 2, z0 + 4):
                put_fp(crushed(r), [(x, z) for x in range(x0, x0 + 5) for z in (zz, zz + 1)], y, r)
        else:
            for xx in (x0, x0 + 2, x0 + 4):
                put_fp(crushed(r), [(x, z) for x in (xx, xx + 1) for z in range(z0, z0 + 5)], y, r)
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if b.is_air(x, y, z):
                    b.put(x, y, z, STEEL, 0, paint(random.Random(f"st{x}{y}{z}").choice(BALES)))
    deck(name)
    sheet_hut(x0 + 1, z0 + 1, x1 - 1, z1 - 1, LOOK, 3, doors={(7, z1 - 1), (8, z1 - 1), (x1 - 1, 11), (x1 - 1, 12)},
              windows={(x0 + 1, 10), (x0 + 1, 12), (6, z0 + 1), (8, z0 + 1)}, tex_choice=(RUST, GALV, BEIGE, RUST))
    b.light_on(7, LOOK + 2, 11) if try_put(7, LOOK + 2, 11, "lanternOld_04", 0) else None


def bus_tower():
    """SE: the short school bus up on a deck on rusted steel stilts, the space under it skirted in sheet on the outer
    sides (a tyre store, open to the yard); the sentry's side under a tarp lean-to on posts."""
    name = "se"
    x0, z0, x1, z1 = TOWERS[name]
    clear_tower(name, LOOK + 4)
    stilts = [(x, z) for x in (x0, 88, x1) for z in (z0, 11, z1)]
    for x, z in stilts:
        for y in range(G, DECK):
            b.put(x, y, z, ST + "pillar100", 0, paint(RUST))
        b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
    for x in range(x0, x1 + 1):                          # the skirt: sheet on the outer faces
        for y in range(G, DECK):
            if b.is_air(x, y, z0):
                d.put_toward(b, x, y, z0, M + "cubeHalf", "south", tex=paint(random.Random(f"sk{x}{y}").choice(SHEETS)))
    for z in range(z0, z1 + 1):
        for y in range(G, DECK):
            if b.is_air(x1, y, z):
                d.put_toward(b, x1, y, z, M + "cubeHalf", "east", tex=paint(random.Random(f"sk{z}{y}").choice(SHEETS)))
    for x in range(x0, x1 + 1):                          # the cross beams under the deck
        for z in (z0, 11, z1):
            if b.is_air(x, DECK - 1, z):
                b.put(x, DECK - 1, z, ST + "iBeamCentered", rot_axis("x"), paint(RUST))
    b.mark_inside(x0, G, z0, x1 - 1, DECK - 1, z1)
    deck(name)
    put_vehicle(88, LOOK, 9, "cntBusSchoolShort", "west")
    for x, z in ((x0, z1), (89, z1), (x1, z1), (x1, 11)):
        for y in range(LOOK, LOOK + 3):
            b.put(x, y, z, ST + "pillar100", 0, paint(RUST))
    for x in range(x0 - 1, x1 + 2):                      # the tarp lean-to: laid on the posts' heads
        for z in range(11, z1 + 2):
            if not b.is_air(x, LOOK + 3, z):
                continue
            inward = [s for s, (dx, dz) in f.STEP.items() if x0 <= x + dx <= x1 and 11 <= z + dz <= z1]
            if x0 <= x <= x1 and 11 <= z <= z1:
                d.put_toward(b, x, LOOK + 3, z, M + "plate", "bottom", tex=paint(BLUE_M))
            elif len(inward) == 1 and inward[0] != "south":
                d.put_toward(b, x, LOOK + 3, z, M + "plateHalf", "bottom", inward[0], tex=paint(BLUE_M))
    # under the deck: tyres and drums
    for x, z, n in ((86, 12, "decoCarTireStack"), (87, 13, "decoCarTirePile"), (86, 9, "decoCarTireStack02"),
                    (89, 13, "cntBarrelOilSingle00"), (87, 10, "decoCarTirePile02"), (89, 9, "garbage_decor2"),
                    (86, 10, "rubbishDecor04"), (88, 12, "garbage_decor1"), (90, 12, "decoCarMotorFlat")):
        SITE.lay(x, G, z, n)
    hang_safe(x1 - 1, G + 1, 12, "signBulletinBoard02", "east")


def baler():
    """NW: the baler's control cab on its yellow steel body in the corner; the crusher's bed out in the yard below it
    (crusher_bed)."""
    name = "nw"
    x0, z0, x1, z1 = TOWERS[name]
    clear_tower(name, LOOK + 4)
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, DECK):
                edge = x in (x0, x1) or z in (z0, z1)
                t = YELLOW if (y - G) % 3 else RUST
                b.put(x, y, z, STEEL, 0, paint(t if edge else RUST))
    deck(name, tex_side=YELLOW)
    sheet_hut(x0 + 1, z0 + 1, x1 - 1, z1 - 1, LOOK, 3, doors={(7, z0 + 1), (8, z0 + 1), (x1 - 1, 87), (x1 - 1, 88)},
              windows={(x0 + 1, 87), (x0 + 1, 89), (6, z1 - 1), (8, z1 - 1)}, tex_choice=(YELLOW, YELLOW, RUST),
              roof_tex=RUST)
    b.light_on(7, LOOK + 2, 88) if try_put(7, LOOK + 2, 88, "lanternOld_04", 0) else None
    # the hydraulic cylinders up the body's yard corners, chrome on rust
    for x, z in ((x1, z0),):
        for y in range(G, DECK):
            b.put(x, y, z, STEEL, 0, paint(RUST))


def crusher_bed():
    """The crusher's bed out from the baler into the yard: a steel trough with a car in it, the press head held up
    on its frame of posts and beams, the rams over it."""
    x0, x1, z0, z1 = 11, 17, 84, 86
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, STEEL, 0, paint(RUST, top=BASE))
    for x in range(x0 + 1, x1):                          # the trough's lip on the yard side
        pt(x, G, z0, ST + "cubeHalf", "bottom", tex=paint(YELLOW))
    put_fp(crushed(random.Random("bed")), [(x, z) for x in range(x0 + 1, x0 + 6) for z in (z0 + 1, z0 + 2)], G)
    for x in (x0, x1):                                   # the frame: four posts and two beams
        for z in (z0, z1):
            for y in range(G, G + 4):
                b.put(x, y, z, STEEL, 0, paint(YELLOW))
    for x in range(x0 + 1, x1):
        for z in (z0, z1):
            b.put(x, G + 3, z, ST + "iBeamCentered", rot_axis("x"), paint(YELLOW))
        put_air(x, G + 3, z0 + 1)
        b.put(x, G + 3, z0 + 1, STEEL, 0, paint(YELLOW))             # the press head's crosshead
    for x in range(x0 + 1, x1):
        pt(x, G + 2, z0 + 1, ST + "cubeHalf", "top", tex=paint(RUST))  # the platen, held up
    for x in (x0 + 2, x1 - 2):                           # the rams over the crosshead
        for y in (G + 4, G + 5):
            b.put(x, y, z0 + 1, ST + "pillar50", 0, paint(GREY))
        pt(x, G + 6, z0 + 1, ST + "cubeHalf", "bottom", tex=paint(YELLOW))
    keep_box(x0, z0 - 2, x1, z0 - 1)


def crane():
    """NE: the yard crane: its cab on a base of concrete counterweight blocks, hazard-striped at the corners; a lattice
    mast behind the cab and a short jib out over the scrap mountain with the magnet on its chain."""
    name = "ne"
    x0, z0, x1, z1 = TOWERS[name]
    clear_tower(name, SY - 1)
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(G, DECK):
                corner = x in (x0, x1) and z in (z0, z1)
                t = (YELLOW if (y - G) % 2 else DGREY) if corner else random.Random(f"cw{x}{z}{y // 2}").choice((CONC, CONC, 182, 161))
                b.put(x, y, z, C + "cube", 0, paint(t))
    deck(name, tex_side=CONC, mat=C + "cube")
    sheet_hut(x0 + 1, z0 + 1, x1 - 2, z1 - 2, LOOK, 3, doors={(87, z0 + 1), (88, z0 + 1), (x0 + 1, 87), (x0 + 1, 88)},
              windows={(86, z1 - 2), (x1 - 2, 87), (x1 - 2, 88), (89, z0 + 1)}, tex_choice=(YELLOW, YELLOW, YELLOW, RUST),
              roof_tex=YELLOW)
    b.light_on(87, LOOK + 2, 87) if try_put(87, LOOK + 2, 87, "lanternOld_04", 0) else None
    # the mast: two steel legs on the deck's yard corner, braced, up to the jib's head
    legs = ((x0, z0), (x0 + 1, z0))
    top = LOOK + 8
    for x, z in legs:
        for y in range(LOOK, top + 1):
            b.put(x, y, z, ST + "pillar50", 0, paint(YELLOW))
        b.put(x, top + 1, z, STEEL, 0, paint(YELLOW))
    # the jib: a lattice girder west from the mast's head out over the scrap mountain
    jy = top + 1
    for x in range(x0 - 5, x0):
        shape = ST + ("trussingCentered" if x % 2 else "trussingUncentered")
        try_put(x, jy, z0, shape, rot_thin(shape, "z"), paint(YELLOW))
    try_put(x0 - 6, jy, z0, ST + "iBeamTCentered", rot_axis("x"), paint(YELLOW))
    # the hoist at the jib's end: the top mount under the girder, chain, the magnet
    hx = x0 - 6
    try_put(hx, jy - 1, z0, "decoHoistTopMount", 0)
    for y in range(jy - 2, jy - 6, -1):
        try_put(hx, y, z0, "decoHoistChainSingleCenter", 0)
    try_put(hx, jy - 6, z0, "decoHoistMagnet", 0)
    SITE.crane_jib = (x0 - 6, jy, z0)


def tower_round_out():
    car_stack()
    bus_tower()
    baler()
    crane()
    crusher_bed()


# ---- the office: parts room, cage and counter, booth, Doc's lab ---------------------------------------------------
OF = (39, 34, 57, 58)      # x0, z0, x1, z1
OF_TOP = G + 4
DESK = (48, G, 48)


def counter_rot(facing):
    return {"north": 0, "east": 1, "south": 2, "west": 3}[facing]


def office():
    """The yard's old office in cinder block with sheet patched on: the parts room off the drive, the cage in front of
    the counter behind a steel door, the booth, the yard office and the radio room in the west wing, the stockroom
    and Doc's lab behind the booth. Every cell three out from the desk is a wall, the cage door or the lab's front
    row."""
    x0, z0, x1, z1 = OF
    SITE.shell(x0, z0, x1, z1, G - 1, OF_TOP, {"all": BLOCK, "top": TAR}, mat=C + "cube")
    room = dict(h=4)
    SITE.room("parts room", "store", 40, 35, 56, 44, floor=P["concrete"], wall=P["plywood"], ceil=P["drop_ceiling"],
              lights=5, dress=0.4, **room)
    SITE.room("cage", "storage", 46, 46, 50, 46, floor=P["steel_floor"], wall=P["plywood"], ceil=P["drop_ceiling"],
              lights=0, dress=0, **room)
    SITE.room("booth", "storage", 46, 48, 50, 49, floor=P["steel_floor"], wall=P["plywood"], ceil=P["drop_ceiling"],
              lights=0, dress=0, **room)
    SITE.room("yard office", "office", 40, 46, 44, 51, floor=P["carpet3"], wall=P["wallpaper2"],
              ceil=P["drop_ceiling"], lights=4, dress=0.6, **room)
    SITE.room("radio room", "office", 40, 53, 44, 57, floor=P["carpet3"], wall=P["plywood"], ceil=P["drop_ceiling"],
              lights=3, dress=0.4, **room)
    SITE.room("stockroom", "storage", 52, 46, 56, 49, floor=P["concrete"], wall=P["plywood"], ceil=P["wood_ceiling"],
              lights=4, dress=0.3, **room)
    SITE.room("lab", "lab", 46, 51, 56, 57, floor=P["tile1"], wall=WHITE, ceil=P["drop_ceiling"], lights=3,
              dress=0.3, **room)
    # the counter between the cage and the booth: steel front, a slot one block high over it to deal through, a
    # steel header over the slot (nobody stands on the counter: the quartermaster idling at his post climbed it and
    # wandered off at one placement when only bars were over it), bars across the slot's two ends
    for x in range(47, 51):
        for y in (G, G + 1):
            put_air(x, y, 47)
        b.mark_inside(x, G, 47, x, G + 1, 47)
        b.put(x, G, 47, W + "counterBottomFiller", counter_rot("south"), paint(BASE, top=P["steel_floor"]))
        b.put(x, G + 2, 47, STEEL, 0, paint(DGREY))
    pt(50, G + 1, 47, ST + "bars", "north", tex=paint(DGREY))
    # a steel door at the counter's west end, cage to booth (no lock): the quartermaster idling round his post
    # sometimes aims at the counter's cell and the pathfinder settles on the cage side; without this door the only
    # way back was out of the building and in through the lab (one walked round and got stuck at one placement)
    SITE.door(46, G, 47, "commercialDoorV2Grey", axis="x")
    keep_box(46, 48, 50, 49)                             # the booth's floor: the quartermaster and the supply chest
    keep_box(46, 51, 52, 52)                             # the lab's front rows: where the scientist stands
    keep_box(46, 46, 50, 46)                             # the cage
    for x, z in ((47, z0), (48, z0)):
        SITE.door(x, G, z, "commercialDoorV1Grey")
    SITE.door(48, G, 45, "commercialDoorV2Grey")         # the cage's steel door: no lock
    SITE.door(42, G, 45, "commercialDoorV1Grey")
    SITE.door(54, G, 45, "commercialDoorV1Grey")
    SITE.door(48, G, 50, "commercialDoorV1Grey")         # booth to lab
    SITE.door(42, G, 52, "commercialDoorV1Grey")
    SITE.door(53, G, z1, "commercialDoorV1Grey")         # the lab's back door to the yard
    SITE.door(x1, G, 39, "commercialDoorV1Grey")         # the parts room's side door toward the garage
    SITE.keep |= {(47, G, z0 - 1), (48, G, z0 - 1), (47, G, z0 + 1), (48, G, z0 + 1), (48, G, 44), (46, G, 46),
                  (42, G, 44), (42, G, 46), (54, G, 44), (54, G, 46), (48, G, 51), (42, G, 51), (42, G, 53),
                  (53, G, z1 + 1), (53, G, z1 - 1), (x1 + 1, G, 39), (x1 - 1, G, 39)}
    win = dict(kind="steel", rng_broken=0.25)
    SITE.windows("parts room", "south", [2, 4, 11, 13, 15], **win)
    SITE.windows("parts room", "west", [2, 5, 8], **win)
    SITE.windows("parts room", "east", [2, 7], **win)
    SITE.windows("yard office", "west", [2, 4], **win)
    SITE.windows("radio room", "west", [2], **win)
    SITE.windows("lab", "north", [2, 4, 9], rows=(2,), **win)
    SITE.windows("lab", "east", [1, 4], rows=(2,), **win)
    SITE.windows("stockroom", "east", [2], rows=(2,), **win)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, OF_TOP + 1, ridge="z", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(RUST), ends="corrugatedMetalShapes", ends_tex=paint(GALV), inset=1)
    SITE.after_mouldings.append(office_detail)


def office_inside():
    # the parts room: shelves of parts round the walls, tyres, engines on pallets, a bench of parts down the middle
    for z in (37, 38, 40, 41, 42):
        SITE.back(40, G, z, "cntStoreShelfSingleBottomHardware01" if z % 2 else "cntStoreShelfSingleBottomEmpty",
                  "west")
    for x in (51, 52, 53, 55, 56):
        SITE.back(x, G, 44, "cntStoreShelfSingleBottomHardware01" if x % 2 else "cntStoreShelfSingleBottomEmpty",
                  "north")
    for x, z, n in ((42, 36, "decoCarTireStack"), (43, 36, "decoCarTireStack02"), (55, 36, "decoCarTirePile"),
                    (56, 38, "decoCarTireStack"), (53, 36, "palletBrownBoxesTop"), (41, 44, "cntBarrelOilSingle00"),
                    (45, 44, "decoCarTireStack02")):
        SITE.lay(x, G, z, n)
    for x in (46, 47, 50, 51):                           # the parts bench: engines and radiators on show
        b.put(x, G, 39, W + "counterBottomFiller", counter_rot("south" if x < 49 else "north"), paint(OLD, top=BASE))
    for x, n in ((46, "decoCarMotorFlat"), (51, "decoCarRadiatorFlipped")):
        SITE.lay(x, G + 1, 39, n)
    for x, z in ((42, 40), (43, 40), (53, 40), (54, 40)):  # two parts tables: wheels, an engine, a radiator
        bench(x, z, "south", tex=OLD)
    for x, z, n in ((42, 40, "decoCarTireFlat"), (43, 40, "decoCarMotorFlat"), (53, 40, "decoCarRadiatorFlipped"),
                    (54, 40, "decoCarTireFlat02"), (52, 36, "cntBarrelOilSingle00")):
        SITE.lay(x, G + 1 if z == 40 else G, z, n)
    keep_box(47, 35, 48, 44)
    keep_box(41, 43, 55, 43)
    hang_safe(40, G + 2, 39, "signBulletinBoard01", "west")
    # the booth: the till on the counter, shelves at the ends, the parts book
    SITE.back(46, G, 49, "cntStoreShelfSingleBottomEmpty", "west")
    SITE.back(50, G, 49, "cntStoreShelfSingleBottomEmpty", "east")
    SITE.face(47, G + 1, 47, "cntCashRegister", "north")
    # the yard office: the boss's desk, file cabinets, the map board
    desk_safe(42, G, 49, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(42, G + 1, 49, "decoComputerMonitor", "south")
    for x in (40, 41):
        SITE.back(x, G, 46, "cntFileCabinetTallClosedGrey", "south")
    SITE.back(44, G, 51, "cntWaterCoolerFull", "east")
    hang_safe(40, G + 2, 48, "signBulletinBoard02", "west")
    # the radio room
    desk_safe(42, G, 56, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(42, G + 1, 56, "radioHam", "south")
    SITE.back(44, G, 57, "decoServerRackBrown", "east")
    SITE.back(40, G, 57, "cntLockersTallClosed", "west")
    # the stockroom: back stock on shelves
    for x in (52, 53, 55, 56):
        SITE.back(x, G, 49, "cntStoreShelfSingleBottomHardware01" if x % 2 else "cntStoreShelfSingleBottomEmpty",
                  "north")
    SITE.lay(56, G, 46, "palletBrownBoxesBase")
    keep_box(52, 47, 56, 48)


def bench(x, z, facing, tex=BASE):
    b.put(x, G, z, W + "counterBottomFiller", counter_rot(facing), paint(tex, top=P["steel_floor"]))


def lab():
    """Doc's lab: steel benches round the walls with the working chemistry station, bottles, a cooking pot and buckets
    (no chem sets: they're the game's treasure-room set, and poi design read the lab as a loot room), the fridge, the
    sink, drums of chemicals and propane, a fume hood made from a range hood, the cot he sleeps on; the front rows
    kept clear (the scientist's spot)."""
    x0, x1, z1 = 46, 56, 57
    assert SITE.back(50, G, z1, "chemistryStation", "north"), "chemistry station"
    SITE.must_reach["chemistry station"] = (50, G, z1 - 2)
    SITE.back(50, G + 2, z1, "hoodRangeGreyOffset", "north")
    for x in (46, 47, 48):
        bench(x, z1, "south")
    for x, n in ((46, "decoWineBottlePile01"), (47, "decoCookingPot"), (48, "decoWineBottlePile02")):
        SITE.lay(x, G + 1, z1, n)
    for z in (54, 55, 56):                               # the island: two steel tables pushed together
        bench(52, z, "west")
    SITE.lay(52, G + 1, 55, "decoWineBottlePile02")
    SITE.lay(52, G + 1, 54, "decoBucket")
    SITE.face(52, G + 1, 56, "decoLaptop", "west")
    for x in (x0 + 1, x0 + 2):
        try_put(x, G, z1, "tankPropaneWhite", 0) if b.is_air(x, G, z1) else None
    SITE.face(51, G, 55, "officeChair01Black", "east")
    SITE.back(x1, G, 53, "cntRetroFridgeVer1Closed", "east")
    SITE.back(x1, G, 55, "utilitySink", "east")
    for x, z, n in ((x1, 57, "cntBarrelWhiteSingle00"), (x1 - 1, 57, "cntBarrelWhiteSingle00"),
                    (x1, 56, "cntBarrelOilSingle00")):
        SITE.lay(x, G, z, n)
    SITE.lay(x0, G, 54, "mattressFlatThin")
    SITE.lay(x0, G, 55, "decoSprayCans")
    hang_safe(x0, G + 1, 56, "signMiscDangerHazard", "west")
    keep_box(x0, 52, x1, 53)
    keep_box(49, 54, 51, 55)


def office_detail():
    x0, z0, x1, z1 = OF
    d.course(b, x0, x1, z0, z1, G, strip=CONC)
    d.trim_windows(b, x0, x1, z0, z1, G, OF_TOP - 1, material="steelShapes", tex=paint(GREY))
    # an awning of sheet over the front on posts, laid on the posts' heads and the wall
    for x in range(44, 53):
        for z in (z0 - 2, z0 - 1):
            if b.is_air(x, G + 3, z):
                d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(RUST))
    for x in (44, 52):
        for y in range(G, G + 3):
            if b.is_air(x, y, z0 - 2):
                b.put(x, y, z0 - 2, ST + "pillar50", 0, paint(RUST))
    safe_letters("parts", 46, G + 4, z0 - 1, "south", WHITE, bg=DGREY)
    safe_letters("cash only", x0 - 1, OF_TOP, 50, "west", RED, bg=WHITE)
    # bars on the windows
    for x in range(x0, x1 + 1):
        for z in (z0,):
            if b.name(x, G + 1, z).startswith(M + "window"):
                pt(x, G + 1, z - 1, ST + "bars", "north", tex=paint(DGREY))


# ---- the garage: chop shop and salvage shop -----------------------------------------------------------------------
GA = (62, 32, 84, 56)
GA_TOP = G + 5


def garage():
    x0, z0, x1, z1 = GA
    SITE.shell(x0, z0, x1, z1, G - 1, GA_TOP, {"all": RUST, "top": RUST}, mat=SHEET)
    SITE.room("chop shop", "garage", x0 + 1, z0 + 1, x1 - 1, 43, h=5, floor=P["concrete"], wall=RUST,
              ceil=P["wood_ceiling"], lights=6, dress=0.5)
    SITE.room("salvage shop", "workshop", x0 + 1, 45, x1 - 1, z1 - 1, h=5, floor=P["concrete"], wall=RUST,
              ceil=P["wood_ceiling"], lights=6, dress=0.5)
    SITE.opening(70, 44, 75, 44, G, h=4)                 # the wide way through between the two
    for z in range(z0, z1 + 1, 4):                       # steel posts on the long walls
        for y in range(G, GA_TOP + 1):
            for x in (x0, x1):
                b.put(x, y, z, STEEL, 0, paint(DGREY))
    for zz in (36, 48):                                  # the roll-up bays on the west, left open
        for z in range(zz, zz + 4):
            for y in range(G, G + 4):
                put_air(x0, y, z)
            b.mark_inside(x0, G, z, x0, G + 3, z)
    SITE.door(x0 + 4, G, z0, "commercialDoorV1Grey")
    SITE.keep |= {(x0 + 4, G, z0 - 1), (x0 + 4, G, z0 + 1)}
    for zz in (36, 48):
        keep_box(x0 - 2, zz, x0 + 3, zz + 3)
    SITE.windows("chop shop", "south", [3, 18], rows=(3,), kind="steel", rng_broken=0.3)
    SITE.windows("salvage shop", "north", [3, 8, 13, 18], rows=(3,), kind="steel", rng_broken=0.3)
    SITE.windows("salvage shop", "east", [2, 6], rows=(3,), kind="steel", rng_broken=0.3)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, GA_TOP + 1, ridge="x", pitch="low", material="corrugatedMetalShapes",
                 tex=paint(RUST), ends="corrugatedMetalShapes", ends_tex=paint(BEIGE), inset=1)


def garage_inside():
    x0, z0, x1, z1 = GA
    # the chop shop: a car on four column lifts in the middle, its parts laid out round it, the engine hoist over it
    put_vehicle(73, G, 38, "cntCar03SedanDamage2v04", "east")
    put_vehicle(66, G, 40, "burntSedan01", "east")
    for x, z, face in ((70, 36, "north"), (70, 40, "south"), (76, 36, "north"), (76, 40, "south")):
        try_put(x, G, z, "liftHydraulicRed", fronts.rot_facing("liftHydraulicRed", face))
    for x, z, n in ((66, 34, "decoCarHoodFlat"), (68, 34, "decoCarFrontDoorFlipped"), (66, 42, "decoCarBackDoorFlat"),
                    (68, 42, "decoCarFrontBumperFlat"), (80, 34, "decoCarMotorFlat"), (81, 42, "decoCarRadiatorFlipped"),
                    (82, 34, "decoCarTireStack"), (82, 36, "decoCarTirePile"), (79, 42, "decoCarTireFlat"),
                    (64, 34, "cntBarrelOilSingle00"), (64, 42, "cntToolBoxClosedRed")):
        SITE.lay(x, G, z, n)
    for x, z, n in ((80, 38, "decoCarTireStack02"), (81, 39, "decoCarTirePile02"), (82, 40, "cntBarrelOilSingle00"),
                    (82, 41, "cntBarrelGasSingle00"), (75, 42, "palletBrownBoxesTop"), (72, 42, "decoCarMotorFlat"),
                    (73, 34, "cntRollingToolBoxRandomLootHelperRed"), (77, 34, "decoCarFrontDoorFlipped"),
                    (64, 37, "decoCarTireFlat02"), (79, 35, "decoCarBackDoorFlat")):
        SITE.lay(x, G, z, n)
    try_put(78, G + 4, 38, "decoHoistTopMount", 0)
    try_put(78, G + 3, 38, "decoHoistChainSingleCenter", 0)
    try_put(78, G + 2, 38, "decoHoistHook", 0)
    keep_box(x0 + 1, 38, x0 + 5, 39)
    # the salvage shop: the working stations on the north wall, tool chests, the bench of stripped parts
    for name, xs in (("workbench", (66, 67)), ("forge", (71, 72))):
        assert any(SITE.back(x, G, z1 - 1, name, "north") for x in xs), name
    SITE.must_reach["workbench"] = (66, G, z1 - 3)
    SITE.must_reach["forge"] = (71, G, z1 - 3)
    assert SITE.face(76, G, z1 - 1, "cementMixer", "south"), "cement mixer"
    SITE.must_reach["cement mixer"] = (76, G, z1 - 3)
    for x in (79, 80):
        SITE.back(x, G, z1 - 1, "cntRollingToolBoxRandomLootHelperRed", "north")
    for z in (47, 49, 51):
        SITE.back(x1 - 1, G, z, "cntStoreShelfSingleBottomHardware01", "east")
    for x in range(66, 71):
        bench(x, 49, "south", tex=OLD)
    for x, n in ((66, "decoCarMotorFlat"), (69, "cntToolBoxOpenYellow")):
        SITE.lay(x, G + 1, 49, n)
    for x, z, n in ((64, 54, "cntBarrelOilSingle00"), (64, 53, "cntBarrelGasSingle00"), (82, 46, "decoCarTireStack02"),
                    (78, 50, "palletBrownBoxesBase")):
        SITE.lay(x, G, z, n)
    keep_box(x0 + 1, z1 - 3, x1 - 1, z1 - 2)
    keep_box(x0 + 1, 46, x1 - 2, 47)
    for x in (68, 74, 80):
        if b.is_air(x, G + 3, z1 - 1) and SITE.back(x, G + 3, z1 - 1, "lightWallGooseneckBlack", "north"):
            b.light_on(x, G + 3, z1 - 1)


# ---- the yard: wreck rows, bales, the gate court -----------------------------------------------------------------
WRECKS = ["cntCar03SedanDamage2v0" + str(i) for i in range(1, 8)]


def wreck_rows():
    """The sorted rows in the west: burnt-out cars nose to tail, wrecks, the parts row and bales stacked from the
    crusher, an aisle between each."""
    r = random.Random(SITE.base + "rows")
    for z in (34, 41, 48, 55):
        put_vehicle(14, G, z, "burntSedan01", r.choice(("north", "south")))
    for z in (35, 43, 51, 59):
        put_vehicle(20, G, z, r.choice(WRECKS), r.choice(("north", "south")))
    for z in range(32, 62, 3):                           # the parts row: tyres, engines, hoods on the ground
        for x in (24, 25):
            n = r.choice(["decoCarTireStack", "decoCarTireStack02", "decoCarMotorFlat", "decoCarHoodFlat",
                          "decoCarTirePile", "decoCarRadiatorFlipped", "decoCarFrontDoorFlipped", "scrapMetalPile"])
            if n == "scrapMetalPile":
                try_put(x, G, z, n, r.randrange(4))
            else:
                SITE.lay(x, G, z, n)
    for zz in (32, 39, 46, 53):                          # bale stacks, two to four high
        cells = [(x, z) for x in (29, 30) for z in range(zz, zz + 5)]
        for y in range(G, G + r.choice((2, 3, 3, 4))):
            put_fp(crushed(r), cells, y, r)
    keep_box(16, 31, 17, 62)
    keep_box(22, 31, 23, 62)
    keep_box(26, 31, 27, 62)
    keep_box(9, 30, 34, 31)


def bale_yard():
    """Bales stacked by the crusher in the north-west, in rows two to four high, for the trucks that don't come any
    more."""
    r = random.Random(SITE.base + "baleyard")
    for x0_, z0_ in ((20, 74), (26, 74), (20, 79), (26, 79)):
        cells = [(x, z) for x in range(x0_, x0_ + 5) for z in (z0_, z0_ + 1)]
        for y in range(G, G + r.choice((2, 3, 4))):
            put_fp(crushed(r), cells, y, r)
    for x0_ in (19, 25, 31):
        cells = [(x, z) for x in (x0_, x0_ + 1) for z in range(66, 71)]
        for y in range(G, G + r.choice((1, 2, 3))):
            put_fp(crushed(r), cells, y, r)


def gate_court():
    """Inside the gate: the school bus parked as the checkpoint, the dog's kennel and its sign, the barrier of drums."""
    put_vehicle(41, G, 22, "cntBusSchool", "north")
    try_put(53, G, 15, "decoClassicDogHouse", prop_rot("west"))
    for x, z in ((44, 14), (51, 14)):
        SITE.lay(x, G, z, "cntBarrelOilSingle00")
    keep_box(GATE[0], 13, GATE[1], 33)


def holding_pen():
    """The holding pen: an open cage of steel bars by the gate court, its door hanging open, a thin mattress and a
    bucket inside. No lock: dressing."""
    x0, z0, x1, z1 = 27, 15, 34, 21
    for x in range(x0, x1 + 1):
        b.put(x, G - 1, z0, C + "cube", 0, paint(CONC))
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
            edge = x in (x0, x1) or z in (z0, z1)
            corner = x in (x0, x1) and z in (z0, z1)
            if corner:
                for y in range(G, G + 3):
                    b.put(x, y, z, ST + "pillar50", 0, paint(DGREY))
            elif edge:
                side = "west" if x == x0 else "east" if x == x1 else "south" if z == z0 else "north"
                if (x, z) == (31, z1):
                    continue
                for y in range(G, G + 3):
                    try_put(x, y, z, "ironBars", 0 if side in ("north", "south") else 1)
            pt(x, G + 3, z, ST + "plate", "bottom", tex=paint(DGREY))
    door = (31, G, z1)
    if try_put(*door, "jailDoorGrey", 0):
        b.blocks[door[2], door[1], door[0]] |= np.uint32(1 << 22)      # open
    SITE.lay(28, G, 16, "mattressFlatThin")
    SITE.lay(33, G, 16, "cntBucketMetal") if b.game.exists("cntBucketMetal") else None
    SITE.keep |= {(31, G, z1 + 1), (31, G, z1 - 1)}
    SITE.must_reach["pen"] = (30, G, 18)


def fuel_point():
    """The fuel point east of the drive: two pumps on an island, the tank on its cradle, drums; a burn barrel."""
    for x in range(61, 70):
        for z in range(15, 23):
            b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
    for x in (63, 66):
        b.put(x, G - 1, 19, C + "cube", 0, paint(CONC, top=YELLOW))
        SITE.face(x, G, 19, "cntGasPumpFull", "south")
    for x, z in ((61, 22), (62, 22), (69, 21), (69, 22)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    for x, z in ((68, 15), (68, 16)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    keep_box(62, 17, 67, 18)


# ---- the trailer camp, the mess, the latrine ---------------------------------------------------------------------
TA = (37, 65, 42, 79)
TB = (54, 65, 59, 79)


def trailer(name, box, door_x, door_z, tex):
    x0, z0, x1, z1 = box
    SITE.shell(x0, z0, x1, z1, G - 1, G + 3, {"all": tex, "top": RUST}, mat=SHEET)
    SITE.room(name, "bedroom", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=3, floor=P["woodfloor"], wall=P["plywood"],
              ceil=P["wood_ceiling"], lights=4, dress=0.6)
    SITE.door(door_x, G, door_z, "commercialDoorV1Grey")
    ox = 1 if door_x == x1 else -1
    SITE.keep |= {(door_x + ox, G, door_z), (door_x - ox, G, door_z)}
    side = "east" if door_x == x1 else "west"
    other = "west" if side == "east" else "east"
    SITE.windows(name, other, [2, 6, 10], rows=(1,), kind="steel", rng_broken=0.3)
    SITE.windows(name, side, [2, 10], rows=(1,), kind="steel", rng_broken=0.3)
    SITE.windows(name, "north", [1], rows=(1,), kind="steel", rng_broken=0.3)


def bed_head_at(hx, hz, name, side, y=G):
    rot = fronts.rot_back_to(name, side)
    dx, dz = f.STEP[f.OPPOSITE[side]]
    for px, pz in ((hx, hz), (hx + dx, hz + dz)):
        cells = [(px, y, pz)] + b.other_cells(px, y, pz, name, rot)
        foot = {(c[0], c[2]) for c in cells}
        if foot == {(hx, hz), (hx + dx, hz + dz)} and all(b.is_air(*c) for c in cells):
            b.put(px, y, pz, name, rot)
            return True
    FAILED.append(("bed", (hx, hz, name, side), ""))
    return False


def trailers():
    trailer("trailer west", TA, TA[2], 72, WHITE_M)
    trailer("trailer east", TB, TB[0], 72, BEIGE)
    # bunks: beds head to the outer wall, an aisle down the middle
    for (x0, z0, x1, z1), wall in ((TA, "west"), (TB, "east")):
        hx = x0 + 1 if wall == "west" else x1 - 1
        for z in (67, 70, 75, 77):
            n = "bunkBedMessy" if z % 2 else "bunkBedMade"
            bed_head_at(hx, z, n, wall)
        lk = x1 - 1 if wall == "west" else x0 + 1
        SITE.back(lk, G, z1 - 1, "cntLockersTallClosed", "north")
        SITE.back(lk, G, z0 + 1, "cntWoodBurningStove", "south")
        keep_box(x0 + 2 if wall == "west" else x0 + 1, z0 + 1, x0 + 3 if wall == "west" else x0 + 2, z1 - 1)


def mess():
    """The cookhouse and the fire-barrel mess between the trailers: a three-sided sheet shed with the grill, the stove,
    the fridge and the counter; picnic tables under a tarp on posts in front, burn barrels to stand round."""
    x0, x1, z0, z1 = 45, 51, 76, 79
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            b.put(x, G - 1, z, C + "cube", 0, paint(CONC))
            edge = x in (x0, x1) or z == z1
            if edge:
                for y in range(G, G + 3):
                    b.put(x, y, z, SHEET, 0, paint(random.Random(f"ck{x}{z}{y}").choice((RUST, BLUE_M, BEIGE))))
    b.mark_inside(x0 + 1, G, z0, x1 - 1, G + 2, z1 - 1)
    for x in range(x0 - 1, x1 + 2):                      # its roof: sheet laid on the walls' heads
        for z in range(z0 - 1, z1 + 2):
            if b.is_air(x, G + 3, z):
                d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(RUST))
    SITE.back(46, G, z1 - 1, "cntCharcoalGrillClosed", "north")
    SITE.back(47, G, z1 - 1, "cntWoodBurningStove", "north")
    SITE.back(49, G, z1 - 1, "cntRetroFridgeVer1Closed", "north")
    bench(50, z1 - 1, "south", tex=OLD)
    SITE.lay(50, G + 1, z1 - 1, "cntCookingPot") if b.game.exists("cntCookingPot") else None
    for x, z in ((x0 + 1, z0 + 1), (x1 - 1, z0 + 1)):
        SITE.lay(x, G, z, "cntBarrelPlasticSingle00")
    keep_box(x0 + 1, z0, x1 - 1, z0)
    # the mess in front: picnic tables, burn barrels, posts and a tarp
    for x, z in ((46, 70), (50, 70)):
        try_put(x, G, z, "decoPicnicTable", 0)
    for x, z in ((48, 67), (44, 73), (52, 73)):
        try_put(x, G, z, "burningBarrel", 0)
    for x, z in ((44, 68), (52, 68), (44, 74), (52, 74)):
        for y in range(G, G + 3):
            if b.is_air(x, y, z):
                b.put(x, y, z, ST + "pillar50", 0, paint(RUST))
    for x in range(44, 53):
        for z in range(68, 75):
            if b.is_air(x, G + 3, z):
                d.put_toward(b, x, G + 3, z, M + "plate", "bottom", tex=paint(random.Random(f"tarp{x // 3}").choice((GREEN, BLUE_M, GREEN))))
    keep_box(44, 66, 52, 66)
    keep_box(48, 68, 48, 75)
    SITE.must_reach["mess"] = (48, G, 72)


def bunk_bus():
    """The school bus parked across the camp's north end, its seats long gone, slept in: mattresses beside it."""
    put_vehicle(48, G, 83, "cntBusSchool", "east")
    for x, z in ((42, 81), (55, 81)):
        SITE.lay(x, G, z, "mattressFlatThin")


def latrine():
    """The latrine: a row of porta potties facing the path, the shower shack beside them with its barrel tank."""
    for x, colour in zip(range(64, 68), ("Blue", "Green", "Blue", "Grey")):
        try_put(x, G, 70, f"portaPotty{colour}", prop_rot("south"))
    keep_box(63, 68, 68, 69)
    x0, x1, z0, z1 = 70, 74, 66, 71
    SITE.shell(x0, z0, x1, z1, G - 1, G + 3, {"all": BEIGE, "top": RUST}, mat=SHEET)
    SITE.room("shower shack", "bath", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=3, floor=P["tile1"], wall=P["tile5"],
              ceil=P["wood_ceiling"], lights=0, dress=0)
    SITE.door(72, G, z0, "commercialDoorV1Grey")
    SITE.keep |= {(72, G, z0 - 1), (72, G, z0 + 1)}
    for x in (71, 73):
        SITE.back(x, G + 2, z1 - 1, "showerHead", "north")
    SITE.back(x0 + 1, G, 68, "pedestalSink", "west", allow_pair=True)
    SITE.lay(75, G, 70, "cntBarrelWhiteSingle00")


def scrap_mountain():
    """Under the crane: the scrap mountain, a core of crushed steel under bent beams, torn sheet, pipe and broken
    ladders, tyres and hoods round its foot."""
    r = random.Random(SITE.base + "scrap")
    cx, cz = 78, 80
    for x in range(cx - 4, cx + 5):
        for z in range(cz - 4, cz + 5):
            dist = abs(x - cx) + abs(z - cz)
            h = max(0, 3 - dist // 2)
            for y in range(G, G + h - 1):
                b.put(x, y, z, STEEL, 0, paint(r.choice((RUST, RUST, BEIGE, BLUE_M, RED, DGREY))))
    for x in range(cx - 4, cx + 5):
        for z in range(cz - 4, cz + 5):
            dist = abs(x - cx) + abs(z - cz)
            h = max(0, 3 - dist // 2)
            if h:
                scrap_piece(x, G + h - 1, z, r)
            elif r.random() < 0.3:
                n = r.choice(["decoCarTireFlat", "decoCarHoodFlat", "scrapMetalPile", "decoCarTirePile02"])
                if n == "scrapMetalPile":
                    try_put(x, G, z, n, r.randrange(4))
                else:
                    SITE.lay(x, G, z, n)


# ---- outside the gate -------------------------------------------------------------------------------------------
def approach():
    """Outside: the "SALVAGE YARD" board on its posts, tyre stacks and barbed wire along the wall's foot, a burnt-out
    car pushed off the drive, a warning sign."""
    sign_board("salvage yard", 24, 3, G + 2, "south", bg=YELLOW, ink=DGREY)
    put_vehicle(60, G, 3, "burntSedan01", "west")
    r = random.Random(SITE.base + "foot")
    for x in range(12, 84, 5):
        if GATE[0] - 3 <= x <= GATE[1] + 3:
            continue
        if r.random() < 0.55:
            try_put(x, G, WZ0 - 2, "barbedWireSpindle", 0) if all(b.is_air(xx, G, WZ0 - 2) for xx in (x - 1, x, x + 1)) else None
        else:
            SITE.lay(x, G, WZ0 - 1, r.choice(["decoCarTireStack", "decoCarTireStack02", "decoCarTirePile"]))
    for z in range(16, 84, 7):
        for x in (WX0 - 1, WX1 + 1):
            SITE.lay(x, G, z, r.choice(["decoCarTireStack", "decoCarTirePile", "decoCarTireStack02"]))
    keep_box(GATE[0] - 1, 0, GATE[1] + 1, WZ0 - 1)


# ---- markings, detail ---------------------------------------------------------------------------------------------
def graffiti():
    """Raider graffiti that names nobody, sprayed on the bales' yard faces and the buildings; a junkyard's own signs."""
    k4 = WZ0 + DEPTH - 1
    safe_letters("pay the toll", 31, G + 1, k4 + 1, "north", RED)
    safe_letters("go back", TOWERS["se"][0], G + 2, WZ0 - 1, "south", RED)
    safe_letters("we see you", WX1 - DEPTH, G + 2, 54, "west", ORANGE)
    safe_letters("no mercy", WX0 + DEPTH, G + 2, 20, "east", RED)
    safe_letters("take what you can", 60, G + 2, WZ1 - DEPTH, "south", RED)
    safe_letters("chop shop", 70, G + 3, GA[1] - 1, "south", WHITE, bg=DGREY)
    safe_letters("salvage", GA[0] - 1, G + 4, 46, "west", YELLOW, bg=DGREY)


def wall_decor():
    """Clocks, posters, boards and lamps on the walls inside."""
    for x, y, z, n, side in ((44, G + 2, 47, "wallClockWorking", "east"), (40, G + 1, 55, "posterCalendarWorkingStiff", "west"),
                             (56, G + 1, 47, "signBulletinBoard01", "east"), (56, G + 2, 41, "targetPoster1", "east"),
                             (63, G + 2, 46, "posterSparky", "west"), (83, G + 2, 53, "signBulletinBoard02", "east"),
                             (83, G + 2, 40, "targetPoster2", "east"), (46, G + 2, 53, "signBulletinBoard02", "west"),
                             (63, G + 2, 41, "posterCalendarWorkingStiff", "west"), (73, G + 2, 55, "wallClockWorking", "north"),
                             (41, G + 1, 78, "posterCats", "east"), (55, G + 1, 66, "targetPoster1", "west")):
        hang_safe(x, y, z, n, side)


HANGINGS = ("posterCalendarWorkingStiff", "signBulletinBoard01", "signBulletinBoard02", "posterSparky", "posterCats",
            "targetPoster1", "targetPoster2", "signSafetyWorkProtection", "signHardHat", "signCaution",
            "signAuthorizedPersonnel", "signStaffOnly", "signGas05", "signGas06", "flagWallHungGadsdenRed",
            "signMiscDangerHazard", "signPrivateProperty", "signGunsWideWarning")


def hang_round(room, n, items=HANGINGS):
    """Up to n things on a room's walls where they fit (furnish.hang refuses doors, windows and corners)."""
    rm = SITE.rooms[room]
    r = random.Random(SITE.base + "hang" + room)
    cells = []
    for side in ("north", "south", "east", "west"):
        cells += [(x, z, side) for x, z in rm.inner(side)]
    r.shuffle(cells)
    done = 0
    for x, z, side in cells:
        if done >= n:
            break
        y = rm.y + r.choice((1, 1, 2))
        if (x, rm.y, z) in SITE.keep and y == rm.y + 1 and False:
            continue
        try:
            f.hang(b, x, y, z, r.choice(items), side)
            done += 1
        except (ValueError, AssertionError, KeyError):
            continue


def conduit_runs(room, every):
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


def more_wall_decor():
    for room, n in (("parts room", 8), ("chop shop", 14), ("salvage shop", 14), ("yard office", 4), ("radio room", 4),
                    ("stockroom", 3), ("lab", 5), ("trailer west", 5), ("trailer east", 5), ("shower shack", 1),
                    ("booth", 2)):
        hang_round(room, n)
    for room, every in (("chop shop", 5), ("salvage shop", 5), ("parts room", 4), ("lab", 4), ("stockroom", 3)):
        conduit_runs(room, every)


def lights_on():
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
    SITE.lot_junk(70)
    r = random.Random(SITE.base + "junk")
    cells = [(x, z) for x in range(10, 86) for z in range(14, 86) if b.name(x, G - 1, z).startswith("terr")
             and b.is_air(x, G, z) and (x, G, z) not in SITE.keep and b.is_air(x, G + 1, z)]
    r.shuffle(cells)
    for x, z in cells[:30]:
        SITE.lay(x, G, z, r.choice(["cntTrashPile01", "cntTrashPile04", "cntTrashPile07", "garbage_decor1",
                                     "garbage_decor2", "decoCarTireFlat", "decoCarTireSmallFlat"]))


def burn_barrels():
    for x, z in ((36, 30), (60, 30), (12, 64), (84, 30), (35, 62)):
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep:
            try_put(x, G, z, "burningBarrel", 0)


def yard_lamps():
    for x, z in ((44, 31), (61, 61), (33, 26), (61, 26)):
        b.stamp("part_streetlight", x, G, z, replace=True)


def no_sleepers():
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest", "questGenerator")):
            b.put(x, y, z, "air")


# ---- the round ----------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, y, z: ("T", (x, y, z))           # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = True
    SITE.route = [
        T(7, LOOK, 11),                                                  # the car stack's hut
        Wk(7, 14, LOOK), Wk(7, 18), Wk(7, 81), Wk(7, 85, LOOK),
        T(7, LOOK, 88),                                                  # the baler's cab
        Wk(10, 88, LOOK), Wk(14, 88), Wk(81, 88), Wk(85, 88, LOOK),
        T(87, LOOK, 87),                                                 # the crane's cab
        Wk(88, 85, LOOK), Wk(88, 81), Wk(88, 18), Wk(88, 14, LOOK),
        T(88, LOOK, 12),                                                 # beside the bus on its stilts
        Wk(85, 11, LOOK), Wk(81, 11), Wk(52, 11), Wk(43, 11), Wk(14, 11), Wk(10, 11, LOOK),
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
    for a, c in zip(pts, pts[1:] + [pts[0]]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < WALK)
        assert c in seen, ("hop off the walk", a, c)


def check_ring_scientist():
    """Every cell three out from the desk is a wall or a door, or lies in the lab."""
    lab = SITE.rooms["lab"]
    bad = []
    for dx in range(-3, 4):
        for dz in range(-3, 4):
            if max(abs(dx), abs(dz)) != 3:
                continue
            x, z = DESK[0] + dx, DESK[2] + dz
            if (x, z) in lab.cells:
                continue
            for y in range(G - 2, G + 3):
                if f.kind(b, x, y, z) in ("free", "ladder", "catwalk") and f.kind(b, x, y + 1, z) in ("free", "ladder", "catwalk") \
                        and f.kind(b, x, y - 1, z) not in ("free", "ladder", "catwalk"):
                    bad.append((x, y, z))
    assert not bad, ("scientist could stand outside the lab", bad)


# ---- detail: faces, scrap, small parts (after the mouldings) --------------------------------------------------------
FACE_SHAPES = ["cubeTrimDestroyed0" + str(i) for i in (1, 2, 3, 4, 5, 6, 8, 9)]


def exposed_side(x, y, z):
    """The one side of a block that looks at open outdoor air, or None."""
    out = [s_ for s_, (dx, dz) in f.STEP.items() if b.inb(x + dx, y, z + dz) and b.is_air(x + dx, y, z + dz)
           and not b.inside[z + dz, y, x + dx]]
    return out[0] if len(out) == 1 else None


def swap(x, y, z, name, side, tex):
    """Swap a cube for a shape facing `side`, or leave it when the shape has no measured front."""
    try:
        rot = shapes.rot_facing(name, side)
    except shapes.UnknownShape as e:
        FAILED.append(("face", (x, y, z, name), str(e)[:60]))
        return False
    put_air(x, y, z)
    b.put(x, y, z, name, rot, tex)
    return True


def bale_faces():
    """Each scrap bale's face: crumpled (the destroyed trim cubes, their ragged patch in another bale's paint), banded
    with a strap or a seam, or plain; the walk's top course keeps its tread."""
    r = random.Random(SITE.base + "faces")
    for (x, z), k in SITE.ring.items():
        if in_tower(x, z):
            continue
        for y in range(G, WALK):
            if b.name(x, y, z) != STEEL:
                continue
            side = exposed_side(x, y, z)
            if side is None:
                continue
            word = int(b.textures[z, y, x])
            main = word & 0xFF
            top = (word >> 0) & 0xFF
            q = r.random()
            if q < 0.32:
                shape = r.choice(FACE_SHAPES)
                tex = paint(main, top=top, bottom=r.choice(BALES))
            elif q < 0.48:
                shape = "cubeTrimHalfSplit"
                tex = paint(main, top=top)
            elif q < 0.58:
                shape = r.choice(("cubeTrimHalfSplitDiagonal", "cubeTrimQuarterEdgeRound", "cubeTrimHalfEdge2"))
                tex = paint(main, top=top)
            elif q < 0.66:
                shape = "cubeTrimHalfEdge"
                tex = paint(main, top=top)
            else:
                continue
            swap(x, y, z, ST + shape, side, tex)


SCRAP = [ST + n for n in ("iBeamBent", "trussingBent", "catwalkV2Bent", "iBeamHalfBroken", "iBeamHalfCenterBroken",
                          "plateDestroyed", "plateDestroyed02", "plateDestroyed03", "plateDiagonalDestroyed",
                          "plateDiagonalDestroyed02", "plateDiagonalDestroyed03", "plateDiagonalDestroyed04",
                          "plateDiagonalDestroyed05", "plateDiagonalDestroyed06", "slopePlateDestroyedRight05",
                          "slopePlateDestroyedLeft06", "slopePlateDestroyedRight07", "slopePlateDestroyedLeft08",
                          "pillar100Destroyed", "pillar50Destroyed", "cubeQuarterBroken", "plateWedge60TipDestroyed",
                          "plateWedge60InclineDestroyed", "plateWedge60TipDestroyed02", "pipeJoint", "pipeStraight",
                          "pipeCorner", "poleQuarterCenteredBroken", "cubeQuarterSideCenteredBroken",
                          "plateWedge60InclineDestroyed02", "railingBroke01", "catwalkV2RailOnlyBentRight",
                          "ladderRoundBroken1", "ladderSquareBroken02")] + \
        [M + n for n in ("plateDestroyed", "plateDestroyed02", "plateDestroyed03", "plateDestroyed02UV",
                         "slopePlateDestroyedLeft05", "slopePlateDestroyedRight06", "sidingBurnt02", "sidingBurnt04",
                         "shantywall01", "shantywall03")]


_POOL = []


def scrap_pool():
    """Every broken, bent and loose piece the game has in steel, sheet, concrete, wood or brick, for the scrap heaps:
    a junkyard collects one of everything."""
    if _POOL:
        return _POOL
    import json as _json
    tab = _json.load(open(Path(shapes.__file__).with_name("shapes.json")))
    tab = tab.get("shapes", tab)
    keep = re.compile(r"Destroyed|Broken|Bent|Debris|^pipe|^iBeam|^trussing|^airDuct|^rebar|^pole|^plateBracket|^wallStud")
    skip = re.compile(r"[Ww]indow|Trap|^cnt|[Cc]ounter|[Cc]abinet|Filler0|cube[357]m|Round[0-9]|3x3|Tile|Chair|Arch|"
                      r"[Ff]ence|Baluster|baluster|stairs|Stairs|Ladder|ladder|Railing|railing|Catwalk|catwalk|Thin|Sewer")
    for name in sorted(tab):
        if not keep.search(name) or skip.search(name):
            continue
        for mat in (("brickShapes",) if name.startswith("brick") else ("woodShapes",) if name.startswith("wood") else
                    ("concreteShapes",) if name.startswith("concrete") else ("steelShapes", "corrugatedMetalShapes",
                                                                             "concreteShapes", "woodShapes")):
            full = f"{mat}:{name}" if not name.startswith(("concretePillar",)) else name
            if b.game.exists(full) and shapes.known(full) and not b.game.multidim(full):
                _POOL.append(full)
                break
    random.Random(SITE.base + "pool").shuffle(_POOL)
    return _POOL


_NEXT = [0]


def scrap_piece(x, y, z, r, paints=(RUST, RUST, GALV, BEIGE, BLUE_M, RED)):
    """One piece of scrap, turned to lean on what's round it: taken in turn from the pool, so the heaps hold one of
    everything before anything repeats. A piece beside a wall or a bale is one that isn't a broken-off chunk (those
    read as what's left of the wall itself)."""
    pool = scrap_pool()
    beside = any(f.solid(b, x + dx, y, z + dz) for dx, dz in f.STEP.values())
    for _ in range(len(pool)):
        name = pool[_NEXT[0] % len(pool)]
        _NEXT[0] += 1
        if not beside or not re.search("Destroyed|Broken|Debris", name):
            break
    if not b.game.exists(name) or not b.is_air(x, y, z) or (x, y, z) in SITE.keep:
        return False
    try:
        f.put_wreck(b, x, y, z, name, tex=paint(r.choice(paints)))
        return True
    except (ValueError, AssertionError, shapes.UnknownShape, KeyError) as e:
        FAILED.append(("scrap", (x, y, z, name), str(e)[:60]))
        return False


def wall_foot():
    """At the bale wall's foot inside: tyre stacks, scrap leaning on the bales, drums, an engine on a pallet."""
    r = random.Random(SITE.base + "foot")
    spots = []
    for (x, z), k in SITE.ring.items():
        if k != DEPTH - 1 or in_tower(x, z, 2):
            continue
        side = outward(x, z)
        ox, oz = f.STEP[f.OPPOSITE[side]]
        cx, cz = x + ox, z + oz
        if b.inb(cx, G, cz) and b.is_air(cx, G, cz) and (cx, G, cz) not in SITE.keep and \
                b.name(cx, G - 1, cz).startswith("terr") and b.is_air(cx, G + 1, cz):
            spots.append((cx, cz))
    r.shuffle(spots)
    for cx, cz in spots[:70]:
        q = r.random()
        if q < 0.5:
            scrap_piece(cx, G, cz, r)
        elif q < 0.75:
            SITE.lay(cx, G, cz, r.choice(["decoCarTireStack", "decoCarTireStack02", "decoCarTirePile", "decoCarTirePile02"]))
        elif q < 0.85:
            SITE.lay(cx, G, cz, r.choice(["cntBarrelOilSingle00", "cntBarrelGenericSingle00", "cntBarrelWhiteSingle00"]))
        else:
            SITE.lay(cx, G, cz, r.choice(["decoCarHoodFlat", "decoCarMotorFlat", "decoCarBackDoorFlat",
                                          "decoCarFrontBumperFlat", "palletBrownBoxesLoose"]))


def scrap_heaps():
    """Small heaps of scrap about the yard: by the garage's bays, behind the wreck rows, at the crusher, the fuel
    point's corner."""
    r = random.Random(SITE.base + "heaps")
    for cx, cz, n in ((58, 32, 6), (34, 64, 7), (14, 78, 6), (86 - 1, 58, 5), (24, 64, 5), (60, 62, 6)):
        cells = [(x, z) for x in range(cx - 2, cx + 3) for z in range(cz - 2, cz + 3)]
        r.shuffle(cells)
        for x, z in cells[:n]:
            if b.name(x, G - 1, z).startswith("terr") or b.name(x, G - 1, z).endswith(":cube"):
                scrap_piece(x, G, z, r)


def machine_faces(box, y0, y1, choices, tex_of=None):
    """Panels, vents and seams on a machine's or a block stack's outer faces."""
    x0, z0, x1, z1 = box
    r = random.Random(f"mach{x0}{z0}")
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(y0, y1 + 1):
                n = b.name(x, y, z)
                if not n.endswith(":cube") or b.rot(x, y, z):
                    continue
                side = exposed_side(x, y, z)
                if side is None or r.random() > 0.55:
                    continue
                word = int(b.textures[z, y, x])
                swap(x, y, z, n.split(":")[0] + ":" + r.choice(choices), side, word if tex_of is None else tex_of)


def tower_detail():
    """The baler body's panels, vents and its hydraulic lines; the crane base's chamfered blocks; braces under the
    bus deck; the stack hut's stovepipe."""
    machine_faces(TOWERS["nw"], G, DECK - 1, ["cubeTrimHalfSplit", "cubeTrimHalfSplitDiagonal", "cubeTrimHalfEdge",
                                              "cubeFacade", "cubeTrimHalfEdge2"])
    machine_faces(TOWERS["ne"], G, DECK - 1, ["cubeTrimQuarterEdgeRound", "cubeTrimHalfSplit", "cubeTrimHalfEdge2",
                                              "cubeTrimDestroyed03", "cubeTrimDestroyed01"])
    # hydraulic lines up the baler's yard face: pipes with a corner over the top into the cab
    for y in range(G, DECK):
        for x, z in ((11, 88),):
            if b.is_air(x, y, z):
                b.put(x, y, z, ST + "pipeStraight", 8, paint(GREY))
    # braces between the bus deck's stilts on the yard faces
    for x, z in ((86, 14), (87, 14), (89, 14), (90, 14)):
        if b.is_air(x, G + 3, z):
            try_put(x, G + 3, z, ST + "poleCross", rot_thin(ST + "poleCross", "z"), paint(RUST))
    for z in (12, 13):
        if b.is_air(85, G + 3, z):
            try_put(85, G + 3, z, ST + "poleCross", rot_thin(ST + "poleCross", "x"), paint(RUST))


def thin_walls(box, mat, ylo, yhi):
    """Sheet walls are sheet: each plain wall cube of `mat` with open air on one side becomes a half block on that
    side, its paint kept."""
    x0, z0, x1, z1 = box
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            if not (x in (x0, x1) or z in (z0, z1)):
                continue
            for y in range(ylo, yhi + 1):
                if b.name(x, y, z) != mat + "cube" or b.rot(x, y, z):
                    continue
                out = [s_ for s_, (dx, dz) in f.STEP.items() if b.inb(x + dx, y, z + dz) and b.is_air(x + dx, y, z + dz)
                       and not b.inside[z + dz, y, x + dx]]
                if len(out) != 1:
                    continue
                old = int(b.textures[z, y, x])
                outer = (old >> (8 * ("top", "bottom", "north", "west", "south", "east").index(out[0]))) & 0xFF
                b.put(x, y, z, "air")
                d.put_toward(b, x, y, z, mat + "cubeHalf", out[0], tex=paint(outer or (old & 0xFF)))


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


def door_trim(x, y, z, face, tex=0, material=ST, top=False):
    dx, dz = f.STEP[face]
    sides = ("east", "west") if face in ("north", "south") else ("north", "south")
    for side in sides:
        sx, sz = f.STEP[side]
        jx, jz = x + dx - sx, z + dz - sz
        for yy in (y, y + 1):
            pt(jx, yy, jz, material + "doorTrim1m", f.OPPOSITE[face], side, tex=tex)
    if top:
        pt(x + dx, y + 2, z + dz, material + "doorTrimTop", f.OPPOSITE[face], tex=tex)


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
    """Sheet walls thinned; courses, window trim, door trim, downpipes, the garage's posts and the trailers' stripes."""
    thin_walls(GA, M, G + 1, GA_TOP - 1)
    for box, stripe in ((TA, 156), (TB, 153)):
        x0, z0, x1, z1 = box
        d.course(b, x0, x1, z0, z1, G + 2, shape="cubeTrimHalfSplit", strip=stripe)
        thin_walls(box, M, G, G + 2)
        d.trim_windows(b, x0, x1, z0, z1, G, G + 2, material="steelShapes", tex=paint(WHITE_M))
    thin_walls((70, 66, 74, 71), M, G, G + 2)
    d.course(b, GA[0], GA[2], GA[1], GA[3], G, shape="cubeTrimHalfSplit", strip=DGREY)
    d.trim_windows(b, GA[0], GA[2], GA[1], GA[3], G, GA_TOP - 1, material="steelShapes", tex=paint(GREY))
    d.course(b, OF[0], OF[2], OF[1], OF[3], OF_TOP - 1, shape="cubeTrimHalfEdge", strip=CONC)
    door_trim(OF[0] + 8, G, OF[1], "south", tex=paint(GREY), top=False)
    door_trim(53, G, OF[3], "north", tex=paint(GREY), top=True)
    door_trim(GA[0] + 4, G, GA[1], "south", tex=paint(GREY), top=True)
    door_trim(TA[2], G, 72, "east", tex=paint(WHITE_M), top=True)
    door_trim(TB[0], G, 72, "west", tex=paint(WHITE_M), top=True)
    for x, z, top in ((OF[0] - 1, OF[1] - 1, OF_TOP), (OF[2] + 1, OF[3] + 1, OF_TOP), (GA[0] - 1, GA[3] + 1, GA_TOP),
                      (GA[2] + 1, GA[1] - 1, GA_TOP)):
        downpipe(x, z, top, GREY)
    # the bays' heads: an I-beam lintel over each open bay
    for zz in (36, 48):
        for z in range(zz, zz + 4):
            if b.is_air(GA[0] - 1, G + 4, z):
                b.put(GA[0] - 1, G + 4, z, ST + "iBeamCentered", rot_axis("z"), paint(YELLOW))
    # the trailers' hitches and the jacks under their ends, tyres under them
    for x0, z0, x1, z1 in (TA, TB):
        cx = (x0 + x1) // 2
        pt(cx, G, z0 - 1, ST + "pillar50", tex=paint(RUST))
        pt(cx, G, z0 - 2, ST + "halfPillar50", tex=paint(RUST))
    # louvres and vents in the gables
    for x, z in ((GA[0] + 11, GA[1]), (GA[0] + 11, GA[3])):
        for y in range(GA_TOP + 1, GA_TOP + 5):
            if b.name(x, y, z).startswith(M) and b.name(x, y, z).endswith(":cube"):
                b.put(x, y, z, M + "cubeHeatVent", 0, paint(RUST))
                break


def inside_detail():
    """Dados and picture rails in the rooms, cracked tiles, conduit."""
    r = random.Random(SITE.base + "inside")
    for room, a, c in (("parts room", "cubeTrimHalfEdge", "cubeTrimHalfSplit"), ("yard office", "cubeTrimHalfEdge2", "cubeTrimHalfSplit"),
                       ("radio room", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("stockroom", "cubeTrimHalfSplit", "cubeTrimHalfEdge"),
                       ("lab", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("chop shop", "cubeTrimHalfEdge2", "cubeTrimHalfSplit"),
                       ("salvage shop", "cubeTrimHalfEdge2", "cubeTrimHalfSplit"), ("trailer west", "cubeTrimHalfSplit", "cubeTrimHalfEdge"),
                       ("trailer east", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("shower shack", "cubeTrimHalfSplit", "cubeTrimHalfEdge"),
                       ("booth", "cubeTrimHalfSplit", "cubeTrimHalfEdge"), ("cage", "cubeTrimHalfEdge2", "cubeTrimHalfEdge")):
        try:
            rm = SITE.rooms[room]
            if rm.h >= 4:
                wall_band(room, G + 2, a)
            wall_band(room, G + 1, c)
        except Exception as e:                   # noqa: BLE001
            FAILED.append(("band", room, str(e)[:80]))
    for name, k in (("parts room", 4), ("lab", 3), ("yard office", 2), ("chop shop", 5)):
        room = SITE.rooms[name]
        cells = [(x, z) for x, z in room.cells if b.name(x, room.y - 1, z).endswith(":cube") and b.is_air(x, room.y, z)]
        for x, z in r.sample(cells, min(k, len(cells))):
            b.put(x, room.y - 1, z, b.name(x, room.y - 1, z).split(":")[0] + ":cubeTileBroken", 0,
                  int(b.textures[z, room.y - 1, x]))


def ground_marks():
    """Paint on the drive and the lane, drains, a manhole, kerbs at the office, oil on the concrete."""
    for z in range(1, 33, 3):
        pt(47, G, z, C + "roadPaintDashCNTR", "bottom", tex=paint(YELLOW)) if (47, G, z) not in VEHICLE_CELLS else None
    for x in range(12, 84, 5):
        if not GATE[0] - 1 <= x <= GATE[1] + 1:
            pt(x, G, 27, C + "roadPaintDash", "bottom", tex=paint(WHITE))
    pt(48, G, 30, C + "roadPaintArrowStraight", "bottom", tex=paint(WHITE))
    for x, z in ((44, 25), (51, 25)):
        put_air(x, G - 1, z)
        b.put(x, G - 1, z, C + "cubeDrainStraight", 0, paint(CONC))
    pt(36, G, 27, ST + "plateRound", "bottom", tex=paint(RUST))
    pt(72, G, 27, ST + "plateRound", "bottom", tex=paint(RUST))
    for x in range(OF[0], OF[2] + 1):
        if b.is_air(x, G, OF[1] - 3) and (x, G, OF[1] - 3) not in SITE.keep and not GATE[0] <= x <= GATE[1]:
            pt(x, G, OF[1] - 3, C + "sidewalkCurb", "bottom", tex=paint(CONC))
    for x, z, s_ in ((30, 25, "plateSidewalkCrooked"), (60, 25, "plateSidewalkBroke01"), (55, 31, "plateSidewalkBroke02")):
        pt(x, G, z, C + s_, "bottom", tex=paint(CONC))
    for x, z in ((43, 3), (52, 3), (44, 7), (51, 7)):
        pt(x, G, z, C + "cone", tex=paint(ORANGE))
    for x, z in ((61, 24), (69, 24)):
        pt(x, G, z, C + "halfPillar50", "bottom", tex=paint(YELLOW))


def yard_parts():
    """Sawhorses with parts on them, an engine stand, the jersey barriers by the gate, a tarp over a stack, a flag
    of sheet on a pole: the small things a working yard has."""
    for x, z in ((29, 23), (35, 23)):                    # jersey barriers along the pen's front
        pt(x, G, z, C + "cubeHalf", "bottom", tex=paint(CONC))
    for x, z in ((57, 31), (58, 34)):
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep:
            try_put(x, G, z, W + "sawhorse", 0, paint(OLD))
    # a tarp thrown over a bale stack in the bale yard, weighted at the corners
    for dx, dz, sh, side in ((0, -1, "slopePlate01", "south"), (1, -1, "slopePlate02", "south")):
        x, z = 33 + dx, 74 + dz
        if b.is_air(x, G, z):
            try_put(x, G, z, M + sh, {"north": 0, "east": 1, "south": 2, "west": 3}[side], paint(GREEN))
    # the yard's radio aerial beside the office's radio room
    for y in range(G, G + 10):
        if b.is_air(38, y, 56):
            b.put(38, y, 56, ST + ("pillar0.05Double" if y < G + 9 else "pillar0.0125Centered"), 0, paint(GREY))
    b.put(38, G - 1, 56, C + "cube", 0, paint(CONC))
    # an engine on a stand by the garage bay, a parts trolley
    pt(60, G, 44, ST + "halfPillar50", tex=paint(RUST))
    SITE.lay(60, G + 1, 44, "decoCarMotorFlat") if b.name(60, G, 44).endswith("halfPillar50") else None
    pt(60, G, 52, ST + "cubeFrame", tex=paint(RUST))
    # catwalk plate grates over the drains at the fuel point and a manhole at the camp
    pt(65, G, 23, ST + "catwalkV2", "bottom", tex=paint(RUST))
    pt(48, G, 64, ST + "plateRound", "bottom", tex=paint(RUST))
    # a scaffold against the garage's north wall where someone was patching the sheet
    for y in (G, G + 1, G + 2, G + 3):
        pt(70, y, GA[3] + 1, ST + "scaffoldingRails", "south", tex=paint(GREY))
        pt(71, y, GA[3] + 1, ST + "scaffoldingRails", "south", tex=paint(GREY))
    pt(70, G + 4, GA[3] + 1, W + "scaffoldingPlank", "bottom", tex=paint(ROUGH))
    pt(71, G + 4, GA[3] + 1, W + "scaffoldingPlank", "bottom", tex=paint(ROUGH))
    for y in (G + 1, G + 2):
        if b.is_air(69, y, GA[3] + 1):
            try_put(69, y, GA[3] + 1, ST + ("poleCross" if y == G + 1 else "poleCrossHalf"), rot_thin(ST + "poleCross", "z"),
                    paint(GREY))

def price_board():
    """The yard's price board by the lane: WE BUY SCRAP over the day's prices, hand-lettered on sheet on two posts."""
    x0, z, y = 63, 24, G + 2
    rows = (("we buy scrap", y + 2, YELLOW, DGREY), ("iron 2 brass 9", y + 1, WHITE, DGREY),
            ("copper 14 lead 3", y, WHITE, DGREY))
    for text, yy, bg, ink in rows:
        for j in range(-1, 17):
            b.put(x0 + j, yy, z + 1, SHEET, 0, paint(bg))
        letters(text, x0 + (16 - len(text)) // 2, yy, z, "south", ink if text[0] == "w" else RED)
    for x in (x0 - 1, x0 + 16):
        for yy in range(G, y):
            b.put(x, yy, z + 1, ST + "pillar100", 0, paint(RUST))
    keep_box(x0 - 1, z, x0 + 16, z)
    sign_board("fuel", 66, 14, G + 2, "north", bg=RED, ink=WHITE)
    keep_box(62, 15, 67, 15)


def tarps_and_ducts():
    """A tarp thrown over a tyre pile, weighted at its corners; ducts on the garage roof's ridge; the trailers' door
    canopies on brackets; awning tips on the office's front awning."""
    for dx, dz, sh, side in ((0, 0, "slopePlate01", "south"), (1, 0, "slopePlate02", "south"),
                             (0, 2, "slopePlate03", "north"), (1, 2, "slopePlate04", "north")):
        x, z = 24 + dx, 62 + dz
        if b.is_air(x, G, z) and (x, G, z) not in SITE.keep:
            try_put(x, G, z, M + sh, {"north": 0, "east": 1, "south": 2, "west": 3}[side], paint(BLUE_M))
    for x, z in ((24, 63), (25, 63)):
        SITE.lay(x, G, z, "decoCarTirePile")
    for x0, z0, x1, z1 in (TA, TB):                     # door canopies: a sheet plate on two brackets
        dx = 1 if x0 == TA[0] else -1
        wx = x1 if dx > 0 else x0
        for z in (71, 72, 73):
            if b.is_air(wx + dx, G + 2, z):
                d.put_toward(b, wx + dx, G + 2, z, M + "plateHalf", "top", "west" if dx > 0 else "east", tex=paint(RUST))
        for z in (71, 73):
            pt(wx + dx, G + 1, z, W + "bracket", "west" if dx > 0 else "east", tex=paint(WHITE_M))
    for x in range(44, 53):                              # the office awning's front edge
        pt(x, G + 2, OF[1] - 3, M + "awningTip", "south", tex=paint(RUST))
    # the trailers' windows: a broken pane or two, a boarded one
    r = random.Random(SITE.base + "panes")
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        n = b.name(x, y, z)
        if n in (M + "window01Broken", M + "window01Broken02") and r.random() < 0.6:
            b.put(x, y, z, M + r.choice(("window01Broken03", "window01Broken04", "window01Broken05")), b.rot(x, y, z))
    # ducts along the garage's roof ridge: the old spray booth's extraction
    for x in range(70, 76):
        for y in range(GA_TOP + 1, SY - 1):
            if b.is_air(x, y, 44) and not b.is_air(x, y - 1, 44):
                b.put(x, y, 44, ST + ("airDuctHalfRampCap" if x == 75 else "airDuctHalf"), 1, paint(GREY))
                break
    # eave brackets under the office roof and the cinder-block quoins
    for z in range(OF[1] + 2, OF[3] - 1, 4):
        for x, side in ((OF[0] - 1, "west"), (OF[2] + 1, "east")):
            if b.is_air(x, OF_TOP, z):
                try_put(x, OF_TOP, z, ST + "bracketDouble", shapes.rot_facing("bracketDouble", side), paint(GREY))
    # the drain on the lane, a road arrow by the garage
    pt(80, G, 28, C + "roadPaintArrowLeft", "bottom", tex=paint(WHITE))
    pt(GATE[0] + 2, G, 13, C + "roadPaintQuarterCentered", "bottom", tex=paint(WHITE))
    pt(GATE[0] + 3, G, 13, C + "roadPaintQuarterCentered", "bottom", tex=paint(WHITE))
    for x, z in ((OF[0] - 1, OF[1] - 3), (OF[2] + 1, OF[1] - 3)):
        pt(x, G, z, C + "sidewalkCurbCorner", "bottom", tex=paint(CONC))
    # the bus deck's lean-to: knee braces from the posts, plate brackets
    for x in (86, 90):
        if b.is_air(x, LOOK + 2, 14):
            try_put(x, LOOK + 2, 14, ST + "poleSupport", rot_thin(ST + "poleSupport", "z"), paint(RUST))


def small_parts():
    """Bollards at the bay corners and the office front, stovepipes with caps and flanges on the trailers, the
    crane mast's ladder, bars on Doc's windows, a sand heap by the garage, the awning's brackets."""
    for x, z, sh in ((GA[0] - 1, 35, "quarterPillar1m"), (GA[0] - 1, 40, "quarterPillar1m"), (GA[0] - 1, 47, "halfPillar1m"),
                     (GA[0] - 1, 52, "halfPillar1m"), (OF[0] + 4, OF[1] - 4, "halfPillar50"), (OF[2] - 4, OF[1] - 4, "halfPillar50")):
        if (x, G, z) not in SITE.keep:
            pt(x, G, z, C + sh, "bottom", tex=paint(YELLOW))
    for x, z in ((TA[0] - 1, 76), (TB[2] + 1, 76)):      # stovepipes up the trailers' outer walls
        pt(x, G, z, ST + "pipeFlange", tex=paint(DGREY)) if b.game.exists(ST + "pipeFlange") else None
        for y in range(G + 1, G + 5):
            if b.is_air(x, y, z):
                b.put(x, y, z, ST + "pipeStraight", 8, paint(DGREY))
        if b.is_air(x, G + 5, z):
            b.put(x, G + 5, z, ST + "pipeCap", 0, paint(DGREY))
    for x in range(OF[0], OF[2] + 1):                    # bars on the lab's windows
        if b.name(x, G + 2, OF[3]).startswith(M + "window"):
            pt(x, G + 2, OF[3] + 1, ST + "bars", "south", tex=paint(DGREY))
    sx, sz = 60, 38                                      # a heap of sand by the garage's bay, a shovel's worth gone
    heap = {(0, 0): ("cubeHalf", ("bottom",)), (1, 0): ("ramp", "east"), (-1, 0): ("ramp", "west"),
            (0, 1): ("ramp", "north"), (0, -1): ("ramp", "south"), (1, 1): ("wedge60", "north"),
            (-1, 1): ("cornerRound", None), (1, -1): ("cubeEighth", ("bottom",))}
    for (dx, dz), (shape, how) in heap.items():
        x, z = sx + dx, sz + dz
        if (x, G, z) in SITE.keep:
            continue
        if isinstance(how, tuple):
            pt(x, G, z, C + shape, *how, tex=paint(45))
        elif how:
            pf(x, G, z, C + shape, how, tex=paint(45))
        else:
            pt(x, G, z, C + shape, tex=paint(45))
    for x in range(45, 52, 2):                           # brackets under the office awning
        if b.is_air(x, G + 2, OF[1] - 1):
            pt(x, G + 2, OF[1] - 1, ST + "plateBracketCentered", "top", tex=paint(RUST))
    for x in (44, 52):
        if b.is_air(x, G + 2, OF[1] - 1):
            try_put(x, G + 2, OF[1] - 1, ST + "poleSupport2", rot_thin(ST + "poleSupport2", "x"), paint(RUST))
    pt(37, G, 30, C + "cubeEighthCentered", "bottom", tex=paint(CONC))
    pt(58, G, 26, C + "plateCentered", tex=paint(CONC))
    for x, z in ((44, 27), (51, 27)):
        if b.name(x, G - 1, z) == "terrAsphalt":
            put_air(x, G - 1, z)
            b.put(x, G - 1, z, C + ("cubeDrainTee" if x < 48 else "cubeDrainEndCap"), 0, paint(CONC))


def broken_rails():
    """A few lengths of the walk's rail bent and broken where something hit it, a post for the dog's chain, the old
    pump island's pipe stub."""
    for x, z in ((30, 12), (66, 87), (8, 40)):
        n = b.name(x, WALK, z)
        if n.startswith(ST + "railing"):
            rot = b.rot(x, WALK, z)
            b.put(x, WALK, z, ST + "railingBroke01", rot, paint(RUST))
    pt(55, G, 16, ST + "pillar25", tex=paint(RUST))
    pt(61, G, 19, ST + "polePlate", "bottom", tex=paint(RUST))


def rails_on_decks():
    """Pipe rails round the tower decks, open where the steps arrive."""
    deck_rails("sw", skip={(7, 14), (8, 14), (10, 11), (10, 12)})
    deck_rails("nw", skip={(7, 85), (8, 85), (10, 87), (10, 88)})
    deck_rails("ne", skip={(87, 85), (88, 85), (85, 87), (85, 88), (87, 86)})
    deck_rails("se", skip={(87, 14), (88, 14), (85, 11), (85, 12)})


def perimeter():
    ground()
    SITE.ring = ring_cells()
    car_wall()
    bale_lines()
    gate_bridge()
    tower_round_out()
    flights()


BUILD = [approach, office, garage, gate_court, holding_pen, fuel_point, price_board, wreck_rows, bale_yard, trailers, mess,
         bunk_bus, latrine, scrap_mountain, office_inside, lab, garage_inside]
AFTER = [bale_faces, parapet_rebar, tower_detail, buildings_outside, inside_detail, yard_lamps, burn_barrels,
         wall_decor, more_wall_decor, wall_foot, scrap_heaps, ground_marks, yard_parts, more_junk, graffiti,
         tarps_and_ducts, small_parts, rails_on_decks]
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
    for fn in SITE.after_mouldings + AFTER + [walk_rails, broken_rails]:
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
    SITE.after_mouldings += AFTER + [walk_rails, broken_rails, no_sleepers]
    round_()
    SITE.desk = DESK
    SITE.entry = (47, G, 1)
    SITE.road_exit(GATE[0], 0, w=GATE[1] - GATE[0] + 1)
    SITE.finish(RAW)
    check_walk()
    check_ring_scientist()
    for r, spot, room in scientist_spots():
        print("SCIENTIST rot", r, spot, room)
    for x in FAILED:
        print("FAILED", *x)


if __name__ == "__main__":
    quick() if "--quick" in sys.argv else main()
