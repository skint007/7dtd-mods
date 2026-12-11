"""POLAR PUCK: an arcade air hockey table with an overhead score bridge. Two blocks long."""
from cgarcade.build import Builder

from . import parts

VIEWS = ((-34, 32), (140, 26))


def mallet(b, x, y, mat):
    with b.at(loc=(x, y, 0)):
        b.lathe([(0.048, 0), (0.048, 0.012), (0.03, 0.017), (0.021, 0.022), (0.02, 0.05), (0.025, 0.06), (0, 0.065)], mat, 14)


def build():
    b = Builder("arcadeAirHockey")
    b.block = dict(dim=(1, 2, 2), title="Air Hockey Table (Polar Puck)", wear=1.1)
    b.material("apron", kind="print", image="polar_apron.png", under="board")
    b.material("surface", kind="print", image="polar_surface.png", rough=0.14, under=(0.5, 0.5, 0.5), chips=0.25, peel=0.15,
               scratch=1.0, scratch_color=(0.45, 0.47, 0.5), fade=0.3, dust=0.7)
    b.material("rail", kind="plastic", color=(0.025, 0.05, 0.19), rough=0.3, scratch=1.0)
    b.material("leg", kind="laminate", color=(0.03, 0.03, 0.035))
    b.material("hole", kind="plastic", color=(0.008, 0.008, 0.008), rough=0.9, dust=0.2)
    b.material("display", kind="plexi", image="score_display.png", fade=0.0)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)
    b.material("mallet_red", kind="plastic", color=(0.6, 0.04, 0.03))
    b.material("mallet_blue", kind="plastic", color=(0.04, 0.1, 0.55))
    b.material("puck", kind="plastic", color=(0.75, 0.6, 0.05))

    hx, hy = 0.50, 1.00
    z0, z1 = 0.50, 0.78
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0, y0 = sx * (hx - 0.04), sy * (hy - 0.06)
            b.box((min(x0, x0 - sx * 0.13), min(y0, y0 - sy * 0.13), 0.03), (max(x0, x0 - sx * 0.13), max(y0, y0 - sy * 0.13), z0),
                  "leg", skip="DT", texel=0.7)
            with b.at(loc=(x0 - sx * 0.065, y0 - sy * 0.065, 0)):
                b.cyl(0.03, 0.03, "black_plastic", 8, caps="")

    # apron: art along the long sides, plain ends with a puck return slot
    band = (0, 0.2, 1, 0.8)
    b.box((-hx, -hy, z0), (hx, hy, z1), "rail", skip="T", mats={"L": "apron", "R": "apron", "D": "leg"}, art={"L": band, "R": band},
          texels={"L": 1.3, "R": 1.3, "D": 0.4})
    for turn in (0, 180):
        with b.at(rot=(0, 0, turn)):
            with b.surface((-hy, z0), (-hy, z1)) as h:
                b.box((-0.16, h * 0.25, 0), (0.16, h * 0.75, 0.004), "metal_black", skip="D")
                b.box((-0.14, h * 0.33, 0.004), (0.14, h * 0.67, 0.0045), "hole", skip="D")

    # rails around the playing surface
    rw, rz = 0.07, z1 + 0.045
    for x0, x1 in ((-hx, -hx + rw), (hx - rw, hx)):
        b.box((x0, -hy, z1), (x1, hy, rz), "rail", skip="D")
    for y0, y1 in ((-hy, -hy + rw), (hy - rw, hy)):
        b.box((-hx + rw, y0, z1), (hx - rw, y1, rz), "rail", skip="DLR")
    sx0, sy0 = hx - rw, hy - rw
    zs = z1 + 0.008
    b.face([(-sx0, -sy0, zs), (sx0, -sy0, zs), (sx0, sy0, zs), (-sx0, sy0, zs)], "surface", [(0, 1), (0, 0), (1, 0), (1, 1)], texel=1.6)
    for sy in (-1, 1):  # goal mouths
        y = sy * (sy0 - 0.001)
        q = [(-0.15, y, zs), (0.15, y, zs), (0.15, y, rz - 0.008), (-0.15, y, rz - 0.008)]
        b.face(q if sy > 0 else list(reversed(q)), "hole")

    with b.at(loc=(0, 0, zs)):
        mallet(b, 0.12, -0.62, "mallet_red")
        mallet(b, -0.18, 0.55, "mallet_blue")
        with b.at(loc=(0.21, 0.12, 0)):
            b.lathe([(0.032, 0), (0.032, 0.005), (0, 0.005)], "puck", 14)

    # overhead score bridge
    for sx in (-1, 1):
        x0, x1 = (hx - 0.045, hx) if sx > 0 else (-hx, -hx + 0.045)
        b.box((x0, -0.03, rz), (x1, 0.03, 1.46), "metal_black", skip="D")
    b.box((-hx, -0.06, 1.44), (hx, 0.06, 1.58), "metal_black", texels={"T": 0.6})
    for sy in (-1, 1):
        y = sy * 0.0605
        q = [(-0.2, y, 1.455), (0.2, y, 1.455), (0.2, y, 1.565), (-0.2, y, 1.565)]
        uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        if sy > 0:
            q.reverse()
            uv.reverse()
        b.face(q, "display", uv)

    # coin box on one side
    with b.at(rot=(0, 0, 90)):
        with b.surface((-hx, z0), (-hx, z1)):
            parts.coin_door(b, 0.45, 0.03, w=0.2, h=0.22, slots=1)

    b.collider((-hx, -hy, 0.0), (hx, hy, rz))
    b.collider((-hx, -0.06, rz), (hx, 0.06, 1.58))
    return b
