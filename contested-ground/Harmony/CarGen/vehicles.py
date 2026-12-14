"""Write the salvage cars' game data from their bakes: Config/vehicles.xml (the whole file), and the
generated sections of entityclasses.xml, items.xml and loot.xml (between CG_CARS markers).

    python3 vehicles.py <work_dir>            # rewrite them from <work_dir>/<name>/<name>.car.json
    python3 vehicles.py <work_dir> --check    # exit 1 if anything is out of date

The seats, steering wheel and exits come from each car's layout (make.py writes it, in Unity
space); how a car drives comes from TUNING below. Engine sounds are the game's SUV for cars and
its 4x4 truck for the big ones.
"""
import json
import os
import re
import sys

here = os.path.dirname(os.path.abspath(__file__))
CONFIG = os.path.join(here, "..", "..", "Config")

# model -> (title, drive torque/turbo torque, top speed/turbo speed (m/s), brake, fuel tank, trunk
# size (columns, rows), front-wheel drive?, steer angle, camera distance)
TUNING = {
    "cgCarHatch": dict(title="Hatchback", torque=(1700, 900, 2200, 1100), speed=(13, 8, 16, 10), brake=3500, tank=250,
                       trunk=(9, 3), fwd=True, steer=32, camera=(4.6, 6.0)),
    "cgCarSedan": dict(title="Sedan", torque=(2000, 1000, 2600, 1300), speed=(14, 8, 18, 10), brake=4000, tank=300,
                       trunk=(9, 4), fwd=True, steer=30, camera=(5.0, 6.5)),
    "cgCarWagon": dict(title="Station Wagon", torque=(2100, 1000, 2700, 1300), speed=(14, 8, 17, 10), brake=4200, tank=320,
                       trunk=(9, 6), fwd=False, steer=30, camera=(5.0, 6.5)),
    "cgCarPickup": dict(title="Pickup Truck", torque=(3200, 1500, 4200, 2000), speed=(12, 8, 15, 10), brake=6000, tank=450,
                        trunk=(10, 7), fwd=False, steer=32, camera=(5.8, 7.2)),
    "cgCarVan": dict(title="Cargo Van", torque=(3000, 1400, 3800, 1800), speed=(11, 7, 14, 9), brake=6000, tank=420,
                     trunk=(10, 9), fwd=False, steer=30, camera=(7.5, 9.5)),
    "cgCarBoxTruck": dict(title="Box Truck", torque=(4500, 2000, 5500, 2500), speed=(10, 6, 12, 8), brake=8000, tank=500,
                          trunk=(10, 12), fwd=False, steer=28, camera=(9.5, 11.5)),
}
ORDER = ["cgCarHatch", "cgCarSedan", "cgCarWagon", "cgCarPickup", "cgCarVan", "cgCarBoxTruck"]

SUV_GEARS = """
        <property name="gear1" value="
                500,2500, -1400,800,0, 700,2200,900,
                Vehicles/Suv/suv_accel1,
                Vehicles/Suv/suv_decel1,
                0, .7, 1, .1, -9, .12, .1, Vehicles/Suv/suv_idle_lp,
                -.4, -.02, .7, .7, -.2, 9, .2, Vehicles/Suv/suv_max_speed_lp
                "/>
        <property name="gear2" value="
                500,2500, -2000,1000,2000, 600,2200,800,
                Vehicles/Suv/suv_accel2,
                Vehicles/Suv/suv_decel1,
                -.25, -.05, .2, .4, -1, 1, .1, Vehicles/Suv/suv_max_speed_lp
                "/>
        <property name="gear3" value="
                500,2500, -2000,1000,2000, 500,2200,1000,
                Vehicles/Suv/suv_accel3,
                Vehicles/Suv/suv_decel2,
                -.28, -.07, .3, .6, -1, 1, .1, Vehicles/Suv/suv_max_speed_lp
                "/>
        <property name="gear4" value="
                500,2500, -2000,1000,2000, 500,9999,9999,
                ,
                Vehicles/Suv/suv_decel2,
                -.31, -.08, .6, .9, -1, 1, .1, Vehicles/Suv/suv_max_speed_lp
                "/>
        <property name="sound_start" value="Vehicles/Suv/suv_startup"/>
        <property name="sound_shut_off" value="Vehicles/Suv/suv_shutoff"/>
        <property name="sound_no_fuel_shut_off" value="Vehicles/Motorbike/motorbike_empty"/>"""

# how far below the top of the seat cushion a sitting player's root goes (measured in game: at 0.48 and 0.9 the
# driver's head came through the sedan's roof)
SIT_DROP = 1.0


def v(*xs):
    return ", ".join(f"{round(x, 3):g}" for x in xs)


