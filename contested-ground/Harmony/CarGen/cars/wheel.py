"""The parts every car shares, each a model of its own so the game can turn it:

- wheels: a tyre on a rim, radius R and WIDTH wide, the axle along x through the origin and the
  outside face on +x (the Unity script mirrors the wheels on the car's other side and scales the
  model to each car's tyre). Styles: "alloy" (five spokes), "multi" (ten thin spokes), "steel"
  (a pressed steel wheel with a hubcap), "truck" (a deep steel wheel with eight lugs), "trucka"
  (the same wheel in bright aluminium with round hand holes).
- steer: a steering wheel centred on the origin, its rim in the xz plane. The Unity script mounts
  it with +y toward the driver (the hub's pad) and -y toward the dash, where the car's own
  column meets it.
"""
import math

from cgarcade.build import Builder

R, WIDTH = 0.33, 0.22
VIEWS = ((60, 10), (-60, 20))
LOOK = ((62, 8), (90, 0))
STYLES = ("alloy", "multi", "steel", "truck", "trucka")
NAMES = {"alloy": "cgCarWheel", "multi": "cgCarWheelMulti", "steel": "cgCarWheelSteel", "truck": "cgCarWheelTruck",
         "trucka": "cgCarWheelTruckAlu"}  # carbake.load_car and CarBundle.cs know these names too


def _tyre(b, rim_r, hw):
    """The tyre's section revolved about the axle: square shoulders rounded off, a slightly
    bulged side wall, three grooves round the tread."""
    sw = 0.012  # how far the side wall bulges past the tread's edge
    te = hw - 0.022  # tread half width
    sec = [(rim_r, -hw + 0.012), (rim_r + 0.012, -hw + 0.002), (rim_r + 0.05, -hw - sw * 0.6), (R - 0.07, -hw - sw),
           (R - 0.035, -hw - sw * 0.5), (R - 0.014, -hw + 0.006), (R - 0.004, -te), (R, -te + 0.012)]
    for g in (-0.5, 0.0, 0.5):
        c = g * te * 1.05
        sec += [(R, c - 0.012), (R - 0.008, c - 0.008), (R - 0.008, c + 0.008), (R, c + 0.012)]
    sec += [(R, te - 0.012), (R - 0.004, te), (R - 0.014, hw - 0.006), (R - 0.035, hw + sw * 0.5), (R - 0.07, hw + sw),
            (rim_r + 0.05, hw + sw * 0.6), (rim_r + 0.012, hw - 0.002), (rim_r, hw - 0.012)]
    b.lathe(sec, "tyre", 36, hard=40)


def _spoke(b, ang, r0, r1, w0, w1, z0, z1, t, mat, bow=0.0, ang1=None):
    """A tapered bar from the hub (r0, half width w0, height z0 along the axle) out to the rim,
    swinging from angle ang at the hub to ang1 at the rim."""
    ang1 = ang if ang1 is None else ang1
    n = 4
    rows = []
    for k in range(n + 1):
        u = k / n
        rr = r0 + (r1 - r0) * u
        w = w0 + (w1 - w0) * u
        z = z0 + (z1 - z0) * u + bow * 4 * u * (1 - u)
        rows.append((rr, w, z, ang + (ang1 - ang) * u))

    def p(row, sgn, dz=0.0, k=1.0):
        rr, w, z, a = row
        ca, sa = math.cos(a), math.sin(a)
        return (rr * ca - sgn * w * k * sa, rr * sa + sgn * w * k * ca, z - dz)

    for ra, rb in zip(rows[:-1], rows[1:]):
        b.face([p(ra, -1), p(rb, -1), p(rb, 1), p(ra, 1)], mat)
        b.face([p(ra, 1), p(rb, 1), p(rb, 1, t, 0.8), p(ra, 1, t, 0.8)], mat, texel=0.6)
        b.face([p(rb, -1), p(ra, -1), p(ra, -1, t, 0.8), p(rb, -1, t, 0.8)], mat, texel=0.6)


