"""Instruments for Air Monitoring Station 14 (cg_story_airstation): the met head on top of the lattice tower, a
PM10 sampler inlet for the roof, and a high-volume air sampler for the instrument hut.

No art sheet: paint, aluminium and plastic.
"""
import math

from cgarcade.build import Builder

from . import parts

VIEWS = ((-35, 12), (145, 14))


def materials(b):
    # half metallic: a fully metallic surface has little to reflect in the game and renders near black
    b.material("alu", kind="metal", color=(0.66, 0.67, 0.68), metal=0.45, rough=0.4, rust=0.05)
    b.material("galv", kind="metal", color=(0.55, 0.56, 0.55), metal=0.45, rough=0.6, rust=0.35)
    b.material("white", kind="paint_metal", color=(0.8, 0.8, 0.77), rust=0.25)
    b.material("black", kind="plastic", color=(0.03, 0.03, 0.03), rough=0.5)
    b.material("red_globe", kind="plastic", color=(0.6, 0.05, 0.03), rough=0.15, dust=0.5)
    b.material("screen", kind="plastic", color=(0.08, 0.08, 0.08), rough=0.7, dust=0.8)


def bar(b, a, c, w, mat, segs=6):
    b.tube([a, c], w, mat, segs)


# ---- the met head --------------------------------------------------------------------------------------
def met_head():
    """What stands on top of the lattice tower: a grating over the tower's top, a mast up the middle, a crossarm
    with the cup anemometer at one end and the wind vane at the other, a radiation shield (the stack of white
    plates round the temperature probe) on a bracket lower down, the lightning rod and the red obstruction light
    on top, a junction box and its cable."""
    b = Builder("cgAirMetHeadModel")
    b.block = dict(dim=(2, 3, 2), title="Met Instruments", wear=1.1)
    materials(b)
    for s in (-1, 1):                                   # the deck: a bar grating in a frame, open to see through
        b.box((-0.98, s * 0.95 - 0.03, 0), (0.98, s * 0.95 + 0.03, 0.06), "galv", texel=0.5)
        b.box((s * 0.95 - 0.03, -0.92, 0), (s * 0.95 + 0.03, 0.92, 0.06), "galv", skip="FB", texel=0.5)
    for i in range(1, 16):
        x = -0.92 + 1.84 * i / 16
        b.box((x - 0.01, -0.92, 0.01), (x + 0.01, 0.92, 0.055), "galv", skip="FB", texel=0.4)
    for y in (-0.6, -0.3, 0.0, 0.3, 0.6):
        b.box((-0.92, y - 0.01, 0.02), (0.92, y + 0.01, 0.04), "galv", skip="LR", texel=0.4)
    for x0, y0, x1, y1 in ((-0.98, -0.98, 0.98, -0.98), (0.98, -0.98, 0.98, 0.98), (0.98, 0.98, -0.98, 0.98),
                           (-0.98, 0.98, -0.98, -0.98)):
        bar(b, (x0, y0, 1.0), (x1, y1, 1.0), 0.02, "galv")                              # the hand rail
        bar(b, (x0, y0, 0.05), (x0, y0, 1.0), 0.02, "galv")
        bar(b, (x0, y0, 0.5), (x1, y1, 0.5), 0.012, "galv")
    with b.at(loc=(0, 0, 0.05)):
        b.cyl(0.05, 2.7, "galv", 12)                                                    # the mast
        with b.at(loc=(0, 0, 2.7)):                                                     # the lightning rod
            b.cyl(0.012, 0.25, "galv", 6, r_top=0.002)
    # the crossarm at 2.3 m, along x, short enough that the cups and the vane stay inside the block
    az, ax = 2.35, 0.72
    bar(b, (-ax, 0, az), (ax, 0, az), 0.025, "galv", 8)
    for x in (-0.12, 0.12):
        bar(b, (x, 0, az), (0, 0, az - 0.35), 0.012, "galv")
    # the cup anemometer on the left end: a post, the hub, three arms with cups
    with b.at(loc=(-ax, 0, az)):
        b.cyl(0.02, 0.22, "alu", 8)
        with b.at(loc=(0, 0, 0.22)):
            b.cyl(0.045, 0.08, "black", 12)
            for k in range(3):
                a = 2 * math.pi * k / 3 + 0.3
                tip = (0.2 * math.cos(a), 0.2 * math.sin(a), 0.07)
                bar(b, (0, 0, 0.07), tip, 0.006, "alu")
                with b.at(loc=tip, rot=(90, 0, math.degrees(a))):
                    b.lathe([(0, -0.03), (0.035, -0.02), (0.05, 0.02), (0.048, 0.025), (0.0, 0.0)], "black",
                            segs=12, texel=0.4)
    # the wind vane on the right end: a post, the vane's tail fin and the counterweight nose
    with b.at(loc=(ax, 0, az)):
        b.cyl(0.02, 0.22, "alu", 8)
        with b.at(loc=(0, 0, 0.22), rot=(0, 0, 70)):
            b.cyl(0.03, 0.06, "black", 10)
            bar(b, (-0.25, 0, 0.04), (0.25, 0, 0.04), 0.01, "alu")
            b.box((0.1, -0.004, 0.04), (0.32, 0.004, 0.17), "black", texel=0.4)          # the tail fin
            with b.at(loc=(-0.27, 0, 0.04)):
                b.sphere(0.03, "black", 10, 6)
    # the obstruction light on top of the mast, under the rod
    with b.at(loc=(0, 0, 2.75)):
        b.cyl(0.06, 0.04, "black", 12)
        with b.at(loc=(0, 0, 0.1)):
            b.sphere(0.07, "red_globe", 14, 8, squash=1.1)
    # the radiation shield on a bracket off the mast's front, lower down
    sx, sy, sz = 0.0, -0.5, 1.35
    bar(b, (0, -0.05, sz + 0.05), (sx, sy, sz + 0.05), 0.015, "galv")
    for i in range(7):
        with b.at(loc=(sx, sy, sz - 0.35 + i * 0.055)):
            b.lathe([(0.04, 0.0), (0.12, -0.02), (0.12, -0.01), (0.04, 0.012), (0.04, 0.0)], "white", segs=16,
                    texel=0.4)
    with b.at(loc=(sx, sy, sz - 0.38)):                  # the probe the plates are stacked on
        b.cyl(0.045, 0.43, "white", 10)
    # the junction box on the mast, its cable down to the grating
    b.box((0.06, -0.08, 0.7), (0.22, 0.08, 0.95), "white", texel=0.4)
    b.tube([(0.14, 0.0, 0.7), (0.14, 0.05, 0.4), (0.3, 0.4, 0.06)], 0.012, "black", 5)
    b.collider((-0.98, -0.98, 0), (0.98, 0.98, 0.06))
    for s in (-1, 1):                                   # the hand rails
        b.collider((-0.98, s * 0.98 - 0.02, 0.06), (0.98, s * 0.98 + 0.02, 1.02))
        b.collider((s * 0.98 - 0.02, -0.96, 0.06), (s * 0.98 + 0.02, 0.96, 1.02))
    b.collider((-0.1, -0.1, 0), (0.1, 0.1, 2.8))
    return b


