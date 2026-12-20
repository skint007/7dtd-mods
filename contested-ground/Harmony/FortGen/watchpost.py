"""cg_base_watchpost: the tier 1 fort. A rural gas station on a back road that survivors walled in: scrap-metal and
plank walls round the lot, a two-wide rampart inside them for the guards, a sandbagged tower in each corner, an open
gate on the road with a booth beside it.

Plan (x east, z north, the road on the south):
- Wall ring on x/z = 2 and 32, three high; rampart cells 3-4 and 30-31 inside it, walked at y 5 with the wall's top
  course as waist-high cover. The gate is x 16-18 on the south wall; the south rampart stops either side of it.
- Corner towers 4x4 (x/z 3-6 and 28-31), deck walked at y 8, three steps up from the rampart on both sides.
  Sentries walk SE -> E -> NE -> N -> NW -> W -> SW and back; the south stubs overlook the gate.
- The store (x 9-23, z 19-29, its back on the north rampart): the shop floor with the quartermaster behind a glass
  counter (the desk, 12, 3, 25), the bunk room for the garrison, a washroom.
- Yard: the pump canopy west of the drive, the guard booth by the gate, the garden west of the store, a campfire
  and picnic table east of the drive, the lean-to workshop on the east wall (workbench, forge, chemistry station
  that the owners can use) and a dew collector behind the store.

No sleepers, no loot room, no traps, no locked doors.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import C, M, W, sign                              # noqa: E402
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

S = 35
SITE = FortSite("cg_base_watchpost", 1, (S, 17, S), theme="cgfort")
b = SITE.b
rng = SITE.rng

WALK = GROUND + 2          # rampart walk feet
DECK = GROUND + 5          # tower deck feet
LO, HI = 2, S - 3          # wall ring
GATE = (16, 18)            # gate cells on the south wall (x)

WOOD = W + "cube"
METAL = M + "cube"
BOARDS = 125               # barricade boards
PLY = 167
OAK = 118


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    # gravel yard inside the wall, dirt round the outside edge left to the world (terrainFiller)
    b.fill(LO, GROUND - 1, LO, HI, GROUND - 1, HI, "terrGravel")
    # the drive: asphalt from the lot's edge through the gate to the store
    b.fill(GATE[0] - 1, GROUND - 1, 0, GATE[1] + 1, GROUND - 1, 18, "terrAsphalt")
    # the forecourt under the canopy
    b.fill(5, GROUND - 1, 9, 12, GROUND - 1, 16, "terrConcrete")
    # garden beds
    b.fill(5, GROUND - 1, 20, 8, GROUND - 1, 27, "terrDirt")


# ---- walls, rampart, towers -----------------------------------------------------------------------------------------
def on_ring(x, z):
    return (x in (LO, HI) and LO <= z <= HI) or (z in (LO, HI) and LO <= x <= HI)


def rampart_cell(x, z):
    inner = LO + 1 <= x <= HI - 1 and LO + 1 <= z <= HI - 1
    band = x in (LO + 1, LO + 2, HI - 2, HI - 1) or z in (LO + 1, LO + 2, HI - 2, HI - 1)
    return inner and band


def tower_cells():
    out = {}
    for name, (x0, z0) in {"sw": (3, 3), "se": (28, 3), "ne": (28, 28), "nw": (3, 28)}.items():
        out[name] = (x0, z0, x0 + 3, z0 + 3)
    return out


TOWERS = tower_cells()


LOG = 12                   # Wood_black: weathered timber, straight grain (Log_cabin drew flat logs on cubes)
RUST = P["rust"]


def side_out(x, z):
    """Which way the ring cell at (x, z) faces out of the lot."""
    if z == LO:
        return "south"
    if z == HI:
        return "north"
    return "west" if x == LO else "east"


def walls():
    """The ring: log posts every fourth cell, scrap sheets between them in runs of colour (two courses of sheet
    cubes and a thin sheet on top, flush with the outside, as the cover the guards stand behind), a run of plank
    fence here and there where the sheets ran out. The south front carries sandbags on top instead."""
    cells = [(x, LO) for x in range(LO, HI + 1)] + [(HI, z) for z in range(LO + 1, HI + 1)] + \
            [(x, HI) for x in range(HI - 1, LO - 1, -1)] + [(LO, z) for z in range(HI - 1, LO, -1)]
    runs = [("metal", RUST), ("metal", 133), ("planks", BOARDS), ("metal", 0), ("metal", RUST), ("planks", 11)]
    for i, (x, z) in enumerate(cells):
        if z == LO and GATE[0] - 1 <= x <= GATE[1] + 1:
            continue
        out = side_out(x, z)
        post = (x + z) % 4 == 0 or (x in (LO, HI) and z in (LO, HI))
        kind, tex = runs[(i // 9) % len(runs)]
        if post:
            for y in range(GROUND, GROUND + 2):
                b.put(x, y, z, WOOD, 0, paint(LOG))
            # the post stops flush with the wall's top, a full-width piece (a thin cap sat off its centre)
            b.put(x, GROUND + 2, z, W + "pillar100", 0, paint(LOG))
            continue
        mat = M if kind == "metal" else W
        t = paint(tex) if tex else 0
        d.put_toward(b, x, GROUND, z, mat + "cubeHalf", out, tex=t)
        sheet = (M + "plate") if kind == "metal" else (W + "cubeHalf")
        if kind == "metal" and i % 11 == 5:
            sheet_mid = M + ["plateDestroyed", "plateDestroyed02", "plateDestroyed03"][(i // 11) % 3]
        else:
            sheet_mid = sheet
        d.put_toward(b, x, GROUND + 1, z, sheet_mid, out, tex=t)
        if z == LO and x % 4 != 1:
            b.put(x, GROUND + 2, z, "sandbagStraight01", fronts.rot_facing("sandbagStraight01", "south"))
        else:
            d.put_toward(b, x, GROUND + 2, z, sheet, out, tex=paint(tex) if tex else 0)
    # Gate posts stand taller and carry a plank lintel.
    for x in (GATE[0] - 1, GATE[1] + 1):
        for y in range(GROUND, GROUND + 4):
            b.put(x, y, LO, WOOD, 0, paint(LOG))
        b.put(x, GROUND + 4, LO, W + "pillar100", 0, paint(LOG))

    for x in range(GATE[0], GATE[1] + 1):
        d.put_toward(b, x, GROUND + 4, LO, "steelShapes:iBeam", "top", "north", tex=paint(RUST))


def rampart():
    """Two cells wide inside the ring: a scaffold walk of catwalk plates at WALK, on the wall along its outer lane
    and on timber props under its inner lane. The yard runs under it (two cells of headroom)."""
    for x in range(LO + 1, HI):
        for z in range(LO + 1, HI):
            if not rampart_cell(x, z):
                continue
            if z in (LO + 1, LO + 2) and GATE[0] - 1 <= x <= GATE[1] + 1:
                continue                                   # the gate passage (with a cell each side for the posts)
            b.put(x, WALK, z, M + "catwalkV2", 0, paint(RUST))
            inner = x in (LO + 2, HI - 2) or z in (LO + 2, HI - 2)
            corner = (x in (LO + 1, LO + 2, HI - 2, HI - 1)) and (z in (LO + 1, LO + 2, HI - 2, HI - 1))
            if inner and not corner and (x + z) % 3 == 0:
                for y in range(GROUND, WALK):
                    b.put(x, y, z, W + "pillar50", 0, paint(LOG))
    for x in (GATE[0] - 1, GATE[1] + 1):
        for z in (LO + 1, LO + 2):
            for y in range(GROUND, GROUND + 4):
                b.put(x, y, z, WOOD, 0, paint(LOG))
            b.put(x, GROUND + 4, z, W + "pillar100", 0, paint(LOG))


def towers():
    """An open timber frame: log posts in the corners from the ground to the roof, a plank deck on them with a deep
    beam under its outside edges, a tin roof on the posts with a cell of overhang."""
    for name, (x0, z0, x1, z1) in TOWERS.items():
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                b.put(x, DECK - 1, z, WOOD, 0, paint(PLY))
        for x, z in ((x0, z0), (x1, z0), (x0, z1), (x1, z1)):
            for y in range(GROUND, DECK + 2):
                b.put(x, y, z, WOOD, 0, paint(LOG))
            b.put(x, DECK + 2, z, W + "pillar50", 0, paint(LOG))
        # beams under the deck's edges (half blocks hanging from it), where nothing stands under them
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                edge = x in (x0, x1) or z in (z0, z1)
                if edge and b.is_air(x, DECK - 2, z):
                    d.put_toward(b, x, DECK - 2, z, W + "cubeHalf", "top", tex=paint(11))
        for x in range(x0 - 1, x1 + 2):
            for z in range(z0 - 1, z1 + 2):
                if b.inb(x, DECK + 3, z):
                    # the overhang is a half-width lip against the roof's edge
                    inward = [side for side, (dx, dz) in f.STEP.items()
                              if x0 <= x + dx <= x1 and z0 <= z + dz <= z1 and not (x0 <= x <= x1 and z0 <= z <= z1)]
                    if inward:
                        d.put_toward(b, x, DECK + 3, z, M + "plateHalf", "bottom", inward[0], tex=paint(RUST))
                    elif x0 <= x <= x1 and z0 <= z <= z1:
                        d.put_toward(b, x, DECK + 3, z, M + "plate", "bottom", tex=paint(RUST))


def tower_stairs():
    """Three steps up from the rampart walk to each tower deck, on both rampart sides it touches."""
    st = W + "stairsFilledVerticalUV"
    # On the rampart's inner lane; the outer lane beside each flight is built up with it (a cribbed buttress), so
    # the flight arrives at the deck's yard-side edge, clear of the sandbags and the roof posts.
    flights = [
        # sw: up from the west rampart (climb south) and from the south rampart (climb west)
        (4, 9, "south", (3, 0)), (9, 4, "west", (0, 3)),
        # se: from the south rampart (climb east), the east rampart (climb south)
        (25, 4, "east", (0, 3)), (30, 9, "south", (31, 0)),
        # ne: from the east rampart (climb north), the north rampart (climb east)
        (30, 25, "north", (31, 0)), (25, 30, "east", (0, 31)),
        # nw: from the north rampart (climb west), the west rampart (climb north)
        (9, 30, "west", (0, 31)), (4, 25, "north", (3, 0)),
    ]
    for x, z, climb, (ox, oz) in flights:
        dx, dz = f.STEP[climb]
        for i in range(3):                    # the walk's plates make way, so the steps are filled under
            for y in range(WALK, WALK + 3):
                if not b.is_air(x + dx * i, y, z + dz * i):
                    b.put(x + dx * i, y, z + dz * i, "air")
        f.stair_flight(b, x, WALK, z, climb, 3, width=1, name=st, fill=WOOD, tex=paint(11))
        for i in range(3):
            # the flight and the buttress beside it stand on a crib from the ground (the walk is a scaffold)
            for y in range(GROUND, WALK):
                b.put(x + dx * i, y, z + dz * i, WOOD, 0, paint(11))
            cx, cz = (ox or x + dx * i), (oz or z + dz * i)
            for y in range(GROUND, WALK + i + 1):
                b.put(cx, y, cz, WOOD, 0, paint(11))


RAILS = {}                 # walk cell -> sides that get a rail


def rail(x, y, z, side):
    """A rail on one edge of a walk cell. The cells get railed catwalk plates (laid on the floor under them, so the
    cell stays walkable) once every side is known: two sides that meet take the corner piece."""
    RAILS.setdefault((x, y, z), set()).add(side)


def lay_rails():
    for (x, y, z), sides in RAILS.items():
        if not (b.is_air(x, y, z) or b.name(x, y, z).endswith("catwalkV2")):
            continue
        name = M + ("catwalkV2RailSingle" if len(sides) == 1 else "catwalkV2RailCorner")
        try:
            rot = shapes.rot_edges(name, sides)
        except Exception:
            name, rot = M + "catwalkV2RailSingle", shapes.rot_edges(M + "catwalkV2RailSingle", {sorted(sides)[0]})
        if not b.is_air(x, y, z):
            b.put(x, y, z, "air")
        b.put(x, y, z, name, rot, paint(RUST))


def parapets():
    """Sandbags round each tower deck's outside edges (cover), a rail on its yard sides except where the stairs
    arrive; a rail along the rampart's yard edge where it drops to the yard."""
    for name, (x0, z0, x1, z1) in TOWERS.items():
        outer_x = x0 if x0 == LO + 1 else x1
        outer_z = z0 if z0 == LO + 1 else z1
        inner_x = x1 if outer_x == x0 else x0
        inner_z = z1 if outer_z == z0 else z0
        sx = "west" if outer_x == x0 else "east"
        sz = "south" if outer_z == z0 else "north"
        for z in range(z0, z1 + 1):
            if b.is_air(outer_x, DECK, z):
                b.put(outer_x, DECK, z, "sandbagStraight01", fronts.rot_facing("sandbagStraight01", sx))
        for x in range(x0, x1 + 1):
            if b.is_air(x, DECK, outer_z):
                b.put(x, DECK, outer_z, "sandbagStraight01", fronts.rot_facing("sandbagStraight01", sz))
        ix = "east" if inner_x == x1 else "west"
        iz = "north" if inner_z == z1 else "south"
        for z in range(z0, z1 + 1):
            if not b.name(inner_x + f.STEP[ix][0], DECK - 1, z).endswith("stairsFilledVerticalUV"):
                rail(inner_x, DECK, z, ix)
        for x in range(x0, x1 + 1):
            if not b.name(x, DECK - 1, inner_z + f.STEP[iz][1]).endswith("stairsFilledVerticalUV"):
                rail(x, DECK, inner_z, iz)
    # the rampart's inner lane, where the yard is two below
    lanes = [((LO + 2, z), "east") for z in range(LO + 1, HI)] + [((HI - 2, z), "west") for z in range(LO + 1, HI)] + \
            [((x, LO + 2), "north") for x in range(LO + 1, HI)] + [((x, HI - 2), "south") for x in range(LO + 1, HI)]
    for (x, z), side in lanes:
        nx, nz = x + f.STEP[side][0], z + f.STEP[side][1]
        if b.name(x, WALK, z).endswith("catwalkV2") and b.is_air(nx, WALK - 1, nz) and b.is_air(nx, WALK, nz):
            rail(x, WALK, z, side)
    lay_rails()


