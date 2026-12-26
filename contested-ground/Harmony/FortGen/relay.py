"""cg_base_relay: the tier 4 fort. A hilltop radio relay station that survivors took over: a ring of precast concrete
T-wall panels round the compound (salvaged panels of several colours, a few broken or patched, chain-link topping
along the back), a concrete wall-top walk behind them, a square concrete guard tower in the middle of each side with
the walk running through it, a gatehouse over the open gate with a barrier chicane outside it, and the station's
red and white lattice mast in its own fenced compound. Inside: the two-storey brick station (the dispatch office with
the quartermaster's counter, the equipment room of racks and radios, a mess and a store; bunks and a washroom
upstairs), the generator shed with the workshop, the dish array, the fuel tanks and the generator bank.

Plan (x east, z north, the road on the south; ground floor y 3, YOffset -3):
- The T-wall ring stands on x 5 / 58 and z 12 / 63: each panel cell a full base, a half-thick stem (outer half), a
  full course at y 6 that carries the walk, and a half-thick parapet at y 7; the inner foot is a ramp. Panels are two
  cells wide, each its own colour.
- The walk (WALK, feet y 7) is a precast deck of top half slabs at y 6 on the two lanes inside the wall, on square
  concrete piers under the inner lane, with a yellow pipe rail on the yard edge. It runs all the way round: a loop.
- Towers (8 along the wall, 6 deep, two cells proud of the wall line): the ground storey a store, the walk storey
  with the walk passing through it, four solid steps up the outer lane to the lookout (LOOK, feet y 11), which has
  corner piers carrying a flat roof and a parapet between them. The south tower is the gatehouse: its ground storey
  is the gate passage (x 29-34, no door).
- Sentries walk S -> E -> N -> W -> S.
- Station (x 11-30, z 45-57, brick): ground floor mess, store, the hall with the stairs, dispatch (the counter; the
  quartermaster behind it at 24, 3, 49) and the equipment room; upstairs two bunk rooms, the washroom and a locker
  room. A cable bridge runs from the mast into the equipment room.
- Mast (x 43-45, z 53-55): a 3 x 3 steel lattice to y 32, a cap, a pole and a red beacon; a railed work platform, wall
  dishes and panel antennas; a ladder up its north face. It stands in a chain-link compound with a gate.
- Generator shed (x 38-53, z 18-29, corrugated, low gable): the workshop (workbench, forge, chemistry station, cement
  mixer) open to the drive through a wide bay, and the generator room behind it.
- Yard: the dish array (south-west), the twin fuel tanks and the generator (east), the service truck, a dew collector,
  utility poles, junk. Two yard flights up to the walk.

No sleepers, no loot room, no traps, no locked doors.
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from fort import GROUND, P, RAW, FortSite, d, f, paint   # noqa: E402
from otm import BRICK, C, M, W, sign                       # noqa: E402,F401
import fronts                                              # noqa: E402
import shapes                                              # noqa: E402

SX, SY, SZ = 64, 46, 68
SITE = FortSite("cg_base_relay", 4, (SX, SY, SZ), theme="cgfort")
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
DECK_Y = G + 3             # the walk's slabs (top half blocks)
WALK = G + 4               # walk feet
LSLAB = WALK + 3           # lookout floor
LOOK = LSLAB + 1           # lookout feet
TROOF = LOOK + 2           # tower roof
ST = "steelShapes:"
HALF = "concreteShapes:cubeHalf"
STAIR = "concreteShapes:stairsFilledVerticalUV"
STEELC = ST + "cube"
RUST = P["rust"]
STUCCO = 68                # Plaster: the towers
DARK = 162                 # their plinth and bands
BRICKP = 65                # BrickBrown: the station
SHED = 136                 # Green_metal_roof on corrugated sheet: the shed
RAILP = 152                # yellow safety rail
WHITE_M, RED_M = 89, 156   # the mast's bands

WX0, WX1, WZ0, WZ1 = 5, 58, 12, 63          # the T-wall lines
LANES = {"west": (6, 7), "east": (57, 56), "south": (13, 14), "north": (62, 61)}   # (outer lane, inner lane)

# towers: x0, z0, x1, z1, the side they stand on
TOWERS = {"s": (28, 10, 35, 15, "south"), "e": (55, 34, 60, 41, "east"),
          "n": (28, 60, 35, 65, "north"), "w": (3, 34, 8, 41, "west")}
GATE = (29, 34)            # the passage under the gatehouse (x)


def in_tower(x, z, pad=0):
    return any(x0 - pad <= x <= x1 + pad and z0 - pad <= z <= z1 + pad for x0, z0, x1, z1, _ in TOWERS.values())


def hang(x, y, z, name, side):
    try:
        f.hang(b, x, y, z, name, side)
        return True
    except (ValueError, AssertionError) as e:
        FAILED.append(("hang", (x, y, z, name), str(e)[:120]))
        return False


def put_air(x, y, z):
    if b.name(x, y, z) not in ("air", "child"):
        b.put(x, y, z, "air")


def walk_cell(x, z):
    if in_tower(x, z):
        return False
    xs, zs = LANES["west"] + LANES["east"], LANES["south"] + LANES["north"]
    inside = WX0 < x < WX1 and WZ0 < z < WZ1
    return inside and (x in xs or z in zs)


# ---- ground ---------------------------------------------------------------------------------------------------------
def ground():
    b.fill(WX0 + 1, G - 1, WZ0 + 1, WX1 - 1, G - 1, WZ1 - 1, "terrGravel")
    b.fill(GATE[0], G - 1, 0, GATE[1], G - 1, 44, "terrAsphalt")       # the drive, from the road through the gate
    b.fill(12, G - 1, 38, 37, G - 1, 44, "terrAsphalt")                # the station forecourt
    b.fill(35, G - 1, 20, 37, G - 1, 27, "terrConcrete")               # the shed's apron
    b.fill(41, G - 1, 51, 47, G - 1, 57, "terrConcrete")               # the mast's pad
    for x0 in (9, 14, 19):                                             # the dish pads
        b.fill(x0, G - 1, 25, x0 + 4, G - 1, 29, "terrConcrete")


# ---- the T-wall ring ------------------------------------------------------------------------------------------------
PANEL_PAINTS = [97, 2, 72, 139, 160, 63]
PANEL_WEIGHTS = [40, 22, 18, 10, 5, 5]
RAILS = {}                 # walk cell -> its edges that get a rail
NO_RAIL = set()
TOPPED = set()             # wall cells with chain-link on top


def ring():
    """(x, z, outward side, index along the side) for every T-wall cell outside the towers; corners take 'corner'."""
    out = []
    for x in range(WX0, WX1 + 1):
        out.append((x, WZ0, "south", x))
        out.append((x, WZ1, "north", x))
    for z in range(WZ0 + 1, WZ1):
        out.append((WX0, z, "west", z))
        out.append((WX1, z, "east", z))
    corners = {(WX0, WZ0), (WX1, WZ0), (WX0, WZ1), (WX1, WZ1)}
    return [(x, z, "corner" if (x, z) in corners else s, i) for x, z, s, i in out if not in_tower(x, z)]


def twalls():
    cells = ring()
    colours = {}
    for x, z, side, i in cells:
        key = (side, i // 2)
        if key not in colours:
            colours[key] = rng.choices(PANEL_PAINTS, PANEL_WEIGHTS)[0]
        tex = paint(colours[key])
        if side == "corner":
            for y in range(G, WALK + 1):
                b.put(x, y, z, C, 0, tex)
            continue
        b.put(x, G, z, C, 0, tex)
        for y in (G + 1, G + 2, WALK):
            d.put_toward(b, x, y, z, HALF, side, tex=tex)
        b.put(x, DECK_Y, z, C, 0, tex)
        ix, iz = x - f.STEP[side][0], z - f.STEP[side][1]       # the inner foot
        if b.is_air(ix, G, iz):
            d.put_facing(b, ix, G, iz, "concreteShapes:ramp", f.OPPOSITE[side], tex=tex)


def wall_damage():
    """A few broken parapets, a breach patched with sheet, one with chain-link and wire, the topping at the back."""
    cells = {(x, z): (s, i) for x, z, s, i in ring() if s != "corner"}
    broke = [(9, WZ0), (22, WZ0), (44, WZ0), (WX0, 27), (WX0, 19), (WX1, 20), (WX1, 44)]
    for x, z in broke:
        side = cells[(x, z)][0]
        put_air(x, WALK, z)
        f.put_wreck(b, x, WALK, z, "concreteHalfDestroyed08", tex=paint(2), toward=side)
    # a panel gone on the west side, the gap closed with rusty sheet on the outer face
    for z in (47, 48):
        for y in (G + 1, G + 2, WALK):
            put_air(WX0, y, z)
            d.put_toward(b, WX0, y, z, M + ("plateDestroyed" if y == WALK and z == 48 else "plate"), "west",
                         tex=paint(RUST))
    # one on the east side closed with chain-link, coils of wire at its foot outside
    for z in (26, 27):
        for k, y in enumerate((G + 1, G + 2, WALK)):
            put_air(WX1, y, z)
            piece = ["chainlinkFenceBottomRail", "chainlinkFenceMiddleRail", "chainlinkFenceTopRail"][k]
            b.put(WX1, y, z, piece, 3)                             # on the east edge of its cell
        b.put(WX1 + 1, G, z, "barbedWireSpindle1m", 1)
    # chain-link topping along the back wall and the north ends of the side walls
    # (runs end against a tower's wall or turn the corner with a corner piece: a corner piece at r joins the edges
    # of r - 1 and r, edges 0 south, 1 west, 2 north, 3 east)
    tops = [(WX0, z, 1) for z in range(50, WZ1)] + [(x, WZ1, 2) for x in range(WX0 + 1, 28)] + \
           [(x, WZ1, 2) for x in range(36, WX1)] + [(WX1, z, 3) for z in range(50, WZ1)]
    for x, z, rot in tops:
        if (x, z) in cells and b.name(x, WALK, z) == HALF and b.is_air(x, WALK + 1, z):
            b.put(x, WALK + 1, z, "chainlinkFenceTopRail", rot)
            TOPPED.add((x, z))
    for (x, z), rot in (((WX0, WZ1), 2), ((WX1, WZ1), 3)):
        b.put(x, WALK + 1, z, "chainlinkFenceTopRailCorner", rot)


def wire_outside():
    """Razor-wire coils along the foot of the wall outside, with gaps."""
    for x, z, side, i in ring():
        if side == "corner" or i % 4 == 3:
            continue
        ox, oz = x + f.STEP[side][0], z + f.STEP[side][1]
        if b.inb(ox, G, oz) and b.is_air(ox, G, oz) and not in_tower(ox, oz, 1) and not (GATE[0] - 3 <= ox <= GATE[1] + 3):
            b.put(ox, G, oz, "barbedWireSpindle1m", 0 if side in ("north", "south") else 1)


def deck():
    """The walk: top half slabs on the two lanes, piers under the inner lane every fourth cell."""
    for x in range(WX0 + 1, WX1):
        for z in range(WZ0 + 1, WZ1):
            if not walk_cell(x, z):
                continue
            d.put_toward(b, x, DECK_Y, z, HALF, "top", tex=paint(2))
    inner = [(LANES["west"][1], z) for z in range(WZ0 + 3, WZ1 - 2)] + [(LANES["east"][1], z) for z in range(WZ0 + 3, WZ1 - 2)] + \
            [(x, LANES["south"][1]) for x in range(WX0 + 3, WX1 - 2)] + [(x, LANES["north"][1]) for x in range(WX0 + 3, WX1 - 2)]
    for x, z in inner:
        if walk_cell(x, z) and (x + z) % 4 == 0 and not in_tower(x, z, 1):
            for y in range(G, DECK_Y):
                if b.is_air(x, y, z):
                    b.put(x, y, z, "concreteShapes:pillar100", 0, paint(2))


def deck_rails():
    for x in range(WX0 + 1, WX1):
        for z in range(WZ0 + 1, WZ1):
            if not walk_cell(x, z):
                continue
            for side, (dx, dz) in f.STEP.items():
                nx, nz = x + dx, z + dz
                if walk_cell(nx, nz) or in_tower(nx, nz) or not (WX0 < nx < WX1 and WZ0 < nz < WZ1):
                    continue
                if b.is_air(nx, DECK_Y, nz) and b.is_air(nx, WALK, nz):
                    RAILS.setdefault((x, WALK, z), set()).add(side)
    for (x, y, z), edges in RAILS.items():
        if (x, y, z) in NO_RAIL or not b.is_air(x, y, z):
            continue
        # a railed grating laid on the slab: the cell stays walkable (a railing block would take the lane)
        name = ST + ("catwalkV2RailSingle" if len(edges) == 1 else "catwalkV2RailCorner")
        try:
            rot = shapes.rot_edges(name, edges)
        except shapes.UnknownShape:
            name, rot = ST + "catwalkV2RailSingle", shapes.rot_edges(ST + "catwalkV2RailSingle", {sorted(edges)[0]})
        b.put(x, y, z, name, rot)


def yard_flight(x, z, climb, rail):
    """Four solid steps from the yard up onto the walk, two wide; the deck's rail opens where they arrive."""
    dx, dz = f.STEP[climb]
    rx, rz = dz, -dx
    f.stair_flight(b, x, G, z, climb, 4, width=2, name=STAIR, fill=C, tex=paint(2), rail=rail)
    for w in range(2):
        NO_RAIL.add((x + dx * 4 + rx * w, WALK, z + dz * 4 + rz * w))
        NO_RAIL.add((x + dx * 3 + rx * w, WALK, z + dz * 3 + rz * w))
        SITE.keep.add((x - dx + rx * w, G, z - dz + rz * w))


