"""Pinball machines: MOTHER LODE and NIGHT HOWLER. Same 1980s table, different artwork and
trim. The playfield glass is gone (the game's prop shader has no see-through), which suits a
looted arcade."""
import math

from cgarcade.build import Builder

from . import parts

TABLES = {
    "motherlode": dict(name="arcadePinballMine", title="Pinball Machine (Mother Lode)", art="motherlode",
                       body=(0.075, 0.035, 0.018), caps=((0.6, 0.05, 0.03), (0.75, 0.55, 0.05)), rubber=(0.7, 0.68, 0.62), wear=1.1),
    "nighthowler": dict(name="arcadePinballHowl", title="Pinball Machine (Night Howler)", art="nighthowler",
                        body=(0.025, 0.025, 0.028), caps=((0.3, 0.06, 0.5), (0.25, 0.6, 0.06)), rubber=(0.05, 0.05, 0.05), wear=0.95),
}

TILT = 6.5
LEN, HW, DEPTH = 1.19, 0.28, 0.42
Y0, Z0 = -0.66, 0.50  # front bottom edge of the cabinet


def bumper(b, x, y, cap):
    with b.at(loc=(x, y, 0)):
        b.lathe([(0.036, 0), (0.036, 0.004), (0.026, 0.01), (0.026, 0.032)], "white_plastic", 12)
        b.lathe([(0.04, 0.032), (0.04, 0.042), (0.032, 0.048), (0, 0.048)], cap, 12)


def post(b, x, y, h=0.028):
    with b.at(loc=(x, y, 0)):
        b.cyl(0.006, h, "chrome", 6, caps="T")
        with b.at(loc=(0, 0, h * 0.45)):
            b.lathe([(0.0075, 0), (0.011, 0.004), (0.0075, 0.008)], "rubber", 6)


VIEWS = ((-32, 34), (150, 22))


