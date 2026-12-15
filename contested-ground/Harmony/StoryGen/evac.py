"""Evacuation Point C (tier 4): cg_story_evac.

What the real thing is: when the county evacuated round the lab, the Guard set up evacuation points in school gyms
out in the country: big roofs, toilets and showers, parking for the buses. This one is a rural high school's gym
block: a two-storey front wing (lobby with the trophy cases, concession stand and restrooms downstairs; coaches'
offices and a press box over the court upstairs), the gym itself with a running track on a mezzanine along one side,
and the locker rooms and equipment room at the back. The court is full of bedrolls in rows; the Guard ran things from
the athletic director's office upstairs and kept their supplies in the storeroom beside it. Out front: the bus loop
with the buses that never left, a sandbagged checkpoint and a decontamination tent.

Route: the checkpoint and the bus loop -> lobby -> the gym floor (the big fight among the bedrolls) -> under the
running track -> the locker rooms and the equipment room behind the court (dead ends) -> the stair at the court's
east end up to the running track -> the command post (the lab's hard drives in the equipment case: the objective;
Dr. Brandt's case; the key box for the storeroom) -> the press box -> the coach's office -> the storeroom (the loot
room, its door locked until the key box is used).
"""
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from story import GROUND, P, StorySite, chair_rail, f, piece  # noqa: E402
from otm import BRICK, C, M, W, d, fence, paint, sign           # noqa: E402

s = StorySite("cg_story_evac", "Evacuation Point C", 4, (60, 24, 60), theme="cgStoryEvac", zoning="Commercial")
b = s.b
rng = random.Random("cg_story_evac")
G, UP = GROUND, 8
BRICKP, STUCCO, ROOF = 65, 48, P["tarpaper"]        # brown brick, cream stucco band, tar paper
WHITE, LINO = P["white"], P["tile_industrial"]

# ---- the block: x 10..49, z 24..55 --------------------------------------------------------------------------------
s.shell(10, 24, 49, 31, 2, 12, {"all": BRICKP, "top": ROOF}, mat=BRICK, inner=WHITE)          # front wing
s.shell(10, 31, 49, 48, 2, 12, {"all": BRICKP, "top": ROOF}, mat=BRICK, inner=WHITE)          # gym
s.shell(10, 48, 49, 55, 2, 7, {"all": BRICKP, "top": ROOF}, mat=BRICK, inner=WHITE)           # back wing
b.fill(10, 2, 24, 49, 2, 55, C, tex=paint(P["concrete"]))

lobby = s.room("lobby", "lobby", 24, 25, 35, 30, floor=P["tile5"], wall=P["painted_brick"], crown=WHITE, cap=2)
concession = s.room("concession", "kitchen", 18, 25, 22, 30, floor=P["tile4"], wall=WHITE, crown=WHITE, cap=1)
ticket = s.room("ticketOffice", "office", 37, 25, 41, 30, floor=LINO, wall=WHITE, crown=WHITE, cap=1)
restA = s.room("restroomWest", "bath", 11, 25, 16, 30, floor=P["tile1"], wall=WHITE, quiet=True, fetch=False)
restB = s.room("restroomEast", "bath", 43, 25, 48, 30, floor=P["tile1"], wall=WHITE, quiet=True, fetch=False)
gym = s.room("gym", "hall", 11, 32, 48, 47, h=9, floor=P["polished_wood"], wall=P["painted_brick"], ceil=P["dark_grey"],
             zones=[(11, 40, 23, 47), (24, 40, 35, 47), (36, 40, 48, 47), (11, 32, 29, 39), (30, 32, 48, 39)],
             lights=6)
lockW = s.room("lockerWest", "storage", 11, 49, 22, 54, floor=P["tile1"], wall=WHITE, crown=WHITE)
equip = s.room("equipment", "storage", 24, 49, 35, 54, floor=P["grey"], wall=P["concrete_wall"], ceil=P["dark_grey"])
lockE = s.room("lockerEast", "storage", 37, 49, 48, 54, floor=P["tile1"], wall=WHITE, crown=WHITE)
command = s.room("commandPost", "office", 11, 25, 22, 30, y=UP, floor=P["carpet2"], wall=P["drywall_creme"], crown=WHITE,
                 group="GroupZomSoldier")
press = s.room("pressBox", "office", 24, 25, 35, 30, y=UP, floor=P["carpet3"], wall=P["drywall_creme"], crown=WHITE,
               group="GroupZomSoldier")