def wheel(style="alloy"):
    b = Builder(NAMES[style])
    b.block = dict(title="Car Wheel", wear=1.1)
    def mat(key, **kw):
        b.material(key, live=True, floor_dirt=0.0, **kw)

    mat("tyre", kind="rubber", color=(0.022, 0.022, 0.022), rough=0.88)
    mat("rim", kind="metal", color=(0.62, 0.63, 0.65), rough=0.32, rust=0.12, scratch=0.5)
    mat("steel", kind="paint_metal", color=(0.07, 0.07, 0.075), rough=0.5, rust=0.6, chips=0.4)
    mat("cap", kind="chrome", rust=0.2)
    mat("disc", kind="metal", color=(0.35, 0.33, 0.32), rough=0.5, rust=0.7)
    mat("dark", kind="paint_metal", color=(0.02, 0.02, 0.02), rough=0.9, rust=0.5)
    hw = WIDTH / 2
    alloy = style in ("alloy", "multi")
    rim_r = 0.225 if alloy else 0.205
    face = hw - 0.02  # where the wheel's face sits along the axle
    with b.at(rot=(0, 90, 0)):
        _tyre(b, rim_r, hw)
        # the rim: outer lip, the barrel, inner lip. Each profile runs the way that turns its faces
        # toward the eye: the lip and the barrel toward the axle and outboard, the disc outboard
        bright = alloy or style == "trucka"
        truck = style in ("truck", "trucka")
        lip = "rim" if bright else "steel"
        b.lathe([(rim_r - 0.022, face - 0.03), (rim_r - 0.012, face + 0.004), (rim_r - 0.002, hw - 0.004), (rim_r + 0.004, hw - 0.012)][::-1],
                lip, 36, hard=50)
        b.lathe([(rim_r + 0.004, -hw + 0.012), (rim_r - 0.004, -hw + 0.004), (rim_r - 0.02, -hw + 0.02), (rim_r - 0.022, face - 0.03)][::-1],
                "dark", 24, hard=50)
        # brake disc and hub behind the face
        b.lathe([(0.0, face - 0.075), (0.145, face - 0.075), (0.145, face - 0.095)][::-1], "disc", 24, hard=30)
        with b.at(loc=(0.0, 0.118, face - 0.115)):
            b.box((-0.045, -0.03, 0.0), (0.045, 0.03, 0.06), "steel")
        # the wheel's back, closed both ways: seen from outside between the spokes, and from under
        # the car on the far side's wheels
        b.lathe([(0.0, -hw + 0.03), (rim_r - 0.02, -hw + 0.03)][::-1], "dark", 16)
        b.lathe([(0.0, -hw + 0.028), (rim_r - 0.02, -hw + 0.028)], "dark", 16)
        if style == "alloy":
            for k in range(5):
                a = 2 * math.pi * k / 5 + math.pi / 2
                _spoke(b, a - 0.16, 0.05, rim_r - 0.008, 0.017, 0.014, face - 0.004, face - 0.014, 0.03, "rim", bow=-0.006, ang1=a - 0.2)
                _spoke(b, a + 0.16, 0.05, rim_r - 0.008, 0.017, 0.014, face - 0.004, face - 0.014, 0.03, "rim", bow=-0.006, ang1=a + 0.2)
            b.lathe([(0.075, face - 0.03), (0.07, face - 0.002), (0.05, face + 0.006), (0.0, face + 0.008)], "rim", 20, hard=50)
            for k in range(5):
                a = 2 * math.pi * k / 5 + math.pi / 2 + math.pi / 5
                with b.at(loc=(0.052 * math.cos(a), 0.052 * math.sin(a), face - 0.004)):
                    b.cyl(0.009, 0.012, "cap", 6)
            with b.at(loc=(0, 0, face + 0.006)):
                b.lathe([(0.028, 0), (0.026, 0.006), (0.0, 0.008)], "cap", 12, hard=50)
        elif style == "multi":
            for k in range(10):
                a = 2 * math.pi * k / 10
                _spoke(b, a, 0.04, rim_r - 0.008, 0.014, 0.011, face - 0.002, face - 0.012, 0.028, "rim", bow=-0.008)
            b.lathe([(0.065, face - 0.03), (0.06, face - 0.002), (0.04, face + 0.004), (0.0, face + 0.006)], "rim", 20, hard=50)
            with b.at(loc=(0, 0, face + 0.004)):
                b.lathe([(0.026, 0), (0.024, 0.006), (0.0, 0.008)], "cap", 12, hard=50)
        else:
            deep = 0.035 if truck else 0.012
            # a pressed steel disc, dished, with slots round it
            b.lathe([(rim_r - 0.022, face - 0.03), (rim_r - 0.05, face - 0.02 - deep), (0.13, face - 0.012 - deep),
                     (0.10, face - 0.002 - deep * 0.4), (0.07, face + 0.002), (0.0, face + 0.002)], lip, 28, hard=35)
            slots = {"truck": 8, "trucka": 10}.get(style, 12)
            for k in range(slots):
                a = 2 * math.pi * (k + 0.5) / slots
                rr = (rim_r - 0.05 + 0.13) / 2 + 0.012
                with b.at(loc=(rr * math.cos(a), rr * math.sin(a), face - 0.014 - deep), rot=(0, 0, math.degrees(a))):
                    if style == "trucka":
                        b.cyl(0.017, 0.003, "dark", 10, caps="T")
                    else:
                        b.box((-0.016, -0.011, 0.0), (0.016, 0.011, 0.003), "dark", skip="D")
            nuts = 8 if truck else 5
            for k in range(nuts):
                a = 2 * math.pi * k / nuts
                with b.at(loc=(0.085 * math.cos(a), 0.085 * math.sin(a), face - deep * 0.4)):
                    b.cyl(0.011, 0.016, "cap", 6)
            if truck:
                with b.at(loc=(0, 0, face + 0.002)):
                    b.lathe([(0.06, 0), (0.058, 0.035), (0.04, 0.05), (0.0, 0.052)], "cap" if style == "trucka" else "steel", 14, hard=40)
            else:
                with b.at(loc=(0, 0, face + 0.002)):
                    b.lathe([(0.068, 0), (0.064, 0.012), (0.04, 0.022), (0.0, 0.025)], "cap", 20, hard=50)
    b.collider((-hw, -R, -R), (hw, R, R))
    return b