# ---- the PM10 inlet ---------------------------------------------------------------------------------------
def inlet():
    """A PM10 sampler inlet on its stand: three legs on a concrete paver, the sample pipe up to the inlet head (the
    round body, the insect screen in the gap, the rain hat over it), the sample line and a power cable running
    off down the stand."""
    b = Builder("cgAirInletModel")
    b.block = dict(dim=(1, 2, 1), title="Air Sampler Inlet", wear=1.15)
    materials(b)
    b.material("paver", kind="plastic", color=(0.4, 0.39, 0.36), rough=0.95, dust=0.7, grime=0.6, scratch=0.2)
    PAD = 0.115
    # a concrete paver, a little thicker than the 0.1 plate a flat roof is finished with, so it fills the cell's hole
    b.box((-0.5, -0.5, 0), (0.5, 0.5, PAD), "paver", texel=0.6)
    with b.at(loc=(0, 0, PAD)):
        for k in range(3):
            a = 2 * math.pi * k / 3
            foot = (0.38 * math.cos(a), 0.38 * math.sin(a), 0.0)
            bar(b, foot, (0.04 * math.cos(a), 0.04 * math.sin(a), 0.9), 0.02, "galv")
            with b.at(loc=foot):
                b.cyl(0.06, 0.02, "galv", 8)
        b.cyl(0.035, 1.5, "alu", 12)
        with b.at(loc=(0, 0, 1.5)):
            b.lathe([(0.035, 0), (0.15, 0.03), (0.15, 0.17), (0.13, 0.18)], "alu", segs=20, texel=0.4)
            with b.at(loc=(0, 0, 0.18)):
                b.cyl(0.14, 0.06, "screen", 20, caps="", texel=0.4)
            b.lathe([(0.17, 0.235), (0.2, 0.24), (0.2, 0.265), (0.17, 0.3), (0.06, 0.33), (0, 0.33)], "alu", segs=20,
                    texel=0.4)
            b.lathe([(0.0, 0.24), (0.17, 0.235)], "alu", segs=20, texel=0.4)     # the hat's underside
            for k in range(3):
                a = 2 * math.pi * k / 3 + 0.5
                bar(b, (0.13 * math.cos(a), 0.13 * math.sin(a), 0.17), (0.13 * math.cos(a), 0.13 * math.sin(a), 0.245),
                    0.008, "alu")
        b.tube([(0.035, 0.0, 1.1), (0.12, 0.05, 0.9), (0.2, 0.15, 0.3), (0.42, 0.25, 0.03)], 0.012, "black", 5)
    b.collider((-0.5, -0.5, 0), (0.5, 0.5, PAD))
    b.collider((-0.22, -0.22, PAD), (0.22, 0.22, 1.95))
    return b