# ---- towers ---------------------------------------------------------------------------------------------------------
def tower_frame(name):
    """Box, lanes and the stair of one tower: (x0, z0, x1, z1, side, along-axis, stair lane, walk lanes)."""
    x0, z0, x1, z1, side = TOWERS[name]
    along = "z" if side in ("west", "east") else "x"
    return x0, z0, x1, z1, side, along


def tower_cell(name, a, c):
    """Cell a along the tower's wall direction, c across it (prefab x, z)."""
    _, _, _, _, side, along = tower_frame(name)
    return (c, a) if along == "z" else (a, c)


def towers():
    for name, (x0, z0, x1, z1, side) in TOWERS.items():
        gate = name == "s"
        SITE.shell(x0, z0, x1, z1, G - 1, LSLAB, {"all": STUCCO, "top": P["tarpaper"]}, mat=C)
        along = "z" if side in ("west", "east") else "x"
        a0, a1 = (z0, z1) if along == "z" else (x0, x1)
        c0, c1 = (x0, x1) if along == "z" else (z0, z1)
        outer_c = c0 if side in ("west", "south") else c1      # the outer wall
        inc = 1 if outer_c == c0 else -1                        # inward across
        stair_c = outer_c + inc
        lanes = (outer_c + 3 * inc, outer_c + 4 * inc)          # the walk lanes through it
        lo_x, hi_x = (x0 + 1, x1 - 1)
        lo_z, hi_z = (z0 + 1, z1 - 1)
        # the walk storey, the walk passing through its end walls
        SITE.room(f"guard_{name}", "guardroom", lo_x, lo_z, hi_x, hi_z, y=WALK, h=3, floor=P["concrete"],
                  wall=P["concrete_wall"], ceil=P["concrete_wall"], lights=3, dress=0.5)
        for a in (a0, a1):
            for c in lanes:
                x, z = (c, a) if along == "z" else (a, c)
                SITE.opening(x, z, x, z, WALK, h=2)
        if gate:
            b.clear(GATE[0], G, z0, GATE[1], G + 2, z1)                # the gate passage
        else:
            SITE.room(f"store_{name}", "magazine", lo_x, lo_z, hi_x, hi_z, y=G, h=3, floor=P["concrete"],
                      wall=P["concrete_wall"], ceil=P["concrete_wall"], lights=0, dress=0.5)
            inner_c = c1 if outer_c == c0 else c0
            a_door = a0 + 3
            x, z = (inner_c, a_door) if along == "z" else (a_door, inner_c)
            SITE.door(x, G, z, "commercialDoorV1Grey")
        # windows in the walk storey's outer wall and its yard wall
        room = f"guard_{name}"
        SITE.windows(room, side, [1, 4], rows=(1,), kind="steel", rng_broken=0.3)
        SITE.windows(room, f.OPPOSITE[side], [2], rows=(1,), kind="steel", rng_broken=0.3)
        # the lookout: corner piers carrying the roof, a parapet between them
        for x in range(x0, x1 + 1):
            for z in range(z0, z1 + 1):
                if not (x in (x0, x1) or z in (z0, z1)):
                    continue
                ex = min(x - x0, x1 - x)
                ez = min(z - z0, z1 - z)
                pier = (ex == 0 and ez <= 1) or (ez == 0 and ex <= 1)
                if pier:
                    for y in (LOOK, LOOK + 1):
                        b.put(x, y, z, C, 0, paint(STUCCO))
                else:
                    out = "west" if x == x0 else "east" if x == x1 else "south" if z == z0 else "north"
                    slit = gate and out == "south"              # the gatehouse's parapet over the road is loopholed
                    d.put_toward(b, x, LOOK, z, "concreteShapes:arrowSlitHalf" if slit else HALF, out,
                                 tex=paint(STUCCO))
        # the roof on the piers' heads, a cell of thin eave all round
        for x in range(x0 - 1, x1 + 2):
            for z in range(z0 - 1, z1 + 2):
                if not b.inb(x, TROOF, z):
                    continue
                if x0 <= x <= x1 and z0 <= z <= z1:
                    b.put(x, TROOF, z, C, 0, paint(STUCCO, top=P["tarpaper"]))
                else:
                    d.put_toward(b, x, TROOF, z, HALF, "top", tex=paint(DARK, top=P["tarpaper"]))
        b.mark_inside(x0, LOOK, z0, x1, LOOK + 1, z1)
        # loopholes in the end walls of the walk storey, either side of where the walk comes through
        for a in (a0, a1):
            end = ("south" if a == a0 else "north") if along == "z" else ("west" if a == a0 else "east")
            for c in (stair_c, stair_c + inc):
                x, z = (c, a) if along == "z" else (a, c)
                b.put(x, WALK + 1, z, "concreteShapes:arrowSlit", shapes.rot_facing("concreteShapes:arrowSlit", end),
                      paint(STUCCO))
        # the stair from the walk storey up to the lookout, along the outer lane
        sa = a0 + 2
        sx, sz = (stair_c, sa) if along == "z" else (sa, stair_c)
        climb = "north" if along == "z" else "east"
        f.stair_flight(b, sx, WALK, sz, climb, 4, width=1, name=STAIR, fill=C, tex=paint(P["grey"]))
        SITE.keep |= {(sx - f.STEP[climb][0], WALK, sz - f.STEP[climb][1])}
        cx, cz = (x0 + x1) // 2, (z0 + z1) // 2
        b.put(cx, LOOK + 1, cz, "lanternOld_04", 0)
        b.light_on(cx, LOOK + 1, cz)
    SITE.after_mouldings.append(tower_detail)


