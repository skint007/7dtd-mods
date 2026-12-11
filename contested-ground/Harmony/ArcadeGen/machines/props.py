"""Casino floor pieces that aren't games you sit at: the big-six money wheel, a slot stool and a
progressive jackpot sign made to stand on top of a row of slot machines."""
import math

from cgarcade.build import Builder

from . import parts


def _base_materials(b):
    b.material("chrome", kind="chrome")
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)


def wheel():
    b = Builder("casinoMoneyWheel")
    b.block = dict(dim=(2, 3, 1), title="Money Wheel", wear=1.15)
    _base_materials(b)
    b.material("face", kind="print", image="bigsix_wheel.png", under=None, rough=0.3, chips=0.0, peel=0.0, fade=0.45, dust=0.6)
    b.material("rim", kind="wood", wood=((0.3, 0.14, 0.05), (0.13, 0.055, 0.02)), grain="z", rough=0.3, chips=0.4, under="board")
    b.material("gold", kind="chrome", color=(0.78, 0.6, 0.28), rust=0.15)
    b.material("cabinet", kind="laminate", color=(0.3, 0.035, 0.03))
    b.material("leather", kind="vinyl", color=(0.12, 0.06, 0.03), rough=0.6, under=(0.3, 0.2, 0.1))

    # the counter it stands on
    b.box((-0.5, -0.3, 0.07), (0.5, 0.3, 0.92), "cabinet", skip="D", texels={"T": 0.6, "B": 0.5})
    b.box((-0.48, -0.28, 0.0), (0.48, 0.28, 0.07), "metal_black", skip="DT", texel=0.5)
    b.box((-0.51, -0.31, 0.92), (0.51, 0.31, 0.95), "gold", skip="", texels={"D": 0.3})
    with b.surface((-0.3, 0.07), (-0.3, 0.92)) as h:
        b.box((-0.42, 0.06, 0), (0.42, h - 0.06, 0.006), "cabinet", skip="D")
        for z in (0.1, h - 0.1):
            b.box((-0.42, z - 0.008, 0.006), (0.42, z + 0.008, 0.01), "gold", skip="D", texel=0.5)
        with b.at(loc=(0.34, h * 0.55, 0.006)):
            b.lathe([(0.012, 0), (0.012, 0.004), (0.008, 0.007), (0, 0.007)], "chrome", 12)
    # the post behind the wheel and the gooseneck that holds the clapper over the top
    b.box((-0.06, 0.12, 0.95), (0.06, 0.24, 2.0), "metal_black", skip="D", texel=0.6)
    cz, R = 1.85, 0.72
    b.tube([(0, 0.18, 2.0), (0, 0.18, 2.62), (0, 0.12, 2.67), (0, -0.07, 2.67)], 0.018, "metal_black", 8)
    b.box((-0.014, -0.085, 2.48), (0.014, -0.07, 2.66), "leather", texel=0.6)

    with b.at(loc=(0, 0.12, cz), rot=(90, 0, 0)):
        b.cyl(0.035, 0.1, "chrome", 12, caps="")
    with b.at(loc=(0, 0.02, cz), rot=(90, 0, 0)):  # local z points at the players (-y)
        n = 108
        b.cyl(R, 0.05, "rim", n // 2, caps="D")
        pts = [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n), 0.05) for i in range(n)]
        b.face(pts, "face", [(0.5 + x / (2 * R), 0.5 + y / (2 * R)) for x, y, _ in pts], texel=2.2)
        b.tube(parts.ring_pts(R, 54, 0.05), 0.012, "gold", 6, closed=True)
        # a peg between every two segments (the art's segment 0 is centred at the top)
        for i in range(54):
            a = math.radians(90 + 180 / 54 - 360 * i / 54)
            with b.at(loc=(0.66 * R / 0.72 * math.cos(a), 0.66 * R / 0.72 * math.sin(a), 0.05)):
                b.cyl(0.0055, 0.04, "chrome", 6, caps="T")
        with b.at(loc=(0, 0, 0.05)):
            b.lathe([(0.075, 0), (0.07, 0.015), (0.045, 0.035), (0, 0.045)], "gold", 16)

    b.collider((-0.51, -0.31, 0.0), (0.51, 0.31, 0.95))
    b.collider((-0.06, 0.12, 0.95), (0.06, 0.24, cz - R))
    b.collider((-R - 0.02, -0.09, cz - R - 0.02), (R + 0.02, 0.24, 2.69))
    return b


