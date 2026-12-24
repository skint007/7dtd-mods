"""Calder Ridge Laboratory, ground zero (tier 5): cg_groundzero.

What the real thing is: an aerobiology research site, the kind built to study airborne agents. A fenced campus with
a guard post on the access road. An admin building (reception, security, offices, records, the director's office).
The containment block: staff come in through the lobby, change, and pass through decontamination showers into the
lab corridor; equipment goes through a two-door airlock. Off the corridor: animal holding, a BSL lab, the autoclave
and wash room, and the aerosol hall, a two-storey room built round the test chamber where agents are released and
studied. Upstairs: the control room, offices, the server room and an observation gallery over the hall. On the roof
the HEPA filter house and the exhaust stack. Underground: the plant room and the sample repository, the freezers
where the strains are kept. A generator yard behind the admin building.

What happened here (lore.py): the storm took the grid, Generator 2 didn't start, Chamber B lost negative pressure
with filter bank 3 out for service, and NB-7 went up the stack. Chamber B is broken open; the specials breed in the
hall (StoryPois.cs spawns them while players are inside). The original strain is in Freezer 4, in the core.

Route: the gate and the guard post -> the yard -> the admin building (reception, security, offices, records, the
director's office: the team member's case with the program notes) -> across the yard to the containment block ->
lobby -> change rooms -> decontamination -> the lab corridor (its switch opens the airlock back to the lobby: a way
out) -> animal holding -> the BSL lab (dead end) -> the aerosol hall and Chamber B (the big fight) -> up to the
observation gallery, the control room, the offices and the server room -> back down to the autoclave room -> the
stair to the basement -> the plant room (its switch opens the core) -> the core: Freezer 4 (the objective) and
Dr. Quill's case.
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from story import P, StorySite, chair_rail, desk, f, piece, roof_cover  # noqa: E402
from otm import BRICK, C, M, W, d, fence, paint, sign   # noqa: E402

s = StorySite("cg_groundzero", "Calder Ridge Laboratory", 5, (100, 46, 100), theme="cgStoryGroundZero", yoffset=-8,
               generated=False)
b = s.b
rng = random.Random("cg_groundzero")
G, B, UP = 8, 3, 13               # ground floor, basement and upper floor walk levels
b.fill(0, 3, 0, 99, G - 1, 99, "terrainFiller")
PANEL, STUCCO, ROOF = 48, 140, P["tarpaper"]       # white stucco on concrete, blue metal panels, tar paper
WHITE, LINO, EPOXY = P["white"], P["tile_industrial"], P["tile6"]


fit = s.fit   # the lab props (cgLab*, CgLab.unity3d) take exact footprints

# ==== the admin building (west) =====================================================================================
s.shell(8, 18, 36, 44, G - 1, 12, {"all": 100, "top": ROOF}, mat=BRICK, inner=P["drywall_creme"])
recep = s.room("reception", "reception", 9, 19, 21, 26, y=G, floor=P["marble"], wall=WHITE, crown=WHITE, cap=2)
secur = s.room("security", "office", 23, 19, 35, 24, y=G, floor=LINO, wall=WHITE, crown=WHITE, group="GroupZomSoldier")
offices = s.room("adminOffices", "office", 23, 26, 35, 35, y=G, floor=P["carpet2"], wall=P["drywall_creme"], crown=WHITE)
records = s.room("records", "records", 9, 28, 21, 35, y=G, floor=LINO, wall=WHITE, crown=WHITE)
director = s.room("director", "office", 9, 37, 21, 43, y=G, floor=P["polished_wood"], wall=P["wainscot_oak"],
                  crown=P["crown_oak"], cap=2)
confer = s.room("conference", "conference", 23, 37, 35, 43, y=G, floor=P["carpet3"], wall=P["drywall_creme"], crown=WHITE)
s.door(15, G, 18, "commercialDoorV2Grey")
s.door(16, G, 18, "commercialDoorV2Grey")
s.entry = (50, G, 2)
s.door(22, G, 22, "interiorHouseDoorWhite")                 # reception -> security
s.door(29, G, 25, "interiorHouseDoorWhite")                 # security -> offices
s.door(15, G, 27, "interiorHouseDoorWhite")                 # reception -> records
s.door(15, G, 36, "interiorHouseDoorWhite")                 # records -> director
s.door(22, G, 40, "interiorHouseDoorWhite")                 # director -> conference
s.smash(29, G, 36, w=1, along="x")                          # offices -> conference, knocked through,
f.broken_wall(b, random.Random("cg_groundzero hole"), "x", 36, 28, 29, G)      # two wide, so it reads as a way on
b.mark_inside(28, G, 36, 29, G + 1, 36)
for x in range(26, 33):                                     # a rubblePileCement is 6 blocks across and fills the hole:
    for z in (34, 35, 37, 38):                              # clear floor on both sides, small rubble beside it
        b.put(x, G, z, "air")
        if x in (28, 29):
            s.keep.add((x, G, z))
for x, z, name, rot in ((31, 35, "rubblePileConcreteSmall", 3), (26, 35, "rubblePileConcreteSmall", 0),
                        (26, 37, "rubblePileConcreteSmall", 2)):
    b.put(x, G, z, name, rot)
s.door(36, G, 30, "commercialDoorV2Grey")                   # offices -> the yard, toward the lab
s.windows(recep, "south", [1, 2, 3, 9, 10, 11], kind="steel", rng_broken=0.7)
s.windows(secur, "south", [2, 3, 9, 10], kind="steel", rng_broken=0.6)
s.windows(records, "west", [2, 5], kind="steel", rng_broken=0.6)
s.windows(director, "west", [1, 2, 4, 5], kind="steel", rng_broken=0.5)
s.windows(director, "north", [3, 4, 8, 9], kind="steel", rng_broken=0.5)
s.windows(confer, "north", [2, 3, 8, 9], kind="steel", rng_broken=0.5)
s.windows(offices, "east", [1, 2, 6, 7], kind="steel", rng_broken=0.6)
d.trim_windows(b, 8, 36, 18, 44, G, 11, tex=paint(P["granite_black"]), material="concreteShapes")
d.course(b, 8, 36, 18, 44, G, strip=P["granite_black"])
d.course(b, 8, 36, 18, 44, 12, strip=PANEL)
d.parapet(b, 8, 36, 18, 44, 13, tex=paint(PANEL))
for args in [(22, 19, 22, 26, "east"), (15, 27, 21, 27, "north"), (9, 36, 21, 36, "north"), (22, 37, 22, 43, "east")]:
    s.stud_wall(*args, paint(WHITE), y0=G)
# reception: the front desk, chairs; security: monitors and the gun safe; offices; records; the director's office
for x in range(13, 19):
    d.put_toward(b, x, G, 23, "concreteShapes:cubeHalf", "bottom", tex=paint(P["granite_black"]))
s.put(15, G + 1, 23, "decoComputerMonitor", 2)
s.face(15, G, 24, "officeChair01Black", "south")
for z in (20, 21, 22):
    s.back(9, G, z, "oldChair1Blue", "west")
s.back(21, G, 19, "plantHouseTallPottedWhite", "east")
s.back(9, G + 1, 25, "signMiscWarningQuarantine", "west")
desk(b, rng, 28, G, 22, "south", monitor=True)
desk(b, rng, 32, G, 22, "south", monitor=True)
for x in (24, 26, 32, 34):                                  # 1.7 wide at head height: clear of the door at x 29
    f.back_to(b, x, G + 2, 24, "tvSmallWall1x1", "north")
s.back(35, G, 19, "cntGunSafeArmyGreen", "east")
for x, z, o in [(25, 28, "south"), (29, 28, "south"), (33, 28, "south"), (25, 32, "north"), (29, 32, "north"), (33, 32, "north")]:
    desk(b, rng, x, G, z, o, monitor=rng.random() < 0.7)
for x in range(10, 21, 2):                                  # file cabinets in back-to-back rows
    for z, side in ((30, "south"), (31, "north"), (33, "south"), (34, "north")):
        s.face(x, G, z, "cntFileCabinetTallRandomLootHelper", side)
desk(b, rng, 15, G, 41, "south", monitor=True, name="cntDeskWoodRandomLootHelper")
s.back(9, G, 43, "cntBookcaseGoodRandomLootHelper", "west")
s.back(21, G, 43, "cntBookcaseGoodRandomLootHelper", "east")
s.place_case(18, G, 38, "cgStoryCaseLab")
for x in (26, 30, 34):                                      # the briefing room: rows of desks facing the screen
    for z in (39, 41):
        desk(b, rng, x, G, z, "south")
s.back(29, G + 1, 43, "tvLargeWall2x2", "north")
s.after_mouldings += [lambda: chair_rail(s, "director"), lambda: chair_rail(s, "reception"), lambda: chair_rail(s, "adminOffices")]

# ==== the containment block (east): basement, ground floor, upper floor, roof =======================================
s.shell(42, 34, 92, 65, 2, 7, {"all": P["concrete_wall"], "top": ROOF}, mat=C, inner=P["concrete_wall"])   # underground
s.shell(42, 18, 92, 41, 7, 17, {"all": PANEL, "top": ROOF}, mat=C, inner=WHITE)        # the south block, two storeys
s.shell(42, 41, 55, 74, 7, 12, {"all": PANEL, "top": ROOF}, mat=C, inner=WHITE)        # animal holding, BSL lab
s.shell(55, 41, 92, 74, 7, 17, {"all": PANEL, "top": ROOF}, mat=C, inner=WHITE)        # the aerosol hall
for z in range(18, 75):                                     # blue metal panels on the upper storey's outside
    for x in (42, 92):
        for y in range(13, 17):
            if b.name(x, y, z) == C:
                b.put(x, y, z, "steelShapes:cube", 0, paint(WHITE))
for x in range(42, 93):
    for z in (18, 74):
        for y in range(13, 17):
            if b.name(x, y, z) == C:
                b.put(x, y, z, "steelShapes:cube", 0, paint(WHITE))
s.shells.append(((42, 13, 18, 92, 16, 74), STUCCO, "steelShapes:cube"))
# ground floor
lobby = s.room("labLobby", "lobby", 58, 19, 71, 26, y=G, floor=EPOXY, wall=WHITE, crown=WHITE, group="GroupLabWorker")
airlock = s.room("airlock", "mantrap", 62, 28, 67, 30, y=G, floor=LINO, wall=P["grey"], quiet=True, fetch=False, lights=3)
suit = s.room("suitRoom", "storage", 58, 32, 71, 36, y=G, floor=LINO, wall=WHITE, crown=WHITE, group="GroupLabWorker", cap=2)
change = s.room("changeRooms", "storage", 43, 19, 56, 30, y=G, floor=P["tile1"], wall=WHITE, crown=WHITE,
                group="GroupLabWorker")
decon = s.room("decon", "bath", 43, 32, 56, 36, y=G, floor=P["tile1"], wall=WHITE, quiet=True, fetch=False)
corridor = s.room("labCorridor", "corridor", 43, 38, 91, 40, y=G, floor=EPOXY, wall=WHITE,
                  group="GroupLabWorker", cap=3)
autoclave = s.room("autoclave", "machine", 73, 19, 91, 36, y=G, floor=EPOXY, wall=WHITE, ceil=P["dark_grey"],
                   group="GroupLabWorker", zones=[(73, 19, 82, 36), (83, 19, 91, 36)])
animals = s.room("animalHolding", "storage", 43, 42, 54, 56, y=G, floor=EPOXY, wall=WHITE, crown=WHITE, group="GroupLabWorker")
bsl = s.room("bslLab", "lab", 43, 58, 54, 73, y=G, floor=EPOXY, wall=WHITE, crown=WHITE, group="GroupLabWorker")
hall = s.room("aerosolHall", "machine", 56, 42, 91, 73, y=G, h=9, floor=EPOXY, wall=P["grey"], ceil=P["dark_grey"],
              group="GroupLabWorker", lights=7,
              zones=[(56, 42, 65, 57), (56, 58, 65, 73), (81, 42, 91, 57), (81, 58, 91, 73), (66, 42, 80, 51), (66, 65, 80, 73)])
# upper floor (over the south part and the corridor)
gallery = s.room("gallery", "hall", 43, 37, 91, 40, y=UP, floor=LINO, wall=WHITE, crown=WHITE, group="GroupLabWorker")
control = s.room("controlRoom", "noc", 58, 19, 71, 35, y=UP, floor=P["carpet4"], wall=P["dark_grey"], crown=WHITE,
                 group="GroupLabWorker")
labOffices = s.room("labOffices", "office", 43, 19, 56, 35, y=UP, floor=P["carpet2"], wall=P["drywall_creme"],
                    crown=WHITE, group="GroupLabWorker")
servers = s.room("serverRoom", "server", 73, 19, 91, 35, y=UP, floor=P["tile6"], wall=WHITE, ceil=P["dark_grey"],
                 crown=WHITE, group="GroupLabWorker")
# basement
bcorr = s.room("serviceCorridor", "corridor", 60, 35, 91, 40, y=B, floor=P["grey"], wall=P["concrete_wall"],
               ceil=P["dark_grey"], group="GroupLabWorker", cap=3)
plant = s.room("plantRoom", "machine", 43, 35, 58, 50, y=B, floor=P["grey"], wall=P["concrete_wall"], ceil=P["dark_grey"],
               group="ZomUtilityWorker")
ante = s.room("coreAnteroom", "corridor", 60, 42, 91, 47, y=B, floor=P["grey"], wall=P["concrete_wall"],
              ceil=P["dark_grey"], group="GroupLabWorker", cap=3)
core = s.room("core", "lab", 64, 49, 88, 64, y=B, floor=EPOXY, wall=WHITE, ceil=P["dark_grey"], group="GroupLabWorker",
              loot=True, lights=4)

# Chamber B in the middle of the hall: a steel room on its own footings, broken open on its south side
b.fill(67, G, 53, 79, G + 5, 63, "steelShapes:cube", tex=paint(P["steel_wall"]))
b.clear(68, G, 54, 78, G + 4, 62)
b.mark_inside(68, G, 54, 78, G + 4, 62)
chamber = s.yard("chamberB", 68, 54, 78, 62, y=G, h=5, cap=7)
f.broken_wall(b, rng, "x", 53, 71, 74, G, h=3, wreck=None, wall_suffix=":cube")
for x, z, rot in ((69, 53, 0), (77, 53, 0), (70, 63, 0), (76, 63, 0), (67, 56, 1), (67, 60, 1), (79, 56, 1), (79, 60, 1)):
    b.put(x, G + 1, z, "cgLabChamberPort", rot)              # viewing ports through the chamber's steel, at eye height
fit("cgLabChamberHatch", 75, 50, 76, 51, G, "south")          # its hatch, blown out across the hall floor
for x in range(68, 79, 3):                                  # the chamber's spray nozzles and the floor drain grates
    d.put_toward(b, x, G + 4, 58, "steelShapes:pole", "top", tex=paint(P["rust"]))
# hall columns that carry the roof, every 8 cells, clear of the chamber
for x in (63, 71, 79, 87):
    for z in (49, 57, 65):
        if not (66 <= x <= 80 and 52 <= z <= 64):
            b.fill(x, G, z, x, 16, z, "concreteShapes:pillar100", tex=paint(WHITE))

# doors
for x in (64, 65):
    s.door(x, G, 18, "commercialGlassDoor")                 # the lab's front doors
s.door(57, G, 24, "commercialDoorV2Grey")                   # lobby -> change rooms
s.door(49, G, 31, "commercialDoorV2Grey")                   # change rooms -> decon
s.door(49, G, 37, "commercialDoorV2Grey")                   # decon -> corridor
s.door(64, G, 27, "ironDoorGrey")                           # lobby -> airlock
s.door(66, G, 31, "ironDoorGrey")                           # airlock -> suit room (offset, like real ones)
inner = s.door(64, G, 37, "ironDoorGrey")                   # suit room -> corridor: locked, a switch opens it
s.door(82, G, 37, "ironDoorGrey")                           # corridor -> autoclave room
s.door(48, G, 41, "ironDoorGrey")                           # corridor -> animal holding
s.door(48, G, 57, "ironDoorGrey")                           # animal holding -> BSL lab
for x in (73, 74):
    s.door(x, G, 41, "ironDoorGrey")                        # corridor -> aerosol hall
s.door(55, G, 50, "ironDoorGrey")                           # animal holding -> hall
s.door(64, UP, 36, "interiorHouseDoorWhite")                # gallery -> control room
s.door(50, UP, 36, "interiorHouseDoorWhite")                # gallery -> offices
s.door(82, UP, 36, "ironDoorGrey")                          # gallery -> server room
s.door(59, B, 38, "ironDoorGrey")                           # service corridor -> plant room
s.door(75, B, 41, "ironDoorGrey")                           # service corridor -> anteroom
core_door = s.door(76, B, 48, "ironDoorWhite")   # anteroom -> core
SWITCH_CORE = (43, B + 1, 44)
f.gated_door(b, core_door, SWITCH_CORE, "west", 1, "powerSwitch01")
s.gates[core_door] = SWITCH_CORE
SWITCH_OUT = (62, G + 1, 40)                                # in the corridor, by the suit room: the way back out
f.gated_door(b, inner, SWITCH_OUT, "north", 2, "powerSwitch01")
s.gates[inner] = SWITCH_OUT

# stairs: corridor -> gallery (east end), autoclave room -> basement
s.stairs(86, G, 40, "east", 5, rail="right")
s.stairs(90, B, 34, "south", 5, rail="right")

# viewing windows from the gallery into the hall, from the control room's corridor side
for x in range(57, 91):
    if x % 4 and (x, 41) not in ((73, 41), (74, 41)):
        for y in (UP + 1, UP + 2):
            if b.name(x, y, 41) == C:
                s.pane(x, y, 41, kind="bulletproof")
s.windows(lobby, "south", [1, 2, 3, 10, 11, 12], kind="clear", rng_broken=0.6)
s.windows(labOffices, "south", [2, 3, 6, 7, 10, 11], kind="steel", rng_broken=0.6)
s.windows(control, "south", [2, 3, 10, 11], kind="steel", rng_broken=0.6)
s.windows(servers, "east", [3, 4, 11, 12], rows=(2,), kind="steel", rng_broken=0.5)
s.windows(labOffices, "west", [3, 4, 10, 11], kind="steel", rng_broken=0.6)
s.windows(hall, "east", [4, 5, 12, 13, 20, 21, 27, 28], rows=(6, 7), kind="block", rng_broken=0.6)
d.trim_windows(b, 42, 92, 18, 74, G, 16, ("south", "west"), material="steelShapes", tex=paint(15))
d.course(b, 42, 92, 18, 74, G, strip=15)
d.course(b, 42, 92, 18, 74, 12, strip=15)
d.parapet(b, 42, 92, 18, 41, 18, tex=paint(15))             # each roof gets its own parapet, at its own height
d.parapet(b, 55, 92, 41, 74, 18, tex=paint(15))
d.parapet(b, 42, 55, 41, 74, 13, tex=paint(15))
for args in [(57, 19, 57, 30, "east"), (72, 19, 72, 36, "west"), (43, 31, 56, 31, "north"), (43, 57, 54, 57, "north")]:
    s.stud_wall(*args, paint(WHITE), y0=G)
for args in [(57, 19, 57, 35, "east"), (72, 19, 72, 35, "west")]:
    s.stud_wall(*args, paint(WHITE), y0=UP)

# ---- furnishing: lobby, change rooms, decon ------------------------------------------------------------------------
for x in range(62, 68):
    d.put_toward(b, x, G, 24, "concreteShapes:cubeHalf", "bottom", tex=paint(P["granite_black"]))
s.put(64, G + 1, 24, "decoComputerMonitor", 2)
s.face(64, G, 25, "officeChair01Black", "south")
for z in (20, 21):
    s.back(58, G, z, "oldChair1Blue", "west")
s.back(71, G, 19, "plantHouseTallPottedWhite", "east")
s.back(58, G + 1, 26, "signMiscQuarantineArea", "west")
for z in range(20, 30):                                     # lockers down both walls and a bench row
    if z != 24:
        s.back(43, G, z, "cntLockersTallRandomLootHelper", "west")
for x in range(45, 56, 2):
    s.back(x, G, 19, "cntLockersShortRandomLootHelper", "south")
for x in (44, 47, 52, 55):                                  # decon showers along both walls, clear of the doors
    fit("cgLabDeconShower", x, 32, x, 32, G, "south")
    fit("cgLabDeconShower", x, 36, x, 36, G, "north")
s.back(71, G, 33, "cntLockersTallRandomLootHelper", "east")
for x in (59, 60, 61):
    s.back(x, G, 36, "cntLootCrateLabEquipment", "north")

# ---- autoclave and wash room, animal holding, the BSL lab -------------------------------------------------------
for x in range(74, 82, 3):                                  # autoclaves along the south wall
    fit("cgLabAutoclave", x, 19, x + 1, 21, G, "south")
for z in (26, 29, 32):
    s.back(73, G, z, "utilitySink", "west")
for x, z in [(78, 30), (80, 30), (84, 26)]:
    s.put(x, G, z, "cntMedicLootPileA" if x % 2 else "cntChemPileMedium", rng.randrange(4))
s.back(91, G, 20, "cntCollapsedChemistryStation", "east")
for z in range(43, 56, 2):                                  # cage racks: chain-link pens along the west wall
    s.back(43, G, z, "cntLootCrateLabEquipment" if z % 4 == 1 else "palletEmpty", "west")
fence(s, [(46, 42), (46, 56)], y=G, gates=[(46, 49)])
for x in (44, 45, 49):
    s.put(x, G, 47, rng.choice(["rubbishDecor05", "bloodDecor01", "goreBlockHumanCorpse"]) if x != 49 else "cntTrashPile03", 0)
for x in (44, 46, 51, 53):                                  # lab benches with fume hoods (chemistry stations)
    s.back(x, G, 73, "cntChemistryStationBustedRandomLootHelper", "north")
for x in range(47, 53):
    d.put_toward(b, x, G, 65, "steelShapes:cubeHalf", "bottom", tex=paint(P["metal_plate"]))
s.put(49, G + 1, 65, "decoComputerMonitorKeyboardMouse", 0)
fit("cgLabFreezer", 54, 60, 54, 60, G, "east")
for z in (59, 65, 69):                                      # biosafety cabinets down the west wall
    fit("cgLabBioCabinet", 43, z, 43, z + 1, G, "west")
s.back(43, G + 1, 62, "cntMedicineCabinetClosedRandomLootHelper", "west")

# ---- the aerosol hall: the chamber's console, cylinders, carts; the corridor's things ----------------------------
for x in range(66, 82, 2):
    s.back(x, G, 42, "decoServerRackGrey" if x % 4 else "electricalBox02", "south")
for z in range(44, 72, 3):
    s.back(91, G, z, "cntBarrelWhiteQuadA" if z % 2 else "cntChemPileLarge", "east")
for x, z in [(60, 62), (84, 46), (60, 45), (86, 70)]:
    s.put(x, G, z, "cntLootCrateLabEquipment", rng.randrange(4))
for x in (45, 55, 67, 79):
    s.back(x, G, 40, "cntWaterCoolerFull" if x == 45 else "cntTrashPile01", "north")

# ---- upstairs: control room, offices, server room, gallery ------------------------------------------------------
for x in (60, 63, 66, 69):
    desk(b, rng, x, UP, 33, "south", monitor=True)
for x in (60, 66):
    s.back(x, UP + 1, 35, "tvLargeWall2x2", "north")
for x, z, o in [(45, 22, "south"), (49, 22, "south"), (53, 22, "south"), (45, 28, "north"), (49, 28, "north"), (53, 28, "north")]:
    desk(b, rng, x, UP, z, o, monitor=rng.random() < 0.7)
for z in range(20, 34, 2):
    s.back(43, UP, z, "cntFileCabinetTallRandomLootHelper", "west")
for z in (22, 26, 30):
    for x in range(75, 90):
        if x % 4 != 0:
            s.face(x, UP, z, rng.choice(["decoServerRackGrey", "decoServerRackWhite"]), "south" if z != 26 else "north")
for x in (58, 70, 76, 88):                                  # water coolers along the gallery's back wall
    s.back(x, UP, 37, "cntWaterCoolerBottle", "south")

# ---- the basement: plant room, the core ------------------------------------------------------------------------------
for z in (36, 40, 46):
    s.back(58, B, z, "cntCollapsedGeneratorbank", "east")
for x in (45, 47, 49):
    s.back(x, B, 50, "cntCollapsedBatterybank", "north")
for z in (37, 39):
    s.back(43, B, z, "electricalBox01", "west")
s.back(43, B + 1, 47, "breakerBoxWallClosed", "west")
s.back(50, B, 35, "cntRollingToolBoxRandomLootHelperRed", "south")
# the core: rows of freezers, Freezer 4 among them (the objective), Dr. Quill's case
s.place_objective(70, B, 64, "cgStoryStrainFreezer", "north")
# The rest were emptied and left open. Only one shut freezer here and one in the BSL lab hold loot: the seven steel
# fridges they replace were random helpers, 35% of them a lootable fridge (2.45 a placement).
for x in (64, 66, 68, 72, 74, 76):
    fit("cgLabFreezer" if x == 74 else "cgLabFreezerAjar", x, 64, x, 64, B, "north")
for x in range(64, 78, 2):
    fit("cgLabFreezerAjar", x, 58, x, 58, B, "south")
s.place_case(84, B, 63, "cgStoryCaseCore")
s.stash(core, [(x, B, z) for x, z in [(88, 64), (88, 63), (87, 64), (86, 64), (88, 49), (87, 49), (86, 49), (88, 50),
                                      (88, 51), (88, 52), (85, 64), (84, 64), (64, 49), (65, 49), (66, 49), (64, 50),
                                      (64, 51)]])

# ---- the roof: the filter house, filter bank 3's empty bay, the exhaust stack ---------------------------------------
s.shell(74, 60, 91, 73, 18, 22, {"all": STUCCO, "top": P["metal_roof"]}, mat="steelShapes:cube", inner=P["steel_wall"])
filt = s.room("filterHouse", "machine", 75, 61, 90, 72, y=19, h=3, floor=P["grey"], wall=P["steel_wall"],
              ceil=P["steel_wall"], group="GroupLabWorker", cap=2, lights=4)
for bank, x0 in enumerate((76, 80, 84, 88)):
    for z in range(63, 71, 2):                              # filter bank 3 (x 84) out for service: open, filters out
        fit("cgLabFilterBankOpen" if bank == 2 else "cgLabFilterBank", x0, z, x0, z + 1, 19, "west")
s.door(82, 19, 60, "ironDoorGrey")
s.ladder(90, UP, 34, 17, "east")                            # roof hatch from the server room
for y in range(G, 44):                                      # the exhaust stack, on its own footing beside the hall
    for x, z in [(86, 76), (87, 76), (86, 77), (87, 77)]:
        if b.inb(x, y, z):
            b.put(x, y, z, "steelShapes:cube", 0, paint(P["white"] if y < 40 else P["red"]))
for y in range(18, 23):
    b.put(87, y, 75, "steelShapes:cube", 0, paint(P["steel_wall"]))
s.yard("roof", 44, 20, 72, 72, y=18, cap=2)
roof_cover(s, 9, 19, 35, 43, paint(ROOF))
roof_cover(s, 43, 19, 91, 73, paint(ROOF))
s.facade((42, 2, 18, 92, 17, 41), plinth=False, cornice=False, pilasters=6, parapet=False, accent=PANEL)
s.facade((55, 2, 41, 92, 17, 74), plinth=False, cornice=False, pilasters=6, parapet=False, accent=PANEL)
s.facade((8, 2, 18, 36, 12, 44), plinth=False, cornice=False, pilasters=5, parapet=False, accent=100)
for x, z, side in [(60, 40, "south"), (80, 40, "south"), (91, 50, "east"), (56, 66, "west"), (70, 41, "north"),
                   (88, 39, "south"), (43, 39, "west"), (91, 30, "east")]:
    s.back(x, G + 1, z, rng.choice(["signMiscWarningQuarantine", "signMiscQuarantineArea", "signMiscDoNotEnter"]), side)

# ==== the campus: fence, gate, guard post, generator yard, cars ==================================================
for x in range(45, 55):
    for z in range(0, 18):
        b.put(x, G - 1, z, "terrAsphalt")
for x in range(37, 42):
    for z in range(26, 34):
        b.put(x, G - 1, z, "terrAsphalt")
fence(s, [(3, 12), (96, 12), (96, 96), (3, 96), (3, 12)], y=G, hand="left", openings=[(x, 12) for x in range(46, 54)])
s.shell(56, 5, 60, 10, G - 1, 11, {"all": PANEL, "top": ROOF}, mat=C, inner=WHITE)
guard = s.room("guardPost", "booth", 57, 6, 59, 9, y=G, h=3, floor=LINO, wall=WHITE, cap=1, group="GroupZomSoldier", lights=2)
s.door(56, G, 8, "commercialDoorV2Grey")
s.windows(guard, "north", [0, 1, 2], rows=(1,), kind="clear", rng_broken=0.7)
s.windows(guard, "west", [0, 3], rows=(1,), kind="clear", rng_broken=0.7)
s.put(42, G, 6, "cntArmyTruckRandomLootHelper", 0)
# The alley between the buildings is 5 wide and the cars 4.4 and 5.9 long, so they stand along it. One block each, the
# model centred on the block's south-west corner: x 38.8-41.2, clear of both walls (the game levels a car on whatever is
# under it, a window sill too), of the walk past them and of the offices' side door at z 30.
b.put(40, G, 34, "cgCarPickup", 0)
b.put(40, G, 24, "cgCarHatch", 0)
under_cars = {(x, z) for x in range(38, 42) for z in (*range(21, 27), *range(31, 37))}
for z0 in (52, 60, 68):                                     # the generator yard: three gensets, Generator 2 burnt out
    b.fill(12, G, z0, 18, G + 2, z0 + 4, M + "cube", tex=paint(P["white"] if z0 != 60 else P["dark_grey"], top=P["metal_plate"]))
    b.fill(17, G + 3, z0 + 2, 17, G + 6, z0 + 2, "steelShapes:pole", tex=paint(P["rust"]))
for z in range(52, 72, 4):
    s.put(24, G, z, "cntBarrelGasQuadA", 0)
s.put(30, G, 56, "utilityTransformer", 0)
s.road_exit(46, 0, w=8)
sign(s, "calder ridge", 12, G + 3, 17, facing="south", board=False, ink=P["white"])
s.yard("gate", 40, 2, 62, 16, y=G, cap=4, group="GroupZomSoldier")
s.yard("campus", 38, 46, 41, 94, y=G, cap=3)
s.yard("generatorYard", 8, 48, 34, 92, y=G, cap=4)

cells = [(x, z) for x in range(4, 96) for z in range(13, 96) if b.is_air(x, G, z) and b.name(x, G - 1, z).startswith("terr")
         and not b.inside[z, G, x] and (x, z) not in under_cars]
f.scatter(b, rng, cells, G, 60, f.FLOOR_JUNK)
f.scatter(b, rng, cells, G, 10, f.FLOOR_RUBBLE)
f.scatter(b, rng, cells, G, 8, f.LOOSE_LOOT)

s.route = ["gate", "guardPost", "reception", "security", "adminOffices", "records", "director", "conference", "campus",
           "generatorYard", "labLobby", "changeRooms", "decon", "labCorridor", "animalHolding", "bslLab", "aerosolHall",
           "chamberB", "gallery", "controlRoom", "labOffices", "serverRoom", "filterHouse", "roof", "autoclave",
           "serviceCorridor", "plantRoom", "coreAnteroom", "core"]
if __name__ == "__main__":
    s.finish()
