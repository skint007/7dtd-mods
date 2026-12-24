"""Calder Ridge Field Clinic (tier 2): cg_story_clinic.

What the real thing is: when an outbreak overruns the hospitals, the county opens field clinics in whatever stands
empty near the people who need them. This one took over an old grange hall out in the country: a long one-storey
wooden hall with a gabled roof, a kitchen-sized office at the back and a fenced yard behind. Out front the medics put
up triage tents (intake and decontamination) and parked their van under a lean-to carport. The hall itself became a
ward: the waiting room where people queued, a nurse station, rows of beds, an exam room, a pharmacy and the doctor's
office. When the dead started getting up they carried them out to the tool shed in the back yard and locked it.

Route: the triage tents in the yard -> front doors into the waiting room -> nurse station -> the ward (the big fight,
patients on the beds) -> through a wall smashed open into the pharmacy -> the doctor's office (the case files in the
green cabinet: the objective; the key box on the wall opens the shed) -> back yard -> the shed (the loot room, its
dead waiting). Side trips: the exam room off the nurse station (a dead end), the carport and the van. The way out is
back through the hall.
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from story import GROUND, P, StorySite, chair_rail, f, piece  # noqa: E402
from otm import C, W, M, d, fence, paint, sign      # noqa: E402

s = StorySite("cg_story_clinic", "Calder Ridge Field Clinic", 2, (46, 20, 50), theme="cgStoryClinic", zoning="Residential")
b = s.b
rng = random.Random("cg_story_clinic")
G = GROUND
SIDING, TRIM, ROOF = 21, 12, 66        # white siding, black wood trim, asphalt shingles
DRY, FLOOR = P["drywall_creme"], P["tile1"]

# ---- the hall: x 10..35, z 22..39; floor slab y 2, walls y 3..6, ceiling slab y 7, gabled roof above -----------
s.shell(10, 22, 35, 39, 2, 7, {"all": SIDING, "top": ROOF}, mat=W + "cube", inner=DRY)
b.fill(10, 2, 22, 35, 2, 39, C, tex=paint(P["concrete"]))             # foundation slab

wait = s.room("waiting", "waiting", 11, 23, 19, 29, floor=P["tile4"], wall=DRY, ceil=P["drop_ceiling"],
              crown=P["white"], group="GroupHospital", cap=2)
nurse = s.room("nurseStation", "clinic", 21, 23, 27, 29, floor=FLOOR, wall=P["white"], ceil=P["drop_ceiling"],
               crown=P["white"], group="GroupHospital", cap=2)
exam = s.room("exam", "clinic", 29, 23, 34, 29, floor=FLOOR, wall=P["white"], ceil=P["drop_ceiling"],
              crown=P["white"], group="GroupHospital", cap=2)
ward = s.room("ward", "ward", 11, 31, 26, 38, floor=P["tile2"], wall=P["white"], ceil=P["drop_ceiling"],
              crown=P["white"], group="GroupHospital", zones=[(11, 31, 18, 38), (19, 31, 26, 38)])
pharm = s.room("pharmacy", "store", 28, 31, 34, 33, floor=FLOOR, wall=P["white"], ceil=P["drop_ceiling"],
               crown=P["white"], group="GroupHospital", cap=1)
office = s.room("office", "office", 28, 35, 34, 38, floor=P["polished_wood"], wall=P["wainscot_oak"],
                ceil=P["drywall_ceiling"], crown=P["crown_oak"], group="GroupHospital", cap=1)

# ---- doors and openings ------------------------------------------------------------------------------------------
s.door(15, G, 22, "exteriorHouseDoorWhite")                 # front doors (merged into a double at finish)
s.door(16, G, 22, "exteriorHouseDoorWhite")
s.entry = (15, G, 19)
s.door(20, G, 26, "interiorHouseDoorWhite")                 # waiting -> nurse station
s.opening(23, 30, 25, 30, G, h=3)                           # nurse station -> ward: a wide opening
s.door(28, G, 26, "interiorHouseDoorWhite")                 # nurse station -> exam room
s.smash(27, G, 32, w=1, along="z")                          # ward -> pharmacy: knocked through
s.door(31, G, 34, "interiorHouseDoorWhite")                 # pharmacy -> office
s.door(31, G, 39, "exteriorHouseDoorWhite")                 # office -> back yard

# ---- windows -------------------------------------------------------------------------------------------------------
s.windows(wait, "south", [1, 2, 6, 7], kind="glass", rng_broken=0.7)
s.windows(wait, "west", [1, 2, 4, 5], kind="glass", rng_broken=0.7)
s.windows(nurse, "south", [2, 4], kind="glass", rng_broken=0.4)
s.windows(exam, "south", [2, 3], kind="glass", rng_broken=0.4)
s.windows(exam, "east", [2, 4], kind="glass", rng_broken=0.4)
s.windows(ward, "west", [1, 2, 5, 6], kind="glass", rng_broken=0.7)
s.windows(ward, "north", [1, 4, 7, 10, 13], rows=(2,), kind="glass", rng_broken=0.6)
s.windows(office, "east", [1, 2], kind="glass", rng_broken=0.3)
s.windows(pharm, "east", [1], rows=(2,), kind="glass", rng_broken=0.0)
# stud walls between the rooms the medics partitioned off; the hall's old timber joists over the ward
s.stud_wall(20, 23, 20, 29, "east", paint(P["white"]))
s.stud_wall(28, 23, 28, 29, "east", paint(P["white"]))
s.stud_wall(28, 34, 34, 34, "north", paint(P["white"]))
s.stud_wall(11, 30, 19, 30, "north", paint(P["white"]))
s.stud_wall(29, 30, 34, 30, "north", paint(P["white"]))
s.stud_wall(27, 33, 27, 38, "east", paint(P["white"]))
s.after_mouldings += [lambda: chair_rail(s, "waiting"), lambda: chair_rail(s, "office"), lambda: chair_rail(s, "nurseStation"),
                      lambda: s.joists(ward, 2, paint(P["oak"]), along="z")]
s.broken_tiles(ward, 7, paint(P["tile2"]))
s.broken_tiles(nurse, 3, paint(FLOOR))
# viewing panes: the nurse station watches the ward and the exam room
for x in (21, 22, 26):
    s.pane(x, G + 1, 30, kind="wood", broken=0.5)
s.pane(28, G + 1, 24, kind="wood", broken=0.5)
for z in (24, 28):                                          # reception windows from the waiting room
    s.pane(20, G + 1, z, kind="wood", broken=0.5)
d.trim_windows(b, 10, 35, 22, 39, G, 6, tex=paint(TRIM))

# ---- waiting room: chairs in rows facing the intake counter, a water cooler, a wheelchair -------------------------
for x in range(12, 18):                                     # intake counter across the north end
    if x != 15:
        d.put_toward(b, x, G, 27, "woodShapes:cubeHalf", "bottom", tex=paint(P["oak"]))
s.put(13, G + 1, 27, "decoComputerMonitor", 2)
s.face(13, G, 28, "officeChair01Black", "south")
s.face(17, G, 28, "officeChair01Black", "south")
for x in (12, 13, 14, 16, 17):                              # a row of chairs facing the counter, legroom between
    if rng.random() < 0.85:
        s.face(x, G, 25, "chairWood01", "north")
for z in (23, 24):                                          # and along the east wall
    s.back(19, G, z, "chairWood01", "east")
s.back(11, G, 26, "cntWaterCoolerFull", "west")
s.put(11, G, 23, "wheelchairBlue", 1)
s.back(19, G + 1, 28, "signMiscQuarantineArea", "east")

# ---- nurse station: an L counter, charts, the medicine cupboard --------------------------------------------------
for x in range(21, 25):
    d.put_toward(b, x, G, 27, "woodShapes:cubeHalf", "bottom", tex=paint(P["white"]))
d.put_toward(b, 24, G, 28, "woodShapes:cubeHalf", "bottom", tex=paint(P["white"]))
s.put(22, G + 1, 27, "decoComputerMonitor", 0)
s.face(22, G, 28, "officeChair01Black", "south")
s.back(21, G, 29, "cntFileCabinetTallRandomLootHelper", "north")
s.back(27, G, 29, "cntFileCabinetShortRandomLootHelper", "north")
s.back(27, G + 1, 24, "cntMedicineCabinetClosedRandomLootHelper", "east")
s.back(27, G, 24, "utilitySink", "east")
s.put(25, G, 24, "gurneyBed", 0)
s.put(22, G, 24, "standIV", 0)
s.place_case(21, G, 25, "cgStoryCaseClinic")       # Dr. Okafor's case, left at the nurse station

# ---- the ward: beds head to the wall in two rows, curtains between, IV stands --------------------------------------
for x in (12, 15, 18, 21, 24):
    s.back(x, G, 38, "hospitalBed", "north")
    s.put(x - 1, G, 37, "standIV", 0) if rng.random() < 0.6 and x > 12 else None
    if x < 24:
        s.back(x + 2, G, 38, "screenCurtainDividerWhite", "north")
for x in (12, 15, 18):
    s.back(x, G, 31, "hospitalBed", "south")
    s.put(x + 1, G, 31, "standIV", 0) if rng.random() < 0.5 else None
for x, z in [(13, 35), (20, 34), (24, 35), (17, 33)]:
    s.lay(x, G, z, rng.choice(["bodyBagBlack", "bodyBagYellow", "bodyBagBlackFlies"]))
s.back(11, G, 34, "cntMedicLootPileA", "west")
s.back(26, G, 37, "cntMedicineCabinetClosedRandomLootHelper", "east")

# ---- exam room: the table in the middle, x-ray light box, sink, the doctor's stool -------------------------------
s.put(31, G, 26, "gurneyBed", 1)
s.back(34, G, 24, "utilitySink", "east")
s.back(34, G + 1, 24, "cntMedicineCabinetClosedRandomLootHelper", "east")
s.back(29, G + 1, 28, "lightDisplayXRayFull", "west")
s.back(34, G, 29, "cntFileCabinetShortRandomLootHelper", "east")
s.put(32, G, 24, "standIV", 0)
s.fit("cgLabBioCabinet", 31, 29, 32, 29, G, "north")        # where they opened the swabs

# ---- pharmacy: pill cases on the walls, stock on the floor -------------------------------------------------------
for x in (29, 30, 32, 33):
    s.back(x, G + 1, 31, "cntPillCaseRandomLootHelper", "south")
for x in (29, 33):
    s.back(x, G, 33, "cntMedicLootPileA", "north")
s.back(34, G, 31, "cntCardboardBox", "east")
s.fit("cgLabFreezerAjar", 34, 33, 34, 33, G, "east")        # the vaccine freezer, standing open: it warmed up long ago

# ---- office: desk facing the door, the records cabinet (objective), the key box for the shed ----------------------
f.desk(b, rng, 30, G, 37, "south", monitor=True, name="cntDeskWoodRandomLootHelper")
s.place_objective(28, G, 36, "cgStoryClinicRecords", "west")
s.back(28, G, 38, "cntBookcasePoorRandomLootHelper", "west")
s.back(34, G, 38, "plantHousePottedWhite", "east")

# ---- roof: the eaves sit on the wall tops, the attic under it counts as inside -------------------------------------
for x in range(10, 36):
    for z in range(22, 40):
        if x in (10, 35) or z in (22, 39):
            b.put(x, 7, z, "air")
top = d.gable_roof(b, 9, 36, 21, 40, 7, ridge="x", pitch="low", tex=paint(ROOF), ends=W + "cube", ends_tex=paint(SIDING))
# the ceiling under the open roof space is a half-thick board ceiling, not a slab
for x in range(11, 35):
    for z in range(23, 39):
        if b.name(x, 7, z) == W + "cube":
            d.put_toward(b, x, 7, z, W + "cubeHalf", "bottom", tex=paint(DRY))
d.course(b, 10, 35, 22, 39, G, strip=TRIM)                           # a plinth board round the foot of the walls
s.chimney(10, 35, G, top + 1, tex=paint(P["brick_decayed"]))        # the old hall's stove chimney, on the west wall
s.downpipes(10, 22, 35, 39, G, 6, tex=paint(TRIM))
# the porch: a canopy on posts over the front doors, a step-free concrete pad
b.fill(13, 2, 18, 18, 2, 21, C, tex=paint(P["concrete"]))
for x in (13, 18):
    b.fill(x, G, 18, x, 5, 18, "woodShapes:pillar50", tex=paint(TRIM))
for x in range(12, 20):
    for z in range(18, 22):
        d.put_toward(b, x, 6, z, W + "plate", "bottom", tex=paint(ROOF))
for z in (19, 20, 21):
    d.put_toward(b, 13, G, z, W + "railing", "west", tex=paint(TRIM))
    d.put_toward(b, 18, G, z, W + "railing", "east", tex=paint(TRIM))

# ---- the back yard and the shed ----------------------------------------------------------------------------------
s.shell(14, 42, 21, 47, 2, 6, {"all": 125, "top": ROOF}, mat=W + "cube", inner=P["plywood"])
b.fill(14, 2, 42, 21, 2, 47, C, tex=paint(P["concrete"]))
shed = s.room("shed", "storage", 15, 43, 20, 46, h=3, floor=P["concrete"], wall=P["plywood"], ceil=P["plywood"],
              group="GroupHospital", loot=True, lights=3, dress=0.6)
shed_door = s.door(17, G, 42, "oldWoodDoor")
d.gable_roof(b, 13, 22, 41, 48, 7, ridge="x", pitch="low", tex=paint(ROOF), ends=W + "cube", ends_tex=paint(125))
s.put(16, G + 1, 41, "signMiscDoNotEnter", 2)
KEYBOX = (33, G + 1, 35)
f.gated_door(b, shed_door, KEYBOX, "south", 1, "keyRackBoxMetal01")
s.gates[shed_door] = KEYBOX
for x, z in [(15, 46), (16, 46), (20, 43), (19, 46)]:
    s.lay(x, G, z, rng.choice(["bodyBagPile", "bodyBagPair", "bodyBagPairMixed", "bodyBagYellowFlies"]))
s.stash(shed, [(x, G, z) for x, z in [(20, 46), (20, 45), (15, 43), (15, 44), (18, 46), (17, 46), (20, 44)]])
fence(s, [(10, 40), (10, 48), (35, 48), (35, 40)])
s.put(25, G, 44, "cntTrashPile05", 0)
s.put(30, G, 46, "cntBarrelGasSingle00", 1)

# ---- the carport on the east wall, with the clinic's van --------------------------------------------------------
for z in (24, 28, 32, 35):
    b.fill(43, G, z, 43, 6, z, "woodShapes:pillar50", tex=paint(TRIM))
for x in range(36, 44):
    for z in range(23, 37):
        d.put_toward(b, x, 7, z, M + "plate", "bottom", tex=paint(P["metal_roof"]))
b.fill(36, 2, 23, 43, 2, 36, "terrGravel")
b.put(39, G, 30, "cgCarVan", 2)

# ---- the front yard: triage tents either side of the path, sandbags, a sign -------------------------------------
b.fill(14, 2, 0, 18, 2, 21, "terrGravel")                    # the path to the doors
medic = piece("roadside_checkpoint_04", (10, 2, 2, 26, 6, 16), "tent_medic", keep=("tentBiohazard",),
              rename={"WallWindow": "Wall"})
white = piece("roadside_checkpoint_04", (2, 2, 19, 13, 6, 31), "tent_white", keep=("tentBiohazard",))
print("medic tent", b.stamp(medic, 0, G, 2, turns=2))
print("white tent", b.stamp(white, 28, G, 4, turns=1))
for x in (13, 19):
    s.put(x, G, 10, "sandbagStraight01", 0)
# the clinic's name on a board along the front of the porch canopy
b.fill(13, 7, 18, 18, 7, 18, W + "cube", tex=paint(P["white"]))
sign(s, "clinic", 13, 7, 17, facing="south", board=False, ink=P["red"])
# the decontamination line: two shower panels on the hall's front wall, by the white tent, on a washed-down pad
b.fill(26, 2, 19, 30, 2, 21, C, tex=paint(P["concrete"]))
for x in (27, 29):
    s.fit("cgLabDeconShower", x, 21, x, 21, G, "north")
s.road_exit(15, 0)
s.lot_junk(28)

s.yard("medicTent", 2, 5, 14, 15, cap=3)
s.yard("whiteTent", 28, 7, 36, 15, cap=3)
s.yard("backYard", 23, 40, 34, 47, cap=2)
s.route = ["medicTent", "whiteTent", "waiting", "nurseStation", "ward", "pharmacy", "office", "backYard", "shed"]
if __name__ == "__main__":
    s.finish()
