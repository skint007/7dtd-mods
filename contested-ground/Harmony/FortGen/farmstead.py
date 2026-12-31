"""cg_base_farmstead: the tier 2 fort. A working farm that survivors fortified: a spiked log palisade on a fieldstone
footing round the farm, a plank fighting step on timber legs inside it, an enclosed log blockhouse with a roofed
lookout in each corner, and a timber gatehouse over an open cart lane on the south side. Inside: the farmhouse
(the quartermaster's farm office, the mess kitchen, bunk rooms and a washroom upstairs), the red barn with the
workshop, empty stalls and a hay loft, the fenced crop field, the well, the chicken run and the woodpile.

Plan (x east, z north, the gate on the south):
- Palisade ring on x/z = 2 and 49: a fieldstone course at y 3, vanilla's spiked log panels (3 wide) on it with a
  sharpened log post between every pair. The fighting step is two plank lanes inside it (3-4 and 47-48) laid at
  y 6 and walked at y 7 (WALK), on log legs; the yard runs under it.
- Blockhouses 5x5 in the corners (x/z 2-6 and 45-49): log-cornered timber walls on the footing, a store room in the
  bottom, the deck walked at y 10 (DECK) behind a waist-high plank wall, a shingled gable roof on posts. Three
  steps up from the walk on both sides, on its inner lane, with a cribbed buttress on the outer lane.
- The gate is x 35-38 on the south wall: an open lane three high under the walk, which crosses it on a plank
  bridge, so the sentry round is a loop: SW -> S (over the gate) -> SE -> E -> NE -> N -> NW -> W -> SW.
- Farmhouse (x 7-23, z 31-42, a porch along its front): ground floor farm office with the counter (the desk at
  10, 3, 35), the radio and pantry room behind it, the hall with the stairs, the kitchen and mess table; upstairs
  two bunk rooms and the washroom.
- Barn (x 30-43, z 25-43): big doors on the gate's lane, the workshop (workbench, forge, chemistry station) along
  its east wall, stalls and the feed store under the hay loft, the loft up a flight on the west wall.
- Yard: the crop field (x 7-24, z 7-23) in a picket fence, the well and trough between house and barn, the chicken
  run east of the lane, the tractor and cement mixer by the barn, the dew collector and woodpile behind the house.

No sleepers, no loot room, no traps, no locked doors.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import W                                          # noqa: E402
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

S = 52
SITE = FortSite("cg_base_farmstead", 2, (S, 22, S), theme="cgfort")
b = SITE.b
rng = SITE.rng

LO, HI = 2, S - 3          # palisade ring
FOOT = GROUND              # fieldstone course under the palisade and the blockhouses
WALK = GROUND + 4          # fighting step feet (planks at WALK - 1)
DECK = WALK + 3            # blockhouse deck feet (deck at DECK - 1)
GATE = (35, 38)            # the cart lane through the south wall (x)
GPOST = (GATE[0] - 1, GATE[1] + 1)

STONE = "cobblestoneShapes:cube"
FIELDSTONE = paint(33)     # stones_large: the cobblestone's own look on every face (a baseboard keeps it too)
LOG = "woodLogPillar100"   # a round log standing up (bark)
WOOD = W + "cube"
PLANK = W + "scaffoldingPlank"
RAIL = W + "catwalkV2RailOnly"
STAIR = W + "stairsFilledVerticalUV"
BLACK = 12                 # Wood_black: weathered timber (posts, beams)
ROUGH = 11                 # Rough_cut_wood: stairs, decks, planking
SIDING = 21                # Siding_white: the farmhouse
BARN = 56                  # Barnwood: the barn's red boards
TRIM = 23                  # Wood_painted1: the barn's trim
SHINGLE = 66               # the farmhouse roof
TIN = 136                  # Green_metal_roof: the barn roof
OLD_SHINGLE = 55           # Shingles_old: the blockhouse roofs

TOWERS = {"sw": (2, 2), "se": (HI - 4, 2), "ne": (HI - 4, HI - 4), "nw": (2, HI - 4)}   # low corners, 5x5


def in_tower(x, z):
    return any(x0 <= x <= x0 + 4 and z0 <= z <= z0 + 4 for x0, z0 in TOWERS.values())


def scar(x, y, z, out, tex):
    """A wall block with its outer face broken up (cubeTrimDestroyed): weather and old damage that leaves the wall
    standing."""
    d.put_facing(b, x, y, z, W + rng.choice(["cubeTrimDestroyed01", "cubeTrimDestroyed03", "cubeTrimDestroyed04",
                                             "cubeTrimDestroyed08"]), out, tex=tex)


def logs(x, z, y0, y1, cone=False):
    for y in range(y0, y1 + 1):
        b.put(x, y, z, LOG, 0)
    if cone:
        b.put(x, y1 + 1, z, W + "cone", 0, paint(ROUGH))


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    # the lane from the road through the gate to the barn doors, and the farmyard round the well
    b.fill(GATE[0], GROUND - 1, 0, GATE[1], GROUND - 1, 24, "terrGravel")
    b.fill(24, GROUND - 1, 20, 34, GROUND - 1, 30, "terrGravel")
    b.fill(15, GROUND - 1, 24, 23, GROUND - 1, 27, "terrGravel")       # the path to the porch steps
    # worked soil in the field, a trodden patch in the chicken run and by the woodpile
    b.fill(7, GROUND - 1, 7, 24, GROUND - 1, 23, "terrDirt")
    b.fill(40, GROUND - 1, 9, 46, GROUND - 1, 15, "terrDirt")


# ---- palisade, fighting step, blockhouses -----------------------------------------------------------------------------
PANELS = ["logWallLeftSpikes", "logWallRightSpikes", "logWallLeftSpikes2", "logWallRightSpikes2"]


def patch(cells, out):
    """A breach in the palisade boarded up: barricade boards on the footing, their top course broken off."""
    for k, (x, z) in enumerate(cells):
        top = FOOT + (3 if k == 1 else 4)
        for y in range(FOOT + 1, top):
            b.put(x, y, z, WOOD, 0, paint(125))
        scar(x, top, z, out, paint(125))


def palisade_run(cells, along, out, patches=()):
    """Two spiked panels then a sharpened post, along a straight run of ring cells (a panel is three wide, its
    parent the middle cell); a run that doesn't come out even ends in posts. `patches`: panels (counted along the
    run) that were breached and boarded up."""
    rot0 = 0 if along == "x" else 1
    i = n = 0
    while i < len(cells):
        left = len(cells) - i
        unit = i % 7
        if unit in (0, 3) and left >= 3:
            if n in patches:
                patch(cells[i:i + 3], out)
            else:
                x, z = cells[i + 1]
                name = rng.choice(PANELS)
                b.put(x, FOOT + 1, z, name, rot0 + 2 * rng.randrange(2))
            i += 3
            n += 1
        else:
            x, z = cells[i]
            logs(x, z, FOOT + 1, FOOT + 4, cone=True)
            i += 1


def footing_trim():
    """The fieldstone under the panels shows a split trim face outward (the panels are props: the stone is the
    wall's top course there)."""
    sides = {"south": [(x, LO) for x in range(LO, HI + 1)], "north": [(x, HI) for x in range(LO, HI + 1)],
             "west": [(LO, z) for z in range(LO + 1, HI)], "east": [(HI, z) for z in range(LO + 1, HI)]}
    for out, cells in sides.items():
        for x, z in cells:
            above = b.name(x, FOOT + 1, z)
            if b.name(x, FOOT, z) == STONE and (above == "child" or above.startswith("logWall")):
                d.put_facing(b, x, FOOT, z, "cobblestoneShapes:cubeTrimHalfSplit", out, tex=FIELDSTONE)


def palisade():
    """The fieldstone course round the ring, the panels on it between the blockhouses and either side of the gate."""
    for x in range(LO, HI + 1):
        for z in range(LO, HI + 1):
            on = x in (LO, HI) or z in (LO, HI)
            if on and not (z == LO and GATE[0] <= x <= GATE[1]):
                b.put(x, FOOT, z, STONE, 0, FIELDSTONE)
    t = 5
    side = list(range(LO + t, HI - t + 1))                          # 7..44 between the blockhouses
    palisade_run([(LO, z) for z in side], "z", "west", patches=(6,))
    palisade_run([(HI, z) for z in side], "z", "east", patches=(3,))
    palisade_run([(x, HI) for x in side], "x", "north", patches=(8,))
    palisade_run([(x, LO) for x in range(LO + t, GPOST[0])], "x", "south")
    palisade_run([(x, LO) for x in range(GPOST[1] + 1, HI - t + 1)], "x", "south")
    footing_trim()


def walk_cell(x, z):
    """A cell of the fighting step: the two lanes inside the ring, outside the blockhouses."""
    if in_tower(x, z) or not (LO < x < HI and LO < z < HI):
        return False
    return x in (LO + 1, LO + 2, HI - 2, HI - 1) or z in (LO + 1, LO + 2, HI - 2, HI - 1)


def inner_lane(x, z):
    return x in (LO + 2, HI - 2) or z in (LO + 2, HI - 2)


def fighting_step():
    """Planks at WALK - 1 (walked at WALK), on log legs every fourth cell of each lane; the legs' tops are flush
    with the planks. None in the gate's lane, which the planks bridge between the gate posts."""
    for x in range(LO + 1, HI):
        for z in range(LO + 1, HI):
            if not walk_cell(x, z):
                continue
            along = z if x in (LO + 1, LO + 2, HI - 2, HI - 1) else x
            leg = (along % 4 == (0 if inner_lane(x, z) else 2))
            if z in (LO + 1, LO + 2) and GPOST[0] - 1 <= x <= GPOST[1] + 1:
                leg = x in GPOST                                    # the gate posts carry the bridge
            if leg:
                logs(x, z, GROUND, WALK - 1)
            else:
                b.put(x, WALK - 1, z, PLANK, 0)


def gate():
    """A heavy timber frame over the lane: square posts on the ring and inside the walk, a beam over the lane with
    a row of sharpened logs on it (the bridge's breastwork), and a shingled roof over the bridge."""
    for x in GPOST:
        for z in (LO, LO + 3):
            for y in range(GROUND, WALK + 3):
                b.put(x, y, z, W + "pillar100", 0, paint(BLACK))
    for x in range(GATE[0], GATE[1] + 1):
        b.put(x, WALK - 1, LO, WOOD, 0, paint(BLACK))               # the beam over the lane
        logs(x, LO, WALK, WALK, cone=True)
    for x, side in ((GATE[0], "west"), (GATE[1], "east")):          # knee braces from the posts to the beam
        # rotation 0 leans from a post on the west up to the beam, 2 from one on the east (rendered)
        b.put(x, WALK - 2, LO, W + "poleSupport", 0 if side == "west" else 2, paint(BLACK))
    top = WALK + 3
    d.gable_roof(b, GPOST[0] - 1, GPOST[1] + 1, LO - 1, LO + 4, top, ridge="x", pitch="steep", material="woodShapes",
                 tex=paint(OLD_SHINGLE), ends="woodShapes", ends_tex=paint(ROUGH), inset=1)


def towers():
    """Each blockhouse: the fieldstone course, timber walls with a round log at each corner, a store room inside;
    the deck on them, a half-thick plank wall round it at waist height between square posts, and a gable roof on
    the posts (resting on their heads, not hung off their sides)."""
    for name, (x0, z0) in TOWERS.items():
        x1, z1 = x0 + 4, z0 + 4
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                edge = x in (x0, x1) or z in (z0, z1)
                corner = x in (x0, x1) and z in (z0, z1)
                if edge:
                    b.put(x, FOOT, z, STONE, 0, FIELDSTONE)
                    logs(x, z, FOOT + 1, DECK - 2)          # round logs stood side by side
                else:
                    b.put(x, GROUND - 1, z, WOOD, 0, paint(ROUGH))   # the store's plank floor
                b.put(x, DECK - 1, z, WOOD, 0, paint(ROUGH))
        # the lookout: posts at the corners and the middle of the two outer sides, the waist wall between them
        ox = x0 if x0 == LO else x1
        oz = z0 if z0 == LO else z1
        posts = {(x0, z0), (x1, z0), (x0, z1), (x1, z1), (ox, z0 + 2), (x0 + 2, oz)}
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if not (x in (x0, x1) or z in (z0, z1)):
                    continue
                if (x, z) in posts:
                    for y in (DECK, DECK + 1):
                        b.put(x, y, z, W + "pillar100", 0, paint(BLACK))
                else:
                    out = "west" if x == x0 else "east" if x == x1 else "south" if z == z0 else "north"
                    d.put_toward(b, x, DECK, z, W + "cubeHalf", out, tex=paint(ROUGH))
        # a tie beam across the attic for the lantern, between the gable ends
        for x in range(x0 + 1, x1):
            b.put(x, DECK + 2, z0 + 2, WOOD, 0, paint(BLACK))
        d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, DECK + 2, ridge="x", pitch="steep", material="woodShapes",
                     tex=paint(OLD_SHINGLE), ends="woodShapes", ends_tex=paint(ROUGH), inset=1)
        # the store room in the bottom, its doorway on the yard side
        ix = x1 if x0 == LO else x0
        iz = z1 if z0 == LO else z0
        SITE.room(f"store_{name}", "magazine", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=5, floor=ROUGH, wall=BLACK,
                  ceil=ROUGH, lights=0, dress=0.6, baseboard=BLACK)
        dz = 1 if iz == z0 else -1
        SITE.opening(ix, iz + dz, ix, iz + dz, GROUND, h=2)
        step = 1 if ix == x0 else -1                        # into the store
        SITE.keep |= {(ix + step, GROUND, iz + dz), (ix - step, GROUND, iz + dz)}