# ---- the high-volume sampler ------------------------------------------------------------------------------
def hi_vol():
    """A high-volume air sampler: the aluminium shelter on its legs with its peaked lid, the flow recorder's door on
    the front with its chart, the timer and the switch, the exhaust louvres and the power cord."""
    b = Builder("cgAirHiVolModel")
    b.block = dict(dim=(1, 2, 1), title="High-Volume Sampler", wear=1.2)
    materials(b)
    b.material("chart", kind="plastic", color=(0.85, 0.84, 0.78), rough=0.6, dust=0.6)
    W, D = 0.36, 0.3
    L = 0.35
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((sx * W - 0.02 * sx - 0.015, sy * D - 0.02 * sy - 0.015, 0),
                  (sx * W - 0.02 * sx + 0.015, sy * D - 0.02 * sy + 0.015, L), "alu", texel=0.4)
    b.box((-W, -D, L), (W, D, 1.283), "alu", texel=0.6)                             # the shelter, up to the lid
    # the lid: a shallow gable along x over the shelter, overhanging, a sheet 2 cm thick
    e, z0, zr, t = 0.04, 1.27, 1.42, 0.02
    b.extrude([(-D - e, z0), (0, zr - t), (D + e, z0), (D + e, z0 + t), (0, zr), (-D - e, z0 + t)], -W - e, W + e,
              "alu", texel=0.5)
    for x in (-W, W):                                    # the gable ends, in line with the shelter's sides
        b.face([(x, -D, 1.283), (x, D, 1.283), (x, 0, zr - t - 0.005)][:: 1 if x > 0 else -1], "alu", texel=0.5)
    # the flow recorder's door on the front, its chart behind a window, the timer, the switch
    b.box((-0.2, -D - 0.015, 0.75), (0.2, -D, 1.15), "alu", skip="B", texel=0.4)
    with b.at(loc=(-0.02, -D - 0.016, 0.95), rot=(90, 0, 0)):
        b.cyl(0.13, 0.004, "chart", 24, caps="T", texel=0.3)
        b.tube(parts.ring_pts(0.13, 24), 0.006, "black", 4, closed=True)
        b.tube([(0, 0, 0.006), (0.09, 0.05, 0.006)], 0.003, "red_globe", 3)
    b.box((0.08, -D - 0.03, 0.48), (0.26, -D, 0.62), "black", skip="B", texel=0.4)    # the timer
    b.box((-0.25, -D - 0.025, 0.52), (-0.18, -D, 0.58), "black", skip="B", texel=0.3)  # the switch
    # the exhaust louvres low on the side, the cord out of the back to the floor
    for i in range(4):
        z = 0.45 + i * 0.05
        b.box((W, -0.15, z), (W + 0.012, 0.15, z + 0.02), "alu", skip="L", texel=0.3)
    b.tube([(0.2, D, 0.5), (0.25, D + 0.12, 0.3), (0.3, D + 0.15, 0.02), (0.45, D + 0.1, 0.02)], 0.01, "black", 5)
    b.collider((-W, -D - 0.03, 0), (W, D, 1.45))
    return b


MODELS = {"met_head": met_head, "inlet": inlet, "hi_vol": hi_vol}


def build(variant="met_head"):
    return MODELS[variant]()
