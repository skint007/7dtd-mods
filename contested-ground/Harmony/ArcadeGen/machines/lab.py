"""Lab props for ground zero (cg_groundzero): an ultra-low freezer (closed, ajar, and Freezer 4
still running), a steam autoclave, a biosafety cabinet, an exhaust HEPA housing (and bank 3's,
open and empty), a decon shower panel, and Chamber B's porthole and blown-out hatch.

Every label is cut from one drawn sheet (art/lab_labels.png, artgen/lab_extras.py, layout in
lab_art.py). Everything is dead but Freezer 4: its display's backlight and its alarm lamp glow (`glow` on
a material bakes a glow map, and the bundle then gives the model the glow shader), and it hums (`loop`).
"""
import math

from mathutils import Vector

from cgarcade.bake import CHANNELS
from cgarcade.build import Builder

from . import parts
from .lab_art import RECTS, uv

VIEWS = ((-35, 12), (145, 14))


# ---- shared ---------------------------------------------------------------------------------------
def materials(b):
    b.material("labels", kind="print", image="lab_labels.png", under="steel", peel=0.25, fade=0.2, rough=0.4)
    # half metallic: a fully metallic surface has little to reflect in the game and renders near black
    b.material("stainless", kind="metal", color=(0.64, 0.65, 0.66), metal=0.45, rough=0.42, rust=0.15)
    b.material("enamel", kind="paint_metal", color=(0.78, 0.79, 0.77), rust=0.25)
    b.material("grey", kind="paint_metal", color=(0.36, 0.38, 0.4), rust=0.35)
    b.material("dark", kind="paint_metal", color=(0.05, 0.05, 0.055), rust=0.2)
    b.material("chrome", kind="chrome")
    b.material("rubber", kind="rubber")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("glass", kind="plastic", color=(0.13, 0.17, 0.17), rough=0.04, dust=0.5, grime=0.4)


def label(b, name, x0, z0, x1, z1, y, mat="labels", texel=1.8):
    """A label on a plane facing -y at depth y, its image cut from the sheet."""
    b.quad((x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1), mat, art=uv(name), texel=texel)


def on_label(whole, part, x0, z0, x1):
    """Where a part of a label lands (x0, z0, x1, z1) when the whole label's left, bottom and right are given."""
    a, p = RECTS[whole], RECTS[part]
    k = (x1 - x0) / (a[2] - a[0])
    return x0 + (p[0] - a[0]) * k, z0 + (a[3] - p[3]) * k, x0 + (p[2] - a[0]) * k, z0 + (a[3] - p[1]) * k


def disc_label(b, name, r, z, mat="labels", segs=24, texel=1.8):
    """A round label (a gauge face) on the local xy plane at height z, facing +z."""
    u0, v0, u1, v1 = uv(name)
    pts = parts.ring_pts(r, segs, z)
    b.face(pts, mat, [(u0 + (0.5 + x / (2 * r)) * (u1 - u0), v0 + (0.5 + y / (2 * r)) * (v1 - v0)) for x, y, _ in pts],
           texel=texel)


def gauge(b, x, y, z, r=0.06):
    """A round dial gauge on a front facing -y, its face out of the front by a bezel."""
    with b.at(loc=(x, y, z), rot=(90, 0, 0)):
        b.cyl(r + 0.008, 0.035, "chrome", 20, caps="")
        disc_label(b, "gauge", r, 0.03)
        b.tube(parts.ring_pts(r + 0.004, 20, 0.035), 0.006, "chrome", 5, closed=True)


def cavity(b, lo, hi, mat, open_="F", mats=None, texel=0.7):
    """The inside of a box: its faces turned to face in, the open side(s) left out."""
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    mats = mats or {}
    corners = {
        "F": ((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)),
        "B": ((x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)),
        "R": ((x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)),
        "L": ((x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)),
        "T": ((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)),
        "D": ((x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)),
    }
    for k, c in corners.items():
        if k in open_:
            continue
        b.face(list(reversed(c)), mats.get(k, mat), texel=texel)


def shard(b, pts, mat="glass"):
    """A piece of broken glass, drawn from both sides (two faces a hair apart)."""
    a, c, d = (Vector(p) for p in pts[:3])
    n = (c - a).cross(d - a).normalized() * 0.002
    b.face([tuple(Vector(p) + n) for p in pts], mat)
    b.face([tuple(Vector(p) - n) for p in reversed(pts)], mat)


def bolts(b, r, n, z, mat="chrome", size=0.012, phase=0.0):
    """Hex-ish bolt heads round a circle on the local xy plane, standing up from z."""
    for x, y, _ in parts.ring_pts(r, n, z, phase):
        with b.at(loc=(x, y, z)):
            b.cyl(size, size * 0.8, mat, 6)


# ---- the ultra-low freezer -------------------------------------------------------------------------
FW, FY0, FY1, FZ1 = 0.42, -0.38, 0.44, 1.98          # body half width, front, back, top
DOOR = (-0.40, 0.40, 0.14, 1.68)                       # door x0, x1, z0, z1
DT = 0.07                                              # door thickness