def tower_detail():
    """After the mouldings: the deck's edge as a trim course over the log walls, one board of it broken."""
    for name, (x0, z0) in TOWERS.items():
        d.course(b, x0, x0 + 4, z0, z0 + 4, DECK - 1, strip=BLACK)
        x, z = x0 + 1, (z0 if z0 == LO else z0 + 4)
        scar(x, DECK - 1, z, "south" if z0 == LO else "north", paint(ROUGH))


# ---- stairs ---------------------------------------------------------------------------------------------------------
FLIGHTS = [
    # (x, z of the first step, climb, the outer-lane coordinate the buttress takes)
    (LO + 2, LO + 7, "south", ("x", LO + 1)), (LO + 7, LO + 2, "west", ("z", LO + 1)),        # SW
    (HI - 7, LO + 2, "east", ("z", LO + 1)), (HI - 2, LO + 7, "south", ("x", HI - 1)),        # SE
    (HI - 2, HI - 7, "north", ("x", HI - 1)), (HI - 7, HI - 2, "east", ("z", HI - 1)),        # NE
    (LO + 7, HI - 2, "west", ("z", HI - 1)), (LO + 2, HI - 7, "north", ("x", LO + 1)),        # NW
]


def tower_stairs():
    """Three steps from the walk up to each deck, on the walk's inner lane, arriving at the opening in the waist
    wall; the planks under the flight make way so it is filled to the ground, and the outer lane beside it is
    cribbed up with it."""
    SITE.after_mouldings.append(tower_detail)
    for x, z, climb, (axis, outer) in FLIGHTS:
        dx, dz = f.STEP[climb]
        for i in range(3):
            cx, cz = x + dx * i, z + dz * i
            ox, oz = (outer, cz) if axis == "x" else (cx, outer)
            for c in ((cx, cz), (ox, oz)):
                for y in range(GROUND, WALK + 3):
                    if not b.is_air(c[0], y, c[1]):
                        b.put(c[0], y, c[1], "air")
        f.stair_flight(b, x, WALK, z, climb, 3, width=1, name=STAIR, fill=WOOD, tex=paint(ROUGH))
        for i in range(3):
            cx, cz = x + dx * i, z + dz * i
            for y in range(GROUND, WALK):
                b.put(cx, y, cz, WOOD, 0, paint(ROUGH))
            ox, oz = (outer, cz) if axis == "x" else (cx, outer)
            for y in range(GROUND, WALK + i + 1):
                b.put(ox, y, oz, WOOD, 0, paint(ROUGH))
        # the landing: the waist wall opens where the flight arrives
        lx, lz = x + dx * 3, z + dz * 3
        if not b.is_air(lx, DECK, lz):
            b.put(lx, DECK, lz, "air")
        for k in (-1, 3):
            SITE.keep.add((x + dx * k, WALK + (0 if k < 0 else 3), z + dz * k))
        # a leg under the plank at the foot, so the flight starts from something that stands on the ground
        ax, az = x - dx, z - dz
        b.put(ax, WALK - 1, az, "air")
        logs(ax, az, GROUND, WALK - 1)


