"""The parts every car shares, each a model of its own so the game can turn it:

- wheel: a tyre on a steel rim with a hubcap, radius 0.33 and 0.22 wide, its axle along x
  through the origin. The Unity script scales it to each car's tyre size. The hubcap is on
  +x; the script mirrors the wheels on the car's -x side.
- steer: a steering wheel facing -y (toward the driver... the driver sits behind it, at +y),
  centred on the origin, the column along +y.
"""
import math

from cgarcade.build import Builder

R, WIDTH = 0.33, 0.22
VIEWS = ((60, 10), (-60, 20))


def wheel():
    b = Builder("cgCarWheel")
    b.block = dict(title="Car Wheel", wear=1.2)
    b.material("tyre", kind="rubber", rough=0.9, dust=0.8, grime=0.6)
    b.material("rim", kind="paint_metal", color=(0.2, 0.2, 0.21), rough=0.5, rust=0.8, chips=0.4)
    b.material("cap", kind="chrome", rust=0.4)
    hw = WIDTH / 2
    rr = 0.21  # rim radius
    # the tyre: revolve the section about the axle (local z, turned onto x below)
    sec = [(rr, -hw + 0.01), (R - 0.03, -hw), (R - 0.005, -hw + 0.03), (R, -hw + 0.06), (R, hw - 0.06),
           (R - 0.005, hw - 0.03), (R - 0.03, hw), (rr, hw - 0.01)]
    with b.at(rot=(0, 90, 0)):
        b.lathe([(r, z) for r, z in sec], "tyre", 28, hard=50)
        # inner faces of the tyre walls down to the rim, and the rim barrel
        b.lathe([(rr, hw - 0.01), (rr - 0.01, hw - 0.02), (rr - 0.01, -hw + 0.02), (rr, -hw + 0.01)], "rim", 24, hard=60)
        # the outer (+x) face: a dished disc with holes suggested by darker spokes, and a hubcap
        b.lathe([(rr - 0.01, hw - 0.02), (0.16, hw - 0.035), (0.1, hw - 0.03), (0.075, hw - 0.012), (0.0, hw - 0.012)], "rim", 24, hard=35)
        for k in range(5):
            a = 2 * math.pi * k / 5
            with b.at(loc=(0.125 * math.cos(a), 0.125 * math.sin(a), hw - 0.034)):
                b.cyl(0.024, 0.004, "tyre", 10, caps="T")
        with b.at(loc=(0, 0, hw - 0.012)):
            b.lathe([(0.072, 0), (0.07, 0.01), (0.05, 0.02), (0.0, 0.024)], "cap", 20, hard=60)
        # the inner (-x) face, plain
        b.lathe([(0.0, -hw + 0.02), (rr - 0.01, -hw + 0.02)][::-1], "rim", 20)
        # brake drum behind it
        with b.at(loc=(0, 0, -hw - 0.04)):
            b.cyl(0.14, 0.05, "rim", 16, caps="D")
    b.collider((-hw, -R, -R), (hw, R, R))
    return b


def steer():
    b = Builder("cgCarSteer")
    b.block = dict(title="Steering Wheel", wear=1.1)
    b.material("grip", kind="vinyl", color=(0.05, 0.045, 0.04), rough=0.6, under=(0.2, 0.18, 0.15))
    b.material("hub", kind="plastic", color=(0.07, 0.065, 0.06), rough=0.55)
    rr = 0.185
    n = 28
    ring = [(rr * math.cos(2 * math.pi * i / n), 0.0, rr * math.sin(2 * math.pi * i / n)) for i in range(n)]
    b.tube(ring, 0.017, "grip", 8, closed=True)
    for a in (0, 180, 270):
        t = math.radians(a)
        b.tube([(0, 0.02, 0), (rr * math.cos(t) * 0.95, 0.0, rr * math.sin(t) * 0.95)], 0.013, "hub", 6)
    with b.at(rot=(-90, 0, 0)):
        b.lathe([(0.0, -0.035), (0.06, -0.03), (0.065, 0.0), (0.05, 0.04), (0.035, 0.08)], "hub", 16, hard=50)
    b.collider((-rr, -0.04, -rr), (rr, 0.08, rr))
    return b


def build(variant="wheel"):
    return {"wheel": wheel, "steer": steer}[variant]()
