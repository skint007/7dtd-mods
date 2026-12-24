"""Air Monitoring Station 14 (tier 3): cg_story_airstation.

What the real thing is: a regional air-quality research station on open high ground, one of a ring of them round the
lab. A fenced compound with a two-storey block (painted brick below, corrugated metal above), a flat roof crowded
with sampler inlets and an aerosol inlet line running to a lattice met tower, and a small instrument hut up on the
tower where the high-volume sampler sits. Downstairs: a lobby, the staff offices, the data room where the loggers
run, a break room and the generator room. Upstairs: the lab where the filters are weighed and analysed, the
technicians' bunk room for long shifts and the met office.

Route: in at the compound gate -> lobby -> offices -> data room (a dead end) -> back through the lobby to the stair
hall: the stair is choked where the ceiling came down -> break room -> generator room -> out its back door -> up the
outside fire stair -> met office -> upper hall -> lab (the filter cartridges on the analysis bench: the objective)
-> bunk room (the technician's case) -> back to the hall and up the roof ladder -> across the roof and the catwalk
-> the instrument hut on the tower (the loot room) -> down the tower ladder, whose bottom rungs are gone (one way).
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from story import GROUND, P, StorySite, chair_rail, f  # noqa: E402
from otm import BRICK, C, M, W, d, fence, paint, sign   # noqa: E402

s = StorySite("cg_story_airstation", "Air Monitoring Station 14", 3, (46, 30, 44), theme="cgStoryAirStation")
b = s.b
rng = random.Random("cg_story_airstation")
G, UP, ROOFY = GROUND, 8, 13
BRICKPAINT, METAL, ROOF = 100, 133, P["tarpaper"]
WHITE, LINO = P["white"], P["tile_industrial"]

# ---- the block: x 8..29, z 16..29; painted brick ground floor, corrugated metal upstairs, flat roof -------------
s.shell(8, 16, 29, 29, 2, 7, {"all": BRICKPAINT, "top": ROOF}, mat=BRICK, inner=WHITE)
s.shell(8, 16, 29, 29, 7, 12, {"all": METAL, "top": ROOF}, mat=M + "cube", inner=WHITE)
b.fill(8, 2, 16, 29, 2, 29, C, tex=paint(P["concrete"]))
lobby = s.room("lobby", "lobby", 9, 17, 13, 21, floor=LINO, wall=WHITE, crown=WHITE, cap=1)
offices = s.room("offices", "office", 15, 17, 22, 22, floor=P["carpet2"], wall=P["drywall_creme"], crown=WHITE)
data = s.room("dataRoom", "server", 24, 17, 28, 22, floor=P["tile6"], wall=WHITE, ceil=P["dark_grey"], crown=WHITE, cap=1)
stairhall = s.room("stairHall", "corridor", 9, 23, 13, 28, floor=LINO, wall=WHITE, crown=WHITE, quiet=True, fetch=False)
breakrm = s.room("breakRoom", "break", 15, 24, 20, 28, floor=P["tile4"], wall=P["drywall_creme"], crown=WHITE)
gen = s.room("generatorRoom", "machine", 22, 24, 28, 28, floor=P["grey"], wall=P["concrete_wall"], ceil=P["dark_grey"],
             group="ZomUtilityWorker")
lab = s.room("lab", "lab", 9, 17, 19, 22, y=UP, floor=P["tile6"], wall=WHITE, ceil=P["drop_ceiling"], crown=WHITE,
             group="GroupLabWorker")
bunks = s.room("bunkRoom", "bunks", 21, 17, 28, 22, y=UP, floor=P["carpet4"], wall=P["drywall_creme"], crown=WHITE,
               group="GroupLabWorker")
uphall = s.room("upperHall", "corridor", 9, 24, 18, 28, y=UP, floor=LINO, wall=WHITE, crown=WHITE, cap=1,
                group="GroupLabWorker")
met = s.room("metOffice", "office", 20, 24, 28, 28, y=UP, floor=P["carpet3"], wall=P["drywall_creme"], crown=WHITE,
             group="GroupLabWorker", cap=2)

# ---- doors --------------------------------------------------------------------------------------------------------
s.door(11, G, 16, "commercialDoorV2Grey")                   # front door
s.entry = (11, G, 13)
s.door(14, G, 19, "interiorHouseDoorWhite")                 # lobby -> offices
s.door(23, G, 20, "commercialDoorV2Grey")                   # offices -> data room
s.opening(10, 22, 12, 22, G, h=3)                           # lobby -> stair hall
s.door(14, G, 26, "interiorHouseDoorWhite")                 # stair hall -> break room
s.door(21, G, 26, "ironDoorGrey")                           # break room -> generator room
s.door(29, G, 27, "ironDoorGrey")                           # generator room -> the yard (east)
s.door(29, UP, 26, "ironDoorGrey")                          # fire stair landing -> met office
s.door(19, UP, 26, "interiorHouseDoorWhite")                # met office -> upper hall
s.door(14, UP, 23, "commercialDoorV2Grey")                  # upper hall -> lab
s.door(20, UP, 20, "interiorHouseDoorWhite")                # lab -> bunk room

# ---- the inside stair, choked at the top where the ceiling came down -------------------------------------------
s.stairs(10, G, 23, "north", 5, rail="right")
# the roof over the west end of the upper hall came down onto the stair head: a heap of broken concrete from wall to
# wall, two high, over the stair's top steps and the floor round them
for x in range(9, 12):
    for z in range(24, 29):
        for y in (UP, UP + 1):
            if b.name(x, y, z) == "air":
                b.put(x, y, z, "concreteShapes:concreteDestroyed05" if y == UP else "concreteShapes:concreteDestroyed07",
                      rng.randrange(4))
s.put(11, G, 27, "rubblePileConcreteSmall", 0)

# ---- windows: ground floor boarded on the yard sides, sashes upstairs -------------------------------------------
s.windows(lobby, "south", [1, 3], kind="steel", rng_broken=0.7)
s.windows(offices, "south", [1, 2, 5, 6], kind="steel", rng_broken=0.6)
s.windows(data, "east", [2], rows=(2,), kind="steel", rng_broken=0.0)
s.windows(breakrm, "north", [1, 4], kind="steel", rng_broken=0.8)
s.windows(lab, "south", [1, 2, 4, 5, 7, 8], kind="steel", rng_broken=0.5)
s.windows(lab, "west", [1, 4], kind="steel", rng_broken=0.5)
s.windows(bunks, "south", [2, 5], kind="steel", rng_broken=0.5)
s.windows(bunks, "east", [2, 3], kind="steel", rng_broken=0.5)
s.windows(met, "north", [1, 2], kind="steel", rng_broken=0.5)
d.trim_windows(b, 8, 29, 16, 29, G, 11, ("south", "west", "north"), material="steelShapes", tex=paint(P["rust"]))
d.course(b, 8, 29, 16, 29, G, strip=P["rust"])
d.course(b, 8, 29, 16, 29, 7, strip=P["rust"])               # the floor line between the brick and the metal
d.course(b, 8, 29, 16, 29, 12, strip=P["rust"])              # a cornice under the parapet
# stud walls between the rooms; the outside walls and the floor slabs stay whole
for args in [(14, 17, 14, 22, "east"), (23, 17, 23, 22, "east"), (15, 23, 28, 23, "north"), (21, 24, 21, 28, "east")]:
    s.stud_wall(*args, paint(WHITE))
for args in [(20, 17, 20, 22, "east"), (9, 23, 19, 23, "north"), (21, 23, 28, 23, "north"), (19, 24, 19, 28, "east")]:
    s.stud_wall(*args, paint(WHITE), y0=UP)
s.after_mouldings += [lambda: chair_rail(s, "offices"), lambda: chair_rail(s, "metOffice"), lambda: chair_rail(s, "lobby")]

# ---- lobby: a counter with a sign-in book, chairs, the station's name ---------------------------------------------
for z in (19, 20):
    d.put_toward(b, 12, G, z, C.replace("cube", "cubeHalf"), "bottom", tex=paint(P["grey"]))
s.face(13, G, 20, "officeChair01Black", "west")
s.back(9, G, 17, "oldChair1Blue", "west")
s.back(9, G, 18, "oldChair1Blue", "west")
s.back(9, G, 21, "plantHousePottedWhite", "west")
s.back(13, G + 1, 17, "signMiscWarningQuarantine", "south")

# ---- offices: desks in pairs, filing along the walls -------------------------------------------------------------
for x, z, o in [(17, 19, "south"), (20, 19, "south"), (17, 21, "north"), (20, 21, "north")]:
    f.desk(b, rng, x, G, z, o, monitor=rng.random() < 0.8)
for x in (15, 16, 21, 22):
    s.back(x, G, 22, "cntFileCabinetTallRandomLootHelper", "north")
s.back(22, G, 17, "cntWaterCoolerFull", "east")

# ---- data room: the loggers in racks -------------------------------------------------------------------------------
for z in (18, 19, 21):
    s.back(28, G, z, rng.choice(["decoServerRackGrey", "decoServerRackWhite"]), "east")
for z in (18, 21):
    s.back(24, G, z, "decoServerRackGrey", "west")
s.back(26, G, 17, "airConditioner", "south")
f.desk(b, rng, 26, G, 22, "south", monitor=True)

# ---- break room ---------------------------------------------------------------------------------------------------
s.back(15, G, 28, "cntFridgeStainlessSteelRandomLootHelper", "north")
s.back(16, G, 28, "cntCounterHollowCabinetRandomLootHelper", "north")
s.back(17, G, 28, "utilitySink", "north")
s.back(20, G, 24, "cntVendingMachineSnacksRandomLootHelper", "east")
s.put(17, G, 25, "decoTableRound")
s.face(17, G, 26, "chairWood01", "south")
s.face(18, G, 25, "chairWood01", "west")
s.put(16, G, 25, "woodChair1Broken", 1)

# ---- generator room: the backup generator that didn't start, fuel, the battery bank -----------------------------
for z in (24, 25):
    s.back(28, G, z, "cntCollapsedGeneratorbank", "east")
for x in (23, 24):
    s.back(x, G, 28, "cntCollapsedBatterybank", "north")
s.back(22, G, 24, "cntRollingToolBoxRandomLootHelperRed", "west")
for x in (26, 27):
    s.back(x, G, 28, "cntBarrelGasQuadA", "north")

# ---- the outside fire stair to the met office ---------------------------------------------------------------------
f.thin_flight(b, 31, G, 21, "north", 5)
f.platform(b, 30, 32, 26, 27, UP, open_edges=[(30, 26, "west"), (31, 26, "south")])
for x, z in [(32, 26), (32, 27)]:
    b.fill(x, G, z, x, UP - 1, z, "steelShapes:pole", tex=paint(P["rust"]))

# ---- lab: benches along the walls, the analysis bench with the filters (objective), sample freezers, fume hood ----
s.place_objective(12, UP, 22, "cgStoryAirSampler", "north")
for x in (9, 10, 16):
    d.put_toward(b, x, UP, 22, "steelShapes:cubeHalf", "bottom", tex=paint(P["metal_plate"]))
s.put(10, UP + 1, 22, "decoComputerMonitor", 2)
s.put(16, UP + 1, 22, "decoComputerMonitorKeyboardMouse", 2)
s.fit("cgLabBioCabinet", 17, 22, 18, 22, UP, "north")      # the fume hood the filters are handled in
s.fit("cgLabFreezer", 19, 17, 19, 17, UP, "east")          # the sample freezers: one still shut, one left open
s.fit("cgLabFreezerAjar", 9, 17, 9, 17, UP, "west")
for x in (13, 14, 15):                                      # an island bench down the middle
    d.put_toward(b, x, UP, 19, "steelShapes:cubeHalf", "bottom", tex=paint(P["metal_plate"]))
s.put(14, UP + 1, 19, "cntLootCrateLabEquipment", 0)
s.face(13, UP, 18, "officeChair01Black", "north")
s.back(9, UP, 19, "cntLootCrateLabEquipment", "west")
s.back(9, UP + 1, 18, "cntMedicineCabinetClosedRandomLootHelper", "west")

# ---- bunk room: two bunks, lockers, a table; the technician's case on the floor ---------------------------------
for x in (22, 25):
    s.back(x, UP, 17, "bunkBedMadeRandomHelper", "south")
for z in (19, 20, 21):
    s.back(28, UP, z, "cntLockersTallRandomLootHelper", "east")
s.put(23, UP, 21, "decoTableRound")
s.face(24, UP, 21, "chairWood01", "west")
s.place_case(26, UP, 22, "cgStoryCaseAir")

# ---- met office: the forecaster's desk, the radio, charts ----------------------------------------------------------
f.desk(b, rng, 23, UP, 26, "south", monitor=True)
f.desk(b, rng, 26, UP, 28, "south")
s.put(25, UP + 1, 28, "radioHam", 0)
s.back(20, UP, 28, "cntFileCabinetTallRandomLootHelper", "west")

# ---- the roof: a hatch up from the upper hall, sampler inlets, a dish ------------------------------------------------
s.ladder(17, UP, 28, 12, "north")
d.parapet(b, 8, 29, 16, 29, ROOFY, tex=paint(P["dark_grey"]))
for x in range(9, 29):
    for z in range(17, 29):
        if b.is_air(x, ROOFY, z) and not b.name(x, 12, z).startswith(("ladder", "hatch")):
            d.put_toward(b, x, ROOFY, z, C.replace("cube", "plate"), "bottom", tex=paint(ROOF))
for x, z in [(11, 20), (14, 20), (20, 19), (27, 19)]:     # sampler inlets on their stands, through the roof's finish
    b.put(x, ROOFY, z, "air")
    s.fit("cgAirInlet", x, z, x, z, ROOFY, "north")
for x in (21, 24):
    s.put(x, ROOFY, 25, "airConditioner", 0)
for x in range(22, 26):                                      # the rooftop unit stands on the slab, not over the finish
    for z in range(19, 23):
        b.put(x, ROOFY, z, "air")
print("greeble", b.stamp("part_greeble_rooftop_03", 22, ROOFY, 19)["placed"])
s.yard("roof", 10, 18, 27, 27, y=ROOFY, cap=2)

# ---- the met tower and the instrument hut (loot room), joined to the roof by a catwalk -----------------------------
HUTY = 13
b.fill(23, HUTY - 1, 32, 31, HUTY - 1, 39, "steelShapes:cube", tex=paint(P["rust"], top=P["tread"]))   # hut platform
for x, zz in [(23, 32), (31, 32), (23, 39), (31, 39), (27, 39)]:
    b.fill(x, G, zz, x, HUTY - 2, zz, "steelShapes:pillar50", tex=paint(P["rust"]))
# a white-painted wooden instrument shelter, like the real ones (slatted so the air moves through)
s.shell(24, 33, 30, 38, HUTY, HUTY + 3, {"all": 21, "top": P["metal_roof"]}, mat=W + "cube", inner=P["plywood"])
hut = s.room("instrumentHut", "lab", 25, 34, 29, 37, y=HUTY, h=3, floor=P["plywood"], wall=P["plywood"], ceil=P["plywood"],
             loot=True, lights=3, group="GroupLabWorker", dress=0.5)
s.fit("cgAirHiVol", 25, 37, 25, 37, HUTY, "north")     # the high-volume sampler in the back corner
s.door(27, HUTY, 33, "oldWoodDoor")                         # from the catwalk
b.put(27, ROOFY, 29, "air")                                 # a gap in the parapet for the catwalk
b.fill(27, HUTY - 1, 30, 27, HUTY - 1, 31, "steelShapes:cube", tex=paint(P["rust"]))   # the catwalk's beam, off the roof slab
f.platform(b, 27, 27, 30, 31, HUTY, open_edges=[(27, 30, "south"), (27, 31, "north")])
b.fill(27, G, 31, 27, HUTY - 2, 31, "steelShapes:pole", tex=paint(P["rust"]))
for y in range(G, 26):                                      # the lattice mast beside the hut: a 2x2 box of panels
    for x, zz, side in [(32, 34, "west"), (33, 34, "east"), (32, 35, "west"), (33, 35, "east")]:
        d.put_toward(b, x, y, zz, "metalTrussingBlock", side, tex=paint(P["white"] if (y // 3) % 2 else P["red"]))
s.fit("cgAirMetHead", 32, 34, 33, 35, 26, "east")    # the instruments on top, the radiation shield toward the hut
# the tower ladder down from the hut's back door, its bottom rungs torn away: a way out, not a way in
s.door(30, HUTY, 36, "oldWoodDoor")
b.put(31, HUTY - 1, 36, "air")
for y in range(G + 3, HUTY + 1):
    b.put(31, y, 36, "ladderMetal", f.BACK_TO["east"]) if b.is_air(31, y, 36) else None
s.put(30, G, 37, "rubblePileConcreteSmall", 0)
s.stash(hut, [(x, HUTY, zz) for x, zz in [(25, 37), (25, 36), (26, 37), (28, 37), (29, 37), (29, 34), (25, 34), (28, 34)]])
s.back(29, HUTY + 1, 35, "breakerBoxWallClosed", "east")
d.course(b, 24, 30, 33, 38, HUTY + 3, strip=P["metal_roof"])

# ---- the compound: fence and gate, the techs' pickup, a fuel tank ----------------------------------------------------
b.fill(9, 2, 2, 14, 2, 15, "terrGravel")
b.fill(30, 2, 14, 41, 2, 30, "terrGravel")
fence(s, [(3, 6), (42, 6), (42, 40), (3, 40), (3, 6)], hand="left", openings=[(x, 6) for x in range(9, 15)])
b.put(36, G, 22, "cgCarPickup", 2)
b.fill(35, 2, 33, 39, 2, 36, C, tex=paint(P["concrete"]))          # the fuel store: drums on a pad
for x, z in [(35, 33), (37, 33), (35, 35), (37, 35)]:
    s.put(x, G, z, "cntBarrelGasQuadA", 0)
s.road_exit(10, 0)
sign(s, "air quality", 12, G + 3, 15, facing="south", board=False, ink=P["white"])
s.yard("yard", 31, 12, 41, 30, cap=3)
s.lot_junk(30)

# the route can't be cut short: with the fire stair's door shut the upper floor is out of reach (the inside stair
# is choked), and with the building shut the hut is out of reach from the ground (the ladder's bottom rungs are gone)
_up = [(x, UP, z) for x in range(9, 29) for z in range(17, 29)]
assert not any(c in f.walk(b, s.entry, closed=[(29, UP, 26)]) for c in _up), "the inside stair lets players by"
_hut = [(x, HUTY, z) for x in range(25, 30) for z in range(34, 38)]
_shut = [(11, G, 16), (29, G, 27), (29, UP, 26)]              # the building's outside doors
assert not any(c in f.walk(b, (32, G, 37), closed=_shut) for c in _hut), "the tower ladder can be climbed"
assert any(c in f.walk(b, (27, ROOFY, 28)) for c in _hut), "the catwalk doesn't reach the hut"
s.route = ["yard", "lobby", "offices", "dataRoom", "stairHall", "breakRoom", "generatorRoom", "metOffice", "upperHall",
           "lab", "bunkRoom", "roof", "instrumentHut"]
if __name__ == "__main__":
    s.finish()
