"""GOPHER GULCH: a whack-a-gopher redemption game with a few gophers stuck halfway up."""
from cgarcade.build import Builder

from . import parts

VIEWS = ((-34, 24), (146, 18))
HX = 0.47
YF, YB, Y1 = -0.45, 0.27, 0.45  # front, foot of the back board, back


def gopher(b, x, y, up=0.02):
    with b.at(loc=(x, y, up)):
        b.sphere(0.068, "gopher", 12, 8, squash=1.15)
        with b.at(loc=(0, -0.052, 0.012)):
            b.sphere(0.034, "snout", 8, 6, squash=0.8)
            with b.at(loc=(0, -0.028, 0.012)):
                b.sphere(0.011, "black_plastic", 6, 4)
            b.box((-0.012, -0.031, -0.03), (0.012, -0.024, -0.006), "tooth", skip="B")
        for sx in (-1, 1):
            with b.at(loc=(sx * 0.045, 0.01, 0.062)):
                b.sphere(0.018, "gopher", 6, 4)
            with b.at(loc=(sx * 0.026, -0.058, 0.04)):
                b.sphere(0.009, "black_plastic", 6, 4)


def build():
    b = Builder("arcadeWhack")
    b.block = dict(dim=(1, 2, 1), title="Whack-a-Gopher (Gopher Gulch)", wear=1.2)
    b.material("body", kind="laminate", color=(0.45, 0.05, 0.035))
    b.material("front", kind="print", image="gopher_front.png")
    b.material("top", kind="print", image="gopher_top.png", rough=0.4, scratch=1.0, peel=0.3, backing=(0.3, 0.22, 0.13))
    b.material("back", kind="plexi", image="gopher_back.png")
    b.material("display", kind="plexi", image="score_display.png", fade=0.0)
    b.material("hole", kind="plastic", color=(0.008, 0.008, 0.008), rough=0.9, dust=0.2)
    b.material("gopher", kind="plastic", color=(0.27, 0.15, 0.07), rough=0.5, scratch=1.2)
    b.material("snout", kind="plastic", color=(0.58, 0.44, 0.27), rough=0.5, scratch=1.2)
    b.material("tooth", kind="plastic", color=(0.72, 0.7, 0.62))
    b.material("mallet", kind="vinyl", color=(0.5, 0.05, 0.035), chips=0.7)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)

    b.box((-HX, YF, 0.0), (HX, Y1, 0.80), "body", skip="DT", texels={"B": 0.6})
    with b.surface((YF, 0.0), (YF, 0.80)):
        b.quad((-HX, 0.29, 0.0008), (HX, 0.29, 0.0008), (HX, 0.76, 0.0008), (-HX, 0.76, 0.0008), "front", art=True, texel=1.4)
        parts.coin_door(b, 0.16, 0.04, w=0.24, h=0.22, slots=2)

    # sloping play deck
    wedge = [(YF, 0.80), (YB, 0.80), (YB, 0.97)]
    b.extrude(wedge, -HX, HX, "body", skip_edges={0, 1, 2})
    with b.surface(wedge[0], wedge[2]) as ln:
        b.quad((-HX, 0, 0), (HX, 0, 0), (HX, ln, 0), (-HX, ln, 0), "top", art=True, texel=1.5)
        holes = [(-0.29, 0.2), (0.0, 0.17), (0.29, 0.2), (-0.15, 0.5), (0.15, 0.5)]
        for x, y in holes:
            with b.at(loc=(x, y, 0.001)):
                b.lathe([(0.085, 0), (0, 0)], "hole", 16)
                b.lathe([(0.098, 0), (0.098, 0.006), (0.085, 0.009), (0.083, 0.0)], "black_plastic", 16)
        gopher(b, 0.0, 0.17, 0.03)
        gopher(b, -0.15, 0.5, 0.0)
        gopher(b, 0.29, 0.2, -0.02)
        # the mallet, still on its cord
        with b.at(loc=(0.3, 0.52, 0.045), rot=(0, 0, 35)):
            with b.at(rot=(0, 90, 0)):
                b.cyl(0.045, 0.12, "mallet", 12)
            with b.at(loc=(0.06, 0, 0), rot=(90, 0, 0)):
                b.cyl(0.012, 0.24, "black_plastic", 8)
        b.tube([(0.2, 0.34, 0.012), (0.32, 0.2, 0.006), (0.4, 0.08, 0.006), (0.44, 0.01, 0.006)], 0.005, "black_plastic", 5)

    # back board: art, score display, speaker
    b.box((-HX, YB, 0.80), (HX, Y1, 1.90), "body", skip="D", texels={"B": 0.6, "T": 0.5})
    with b.surface((YB, 0.97), (YB, 1.90)) as h:
        b.quad((-HX, h - 0.5, 0.0008), (HX, h - 0.5, 0.0008), (HX, h - 0.03, 0.0008), (-HX, h - 0.03, 0.0008), "back", art=True, texel=1.5)
        b.box((-0.16, 0.25, 0), (0.16, 0.37, 0.012), "metal_black", skip="D", mats={"T": "display"}, art={"T": True})
        parts.slats(b, -0.36, 0.06, -0.2, 0.2, 5, "metal_black")
        parts.slats(b, 0.2, 0.06, 0.36, 0.2, 5, "metal_black")

    b.collider((-HX, YF, 0.0), (HX, Y1, 0.97))
    b.collider((-HX, YB, 0.97), (HX, Y1, 1.90))
    return b