def freezer_door(b, x0, x1, z0, z1, y_front, lbl, frost=False):
    """The door in its closed place, front at y_front: the panel, the handle, the lock, the label.
    Built so a hinge frame at (x0, y_front + DT) can swing it."""
    b.box((x0, y_front, z0), (x1, y_front + DT, z1), "enamel", mats={"B": "liner"}, texels={"B": 0.5, "D": 0.3})
    # the gasket round the back edge, seen when it's open
    b.box((x0 + 0.03, y_front + DT, z0 + 0.03), (x1 - 0.03, y_front + DT + 0.012, z1 - 0.03), "rubber", skip="F",
          texel=0.4)
    # the handle: a vertical bar on standoffs on the right, the lock over it
    hx = x1 - 0.08
    for z in (0.78, 1.26):
        b.box((hx - 0.015, y_front - 0.05, z - 0.02), (hx + 0.015, y_front, z + 0.02), "chrome", skip="B", texel=0.5)
    b.box((hx - 0.022, y_front - 0.075, 0.72), (hx + 0.022, y_front - 0.05, 1.32), "chrome", texel=0.6)
    with b.at(loc=(hx, y_front, 1.42), rot=(90, 0, 0)):
        b.cyl(0.018, 0.02, "chrome", 12)
    cx = (x0 + x1) / 2 - 0.02
    label(b, lbl, cx - 0.18, 1.3, cx + 0.18, 1.54, y_front - 0.001)
    if frost:
        # frost along the seams where the cold gets out, thickest at the bottom
        e, yb = 0.022, y_front + DT - 0.004          # stop short of the body's front: no faces on top of it
        b.box((x0 - e, y_front - 0.008, z0 - e), (x1 + e, yb, z0 + 0.05), "frost", skip="B", texel=0.5)
        b.box((x0 - e, y_front - 0.005, z1 - 0.03), (x1 + e, yb, z1 + e), "frost", skip="B", texel=0.5)
        # the sides stop short of the top and bottom strips (overlapping boxes bake black where they meet)
        b.box((x0 - e, y_front - 0.005, z0 + 0.05), (x0 + 0.03, yb, z1 - 0.03), "frost", skip="BTD", texel=0.5)
        b.box((x1 - 0.03, y_front - 0.005, z0 + 0.05), (x1 + e, yb, z1 - 0.03), "frost", skip="BTD", texel=0.5)
        # a frozen drip down the front
        b.box((x0 + 0.08, y_front - 0.006, z0 + 0.02), (x0 + 0.13, y_front, z0 + 0.22), "frost", skip="B", texel=0.5)


def freezer(variant):
    names = {"closed": "cgLabFreezerModel", "ajar": "cgLabFreezerAjarModel", "running": "cgLabFreezerRunningModel"}
    titles = {"closed": "Lab Freezer", "ajar": "Lab Freezer (ajar)", "running": "Lab Freezer (running)"}
    b = Builder(names[variant])
    b.block = dict(dim=(1, 2, 1), title=titles[variant], wear={"closed": 1.1, "ajar": 1.3, "running": 0.95}[variant])
    materials(b)
    b.material("liner", kind="plastic", color=(0.72, 0.73, 0.7), rough=0.45, dust=0.3)
    b.material("frost", kind="plastic", color=(0.74, 0.84, 0.93), rough=0.9, dust=0.1, grime=0.05, scratch=0.0)
    b.material("box_white", kind="laminate", color=(0.75, 0.74, 0.7), under="board", chips=0.2)
    b.material("box_blue", kind="laminate", color=(0.12, 0.22, 0.42), under="board", chips=0.2)
    on = variant == "running"
    if on:
        b.material("display", kind="plexi", image="lab_labels.png", fade=0.0, dust=0.3, glow=1.0)
        b.channels = (*CHANNELS, "glow")
        b.block["loop"] = "FridgeSteelLP"                  # the game's own steel fridge, from sounds.xml

    # casters, the plinth with its vent, the body
    for sx in (-1, 1):
        for sy in (-1, 1):
            with b.at(loc=(sx * 0.33, -0.02 + sy * 0.33, 0)):
                b.cyl(0.035, 0.05, "rubber", 10)
    b.box((-0.4, FY0 + 0.02, 0.05), (0.4, FY1 - 0.02, 0.12), "dark", skip="D", texel=0.4)
    with b.surface((FY0 + 0.02, 0.05), (FY0 + 0.02, 0.12)):
        parts.slats(b, -0.32, 0.01, 0.32, 0.06, 4, "grey")
    if variant == "ajar":
        b.box((-FW, FY0, 0.12), (FW, FY1, FZ1), "enamel", skip="DF", texels={"B": 0.3})
        # the front round the open compartment, the compartment's liner, shelves and what's left on them
        cx0, cx1, cz0, cz1 = -0.35, 0.35, 0.2, 1.62
        with b.surface((FY0, 0.12), (FY0, FZ1)):
            parts.frame(b, (-FW, 0), (FW, FZ1 - 0.12), (cx0, cz0 - 0.12), (cx1, cz1 - 0.12), "enamel")
        cavity(b, (cx0, FY0, cz0), (cx1, 0.36, cz1), "liner")
        for z in (0.56, 0.92, 1.28):
            b.box((cx0, FY0 + 0.04, z - 0.012), (cx1, 0.36, z + 0.012), "stainless", texel=0.6)
        b.box((-0.3, -0.2, 0.92 + 0.012), (-0.02, 0.18, 1.06), "box_blue", texel=0.7)
        b.box((0.06, -0.1, 0.56 + 0.012), (0.3, 0.2, 0.66), "box_white", texel=0.7)
        with b.at(loc=(0.12, -0.12, 1.292), rot=(0, 0, 20)):
            b.box((-0.11, -0.08, 0), (0.11, 0.08, 0.09), "box_white", texel=0.7)
    else:
        b.box((-FW, FY0, 0.12), (FW, FY1, FZ1), "enamel", skip="D", texels={"B": 0.3})
    # the control head across the top front
    b.box((-0.4, FY0 - 0.015, 1.73), (0.4, FY0, 1.97), "dark", skip="B", texel=0.6)
    label(b, "ult_head_on" if on else "ult_head_off", -0.38, 1.75, 0.38, 1.95, FY0 - 0.016, texel=2.2)
    if on:                                             # its lit parts again, a hair in front of the printed panel
        x0, z0, x1, z1 = on_label("ult_head_on", "ult_lcd_on", -0.38, 1.75, 0.38)
        label(b, "ult_lcd_on", x0, z0, x1, z1, FY0 - 0.018, mat="display", texel=2.2)
        x0, z0, x1, z1 = on_label("ult_head_on", "ult_alarm_on", -0.38, 1.75, 0.38)
        with b.at(loc=((x0 + x1) / 2, FY0, (z0 + z1) / 2), rot=(90, 0, 0)):
            disc_label(b, "ult_alarm_on", (x1 - x0) / 2, 0.018, mat="display", texel=2.2)
    # the hinges on the left, the door
    x0, x1, z0, z1 = DOOR
    for z in (0.32, 1.5):
        with b.at(loc=(x0 - 0.01, FY0 - 0.035, z)):
            b.cyl(0.016, 0.12, "chrome", 10)
    lbl = "ult_label_4" if on else "ult_label"
    if variant == "ajar":
        with b.at(loc=(x0, FY0, 0), rot=(0, 0, -55)):
            freezer_door(b, 0, x1 - x0, z0, z1, -DT, lbl)
        b.collider((-FW, FY0, 0), (FW, FY1, FZ1))
        b.collider((x0 - 0.06, -1.06, z0), (0.08, FY0, z1))
    else:
        freezer_door(b, x0, x1, z0, z1, FY0 - DT, lbl, frost=on)
        b.collider((-FW, FY0 - DT - 0.08, 0), (FW, FY1, FZ1))
    # the condenser grille on the right side, low down
    b.box((FW, -0.2, 0.2), (FW + 0.01, 0.3, 0.55), "dark", skip="L", texel=0.5)
    for k in range(6):
        z = 0.24 + k * 0.05
        b.box((FW + 0.01, -0.18, z), (FW + 0.02, 0.28, z + 0.02), "grey", skip="L", texel=0.4)
    return b