def rampart_stairs():
    """Two steps up from the yard onto the rampart: west, east, and the east gate stub."""
    st = W + "stairsFilledVerticalUV"
    for x, z, climb, rail_ in ((6, 17, "west", "right"), (28, 20, "east", "left"), (22, 6, "south", None)):
        f.stair_flight(b, x, GROUND, z, climb, 2, width=2, name=st, fill=WOOD, tex=paint(11), rail=rail_)


# ---- the store ------------------------------------------------------------------------------------------------------
STORE = (9, 19, 23, 29)    # x0, z0, x1, z1 (outer walls)
ROOF = GROUND + 4          # roof slab


def store():
    x0, z0, x1, z1 = STORE
    SITE.shell(x0, z0, x1, z1, GROUND - 1, ROOF, {"all": 100, "top": P["tarpaper"]}, mat="brickShapes:cube")
    SITE.room("shop", "store", 10, 20, 17, 28, floor=P["tile2"], wall=P["drywall_creme"], ceil=P["drop_ceiling"],
              lights=4, dress=1, crown=P["crown_oak"])
    SITE.room("bunks", "bunk", 19, 20, 22, 24, floor=P["woodfloor"], wall=P["plywood"], ceil=P["wood_ceiling"],
              lights=3, dress=1, crown=P["crown_oak"])
    SITE.room("washroom", "bath", 19, 26, 22, 28, floor=P["tile1"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=3, dress=0)
    SITE.door(13, GROUND, z0, "commercialDoorV2Grey")
    SITE.door(14, GROUND, z0, "commercialDoorV2Grey")
    SITE.door(18, GROUND, 22, "commercialDoorV1Grey")
    SITE.door(20, GROUND, 25, "commercialDoorV1Grey")
    # shop windows: framed panes in the front, a boarded one; bunk room windows east
    SITE.windows("shop", "south", [1, 6], rows=(1, 2), kind="glass", rng_broken=0.35)
    SITE.windows("bunks", "east", [2], rows=(1, 2), kind="glass", rng_broken=0.5)
    SITE.windows("shop", "west", [2, 5], rows=(1, 2), kind="glass", rng_broken=0.5)
    SITE.entry = (17, GROUND, 1)


def store_facade():
    x0, z0, x1, z1 = STORE
    box = (x0, GROUND - 1, z0, x1, ROOF, z1)
    SITE.facade(box, plinth=True, cornice=True, pilasters=5, accent=P["mustard"], parapet=True, roof_tex=P["tarpaper"])
    d.trim_windows(b, x0, x1, z0, z1, GROUND, ROOF - 1, sides=("south", "west", "east"))
    # the station's name over the door
    sign(SITE, "gas bait", 10, ROOF, z0 - 1, facing="south", bg=P["green"], ink=P["white"])
    # downpipes at the front corners, door trim either side of the doors
    for x in (x0 - 1, x1 + 1):
        for y in range(GROUND, ROOF + 1):
            if b.is_air(x, y, z0):
                d.put_toward(b, x, y, z0, M + "pole", "east" if x < x0 else "west", "south", tex=paint(P["grey"]))
    for x in (12, 15):
        for y in (GROUND, GROUND + 1):
            d.put_toward(b, x, y, z0 - 1, W + "doorTrim1m", "north", tex=paint(P["green"]))
    # rooftop clutter (vents, an AC unit) and an ice machine by the door
    # replace=True: the part's own base takes the roof plates' cells, so the unit sits on the roof (kept plates
    # left its base out and the unit hung a block over the plates)
    b.stamp("part_greeble_rooftop_03", 18, ROOF + 1, 23, replace=True)
    SITE.back(19, GROUND, z0 - 1, "cntIceMachine", "north")
    # an awning over the door
    for x in range(12, 16):
        d.put_toward(b, x, GROUND + 3, z0 - 1, M + "plate", "top", tex=paint(P["green"]))


def store_detail():
    """After the mouldings: a chair rail in the shop, exposed joists in the bunk room, cracked tiles, a boarded
    window."""
    from story import chair_rail
    chair_rail(SITE, "shop")
    shop, bunks = SITE.rooms["shop"], SITE.rooms["bunks"]
    top = bunks.y + bunks.h - 1
    for x, z in bunks.cells:
        if (x - bunks.x0) % 2 == 0 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
            d.put_toward(b, x, top, z, W + "floorJoist", "top", tex=paint(OAK))
    cells = [(x, z) for x, z in shop.cells if b.name(x, shop.y - 1, z).endswith(":cube") and b.is_air(x, shop.y, z)]
    for x, z in rng.sample(cells, 6):
        b.put(x, shop.y - 1, z, b.name(x, shop.y - 1, z).split(":")[0] + ":cubeTileBroken", 0,
              int(b.textures[z, shop.y - 1, x]))
    for y in (GROUND + 1, GROUND + 2):
        b.put(STORE[0], y, 25, W + "windowBoarded", 1)


def store_inside():
    # Glass display counter across the back of the shop; the quartermaster stands behind it.
    cases = ["cntDisplayCaseNoLootLeft", "cntDisplayCaseNoLootMiddle01", "cntDisplayCaseNoLootMiddl02",
             "cntDisplayCaseNoLootRight"]
    for i, n in enumerate(cases):
        f.face(b, 11 + i, GROUND, 24, n, "south")
    SITE.desk = (12, GROUND, 25)
    SITE.after_mouldings.append(store_detail)
    SITE.keep |= {(x, GROUND, z) for x in range(10, 16) for z in (25, 26)} | {(15, GROUND, 24), (16, GROUND, 24)}
    # stock shelves behind the counter, on the back wall
    for x in (10, 11, 13, 14):
        f.back_to(b, x, GROUND, 28, "cntStoreShelfSingleBottomEmpty", "north")
        f.back_to(b, x, GROUND + 1, 28, "cntStoreShelfSingleTopEmpty", "north")
    f.back_to(b, 16, GROUND, 28, "cntWaterCoolerFull", "north")
    # the customer side: picked-over shelving along the west wall, boxes of stock, a notice board
    for z in (20, 21):
        f.back_to(b, 10, GROUND, z, "cntStoreShelfSingleBottomEmpty", "west")
    SITE.lay(16, GROUND, 21, "palletBrownBoxesTop")
    SITE.lay(17, GROUND, 20, "cntBarrelPlasticSingle00")
    f.hang(b, 17, GROUND + 1, 26, "posterCalendarWorkingStiff", "east")
    # bunk room: two bunks with their heads on the east wall, a table with the radio, two chairs
    for z in (20, 24):
        # the bunk's footprint runs back from its parent cell (furnish.back_to checks the wrong cell for it), so
        # the parent is the foot and the head lands on the east wall
        b.put(21, GROUND, z, "bunkBedMessy", fronts.rot_back_to("bunkBedMessy", "east"))
    b.put(19, GROUND, 20, "rustyIronTable", 0)
    f.face(b, 19, GROUND, 21, "chairCampingGreen", "south")
    f.face(b, 20, GROUND, 20, "chairCampingBlue", "west")
    f.face(b, 19, GROUND + 1, 20, "radioHam", "east")
    # washroom: a toilet in the corner, a sink
    f.back_to(b, 22, GROUND, 28, "cntToilet03", "north")
    f.back_to(b, 19, GROUND, 28, "utilitySink", "north")


# ---- yard -----------------------------------------------------------------------------------------------------------
def canopy():
    """The pump canopy west of the drive: four slim columns, a thin flat roof with a deep red fascia, two pumps on
    an island."""
    x0, z0, x1, z1 = 5, 10, 11, 15
    top = GROUND + 4
    for x, z in ((6, 11), (10, 11), (6, 14), (10, 14)):
        for y in range(GROUND, top):
            b.put(x, y, z, "concreteShapes:pillar50", 0,
                  paint(P["white"]))
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            # a fascia a block deep (upper half of one cell, lower half of the next) round a half-block roof
            if x in (x0, x1) or z in (z0, z1):
                d.put_toward(b, x, top, z, "concreteShapes:cubeHalf", "bottom", tex=paint(P["red"]))
                d.put_toward(b, x, top - 1, z, "concreteShapes:cubeHalf", "top", tex=paint(P["red"]))
            else:
                d.put_toward(b, x, top, z, "concreteShapes:cubeHalf", "bottom", tex=paint(P["white"]))
    sign(SITE, "gas", 7, top, z0 - 1, facing="south", bg=P["red"], ink=P["white"], board=False)
    # the island: two pumps back to back, one facing each bay
    f.face(b, 8, GROUND, 12, "cntGasPumpEmpty", "east")
    f.face(b, 8, GROUND, 13, "cntGasPumpEmpty", "west")
    SITE.lights_extra = [(x, top - 1, z) for x, z in ((7, 12), (9, 13))]


def booth():
    """The guard booth west of the gate: a plank shed with a window on the drive and one on the road."""
    x0, z0, x1, z1 = 11, 5, 14, 8
    SITE.shell(x0, z0, x1, z1, GROUND - 1, GROUND + 3, {"all": P["plywood"], "top": P["tarpaper"]}, mat=WOOD)
    SITE.room("booth", "booth", 12, 6, 13, 7, h=3, floor=P["plywood"], wall=P["plywood"], ceil=P["wood_ceiling"],
              lights=0, dress=1)
    SITE.door(12, GROUND, z1, "commercialDoorV1Grey")
    SITE.windows("booth", "east", [0, 1], rows=(1,), kind="glass", rng_broken=0.3)
    f.face(b, 13, GROUND, 6, "chairCampingRed", "east")
    d.course(b, x0, x1, z0, z1, GROUND + 2, strip=P["plywood"])
    SITE.must_reach["booth"] = (12, GROUND, 7)


def lean_to():
    """The workshop against the east rampart: a tin roof on posts over the workstations."""
    x0, z0, x1, z1 = 25, 8, 29, 16
    top = GROUND + 3                        # the roof: plates laid on the post heads, headroom GROUND..GROUND+2
    # posts along the open front and against the rampart at the back (between the workstations), so no part of
    # the tin roof is more than two cells from a post; the roof rests on them (a plate hung from a post's side
    # falls on a server)
    for x, z in ((x0, z0), (x0, 12), (x0, z1), (x1, z0), (x1, 11), (x1, z1 + 1)):
        for y in range(GROUND, top - 1):
            b.put(x, y, z, WOOD, 0, paint(LOG))
        b.put(x, top - 1, z, W + "pillar50", 0, paint(LOG))     # a narrower post head under the roof
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 2 if x == x1 else z1 + 1):
            if b.is_air(x, top, z):
                d.put_toward(b, x, top, z, M + "plate", "bottom", tex=paint(P["rust"]))
    # boards close the space under the rampart behind the workshop: the workstations' back wall
    for z in range(z0, z1 + 2):
        for y in range(GROUND, WALK):
            b.put(x1 + 1, y, z, WOOD, 0, paint(BOARDS))
    # workstations with their backs to the rampart; the owners can use them
    for name, zs in (("workbench", (9, 10)), ("forge", (12, 13)), ("chemistryStation", (15, 16, 14))):
        assert any(SITE.back(29, GROUND, z, name, "east") for z in zs), name
    SITE.lay(26, GROUND, 14, "decoCarTireStack")
    SITE.must_reach["workbench"] = (28, GROUND, 9)
    SITE.must_reach["forge"] = (28, GROUND, 12)