def walk_stairs():
    """Up from the yard onto the step: in the west lane by the farmhouse and the east lane by the barn."""
    for x, z, climb, rail in ((LO + 6, 26, "west", "right"), (HI - 6, 20, "east", "left")):
        f.stair_flight(b, x, GROUND, z, climb, 4, width=1, name=STAIR, fill=WOOD, tex=paint(ROUGH), rail=rail)


RAILS = {}


def rail(x, y, z, side):
    RAILS.setdefault((x, y, z), set()).add(side)


def lay_rails():
    for (x, y, z), sides in RAILS.items():
        if not b.is_air(x, y, z):
            continue
        name = RAIL if len(sides) == 1 else W + "catwalkV2RailOnlyCorner"
        b.put(x, y, z, name, shapes.rot_edges(name, sides), paint(BLACK))


def walk_rails():
    """A rail on the yard edge of the inner lane wherever it drops to the yard."""
    lanes = [((LO + 2, z), "east") for z in range(LO + 1, HI)] + [((HI - 2, z), "west") for z in range(LO + 1, HI)] + \
            [((x, LO + 2), "north") for x in range(LO + 1, HI)] + [((x, HI - 2), "south") for x in range(LO + 1, HI)]
    for (x, z), side in lanes:
        if not walk_cell(x, z):
            continue
        under = b.name(x, WALK - 1, z)
        if not (under.endswith(("scaffoldingPlank",)) or under == LOG):
            continue
        nx, nz = x + f.STEP[side][0], z + f.STEP[side][1]
        if b.is_air(nx, WALK - 1, nz) and b.is_air(nx, WALK, nz) and b.is_air(x, WALK, z):
            rail(x, WALK, z, side)
    lay_rails()


