"""CRUMB CHASERS: an early-80s cocktail table. Two players sit at the short ends and look down
at a monitor under the glass top."""
from cgarcade.build import Builder

from . import parts


VIEWS = ((-40, 36), (128, 30))


def build():
    b = Builder("arcadeCocktail")
    b.block = dict(dim=(1, 1, 1), title="Cocktail Arcade Table (Crumb Chasers)", wear=1.1)
    b.material("wood", kind="wood", wood=((0.2, 0.105, 0.045), (0.09, 0.045, 0.02)), grain="z", rough=0.42, chips=0.5, under="board",
               scratch=0.45)
    b.material("body", kind="laminate", color=(0.025, 0.025, 0.027))
    b.material("glass_top", kind="plastic", color=(0.01, 0.011, 0.012), rough=0.08, dust=0.6, scratch=0.9)
    b.material("bezel", kind="plastic", color=(0.012, 0.012, 0.013), rough=0.2, dust=0.9)
    b.material("screen", kind="screen", dust=0.5)
    b.material("card", kind="plexi", image="crumb_card.png", dust=0.9)
    b.material("trim", kind="chrome", rust=0.3)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("btn_red", kind="plastic", color=(0.62, 0.03, 0.03))
    b.material("btn_white", kind="plastic", color=(0.75, 0.74, 0.7))
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)

    hx, hy = 0.28, 0.39  # half size of the top
    b.box((-0.22, -0.31, 0.0), (0.22, 0.31, 0.06), "body", skip="DT", texel=0.6)       # toe kick
    b.box((-0.25, -0.34, 0.06), (0.25, 0.34, 0.70), "wood", skip="DT")                  # body
    b.box((-hx, -hy, 0.70), (hx, hy, 0.735), "trim", skip="T", texels={"D": 0.4})       # top slab with a metal edge

    with b.at(loc=(0, 0, 0.735)):
        sw, sh = 0.30, 0.39
        parts.frame(b, (-hx, -hy), (hx, hy), (-sw / 2, -sh / 2), (sw / 2, sh / 2), "glass_top", texel=1.2)
        parts.screen(b, -sw / 2, -sh / 2, sw / 2, sh / 2, depth=0.02, bulge=0.006)
        # title cards under the glass, one facing each player
        cw, ch = 0.36, 0.12
        y0 = -hy + 0.035
        b.quad((-cw / 2, y0, 0.0005), (cw / 2, y0, 0.0005), (cw / 2, y0 + ch, 0.0005), (-cw / 2, y0 + ch, 0.0005), "card", art=True, texel=1.5)
        b.quad((cw / 2, -y0, 0.0005), (-cw / 2, -y0, 0.0005), (-cw / 2, -y0 - ch, 0.0005), (cw / 2, -y0 - ch, 0.0005), "card", art=True, texel=1.5)

    # a control shelf under each end of the top
    shelf = [(-0.47, 0.585), (-0.34, 0.50), (-0.34, 0.665), (-0.47, 0.615)]
    for turn in (0, 180):
        with b.at(rot=(0, 0, turn)):
            b.extrude(shelf, -0.2, 0.2, "metal_black", skip_edges={1, 2})
            with b.surface(shelf[3], shelf[2]) as h:
                b.quad((-0.2, 0, 0), (0.2, 0, 0), (0.2, h, 0), (-0.2, h, 0), "metal_black")
                parts.joystick(b, -0.07, h * 0.5, shaft=0.045, ball_r=0.016)
                parts.button(b, 0.06, h * 0.5, "btn_red", r=0.015)
                parts.button(b, 0.13, h * 0.5, "btn_white", r=0.012)

    # coin door on one long side
    with b.at(rot=(0, 0, 90)):
        with b.surface((-0.25, 0.06), (-0.25, 0.70)):
            parts.coin_door(b, -0.13, 0.16, w=0.26, h=0.32, slots=1)

    b.collider((-hx, -0.47, 0.0), (hx, 0.47, 0.735))
    return b