# ---- the autoclave ----------------------------------------------------------------------------------
def autoclave():
    """A floor-standing steam sterilizer: a round pressure door on the left of a stainless front, the
    control panel on the right, louvred side panels, the steam and exhaust lines up to the ceiling."""
    b = Builder("cgLabAutoclaveModel")
    b.block = dict(dim=(2, 3, 3), title="Autoclave", wear=1.15)
    materials(b)
    b.material("lagging", kind="laminate", color=(0.74, 0.72, 0.66), under=(0.5, 0.45, 0.35), chips=0.3, rust=0.0)

    X, Y0, Y1, Z1 = 0.92, -1.40, 1.45, 2.45
    b.box((-X + 0.03, Y0 + 0.03, 0), (X - 0.03, Y1 - 0.03, 0.12), "dark", skip="D", texel=0.4)   # the kick plate
    b.box((-X, Y0, 0.12), (X, Y1, Z1), "stainless", skip="D", texels={"B": 0.3, "T": 0.5})
    # louvred panels on both sides
    for side in (-1, 1):
        sx = side * X
        for k in range(2):
            y0 = -1.0 + k * 1.2
            b.box((min(sx, sx + side * 0.012), y0, 0.5), (max(sx, sx + side * 0.012), y0 + 0.9, 1.9), "stainless",
                  skip="L" if side > 0 else "R", texel=0.6)
            for j in range(8):
                z = 0.62 + j * 0.15
                b.box((min(sx, sx + side * 0.03), y0 + 0.08, z), (max(sx, sx + side * 0.03), y0 + 0.82, z + 0.04),
                      "grey", skip="L" if side > 0 else "R", texel=0.4)

    # the pressure door: a flange on the front, the door on a swing arm, the locking wheel, the dogs
    dcx, dcz = -0.3, 1.2
    with b.at(loc=(dcx, Y0, dcz), rot=(90, 0, 0)):          # local z points out of the front
        b.cyl(0.6, 0.04, "stainless", 40, caps="T")
        with b.at(loc=(0, 0, 0.04)):
            b.cyl(0.53, 0.035, "rubber", 40, caps="")
            b.cyl(0.52, 0.13, "stainless", 40)
            with b.at(loc=(0, 0, 0.13)):
                for k in range(6):
                    with b.at(rot=(0, 0, k * 60 + 15)):
                        b.box((0.12, -0.02, 0), (0.46, 0.02, 0.03), "stainless", skip="D", texel=0.5)
                b.cyl(0.09, 0.08, "stainless", 16)
                with b.at(loc=(0, 0, 0.12)):
                    b.cyl(0.05, 0.06, "chrome", 12)
                    b.tube(parts.ring_pts(0.28, 28, 0.04), 0.022, "chrome", 8, closed=True)
                    for k in range(4):
                        a = math.radians(45 + 90 * k)
                        b.tube([(0.04 * math.cos(a), 0.04 * math.sin(a), 0.03),
                                (0.27 * math.cos(a), 0.27 * math.sin(a), 0.04)], 0.014, "chrome", 6)
        for k in range(10):
            with b.at(rot=(0, 0, k * 36)):
                b.box((0.48, -0.035, 0.04), (0.6, 0.035, 0.11), "grey", skip="D", texel=0.4)
    # the hinge on the door's left edge: two knuckles on a pin
    for z in (dcz - 0.32, dcz + 0.2):
        with b.at(loc=(dcx - 0.55, Y0 - 0.1, z)):
            b.cyl(0.035, 0.12, "grey", 12)
    with b.at(loc=(dcx - 0.55, Y0 - 0.1, dcz - 0.36)):
        b.cyl(0.015, 0.7, "chrome", 8)

    # the control panel on the right: the printed panel, two gauges over it, a printer slot, a key
    px0, px1, pz0, pz1 = 0.38, 0.88, 1.0, 1.8
    b.box((px0 - 0.02, Y0 - 0.03, pz0 - 0.02), (px1 + 0.02, Y0, pz1 + 0.02), "grey", skip="B", texel=0.5)
    label(b, "clave_panel", px0, pz0, px1, pz1, Y0 - 0.031, texel=2.4)
    for gx in (0.27, 0.73):
        gauge(b, px0 + (px1 - px0) * gx, Y0 - 0.031, pz1 - (pz1 - pz0) * 0.2, r=0.07)
    b.box((0.52, Y0 - 0.06, 0.82), (0.74, Y0, 0.9), "dark", skip="B", texel=0.4)
    b.box((0.55, Y0 - 0.061, 0.85), (0.71, Y0 - 0.06, 0.86), "black_plastic", skip="B", texel=0.3)
    label(b, "clave_plate", -0.86, 0.26, -0.56, 0.44, Y0 - 0.001)
    label(b, "biohazard", 0.5, 2.0, 0.76, 2.26, Y0 - 0.001)

    # the lines out of the top: steam in (lagged) and exhaust, valves on both, to the ceiling
    for x, y, lag in ((-0.55, 1.0, True), (0.3, 1.1, False), (0.65, 0.6, False)):
        r = 0.07 if lag else 0.04
        b.tube([(x, y, Z1), (x, y, 4.0)], r, "lagging" if lag else "stainless", 10, caps=False)
        with b.at(loc=(x, y, Z1)):
            b.cyl(r + 0.03, 0.03, "stainless", 12)
        with b.at(loc=(x, y, 3.97)):
            b.cyl(r + 0.04, 0.03, "grey", 12)
        with b.at(loc=(x, y - r - 0.02, 2.9), rot=(90, 0, 0)):
            b.cyl(0.02, 0.08, "grey", 8)
            with b.at(loc=(0, 0, 0.08)):
                b.tube(parts.ring_pts(0.07, 16), 0.01, "dark", 5, closed=True)
                for a in (0, 120, 240):
                    b.tube([(0, 0, 0), (0.07 * math.cos(math.radians(a)), 0.07 * math.sin(math.radians(a)), 0)], 0.007,
                           "dark", 4)
    b.collider((-X, Y0, 0), (X, Y1, Z1))
    b.collider((-X, Y0 - 0.36, dcz - 0.6), (dcx + 0.6, Y0, dcz + 0.6))
    return b