# ---- the farmhouse --------------------------------------------------------------------------------------------------
HOUSE = (7, 31, 23, 42)    # x0, z0, x1, z1 (outer walls)
UP = GROUND + 5            # upstairs floor feet (the slab at y 7)
EAVES = UP + 5             # the roof starts on the ceiling slab's top


def house():
    x0, z0, x1, z1 = HOUSE
    SITE.shell(x0, z0, x1, z1, GROUND - 1, EAVES - 1, {"all": SIDING, "top": SHINGLE}, mat=WOOD)
    wood, crown = P["woodfloor"], P["crown_oak"]
    SITE.room("office", "farmoffice", 8, 32, 12, 36, floor=wood, wall=P["wainscot_oak"], ceil=P["wood_ceiling"], lights=4,
              dress=1, crown=crown)
    SITE.room("radio", "radio", 8, 38, 12, 41, floor=wood, wall=P["wallpaper2"], ceil=P["drywall_ceiling"], lights=4,
              dress=1)
    SITE.room("hall", "passage", 14, 32, 16, 41, floor=wood, wall=P["wallpaper1"], ceil=P["drywall_ceiling"], lights=4,
              dress=0.5, crown=crown)
    SITE.room("kitchen", "kitchen", 18, 32, 22, 41, floor=P["tile4"], wall=P["wallpaper3"], ceil=P["drywall_ceiling"],
              lights=4, dress=1, crown=crown)
    SITE.room("bunks_w", "bunk", 8, 32, 12, 41, y=UP, floor=wood, wall=P["plywood"], ceil=P["wood_ceiling"], lights=4,
              dress=1)
    SITE.room("landing", "passage", 14, 32, 16, 41, y=UP, floor=wood, wall=P["wallpaper1"], ceil=P["drywall_ceiling"],
              lights=4, dress=0.5, crown=crown)
    SITE.room("bunks_e", "bunk", 18, 32, 22, 36, y=UP, floor=wood, wall=P["plywood"], ceil=P["wood_ceiling"], lights=4,
              dress=1)
    SITE.room("washroom", "bath", 18, 38, 22, 41, y=UP, floor=P["tile1"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=4, dress=0)
    door, outer = "interiorDoorOldOak", "exteriorHouseDoorOldWhite"
    SITE.door(15, GROUND, z0, outer)                    # the front door, off the porch
    SITE.door(13, GROUND, 33, door)                     # office
    SITE.door(13, GROUND, 39, door)                     # radio room
    SITE.door(17, GROUND, 33, door)                     # kitchen
    SITE.door(x1, GROUND, 38, outer)                    # the kitchen's back door to the farmyard
    SITE.door(13, UP, 36, door)
    SITE.door(17, UP, 33, door)
    SITE.door(17, UP, 41, door)
    # the stairs up the hall's east side
    f.stair_flight(b, 16, GROUND, 35, "north", 5, width=1, name=STAIR, fill=WOOD, tex=paint(ROUGH), rail="left")
    for c in ((16, GROUND, 34), (16, UP, 40), (15, UP, 40)):
        SITE.keep.add(c)
    # windows: framed panes, one boarded here and there
    SITE.windows("office", "south", [1, 3], kind="glass", rng_broken=0.3)
    SITE.windows("office", "west", [1, 3], kind="glass", rng_broken=0.3)
    SITE.windows("radio", "west", [2], kind="glass", rng_broken=0.6)
    SITE.windows("kitchen", "south", [1, 3], kind="glass", rng_broken=0.3)
    SITE.windows("kitchen", "east", [1, 3, 8], kind="glass", rng_broken=0.3)
    SITE.windows("bunks_w", "south", [1, 3], kind="glass", rng_broken=0.3)
    SITE.windows("bunks_w", "west", [1, 4, 7], kind="glass", rng_broken=0.4)   # z 33, 36, 39: between the bunks
    SITE.windows("bunks_w", "north", [2], kind="glass", rng_broken=0.4)
    SITE.windows("landing", "south", [1], kind="glass", rng_broken=0.2)
    SITE.windows("bunks_e", "south", [0, 2], kind="glass", rng_broken=0.3)
    SITE.windows("bunks_e", "east", [1], kind="glass", rng_broken=0.3)
    SITE.windows("washroom", "east", [2], kind="glass", rng_broken=0.3)
    SITE.windows("washroom", "north", [3], kind="glass", rng_broken=0.3)
    # the roof: a low gable along x with closed, sided ends
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, EAVES, ridge="x", pitch="low", material="woodShapes",
                 tex=paint(SHINGLE), ends="woodShapes", ends_tex=paint(SIDING), inset=1)
    SITE.entry = (36, GROUND, 0)