def vehicle(name, car):
    t = TUNING[name]
    seats = car["seats"]
    # the seat rows: bucket seats left and right, a bench is two places
    places = []
    for s in seats:
        x, y, z = s["pos"]
        if s["kind"] == "bench":
            places += [(-0.38, y, z), (0.38, y, z)]
        else:
            places.append((x, y, z))
    half_w = car["width"] / 2 + 0.75
    half_l = car["length"] / 2 + 0.8
    out = [f'    <vehicle name="{veh(name)}">']
    out += [f'      <property name="cameraDistance" value="{v(*t["camera"])}"/>',
            '      <property name="cameraTurnRate" value=".2, .35"/>',
            '      <property name="upAngleMax" value="70"/>',
            '      <property name="upForce" value="1"/>',
            f'      <property name="steerAngleMax" value="{t["steer"]}"/>',
            '      <property name="steerRate" value="130"/>',
            '      <property name="steerCenteringRate" value="90"/>',
            '      <property name="tiltAngleMax" value="80"/>',
            '      <property name="tiltThreshold" value="3"/>',
            '      <property name="tiltDampening" value=".22"/>',
            '      <property name="tiltDampenThreshold" value="8"/>',
            '      <property name="tiltUpForce" value="0"/>',
            f'      <property name="motorTorque_turbo" value="{v(*t["torque"])}"/>',
            f'      <property name="velocityMax_turbo" value="{v(*t["speed"])}"/>',
            f'      <property name="brakeTorque" value="{t["brake"]}"/>',
            '      <property name="unstickForce" value="1"/>',
            '      <property name="waterDrag_y_velScale_velMaxScale" value="1.8, .9, .1"/>',
            '      <property name="wheelPtlScale" value="1"/>',
            '      <property name="hornSound" value="suv_horn"/>',
            f'      <property name="recipeName" value="{veh(name)}Placeable"/>',
            '      <property class="chassis"><property name="class" value="Chassis"/></property>',
            '      <property class="engine">',
            '        <property name="class" value="Engine"/>',
            '        <property name="fuelKmPerL" value=".12"/>',
            '        <property name="foodDrain" value=".002,.006"/>' + SUV_GEARS,
            '      </property>',
            f'      <property class="fuelTank"><property name="class" value="FuelTank"/><property name="capacity" value="{t["tank"]}"/></property>',
            '      <property class="handlebars">',
            '        <property name="class" value="Steering"/>',
            '        <property name="transform" value="M/SteeringWheel"/>',
            '        <property name="steerAngle" value="0, 0, -60"/>',
            '        <property name="IKHandLPosition" value="-.2596, -.03777, -.266483"/>',
            '        <property name="IKHandLRotation" value="-65.88229, 166.2278, -67.5802"/>',
            '        <property name="IKHandRPosition" value=".24465, -.0909, -.25648"/>',
            '        <property name="IKHandRRotation" value="54.6357, 14.0615, 102.1651"/>',
            '      </property>']
    for i, (x, y, z) in enumerate(places):
        side = -1 if x < 0 else 1
        ex = f"{side * half_w:.2f},0,{z:.2f} ~ {-side * half_w:.2f},0,{z:.2f} ~ {x:.2f},0,{-half_l:.2f} ~ {x:.2f},0,{half_l:.2f} ~ {x:.2f},{car['roof'] + 0.3:.2f},{z:.2f}"
        out += [f'      <property class="seat{i}">',
                '        <property name="class" value="Seat"/>',
                f'        <property name="pose" value="{40 if i == 0 else 41}"/>',
                f'        <property name="position" value="{v(x, y - SIT_DROP, z)}"/>',
                '        <property name="rotation" value="0, 0, 0"/>',
                f'        <property name="exit" value="{ex}"/>',
                '      </property>']
    for i in range(4):
        front = i < 2
        drive = (1 if t["fwd"] else 0.6) if front else (0 if t["fwd"] else 1)
        out += [f'      <property class="wheel{i}">']
        if front:
            out.append(f'        <property name="steerTransform" value="Wheel{i}"/>')
        out += [f'        <property name="tireTransform" value="Wheel{i}"/>',
                '        <property name="tireSuspensionPercent" value="1"/>',
                f'        <property name="torqueScale_motor_brake" value="{v(drive, 0.8 if front else 1)}"/>',
                '      </property>']
    out += ['      <property class="headlight">',
            '        <property name="class" value="Headlight"/>',
            '        <property name="bright" value=".75"/>',
            '        <property name="transform" value="M/HeadLights/Lights"/>',
            '      </property>',
            '      <property class="storage"><property name="class" value="Storage"/></property>',
            '    </vehicle>']
    return "\n".join(out)


def veh(name):
    return "vehicle" + name[0].upper() + name[1:]