# ---- the biosafety cabinet ------------------------------------------------------------------------------
def bio_cabinet():
    """A class II biosafety cabinet on its stand: the work zone behind a smashed sash, the blower
    housing and control strip over it, an exhaust collar on top."""
    b = Builder("cgLabBioCabinetModel")
    b.block = dict(dim=(2, 2, 1), title="Biosafety Cabinet", wear=1.2)
    materials(b)
    b.material("tube_glass", kind="plastic", color=(0.5, 0.55, 0.52), rough=0.1, dust=0.6)
    b.material("tube_cap", kind="plastic", color=(0.55, 0.08, 0.06), rough=0.4)
    b.material("rack", kind="plastic", color=(0.1, 0.32, 0.55), rough=0.4)

    X, Y0, Y1 = 0.88, -0.4, 0.4
    ZW, ZS0, ZS1, ZT = 0.84, 1.06, 1.5, 1.95        # work surface, sash bottom and top, top of the box
    # the stand
    for sx in (-1, 1):
        for y in (Y0 + 0.08, Y1 - 0.06):
            b.box((sx * 0.8 - 0.025, y - 0.025, 0.03), (sx * 0.8 + 0.025, y + 0.025, 0.72), "grey", skip="D", texel=0.4)
            with b.at(loc=(sx * 0.8, y, 0)):
                b.cyl(0.03, 0.03, "chrome", 8)
        b.box((sx * 0.8 - 0.02, Y0 + 0.08, 0.2), (sx * 0.8 + 0.02, Y1 - 0.06, 0.24), "grey", texel=0.4)
    b.box((-0.8, Y1 - 0.08, 0.2), (0.8, Y1 - 0.04, 0.24), "grey", texel=0.4)
    # the body round the work zone, open at the front
    b.box((-X, Y0, 0.72), (X, Y1, ZT), "enamel", skip="F", texels={"B": 0.3, "D": 0.3})
    with b.surface((Y0, 0.72), (Y0, ZT)):
        parts.frame(b, (-X, 0), (X, ZT - 0.72), (-0.8, ZW - 0.72), (0.8, ZS1 - 0.72), "enamel")
    cavity(b, (-0.8, Y0, ZW), (0.8, 0.32, ZS1), "stainless", mats={"B": "grey"})
    # the work tray's front grille, the back wall's perforated panel
    b.box((-0.8, Y0 - 0.01, ZW - 0.03), (0.8, Y0 + 0.08, ZW + 0.01), "dark", skip="D", texel=0.5)
    for k in range(20):
        x = -0.76 + k * 0.08
        b.box((x, Y0 + 0.01, ZW + 0.01), (x + 0.03, Y0 + 0.07, ZW + 0.012), "stainless", skip="D", texel=0.3)
    b.box((-0.7, 0.31, ZW + 0.1), (0.7, 0.32, ZS1 - 0.1), "dark", skip="B", texel=0.4)
    # the sash: a frame up the front, the glass smashed out of it
    for x0, x1 in ((-0.8, -0.76), (0.76, 0.8)):
        b.box((x0, Y0 - 0.03, ZS0), (x1, Y0, ZS1), "chrome", skip="B", texel=0.4)
    for z0, z1 in ((ZS0, ZS0 + 0.04), (ZS1 - 0.04, ZS1)):
        b.box((-0.76, Y0 - 0.03, z0), (0.76, Y0, z1), "chrome", skip="B", texel=0.4)
    g = Y0 - 0.015
    shard(b, [(-0.76, g, ZS0 + 0.04), (-0.42, g, ZS0 + 0.04), (-0.6, g, ZS0 + 0.2)])
    shard(b, [(0.2, g, ZS0 + 0.04), (0.76, g, ZS0 + 0.04), (0.76, g, ZS0 + 0.28), (0.48, g, ZS0 + 0.12)])
    shard(b, [(-0.76, g, ZS1 - 0.04), (-0.76, g, ZS1 - 0.22), (-0.3, g, ZS1 - 0.04)])
    shard(b, [(0.4, g, ZS1 - 0.04), (0.76, g, ZS1 - 0.04), (0.76, g, ZS1 - 0.14)])
    # the control strip over the sash
    label(b, "bsc_strip", -0.8, ZS1 + 0.18, 0.8, ZS1 + 0.36, Y0 - 0.001, texel=2.2)
    # on top: the exhaust collar and the blower housing's grille
    with b.at(loc=(0.2, 0.02, ZT)):
        b.cyl(0.16, 0.12, "stainless", 20, caps="")
        b.lathe([(0.16, 0.12), (0.16, 0.13), (0.0, 0.13)], "dark", 20)
    b.box((-0.7, -0.25, ZT), (-0.2, 0.25, ZT + 0.015), "grey", skip="D", texel=0.4)
    for k in range(6):
        y = -0.21 + k * 0.08
        b.box((-0.66, y, ZT + 0.015), (-0.24, y + 0.03, ZT + 0.025), "stainless", skip="D", texel=0.3)
    # what was being worked on: a rack of tubes, one fallen, a bottle on its side
    b.box((-0.5, -0.12, ZW), (-0.2, 0.0, ZW + 0.05), "rack", texel=0.6)
    for k in range(5):
        with b.at(loc=(-0.47 + k * 0.06, -0.06, ZW + 0.01)):
            b.cyl(0.012, 0.11, "tube_glass", 8, caps="D")
            if k != 2:
                with b.at(loc=(0, 0, 0.11)):
                    b.cyl(0.014, 0.02, "tube_cap", 8)
    with b.at(loc=(-0.05, -0.15, ZW + 0.012), rot=(0, 90, 35)):
        b.cyl(0.012, 0.11, "tube_glass", 8)
    with b.at(loc=(0.35, 0.05, ZW + 0.05), rot=(90, 0, -20)):
        b.lathe([(0.0, -0.09), (0.05, -0.09), (0.05, 0.03), (0.02, 0.07), (0.02, 0.1), (0.0, 0.1)], "tube_glass", 14)
    b.collider((-X, Y0 - 0.03, 0.72), (X, Y1, ZT))
    for sx in (-1, 1):
        b.collider((sx * 0.8 - 0.03, Y0 + 0.05, 0), (sx * 0.8 + 0.03, Y1 - 0.03, 0.72))
    return b


