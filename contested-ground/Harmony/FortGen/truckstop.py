"""cg_base_truckstop: the tier 3 fort. A highway truck stop that survivors walled in with what the lot had: shipping
containers lined end to end round it, two box trailers on their chassis either side of a wide truck gate, and a
lookout raised on two stacked containers in each corner. Inside: the diner (the quartermaster behind the counter,
booths for the mess, the kitchen), the motel's L of rooms turned into garrison bunks and a washroom, the repair
garage with the workstations, the diesel canopy over the drive, the truck park with a rig, and the yard junk.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3):
- The ring: container interiors on the bands 3-5 and 54-56 (each container is three cells wide inside; the game's
  side and end panels stand in the cells round it, on the edge next to the inside). West and east runs (along z,
  z 8-51) and the north run (along x, x 11-48): containers end to end with a gap of two or more cells where two
  ends meet, closed on the outer face with corrugated sheet or chain-link (wider gaps take a sheet-metal patch).
  The containers are filled down the middle (a sheet-metal spine clear of the panels) and carry a tread-plate deck
  at y 6 (DECK), the wall walk: sheet breastwork on the outer edge, a pipe rail on the yard edge, grating bridges
  over the gaps. (The game's own container roof falls on a server unless something holds it; the deck doesn't.)
- Corner towers: two six-long containers stacked (x 3-8 / 51-56 on the south and north bands), the lookout on top
  walked at y 9 (TOP: its floor is the upper container's top, so a sentry's feet stand in open air), sandbagged on
  its two outer edges, a tin roof on steel posts (three where two flights arrive). Three solid steps up from each
  side run, the full width of the deck, the breastwork rising beside them, and a plate landing bridge onto it.
- South side: SW tower, a box trailer on the game's flatbed chassis (x 12-23), the truck gate (x 25-34, no door), a
  second trailer (x 36-47), the SE tower. Jersey barriers, razor wire and the pole sign along the road.
- Sentries walk SE -> E run -> NE -> N run -> NW -> W run -> SW and back (no walk crosses the gate).
- Diner (x 21-38, z 40-51): booths along the front windows, the counter with stools (the quartermaster's desk is
  behind it at 27, 3, 46), the kitchen behind, a radio office and a pantry.
- Motel (an L: south wing x 7-21, z 8-13 and west wing x 7-12, z 16-45): bunk rooms off a covered walk, the washroom
  at the west wing's north end, cars nosed in to the rooms.
- Garage (x 39-52, z 8-22, a low corrugated gable): a seven-wide roll-up door on the north, workbench, forge and
  chemistry station along the back wall, a car in the bay, shelving and a tyre rack; the cement mixer on the apron.
- Yard: the diesel canopy over the drive inside the gate (pumps on an island), parking in front of the diner and the
  motel, the truck park with a rig and a box truck (east), dew collectors and the grill (north-west), the
  generator and the diesel tank (north-east), street lights, junk and loose loot on the asphalt. Two yard flights
  up to the walk: by the motel's north end and by the garage.

No sleepers, no loot room, no traps, no locked doors.
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import C, M, W, sign                              # noqa: E402
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

S = 60
SITE = FortSite("cg_base_truckstop", 3, (S, 18, S), theme="cgfort")
b = SITE.b
rng = SITE.rng

FAILED = []                # props that didn't fit (printed at the end, to fix by hand)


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
DECK = G + 3               # wall-walk feet (tread plates at the bottom of this layer)
TOP = G + 6                # lookout feet
ST = "steelShapes:"
PLATE = ST + "plate"
TREAD = 143                # Tread_plate
RAIL = ST + "catwalkV2RailOnly"
RAIL_CORNER = ST + "catwalkV2RailOnlyCorner"
STAIR = ST + "stairsFilledVerticalUV"
STEELC = ST + "cube"
SHEET = M + "plate"        # corrugated sheet, left unpainted (the galvanised ribs)
POST = ST + "pillar100"
PROP = ST + "pillar50"     # props inside the containers, clear of their panels
SPINE = M + "cube"          # the fill down a container's middle lane (never seen)
BLACK = 12
RUST = P["rust"]

PANEL_ROT = {"north": 0, "east": 1, "south": 2, "west": 3}  # a container panel turned r stands on this edge
COLOURS = ["Blue", "Orange", "Green", "White"]


def put_air(x, y, z):
    if b.name(x, y, z) not in ("air", "child"):
        b.put(x, y, z, "air")


def deck_plate(x, y, z):
    d.put_toward(b, x, y, z, PLATE, "bottom", tex=paint(TREAD))


# ---- containers -----------------------------------------------------------------------------------------------------
class Box:
    """One container: interior cells a0..a1 along `axis`, c0..c0+2 across, y..y+2 high."""

    def __init__(self, axis, a0, length, c0, y):
        self.axis, self.a0, self.a1, self.c0, self.y = axis, a0, a0 + length - 1, c0, y

    def cell(self, a, c, y):
        return (a, y, c) if self.axis == "x" else (c, y, a)


def container(axis, a0, length, c0, y, colour, ends=("cap", "doors"), spine=True, deck=True, text=(), props=()):
    """A shipping container from the game's own panels (the side panel three long, the cap, the closed doors), a
    spine of sheet-metal cubes down the middle lane that carries the deck of tread plates laid on top (the panels
    are models: nothing rests on them, and a spine clear of them doesn't fight their faces), and `props`: (a, c) cells of the side lanes that get a slim steel column from the floor
    (under sandbags, posts, stairs). `text`: side panels (index along, panel row) that carry the shipping line's name."""
    assert length % 3 == 0, length
    bx = Box(axis, a0, length, c0, y)
    lo_end, hi_end = ("east", "west") if axis == "x" else ("north", "south")
    for k, a in enumerate(range(a0 + 1, bx.a1, 3)):
        for c, edge in ((c0 - 1, "north" if axis == "x" else "east"), (c0 + 3, "south" if axis == "x" else "west")):
            kind = "SideText" if (k, c) in text else "Side"
            b.put(*bx.cell(a, c, y), f"shippingContainer{kind}{colour}", PANEL_ROT[edge])
    for a, edge, kind in ((a0 - 1, lo_end, ends[0]), (bx.a1 + 1, hi_end, ends[1])):
        name = {"cap": "shippingContainerCap", "doors": "shippingContainerDoorsClosed"}[kind] + colour
        b.put(*bx.cell(a, c0 + 1, y), name, PANEL_ROT[edge])
    if spine:
        for a in range(a0, bx.a1 + 1):
            for yy in range(y, y + 3):
                b.put(*bx.cell(a, c0 + 1, yy), SPINE, 0)
    for a, c in props:
        for yy in range(y, y + 3):
            b.put(*bx.cell(a, c, yy), PROP, 0, paint(RUST))
    if deck:
        for a in range(a0, bx.a1 + 1):
            for c in range(c0, c0 + 3):
                if b.is_air(*bx.cell(a, c, y + 3)):
                    deck_plate(*bx.cell(a, c, y + 3))
    return bx


def trailer(x0, z0, rear, colour):
    """A box trailer on its chassis along x: the game's flatbed pieces at y 3 (landing legs at the front, wheels at
    the back), a container on it (y 4-6) with its doors at the rear, the deck on top at y 7. Each flatbed piece
    shows three cells; the parents below put those over x0..x0+11 (rotation 0 has the rear to the east; the
    front and back footprints reach a cell past what they show)."""
    if rear == "east":
        parts = [("semiFlatbedFront", x0 + 1), ("semiFlatbedMiddle", x0 + 4), ("semiFlatbedMiddleWheels", x0 + 7),
                 ("semiFlatbedBack", x0 + 11)]
        rot, ends = 0, ("cap", "doors")
    else:
        parts = [("semiFlatbedBack", x0), ("semiFlatbedMiddleWheels", x0 + 4), ("semiFlatbedMiddle", x0 + 7),
                 ("semiFlatbedFront", x0 + 10)]
        rot, ends = 2, ("doors", "cap")
    for name, px in parts:
        b.put(px, G, z0 + 1, name, rot)
    return container("x", x0, 12, z0, G + 1, colour, ends=ends)


# ---- the ring -------------------------------------------------------------------------------------------------------
RAILS = {}                 # rail cell -> edges
LOOKOUT = {}               # lookout deck cell -> yard edges that may want a rail
DECKS = set()              # (x, y, z) wall-walk cells
NO_RAIL = set()            # cells where a flight or a landing meets the edge


def rail_edge(x, y, z, side):
    """A pipe rail on the `side` edge of a walk cell, standing in the open cell beyond it (on their shared edge)."""
    dx, dz = f.STEP[side]
    RAILS.setdefault((x + dx, y, z + dz), set()).add(f.OPPOSITE[side])


def lay_rails():
    for (x, y, z), edges in LOOKOUT.items():
        # a rail in the lookout's own edge cell, on the yard edge, wherever no landing comes in beyond it
        edges = {e for e in edges if b.is_air(x + f.STEP[e][0], y, z + f.STEP[e][1])}
        if edges and b.is_air(x, y, z):
            name = RAIL if len(edges) == 1 else RAIL_CORNER
            b.put(x, y, z, name, shapes.rot_edges(name, edges))
    for (x, y, z), edges in RAILS.items():
        if (x, y, z) in NO_RAIL or not b.inb(x, y, z) or not b.is_air(x, y, z):
            continue
        name = RAIL if len(edges) == 1 else RAIL_CORNER
        try:
            rot = shapes.rot_edges(name, edges)
        except shapes.UnknownShape:
            name, rot = RAIL, shapes.rot_edges(RAIL, {sorted(edges)[0]})
        b.put(x, y, z, name, rot)


class Run:
    """One side of the ring: containers end to end along `axis` on the band c0..c0+2, from the end cell a_first;
    `plan` lists container lengths and ("gap", n) extra cells between two ends."""

    def __init__(self, name, axis, c0, a_first, plan, outer, inner):
        self.name, self.axis, self.c0, self.outer, self.inner = name, axis, c0, outer, inner
        self.oc = c0 - 1 if outer in ("west", "south") else c0 + 3      # the outer panel row
        self.ic = c0 + 3 if outer in ("west", "south") else c0 - 1      # the inner (yard) panel row
        self.boxes, self.gaps = [], []
        colours = rng.sample(COLOURS, 4)
        a, extra, prev_hi = a_first, 0, None
        for item in plan:
            if isinstance(item, tuple):
                extra += item[1]
                continue
            lo = a + extra
            if prev_hi is not None:
                self.gaps.append((prev_hi, lo))                        # the two end cells and what lies between
            ends = rng.choice([("cap", "doors"), ("doors", "cap"), ("cap", "cap"), ("doors", "doors")])
            text = {(rng.randrange(item // 3), self.oc)} if rng.random() < 0.6 else set()
            self.boxes.append(container(axis, lo + 1, item, c0, G, colours[len(self.boxes) % 4], ends=ends, text=text))
            prev_hi = lo + item + 1
            a, extra = prev_hi + 1, 0
        self.a_first, self.a_last = a_first, prev_hi

    def cell(self, a, c, y):
        return (a, y, c) if self.axis == "x" else (c, y, a)

    def build(self):
        out_edge = f.OPPOSITE[self.outer]                     # the edge of the outer-row cell on the wall's face
        for g0, g1 in self.gaps:
            for a in range(g0, g1 + 1):
                for c in range(self.c0, self.c0 + 3):
                    if b.is_air(*self.cell(a, c, DECK)):
                        b.put(*self.cell(a, c, DECK), ST + "catwalkV2", 0)       # a grating bridge
                    if g0 < a < g1 and b.is_air(*self.cell(a, c, G)):          # a wider gap: a sheet-metal patch
                        for yy in range(G, DECK):
                            b.put(*self.cell(a, c, yy), M + "cube", 0, paint(RUST))
            closure(self, g0, g1)
        for a in range(self.a_first, self.a_last + 1):
            x, y, z = self.cell(a, self.oc, DECK)
            if b.is_air(x, y, z):
                sheet = SHEET if rng.random() > 0.12 else M + rng.choice(["plateDestroyed", "plateDestroyed03"])
                d.put_toward(b, x, y, z, sheet, out_edge)
            for c in range(self.c0, self.c0 + 3):
                DECKS.add(self.cell(a, c, DECK))
            rail_edge(*self.cell(a, self.c0 + (2 if self.ic > self.c0 else 0), DECK), self.inner)


def closure(run, g0, g1):
    """Close a gap between two container ends on the wall's outer face: corrugated sheet, or chain-link three high
    with razor wire at its foot outside."""
    edge = f.OPPOSITE[run.outer]
    kind = rng.choice(["sheet", "sheet", "chain"])
    sheet_paint = rng.choice([0, 0, RUST, P["blue_roof"]])
    for a in range(g0, g1 + 1):
        for k, yy in enumerate(range(G, DECK)):
            x, y, z = run.cell(a, run.oc, yy)
            if not b.is_air(x, y, z):
                continue
            if kind == "sheet":
                d.put_toward(b, x, y, z, SHEET, edge, tex=paint(sheet_paint))
            else:
                piece = ["chainlinkFenceBottomRail", "chainlinkFenceMiddleRail", "chainlinkFenceTopRail"][k]
                b.put(x, y, z, piece, {"south": 0, "west": 1, "north": 2, "east": 3}[edge])
    if kind == "chain":
        oc2 = run.oc + (-1 if run.outer in ("west", "south") else 1)
        x, y, z = run.cell((g0 + g1) // 2, oc2, G)
        if b.is_air(x, y, z):
            SITE.lay(x, y, z, "barbedWireSpindle1m")


WEST = Run("west", "z", 3, 7, [12, 9, ("gap", 2), 9, 6], "west", "east")
EAST = Run("east", "z", 54, 7, [6, 9, 12, ("gap", 2), 9], "east", "west")
NORTH = Run("north", "x", 54, 10, [9, ("gap", 2), 12, ("gap", 2), 9], "north", "south")
assert WEST.a_last == 52 and EAST.a_last == 52 and NORTH.a_last == 49, (WEST.a_last, EAST.a_last, NORTH.a_last)

# Corner towers: (name, x0 of the six-long containers, z0 of the band, outer x side, outer z side)
TOWERS = {"sw": (3, 3, "west", "south"), "se": (51, 3, "east", "south"),
          "nw": (3, 54, "west", "north"), "ne": (51, 54, "east", "north")}


def towers():
    """Two containers stacked in each corner with slim steel props under the lookout's sandbags and posts; the
    lookout deck on top, sandbags round its two outer edges, a tin roof on steel posts."""
    for name, (x0, z0, sx, sz) in TOWERS.items():
        ox = x0 if sx == "west" else x0 + 5                    # the outer column and row of the lookout
        oz = z0 if sz == "south" else z0 + 2
        ix = x0 + 5 if sx == "west" else x0
        iz = z0 + 2 if sz == "south" else z0
        two_flights = name in ("nw", "ne")
        posts = [(ox, oz), (ix, oz), (ox, iz)] + ([] if two_flights else [(ix, iz)])
        props = {(x, oz) for x in range(x0, x0 + 6)} | {(ox, z) for z in range(z0, z0 + 3)} | set(posts)
        props = {(x, z) for x, z in props if z != z0 + 1}       # the middle lane is the spine already
        cols = rng.sample(COLOURS, 2)
        ends = ("cap", "doors") if sx == "west" else ("doors", "cap")
        container("x", x0, 6, z0, G, cols[0], ends=ends, deck=False, props=props,
                  text={(rng.randrange(2), z0 - 1 if sz == "south" else z0 + 3)})
        container("x", x0, 6, z0, G + 3, cols[1], ends=ends[::-1], deck=False, props=props)
        for x in range(x0, x0 + 6):
            for z in range(z0, z0 + 3):
                if (x, z) in posts:
                    for yy in (TOP, TOP + 1):
                        b.put(x, yy, z, POST, 0, paint(P["metal_base"]))
                elif x == ox or z == oz:
                    side = sx if x == ox and z != oz else sz
                    if x == ox and z == oz:
                        side = sz
                    b.put(x, TOP, z, "sandbagStraight01", fronts.rot_facing("sandbagStraight01", side))
                else:
                    # the lookout's floor is the top of the upper container: its spine, and tread plates laid
                    # under the top of the side lanes, so a sentry's feet at TOP stand in open air (the spawner
                    # wants that of a tower post)
                    if z != z0 + 1:
                        d.put_toward(b, x, TOP - 1, z, PLATE, "top", tex=paint(TREAD))
                    DECKS.add((x, TOP, z))
        # the roof: corrugated sheets on the posts' heads, a cell of overhang all round
        for x in range(x0 - 1, x0 + 7):
            for z in range(z0 - 1, z0 + 4):
                if not b.inb(x, TOP + 2, z):
                    continue
                inward = [side for side, (ddx, ddz) in f.STEP.items()
                          if x0 <= x + ddx <= x0 + 5 and z0 <= z + ddz <= z0 + 2
                          and not (x0 <= x <= x0 + 5 and z0 <= z <= z0 + 2)]
                if inward:
                    d.put_toward(b, x, TOP + 2, z, M + "plateHalf", "bottom", inward[0], tex=paint(RUST))
                elif x0 <= x <= x0 + 5 and z0 <= z <= z0 + 2:
                    d.put_toward(b, x, TOP + 2, z, SHEET, "bottom", tex=paint(RUST))
        b.put(x0 + (2 if sx == "west" else 3), TOP + 1, z0 + 1, "lanternOld_04", 0)
        b.light_on(x0 + (2 if sx == "west" else 3), TOP + 1, z0 + 1)
        # yard edges of the lookout: a rail where nothing arrives (lay_rails decides, once the landings are built)
        for x in range(x0, x0 + 6):
            if (x, iz) not in posts and x != ox:
                LOOKOUT.setdefault((x, TOP, iz), set()).add("north" if sz == "south" else "south")
        for z in range(z0, z0 + 3):
            if (ix, z) not in posts and z != oz:
                LOOKOUT.setdefault((ix, TOP, z), set()).add("east" if sx == "west" else "west")


def corner_gaps():
    """Where a run's end meets a tower: sheet on the outer face up to the landing over the gap."""
    for run, cells in ((WEST, (6, 7, 52, 53)), (EAST, (6, 7, 52, 53)), (NORTH, (9, 10, 49, 50))):
        edge = f.OPPOSITE[run.outer]
        for a in cells:
            for yy in range(G, TOP):
                x, y, z = run.cell(a, run.oc, yy)
                if b.is_air(x, y, z):
                    d.put_toward(b, x, y, z, SHEET, edge)


def tower_flight(run, a_top, climb):
    """Three solid steps up from a run's deck to a tower's lookout, the full width of the container, the top step at
    a_top; the yard lane is railed and the sheet breastwork steps up beside the outer lane. The landing is a plate
    bridge (TOP) over the run's end cell and the tower's panel row, railed both sides, onto the lookout."""
    s = 1 if climb in ("north", "east") else -1
    foot = a_top - 2 * s
    lanes = list(range(run.c0, run.c0 + 3))
    yard_lane = run.c0 + 2 if run.ic > run.c0 else run.c0
    outer_lane = run.c0 if run.ic > run.c0 else run.c0 + 2
    for i in range(5):
        a = foot + i * s
        for c in lanes:
            for yy in range(DECK, TOP + 2):
                put_air(*run.cell(a, c, yy))
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    right = (run.cell(0, 1, 0)[0] * rx + run.cell(0, 1, 0)[2] * rz) > 0  # does +c run to the right of the climb?
    first_c = run.c0 if right else run.c0 + 2
    yard_is_right = (run.ic > run.c0) == right
    x, _, z = run.cell(foot, first_c, DECK)
    for i in range(3):                                  # props in the container under the side lanes of the steps
        for c in (run.c0, run.c0 + 2):
            cx, _, cz = run.cell(foot + i * s, c, 0)
            for yy in range(G, DECK):
                if b.is_air(cx, yy, cz):
                    b.put(cx, yy, cz, PROP, 0, paint(RUST))
    f.stair_flight(b, x, DECK, z, climb, 3, width=3, name=STAIR, fill=STEELC, tex=paint(TREAD),
                   rail="right" if yard_is_right else "left")
    edge = f.OPPOSITE[run.outer]
    for i in range(3):                                  # the breastwork rises with the steps
        for yy in range(DECK + 1, DECK + i + 2):
            cell = run.cell(foot + i * s, run.oc, yy)
            if b.is_air(*cell):
                d.put_toward(b, *cell, SHEET, edge)
    for k in (1, 2):                                     # the landing bridge
        for c in lanes:
            deck_plate(*run.cell(a_top + k * s, c, TOP))
            DECKS.add(run.cell(a_top + k * s, c, TOP))
        rail_edge(*run.cell(a_top + k * s, outer_lane, TOP), run.outer)
        rail_edge(*run.cell(a_top + k * s, yard_lane, TOP), run.inner)
    for c in lanes:
        NO_RAIL.add(run.cell(a_top + 2 * s, c, TOP))
    for i in range(4):
        NO_RAIL.add(run.cell(foot + i * s, run.ic, DECK))
    SITE.keep |= {run.cell(foot - s, c, DECK) for c in lanes}


def flights():
    tower_flight(WEST, 8, "south")        # SW
    tower_flight(WEST, 51, "north")       # NW
    tower_flight(EAST, 8, "south")        # SE
    tower_flight(EAST, 51, "north")       # NE
    tower_flight(NORTH, 11, "west")       # NW
    tower_flight(NORTH, 48, "east")       # NE


def yard_flight(x, z, climb, rail):
    """Three steps from the yard up to the wall walk, two wide, arriving over the run's yard panel row on plates."""
    dx, dz = f.STEP[climb]
    f.stair_flight(b, x, G, z, climb, 3, width=2, name=STAIR, fill=STEELC, tex=paint(TREAD), rail=rail)
    rx, rz = dz, -dx
    for w in range(2):
        lx, lz = x + dx * 3 + rx * w, z + dz * 3 + rz * w
        put_air(lx, DECK, lz)
        deck_plate(lx, DECK, lz)
        NO_RAIL.add((lx, DECK, lz))
        DECKS.add((lx, DECK, lz))
        SITE.keep.add((x - dx + rx * w, G, z - dz + rz * w))


def south_side():
    """The trailers either side of the gate; jersey barriers and wire in front of them and the towers."""
    trailer(12, 3, "east", "Orange")
    trailer(36, 3, "west", "Blue")
    for x0, x1 in ((9, 11), (48, 50)):                          # tower to trailer: sheet on the face
        for x in range(x0, x1 + 1):
            for yy in range(G, G + 4):
                if b.is_air(x, yy, 2):
                    d.put_toward(b, x, yy, 2, SHEET, "north", tex=paint(RUST))
    for x in (10, 49):
        SITE.lay(x, G, 1, "barrierConcrete", 0)
    for x in (14, 18, 22, 37, 41, 45):
        SITE.lay(x, G, 1, "barrierConcrete", 0)
    for x in (16, 20, 39, 43):
        SITE.lay(x, G, 0, "barbedWireSpindle", 0)
    # the truck stop's pole sign by the road: two steel poles, a sheet board, the letters on its road side
    for x in (39, 43):
        for y in range(G, G + 6):
            b.put(x, y, 1, ST + "pillar50", 0)
    for x in range(36, 48):
        # on the letters' side of its cell: a sheet at the far side left them floating a block off it
        d.put_toward(b, x, G + 6, 1, ST + "plate", "south", tex=paint(P["blue"]))
    sign(SITE, "truck stop", 37, G + 6, 0, facing="south", bg=P["blue"], ink=P["white"], board=False)
    # the trailers' tops: sheet breastwork on the road side, a rail on the yard side (a cell of it broken)
    for x in list(range(12, 24)) + list(range(36, 48)):
        d.put_toward(b, x, G + 4, 2, SHEET, "north")
        name = ST + ("railingBroke01" if x in (17, 41) else "railing")
        b.put(x, G + 4, 6, name, shapes.rot_edges(ST + "railing", {"south"}))


# ---- ground ---------------------------------------------------------------------------------------------------------
GATE = (25, 34)


def ground():
    b.fill(1, G - 1, 1, S - 2, G - 1, S - 2, "terrGravel")
    # the road apron and the drive: gate -> under the canopy -> the diner
    b.fill(GATE[0] - 2, G - 1, 0, GATE[1] + 2, G - 1, 9, "terrAsphalt")
    b.fill(GATE[0], G - 1, 10, GATE[1], G - 1, 38, "terrAsphalt")
    b.fill(14, G - 1, 14, GATE[0], G - 1, 36, "terrAsphalt")          # the motel court
    b.fill(GATE[1], G - 1, 23, 52, G - 1, 44, "terrAsphalt")          # garage apron and the truck park
    b.fill(21, G - 1, 32, 38, G - 1, 37, "terrAsphalt")               # diner parking
    b.fill(29, G - 1, 11, 30, G - 1, 16, "terrConcrete")              # the pump island
    for z in range(19, 31, 2):
        b.put(29, G, z, "concreteShapes:roadPaintDash", 1, paint(north=152))


def door_trim(x, y, z, face, tex=0, material=W):
    """Trim boards up both jambs of the door at (x, y, z), in the cells beside it on the `face` side of its wall."""
    dx, dz = f.STEP[face]
    along = ("east", "west") if face in ("north", "south") else ("north", "south")
    for side in along:
        sx, sz = f.STEP[side]
        jx, jz = x + dx - sx, z + dz - sz                  # beside the doorway, the jamb toward `side`
        for yy in (y, y + 1):
            if b.is_air(jx, yy, jz):
                d.put_toward(b, jx, yy, jz, material + "doorTrim1m", f.OPPOSITE[face], side, tex=tex)


def trim_inside(room, material="woodShapes", tex=0):
    """Sill, lintel and jambs round each window of a room, on the room's side of the wall."""
    r = SITE.rooms[room]
    for side in ("north", "south", "east", "west"):
        cells = r.side_cells(side)
        run = []
        for a, (x, z) in enumerate(cells + [(None, None)]):
            win = x is not None and any("window" in b.name(x, y, z).lower() for y in (r.y + 1, r.y + 2))
            if win:
                run.append((x, z))
                continue
            if run:
                ys = [y for y in range(r.y, r.y + r.h) if "window" in b.name(run[0][0], y, run[0][1]).lower()]
                lo, hi = (run[0][0], ys[0], run[0][1]), (run[-1][0], ys[-1], run[-1][1])
                d.window_trim(b, lo, hi, f.OPPOSITE[side], material=material, tex=tex)
                run = []


# ---- the diner ------------------------------------------------------------------------------------------------------
DINER = (21, 40, 38, 51)   # outer walls
DROOF = G + 4              # roof slab
COUNTER_Z = 45


def diner():
    x0, z0, x1, z1 = DINER
    SITE.shell(x0, z0, x1, z1, G - 1, DROOF, {"all": P["adobe_white"], "top": P["tarpaper"]}, mat=C)
    SITE.room("dining", "diner", 22, 41, 33, 46, floor=P["tile2"], wall=P["drywall_creme"], ceil=P["drop_ceiling"],
              lights=4, dress=0.8, crown=P["white"])
    SITE.room("kitchen", "kitchen", 22, 48, 33, 50, floor=P["tile_industrial"], wall=P["tile5"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.6)
    SITE.room("office", "radio", 35, 41, 37, 44, floor=P["carpet3"], wall=P["wallpaper2"], ceil=P["drop_ceiling"],
              lights=4, dress=1, crown=P["crown_oak"])
    SITE.room("pantry", "storage", 35, 46, 37, 50, floor=P["concrete"], wall=P["concrete_wall"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.6)
    for x in (31, 32):                                         # the front door (a double door)
        SITE.door(x, G, z0, "commercialDoorV2Red")
    SITE.door(33, G, 47, "commercialDoorV1Grey")               # behind the counter into the kitchen
    SITE.door(34, G, 43, "commercialDoorV1Grey")               # dining -> office
    SITE.door(34, G, 49, "commercialDoorV1Grey")               # kitchen -> pantry
    SITE.door(x0, G, 49, "commercialDoorV1Grey")               # kitchen back door to the yard
    SITE.opening(26, 47, 28, 47, G + 1, h=1)                   # the serving hatch over the pass
    # the front: a long run of framed panes over the booths, the office's side window
    SITE.windows("dining", "south", list(range(0, 8)), rows=(1, 2), kind="steel", rng_broken=0.3)
    SITE.windows("office", "south", [1], rows=(1, 2), kind="steel", rng_broken=0.4)
    SITE.windows("office", "east", [1, 3], rows=(1, 2), kind="steel", rng_broken=0.4)
    SITE.windows("dining", "west", [1], rows=(1, 2), kind="steel", rng_broken=0.4)


def diner_inside():
    # booths along the front windows: bench, table, bench, two deep, as vanilla's diners set them
    for bx in (22, 25, 28):
        for z in (41, 42):
            b.put(bx, G, z, "restaurantBoothRed", fronts.rot_facing("restaurantBoothRed", "east"))
            b.put(bx + 2, G, z, "restaurantBoothRed", fronts.rot_facing("restaurantBoothRed", "west"))
        b.put(bx + 1, G, 41, W + "platePoleSideCentered", 5, paint(P["metal_base"], top=P["polished_wood"]))
        b.put(bx + 1, G, 42, W + "plate", 4, paint(P["polished_wood"]))
    # the counter, stools on the customer side, the quartermaster behind it
    for x in range(23, 32):
        b.put(x, G, COUNTER_Z, W + ("counterRound1m" if x == 31 else "counterBottomFiller"), 1 if x == 31 else 2,
              paint(P["red"], top=P["granite_black"]))
        if x % 2 == 0 or x == 31:
            b.put(x, G, COUNTER_Z - 1, "barStool", 2)
    f.face(b, 30, G + 1, COUNTER_Z, "cntCashRegisterRandomLootHelper", "south")
    f.face(b, 24, G + 1, COUNTER_Z, "cntCoffeeMakerCommercial", "south")
    f.face(b, 27, G + 1, COUNTER_Z, "cntSodaFountain", "south")
    SITE.desk = (27, G, COUNTER_Z + 1)
    SITE.keep |= {(x, G, z) for x in range(22, 34) for z in (43, COUNTER_Z + 1)} | {(32, G, 45), (33, G, 45),
                                                                                  (33, G, 44), (32, G, 44)}
    # behind the counter: a fridge at the far end of the staff aisle, the menu board on the back wall
    SITE.back(22, G, 46, "cntFridgeStainlessSteel", "north")
    f.hang(b, 25, G + 2, 46, "signDinersMenu2m", "north")
    # kitchen: the line along the north wall, a prep table, the back door kept clear
    SITE.back(32, G, 50, "cntFridgeStainlessSteel", "north")
    SITE.back(33, G, 50, "cntFridgeStainlessSteel", "north", allow_pair=True)
    for x in (23, 24, 25):
        SITE.back(x, G, 50, "cntCabinetBottom", "north")
    for x in (27, 28):
        SITE.back(x, G, 50, "cntStoveOldVer1Closed", "north", allow_pair=True)
        SITE.back(x, G + 2, 50, "hoodRangeGreyOffset", "north", allow_pair=True)
    SITE.back(29, G, 50, "cntCounterHollowCabinet", "north")
    SITE.back(29, G + 1, 50, "counterMountedSinkCommercial", "north")
    SITE.back(30, G, 50, "cntCabinetBottom", "north")
    SITE.back(31, G, 50, "cntCabinetBottom", "north")
    SITE.back(31, G + 1, 50, "cntMicrowaveOvenVer1Closed", "north")
    for x in (26, 27, 28):
        b.put(x, G, 48, "rustyIronTable", 0)
    SITE.keep |= {(22, G, 49), (23, G, 49), (33, G, 48), (33, G, 49), (22, G, 48), (22, G, 50)}
    # the radio office: the set on a desk, a chair, the file cabinet, a map
    f.desk(b, rng, 36, G, 41, "north", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(36, G + 1, 41, "radioHam", "north")
    SITE.back(37, G, 41, "cntFileCabinetTallClosedBrown", "east")
    f.hang(b, 35, G + 1, 44, "signBulletinBoard01", "north")
    for y in (G, G + 1):                                # a bookcase of logbooks in the corner
        b.put(37, y, 44, W + "bookcaseEmpty", 16, paint(P["oak"]))   # vanilla's turn for its back on a north wall
    # the pantry: shelving and sacks
    for z in (47, 48, 50):
        SITE.back(37, G, z, "cntStoreShelfSingleBottomEmpty", "east")
        SITE.back(37, G + 1, z, "cntStoreShelfSingleTopEmpty", "east")
    for c, n in (((35, 50), "palletBagFlourBaseFull"), ((36, 50), "cntBarrelGenericSingle00"),
                 ((35, 46), "palletBrownBoxesTop")):
        SITE.lay(c[0], G, c[1], n)
    SITE.after_mouldings.append(diner_detail)


def diner_detail():
    from story import chair_rail
    x0, z0, x1, z1 = DINER
    chair_rail(SITE, "dining")
    SITE.facade((x0, G - 1, z0, x1, DROOF, z1), plinth=True, cornice=True, pilasters=4, accent=P["red"], parapet=True,
                roof_tex=P["tarpaper"])
    d.trim_windows(b, x0, x1, z0, z1, G, DROOF - 1, material="steelShapes", tex=paint(P["white"]))
    for room in ("dining", "office", "kitchen"):
        trim_inside(room, material="steelShapes", tex=paint(P["white"]))
    chair_rail(SITE, "office")
    pantry = SITE.rooms["pantry"]
    top = pantry.y + pantry.h - 1
    for x, z in pantry.cells:
        if b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and (z - pantry.z0) % 2 == 1:
            d.put_toward(b, x, top, z, W + "floorJoist", "top", tex=paint(P["oak"]))
    dining = SITE.rooms["dining"]
    cells = [(x, z) for x, z in dining.cells if b.name(x, dining.y - 1, z).endswith(":cube") and b.is_air(x, dining.y, z)]
    for x, z in random.Random(SITE.base + "tiles").sample(cells, 7):
        b.put(x, dining.y - 1, z, "concreteShapes:cubeTileBroken", 0, int(b.textures[z, dining.y - 1, x]))
    sign(SITE, "eat", 27, DROOF + 1, z0 - 1, facing="south", bg=P["red"], ink=P["white"])
    for part, at in (("part_greeble_rooftop_03", (29, 45)), ("part_greeble_rooftop_01", (22, 43)),
                     ("part_greeble_rooftop_05", (33, 41))):
        out = b.stamp(part, at[0], DROOF + 1, at[1], replace=True)
        assert out["placed"], (part, out)
    for x in range(x0, x1 + 1):                          # its billboard frame hangs off nothing on a server
        for z in range(z0, z1 + 1):
            for y in range(DROOF + 1, DROOF + 5):
                if b.name(x, y, z).endswith(":billboard"):
                    b.put(x, y, z, "air")
    # the radio office's mast on the roof, guyed with poles
    for y in range(DROOF + 1, DROOF + 6):
        b.put(37, y, 42, ST + "pole", 0)
    # a run of parapet knocked off at the back corner, its pieces on the roof
    for x, piece in ((22, "concreteHalfDestroyed07Left"), (23, "concreteHalfDestroyed08")):
        if b.name(x, DROOF + 1, z1).startswith("concreteShapes:cubeHalf"):
            b.put(x, DROOF + 1, z1, "air")
            f.put_wreck(b, x, DROOF + 1, z1, piece, tex=paint(P["red"]))
    for x, z, n in ((23, 49, "concreteDestroyed05"), (24, 50, "concreteDestroyed06"), (22, 49, "concreteDestroyed08"),
                    (25, 50, "concreteDestroyed07")):
        if b.name(x, DROOF + 1, z).endswith(":plate"):
            b.put(x, DROOF + 1, z, "air")
            f.put_wreck(b, x, DROOF + 1, z, "concreteShapes:" + n, tex=paint(P["adobe_white"]))
    out = b.stamp("part_greeble_building_side_01", x1 + 1, G, 45, turns=1, replace=True)
    out = b.stamp("part_tank_propane_01", 30, G, 52, replace=True)
    assert out["placed"], out
    for x, z, face in ((33, 47, "south"), (34, 43, "west"), (34, 49, "west"), (x0, 49, "east")):
        door_trim(x, G, z, face, tex=paint(P["white"]), material="steelShapes:")
    # an awning over the door
    for x in range(30, 34):
        d.put_facing(b, x, G + 3, z0 - 1, M + "ramp", "south", tex=paint(P["red"]))


# ---- the motel ------------------------------------------------------------------------------------------------------
SOUTH_WING = (7, 8, 21, 13)
WEST_WING = (7, 16, 12, 45)
MROOF = G + 3              # one storey, the roof flush with the wall walk
MOTEL_WALL = P["adobe_tan"]


def motel():
    for box in (SOUTH_WING, WEST_WING):
        x0, z0, x1, z1 = box
        SITE.shell(x0, z0, x1, z1, G - 1, MROOF, {"all": MOTEL_WALL, "top": P["tarpaper"]}, mat=C)
    room = dict(h=3, floor=P["carpet4"], wall=P["wallpaper1"], ceil=P["drywall_ceiling"], lights=4, dress=1,
                crown=P["crown_oak"])
    for i, (x0, x1) in enumerate(((8, 11), (13, 16), (18, 20))):
        SITE.room(f"bunk_s{i}", "bunk", x0, 9, x1, 12, **room)
    for i, z0 in enumerate((17, 22, 27, 32)):
        SITE.room(f"bunk_w{i}", "bunk", 8, z0, 11, z0 + 3, **room)
    SITE.room("washroom", "bath", 8, 37, 11, 44, h=3, floor=P["tile1"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=4, dress=0, crown=P["white"])
    door = "commercialDoorV1Grey"
    for x, win in ((9, 11), (14, 16), (18, 20)):
        SITE.door(x, G, 13, door)
        SITE.pane(win, G + 1, 13, kind="wood", broken=0.4)
    for z0 in (17, 22, 27, 32):
        SITE.door(12, G, z0 + 1, door)
        SITE.pane(12, G + 1, z0 + 3, kind="wood", broken=0.4)
    SITE.door(12, G, 38, door)
    SITE.keep |= {(win, G, 12) for _, win in ((9, 11), (14, 16), (18, 20))} | {(11, G, z0 + 3) for z0 in (17, 22, 27, 32)}
    SITE.windows("washroom", "east", [6], rows=(2,), kind="steel", rng_broken=0.3)


def arcade():
    """The motel's covered walk: a half-block roof on square posts, laid on the posts' heads and on the wings'
    roof slabs; a breezeway between the wings."""
    top = MROOF
    cells = {(x, z) for x in (13, 14) for z in range(16, 46)} | {(x, z) for x in range(7, 22) for z in (14, 15)}
    posts = [(14, z) for z in (20, 25, 30, 35, 40, 45)] + [(x, 15) for x in (14, 17, 20)]
    for x, z in posts:
        for y in range(G, top):
            b.put(x, y, z, ST + "pillar50", 0, paint(P["white"]))
    edge = {(14, z): "east" for z in range(16, 46)} | {(x, 15): "north" for x in range(15, 22)}
    for x, z in cells:
        if not b.is_air(x, top, z):
            continue
        if (x, z) in edge:                      # the walk's outer edge: a shingled mansard band on the posts
            d.put_facing(b, x, top, z, "woodShapes:wedge60", edge[(x, z)], tex=paint(P["shingles"]))
        else:
            d.put_toward(b, x, top, z, "concreteShapes:cubeHalf", "bottom", tex=paint(P["dark_grey"],
                                                                                     top=P["tarpaper"]))
    SITE.keep |= {(13, G, z) for z in range(16, 46)} | {(x, G, 14) for x in range(7, 22)}


def motel_inside():
    # bunks with their heads on the back wall (the footprint runs back from the parent, so the parent is the foot)
    for x0, x1 in ((8, 11), (13, 16), (18, 20)):
        for x in (x0, x1):
            b.put(x, G, 10, "bunkBedMessy" if (x + x0) % 2 else "bunkBedMade", fronts.rot_back_to("bunkBedMade", "south"))
        SITE.back(x0 + 1, G, 9, "cntNightstandRandomLootHelper", "south")
    for z0 in (17, 22, 27, 32):
        for z in (z0, z0 + 3):
            b.put(9, G, z, "bunkBedMessy" if z == z0 else "bunkBedMade", fronts.rot_back_to("bunkBedMade", "west"))
        SITE.back(8, G, z0 + 2, "cntNightstandRandomLootHelper", "west")
        SITE.back(8, G, z0 + 1, "cntLockersTallClosed", "west")
    # washroom: two stalls on the west wall, sinks on the north wall, showers at the far end
    f.stall_row(b, 8, G, 38, back="west", count=2)
    for x in (9, 10):
        SITE.back(x, G, 44, "pedestalSink", "north", allow_pair=True)
        if x == 9:
            d.put_toward(b, x, G + 1, 44, "concreteShapes:mirror", "north")
        else:
            SITE.back(x, G + 1, 44, "cntMedicineCabinetClosed", "north", allow_pair=True)
    SITE.back(8, G + 2, 43, "showerHead", "west")
    # the walk: chairs by the doors, the ice machine in the breezeway
    SITE.back(8, G, 14, "cntIceMachine", "south")
    SITE.back(7, G, 15, "cntAllVendingMachinesRandomLootHelper", "north")
    for c, toward in (((13, 21), "east"), ((13, 31), "east"), ((16, 14), "south")):
        SITE.face(c[0], G, c[1], "chairCampingBlue", toward)
    SITE.after_mouldings.append(motel_detail)


def motel_detail():
    for box in (SOUTH_WING, WEST_WING):
        x0, z0, x1, z1 = box
        SITE.facade((x0, G - 1, z0, x1, MROOF, z1), plinth=True, cornice=True, pilasters=0, accent=P["dark_grey"],
                    parapet=False, roof_tex=P["tarpaper"])
    sign(SITE, "motel", 15, MROOF + 1, 13, facing="north", bg=P["blue"], ink=P["white"])
    sign(SITE, "wash", 13, G + 2, 39, facing="east", bg=P["blue"], ink=P["blue"], board=False)
    for part, at in (("part_greeble_rooftop_06", (8, 26)), ("part_greeble_rooftop_09", (14, 9))):
        out = b.stamp(part, at[0], MROOF + 1, at[1], replace=True)
    for box, sides in ((SOUTH_WING, ("north",)), (WEST_WING, ("east",))):
        d.trim_windows(b, box[0], box[2], box[1], box[3], G, MROOF - 1, sides=sides, tex=paint(BLACK))
    for name in ("bunk_s0", "bunk_s1", "bunk_s2", "bunk_w0", "bunk_w1", "bunk_w2", "bunk_w3"):
        trim_inside(name, tex=paint(BLACK))
    for x in (9, 14, 18):
        door_trim(x, G, 13, "south", tex=paint(BLACK))
    for z in (18, 23, 28, 33, 38):
        door_trim(12, G, z, "west", tex=paint(BLACK))


# ---- the garage -----------------------------------------------------------------------------------------------------
GARAGE = (39, 8, 52, 22)
GROOF = G + 5


def garage():
    x0, z0, x1, z1 = GARAGE
    SITE.shell(x0, z0, x1, z1, G - 1, GROOF, {"all": P["blue_roof"], "top": P["corrugated"]},
               mat="corrugatedMetalShapes:cube")
    SITE.room("garage", "garage", x0 + 1, z0 + 1, x1 - 1, z1 - 1, h=5, floor=P["concrete"], wall=P["steel_wall"],
              ceil=P["rust"], lights=4, dress=0.8)
    b.clear(41, G, z1, 47, G + 3, z1)
    b.put(44, G, z1, "rollUpDoor7x4White", 0)
    b.mark_inside(41, G, z1, 47, G + 3, z1)
    SITE.door(49, G, z1, "commercialDoorV1Grey")
    SITE.windows("garage", "west", [2, 3, 8, 9], rows=(2, 3), kind="steel", rng_broken=0.5)
    d.gable_roof(b, x0 - 1, x1, z0 - 1, z1 + 1, GROOF + 1, ridge="z", pitch="low",
                 material="corrugatedMetalShapes", tex=paint(57), ends="corrugatedMetalShapes", ends_tex=paint(140),
                 inset=1, inside_tex=paint(P["steel_wall"]))
    SITE.keep |= {(x, G, z) for x in range(41, 48) for z in range(z1 - 3, z1 + 3)} | {(49, G, z1 - 1), (49, G, z1 + 1)}


def garage_inside():
    x0, z0, x1, z1 = GARAGE
    # the workstations with their backs to the south wall: working ones the owners can use
    for name, xs in (("workbench", (42, 43)), ("forge", (46, 45)), ("chemistryStation", (49, 50))):
        assert any(SITE.back(x, G, z0 + 1, name, "south") for x in xs), name
    SITE.must_reach["workbench"] = (42, G, z0 + 2)
    SITE.must_reach["forge"] = (45, G, z0 + 2)
    # a car in the bay with its parts round it, tyres, the parts shelving on the east wall
    b.put(44, G, 16, "cntCar03SedanDamage1v03", fronts.rot_facing("cntCar03SedanDamage1v03", "north"))
    for x, z, n in ((43, 12, "decoCarMotorFlat"), (47, 15, "decoCarTireStack"), (47, 12, "decoCarTirePile"),
                    (41, 18, "cntBarrelOilSingle00"), (41, 19, "cntBarrelOilSingle00")):
        SITE.lay(x, G, z, n)
    for z in (13, 14, 15, 17, 18):
        SITE.back(x1 - 1, G, z, "cntStoreShelfSingleBottomEmpty", "east")
        SITE.back(x1 - 1, G + 1, z, "cntStoreShelfSingleTopEmpty", "east")
    for z in (14, 15):
        SITE.back(x0 + 1, G, z, "cntRollingToolBoxRandomLootHelperRed", "west")
    SITE.back(x0 + 1, G, 10, "tableSaw", "west")
    for z in (18, 19, 20):                              # a tyre rack: steel beams on the west wall, tyres under
        for y in (G + 1, G + 2):
            d.put_toward(b, x0 + 1, y, z, ST + "iBeam", "west", "bottom")
    for x in (44, 47):
        b.put(x, GROOF - 1, 12, "lanternOld_04", 0)
        b.light_on(x, GROOF - 1, 12)
    SITE.after_mouldings.append(garage_detail)


def garage_detail():
    x0, z0, x1, z1 = GARAGE
    d.course(b, x0, x1, z0, z1, G, strip=P["dark_grey"])
    top = GROOF - 1
    for x in range(x0 + 1, x1):
        for z in range(z0 + 1, z1):
            if (z - z0) % 3 == 1 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
                b.put(x, top, z, M + "iBeamCentered", 12, paint(RUST))
    d.trim_windows(b, x0, x1, z0, z1, G, GROOF - 1, sides=("west",), material="steelShapes")
    for x, side in ((40, "east"), (48, "west")):
        for y in range(G, G + 4):
            d.put_toward(b, x, y, z1 + 1, ST + "cubeQuarter", "south", side, tex=paint(P["yellow"]))
    sign(SITE, "repair", 47, G + 4, z1 + 1, facing="north", bg=P["white"], ink=P["white"], board=False)
    d.course(b, x0, x1, z0, z1, GROOF, strip=P["white"])


# ---- the yard -------------------------------------------------------------------------------------------------------
CANOPY = (24, 10, 35, 17)
CTOP = G + 5


def canopy():
    """The diesel canopy over the drive: square steel columns either side of the lanes and on the island, a flat
    roof with a deep blue fascia, the pumps on the island facing each lane."""
    x0, z0, x1, z1 = CANOPY
    for x in (x0, 29, 30, x1):
        for z in (z0 + 1, z1 - 1):
            for y in range(G, CTOP):
                b.put(x, y, z, POST, 0, paint(P["metal_base"]))
    for x in range(x0 - 1, x1 + 2):
        for z in range(z0 - 1, z1 + 2):
            edge = x in (x0 - 1, x1 + 1) or z in (z0 - 1, z1 + 1)
            if edge:                            # a fascia a block and a half deep, standing proud of the roof
                b.put(x, CTOP, z, "concreteShapes:cube", 0, paint(P["blue"]))
                d.put_toward(b, x, CTOP - 1, z, "concreteShapes:cubeHalf", "top", tex=paint(P["white"]))
            else:
                d.put_toward(b, x, CTOP, z, "concreteShapes:cubeHalf", "bottom", tex=paint(P["white"]))
    sign(SITE, "diesel", 27, CTOP, z0 - 2, facing="south", bg=P["blue"], ink=P["white"], board=False)
    sign(SITE, "fuel", 31, CTOP, z1 + 2, facing="north", bg=P["blue"], ink=P["white"], board=False)
    for z in (z0 + 1, z1 - 1):
        for x in range(x0 + 1, x1):
            if b.is_air(x, CTOP - 1, z):
                d.put_toward(b, x, CTOP - 1, z, ST + "iBeamSmall", "top")
    for z in (13, 14):
        f.face(b, 29, G, z, "cntGasPumpEmpty", "west")
        f.face(b, 30, G, z, "cntGasPumpEmpty", "east")
    for x in (29, 30):
        for z in (z0, z1):
            b.put(x, G, z, "decoMetalBollard", 0)
    for x, z in ((26, 12), (33, 15), (26, 15), (33, 12)):
        b.put(x, CTOP - 1, z, "lanternOld_04", 0)
        b.light_on(x, CTOP - 1, z)
    SITE.keep |= {(x, G, z) for x in range(GATE[0], GATE[1] + 1) for z in range(0, 39)}


def parking():
    import exterior
    exterior.sidewalk(b, (21, G, 38), "north", width=18, depth=2)
    for x, z, n in ((24, 38, "plateSidewalkCrooked"), (35, 39, "plateSidewalkBroke01"), (27, 38, "plateSidewalkBroke01")):
        if b.is_air(x, G, z):
            d.put_toward(b, x, G, z, "concreteShapes:" + n, "bottom")
    exterior.parking_row(b, (22, G, 33), "north", 4, weathering=0.3)
    exterior.parking_row(b, (19, G, 17), "west", 4, weathering=0.3)
    # the truck park: long bays painted on the asphalt, a rig in one
    for x in (40, 46):
        for z in range(26, 43):
            if b.is_air(x, G, z):
                b.put(x, G, z, "concreteShapes:roadPaintDashCNTR", 1, paint(north=151))
    out = b.stamp("part_semi_truck", 47, G, 26, turns=0, replace=True)
    for x in range(47, 52):
        for z in range(26, 44):
            for y in range(G, G + 6):
                n = b.name(x, y, z)
                if n.startswith(("sleeper", "garbage")) or (n.startswith("pallet") and b.is_air(x, y - 1, z)):
                    b.put(x, y, z, "air")
                elif n == "cntStoreCratesRandomLootHelper":
                    b.put(x, y, z, "air")
                    b.put(x, y, z, "palletBrownBoxesTop", 0)
    # cars nosed in to the diner and the motel, a box truck in the second bay
    b.put(26, G, 35, "cntCar03SedanDamage0v02", fronts.rot_facing("cntCar03SedanDamage0v02", "north"))
    b.put(16, G, 25, "cntPickupTruck01Red", fronts.rot_facing("cntPickupTruck01Red", "west"))
    b.put(43, G, 30, "cntBoxTruckWhite", fronts.rot_facing("cntBoxTruckWhite", "north"))


def yard():
    # the garage apron: the cement mixer, oil drums
    SITE.face(38, G, 24, "cementMixer", "west")
    SITE.must_reach["cement mixer"] = (37, G, 24)
    # the north-west corner: dew collectors, water barrels, the mess grill and a picnic table
    b.put(16, G, 49, "cntDewCollector", 0)
    b.put(17, G, 46, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (14, G, 49)
    SITE.lay(13, G, 51, "cntBarrelWhiteSingle00")
    SITE.lay(12, G, 51, "cntBarrelWhiteSingle00")
    SITE.face(11, G, 49, "cntCharcoalGrillClosed", "south")
    # the north-east: the generator, the diesel tank, fuel drums, a dumpster behind the diner
    for part, at in (("part_generator_01", (40, 45)), ("part_industrial_tank_vertical", (47, 47))):
        out = b.stamp(part, at[0], G, at[1], replace=True)
        assert out["placed"], (part, out)
    for x, z in ((46, 45), (46, 46), (45, 50)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    for x, z in ((23, 23), (36, 31), (20, 37), (39, 23)):
        out = b.stamp("part_streetlight", x, G, z, replace=True)
        assert out["placed"], ("streetlight", out)
    b.put(40, G, 51, "cntDumpsterRandomLootHelper", fronts.rot_back_to("cntDumpsterRandomLootHelper", "north"))
    # junk on the lot, kept off the drive
    SITE.lot_junk(34)
    for x, z in ((36, 28), (8, 48), (42, 50)):
        SITE.lay(x, G, z, "decoCarTirePile")


# ---- sentry round ---------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, z: ("T", (x, TOP, z))           # noqa: E731
    Wk = lambda x, z, y=DECK: ("W", (x, y, z))    # noqa: E731
    SITE.loop = False
    SITE.route = [
        T(53, 4),                                  # SE lookout
        Wk(54, 6, TOP), Wk(54, 11), Wk(54, 48),    # down its north flight, along the east run
        Wk(54, 53, TOP),                           # up to the NE lookout
        T(53, 55),
        Wk(50, 55, TOP), Wk(45, 55), Wk(14, 55),   # down its west flight, along the north run
        Wk(9, 55, TOP),                            # up to the NW lookout
        T(6, 55),
        Wk(5, 53, TOP), Wk(5, 48), Wk(5, 11),      # down its south flight, along the west run
        Wk(5, 6, TOP),                             # up to the SW lookout
        T(6, 4),
    ]


def check_walk():
    """Each hop of the round is walkable on the walk itself (never down in the yard)."""
    pts = [c for _, c in SITE.route]
    for a, c in zip(pts, pts[1:]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < DECK)
        assert c in seen, ("hop off the walk", a, c)


def steel_stair_rails():
    """stair_flight's railed steps are concrete: the same steps in steel, with their turn."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        n = b.name(x, y, z)
        if n.startswith("concreteShapes:stairsFilledRailing") and (x, y, z) not in b.reserved:
            rot = b.rot(x, y, z)
            b.put(x, y, z, "air")
            b.put(x, y, z, ST + n.split(":")[1], rot, paint(TREAD) if "stairs" in n else 0)
        elif n.startswith("corrugatedMetalShapes:catwalkV2RailOnly"):
            rot = b.rot(x, y, z)
            b.put(x, y, z, "air")
            b.put(x, y, z, ST + n.split(":")[1], rot, paint(TREAD) if "stairs" in n else 0)


def no_sleepers():
    """Stamped parts bring sleeper blocks and quest fetch spots with them: a fort has neither."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest")):
            b.put(x, y, z, "air")


def main():
    ground()
    towers()
    for run in (WEST, EAST, NORTH):
        run.build()
    corner_gaps()
    south_side()
    flights()
    diner()
    motel()
    garage()
    canopy()
    arcade()
    yard_flight(9, 46, "west", "right")
    yard_flight(50, 24, "east", "left")
    lay_rails()
    diner_inside()
    motel_inside()
    garage_inside()
    parking()
    yard()
    steel_stair_rails()
    no_sleepers()
    SITE.after_mouldings.append(no_sleepers)      # the roof clutter stamped after the mouldings brings more
    round_()
    check_walk()
    SITE.entry = (29, G, 1)
    SITE.road_exit(27, 0, w=6)
    SITE.finish(RAW)
    for x in FAILED:
        print("FAILED", *x)


if __name__ == "__main__":
    main()
