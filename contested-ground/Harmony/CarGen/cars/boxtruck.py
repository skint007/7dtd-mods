"""A moving truck: a cutaway van cab on a 158 in wheelbase with a 15 ft box and an attic over the
cab, proportioned on a U-Haul 15 ft on a Ford E-series cutaway (REFERENCE.md section 6)."""
from cgcars import car

SPEC = dict(
    name="cgCarBoxTruck", title="Box Truck", mass=4200,
    L=6.38, W=2.00,
    axles=(0.879, 4.892), wheel_r=0.372, wheel_w=0.27, arch=0.06,
    sill=0.40,
    top=[(0.10, 0.40), (0.06, 0.65), (0.09, 1.02), (0.10, 1.13), (0.50, 1.25), (1.27, 1.33), (2.20, 1.35), (2.36, 1.35),
         (2.40, 0.84), (6.27, 0.84), (6.29, 0.60), (6.27, 0.40)],
    cabin=(1.30, 2.32), floor=0.62, seat_h=0.32,
    gh=dict(ws=1.27, roof_f=1.54, roof_r=2.30, rw=2.34, roof_z=2.04, xr=0.84, back_z=1.95, crown=0.03, arc=0.10),
    c_pillar_kw=dict(w_belt=0.06, w_roof=0.06),
    box=dict(w=2.43, floor=0.84, top=3.05, nose_x=1.45, rear_x=6.28,
             outline=[(2.45, 0.84), (6.28, 0.84), (6.28, 3.05), (1.87, 3.05), (1.45, 2.12), (2.45, 2.26)]),
    seats=[(0.42, 1.98, "bucket"), (-0.42, 1.98, "bucket")],
    door_seams=[1.23, 2.29], door_handles=[2.05], handle_drop=0.12,
    fuel_door=(3.0, 0.65),
    bumpers={"front": (0.25, 0.61, 0.16, "chrome"), "rear": (0.35, 0.50, 0.14, "trim")},
    hood=(0.20, 1.24, 0.62),
    mirror_size=(0.28, 0.10, 0.30), mirror_back=0.06,
    lights=dict(
        head={"in": (0.46, 0.86, 1.00), "out": (0.86, 0.86, 1.03)},
        grille=(0.42, 0.66, 1.00),
        tail={"in": (0.90, 0.55, 0.75), "out": (1.15, 0.55, 0.75)},
        plate_front=0.43, plate_rear=0.62,
    ),
    grille_bars=4,
    taper=(0.07, 0.0), swell=0.0,
    steer_tilt=48, steer_reach=0.36, steer_up=0.06,
    wear=1.35, rust=0.6,
)


def build():
    return car.build(SPEC)