coach = s.room("coachOffice", "office", 37, 25, 41, 30, y=UP, floor=P["carpet4"], wall=P["wainscot_oak"], crown=WHITE,
               cap=1, group="GroupZomSoldier")
cage = s.room("storeroom", "storage", 43, 25, 48, 30, y=UP, floor=P["grey"], wall=P["concrete_wall"], loot=True,
              group="GroupZomSoldier")

# the running track: a mezzanine along the gym's south side, on columns that also carry the roof
b.fill(11, 7, 32, 48, 7, 39, C, tex=paint(P["dark_grey"], top=P["red"], bottom=P["dark_grey"]))
b.clear(11, UP, 32, 48, 11, 39)
COLS = [(x, 39) for x in (15, 21, 27, 33, 39, 45)]
for x, z in COLS:
    b.fill(x, G, z, x, 11, z, "concreteShapes:pillar100", tex=paint(P["white"]))
track = s.room("runningTrack", "hall", 11, 32, 48, 38, y=UP, h=4, floor=P["red"], wall=P["painted_brick"],
               ceil=P["dark_grey"], lights=0, dress=0.4, group="GroupZomSoldier",
               zones=[(11, 32, 29, 38), (30, 32, 48, 38)])
b.clear(11, UP, 39, 48, 11, 39)
for x in range(11, 49):                                     # a rail along the track's open edge
    if (x, 39) not in COLS and x != 48:
        b.put(x, UP, 39, f.RAIL_ONLY, 2)

# ---- doors -------------------------------------------------------------------------------------------------------
for x in (29, 30):
    s.door(x, G, 24, "commercialDoorV2Grey")                # front doors
    s.door(x, G, 31, "commercialDoorV2Grey")                # lobby -> gym
s.entry = (29, G, 20)
s.door(23, G, 27, "interiorHouseDoorWhite")                 # lobby -> concession
s.door(36, G, 27, "interiorHouseDoorWhite")                 # lobby -> ticket office
s.door(14, G, 31, "interiorHouseDoorWhite")                 # gym -> restrooms
s.door(45, G, 31, "interiorHouseDoorWhite")
s.door(17, G, 48, "ironDoorGrey")                           # gym -> locker rooms, equipment room
s.door(29, G, 48, "ironDoorGrey")
s.door(42, G, 48, "ironDoorGrey")
s.smash(23, G, 51, w=1, along="z")                          # locker room -> equipment room, knocked through
s.door(17, UP, 31, "interiorHouseDoorWhite")                # track -> command post
s.door(29, UP, 31, "interiorHouseDoorWhite")                # track -> press box
s.door(36, UP, 27, "interiorHouseDoorWhite")                # press box -> coach's office
cage_door = s.door(42, UP, 27, "ironDoorArmyGreen")         # coach's office -> storeroom
s.stairs(48, G, 44, "south", 5, rail="right")               # court -> running track, along the east wall

# ---- windows -------------------------------------------------------------------------------------------------------
s.windows(lobby, "south", [1, 2, 3, 8, 9, 10], kind="steel", rng_broken=0.6)
s.windows(concession, "south", [2], kind="steel", rng_broken=0.8)
s.windows(ticket, "south", [2], kind="steel", rng_broken=0.8)
s.windows(command, "south", [1, 2, 5, 6, 9, 10], kind="steel", rng_broken=0.5)
s.windows(press, "south", [1, 2, 9, 10], kind="steel", rng_broken=0.5)
s.windows(coach, "south", [2], kind="steel", rng_broken=0.5)
s.windows(gym, "north", [], kind="steel")
for x in range(12, 48, 4):                                  # clerestory windows high in the gym's north wall
    for y in (9, 10):
        if b.name(x, y, 48).startswith("brick"):
            b.put(x, y, 48, M + "window01", 0)
for x in (25, 26, 27, 32, 33, 34):                          # the press box looks over the court
    s.pane(x, UP + 1, 31, kind="steel", broken=0.4)
d.trim_windows(b, 10, 49, 24, 55, G, 11, ("south",), material="concreteShapes", tex=paint(STUCCO))
d.course(b, 10, 49, 24, 55, G, strip=P["granite_black"])
d.course(b, 10, 49, 24, 31, 7, strip=STUCCO)                # a stucco band at the floor line of the front wing
d.course(b, 10, 49, 24, 48, 12, strip=STUCCO)               # cornice
d.parapet(b, 10, 49, 24, 48, 13, tex=paint(STUCCO))
for x in range(11, 49):
    for z in range(25, 48):
        if b.is_air(x, 13, z) and not b.is_air(x, 12, z):
            d.put_toward(b, x, 13, z, C.replace("cube", "plate"), "bottom", tex=paint(ROOF))
