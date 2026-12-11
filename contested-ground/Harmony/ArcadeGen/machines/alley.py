"""ALLEY ROLLER: a vintage alley bowling redemption game (roll wooden balls up a lane, hop them
into scoring rings). Three blocks long, with the old solid-sided hood instead of netting."""
from cgarcade.build import Builder

from . import parts

VIEWS = ((-30, 24), (148, 20))

HX = 0.40
Y0, YL, Y1 = -1.45, 0.50, 1.45  # player end, end of the lane, back


def number(b, i, x, y, s=0.075):
    b.quad((x - s / 2, y - s / 2, 0.002), (x + s / 2, y - s / 2, 0.002), (x + s / 2, y + s / 2, 0.002), (x - s / 2, y + s / 2, 0.002),
           "numbers", art=(i / 6, 0, (i + 1) / 6, 1))


def ring(b, x, y, r, hole=None):
    with b.at(loc=(x, y, 0)):
        b.tube(parts.ring_pts(r, 18, 0.012), 0.012, "ring", 5, closed=True)
    if hole:
        hx, hy, hr = hole
        with b.at(loc=(hx, hy, 0.0015)):
            b.lathe([(hr, 0), (0, 0)], "hole", 14)


def build():
    b = Builder("arcadeAlleyRoller")
    b.block = dict(dim=(1, 2, 3), title="Alley Roller", wear=1.2)
    b.material("body", kind="laminate", color=(0.55, 0.47, 0.32))
    b.material("side_art", kind="print", image="alley_side.png")
    b.material("lane", kind="wood", wood=((0.58, 0.42, 0.22), (0.42, 0.28, 0.13)), grain="y", rough=0.25, scratch=0.9, chips=0.2)
    b.material("rail", kind="laminate", color=(0.03, 0.03, 0.03), scratch=0.8)
    b.material("hood", kind="laminate", color=(0.42, 0.045, 0.035), chips=0.7)
    b.material("board", kind="felt", color=(0.07, 0.085, 0.075))
    b.material("ring", kind="plastic", color=(0.72, 0.68, 0.55), scratch=0.9)
    b.material("hole", kind="plastic", color=(0.008, 0.008, 0.008), rough=0.9, dust=0.2)
    b.material("numbers", kind="print", image="alley_numbers.png", chips=0.2, peel=0.2, under=(0.07, 0.085, 0.075))
    b.material("header", kind="plexi", image="alley_header.png")
    b.material("display", kind="plexi", image="score_display.png", fade=0.0)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)
    b.material("ball", kind="wood", wood=((0.36, 0.16, 0.07), (0.22, 0.09, 0.04)), grain="x", rough=0.3, chips=0.4, scratch=0.9)

    # lane cabinet with art down both sides
    side = [(Y0, 0.0), (YL, 0.0), (YL, 0.80), (Y0, 0.68)]
    b.extrude(side, -HX, HX, "body", cap_mat="side_art", cap_art=True, skip_edges={0, 1, 2}, cap_texel=1.2)
    with b.surface(side[3], side[2]) as ln:
        for x0, x1 in ((-HX, -0.31), (0.31, HX)):
            b.box((x0, 0, 0), (x1, ln, 0.05), "rail", skip="D")
        b.quad((-0.31, 0, 0), (0.31, 0, 0), (0.31, ln - 0.24, 0), (-0.31, ln - 0.24, 0), "lane", texel=1.2)
        # the hop at the end of the lane
        b.quad((-0.31, ln - 0.24, 0), (0.31, ln - 0.24, 0), (0.31, ln, 0.11), (-0.31, ln, 0.11), "lane")
        with b.at(loc=(0.12, 0.62, 0.04)):
            b.sphere(0.04, "ball", 12, 8)

    # front: ball trough and coin door
    with b.surface((Y0, 0.0), (Y0, 0.68)):
        b.box((-0.34, 0.27, 0), (-0.02, 0.47, 0.004), "metal_black", skip="D")
        b.box((-0.32, 0.29, 0.004), (-0.04, 0.45, 0.0045), "hole", skip="D")
        b.box((-0.34, 0.24, 0), (-0.02, 0.27, 0.05), "metal_black", skip="D")
        for i in range(3):
            with b.at(loc=(-0.28 + i * 0.085, 0.31, 0.035)):
                b.sphere(0.04, "ball", 12, 8)
        parts.coin_door(b, 0.06, 0.2, w=0.28, h=0.34, slots=1)

    # cabinet under the target board, hood sides, back and roof
    b.box((-HX, YL, 0.0), (HX, Y1, 0.62), "body", skip="DTF", texel=0.7)
    hood = [(YL, 0.62), (Y1, 0.62), (Y1, 1.98), (1.00, 1.98), (YL, 1.22)]
    for x0, x1 in ((-HX, -HX + 0.02), (HX - 0.02, HX)):
        b.extrude(hood, x0, x1, "hood", skip_edges={0}, texel=0.8)
    b.box((-HX + 0.02, Y1 - 0.02, 0.62), (HX - 0.02, Y1, 1.98), "hood", skip="DLR", texel=0.7)
    b.box((-HX + 0.02, 1.0, 1.96), (HX - 0.02, Y1 - 0.02, 1.98), "hood", skip="LRB", texel=0.6)
    b.box((-HX + 0.02, 0.985, 1.70), (HX - 0.02, 1.03, 1.96), "hood", skip="LRT", mats={"F": "header"}, art={"F": True},
          texels={"F": 1.6})
    b.box((-0.17, 0.99, 1.58), (0.17, 1.03, 1.70), "metal_black", skip="T", mats={"F": "display"}, art={"F": True})

    # target board
    with b.surface((YL, 0.86), (Y1 - 0.02, 1.62)) as ln:
        b.quad((-HX + 0.02, 0, 0), (HX - 0.02, 0, 0), (HX - 0.02, ln, 0), (-HX + 0.02, ln, 0), "board")
        ring(b, 0, 0.40, 0.30, (0, 0.17, 0.05))
        ring(b, 0, 0.43, 0.19, (0, 0.295, 0.042))
        ring(b, 0, 0.45, 0.10, (0, 0.45, 0.08))
        ring(b, 0, 0.80, 0.085, (0, 0.80, 0.068))
        ring(b, 0, 1.00, 0.075, (0, 1.00, 0.06))
        ring(b, -0.27, 1.07, 0.06, (-0.27, 1.07, 0.047))
        ring(b, 0.27, 1.07, 0.06, (0.27, 1.07, 0.047))
        number(b, 0, -0.215, 0.26)
        number(b, 1, -0.125, 0.36, 0.065)
        number(b, 2, 0.0, 0.59, 0.06)
        number(b, 3, 0.15, 0.80)
        number(b, 4, 0.14, 0.97)
        number(b, 5, -0.27, 0.96, 0.07)
        number(b, 5, 0.27, 0.96, 0.07)

    b.collider((-HX, Y0, 0.0), (HX, YL, 0.9))
    b.collider((-HX, YL, 0.0), (HX, Y1, 1.98))
    return b
