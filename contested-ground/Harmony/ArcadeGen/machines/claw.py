"""LUCKY GRAB: a claw crane. The glass is smashed out (the game's prop shader has no
see-through), leaving shards in the frame and a heap of dusty plush toys."""
import math

from cgarcade.build import Builder

from . import parts

VIEWS = ((-35, 12), (145, 14))
H = 0.40


def plush(b, x, y, z, mat, s=1.0, turn=0.0, tilt=0.0):
    with b.at(loc=(x, y, z), rot=(tilt, tilt * 0.6, turn)):
        b.sphere(0.07 * s, mat, 10, 6, squash=0.9)
        with b.at(loc=(0, -0.02 * s, 0.085 * s)):
            b.sphere(0.052 * s, mat, 10, 6)
            for sx in (-1, 1):
                with b.at(loc=(sx * 0.04 * s, 0.005, 0.04 * s)):
                    b.sphere(0.02 * s, mat, 6, 4)
        for sx in (-1, 1):
            with b.at(loc=(sx * 0.065 * s, -0.02 * s, 0.01 * s)):
                b.sphere(0.026 * s, mat, 6, 4)


def shard(b, pts):
    """A piece of broken glass, drawn from both sides (two faces a hair apart)."""
    from mathutils import Vector
    a, c, d = (Vector(p) for p in pts[:3])
    n = (c - a).cross(d - a).normalized() * 0.002
    b.face([tuple(Vector(p) + n) for p in pts], "glass")
    b.face([tuple(Vector(p) - n) for p in reversed(pts)], "glass")