def porch():
    """Along the front: a plank floor flush with the yard, square posts, a half-block roof laid on their heads and
    on the wall, railings between the posts but at the steps."""
    x0, z0, x1, z1 = HOUSE
    pz0, pz1 = 28, z0 - 1
    for x in range(x0, x1 + 1):
        for z in range(pz0, pz1 + 1):
            b.put(x, GROUND - 1, z, WOOD, 0, paint(ROUGH))
    posts = [x0, 10, 13, 17, 20, x1]
    for x in posts:
        for y in range(GROUND, GROUND + 3):
            b.put(x, y, pz0, W + "pillar100", 0, paint(BLACK))
    for x in range(x0, x1 + 1):
        for z in range(pz0, pz1 + 1):
            d.put_toward(b, x, GROUND + 3, z, W + "cubeHalf", "bottom", tex=paint(BLACK, top=SHINGLE))
    for x in range(x0 + 1, x1):
        if x not in posts and not 14 <= x <= 16:
            b.put(x, GROUND, pz0, W + "railing", shapes.rot_edges(W + "railing", {"south"}), paint(BLACK))
    for z in range(pz0 + 1, pz1 + 1):
        b.put(x0, GROUND, z, W + "railing", shapes.rot_edges(W + "railing", {"west"}), paint(BLACK))
        b.put(x1, GROUND, z, W + "railing", shapes.rot_edges(W + "railing", {"east"}), paint(BLACK))
    SITE.keep |= {(x, GROUND, z) for x in range(14, 17) for z in range(pz0, pz1 + 1)}
    for x in (11, 19):
        b.put(x, GROUND + 2, 29, "lanternOld_04", 0)
        b.light_on(x, GROUND + 2, 29)
    # a bench and a rocking chair's worth of seats on it
    for x, side in ((14, "east"), (16, "west")):     # trim up the front door's jambs and over it
        for y in (GROUND, GROUND + 1):
            d.put_toward(b, x, y, z0 - 1, W + "doorTrim1m", "north", side, tex=paint(BLACK))
    d.put_toward(b, 15, GROUND + 2, z0 - 1, W + "doorTrim1m", "north", "bottom", tex=paint(BLACK))
    SITE.face(9, GROUND, 30, "chairWood01", "south")
    SITE.face(21, GROUND, 30, "oldChair1Brown", "south")


def house_detail():
    """After the mouldings: a black wood band at the upstairs floor line and frames round the windows."""
    from story import chair_rail
    x0, z0, x1, z1 = HOUSE
    clear_over_stairs()
    d.course(b, x0, x1, z0, z1, UP - 1, strip=BLACK)
    d.course(b, x0, x1, z0, z1, EAVES - 1, strip=BLACK)          # the frieze board under the eaves
    d.trim_windows(b, x0, x1, z0, z1, GROUND, EAVES - 1, tex=paint(BLACK))
    for room in ("hall", "kitchen", "office", "radio", "bunks_w", "bunks_e", "landing"):
        chair_rail(SITE, room)
    # exposed joists over the bunk rooms
    for name in ("bunks_w", "bunks_e"):
        r = SITE.rooms[name]
        top = r.y + r.h - 1
        for x, z in r.cells:
            if (z - r.z0) % 2 == 1 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
                d.put_toward(b, x, top, z, W + "floorJoist", "top", tex=paint(P["oak"]))
    # weather: a broken board or two high in the gable ends, a porch rail kicked in
    for x, z, y in ((x0 + 1, 35, EAVES + 1), (x0 + 1, 38, EAVES), (x1 - 1, 36, EAVES + 1)):
        if b.name(x, y, z).endswith(":cube"):
            scar(x, y, z, "west" if x == x0 + 1 else "east", paint(SIDING))
    for x in (11, 21):
        if b.name(x, GROUND, 28).endswith("railing"):
            b.put(x, GROUND, 28, W + "railingBroke01", b.rot(x, GROUND, 28), paint(BLACK))


def house_inside():
    # the farm office: the counter across the room, the quartermaster behind it, shelves on the back wall
    for x in (9, 10, 11):
        SITE.face(x, GROUND, 34, "cntCabinetOldBottom", "south")
    SITE.face(10, GROUND + 1, 34, "radioHam", "south")
    SITE.desk = (10, GROUND, 35)
    SITE.keep |= {(x, GROUND, z) for x in range(8, 13) for z in (35,)} | {(12, GROUND, 33), (8, GROUND, 34),
                                                                       (12, GROUND, 34)}
    for x in (9, 11):
        SITE.back(x, GROUND, 36, "cntStoreShelfSingleBottomEmpty", "north")
        SITE.back(x, GROUND + 1, 36, "cntStoreShelfSingleTopEmpty", "north")
    SITE.back(12, GROUND, 36, "cntFileCabinetTallClosedBrown", "north")
    SITE.back(8, GROUND, 32, "cntGunRackLargeGunsEmpty01", "west")
    f.hang(b, 10, GROUND + 1, 36, "signBulletinBoard01", "north")
    for y in (GROUND, GROUND + 1):                   # a bookcase of ledgers in the corner
        b.put(8, y, 36, W + "bookcaseEmpty", 16, paint(P["oak"]))   # vanilla's turn for its back on a north wall
    # radio room and pantry: the set on a desk, sacks and shelves
    f.desk(b, rng, 10, GROUND, 41, "south", chair="chairWood01", name="cntDeskWoodRandomLootHelper")
    SITE.face(10, GROUND + 1, 41, "radioHam", "south")
    for z in (38, 39):
        SITE.back(8, GROUND, z, "cntStoreShelfSingleBottomEmpty", "west")
    SITE.lay(12, GROUND, 41, "palletBagFlourBaseFull")
    # kitchen: the range, sink and fridge along the north wall, cupboards over them, the mess table
    SITE.back(18, GROUND, 41, "cntRetroFridgeVer1Closed", "north")
    SITE.back(19, GROUND, 41, "cntCabinetOldBottom", "north")
    SITE.back(20, GROUND, 41, "cntStoveOldVer1Closed", "north")
    SITE.back(21, GROUND, 41, "cntCounterHollowCabinetOld", "north")
    SITE.back(21, GROUND + 1, 41, "sinkKitchen", "north")
    SITE.back(22, GROUND, 41, "cntCabinetOldBottom", "north")
    for x in (19, 22):
        SITE.back(x, GROUND + 2, 41, "cntCupboardCabinetOldTopClosed", "north")
    for z in (34, 35):
        b.put(21, GROUND, z, "diningTable01", 0)
    for x in (20, 21):
        SITE.face(x, GROUND, 33, rng.choice(["chairWood01", "woodChair1"]), "north")
        SITE.face(x, GROUND, 36, rng.choice(["chairWood01", "woodChair1"]), "south")
    SITE.back(22, GROUND, 32, "cntWoodBurningStove", "east")
    # upstairs: bunks with their heads on the outer walls (the bunk's footprint runs back from its parent cell, so
    # the parent is the foot), a footlocker at the foot of two of them
    for z in (32, 34, 37, 40):
        b.put(9, UP, z, "bunkBedMessy", fronts.rot_back_to("bunkBedMessy", "west"))
    for z in (32, 37):
        assert SITE.face(10, UP, z, "cntFootlockerBrownRandomLootHelper", "east"), z
    SITE.back(12, UP, 41, "cntLockersTallClosed", "north")
    for z in (32, 34):
        b.put(21, UP, z, "bunkBedMade", fronts.rot_back_to("bunkBedMade", "east"))
    SITE.back(19, UP, 36, "cntLockersTallClosed", "north")
    # washroom: the tub along the north wall (it has no front: turned 1 it runs east-west), the toilet and the sink
    b.put(21, UP, 41, "cntBathTubEmpty", 1)
    SITE.back(22, UP, 38, "cntToilet01", "east")
    SITE.back(18, UP, 38, "pedestalSink", "west")
    SITE.after_mouldings.append(house_detail)