def build(variant="motherlode"):
    c = TABLES[variant]
    art = c["art"]
    b = Builder(c["name"])
    b.block = dict(dim=(1, 2, 2), title=c["title"], wear=c["wear"])
    b.material("body", kind="laminate", color=c["body"])
    b.material("side_art", kind="print", image=f"{art}_side.png")
    b.material("inside", kind="laminate", color=(0.02, 0.02, 0.02), chips=0.2)
    b.material("playfield", kind="print", image=f"{art}_playfield.png", rough=0.22, under=(0.55, 0.4, 0.22), chips=0.3, peel=0.35,
               scratch=0.9, backing=(0.5, 0.36, 0.2), dust=0.8, fade=0.35)
    b.material("backglass", kind="plexi", image=f"{art}_backglass.png")
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("steel", kind="metal", rough=0.34)
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("white_plastic", kind="plastic", color=(0.72, 0.7, 0.64))
    b.material("cap_a", kind="plastic", color=c["caps"][0], rough=0.22)
    b.material("cap_b", kind="plastic", color=c["caps"][1], rough=0.22)
    b.material("rubber", kind="rubber", color=c["rubber"])
    b.material("flipper", kind="plastic", color=(0.74, 0.72, 0.66))
    b.material("card", kind="laminate", color=(0.7, 0.68, 0.6), chips=0.2, grime=1.0)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)
    b.material("btn_red", kind="plastic", color=(0.62, 0.03, 0.03))
    b.material("btn_yellow", kind="plastic", color=(0.8, 0.6, 0.04))

    with b.at(loc=(0, Y0, Z0), rot=(TILT, 0, 0)):
        # cabinet: art down both sides, open on top
        b.box((-HW, 0, 0), (HW, LEN, DEPTH), "body", skip="T", mats={"L": "side_art", "R": "side_art"}, art={"L": True, "R": True},
              texels={"L": 1.3, "R": 1.3, "D": 0.4, "B": 0.6})
        pz = DEPTH - 0.07  # playfield level
        w = HW - 0.02
        # inner walls above the playfield, top edges and rails
        b.quad((-w, 0.02, pz), (-w, LEN - 0.02, pz), (-w, LEN - 0.02, DEPTH), (-w, 0.02, DEPTH), "inside", texel=0.6)
        b.quad((w, LEN - 0.02, pz), (w, 0.02, pz), (w, 0.02, DEPTH), (w, LEN - 0.02, DEPTH), "inside", texel=0.6)
        b.quad((-w, LEN - 0.02, pz), (w, LEN - 0.02, pz), (w, LEN - 0.02, DEPTH), (-w, LEN - 0.02, DEPTH), "inside", texel=0.6)
        b.box((-HW, 0.05, DEPTH), (-w, LEN, DEPTH + 0.008), "steel", skip="D")
        b.box((w, 0.05, DEPTH), (HW, LEN, DEPTH + 0.008), "steel", skip="D")
        b.box((-w, LEN - 0.02, DEPTH), (w, LEN, DEPTH + 0.008), "steel", skip="DLR")
        b.rbox((-HW - 0.004, -0.004, DEPTH - 0.012), (HW + 0.004, 0.055, DEPTH + 0.022), 0.012, "chrome")   # lockdown bar

        with b.at(loc=(0, 0, pz)):
            b.quad((-w, 0.02, 0), (w, 0.02, 0), (w, LEN - 0.02, 0), (-w, LEN - 0.02, 0), "playfield", art=True, texel=1.6)
            # apron with two instruction cards
            apron = [(0.02, 0.0), (0.2, 0.0), (0.2, 0.012), (0.02, 0.05)]
            b.extrude(apron, -w, w, "metal_black", skip_edges={0}, caps="")
            with b.surface(apron[3], apron[2]) as h:
                for cx in (-0.13, 0.11):
                    b.quad((cx - 0.075, h * 0.2, 0.0006), (cx + 0.075, h * 0.2, 0.0006), (cx + 0.075, h * 0.85, 0.0006),
                           (cx - 0.075, h * 0.85, 0.0006), "card")
            # shooter lane wall and a ball waiting in the lane
            b.box((w - 0.05, 0.2, 0), (w - 0.044, 0.92, 0.026), "steel", skip="D")
            with b.at(loc=(w - 0.024, 0.235, 0.0135)):
                b.sphere(0.0135, "chrome", 10, 6)
            # flippers
            for sx in (-1, 1):
                with b.at(loc=(sx * 0.105 - 0.025, 0.285, 0.006), rot=(0, 0, -28 * sx)):
                    with b.at(scale=(-sx, 1, 1)):
                        b.rbox((-0.006, -0.011, 0), (0.078, 0.011, 0.02), 0.006, "flipper", segs=1)
                        b.box((0.0, -0.0125, 0.006), (0.074, 0.0125, 0.014), "cap_a", skip="LRDT")
                # slingshots
                tri = [(sx * 0.2 - 0.025, 0.36), (sx * 0.2 - 0.025, 0.5), (sx * 0.125 - 0.025, 0.36)]
                if sx < 0:  # counter-clockwise seen from above
                    tri.reverse()
                b.face([(x, y, 0.03) for x, y in tri], "cap_b")
                for x, y in tri:
                    post(b, x, y, 0.03)
                # inlane guide
                b.tube([(sx * 0.232 - 0.025, 0.56, 0.022), (sx * 0.232 - 0.025, 0.36, 0.022), (sx * 0.15 - 0.025, 0.31, 0.022)], 0.0035, "chrome", 5)
            # pop bumpers and a drop-target bank
            bumper(b, -0.09, 0.86, "cap_a")
            bumper(b, 0.05, 0.9, "cap_b")
            bumper(b, -0.02, 0.77, "cap_a")
            for i in range(4):
                b.box((-0.215, 0.6 + i * 0.03, 0), (-0.205, 0.625 + i * 0.03, 0.028), "cap_b" if i % 2 else "white_plastic", skip="D")
            for x, y in ((-0.16, 0.98), (0.0, 1.02), (0.13, 0.99), (0.17, 0.7), (-0.2, 0.74), (0.12, 0.62)):
                post(b, x, y)
            # curved rail across the top
            arc = [(-w + 0.01 + (w * 2 - 0.07) * t, 1.0 + 0.14 * math.sin(math.pi * (0.15 + 0.7 * t)), 0.02) for t in [i / 8 for i in range(9)]]
            b.tube(arc, 0.004, "chrome", 5)

        # front: coin door, start button, plunger, flipper buttons
        with b.surface((0.0, 0.0), (0.0, DEPTH)):
            parts.coin_door(b, -0.14, 0.04, w=0.28, h=0.3, slots=2)
            parts.button(b, -0.22, DEPTH * 0.72, "btn_yellow", r=0.014)
            with b.at(loc=(0.225, DEPTH * 0.72, 0)):
                b.lathe([(0.016, 0), (0.016, 0.004), (0.006, 0.004), (0.006, 0.05)], "chrome", 8)
                with b.at(loc=(0, 0, 0.05)):
                    b.lathe([(0.012, 0), (0.016, 0.006), (0.016, 0.03), (0, 0.034)], "black_plastic", 10)
        for sx, turn in ((1, 90), (-1, -90)):
            with b.at(loc=(sx * HW, 0.09, DEPTH * 0.72), rot=(0, sx * 90, 0)):
                parts.button(b, 0, 0, "btn_red", r=0.014)

    # legs with bolt plates and levellers
    back_z = Z0 + math.sin(math.radians(TILT)) * LEN
    for sx in (-1, 1):
        for y, top in ((Y0 + 0.02, Z0 + 0.3), (Y0 + LEN * math.cos(math.radians(TILT)) - 0.055, back_z + 0.3)):
            x0, x1 = (HW - 0.012, HW + 0.03) if sx > 0 else (-HW - 0.03, -HW + 0.012)
            b.box((x0, y - 0.03 if y < 0 else y, 0.03), (x1, y + 0.012 if y < 0 else y + 0.045, top), "steel", skip="D")
            cx = (x0 + x1) / 2
            cy = y - 0.009 if y < 0 else y + 0.022
            with b.at(loc=(cx, cy, 0)):
                b.lathe([(0.02, 0), (0.02, 0.012), (0.008, 0.016), (0.008, 0.03)], "black_plastic", 8)

    # backbox on a short neck
    top_back = back_z + math.cos(math.radians(TILT)) * DEPTH
    by0, by1 = 0.36, 0.60
    b.box((-0.24, by0 + 0.03, top_back - 0.12), (0.24, by1 - 0.02, top_back + 0.07), "body", skip="DT", texel=0.6)
    bz0, bz1 = top_back + 0.07, top_back + 0.79
    bw = 0.36
    b.box((-bw, by0, bz0), (bw, by1, bz1), "body", skip="F", texels={"B": 0.6, "T": 0.6, "D": 0.4})
    f = 0.022
    with b.surface((by0, bz0), (by0, bz1)) as h:
        parts.frame(b, (-bw, 0), (bw, h), (-bw + f, f), (bw - f, h - f), "metal_black")
        b.quad((-bw + f, f, -0.006), (bw - f, f, -0.006), (bw - f, h - f, -0.006), (-bw + f, h - f, -0.006), "backglass", art=True, texel=1.6)
        for q in (((-bw + f, h - f, 0), (-bw + f, f, 0), (-bw + f, f, -0.006), (-bw + f, h - f, -0.006)),
                  ((bw - f, f, 0), (bw - f, h - f, 0), (bw - f, h - f, -0.006), (bw - f, f, -0.006))):
            b.quad(*q, "metal_black", texel=0.5)
    with b.surface((by1, bz1), (by1, bz0)) as h:
        parts.slats(b, -0.2, h * 0.7, 0.2, h * 0.85, 4, "metal_black")
        with b.at(loc=(0.28, h * 0.5, 0)):
            b.lathe([(0.012, 0), (0.012, 0.004), (0, 0.004)], "chrome", 10)

    b.collider((-HW - 0.03, Y0 - 0.01, 0.0), (HW + 0.03, 0.56, top_back + 0.02))
    b.collider((-bw, by0, top_back - 0.12), (bw, by1, bz1))
    return b