def entity(name, car):
    return "\n".join([
        f'    <entity_class name="{veh(name)}" extends="vehicleTruck4x4">',
        '      <property name="Class" value="ContestedGround.EntityCgCar, ContestedGround"/>',
        f'      <property name="Prefab" value="#@modfolder:Resources/CgCars.unity3d?{name}"/>',
        f'      <property name="LootList" value="{name}Trunk"/>',
        '      <property name="MapIcon" value="ui_game_symbol_4x4"/>',
        '      <property name="NavObject" value="4x4"/>',
        '    </entity_class>'])


def item(name, car):
    w, h, l = car["width"] + 0.4, car["roof"] + 0.2, car["length"] + 0.3
    return "\n".join([
        f'    <item name="{veh(name)}Placeable">',
        '      <property name="Extends" value="vehicleMinibikePlaceable"/>',
        '      <property name="CreativeMode" value="Dev"/>',
        '      <property name="Tags" value="T3,vehicle,vengine,vfuel,vlight,vseat,vstorage"/>',
        f'      <property name="Meshfile" value="#@modfolder:Resources/CgCars.unity3d?{name}"/>',
        f'      <property name="CustomIcon" value="{name}"/>',
        '      <property name="EconomicValue" value="12000"/>',
        '      <property name="SellableToTrader" value="false"/>',
        '      <property class="Action1">',
        f'        <property name="Vehicle" value="{veh(name)}"/>',
        f'        <property name="VehicleSize" value="{v(w, h, l)}"/>',
        '      </property>',
        '      <effect_group name="main" tiered="false">',
        '        <passive_effect name="ModSlots" operation="base_set" value="3"/>',
        '        <passive_effect name="DegradationMax" operation="base_set" value="5000"/>',
        '      </effect_group>',
        '    </item>'])


def trunk(name):
    c, r = TUNING[name]["trunk"]
    return (f'    <lootcontainer name="{name}Trunk" count="0" size="{c},{r}" sound_open="UseActions/vehicle_storage_open" open_time="0"\n'
            '                   sound_close="UseActions/vehicle_storage_close" loot_quality_template="qualBaseTemplate"/>')


def section(path, body, anchor_xpath):
    text = open(path).read()
    block = ("  <!-- CG_CARS: generated by Harmony/CarGen/vehicles.py; edit that, not this. -->\n"
             f'  <append xpath="{anchor_xpath}">\n{body}\n  </append>\n  <!-- /CG_CARS -->\n')
    pat = re.compile(r"  <!-- CG_CARS:.*?<!-- /CG_CARS -->\n", re.S)
    if pat.search(text):
        return text, pat.sub(lambda _: block, text)
    i = text.rindex("</configs>")
    return text, text[:i] + block + text[i:]


def main():
    work = sys.argv[1]
    check = "--check" in sys.argv
    cars = {}
    missing = []
    for name in ORDER:
        p = os.path.join(work, name, name + ".car.json")
        if os.path.exists(p) and os.path.exists(os.path.join(work, name, name + ".cgm")):
            cars[name] = json.load(open(p))
        else:
            missing.append(name)
    # every car's sections are rewritten together: a partial bake would drop the vehicles of
    # the cars it skipped while their roadside blocks still name them
    if missing:
        sys.exit(f"no car layout for {', '.join(missing)} in {work}: bake every car first")
    head = ("<configs>\n  <!-- Salvaged cars (Harmony/CarSalvage.cs, EntityCgCar.cs). Generated by Harmony/CarGen/vehicles.py\n"
            "       from each car's layout; edit that, not this. Positions are in the model's space: x right, y up,\n"
            "       z forward, metres from the middle of the car on the ground. -->\n  <append xpath=\"/vehicles\">\n")
    files = {os.path.join(CONFIG, "vehicles.xml"): head + "\n\n".join(vehicle(n, c) for n, c in cars.items()) + "\n  </append>\n</configs>\n"}
    changed = []
    for path, body, xpath in ((os.path.join(CONFIG, "entityclasses.xml"), "\n".join(entity(n, c) for n, c in cars.items()), "/entity_classes"),
                              (os.path.join(CONFIG, "items.xml"), "\n".join(item(n, c) for n, c in cars.items()), "/items"),
                              (os.path.join(CONFIG, "loot.xml"), "\n".join(trunk(n) for n in cars), "/lootcontainers")):
        old, new = section(path, body, xpath)
        if old != new:
            changed.append(path)
            files[path] = new
    vpath = os.path.join(CONFIG, "vehicles.xml")
    if os.path.exists(vpath) and open(vpath).read() == files[vpath]:
        del files[vpath]
    else:
        changed.append(vpath)
    if check:
        sys.exit(1 if changed else 0)
    for path, text in files.items():
        open(path, "w").write(text)
        print("updated", os.path.relpath(path, here))
    print("cars:", ", ".join(cars))


if __name__ == "__main__":
    main()
