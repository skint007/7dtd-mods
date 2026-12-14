"""A midsize four-door sedan, proportioned on a 2018-2023 Camry (REFERENCE.md section 2): long
sloping hood, the windshield raked at about 26 degrees, one arc of roof into a fast rear glass,
a short high trunk, big wheels in tight arches."""
from cgcars import car

L = 4.885
SPEC = dict(
    name="cgCarSedan", title="Sedan", mass=1500,
    L=L, W=1.84,
    axles=(0.975, 3.800), wheel_r=0.334, wheel_w=0.225, arch=0.035,
    sill=0.22,
    # x back from the front bumper, height
    top=[(0.14, 0.22), (0.02, 0.30), (0.0, 0.45), (0.05, 0.64), (0.13, 0.72), (0.30, 0.77), (0.85, 0.86), (1.43, 0.95),
         (2.60, 0.95), (3.45, 0.99), (4.10, 1.06), (4.78, 1.12), (4.86, 0.98), (4.885, 0.70), (4.86, 0.45), (4.78, 0.24)],
    cabin=(1.55, 4.00), floor=0.38,
    gh=dict(ws=1.43, roof_f=2.27, roof_r=3.55, rw=4.45, roof_z=1.445, xr=0.70, back_z=1.09, crown=0.035, arc=0.06),
    b_pillars=[2.63],
    c_pillar_kw=dict(w_belt=0.42, w_roof=0.16),
    seats=[(0.38, 2.40, "bucket"), (-0.38, 2.40, "bucket"), (0.0, 3.35, "bench")],
    door_seams=[1.42, 2.63, 3.67], door_handles=[2.25, 3.30],
    fuel_door=(4.20, 0.86),
    hood=(0.35, 1.40, 0.62),
    lights=dict(
        head={"in": (0.36, 0.63, 0.70), "out": (0.80, 0.66, 0.76)},
        grille=(0.34, 0.60, 0.68),
        intake=((0.55, 0.52), (0.45, 0.28)),
        tail={"in": (0.42, 0.90, 1.00), "out": (0.84, 0.86, 1.02)},
        plate_front=0.42, plate_rear=0.80,
    ),
    wear=1.25, rust=0.5,
)


def build():
    return car.build(SPEC)
