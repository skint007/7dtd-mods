"""A compact five-door hatchback, proportioned on a 2019-2022 Corolla hatchback (REFERENCE.md
section 1): short overhangs, the windshield raked at about 24 degrees, a thick rear pillar and a
fast hatch under a roof spoiler."""
from cgcars import car

SPEC = dict(
    name="cgCarHatch", title="Hatchback", mass=1350,
    L=4.37, W=1.79,
    axles=(0.935, 3.575), wheel_r=0.319, wheel_w=0.215, arch=0.035,
    sill=0.21,
    top=[(0.10, 0.21), (0.02, 0.38), (0.0, 0.60), (0.04, 0.75), (0.15, 0.82), (0.45, 0.88), (1.25, 0.98), (2.54, 0.98),
         (3.08, 1.02), (3.48, 1.06), (4.05, 1.05), (4.20, 0.96), (4.32, 0.80), (4.37, 0.60), (4.34, 0.38), (4.29, 0.21)],
    cabin=(1.35, 3.95), floor=0.36,
    gh=dict(ws=1.25, roof_f=2.02, roof_r=3.72, rw=4.05, roof_z=1.435, xr=0.69, back_z=1.05, crown=0.035, arc=0.07, arc_r=0.10),
    b_pillars=[2.56],
    c_pillar_kw=dict(w_belt=0.55, w_roof=0.30),
    seats=[(0.37, 2.25, "bucket"), (-0.37, 2.25, "bucket"), (0.0, 3.18, "bench")],
    door_seams=[1.43, 2.56, 3.33], door_handles=[2.18, 3.05],
    fuel_door=(3.78, 0.86),
    hood=(0.30, 1.22, 0.58),
    lights=dict(
        head={"in": (0.34, 0.71, 0.77), "out": (0.80, 0.74, 0.83)},
        grille=(0.30, 0.71, 0.75),
        intake=((0.62, 0.62), (0.50, 0.27)),
        tail={"in": (0.32, 0.88, 0.95), "out": (0.80, 0.85, 0.99)},
        plate_front=0.46, plate_rear=0.84,
    ),
    grille_bars=1,
    wear=1.2, rust=0.45,
)


def build():
    return car.build(SPEC)