def mess():
    """A campfire with camp chairs round it, and a picnic table by the store."""
    b.put(21, GROUND, 11, "campfire", 0)
    for (x, z), toward in {(21, 13): "south", (23, 11): "west", (19, 11): "east", (21, 9): "north"}.items():
        f.face(b, x, GROUND, z, rng.choice(["chairCampingGreen", "chairCampingBlue", "chairCampingBrown"]), toward)
    SITE.lay(20, GROUND, 16, "decoPicnicTable", 0)
    SITE.must_reach["campfire"] = (22, GROUND, 12)


def garden():
    """Raised beds west of the store: potatoes and corn the garrison grows, a picket fence across their south end."""
    fence_ = W + "fence"
    for x in range(5, 9):
        b.put(x, GROUND, 20, fence_, shapes.rot_edges(fence_, {"south"}), paint(11))
    for y in range(GROUND, WALK):            # the fence ends on a square prop under the rampart, not a round one
        b.put(4, y, 20, WOOD, 0, paint(LOG))
    for x in (6, 7):
        for z in range(21, 27):
            b.put(x, GROUND, z, "farmPlotBlockRaised", 0)
            plant = "plantedCorn3Harvest" if x == 6 else "plantedPotato3Harvest"
            if (z + x) % 3:
                b.put(x, GROUND + 1, z, plant, rng.randrange(4))