def tower_detail():
    for name, (x0, z0, x1, z1, side) in TOWERS.items():
        d.course(b, x0, x1, z0, z1, G, strip=DARK)
        d.course(b, x0, x1, z0, z1, LSLAB, strip=DARK)
        d.trim_windows(b, x0, x1, z0, z1, WALK, LSLAB - 1, material="concreteShapes", tex=paint(DARK))
    # a whip antenna and a dish on two of the tower roofs
    for name in ("e", "w"):
        x0, z0, x1, z1, side = TOWERS[name]
        cx, cz = (x0 + x1) // 2, (z0 + z1) // 2
        for y in range(TROOF + 1, TROOF + 5):
            b.put(cx, y, cz, "corrugatedMetalShapes:pillar0.05Centered", 0, paint(144))


# ---- the mast -------------------------------------------------------------------------------------------------------
MX, MZ = 44, 54            # the lattice's middle column
MTOP = 38                  # its top layer
CORNER_ROT = {(-1, -1): 14, (-1, 1): 12, (1, -1): 22, (1, 1): 20}                 # iBeam, from the vanilla cell tower
FOOT = {(-1, -1): ("iBeamFoundation", 19), (-1, 1): ("iBeamFoundation2", 11),
        (1, -1): ("iBeamFoundation2", 19), (1, 1): ("iBeamFoundation", 11)}
HEAD = {(-1, -1): ("iBeamFoundation2", 17), (-1, 1): ("iBeamFoundation", 9),
        (1, -1): ("iBeamFoundation", 17), (1, 1): ("iBeamFoundation2", 9)}
PLATFORM = 29