def stool():
    b = Builder("casinoSlotStool")
    b.block = dict(dim=(1, 1, 1), title="Slot Stool", wear=1.2)
    _base_materials(b)
    b.material("seat", kind="vinyl", color=(0.42, 0.04, 0.04), rough=0.4)

    b.lathe([(0.0, 0.0), (0.23, 0.0), (0.23, 0.012), (0.2, 0.03), (0.06, 0.05), (0.0, 0.052)], "metal_black", 24)
    with b.at(loc=(0, 0, 0.05)):
        b.cyl(0.03, 0.58, "chrome", 12, caps="")
    b.tube(parts.ring_pts(0.17, 20, 0.3), 0.01, "chrome", 6, closed=True)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        b.tube([(0.03 * math.cos(a), 0.03 * math.sin(a), 0.33), (0.17 * math.cos(a), 0.17 * math.sin(a), 0.3)], 0.008, "chrome", 6)
    with b.at(loc=(0, 0, 0.62)):
        b.cyl(0.16, 0.02, "chrome", 20)
    b.lathe([(0.0, 0.64), (0.19, 0.64), (0.21, 0.655), (0.216, 0.69), (0.206, 0.722), (0.17, 0.737), (0.0, 0.742)], "seat", 28, hard=60)
    # a low curved back, centred on +y (the stool faces -y)
    a0, sweep = 15.0, 150.0
    prof = [(0.17, 0.8), (0.215, 0.8), (0.215, 0.99), (0.17, 0.99), (0.17, 0.8)]
    with b.at(rot=(0, 0, a0)):
        b.lathe(prof, "seat", 16, sweep=sweep, hard=40)
    for ang, sign in ((a0, -1), (a0 + sweep, 1)):
        a = math.radians(ang)
        pts = [(r * math.cos(a), r * math.sin(a), z) for r, z in prof[:4]]
        # the cap faces away from the back, round the circle
        out = (sign * -math.sin(a), sign * math.cos(a))
        e1 = [pts[1][i] - pts[0][i] for i in range(3)]
        e2 = [pts[2][i] - pts[0][i] for i in range(3)]
        nx, ny = e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2]
        if nx * out[0] + ny * out[1] < 0:
            pts.reverse()
        b.face(pts, "seat", texel=0.5)
    for ang in (60, 120):
        a = math.radians(ang)
        b.tube([(0.12 * math.cos(a), 0.12 * math.sin(a), 0.62), (0.19 * math.cos(a), 0.19 * math.sin(a), 0.7),
                (0.19 * math.cos(a), 0.19 * math.sin(a), 0.81)], 0.009, "chrome", 6)
    b.collider((-0.23, -0.23, 0.0), (0.23, 0.23, 0.99))
    return b


def jackpot():
    b = Builder("casinoJackpotSign")
    b.block = dict(dim=(2, 1, 1), title="Progressive Jackpot Sign", wear=1.1)
    _base_materials(b)
    b.material("body", kind="paint_metal", color=(0.05, 0.02, 0.02), rust=0.45)
    b.material("header", kind="plexi", image="jackpot_header.jpg")
    b.material("digits", kind="plexi", image="jackpot_digits.png", rough=0.08, fade=0.0)
    b.material("bulb", kind="plastic", color=(0.78, 0.7, 0.45), rough=0.1, dust=0.9)
    b.material("bulb_dead", kind="plastic", color=(0.12, 0.1, 0.08), rough=0.2, dust=0.9)

    hx, y0, y1, z0, z1 = 0.96, -0.09, 0.11, 0.04, 0.74
    # The sign stands on the two slots below it, whose cabinets end 0.14-0.42 m under this block.
    # A post over the middle of each cabinet comes down behind it (cabinet backs are at y <= 0.26)
    # to 0.45 m below the block, with an arm forward to the sign's back.
    py0, py1, pz0 = 0.27, 0.31, -0.45
    for x in (-0.5, 0.5):
        b.box((x - 0.02, py0, pz0), (x + 0.02, py1, z1 - 0.1), "metal_black", texel=0.5)
        for az in (0.1, z1 - 0.2):
            b.box((x - 0.015, y1, az), (x + 0.015, py0, az + 0.03), "metal_black", skip="FB", texel=0.5)
    b.box((-hx, y0, z0), (hx, y1, z1), "body", skip="F", texels={"B": 0.5, "T": 0.6, "D": 0.3})
    with b.surface((y0, z0), (y0, z1)) as h:
        b.quad((-hx, 0, 0), (hx, 0, 0), (hx, h, 0), (-hx, h, 0), "body", texel=0.6)
        ax, ay0, ay1 = 0.915, 0.04, h - 0.04
        b.quad((-ax, ay0, 0.003), (ax, ay0, 0.003), (ax, ay1, 0.003), (-ax, ay1, 0.003), "header", art=True, texel=1.6)
        # the counter sits in the black band along the bottom of the art (its lower 31 %)
        band = ay0 + (ay1 - ay0) * 0.31
        b.quad((-0.52, ay0 + 0.025, 0.005), (0.52, ay0 + 0.025, 0.005), (0.52, band - 0.025, 0.005), (-0.52, band - 0.025, 0.005), "digits",
               art=True, texel=1.4)
        b.box((-hx, h - 0.012, 0), (hx, h, 0.012), "chrome", skip="D", texel=0.4)
        b.box((-hx, 0, 0), (hx, 0.012, 0.012), "chrome", skip="D", texel=0.4)
        # chaser bulbs round the edge; a few are dead, a few are gone
        pts = []
        for i in range(21):
            pts.append((-hx + 0.03 + (2 * hx - 0.06) * i / 20, 0.022))
        for i in range(1, 7):
            pts.append((hx - 0.022, 0.022 + (h - 0.044) * i / 7))
        for i in range(21):
            pts.append((hx - 0.03 - (2 * hx - 0.06) * i / 20, h - 0.022))
        for i in range(1, 7):
            pts.append((-hx + 0.022, h - 0.022 - (h - 0.044) * i / 7))
        for i, (x, y) in enumerate(pts):
            with b.at(loc=(x, y, 0.003)):
                b.cyl(0.011, 0.006, "chrome", 6, caps="T")
                if i % 11 == 7:
                    continue
                with b.at(loc=(0, 0, 0.014)):
                    b.sphere(0.01, "bulb_dead" if i % 5 == 3 else "bulb", 6, 4)
    b.collider((-hx, y0 - 0.03, 0.0), (hx, y1, z1))
    return b


PROPS = {"wheel": wheel, "stool": stool, "jackpot": jackpot}


def build(variant="wheel"):
    return PROPS[variant]()