def yard_props():
    # outside: jersey barriers either side of the road in
    for x, z in ((12, 0), (21, 1)):
        b.put(x, GROUND, z, "barrierConcrete", 0)
    b.put(26, GROUND, 25, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (24, GROUND, 25)
    for x, z in ((24, 20), (24, 21), (27, 22), (5, 8), (6, 8)):
        SITE.lay(x, GROUND, z, "cntBarrelPlasticSingle00")
    for x, z in ((27, 6), (8, 7)):
        SITE.lay(x, GROUND, z, "palletBrownBoxesTop")
    # junk, tyres and rubble on the gravel, kept off the drive and the stair feet
    SITE.keep |= {(x, GROUND, z) for x in range(GATE[0] - 1, GATE[1] + 2) for z in range(0, 19)}
    SITE.lot_junk(28)
    for x, z in ((24, 7), (8, 16)):
        SITE.lay(x, GROUND, z, "decoCarTirePile")
    # sandbag pile and spare bags by the booth
    SITE.lay(9, GROUND, 6, "sandbagPile01")


def lights():
    for name, (x0, z0, x1, z1) in TOWERS.items():
        cx, cz = (x0 + 1, z0 + 1)
        b.put(cx, DECK + 2, cz, "lanternOld_04", 0)
        b.light_on(cx, DECK + 2, cz)
    for c in getattr(SITE, "lights_extra", []):
        b.put(*c, "lanternOld_04", 0)
        b.light_on(*c)


# ---- sentry round ---------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, z: ("T", (x, DECK, z))           # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = False
    SITE.route = [
        T(29, 4),                                   # SE tower
        Wk(30, 7, DECK), Wk(30, 10), Wk(30, 24),    # down its north flight, along the east rampart
        Wk(30, 27, DECK),                           # up to the NE tower
        T(29, 29),
        Wk(27, 30, DECK), Wk(24, 30), Wk(10, 30),   # down its west flight, along the north rampart
        Wk(7, 30, DECK),                            # up to the NW tower
        T(4, 29),
        Wk(4, 27, DECK), Wk(4, 24), Wk(4, 10),      # down its south flight, along the west rampart
        Wk(4, 7, DECK),                             # up to the SW tower
        T(4, 4),
    ]


def main():
    ground()
    walls()
    rampart()
    towers()
    store()
    booth()
    tower_stairs()
    rampart_stairs()
    parapets()
    store_inside()
    canopy()
    lean_to()
    mess()
    garden()
    yard_props()
    store_facade()
    lights()
    round_()
    SITE.road_exit(GATE[0], 0, w=3)
    SITE.finish(RAW)


if __name__ == "__main__":
    main()