def band(y):
    return paint(WHITE_M if ((y - G) // 3) % 2 == 0 else RED_M)


# The vanilla cell tower's flared base (utility_celltower_01, read from its prefab): five wide, I-beam legs in the
# corners, braces and cross braces on the faces in a three-layer repeat, a pair of square poles inside. (dx, dz,
# block, rotation) from the middle column.
BASE_FOOT = [(-2, -2, M + "iBeamFoundation", 19), (-2, -1, M + "poleSupport", 3), (-2, 1, M + "poleSupport2", 1),
             (-2, 2, M + "iBeamFoundation2", 11), (-1, -2, M + "poleSupport2", 0), (-1, 0, ST + "poleSquareDouble", 1),
             (-1, 2, M + "poleSupport", 0), (1, -2, M + "poleSupport", 2), (1, 0, ST + "poleSquareDouble", 3),
             (1, 2, M + "poleSupport2", 2), (2, -2, M + "iBeamFoundation2", 19), (2, -1, M + "poleSupport2", 3),
             (2, 1, M + "poleSupport", 1), (2, 2, M + "iBeamFoundation", 11)]
BASE_LEGS = [(-2, -2, "iBeam", 14), (-2, 2, "iBeam", 12), (2, -2, "iBeam", 22), (2, 2, "iBeam", 20)]
BASE_CROSS = [(-2, 0, M + "poleCross3x1", 3), (0, -2, M + "poleCross3x1", 2), (0, 2, M + "poleCross3x1", 0),
              (2, 0, M + "poleCross3x1", 1)]
BASE_B = [(-2, -1, M + "poleSupport2", 1), (-2, 1, M + "poleSupport", 3), (-1, -2, M + "poleSupport", 2),
          (-1, 2, M + "poleSupport2", 2), (1, -2, M + "poleSupport2", 0), (1, 2, M + "poleSupport", 0),
          (2, -1, M + "poleSupport", 1), (2, 1, M + "poleSupport2", 3)]
BASE_A = [c for c in BASE_FOOT if "poleSupport" in c[2]]
BASE_HEAD = [(-2, -2, M + "iBeamFoundation2", 17), (-2, -1, M + "poleSupport2", 1), (-2, 1, M + "poleSupport", 3),
             (-2, 2, M + "iBeamFoundation", 9), (-1, -2, M + "poleSupport", 2), (-1, -1, M + "poleTwoWayCorner", 7),
             (-1, 0, ST + "poleSquareDoubleTop", 1), (-1, 1, M + "poleTwoWayCorner", 6), (-1, 2, M + "poleSupport2", 2),
             (0, -1, M + "pole", 20), (0, 1, M + "pole", 14), (1, -2, M + "poleSupport2", 0),
             (1, -1, M + "poleTwoWayCorner", 4), (1, 0, ST + "poleSquareDoubleTop", 3), (1, 1, M + "poleTwoWayCorner", 5),
             (1, 2, M + "poleSupport", 0), (2, -2, M + "iBeamFoundation", 17), (2, -1, M + "poleSupport", 1),
             (2, 1, M + "poleSupport2", 3), (2, 2, M + "iBeamFoundation2", 9)]
BASE_TOP = G + 8           # the base's head layer; the deck over it, then the narrow lattice


def mast_ring(y, skip=(), tex=0):
    """Railed catwalk plates round the narrow lattice at y (the five-wide ring)."""
    for x in range(MX - 2, MX + 3):
        for z in range(MZ - 2, MZ + 3):
            if (abs(x - MX) <= 1 and abs(z - MZ) <= 1) or (x, z) in skip:
                continue
            edges = [s for s, on in (("south", z == MZ - 2), ("north", z == MZ + 2), ("west", x == MX - 2),
                                      ("east", x == MX + 2)) if on]
            piece = f.walk_piece(edges)
            b.put(x, y, z, piece[0], piece[1], tex)


def mast():
    """The station's mast: the flared five-wide base of vanilla's cell tower, a steel deck on its head, then a square
    three-wide lattice as vanilla builds it (I-beam legs, trussing on each face turned every other layer, a
    foundation piece at each leg's foot and head), red and white in bands."""
    for dx in range(-2, 3):
        for dz in range(-2, 3):
            b.put(MX + dx, G - 1, MZ + dz, C, 0, paint(2))       # the footing
    for y in range(G, BASE_TOP + 1):
        k = (y - G) % 3
        if y == G:
            layer = BASE_FOOT
        elif y == BASE_TOP:
            layer = BASE_HEAD
        else:
            inner = ST + ("poleSquareDoubleTop" if k == 0 else "poleSquareDouble")
            layer = BASE_LEGS + [(-1, 0, inner, 1), (1, 0, inner, 3)] + {1: BASE_CROSS, 2: BASE_B, 0: BASE_A}[k]
        for dx, dz, n, r in layer:
            b.put(MX + dx, y, MZ + dz, n, r, band(y))
    deck_y = BASE_TOP + 1
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            b.put(MX + dx, deck_y, MZ + dz, STEELC, 0, paint(144))
    mast_ring(deck_y, skip={(MX, MZ + 2)}, tex=paint(WHITE_M))
    for y in range(deck_y + 1, MTOP + 1):
        tex = band(y)
        for (dx, dz), rot in CORNER_ROT.items():
            if y == deck_y + 1:
                n, r = FOOT[(dx, dz)]
                b.put(MX + dx, y, MZ + dz, M + n, r, tex)
            elif y == MTOP:
                n, r = HEAD[(dx, dz)]
                b.put(MX + dx, y, MZ + dz, M + n, r, tex)
            else:
                b.put(MX + dx, y, MZ + dz, "iBeam", rot, tex)
        odd = (y % 2 == 1)
        for dx, dz, r in ((-1, 0, 0 if odd else 2), (1, 0, 0 if odd else 2), (0, -1, 1 if odd else 3), (0, 1, 1 if odd else 3)):
            b.put(MX + dx, y, MZ + dz, "metalTrussingCentered", r, tex)
    # the head: a block in the middle carrying the pole and the beacon, a railed ring round the top
    b.put(MX, MTOP, MZ, STEELC, 0, paint(RED_M))
    mast_ring(MTOP, tex=paint(WHITE_M))                 # level with the head, so it hangs off the legs
    for y in range(MTOP + 1, MTOP + 6):
        b.put(MX, y, MZ, "corrugatedMetalShapes:pillar0.05Centered", 0, paint(WHITE_M))
    b.put(MX, MTOP + 6, MZ, "lightIndustrialRed", 0)
    b.light_on(MX, MTOP + 6, MZ)
    # the work platform; ladders up the base's north face and then the lattice's, through a hatch in each ring
    mast_ring(PLATFORM, skip={(MX, MZ + 2)}, tex=paint(WHITE_M))
    for y in range(G, deck_y + 1):
        b.put(MX, y, MZ + 3, "ladderMetal", f.BACK_TO["south"])
    for y in range(deck_y, PLATFORM + 2):
        b.put(MX, y, MZ + 2, "ladderMetal", f.BACK_TO["south"])
    # wall dishes on the faces, panel antennas round the head
    for y, sides in ((deck_y + 6, ("south", "west")), (PLATFORM + 2, ("east", "south")), (MTOP - 5, ("west", "east"))):
        for side in sides:
            dx, dz = f.STEP[side]
            x, z = MX + 2 * dx, MZ + 2 * dz
            if b.is_air(x, y, z):
                b.put(x, y, z, "satelliteUnitSmallWall", fronts.rot_back_to("satelliteUnitSmallWall", f.OPPOSITE[side]))
    for side in ("south", "east", "west", "north"):
        dx, dz = f.STEP[side]
        for y in (MTOP - 3, MTOP - 2, MTOP - 1):
            x, z = MX + 2 * dx, MZ + 2 * dz
            d.put_toward(b, x, y, z, M + "windowPanel", f.OPPOSITE[side], tex=paint(WHITE_M))
    SITE.keep |= {(MX, G, MZ + 4)}


def mast_compound():
    import exterior
    exterior.fence(b, [(40, 50), (48, 50), (48, 58), (40, 58), (40, 50)], G, gates=[(44, 50)])
    SITE.keep |= {(44, G, 49), (44, G, 51), (44, G, 52)}
    # cabinets at the mast's foot
    SITE.lay(41, G, 55, "electricalBox02", 0)
    SITE.lay(47, G, 52, "utilityTransformer", 0)


def cable_bridge():
    """The cable tray from the mast into the equipment room, on steel posts over the yard."""
    z = 54
    for x in range(31, MX - 2):
        d.put_toward(b, x, DECK_Y, z, ST + "plate", "bottom", tex=paint(144))
    for x in (34, 38, 41):
        for y in range(G, DECK_Y):
            b.put(x, y, z, ST + "pillar50", 0, paint(144))


# ---- the station ----------------------------------------------------------------------------------------------------
STATION = (11, 45, 30, 57)
UP = G + 5                 # upstairs feet (the slab at y 7)
SROOF = UP + 4             # roof slab


def station():
    x0, z0, x1, z1 = STATION
    SITE.shell(x0, z0, x1, z1, G - 1, SROOF, {"all": BRICKP, "top": P["tarpaper"]}, mat=BRICK)
    room = dict(h=4)
    SITE.room("mess", "kitchen", 12, 46, 16, 51, floor=P["tile4"], wall=P["wallpaper3"], ceil=P["drywall_ceiling"],
              lights=4, dress=0.8, crown=P["crown_oak"], **room)
    SITE.room("store", "storage", 12, 53, 16, 56, floor=P["concrete"], wall=P["concrete_wall"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.6, **room)
    SITE.room("hall", "hall", 18, 46, 19, 56, floor=P["tile2"], wall=P["drywall_creme"], ceil=P["drop_ceiling"],
              lights=4, dress=0.4, **room)
    SITE.room("dispatch", "office", 21, 46, 29, 51, floor=P["carpet3"], wall=P["wallpaper2"], ceil=P["drop_ceiling"],
              lights=4, dress=0.8, crown=P["white"], **room)
    SITE.room("equipment", "server", 21, 53, 29, 56, floor=P["tile_industrial"], wall=P["steel_wall"],
              ceil=P["drop_ceiling"], lights=3, dress=0.4, **room)
    SITE.room("bunks_w", "bunk", 12, 46, 16, 56, y=UP, floor=P["woodfloor"], wall=P["plywood"], ceil=P["wood_ceiling"],
              lights=4, dress=1, **room)
    SITE.room("landing", "passage", 18, 46, 19, 56, y=UP, floor=P["tile2"], wall=P["drywall_creme"],
              ceil=P["drywall_ceiling"], lights=4, dress=0.4, **room)
    SITE.room("bunks_e", "bunk", 21, 46, 29, 50, y=UP, floor=P["carpet4"], wall=P["wallpaper1"],
              ceil=P["drywall_ceiling"], lights=4, dress=1, crown=P["crown_oak"], **room)
    SITE.room("washroom", "bath", 21, 52, 25, 56, y=UP, floor=P["tile1"], wall=P["tile5"], ceil=P["drywall_ceiling"],
              lights=4, dress=0, **room)
    SITE.room("lockers", "storage", 27, 52, 29, 56, y=UP, floor=P["concrete"], wall=P["concrete_wall"],
              ceil=P["drywall_ceiling"], lights=3, dress=0.5, **room)
    door = "commercialDoorV1Grey"
    for x in (18, 19):
        SITE.door(x, G, z0, "commercialDoorV2Grey")             # the front door (a double door)
    SITE.door(18, G, z1, door)                                   # the back door
    SITE.door(17, G, 51, door)
    SITE.door(17, G, 54, door)
    SITE.door(20, G, 47, door)
    SITE.door(20, G, 55, door)
    SITE.door(28, G, 52, door)
    SITE.door(17, UP, 50, door)
    SITE.door(20, UP, 47, door)
    SITE.door(20, UP, 53, door)
    SITE.door(28, UP, 51, door)
    f.stair_flight(b, 19, G, 48, "north", 5, width=1, name=STAIR, fill=C, tex=paint(P["grey"]), rail="left")
    SITE.keep |= {(19, G, 47), (19, UP, 53), (18, UP, 53)}
    win = dict(kind="steel", rng_broken=0.3)
    SITE.windows("dispatch", "south", [1, 2, 6, 7], **win)
    SITE.windows("dispatch", "east", [2], **win)
    SITE.windows("equipment", "east", [3], rows=(2,), **win)
    SITE.windows("mess", "south", [1, 3], **win)
    SITE.windows("store", "west", [2], rows=(2,), **win)
    SITE.windows("bunks_w", "west", [1, 4, 9], **win)
    SITE.windows("bunks_w", "south", [3], **win)
    SITE.windows("bunks_w", "north", [2], **win)
    SITE.windows("landing", "south", [0, 1], **win)
    SITE.windows("bunks_e", "south", [1, 4, 7], **win)
    SITE.windows("bunks_e", "east", [2], **win)
    SITE.windows("lockers", "north", [1], **win)
    SITE.windows("washroom", "north", [0], rows=(2,), **win)
    for x in (21, 22, 25, 27, 29):                      # upstairs the partition is a half-thick stud wall
        for y in (UP + 1, UP + 2):
            b.put(x, y, 51, "brickShapes:cubeHalfCentered", 0)
    for x in (25, 26):                                  # a viewing window from dispatch into the equipment room
        for y in (G + 1, G + 2):
            SITE.pane(x, y, 52, kind="wood")


def station_inside():
    # dispatch: the counter across the front, the quartermaster behind it, the radio desks on the back wall
    for x in range(21, 27):                             # the counter: oak front, black granite top
        b.put(x, G, 48, W + ("counterRound1m" if x == 26 else "counterBottomFiller"), 1 if x == 26 else 2,
              paint(P["oak"], top=P["granite_black"]))
    f.face(b, 22, G + 1, 48, "radioHam", "north")
    f.face(b, 25, G + 1, 48, "microphoneDesk", "north")
    SITE.desk = (24, G, 49)
    SITE.keep |= {(x, G, z) for x in range(21, 30) for z in (46, 47, 49)} | {(27, G, 48), (28, G, 48), (29, G, 48),
                                                                           (28, G, 51)}
    f.desk(b, rng, 22, G, 51, "south", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(22, G + 1, 51, "radioHam", "south")
    SITE.back(29, G, 50, "cntFileCabinetTallClosedBrown", "east")
    for y in (G, G + 1):                                # a bookcase of logbooks by the equipment room door
        b.put(27, y, 51, W + "bookcaseEmpty", 16, paint(P["oak"]))   # vanilla's turn for its back on a north wall
    SITE.back(29, G, 46, "cntWaterCoolerFull", "east")
    SITE.face(21, G, 46, "chairWood01", "east")
    # the equipment room: racks on the back wall, a desk with a radio and the logs
    for x in range(22, 28):
        SITE.back(x, G, 56, "decoServerRack" + rng.choice(["Grey", "White", "Grey", "Blue"]), "north")
    f.desk(b, rng, 24, G, 53, "north", chair="officeChair01Black", name="cntDeskMetalGreyRandomLootHelper")
    SITE.face(24, G + 1, 53, "radioHam", "north")
    SITE.back(29, G, 54, "electricalBox01", "east")
    SITE.keep |= {(21, G, 55), (28, G, 53), (28, G, 54), (28, G, 55)}
    # the mess: the kitchen run on the west wall, a table
    for z, n in ((46, "cntCabinetBottom"), (47, "cntStoveOldVer1Closed"), (49, "cntCabinetBottom"),
                 (50, "cntCabinetBottom"), (51, "cntFridgeStainlessSteel")):
        SITE.back(12, G, z, n, "west")
    SITE.back(12, G, 48, "cntCounterHollowCabinet", "west")
    SITE.back(12, G + 1, 48, "counterMountedSinkCommercial", "west")
    SITE.back(12, G + 1, 49, "cntMicrowaveOvenVer1Closed", "west")
    SITE.back(12, G + 2, 47, "hoodRangeGreyOffset", "west")
    for z in (48, 49):
        b.put(15, G, z, "diningTable01", 0)
    for z, toward in ((47, "north"), (50, "south")):
        SITE.face(15, G, z, rng.choice(["chairWood01", "woodChair1"]), toward)
    SITE.keep |= {(16, G, 51), (13, G, 51), (13, G, 47), (14, G, 51)}
    # the store: shelving, barrels, sacks
    for z in (53, 54, 56):
        SITE.back(12, G, z, "cntStoreShelfSingleBottomEmpty", "west")
        SITE.back(12, G + 1, z, "cntStoreShelfSingleTopEmpty", "west")
    for c, n in (((15, 56), "palletBrownBoxesTop"), ((14, 56), "cntBarrelGenericSingle00"),
                 ((16, 53), "palletBagFlourBaseFull")):
        SITE.lay(c[0], G, c[1], n)
    SITE.keep |= {(16, G, 54)}
    # upstairs: bunks with their heads on the outer walls (the parent is the foot)
    for z in (46, 48, 51, 53, 56):
        b.put(13, UP, z, rng.choice(["bunkBedMade", "bunkBedMessy"]), fronts.rot_back_to("bunkBedMade", "west"))
    for z in (47, 54):
        SITE.back(16, UP, z, "cntLockersTallClosed", "east")
    SITE.keep |= {(16, UP, 50)}
    for x in (23, 24, 26, 27, 29):
        b.put(x, UP, 47, rng.choice(["bunkBedMade", "bunkBedMessy"]), fronts.rot_back_to("bunkBedMade", "south"))
    SITE.back(23, UP, 50, "cntLockersTallClosed", "north")
    SITE.keep |= {(21, UP, 47), (22, UP, 47), (28, UP, 50)}
    # washroom: two stalls on the back wall, sinks on the south wall
    f.stall_row(b, 22, UP, 56, back="north", count=2)
    for x in (23, 24):
        SITE.back(x, UP, 52, "pedestalSink", "south", allow_pair=True)
    SITE.back(23, UP + 1, 52, "cntMedicineCabinetClosed", "south")
    SITE.keep |= {(21, UP, 53), (22, UP, 53)}
    # the locker room
    for z in (53, 54, 55, 56):
        SITE.back(29, UP, z, "cntLockersTallClosed", "east", allow_pair=True)
    SITE.back(27, UP, 56, "cntLockersTallClosed", "west")
    SITE.keep |= {(28, UP, 52)}
    SITE.after_mouldings.append(station_detail)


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
                d.window_trim(b, lo, hi, f.OPPOSITE[side], material=material, tex=tex)
                run = []


def station_detail():
    from story import chair_rail
    x0, z0, x1, z1 = STATION
    SITE.facade((x0, G - 1, z0, x1, SROOF, z1), plinth=True, cornice=True, pilasters=5, accent=STUCCO, parapet=True,
                roof_tex=P["tarpaper"])
    d.course(b, x0, x1, z0, z1, UP - 1, strip=STUCCO)
    d.trim_windows(b, x0, x1, z0, z1, G, SROOF - 1, material="concreteShapes", tex=paint(STUCCO))
    for room in ("dispatch", "mess", "bunks_e", "bunks_w"):
        trim_inside(room, material="woodShapes", tex=paint(P["white"]))
    for room in ("dispatch", "hall"):
        chair_rail(SITE, room)
    clear_over_stairs()
    # the station's name over the door
    sign(SITE, "relay", 16, SROOF + 1, z0 - 1, facing="south", bg=P["dark_grey"], ink=P["white"])
    # rooftop: an air unit, vents, a dish and a whip antenna
    for part, at in (("part_greeble_rooftop_03", (24, 49)), ("part_greeble_rooftop_01", (13, 52))):
        b.stamp(part, at[0], SROOF + 1, at[1], replace=True)
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            for y in range(SROOF + 1, SROOF + 5):
                if b.name(x, y, z).endswith(":billboard"):
                    b.put(x, y, z, "air")
    for x, z in ((20, 55), (27, 47)):
        put_air(x, SROOF + 1, z)
        b.put(x, SROOF + 1, z, "satelliteUnitLarge", 2)
    for y in range(SROOF + 1, SROOF + 7):
        b.put(28, y, 55, "corrugatedMetalShapes:pillar0.05Centered", 0, paint(144))
    # where the cable bridge goes in: conduit down the equipment room's wall
    for y in (G + 1, G + 2):
        SITE.back(29, y, 55, "conduit01" if y < G + 2 else "conduit01End", "east")


def clear_over_stairs():
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if "crown" in b.name(x, y, z) and any("stairs" in b.name(x, y - k, z) for k in (1, 2, 3)):
            b.put(x, y, z, "air")


# ---- the generator shed ---------------------------------------------------------------------------------------------
SHEDBOX = (38, 18, 53, 29)
SHROOF = G + 4


def shed():
    x0, z0, x1, z1 = SHEDBOX
    SITE.shell(x0, z0, x1, z1, G - 1, SHROOF, {"all": SHED, "top": 183}, mat=M + "cube")
    SITE.room("workshop", "workshop", 39, 19, 46, 28, h=4, floor=P["concrete"], wall=P["steel_wall"], ceil=RUST,
              lights=4, dress=0.8)
    SITE.room("generators", "plant", 48, 19, 52, 28, h=4, floor=P["concrete"], wall=P["steel_wall"], ceil=RUST,
              lights=4, dress=0.5)
    SITE.opening(x0, 22, x0, 26, G, h=3)                      # the open bay onto the drive
    SITE.door(47, G, 21, "commercialDoorV1Grey")
    SITE.door(50, G, z1, "commercialDoorV1Grey")
    SITE.windows("workshop", "north", [2, 5], rows=(1, 2), kind="steel", rng_broken=0.4)
    SITE.windows("generators", "east", [2, 7], rows=(2,), kind="steel", rng_broken=0.4)
    d.gable_roof(b, x0 - 1, x1 + 1, z0 - 1, z1 + 1, SHROOF + 1, ridge="x", pitch="low",
                 material="corrugatedMetalShapes", tex=paint(183), ends="corrugatedMetalShapes", ends_tex=paint(SHED),
                 inset=1, inside_tex=paint(P["steel_wall"]))
    SITE.keep |= {(x, G, z) for x in range(36, 42) for z in range(22, 27)} | {(46, G, 21), (48, G, 21),
                                                                            (50, G, 28), (50, G, 30)}


def shed_inside():
    for name, xs in (("workbench", (40, 41)), ("forge", (43, 44)), ("chemistryStation", (46, 45))):
        assert any(SITE.back(x, G, 19, name, "south") for x in xs), name
    SITE.must_reach["workbench"] = (40, G, 21)
    SITE.must_reach["forge"] = (43, G, 21)
    SITE.face(40, G, 28, "cementMixer", "south")
    SITE.must_reach["cement mixer"] = (40, G, 26)
    for z in (24, 25, 26):
        SITE.back(46, G, z, "cntStoreShelfSingleBottomEmpty", "east")
        SITE.back(46, G + 1, z, "cntStoreShelfSingleTopEmpty", "east")
    SITE.back(43, G, 28, "cntRollingToolBoxRandomLootHelperRed", "north")
    SITE.back(45, G, 28, "tableSaw", "north")
    SITE.lay(42, G, 24, "cntUtilityCartRandomLootHelper")
    for x, z, n in ((45, 22, "decoCarTireStack"), (39, 21, "cntBarrelOilSingle00")):
        SITE.lay(x, G, z, n)
    # the generator room: the bank along the east wall, fuel drums, the switchboard
    for z in (20, 23, 26):
        SITE.lay(51, G, z, "generatorbank", 1)
    SITE.lay(51, G, 28, "cntCollapsedGeneratorbank", 1)
    for x, z in ((48, 28), (49, 28), (48, 19)):
        SITE.lay(x, G, z, "cntBarrelGasSingle00")
    SITE.back(52, G, 22, "electricalBox02", "east")
    for x in (42, 45):
        b.put(x, SHROOF - 1, 24, "lanternOld_04", 0)
        b.light_on(x, SHROOF - 1, 24)
    SITE.after_mouldings.append(shed_detail)


def shed_detail():
    x0, z0, x1, z1 = SHEDBOX
    d.course(b, x0, x1, z0, z1, G, strip=DARK)
    d.trim_windows(b, x0, x1, z0, z1, G, SHROOF - 1, sides=("north", "east"), material="steelShapes")
    for z, side in ((21, "north"), (27, "south")):
        for y in range(G, G + 3):
            d.put_toward(b, x0 - 1, y, z, ST + "cubeQuarter", "east", side, tex=paint(RAILP))


# ---- the yard -------------------------------------------------------------------------------------------------------
def put_vehicle(x, z, name, facing):
    rot = fronts.rot_facing(name, facing)
    need = [(x, G, z)] + b.other_cells(x, G, z, name, rot)
    if all(b.inb(*c) and b.is_air(*c) for c in need):
        b.put(x, G, z, name, rot)
        return True
    FAILED.append(("vehicle", (x, z, name), ""))
    return False


def yard():
    import exterior
    exterior.sidewalk(b, (12, G, 43), "north", width=18, depth=2)
    exterior.parking_row(b, (12, G, 38), "north", 3, weathering=0.3)
    for x in range(GATE[0], GATE[1] + 1):              # a speed bump inside the gate
        b.put(x, G, 20, "concreteShapes:cube0.25m", 0, paint(152))
    for x in range(9, 24):                              # a pipe rail along the back of the dish pads
        if b.is_air(x, G, 30):
            edges = {"north", "west"} if x == 9 else {"north", "east"} if x == 23 else {"north"}
            name = ST + ("railingCorner" if len(edges) == 2 else "railingBroke01" if x == 17 else "railing")
            b.put(x, G, 30, name, shapes.rot_edges(name if len(edges) == 2 else ST + "railing", edges), paint(RAILP))
    for x in (GATE[0], GATE[1]):                       # bollards either side of the gate
        b.put(x, G, 9, "concreteShapes:pillar25", 0, paint(152))
    # the dish array on its pads, looking south
    for x in (11, 16, 21):
        SITE.lay(x, G, 27, "satelliteUnit3X3Large", 2)
    SITE.lay(9, G, 31, "electricalBox01", 0)
    # the fuel tanks and the generator east of the drive
    out = b.stamp("part_industrial_tank_horizontal", 45, G, 31, replace=True)
    assert out["placed"], out
    # the generator bank under a steel canopy: plates laid on the posts' heads
    b.fill(38, G - 1, 32, 42, G - 1, 36, "terrConcrete")
    for x in (38, 42):
        for z in (32, 36):
            for y in (G, G + 1, G + 2):
                b.put(x, y, z, ST + "pillar50", 0, paint(144))
    for x in range(38, 43):
        for z in range(32, 37):
            d.put_toward(b, x, G + 3, z, ST + "plate", "bottom", tex=paint(RUST))
    for x in (39, 41):
        SITE.lay(x, G, 34, "generatorbank", 0)
    SITE.lay(40, G, 33, "cntBarrelGasSingle00")
    SITE.lay(40, G, 36, "electricalBox01", 0)
    # utility poles along the drive
    for at in ((26, 20), (26, 33)):
        b.stamp("part_utility_pole", at[0], G, at[1], replace=True)
    for x, z in ((36, 41), (9, 43), (50, 47)):
        b.stamp("part_streetlight", x, G, z, replace=True)
    # the service truck by the station, a pickup on the forecourt
    put_vehicle(34, 47, "cntServiceTruckWhite", "north")
    put_vehicle(16, 40, "cntPickupTruck01Grey", "north")
    # the dew collector and water behind the station, a picnic table and grill by the forecourt
    b.put(13, G, 59, "cntDewCollector", 0)
    SITE.must_reach["dew collector"] = (15, G, 59)
    for x in (22, 23):
        SITE.lay(x, G, 59, "cntBarrelWhiteSingle00")
    SITE.lay(9, G, 47, "decoPicnicTable", 0)
    SITE.face(9, G, 51, "cntCharcoalGrillClosed", "south")
    # cable drums and spares by the shed
    for x, z, n in ((36, 29, "palletEmptyStack"), (36, 17, "cntBarrelOilSingle00"), (35, 30, "decoCarTirePile"),
                    (54, 31, "cntBarrelGasSingle00"), (54, 32, "cntBarrelGasSingle00"),
                    (24, 31, "palletBrownBoxesTop"), (49, 45, "sandbagPile01")):
        SITE.lay(x, G, z, n)
    SITE.keep |= {(x, G, z) for x in range(GATE[0], GATE[1] + 1) for z in range(0, 45)}
    SITE.keep |= {(x, G, 44) for x in range(17, 21)}
    SITE.lot_junk(40)


def chicane():
    """Outside the gate: jersey barriers staggered across the approach, so a vehicle zig-zags in."""
    for x in (26, 29, 32):
        SITE.lay(x, G, 7, "barrierConcrete", 0)
    for x in (33, 36, 39):
        SITE.lay(x, G, 4, "barrierConcrete", 0)
    for x in (24, 40):
        SITE.lay(x, G, 9, "barrierConcrete", 0)
    SITE.lay(24, G, 2, "barbedWireSpindle", 0)
    SITE.lay(39, G, 1, "barbedWireSpindle", 0)


# ---- detail ---------------------------------------------------------------------------------------------------------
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


def detail():
    """After the mouldings: door trim, worn brick and floors, barred store windows, pipes, vents, joists, beams."""
    r = random.Random(SITE.base + "detail")
    steel = "steelShapes:"
    for x, y, z, face in ((8, G, 37, "east"), (55, G, 37, "west"), (31, G, 60, "south"), (18, G, 57, "north"),
                          (50, G, 29, "north")):
        door_trim(x, y, z, face, tex=paint(DARK), material=steel)
    door_trim(28, G, 52, "north", tex=paint(P["white"]))
    for x, side in ((17, "east"), (20, "west")):        # the front double door
        for y in (G, G + 1):
            if b.is_air(x, y, 44):
                d.put_toward(b, x, y, 44, steel + "doorTrim1m", "north", side, tex=paint(STUCCO))
    # worn brick on the station's walls
    x0, z0, x1, z1 = STATION
    walls = [(x, z, "south") for x in range(x0, x1 + 1) for z in (z0,)] + [(x, z1, "north") for x in range(x0, x1 + 1)] + \
           [(x0, z, "west") for z in range(z0 + 1, z1)] + [(x1, z, "east") for z in range(z0 + 1, z1)]
    spots = [(x, y, z, side) for x, z, side in walls for y in range(G + 1, SROOF)
             if b.name(x, y, z) == BRICK and b.rot(x, y, z) == 0
             and b.is_air(x + f.STEP[side][0], y, z + f.STEP[side][1])]
    for x, y, z, side in r.sample(spots, 9):
        d.put_facing(b, x, y, z, "brickShapes:" + r.choice(["cubeTrimDestroyed01", "cubeTrimDestroyed03",
                                                            "cubeTrimDestroyed04", "cubeTrimDestroyed08"]),
                     side, tex=paint(BRICKP))
    # cracked floor tiles in the hall and dispatch
    for name, n in (("hall", 3), ("dispatch", 5)):
        room = SITE.rooms[name]
        cells = [(x, z) for x, z in room.cells if b.name(x, room.y - 1, z).endswith(":cube") and b.is_air(x, room.y, z)]
        for x, z in r.sample(cells, n):
            b.put(x, room.y - 1, z, b.name(x, room.y - 1, z).split(":")[0] + ":cubeTileBroken", 0,
                  int(b.textures[z, room.y - 1, x]))
    # barred windows in the tower stores' outer walls
    for name, (tx0, tz0, tx1, tz1, side) in TOWERS.items():
        if name == "s":
            continue
        cells = [(tx0, z) for z in (tz0 + 2, tz0 + 5)] if side == "west" else \
                [(tx1, z) for z in (tz0 + 2, tz0 + 5)] if side == "east" else \
                [(x, tz1) for x in (tx0 + 2, tx0 + 5)]
        for x, z in cells:
            b.put(x, G + 1, z, "air")
            d.put_toward(b, x, G + 1, z, steel + "bars", side, tex=paint(DARK))
    # the generator room: a fuel pipe along the wall top and down to the drums, vents in the south wall
    for z in range(19, 28):
        if b.is_air(52, G + 3, z):
            b.put(52, G + 3, z, steel + "pipeStraight", 0, paint(RUST))
    for y in range(G, G + 4):
        if b.is_air(52, y, 28):
            b.put(52, y, 28, steel + "pipeStraight", 8, paint(RUST))
    for x in (49, 51):
        b.put(x, G + 2, SHEDBOX[1], M + "cubeHeatVent", 0, paint(SHED))
    # joists over the west bunk room, a cable tray over the racks
    room = SITE.rooms["bunks_w"]
    top = room.y + room.h - 1
    for x, z in room.cells:
        if (z - room.z0) % 2 == 1 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
            d.put_toward(b, x, top, z, W + "floorJoist", "top", tex=paint(P["oak"]))
    for x in range(22, 28):
        if b.is_air(x, G + 3, 56):
            d.put_toward(b, x, G + 3, 56, steel + "iBeamSmall", "top", "north")
    d.put_toward(b, 24, UP + 1, 52, "concreteShapes:mirror", "south")
    # beams across the towers' walk storeys
    for name, (tx0, tz0, tx1, tz1, side) in TOWERS.items():
        top = WALK + 2
        long_x = side in ("south", "north")
        for x in range(tx0 + 1, tx1):
            for z in range(tz0 + 1, tz1):
                k = (x - tx0) if long_x else (z - tz0)
                lane = z if long_x else x
                stair_lane = (tz0 + 1) if side == "south" else (tz1 - 1) if side == "north" else \
                             (tx0 + 1) if side == "west" else (tx1 - 1)
                if lane == stair_lane:
                    continue                                    # headroom over the flight
                if k % 2 == 0 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z):
                    b.put(x, top, z, M + "iBeamCentered", 8 if long_x else 12, paint(RUST))
    # hoods over the outside doors: a corrugated pitch out from the wall
    for (x, z, out) in ((50, SHEDBOX[3], "north"), (8, 37, "east"), (55, 37, "west"), (31, 60, "south")):
        dx, dz = f.STEP[out]
        along = (1, 0) if out in ("north", "south") else (0, 1)
        for k in (-1, 0, 1):
            hx, hz = x + dx + along[0] * k, z + dz + along[1] * k
            for name, step in ((M + "wedge60", 1), (M + "wedge60Tip", 2)):
                cx, cz = x + dx * step + along[0] * k, z + dz * step + along[1] * k
                if b.is_air(cx, G + 2, cz):
                    b.put(cx, G + 2, cz, name, shapes.rot_facing(name, out), paint(RUST))
    # an awning over the station's front door
    for x in range(16, 22):
        if b.is_air(x, G + 3, 44):
            try:
                d.put_facing(b, x, G + 3, 44, M + "awningTip", "south", tex=paint(RUST))
            except shapes.UnknownShape:
                d.put_toward(b, x, G + 3, 44, M + "awningTip", "north", tex=paint(RUST))
    # broken concrete at the foot of the knocked parapets
    for x, z, side in ((9, WZ0, "south"), (22, WZ0, "south"), (44, WZ0, "south"), (WX0, 27, "west"),
                       (WX1, 20, "east"), (WX1, 44, "east")):
        for k, (ax, az) in enumerate(((0, 0), (1, 0) if side in ("south", "north") else (0, 1))):
            cx, cz = x + f.STEP[side][0] + ax, z + f.STEP[side][1] + az
            if b.is_air(cx, G, cz):
                d.put_toward(b, cx, G, cz, "concreteShapes:cubeEighth", "bottom", side, tex=paint(2))
    # loose sheets on the shed, worn corners on the tower roofs, a kerb round the mast's pad
    for x, y, z, side in ((SHEDBOX[2] + 1, G + 2, 24, "west"), (SHEDBOX[0] - 1, G + 3, 19, "east"),
                          (46, G + 2, SHEDBOX[3] + 1, "south")):
        if b.is_air(x, y, z):
            d.put_toward(b, x, y, z, M + "plateHalf", side, tex=paint(SHED))
    for name, (tx0, tz0, tx1, tz1, side) in TOWERS.items():
        for x, z, face in ((tx0, tz0, "south"), (tx1, tz0, "east"), (tx1, tz1, "north"), (tx0, tz1, "west")):
            b.put(x, TROOF, z, "concreteShapes:cubeTrimQuarterEdgeTwoSided",
                  shapes.rot_facing("concreteShapes:cubeTrimQuarterEdgeTwoSided", face), paint(P["tarpaper"]))
    for x in range(41, 48):
        for z in (51, 57):
            if b.name(x, G - 1, z) == "terrConcrete" and b.is_air(x, G, z):
                b.put(x, G - 1, z, "concreteShapes:cubeTrimQuarterEdge", 0 if z == 51 else 2, paint(2))
    # the corners of the T-wall ring rounded off at the top, a torn sheet on the shed
    for x, z, face in ((WX0, WZ0, "west"), (WX1, WZ0, "south"), (WX1, WZ1, "east"), (WX0, WZ1, "north")):
        if b.name(x, WALK, z) == C:
            b.put(x, WALK, z, "concreteShapes:cubeTrimQuarterEdgeRound",
                  shapes.rot_facing("concreteShapes:cubeTrimQuarterEdgeRound", face), int(b.textures[z, WALK, x]))
    for x, z, n in ((13, 43, "plateSidewalkCrooked"), (26, 44, "plateSidewalkBroke01"), (23, 43, "plateSidewalkBroke01")):
        if b.is_air(x, G, z) and b.is_air(x, G + 1, z):
            d.put_toward(b, x, G, z, "concreteShapes:" + n, "bottom")
    if b.is_air(SHEDBOX[2] + 1, G + 1, 27):
        d.put_toward(b, SHEDBOX[2] + 1, G + 1, 27, M + "plateDestroyed03", "west", tex=paint(SHED))
    if b.is_air(SHEDBOX[0] - 1, G + 1, 28):
        d.put_toward(b, SHEDBOX[0] - 1, G + 1, 28, M + "plateDestroyed02", "east", tex=paint(SHED))
    # the drive's centre line
    for z in range(17, 38, 3):
        if b.is_air(31, G, z):
            b.put(31, G, z, "concreteShapes:roadPaintDash", 1, paint(north=152))


# ---- sentry round ---------------------------------------------------------------------------------------------------
def round_():
    T = lambda x, z: ("T", (x, LOOK, z))          # noqa: E731
    Wk = lambda x, z, y=WALK: ("W", (x, y, z))     # noqa: E731
    SITE.loop = True
    SITE.route = [
        T(31, 13),                                                      # the gatehouse
        Wk(34, 11, LOOK), Wk(29, 11), Wk(36, 13), Wk(56, 14), Wk(56, 33),  # down its stair, east, up the east walk
        Wk(59, 35), Wk(59, 40, LOOK),                                   # up the east tower's stair
        T(57, 37),
        Wk(59, 40, LOOK), Wk(59, 35), Wk(57, 42), Wk(57, 61), Wk(36, 61),  # down, north, along the back
        Wk(29, 64), Wk(34, 64, LOOK),
        T(31, 62),                                                      # the north tower
        Wk(34, 64, LOOK), Wk(29, 64), Wk(27, 61), Wk(7, 61), Wk(7, 42),
        Wk(4, 35), Wk(4, 40, LOOK),
        T(6, 37),                                                       # the west tower
        Wk(4, 40, LOOK), Wk(4, 35), Wk(6, 33), Wk(6, 14), Wk(27, 13),
        Wk(29, 11), Wk(34, 11, LOOK),
    ]


def check_walk():
    pts = [c for _, c in SITE.route]
    for a, c in zip(pts, pts[1:] + pts[:1]):
        seen = f.walk(b, a, off_limits=lambda n: n[1] < WALK)
        assert c in seen, ("hop off the walk", a, c)


def steel_rails():
    """The rails stair_flight puts round a stair hole are corrugated: steel, in the rail's yellow."""
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        n = b.name(x, y, z)
        if n.startswith("corrugatedMetalShapes:catwalkV2RailOnly") and (x, y, z) not in b.reserved:
            rot = b.rot(x, y, z)
            b.put(x, y, z, "air")
            b.put(x, y, z, ST + n.split(":")[1], rot, paint(RAILP))


def no_sleepers():
    import numpy as np
    for z, y, x in np.argwhere(b.blocks != 0):
        x, y, z = int(x), int(y), int(z)
        if b.name(x, y, z).startswith(("sleeper", "infestedSleeper", "cntQuest", "questGenerator")):
            b.put(x, y, z, "air")


def main():
    ground()
    towers()
    twalls()
    deck()
    station()
    shed()
    yard_flight(16, 18, "south", "right")
    yard_flight(52, 46, "east", "left")
    wall_damage()
    deck_rails()
    wire_outside()
    mast()
    mast_compound()
    cable_bridge()
    station_inside()
    shed_inside()
    yard()
    chicane()
    steel_rails()
    no_sleepers()
    SITE.after_mouldings.append(detail)
    SITE.after_mouldings.append(no_sleepers)
    round_()
    check_walk()
    SITE.entry = (31, G, 1)
    SITE.road_exit(GATE[0], 0, w=GATE[1] - GATE[0] + 1)
    SITE.finish(RAW)
    for x in FAILED:
        print("FAILED", *x)


if __name__ == "__main__":
    main()
