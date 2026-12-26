"""A midsize four-door sedan, proportioned on a 2018-2023 Camry (REFERENCE.md section 2): a long
low hood, the windshield raked at about 26 degrees, one arc of roof into a fast rear glass, a
short high deck, big wheels in tight arches. The styling is made up."""
from cgcars import car

L = 4.885
HW = 0.92
SPEC = dict(
    name="cgCarSedan", title="Sedan", mass=1500,
    L=L, W=2 * HW,
    axles=(0.975, 3.800), wheel_r=0.334, wheel_w=0.225, arch_gap=0.045,
    lines=dict(
        zt=[(0, 0.735), (0.30, 0.785), (0.9, 0.875), (1.56, 0.965, 0.05), (2.37, 1.39, 0.22), (2.9, 1.445, 0.35),
            (3.47, 1.39, 0.25), (4.32, 1.105, 0.08), (4.80, 1.115), (L, 1.11)],
        zr=[(0, 0.725), (0.3, 0.79), (0.9, 0.87), (1.50, 0.915, 0.04), (2.37, 1.335, 0.22), (2.9, 1.39, 0.35),
            (3.47, 1.335, 0.25), (4.32, 1.10, 0.08), (L, 1.11)],
        wr=[(0, 0.70), (0.9, 0.745), (1.50, 0.765, 0.05), (2.37, 0.605, 0.2), (2.9, 0.59), (3.47, 0.605, 0.2),
            (4.32, 0.725, 0.08), (L, 0.73)],
        zs=[(0, 0.70), (0.30, 0.76), (0.9, 0.84), (1.45, 0.885), (1.69, 0.885), (2.63, 0.94), (3.42, 0.99),
            (3.75, 1.045), (4.4, 1.085), (L, 1.09)],
        ws=[(0, 0.82), (0.9, 0.85), (2.6, 0.855), (4.0, 0.845), (L, 0.82)],
        zh=[(0, 0.635), (0.30, 0.695), (0.9, 0.775), (1.45, 0.82), (1.69, 0.82), (2.63, 0.875), (3.42, 0.925),
            (3.75, 0.98), (4.4, 1.02), (L, 1.025)],
        wh=[(0, 0.893), (0.9, 0.913), (2.6, 0.918), (4.0, 0.913), (L, 0.888)],
        zw=[(0, 0.52), (1.0, 0.54), (3.8, 0.60), (L, 0.64)],
        ww=[(0, 0.895), (0.9, 0.915), (2.6, 0.92), (4.0, 0.915), (L, 0.89)],
        zb=[(0, 0.25), (0.45, 0.20), (4.35, 0.21), (L, 0.30)],
        wb=[(0, 0.84), (0.9, 0.86), (2.6, 0.865), (4.0, 0.86), (L, 0.83)],
        zu=[(0, 0.25), (0.45, 0.20), (4.35, 0.21), (L, 0.30)],
        wu=[(0, 0.60), (L, 0.60)],
    ),
    radius=dict(H=0.012, S=0.015, W=0.9, B=0.05),
    bulge=dict(BW=0.035, WH=0.0),
    crown=[(0, 2.2), (1.5, 2.2), (2.4, 2.0), (L, 2.0)],
    front=dict(pole=0.48, half=0.52, top=(0.09, 2.8), side=(0.36, 2.4), bottom=(0.10, 4.0)),
    rear=dict(pole=0.70, half=0.58, top=(0.05, 3.0), side=(0.30, 2.6), bottom=(0.12, 4.0)),
    bow=[(0.3, 0.0), (1.2, 0.10), (1.56, 0.13), (2.37, 0.10), (2.9, 0.0), (3.47, -0.08), (4.32, -0.10), (4.8, 0.0)],
    nose=dict(lean_up=0.05, lean_z=(0.60, 0.78), tuck=0.05, tuck_z=(0.40, 0.22), sweep=0.06, reach=0.8),
    tail=dict(lean_up=0.02, lean_z=(0.9, 1.1), tuck=0.05, tuck_z=(0.50, 0.28), sweep=0.05, reach=0.7),
    flare=0.014, pillar_black=True,
    cabin=(1.47, 4.40), floor=0.30,
    glass=dict(windshield=(1.61, 2.32), backlight=(3.53, 4.26), side=[(1.75, 2.585), (2.675, 3.57), (3.61, 3.95)]),
    exact=[1.42, 2.63, 3.67, 1.52, 4.36],
    seats=[(0.38, 2.35, "bucket"), (-0.38, 2.35, "bucket"), (0.0, 3.32, "bench")],
    mirror=dict(x=1.72, up=0.02), handles=[2.38, 3.42], wipers=[(0.62, 0.02), (-0.05, -0.62)],
    seal="rubber", wheel_style="alloy", wheel_styles=["alloy", "multi", "steel"],
    exhaust=[-0.48], fin=3.42,
    livery=dict(kind="taxi", x=(1.46, 3.64), z=(0.34, 0.86)),
    panels=dict(doors=[1.42, 2.63, 3.67], hood=(0.06, 1.52), cowl=(1.52, 1.61), trunk=(4.36, 4.85), bumper_f=0.56, bumper_r=4.30),
    features=[
        dict(kind="lamp", name="head", view="wrapf", round=2, depth=0.06, mat="lamp",
             outline=[(0.44, 0.655), (0.64, 0.65), (0.98, 0.70), (1.22, 0.775), (1.02, 0.79), (0.45, 0.73)],
             inner=[(0.54, 0.69, 0.028, "proj"), (0.67, 0.70, 0.024, "proj"), (0.80, 0.715, 0.018, "bulb_amber")]),
        dict(kind="recess", name="grille", view="front", sides=None, round=2, depth=0.03, mat="grille", push=(0, 1, 0),
             outline=[(-0.32, 0.645), (0.32, 0.645), (0.33, 0.705), (-0.33, 0.705)], bars=2, bar_mat="chrome", bar_r=0.006),
        dict(kind="recess", name="intake", view="front", sides=None, round=2, depth=0.05, mat="grille", push=(0, 1, 0),
             outline=[(-0.62, 0.26), (0.62, 0.26), (0.48, 0.56), (-0.48, 0.56)], bars=5, plate=0.43),
        dict(kind="recess", name="fog", view="wrapf", round=2, depth=0.03, mat="grille",
             outline=[(0.74, 0.30), (0.98, 0.33), (0.98, 0.43), (0.74, 0.44)], inner=[(0.80, 0.37, 0.03, "proj")]),
        dict(kind="panel", name="trunk", view="rear", sides=None, round=1, replace=["body", "trunk"], reach=0.45,
             outline=[(-0.44, 0.765), (0.44, 0.765), (0.45, 1.2), (-0.45, 1.2)]),
        dict(kind="lamp", name="tail", view="wrapr", round=2, depth=0.035, lens="lens_red", mat="lamp_red",
             outline=[(0.53, 0.875), (0.96, 0.86), (1.20, 0.955), (1.04, 1.045), (0.53, 1.03)],
             inner=[(0.66, 0.95, 0.03, "lamp_red"), (0.82, 0.95, 0.026, "lamp_red")]),
        dict(kind="trim", name="reflector", view="wrapr", round=1, mat="lens_red", lift=0.002, reach=0.5,
             outline=[(0.62, 0.42), (0.88, 0.42), (0.88, 0.47), (0.62, 0.47)]),
        dict(kind="recess", name="plate_r", view="rear", sides=None, round=1, depth=0.018, mat="paint", push=(0, -1, 0),
             outline=[(-0.30, 0.83), (0.30, 0.83), (0.30, 1.0), (-0.30, 1.0)], plate=0.915, plate_proud=False),
        dict(kind="trim", name="valance", view="rear", sides=None, round=2, mat="trim", reach=0.4,
             outline=[(-0.60, 0.20), (0.60, 0.20), (0.52, 0.36), (-0.52, 0.36)]),
        dict(kind="panel", name="fuel", view="side", sides=(-1,), round=2,
             outline=[(4.12, 0.80), (4.29, 0.80), (4.29, 0.93), (4.12, 0.93)]),
    ],
)


def build():
    return car.build(SPEC)