def steer():
    b = Builder("cgCarSteer")
    b.block = dict(title="Steering Wheel", wear=1.1)
    b.material("grip", kind="vinyl", color=(0.05, 0.045, 0.04), rough=0.6, under=(0.2, 0.18, 0.15), live=True, floor_dirt=0.0)
    b.material("hub", kind="plastic", color=(0.07, 0.065, 0.06), rough=0.55, live=True, floor_dirt=0.0)
    rr = 0.185
    n = 32
    ring = [(rr * math.cos(2 * math.pi * i / n), 0.0, rr * math.sin(2 * math.pi * i / n)) for i in range(n)]
    b.tube(ring, 0.016, "grip", 8, closed=True)
    for a in (0, 180, 270):
        t = math.radians(a)
        b.tube([(0, 0.025, 0), (rr * math.cos(t) * 0.5, 0.012, rr * math.sin(t) * 0.5), (rr * math.cos(t) * 0.96, 0.0, rr * math.sin(t) * 0.96)],
               0.014, "hub", 6)
    with b.at(rot=(-90, 0, 0)):
        b.lathe([(0.0, -0.04), (0.062, -0.034), (0.07, 0.0), (0.066, 0.03), (0.05, 0.046), (0.0, 0.052)], "hub", 18, hard=50)
    b.collider((-rr, -0.04, -rr), (rr, 0.06, rr))
    return b


def build(variant="alloy"):
    if variant == "steer":
        return steer()
    return wheel("alloy" if variant == "wheel" else variant)