# ---- the barn -------------------------------------------------------------------------------------------------------
BARN_BOX = (30, 25, 43, 43)
BARN_TOP = GROUND + 6      # the walls' top course; the roof starts above it
LOFT = GROUND + 4          # the loft floor (walked at LOFT + 1)


def barn():
    x0, z0, x1, z1 = BARN_BOX
    SITE.shell(x0, z0, x1, z1, GROUND - 1, BARN_TOP, {"all": BARN, "top": TIN}, mat=WOOD)
    SITE.room("barn", "barn", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=BARN_TOP - GROUND + 1, floor=P["oak"], wall=BARN,
              ceil=ROUGH, lights=0, dress=0.7, baseboard=BARN)
    # the hay loft over the north end, walked at LOFT + 1
    for x in range(x0 + 1, x1):
        for z in range(37, z1):
            b.put(x, LOFT, z, WOOD, 0, paint(ROUGH))
    SITE.room("loft", "loft", x0 + 1, 37, x1 - 1, z1 - 1, y=LOFT + 1, h=BARN_TOP - LOFT, floor=ROUGH, wall=BARN,
              ceil=ROUGH, lights=0, dress=0.5, baseboard=BARN)
    # big doors on the lane and a side door to the farmyard
    SITE.opening(GATE[0], z0, GATE[1], z0, GROUND, h=4)
    SITE.opening(x0, 27, x0, 28, GROUND, h=3)
    SITE.opening(36, z1, 37, z1, LOFT + 1, h=2)       # the hay door in the north gable
    # posts under the loft's edge either side of the aisle
    for x in (34, 39):
        for y in range(GROUND, LOFT):
            b.put(x, y, 37, W + "pillar100", 0, paint(BLACK))
    # the loft flight up the west wall, railed on its open side
    f.stair_flight(b, x0 + 1, GROUND, 32, "north", 5, width=1, name=STAIR, fill=WOOD, tex=paint(ROUGH), rail="right",
                   guard=False)
    SITE.keep |= {(x0 + 1, GROUND, 31), (x0 + 1, LOFT + 1, 37), (x0 + 2, LOFT + 1, 37)}
    # the loft's open edge
    for x in range(x0 + 2, x1):
        b.put(x, LOFT + 1, 37, W + "railing", shapes.rot_edges(W + "railing", {"south"}), paint(BLACK))
    # windows high in the long walls
    SITE.windows("barn", "east", [3, 8], rows=(2,), kind="glass", rng_broken=0.5)
    SITE.windows("barn", "west", [7], rows=(2,), kind="glass", rng_broken=0.5)
    SITE.windows("barn", "south", [3, 8], rows=(5,), kind="glass", rng_broken=0.5)   # high in the front gable
    SITE.windows("loft", "east", [2], rows=(1,), kind="glass", rng_broken=0.5)
    SITE.windows("loft", "west", [3], rows=(1,), kind="glass", rng_broken=0.5)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, BARN_TOP + 1, ridge="z", pitch="steep",
                 material="corrugatedMetalShapes", tex=paint(TIN), ends="woodShapes", ends_tex=paint(BARN), inset=1,
                 inside_tex=paint(BARN))


def barn_detail():
    x0, z0, x1, z1 = BARN_BOX
    d.course(b, x0, x1, z0, z1, BARN_TOP, strip=TRIM)             # a white board under the eaves
    d.trim_windows(b, x0, x1, z0, z1, GROUND, BARN_TOP, tex=paint(TRIM))
    # boards gone from high in the long walls and the gables
    for x, z, y in ((x1, 31, BARN_TOP - 1), (x1, 32, BARN_TOP), (x0, 35, BARN_TOP), (x0, 40, BARN_TOP - 1),
                    (34, z0, BARN_TOP + 2), (39, z1, BARN_TOP + 3), (40, z1, BARN_TOP + 2), (x1, 26, BARN_TOP)):
        if b.name(x, y, z).startswith("woodShapes:cube"):
            out = "east" if x == x1 else "west" if x == x0 else "south" if z == z0 else "north"
            scar(x, y, z, out, paint(BARN))
    # loose boards hanging off the long walls
    for x, z, y, side in ((x1 + 1, 37, GROUND + 2, "west"), (x1 + 1, 29, GROUND + 5, "west"),
                          (x0 - 1, 38, GROUND + 4, "east"), (x0 - 1, 33, GROUND + 1, "east")):
        if b.is_air(x, y, z):
            d.put_toward(b, x, y, z, W + rng.choice(["plateDestroyed", "plateDestroyed03"]), side, tex=paint(BARN))
    # white jamb boards up the sides of the big doors
    for x, side in ((GATE[0] - 1, "east"), (GATE[1] + 1, "west")):
        for y in range(GROUND, GROUND + 4):
            d.put_toward(b, x, y, z0 - 1, W + "cubeQuarter", "north", side, tex=paint(TRIM))
    # the hoist beam over the loft door in the north gable
    b.put(37, BARN_TOP + 2, z1 + 1, W + "poleSideCentered", shapes.rot_toward(W + "poleSideCentered", "south"),
          paint(BLACK))
    # a white header board over the big doors
    for x in range(GATE[0] - 1, GATE[1] + 2):
        d.put_toward(b, x, GROUND + 4, z0 - 1, W + "plate", "north", tex=paint(TRIM))