# ---- the exhaust HEPA housing ----------------------------------------------------------------------------
def filter_bank(variant):
    """A bag-in/bag-out housing two cells long, the exhaust duct up to the ceiling. 'open' is bank 3:
    its access doors off, its filters out, a tag on it."""
    b = Builder({"closed": "cgLabFilterBankModel", "open": "cgLabFilterBankOpenModel"}[variant])
    b.block = dict(dim=(2, 3, 1), title={"closed": "HEPA Filter Housing", "open": "HEPA Filter Housing (open)"}[variant],
                   wear={"closed": 1.0, "open": 1.25}[variant])
    materials(b)
    b.material("galv", kind="metal", color=(0.6, 0.61, 0.6), metal=0.45, rough=0.6, rust=0.4)
    b.material("filter_face", kind="print", image="lab_labels.png", under=None, peel=0.0, rough=0.8, dust=0.9)
    b.material("filter_frame", kind="metal", color=(0.62, 0.63, 0.64), rough=0.4)

    X, Y0, Y1, Z1 = 0.94, -0.38, 0.44, 2.55
    b.box((-X, Y0 + 0.02, 0), (X, Y1 - 0.02, 0.12), "dark", skip="D", texel=0.4)
    dx0, dx1, dz0, dz1 = 0.06, 0.86, 0.35, 2.2        # each door, mirrored about x = 0
    if variant == "open":
        b.box((-X, Y0, 0.12), (X, Y1, Z1), "galv", skip="DF", texels={"B": 0.3})
        with b.surface((Y0, 0.12), (Y0, Z1)):
            parts.frame(b, (-X, 0), (X, Z1 - 0.12), (-dx1, dz0 - 0.12), (dx1, dz1 - 0.12), "galv")
        cavity(b, (-dx1, Y0, dz0), (dx1, 0.2, dz1), "galv", mats={"B": "dark"})
        # the empty frame: a mullion and a transom with their knife-edge channels
        b.box((-0.03, Y0 + 0.02, dz0), (0.03, 0.2, dz1), "galv", texel=0.5)
        b.box((-dx1, Y0 + 0.02, 1.25), (dx1, 0.2, 1.31), "galv", texel=0.5)
        for x in (-dx1 + 0.02, -0.05, 0.03, dx1 - 0.04):
            b.box((x, 0.12, dz0), (x + 0.02, 0.2, dz1), "chrome", texel=0.3)
        # filters out on the floor: one leant against the housing, one flat
        with b.at(loc=(-0.45, Y0 - 0.26, 0), rot=(-12, 0, 0)):
            b.box((-0.3, -0.15, 0), (0.3, 0.15, 0.6), "filter_frame", mats={"F": "filter_face"},
                  art={"F": uv("filter")}, texels={"F": 1.2})
        with b.at(loc=(0.45, Y0 - 0.45, 0), rot=(0, 0, 8)):
            b.box((-0.3, -0.3, 0), (0.3, 0.3, 0.3), "filter_frame", mats={"T": "filter_face"},
                  art={"T": uv("filter")}, texels={"T": 1.2})
        # bank 3's tag, wired to the frame
        b.tube([(-0.9, Y0 - 0.005, 1.86), (-0.84, Y0 - 0.02, 1.78)], 0.002, "dark", 4)
        with b.at(loc=(-0.84, Y0 - 0.02, 1.78), rot=(0, 8, 0)):
            label(b, "hepa_tag", -0.06, -0.24, 0.06, 0, 0, texel=2.0)
            b.quad((0.06, 0.0005, -0.24), (-0.06, 0.0005, -0.24), (-0.06, 0.0005, 0), (0.06, 0.0005, 0), "enamel",
                   texel=0.4)
        b.collider((-X, Y0, 0), (X, Y1, Z1))
        b.collider((-0.75, -0.75, 0), (0.75, Y0, 0.6))
    else:
        b.box((-X, Y0, 0.12), (X, Y1, Z1), "galv", skip="D", texels={"B": 0.3})
        for side in (-1, 1):
            x0, x1 = sorted((side * dx0, side * dx1))
            b.box((x0, Y0 - 0.03, dz0), (x1, Y0, dz1), "galv", skip="B", texel=0.8)
            # two clamp latches on the outer edge, a bag ring in the middle
            for z in (0.7, 1.85):
                with b.at(loc=(side * (dx1 - 0.08), Y0 - 0.03, z)):
                    b.box((-0.04, -0.05, -0.06), (0.04, 0, 0.06), "dark", skip="B", texel=0.4)
                    b.box((-0.015, -0.09, -0.1), (0.015, -0.05, 0.03), "chrome", texel=0.4)
            with b.at(loc=(side * 0.46, Y0 - 0.03, 1.2), rot=(90, 0, 0)):
                b.lathe([(0.2, 0), (0.2, 0.06), (0.17, 0.06), (0.17, 0.02), (0.0, 0.02)], "galv", 28)
                b.tube(parts.ring_pts(0.185, 24, 0.04), 0.008, "rubber", 5, closed=True)
        b.collider((-X, Y0 - 0.12, 0), (X, Y1, Z1))
    label(b, "hepa_plate", -0.75, 2.24, -0.25, 2.54, Y0 - 0.032 if variant == "closed" else Y0 - 0.001)
    gauge(b, 0.45, Y0 - 0.001, 2.39, r=0.07)
    # the transition and the duct up to the ceiling
    b.box((-0.45, -0.22, Z1), (0.45, 0.3, 2.75), "galv", skip="D", texel=0.6)
    # the duct ends under its ceiling flange, so it's a closed tube from the transition to the flange
    b.box((-0.35, -0.14, 2.75), (0.35, 0.22, 2.97), "galv", skip="DT", texel=0.6)
    b.box((-0.38, -0.17, 2.97), (0.38, 0.25, 3.0), "grey", texel=0.4)
    return b