for x in range(11, 49):
    for z in range(49, 55):
        if b.is_air(x, 8, z) and not b.is_air(x, 7, z):
            d.put_toward(b, x, 8, z, C.replace("cube", "plate"), "bottom", tex=paint(ROOF))
for args in [(17, 25, 17, 30, "east"), (23, 25, 23, 30, "east"), (36, 25, 36, 30, "west"), (42, 25, 42, 30, "west")]:
    s.stud_wall(*args, paint(WHITE))
for args in [(23, 25, 23, 30, "east"), (36, 25, 36, 30, "west")]:
    s.stud_wall(*args, paint(WHITE), y0=UP)
s.after_mouldings += [lambda: chair_rail(s, "commandPost"), lambda: chair_rail(s, "coachOffice"),
                      lambda: chair_rail(s, "lobby")]

# brick pilasters up the gym's walls, inside and out, and high windows in its ends
s.facade((10, 2, 31, 49, 12, 48), plinth=False, cornice=False, pilasters=5, parapet=False, accent=BRICKP)
for x in range(13, 47, 5):
    for z, side in ((47, "north"),):
        if all(b.is_air(x, y, z) for y in range(G, 12)) and not f.by_door(b, x, G, z):
            for y in range(G, 12):
                d.put_toward(b, x, y, z, "brickShapes:cubeHalf", side, tex=paint(P["painted_brick"]))
for z in range(41, 47, 2):
    for x in (10, 49):
        for y in (9, 10):
            b.put(x, y, z, M + "window01", 1)

# ---- lobby: trophy cases, the sign-in table, the school's name -------------------------------------------------
for x in (24, 35):
    for z in (28, 29):
        d.put_toward(b, x, G, z, W + "cubeHalf", "bottom", tex=paint(P["oak"]))
        s.put(x, G + 1, z, rng.choice(["trophy", "trophyOffset"]), 2 if x == 24 else 0)
for x in (28, 32):                                          # the sign-in tables
    s.put(x, G, 26, "cntDeskMetalArmyGreenRandomLootHelper", 0)
s.face(27, G, 27, "chairFoldingMetalUnfoldedArmy", "south")
s.face(31, G, 27, "chairFoldingMetalUnfoldedArmy", "south")
s.back(24, G + 1, 25, "signMiscQuarantineArea", "west")

# ---- concession stand, ticket office, restrooms -----------------------------------------------------------------
for x in (18, 19, 20, 21):
    s.back(x, G, 30, "cntCounterHollowCabinetRandomLootHelper", "north") if x != 20 else s.back(x, G, 30, "utilitySink", "north")
s.back(22, G, 30, "cntFridgeStainlessSteelRandomLootHelper", "north")
s.back(18, G, 25, "cntVendingMachineSnacksRandomLootHelper", "west")
f.desk(b, rng, 39, G, 28, "south", monitor=False)
s.back(41, G, 25, "cntFileCabinetTallRandomLootHelper", "east")
f.stall_row(b, 15, G, 25, "south", 2)
f.stall_row(b, 47, G, 25, "south", 2)
s.back(11, G, 29, "utilitySink", "west")
s.back(48, G, 29, "utilitySink", "east")

# ---- the gym: bedrolls in rows on the court, hoops at both ends, supplies under the track ------------------------
for x in range(13, 47, 3):
    for z in (41, 43, 45):
        if rng.random() < 0.8 and (x, z) not in COLS:
            s.put(x, G, z, rng.choice(["bedrollArmyGreenPOI", "bedrollPOI"]),
                  rng.choice([0, 2]))
for x, z in [(18, 42), (25, 44), (35, 42), (40, 46), (30, 46)]:
    s.lay(x, G, z, rng.choice(["cntbasketLaundryFullGreen", "cntLuggageMediumRandomLootHelper", "cntTrashPile03"]))
s.back(11, G + 4, 44, "decoBasketBallHoop", "west")
for x in range(12, 47, 2):                                  # water and rations stacked under the track
    if (x, 39) in COLS:
        continue
    if rng.random() < 0.5:
        s.back(x, G, 32, rng.choice(["palletCartonMilitaryTile", "palletCans", "palletBrownBoxesTop"]), "south")
for x, z in [(14, 36), (22, 35), (36, 36), (42, 34)]:
    s.put(x, G, z, "cntMilitaryGoodsA" if x % 2 else "cntMunitionsBoxArmy", rng.randrange(4))