def barn_inside():
    x0, z0, x1, z1 = BARN_BOX
    # the workshop along the east wall: working stations the garrison can use
    for name, zs in (("workbench", (28, 29)), ("forge", (31, 32)), ("chemistryStation", (34, 35))):
        assert any(SITE.back(x1 - 1, GROUND, z, name, "east") for z in zs), name
    SITE.must_reach["workbench"] = (x1 - 2, GROUND, 28)
    SITE.must_reach["forge"] = (x1 - 2, GROUND, 31)
    # stalls under the loft on the east side: partitions a cube and a rail high, a trough in each
    for x in range(39, x1):
        b.put(x, GROUND, 40, WOOD, 0, paint(ROUGH))
        b.put(x, GROUND + 1, 40, W + "railing", shapes.rot_edges(W + "railing", {"south"}), paint(BLACK))
    for z in (38, 41):
        SITE.lay(42, GROUND, z, "cntTroughPigEmpty")
    for x, z in ((40, 39), (41, 42)):
        SITE.lay(x, GROUND, z, "hayBaleSquare")
    # the feed store on the west side under the loft
    # the south end round the doors: a saw bench by the workshop, feed and barrels by the side door
    assert SITE.back(x1 - 1, GROUND, 26, "tableSaw", "east")
    for x, z, n in ((32, 30, "palletBagCowFeedBaseFull"), (33, 30, "cntBarrelGenericSingle00"),
                    (31, 26, "hayBaleSquare")):
        SITE.lay(x, GROUND, z, n)
    for x, z, n in ((31, 42, "palletBagCowFeedBaseFull"), (32, 42, "palletBagFertilizerBaseFull"),
                    (31, 40, "hayBaleSquare"), (34, 42, "cntBarrelGenericSingle00")):
        SITE.lay(x, GROUND, z, n)
    # lanterns hung under the loft
    for x in (33, 37, 41):
        if b.is_air(x, LOFT - 1, 39):
            b.put(x, LOFT - 1, 39, "lanternOld_04", 0)
            b.light_on(x, LOFT - 1, 39)
    # hay up in the loft, away from its edge
    for x, z, n in ((34, 41, "hayBaleRound"), (37, 42, "hayBaleRound"), (40, 41, "hayBaleSquare"),
                    (41, 39, "hayBaleSquare"), (35, 39, "hayBaleSquare"), (42, 42, "hayBaleRound")):
        SITE.lay(x, LOFT + 1, z, n)
    SITE.keep |= {(x, GROUND, z) for x in range(GATE[0], GATE[1] + 1) for z in range(z0 + 1, 37)}
    SITE.after_mouldings.append(barn_detail)


# ---- the yard -------------------------------------------------------------------------------------------------------
def field():
    """Raised beds in rows, planted, in a picket fence with a gap on the lane."""
    x0, z0, x1, z1 = 7, 7, 24, 23
    crops = ["plantedCorn3Harvest", "plantedPotato3Harvest", "plantedPumpkin3Harvest", "plantedBlueberry3Harvest",
             "plantedCorn3Harvest", "plantedCotton3Harvest", "plantedPotato3Harvest", "plantedCorn3Harvest"]
    for i, x in enumerate(range(x0 + 2, x1 - 1, 2)):
        plant = crops[i % len(crops)]
        for z in range(z0 + 2, z1 - 1):
            b.put(x, GROUND, z, "farmPlotBlockRaised", 0)
            if rng.random() < 0.85:
                b.put(x, GROUND + 1, z, plant, rng.randrange(4))
    fence = W + "fencePicketFull"
    corner = W + "fencePicketCorner"
    gap = {(x1, 14), (x1, 15)}
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            edges = {s for s, on in (("south", z == z0), ("north", z == z1), ("west", x == x0), ("east", x == x1)) if on}
            if not edges or (x, z) in gap:
                continue
            name = fence if len(edges) == 1 else corner
            rot = shapes.rot_edges(name, edges)
            if len(edges) == 1 and rng.random() < 0.12:
                name = W + rng.choice(["fencePicketBroken01", "fencePicketBroken02", "fencePicketBroken03",
                                       "fencePicketBroken04"])
            b.put(x, GROUND, z, name, rot, paint(ROUGH))
    SITE.keep |= {(x1 + 1, GROUND, z) for z in (14, 15)}


def pasture():
    """A rail-fenced paddock between the field and the lane, empty now but for hay and a trough."""
    x0, z0, x1, z1 = 26, 6, 33, 18
    gap = {(x1, 12), (x1, 13)}
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            edges = {s_ for s_, on in (("south", z == z0), ("north", z == z1), ("west", x == x0), ("east", x == x1)) if on}
            if not edges or (x, z) in gap or not b.is_air(x, GROUND, z):
                continue
            name = W + ("fence" if len(edges) == 1 else "fenceCorner")
            rot = shapes.rot_edges(name, edges)
            if len(edges) == 1 and rng.random() < 0.1:
                name = W + "fenceBroken1"
            b.put(x, GROUND, z, name, rot, paint(ROUGH))
    SITE.keep |= {(x1 + 1, GROUND, z) for z in (12, 13)} | {(x1 - 1, GROUND, z) for z in (12, 13)}
    SITE.lay(29, GROUND, 15, "hayBaleRound")
    SITE.lay(31, GROUND, 8, "cntTroughPigEmpty")
    SITE.must_reach["pasture"] = (30, GROUND, 11)


