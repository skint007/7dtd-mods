"""A midsize estate, proportioned on a 2018-2023 V60 (REFERENCE.md section 3): a long roof over
a cargo deck, a quarter window behind the rear doors and an upright tailgate under a spoiler."""
from cgcars import car

SPEC = dict(
    name="cgCarWagon", title="Station Wagon", mass=1650,
    L=4.761, W=1.85,
    axles=(0.848, 3.720), wheel_r=0.335, wheel_w=0.225, arch=0.035,
    sill=0.22,
    top=[(0.05, 0.21), (0.0, 0.42), (0.0, 0.64), (0.04, 0.75), (0.12, 0.79), (0.50, 0.85), (1.46, 0.97), (2.62, 0.98),
         (3.31, 1.02), (4.17, 1.08), (4.61, 1.10), (4.70, 1.00), (4.74, 0.86), (4.761, 0.62), (4.72, 0.40), (4.68, 0.24)],
    cabin=(1.55, 4.50), floor=0.38,
    gh=dict(ws=1.46, roof_f=2.16, roof_r=4.43, rw=4.61, roof_z=1.43, xr=0.70, back_z=1.10, crown=0.035, arc=0.08, arc_r=0.11,
            ramp=0.3, ramp_r=0.2),
    b_pillars=[2.62, 3.72],
    c_pillar_kw=dict(w_belt=0.18, w_roof=0.16),
    seats=[(0.38, 2.38, "bucket"), (-0.38, 2.38, "bucket"), (0.0, 3.33, "bench")],
    door_seams=[1.48, 2.62, 3.57], door_handles=[2.30, 3.25],
    fuel_door=(4.10, 0.88),
    hood=(0.30, 1.42, 0.60),
    lights=dict(
        head={"in": (0.40, 0.67, 0.73), "out": (0.82, 0.70, 0.79)},
        grille=(0.36, 0.56, 0.69),
        intake=((0.50, 0.47), (0.42, 0.28)),
        tail={"in": (0.62, 0.86, 1.06), "out": (0.88, 0.84, 1.08)},
        plate_front=0.40, plate_rear=0.78,
    ),
    grille_bars=4,
    wear=1.3, rust=0.6,
)


def build():
    return car.build(SPEC)