def build():
    b = Builder("arcadeClaw")
    b.block = dict(dim=(1, 2, 1), title="Claw Machine (Lucky Grab)", wear=1.1)
    b.material("panel", kind="print", image="lucky_panel.png")
    b.material("body", kind="laminate", color=(0.16, 0.03, 0.27))
    b.material("header", kind="plexi", image="lucky_header.png")
    b.material("frame", kind="paint_metal", color=(0.34, 0.34, 0.36), rust=0.7)
    b.material("floor_in", kind="felt", color=(0.22, 0.04, 0.2))
    b.material("backdrop", kind="laminate", color=(0.07, 0.015, 0.12), chips=0.2)
    b.material("glass", kind="plastic", color=(0.3, 0.38, 0.36), rough=0.05, dust=0.5, grime=0.4)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("btn_red", kind="plastic", color=(0.62, 0.03, 0.03))
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)
    for name, col in (("pink", (0.6, 0.2, 0.33)), ("blue", (0.12, 0.25, 0.52)), ("yellow", (0.68, 0.52, 0.08)),
                      ("green", (0.16, 0.42, 0.16)), ("brown", (0.3, 0.17, 0.08))):
        b.material(f"plush_{name}", kind="felt", color=col, grime=1.2, dust=0.9)

    # lower cabinet
    b.box((-H, -H, 0.0), (H, H, 0.86), "body", skip="DT", mats={"F": "panel", "L": "panel", "R": "panel"},
          art={"F": True, "L": True, "R": True}, texels={"F": 1.3, "B": 0.6})
    with b.surface((-H, 0.0), (-H, 0.86)):
        b.box((-0.33, 0.07, 0), (-0.07, 0.31, 0.012), "metal_black", skip="D")
        b.box((-0.31, 0.09, 0.012), (-0.09, 0.29, 0.016), "black_plastic", skip="D")
    shelf = [(-0.49, 0.84), (-0.40, 0.78), (-0.40, 0.93), (-0.49, 0.90)]
    b.extrude(shelf, -H, H, "metal_black", skip_edges={1, 2})
    with b.surface(shelf[3], shelf[2]) as h:
        b.quad((-H, 0, 0), (H, 0, 0), (H, h, 0), (-H, h, 0), "metal_black")
        parts.joystick(b, -0.12, h * 0.5, shaft=0.05)
        parts.button(b, 0.02, h * 0.5, "btn_red", r=0.02)
        b.box((0.2, h * 0.2, 0), (0.3, h * 0.85, 0.005), "chrome", skip="D")
        b.box((0.247, h * 0.32, 0.005), (0.253, h * 0.72, 0.0055), "black_plastic", skip="D")

    # prize bay
    z0, z1 = 0.93, 1.62
    b.box((-H, -H, 0.86), (H, H, z0), "frame", skip="D", mats={"T": "floor_in"})
    p = 0.035
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, y0 = sx * H, sy * H
            b.box((min(x0, x0 - sx * p), min(y0, y0 - sy * p), z0), (max(x0, x0 - sx * p), max(y0, y0 - sy * p), z1), "frame", skip="DT")
    b.box((-H + p, H - 0.02, z0), (H - p, H, z1), "body", skip="DTLR", mats={"F": "backdrop"})
    g = H - 0.012
    shard(b, [(-H + p, -g, z0), (-0.2, -g, z0), (-0.3, -g, z0 + 0.19)])
    shard(b, [(0.05, -g, z0), (H - p, -g, z0), (H - p, -g, z0 + 0.34), (0.27, -g, z0 + 0.1)])
    shard(b, [(-H + p, -g, z1), (-H + p, -g, z1 - 0.2), (-0.12, -g, z1)])
    shard(b, [(-g, -H + p, z0), (-g, 0.05, z0), (-g, -0.18, z0 + 0.14), (-g, -H + p, z0 + 0.4)])
    shard(b, [(g, H - p, z0), (g, 0.0, z0), (g, 0.2, z0 + 0.22)])
    shard(b, [(g, -H + p, z1), (g, 0.1, z1), (g, -0.2, z1 - 0.16)])

    toys = [(-0.2, -0.18, 0.0, "pink", 1.1, 20, 10), (0.05, -0.2, 0.0, "blue", 1.0, -40, -15), (0.24, -0.12, 0.0, "yellow", 1.15, 80, 20),
            (-0.24, 0.08, 0.0, "green", 1.0, 140, -25), (0.0, 0.05, 0.0, "brown", 1.2, 200, 12), (0.22, 0.16, 0.0, "pink", 0.95, -110, 30),
            (-0.1, 0.24, 0.0, "yellow", 1.0, 10, -35), (-0.1, -0.05, 0.11, "blue", 1.0, 60, 40), (0.13, 0.02, 0.12, "green", 0.9, -70, -50),
            (0.26, 0.26, 0.02, "brown", 0.85, 30, 60)]
    for x, y, dz, col, s, turn, tilt in toys:
        plush(b, x, y, z0 + 0.06 * s + dz, f"plush_{col}", s, turn, tilt)

    # gantry and claw
    for y in (-0.22, 0.22):
        b.tube([(-H + p, y, 1.575), (H - p, y, 1.575)], 0.009, "chrome", 6, caps=False)
    cx, cy = 0.1, 0.04
    b.box((cx - 0.05, -0.24, 1.555), (cx + 0.05, 0.24, 1.595), "metal_black")
    b.tube([(cx, cy, 1.555), (cx, cy, 1.33)], 0.0035, "black_plastic", 4, caps=False)
    with b.at(loc=(cx, cy, 1.27)):
        b.cyl(0.026, 0.06, "chrome", 10)
        for k in range(3):
            with b.at(rot=(0, 0, k * 120 + 20)):
                b.tube([(0.02, 0, 0.01), (0.075, 0, -0.045), (0.08, 0, -0.11), (0.05, 0, -0.16)], 0.006, "chrome", 5)

    # header sign
    b.box((-H, -H, z1), (H, H, 1.90), "body", mats={"F": "header", "D": "frame"}, art={"F": True}, texels={"F": 1.6, "T": 0.6, "B": 0.6})

    b.collider((-H, -0.49, 0.0), (H, H, 1.90))
    return b