# ---- the decon shower ---------------------------------------------------------------------------------------
def decon_shower():
    """An emergency decontamination shower against a wall (the back of its cell): a stainless back
    plate, a manifold of drench heads overhead, spray bars down both sides, the pull handle, a
    drain grate in the floor."""
    b = Builder("cgLabDeconShowerModel")
    b.block = dict(dim=(1, 3, 1), title="Decon Shower", wear=1.15)
    materials(b)
    b.material("pipe", kind="paint_metal", color=(0.1, 0.38, 0.16), rust=0.3)
    b.material("handle", kind="paint_metal", color=(0.12, 0.42, 0.18), rust=0.2)

    PY = 0.44                      # the plate's front
    b.box((-0.42, PY, 0.02), (0.42, 0.5, 2.5), "stainless", texels={"T": 0.3, "B": 0.2})
    label(b, "decon_sign", -0.2, 1.48, 0.2, 1.78, PY - 0.001)
    # supply up from the floor on the left, across the top, the drench heads hanging from it
    MZ, MY = 2.3, 0.3
    b.tube([(-0.36, MY, 0.0), (-0.36, MY, MZ), (0.36, MY, MZ)], 0.026, "pipe", 10)
    for x, z in ((-0.36, MZ), (0.36, MZ), (-0.36, 0.9), (0.36, 0.9)):     # brackets off the plate
        b.box((x - 0.02, MY + 0.02, z - 0.03), (x + 0.02, PY, z + 0.03), "stainless", skip="B", texel=0.3)
    for x in (-0.18, 0.0, 0.18):
        b.tube([(x, MY, MZ), (x, MY - 0.12, MZ - 0.12)], 0.014, "pipe", 6)
        with b.at(loc=(x, MY - 0.12, MZ - 0.2)):
            b.lathe([(0.0, 0.0), (0.07, 0.02), (0.06, 0.05), (0.018, 0.09)], "stainless", 16)
    # the spray bars down both sides, a nozzle every 40 cm
    for x in (-0.36, 0.36):
        if x > 0:
            b.tube([(x, MY, MZ), (x, MY, 0.4)], 0.018, "pipe", 8)
        for z in (0.6, 1.0, 1.4, 1.8):
            sx = -1 if x > 0 else 1
            with b.at(loc=(x, MY, z), rot=(0, 90 * sx, 0)):
                b.cyl(0.012, 0.05, "stainless", 8)
    # the valve on the manifold and its pull rod with a triangle handle
    with b.at(loc=(0.12, MY, MZ - 0.05)):
        b.box((-0.05, -0.05, -0.04), (0.05, 0.05, 0.08), "stainless", texel=0.4)
    b.tube([(0.12, MY - 0.05, MZ - 0.02), (0.12, MY - 0.16, MZ - 0.02), (0.12, MY - 0.16, 1.82)], 0.006, "chrome", 5)
    b.tube([(0.12, MY - 0.16, 1.82), (0.04, MY - 0.16, 1.68), (0.2, MY - 0.16, 1.68)], 0.012, "handle", 6, closed=True)
    # the drain grate
    b.box((-0.32, -0.22, 0), (0.32, 0.4, 0.008), "dark", skip="D", texel=0.4)
    for k in range(9):
        y = -0.2 + k * 0.07
        b.box((-0.3, y, 0.008), (0.3, y + 0.03, 0.014), "stainless", skip="D", texel=0.3)
    b.collider((-0.42, 0.24, 0.02), (0.42, 0.5, 2.5))
    return b


