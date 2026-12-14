"""A full-size crew-cab pickup with a short bed, proportioned on a 2021 F-150 SuperCrew 5.5 ft
(REFERENCE.md section 4): a tall square nose, chrome bumpers, a big grille between tall lamps,
running boards and a bed with a tailgate."""
from cgcars import car

SPEC = dict(
    name="cgCarPickup", title="Pickup Truck", mass=2300,
    L=5.885, W=2.03,
    axles=(0.955, 4.648), wheel_r=0.407, wheel_w=0.27, arch=0.06,
    sill=0.46,
    top=[(0.14, 0.46), (0.10, 0.70), (0.06, 1.05), (0.07, 1.17), (0.12, 1.24), (0.80, 1.31), (1.55, 1.36), (2.40, 1.37),
         (3.96, 1.38), (3.98, 1.42), (5.80, 1.42), (5.83, 1.20), (5.84, 0.80), (5.82, 0.46)],
    cabin=(1.65, 3.93), floor=0.62, seat_h=0.30,
    gh=dict(ws=1.55, roof_f=2.00, roof_r=3.72, rw=3.94, roof_z=1.96, xr=0.86, back_z=1.90, crown=0.03, arc=0.05),
    b_pillars=[2.85],
    c_pillar_kw=dict(w_belt=0.12, w_roof=0.12),
    bed=dict(start=3.96, floor=0.886, rail=1.42),
    seats=[(0.42, 2.55, "bucket"), (-0.42, 2.55, "bucket"), (0.0, 3.50, "bench")],
    door_seams=[1.58, 2.85, 3.88], door_handles=[2.60, 3.62], handle_drop=0.10,
    fuel_door=(4.35, 1.10),
    bumpers={"front": (0.35, 0.68, 0.20, "chrome"), "rear": (0.47, 0.76, 0.14, "chrome")},
    running_boards=(0.40, 0.45),
    flares=True,
    hood=(0.25, 1.50, 0.62),
    mirror_size=(0.24, 0.12, 0.22),
    lights=dict(
        head={"in": (0.52, 1.00, 1.16), "out": (0.90, 1.02, 1.18)},
        grille=(0.50, 0.72, 1.16),
        fog=(0.72, 0.52, 0.05),
        tail={"in": (0.84, 0.98, 1.36), "out": (0.95, 0.98, 1.36)},
        plate_front=0.52, plate_rear=0.62,
    ),
    grille_bars=4,
    taper=(0.06, 0.02), swell=0.02,
    steer_tilt=58, steer_up=0.04,
    wear=1.35, rust=0.7,
)


def build():
    return car.build(SPEC)
