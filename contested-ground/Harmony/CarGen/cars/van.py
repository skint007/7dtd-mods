"""A full-size high-roof cargo van, proportioned on a Transit 148 high roof (REFERENCE.md
section 5): a short sloping nose, the windshield raked at about 43 degrees, a high roof cap,
closed cargo sides with a sliding door, and rear barn doors."""
from cgcars import car

SPEC = dict(
    name="cgCarVan", title="Cargo Van", mass=2500,
    L=5.982, W=2.065,
    axles=(1.024, 4.773), wheel_r=0.356, wheel_w=0.235, arch=0.05,
    sill=0.30,
    top=[(0.10, 0.30), (0.04, 0.55), (0.05, 0.85), (0.07, 1.15), (0.09, 1.23), (0.45, 1.30), (0.84, 1.33), (2.10, 1.36),
         (5.95, 1.36), (5.98, 1.20), (5.98, 0.80), (5.95, 0.30)],
    cabin=(1.00, 5.80), floor=0.72, seat_h=0.34,
    gh=dict(ws=0.84, roof_f=1.65, roof_r=5.87, rw=5.90, roof_z=2.78, xr=0.95, back_z=1.36, crown=0.04,
            arc=0.61, ramp=0.25, arc_r=0.20, ramp_r=0.05),
    b_pillars=[2.30],
    c_pillar=False,
    side_closed=[(2.34, 5.89)],
    highroof=dict(),
    seats=[(0.45, 1.95, "bucket"), (-0.45, 1.95, "bucket")],
    door_seams=[1.15, 2.30, 3.78, 5.92], door_handles=[2.05, 3.50], handle_drop=0.12,
    fuel_door=(1.45, 1.10),
    bumpers={"front": (0.33, 0.80, 0.14, "trim"), "rear": (0.39, 0.73, 0.12, "trim")},
    hood=(0.15, 0.80, 0.70),
    mirror_size=(0.24, 0.12, 0.26), mirror_back=0.10,
    lights=dict(
        head={"in": (0.58, 1.00, 1.12), "out": (0.96, 1.02, 1.16)},
        grille=(0.55, 0.85, 1.05),
        tail={"in": (0.90, 0.90, 1.50), "out": (1.0, 0.90, 1.50)},
        plate_front=0.56, plate_rear=0.62,
    ),
    grille_bars=3, grille_mat="trim",
    taper=(0.06, 0.0), swell=0.015,
    steer_tilt=50, steer_reach=0.40, steer_up=0.06,
    wear=1.3, rust=0.6,
)


def build():
    return car.build(SPEC)