# ---- Chamber B: the porthole and the hatch ---------------------------------------------------------------------
def chamber_port():
    """A wall block of Chamber B's steel with a round viewing port through it: a bolted flange on
    both faces, a tunnel through the wall, a pane of glass just inside each face."""
    b = Builder("cgLabChamberPortModel")
    b.block = dict(dim=(1, 1, 1), title="Chamber Porthole", wear=1.0)
    materials(b)
    # light grey: a model block set into a wall is lit by its own cell and comes out darker than the wall
    b.material("plate", kind="paint_metal", color=(0.66, 0.67, 0.66), rust=0.35)

    R, CZ, N = 0.2, 0.5, 24
    # the four sides a wall block shows where it meets its neighbours
    b.box((-0.5, -0.5, 0), (0.5, 0.5, 1), "plate", skip="FB", texel=0.3)
    # each face: a plate with a round hole, fanned from the hole to the square's edge
    for y, front in ((-0.5, True), (0.5, False)):
        for i in range(N):
            a0, a1 = 2 * math.pi * i / N, 2 * math.pi * (i + 1) / N
            pts = []
            for a in (a0, a1):
                c, s = math.cos(a), math.sin(a)
                k = 0.5 / max(abs(c), abs(s))
                pts.append(((R * c, CZ + R * s), (k * c, CZ + k * s)))
            (i0, o0), (i1, o1) = pts
            quad = [(i0[0], y, i0[1]), (o0[0], y, o0[1]), (o1[0], y, o1[1]), (i1[0], y, i1[1])]
            b.face(quad if front else list(reversed(quad)), "plate", texel=0.8)
        # the flange round the hole and its bolts
        with b.at(loc=(0, y, CZ), rot=(90 if front else -90, 0, 0)):
            b.lathe([(R + 0.1, 0.0), (R + 0.1, 0.02), (R + 0.09, 0.035), (R, 0.035), (R, 0.0)], "stainless", N, hard=30)
            bolts(b, R + 0.06, 8, 0.035, phase=math.pi / 8)
    # the tunnel through the wall (its faces turned in: the profile runs top to bottom) and the glass
    with b.at(loc=(0, 0.5, CZ), rot=(90, 0, 0)):
        b.lathe([(R, 1.0), (R, 0.0)], "plate", N, texel=0.5)
    for y, front in ((-0.47, True), (0.47, False)):        # a pane just inside each face, where the light reaches it
        with b.at(loc=(0, y, CZ), rot=(90 if front else -90, 0, 0)):
            b.face(parts.ring_pts(R, N), "glass", texel=0.6)
    b.collider((-0.5, -0.5, 0), (0.5, 0.5, 1))
    return b


