"""BUZZER BEATER: an arcade basketball game. Two blocks deep and three high; the netting that
would close in the sides is long gone, leaving the tube frame."""
import math

from cgarcade.build import Builder

from . import parts

VIEWS = ((-36, 12), (146, 14))
HX = 0.45
Y0, YT, Y1 = -1.0, 0.70, 1.0  # player end, front of the tower, back


def build():
    b = Builder("arcadeHoops")
    b.block = dict(dim=(1, 3, 2), title="Basketball Game (Buzzer Beater)", wear=1.15)
    b.material("body", kind="laminate", color=(0.025, 0.05, 0.26))
    b.material("inside", kind="laminate", color=(0.02, 0.02, 0.02), chips=0.2)
    b.material("side_art", kind="print", image="buzzer_side.png")
    b.material("backboard", kind="plexi", image="buzzer_backboard.png", scratch=0.9)
    b.material("header", kind="plexi", image="buzzer_header.png")
    b.material("display", kind="plexi", image="score_display.png", fade=0.0)
    b.material("frame", kind="paint_metal", color=(0.04, 0.07, 0.3), rust=0.8)
    b.material("ramp", kind="vinyl", color=(0.03, 0.03, 0.032), chips=0.3)
    b.material("rim", kind="paint_metal", color=(0.62, 0.16, 0.02), rust=0.7)
    b.material("net", kind="rubber", color=(0.6, 0.58, 0.5))
    b.material("ball", kind="rubber", color=(0.5, 0.17, 0.04), rough=0.7)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)

    # side walls with art, front panel, ball ramp
    wall = [(Y0, 0.0), (YT, 0.0), (YT, 1.25), (Y0, 0.97)]
    for sx in (1, -1):
        x0, x1 = (HX - 0.02, HX) if sx > 0 else (-HX, -HX + 0.02)
        outer, inner = ("R", "L") if sx > 0 else ("L", "R")
        b.extrude(wall, x0, x1, "body", cap_mat="side_art", cap_art=True, caps=outer, skip_edges={0, 1}, cap_texel=1.3,
                  art_box=(Y0, 0.12, YT + 0.3, 1.12))
        b.extrude(wall, x0, x1, "inside", caps=inner, skip_edges=set(range(4)), cap_texel=0.5)
    w = HX - 0.02
    b.box((-w, Y0, 0.0), (w, Y0 + 0.03, 0.93), "body", skip="DLR", texels={"B": 0.4})
    with b.surface((Y0, 0.0), (Y0, 0.93)):
        parts.coin_door(b, -0.14, 0.3, w=0.28, h=0.36, slots=2)
    with b.surface((Y0 + 0.03, 0.88), (YT, 1.21)) as ln:
        b.quad((-w, 0, 0), (w, 0, 0), (w, ln, 0), (-w, ln, 0), "ramp")
        for x, y in ((-0.26, 0.1), (0.0, 0.095), (0.24, 0.12), (0.1, 0.29)):
            with b.at(loc=(x, y, 0.088)):
                b.sphere(0.088, "ball", 12, 8)
    b.tube([(-w, Y0 + 0.015, 1.0), (w, Y0 + 0.015, 1.0)], 0.012, "chrome", 6, caps=False)

    # tower: backboard, header sign, score display
    top = 2.48
    b.box((-HX, YT, 0.0), (HX, Y1, top), "body", skip="D", texels={"B": 0.6, "T": 0.5})
    b.box((-0.42, YT - 0.02, 1.52), (0.42, YT, 2.15), "frame", skip="B", mats={"F": "backboard"}, art={"F": True}, texels={"F": 1.5})
    b.box((-HX, YT - 0.04, 2.19), (HX, YT, top), "frame", skip="B", mats={"F": "header"}, art={"F": True}, texels={"F": 1.6})
    b.box((-0.16, YT - 0.015, 1.37), (0.16, YT, 1.49), "metal_black", skip="B", mats={"F": "display"}, art={"F": True})

    # hoop and what is left of its net
    ry, rz, rr = YT - 0.02 - 0.03 - 0.2, 1.66, 0.2
    b.box((-0.04, ry + rr - 0.005, rz - 0.035), (0.04, YT - 0.02, rz + 0.01), "rim", skip="B")
    with b.at(loc=(0, ry, rz)):
        b.tube(parts.ring_pts(rr, 18), 0.011, "rim", 6, closed=True)
        b.tube(parts.ring_pts(0.155, 10, -0.15), 0.004, "net", 4, closed=True)
        b.tube(parts.ring_pts(0.12, 10, -0.3), 0.004, "net", 4, closed=True)
        for k in range(10):
            a = 2 * math.pi * k / 10
            b.tube([(rr * math.cos(a), rr * math.sin(a), 0), (0.155 * math.cos(a + 0.3), 0.155 * math.sin(a + 0.3), -0.15),
                    (0.12 * math.cos(a), 0.12 * math.sin(a), -0.3)], 0.0035, "net", 3, caps=False)

    # tube frame that held the netting
    for sx in (-1, 1):
        x = sx * (HX - 0.015)
        b.tube([(x, Y0 + 0.02, 0.97), (x, Y0 + 0.02, 1.9), (x, Y0 + 0.14, 2.0), (x, YT, 2.36)], 0.015, "frame", 6)
        b.tube([(x, Y0 + 0.02, 1.45), (x, YT, 1.8)], 0.012, "frame", 6)
    b.tube([(-HX + 0.015, Y0 + 0.02, 1.9), (HX - 0.015, Y0 + 0.02, 1.9)], 0.015, "frame", 6, caps=False)

    b.collider((-HX, Y0, 0.0), (HX, YT, 1.25))
    b.collider((-HX, YT - 0.04, 0.0), (HX, Y1, top))
    return b
