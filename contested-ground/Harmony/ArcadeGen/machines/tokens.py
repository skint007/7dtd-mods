"""A token change machine: a steel box with a bill acceptor and a token cup."""
from cgarcade.build import Builder

from . import parts

HX, YF, YB, TOP = 0.28, -0.2, 0.25, 1.55


def build():
    b = Builder("arcadeTokens")
    b.block = dict(dim=(1, 2, 1), title="Token Machine", wear=1.3)
    b.material("body", kind="paint_metal", color=(0.1, 0.135, 0.19), rust=0.75, chips=0.7)
    b.material("decal", kind="print", image="tokens_front.png", under="steel", peel=0.6, backing=(0.1, 0.135, 0.19))
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome", rust=0.4)
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("lamp", kind="plastic", color=(0.05, 0.3, 0.08), rough=0.2)
    b.material("hole", kind="plastic", color=(0.008, 0.008, 0.008), rough=0.9, dust=0.2)

    b.box((-HX + 0.02, YF + 0.02, 0.0), (HX - 0.02, YB - 0.02, 0.08), "metal_black", skip="DT", texel=0.6)
    b.box((-HX, YF, 0.08), (HX, YB, TOP), "body", skip="D", texels={"B": 0.6, "T": 0.7})
    b.box((-HX - 0.01, YF - 0.01, TOP), (HX + 0.01, YB + 0.01, TOP + 0.02), "body")

    with b.surface((YF, 0.08), (YF, TOP)) as h:
        # the door: a seam all round, hinge and lock
        b.box((-HX + 0.03, 0.03, 0), (HX - 0.03, h - 0.03, 0.004), "body", skip="D")
        with b.at(loc=(-HX + 0.036, 0.1, 0.006), rot=(-90, 0, 0)):
            b.cyl(0.006, h - 0.2, "chrome", 8)
        with b.at(loc=(0.2, 0.72, 0.004)):
            b.lathe([(0.014, 0), (0.014, 0.004), (0.009, 0.008), (0, 0.008)], "chrome", 12)
        b.quad((-0.19, h - 0.66, 0.0048), (0.19, h - 0.66, 0.0048), (0.19, h - 0.09, 0.0048), (-0.19, h - 0.09, 0.0048), "decal",
               art=True, texel=1.5)
        # bill acceptor
        b.rbox((-0.09, 0.56, 0.004), (0.09, 0.71, 0.03), 0.01, "black_plastic", segs=1)
        b.box((-0.065, 0.6, 0.03), (0.065, 0.63, 0.0305), "hole", skip="D")
        b.box((-0.07, 0.65, 0.03), (0.07, 0.675, 0.032), "lamp", skip="D")
        # token cup
        b.box((-0.13, 0.25, 0.004), (0.13, 0.44, 0.012), "chrome", skip="D")
        b.box((-0.11, 0.27, 0.012), (0.11, 0.42, 0.0125), "hole", skip="D")
        b.box((-0.12, 0.25, 0.012), (0.12, 0.275, 0.05), "chrome", skip="D")
        parts.slats(b, -0.16, 0.06, 0.16, 0.16, 4, "metal_black")

    b.collider((-HX, YF, 0.0), (HX, YB, TOP + 0.02))
    return b