def chamber_hatch():
    """Chamber B's pressure door, blown off its hinges and lying on the floor, propped at one end on
    broken concrete: the stencil on its face, a small port, the dogs round its edge, a torn hinge."""
    b = Builder("cgLabChamberHatchModel")
    b.block = dict(dim=(2, 1, 2), title="Chamber Hatch (blown out)", wear=1.35)
    materials(b)
    b.material("plate", kind="paint_metal", color=(0.42, 0.44, 0.45), rust=0.45)
    b.material("concrete", kind="laminate", color=(0.5, 0.49, 0.46), under=(0.4, 0.39, 0.37), chips=0.6, rust=0.0)
    # the stencil wears less than the door round it, or the rust takes the words
    b.material("stencil", kind="print", image="lab_labels.png", under=(0.42, 0.44, 0.45), peel=0.1, fade=0.15,
               rough=0.6, dust=0.3, grime=0.4, rust=0.0, wear=0.55)

    W, L, T = 0.6, 0.92, 0.1          # half width, half length, thickness
    # the rubble it landed on
    for x, y, s, rz, tilt in ((-0.35, 0.78, 0.16, 15, 8), (0.3, 0.82, 0.13, -30, -12), (0.05, 0.92, 0.1, 50, 20),
                              (0.55, 0.5, 0.07, 10, 30), (-0.62, 0.3, 0.06, 70, -25)):
        with b.at(loc=(x, y, 0), rot=(tilt, tilt * 0.5, rz)):
            b.box((-s, -s * 0.7, -0.02), (s * 0.9, s * 0.8, s * 1.15), "concrete", texel=0.6)
    # pivoted on its low end, the far end up on the rubble
    with b.at(loc=(0, -L, 0.0), rot=(math.degrees(math.atan2(0.17, 2 * L)), 0, 4)), b.at(loc=(0, L, 0)):
        b.box((-W, -L, 0), (W, L, T), "plate", texels={"D": 0.3})
        # the face that was outside: the stencil, the gasket, the dogs, the port
        b.box((-W + 0.03, -L + 0.03, T), (W - 0.03, L - 0.03, T + 0.012), "rubber", skip="D", texel=0.4)
        b.box((-W + 0.06, -L + 0.06, T + 0.012), (W - 0.06, L - 0.06, T + 0.02), "plate", skip="D", texel=0.8)
        u0, v0, u1, v1 = uv("hatch_stencil")
        sz = T + 0.0205
        b.quad((-0.5, -0.1, sz), (0.5, -0.1, sz), (0.5, 0.233, sz), (-0.5, 0.233, sz), "stencil", art=(u0, v0, u1, v1),
               texel=2.0)
        with b.at(loc=(0, 0.55, T + 0.02)):
            b.lathe([(0.2, 0.0), (0.2, 0.03), (0.14, 0.03), (0.14, 0.0)], "stainless", 24)
            b.face(parts.ring_pts(0.14, 24, 0.012), "glass", texel=0.6)
            bolts(b, 0.17, 6, 0.03)
        # the dogs: latch bars standing out of the edges, two of them bent
        for x, y, out, bent in ((-W, -0.5, 180, 0), (-W, 0.3, 180, 25), (W, -0.5, 0, -40), (W, 0.3, 0, 0),
                                (0, -L, 270, 0), (0, L, 90, 15)):
            with b.at(loc=(x, y, T * 0.5), rot=(0, 0, out + bent)):
                b.box((-0.02, -0.05, -0.03), (0.08, 0.05, 0.03), "stainless", texel=0.4)
        # the hinge knuckles torn off on one long side, their plates ripped
        for y in (-0.55, 0.45):
            with b.at(loc=(-W - 0.04, y, T * 0.5), rot=(90, 0, 0)):
                b.cyl(0.04, 0.18, "grey", 10)
            shard(b, [(-W, y - 0.02, T * 0.2), (-W - 0.12, y + 0.04, T * 0.3), (-W - 0.16, y + 0.12, T * 0.5),
                      (-W - 0.06, y + 0.17, T * 0.6), (-W, y + 0.16, T * 0.5)], "grey")
    b.collider((-W - 0.1, -L, 0), (W + 0.1, L, 0.32))
    return b


MODELS = {
    "freezer": lambda: freezer("closed"),
    "freezer_ajar": lambda: freezer("ajar"),
    "freezer_running": lambda: freezer("running"),
    "autoclave": autoclave,
    "bio_cabinet": bio_cabinet,
    "filter_bank": lambda: filter_bank("closed"),
    "filter_bank_open": lambda: filter_bank("open"),
    "decon_shower": decon_shower,
    "chamber_port": chamber_port,
    "chamber_hatch": chamber_hatch,
}


def build(variant="freezer"):
    return MODELS[variant]()