def yard():
    # the well and a trough between the house and the barn
    out = b.stamp("part_well_01", 26, GROUND, 21, replace=True)
    assert out["placed"], out
    SITE.lay(29, GROUND, 25, "cntTroughPigEmpty")
    # the chicken run east of the lane
    out = b.stamp("part_chicken_coup_03", 40, GROUND - 1, 9, replace=True)
    for x in range(40, 47):                         # the part's chicken is a sleeper spawn: a fort has none
        for z in range(9, 16):
            for y in range(GROUND - 1, GROUND + 4):
                if b.name(x, y, z).startswith("sleeper"):
                    b.put(x, y, z, "air")
    # the tractor by the barn, nose to the gate, and the cement mixer by its doors
    b.put(26, GROUND, 35, "tractorRed", fronts.rot_facing("tractorRed", "south"))
    SITE.face(33, GROUND, 23, "cementMixer", "east")
    SITE.must_reach["cement mixer"] = (34, GROUND, 23)
    # the dew collector and the woodpile behind the house
    b.put(21, GROUND, 45, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (18, GROUND, 45)
    for x in range(9, 15):
        SITE.back(x, GROUND, HOUSE[3] + 1, rng.choice(["modularFireWoodStackA", "modularFireWoodStackB",
                                                       "modularFireWoodStackC"]), "south")
    # hay and barrels round the farmyard, a wagon by the field
    for x, z, n in ((28, 30, "hayBaleSquare"), (25, 29, "hayBaleRound"), (44, 24, "cntBarrelGenericSingle00"),
                    (45, 23, "cntBarrelGenericSingle00"), (6, 28, "cntBarrelPlasticSingle00"),
                    (27, 8, "palletEmptyStack"), (30, 7, "hayBaleSquare")):
        SITE.lay(x, GROUND, z, n)
    SITE.keep |= {(x, GROUND, z) for x in range(GATE[0], GATE[1] + 1) for z in range(0, 25)}
    junk(30)


def junk(n):
    """Litter on open ground (no concrete rubble piles: this is a farm), a few things to search among it."""
    import random
    cells = [(x, z) for x in range(1, S - 1) for z in range(1, S - 1)
             if b.name(x, GROUND - 1, z).startswith("terr") and b.is_air(x, GROUND, z) and (x, GROUND, z) not in SITE.keep
             and f.clear_of_steps(b, x, GROUND, z)]
    r = random.Random(SITE.base + "junk")
    litter = [n for n in f.FLOOR_JUNK if not n.startswith("rubble")]
    f.scatter(b, r, cells, GROUND, n, litter)
    f.scatter(b, r, cells, GROUND, 4, ["cntTrashPile01", "cntTrashPile02", "cntBagsRandomLootHelper", "cntTrashPile07"])


def tower_lights():
    for name, (x0, z0) in TOWERS.items():
        c = (x0 + 2, DECK + 1, z0 + 2)
        b.put(*c, "lanternOld_04", 0)
        b.light_on(*c)


def tower_stores():
    """A few barrels, crates and sandbags in each blockhouse's store."""
    picks = ["cntBarrelGenericSingle00", "palletBrownBoxesTop", "sandbagPile01", "cntBarrelPlasticSingle00",
             "palletEmptyStack"]
    for name, (x0, z0) in TOWERS.items():
        r = SITE.rooms[f"store_{name}"]
        cells = [c for c in SITE.floor_spots(r)]
        for c, n in zip(cells[:2], rng.sample(picks, 2)):
            SITE.lay(*c, n)


# ---- sentry round ---------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, z: ("T", (x, DECK, z))           # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    a, c = LO + 2, HI - 2                          # inner lanes, 4 and 47
    SITE.loop = True
    SITE.route = [
        T(a, a),                                    # SW blockhouse
        Wk(a + 3, a, DECK), Wk(a + 6, a),           # down its east flight, along the south step over the gate
        Wk(c - 6, a), Wk(c - 3, a, DECK),           # up to the SE blockhouse
        T(c, a),
        Wk(c, a + 3, DECK), Wk(c, a + 6),           # down its north flight, along the east step
        Wk(c, c - 6), Wk(c, c - 3, DECK),
        T(c, c),                                    # NE
        Wk(c - 3, c, DECK), Wk(c - 6, c),           # along the north step
        Wk(a + 6, c), Wk(a + 3, c, DECK),
        T(a, c),                                    # NW
        Wk(a, c - 3, DECK), Wk(a, c - 6),           # along the west step
        Wk(a, a + 6), Wk(a, a + 3, DECK),
    ]


def wooden_stair_rails():
    """stair_flight's railed steps are concrete: the same steps in wood, with their paint and turn."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        n = b.name(x, y, z)
        if n.startswith("concreteShapes:stairsFilledRailing") and (x, y, z) not in b.reserved:
            rot, tex = b.rot(x, y, z), paint(ROUGH)
            b.put(x, y, z, "air")
            b.put(x, y, z, W + n.split(":")[1], rot, tex)
        elif n.startswith("corrugatedMetalShapes:catwalkV2RailOnly"):   # the rail round a stair hole
            rot = b.rot(x, y, z)
            b.put(x, y, z, "air")
            b.put(x, y, z, W + n.split(":")[1], rot, paint(BLACK))


def clear_over_stairs():
    """Crown moulding is laid round every room's ceiling; over a flight's lower steps it takes the headroom."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if "crown" in b.name(x, y, z) and any("stairs" in b.name(x, y - k, z) for k in (1, 2, 3)):
            b.put(x, y, z, "air")


def main():
    ground()
    palisade()
    fighting_step()
    towers()
    gate()
    tower_stairs()
    house()
    porch()
    barn()
    walk_stairs()
    walk_rails()
    house_inside()
    barn_inside()
    field()
    pasture()
    yard()
    tower_stores()
    tower_lights()
    wooden_stair_rails()
    round_()
    SITE.road_exit(GATE[0], 0, w=GATE[1] - GATE[0] + 1)
    SITE.finish(RAW)


if __name__ == "__main__":
    main()