for x, z in [(19, 35), (31, 35)]:                           # folding tables of the aid station
    s.put(x, G, z, "cntDeskMetalArmyGreenRandomLootHelper", 0)
    s.face(x, G, z + 1, "chairFoldingMetalUnfoldedArmy", "south")

# ---- locker rooms and the equipment room -------------------------------------------------------------------------
for room, x0 in ((lockW, 11), (lockE, 37)):
    for x in range(x0 + 1, x0 + 11):
        if x % 3:
            s.back(x, G, 54, "cntLockersTallRandomLootHelper", "north")
s.lay(13, G, 50, "cntLuggageMediumRandomLootHelper")
for z in (50, 52):
    for x in (25, 26, 33, 34):
        s.back(x, G, z, rng.choice(["palletBrownBoxesTop", "cntCardboardBox"]), "west" if x < 30 else "east")
s.back(30, G, 54, "cntRollingToolBoxRandomLootHelperRed", "north")

# ---- upstairs: the command post (objective), the press box, the coach's office, the storeroom ---------------------
s.place_objective(11, UP, 28, "cgStoryEvacCase", "west", like="cntHardenedChestSecure")
s.place_case(12, UP, 26, "cgStoryCaseEvac")
for x, z in [(15, 28), (19, 28)]:
    f.desk(b, rng, x, UP, z, "south", monitor=True, name="cntDeskMetalArmyGreenRandomLootHelper")
s.put(21, UP, 25, "cntDeskMetalArmyGreenRandomLootHelper", 0)
s.put(20, UP + 1, 25, "radioHam", 0)
s.face(20, UP, 26, "chairFoldingMetalUnfoldedArmy", "south")
KEYBOX = (11, UP + 1, 25)
f.gated_door(b, cage_door, KEYBOX, "west", 1, "keyRackBoxMetal01")
s.gates[cage_door] = KEYBOX
for x in (25, 28, 31, 34):                                  # the press box: a long counter under the windows
    s.face(x, UP, 30, "officeChair01Black", "north")
f.desk(b, rng, 39, UP, 28, "south", monitor=False, name="cntDeskWoodRandomLootHelper")
s.back(41, UP, 25, "cntFileCabinetTallRandomLootHelper", "east")
s.stash(cage, [(x, UP, z) for x, z in [(48, 25), (48, 26), (47, 25), (46, 25), (48, 30), (47, 30), (44, 30), (43, 30),
                                       (48, 29), (44, 25), (45, 30), (46, 30)]],
        extra=("cntMunitionsBoxArmy", "cntMilitaryGoodsB"))

# ---- outside: the bus loop, the checkpoint, the decontamination tent -------------------------------------------
b.fill(2, 2, 2, 57, 2, 21, "terrAsphalt")
for x in range(26, 34):
    b.fill(x, 2, 22, x, 2, 23, C, tex=paint(P["concrete"]))
s.put(8, G, 12, "cntBusSchoolRandomHelper", 1)
s.put(8, G, 4, "cntBusSchoolRandomHelper", 1)
b.put(46, G, 14, "cgCarWagon", 0)
b.put(52, G, 14, "cgCarSedan", 2)
s.put(40, G, 5, "cntArmyTruckRandomLootHelper", 1)
tent = piece("roadside_checkpoint_04", (10, 2, 2, 26, 6, 16), "tent_decon", keep=("tentBiohazard",),
             rename={"WallWindow": "Wall"})
print("decon tent", b.stamp(tent, 17, G, 5, turns=3))
for x in range(22, 38, 2):
    s.put(x, G, 2, "sandbagStraight01", 0)
for part, x, z, t in [("part_greeble_rooftop_05", 14, 36, 0), ("part_greeble_rooftop_03", 38, 40, 1)]:
    print(part, b.stamp(part, x, 13, z, turns=t, replace=True)["placed"])
s.road_exit(28, 0, w=4)
sign(s, "evacuation", 24, 11, 23, facing="south", board=False, ink=P["white"])
s.yard("busLoop", 3, 2, 15, 20, cap=3)
s.yard("checkpoint", 36, 2, 56, 20, cap=4)
s.lot_junk(40)

s.route = ["busLoop", "checkpoint", "lobby", "gym", "lockerWest", "equipment", "lockerEast", "runningTrack",
           "commandPost", "pressBox", "coachOffice", "storeroom"]
if __name__ == "__main__":
    s.finish()
