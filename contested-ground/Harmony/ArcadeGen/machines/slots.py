"""Casino slot machines on their stands: three mechanical reel slots with pull handles, two
upright video slots and a slant-top video poker machine. One builder; they differ in outline,
finish and artwork.

Classic reel glass art has a black band where the reels show through. `window` is that band as
(u0, u1, v0, v1) of the image, measured from the art, so the hole in the glass matches it."""
import math

from cgarcade.build import Builder

from . import parts
from .upright import T, inset

CLASSIC_SIDE = [(-0.22, 0.72, "bottom"), (0.25, 0.72, "back"), (0.25, 1.66, "top"), (-0.22, 1.66, "glass"), (-0.22, 1.18, "deck"),
                (-0.32, 1.12, "lip"), (-0.32, 1.08, "under"), (-0.22, 1.05, "belly")]
VIDEO_SIDE = [(-0.24, 0.72, "bottom"), (0.26, 0.72, "back"), (0.26, 1.58, "top"), (-0.15, 1.58, "screen"), (-0.23, 1.12, "deck"),
              (-0.40, 1.07, "lip"), (-0.40, 1.03, "under"), (-0.24, 1.00, "belly")]
SLANT_SIDE = [(-0.28, 0.62, "bottom"), (0.26, 0.62, "back"), (0.26, 1.40, "top"), (0.04, 1.40, "screen"), (-0.22, 1.00, "deck"),
              (-0.38, 0.95, "lip"), (-0.38, 0.90, "under"), (-0.28, 0.88, "belly")]

VARIANTS = {
    "tumbleweed": dict(name="casinoSlotTumbleweed", title="Slot Machine (Lucky Tumbleweed)", kind="classic", art="tumbleweed", half=0.28,
                       body=(0.36, 0.05, 0.035), stand="wood", trim="chrome", knob=(0.62, 0.03, 0.03), reels=(1, 5, 0),
                       window=(0.107, 0.893, 0.317, 0.699), wear=1.2),
    "atomic": dict(name="casinoSlotAtomic", title="Slot Machine (Atomic Sevens)", kind="classic", art="atomic", half=0.28,
                   body=(0.07, 0.40, 0.40), stand=(0.62, 0.58, 0.48), trim="chrome", knob=(0.75, 0.74, 0.7), reels=(0, 6, 2),
                   window=(0.162, 0.838, 0.352, 0.647), wear=1.0),
    "paydirt": dict(name="casinoSlotPaydirt", title="Slot Machine (Paydirt)", kind="classic", art="paydirt", half=0.28,
                    body=(0.035, 0.06, 0.2), stand=(0.03, 0.03, 0.032), trim="gold", knob=(0.8, 0.6, 0.04), reels=(0, 4, 1),
                    window=(0.080, 0.921, 0.238, 0.707), wear=1.4),
    "doubloons": dict(name="casinoVideoDoubloons", title="Video Slot (Deep Sea Doubloons)", kind="video", art="doubloons", half=0.29,
                      body=(0.02, 0.11, 0.16), stand=(0.02, 0.06, 0.09), trim="chrome", wear=1.1),
    "cosmic": dict(name="casinoVideoCosmic", title="Video Slot (Cosmic Cash)", kind="video", art="cosmic", half=0.29,
                   body=(0.03, 0.022, 0.04), stand=(0.03, 0.022, 0.04), trim=(0.28, 0.05, 0.38), wear=1.25),
    "poker": dict(name="casinoVideoPoker", title="Video Poker (Aces High)", kind="slant", art="poker", half=0.28,
                  body=(0.03, 0.03, 0.032), stand=(0.2, 0.03, 0.03), trim="chrome", wear=1.15),
}


def build(variant="tumbleweed"):
    c = VARIANTS[variant]
    b = Builder(c["name"])
    b.block = dict(dim=(1, 2, 1), title=c["title"], wear=c["wear"])
    side = {"classic": CLASSIC_SIDE, "video": VIDEO_SIDE, "slant": SLANT_SIDE}[c["kind"]]
    top = machine(b, c, side)
    ys = [p[0] for p in side]
    reach = c["half"] + (0.09 if c["kind"] == "classic" else 0.0)
    b.collider((-c["half"], min(min(ys), -0.37), 0.0), (reach, max(ys) + 0.01, top))
    return b


def materials(b, c):
    art = c["art"]
    b.material("body", kind="paint_metal", color=c["body"], rust=0.4)
    b.material("inside", kind="laminate", color=(0.02, 0.02, 0.02), chips=0.2)
    if c["stand"] == "wood":
        b.material("stand", kind="wood", wood=((0.24, 0.13, 0.055), (0.11, 0.055, 0.025)), grain="x", chips=0.5, under="board")
    else:
        b.material("stand", kind="laminate", color=c["stand"])
    if c["trim"] == "chrome":
        b.material("trim", kind="chrome")
    elif c["trim"] == "gold":
        b.material("trim", kind="chrome", color=(0.78, 0.6, 0.28), rust=0.15)
    else:
        b.material("trim", kind="plastic", color=c["trim"], scratch=0.9)
    b.material("topper", kind="plexi", image=f"{art}_topper.png")
    b.material("belly", kind="plexi", image=f"{art}_belly.png")
    if c["kind"] == "classic":
        b.material("glass", kind="plexi", image=f"{art}_glass.png")
        b.material("reel", kind="print", image=f"{art}_reel.png", wrap=True, under=None, chips=0.0, rough=0.35, dust=0.3, grime=0.5, peel=0.0, fade=0.6)
        b.material("knob", kind="plastic", color=c["knob"], rough=0.2)
    else:
        b.material("screen", kind="screen", burn=f"{art}_screen.png")
        b.material("bezel", kind="plastic", color=(0.012, 0.012, 0.013), rough=0.2, dust=0.9)
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("hole", kind="plastic", color=(0.008, 0.008, 0.008), rough=0.9, dust=0.2)
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)
    b.material("btn_red", kind="plastic", color=(0.62, 0.03, 0.03))
    b.material("btn_white", kind="plastic", color=(0.75, 0.74, 0.7))
    b.material("btn_yellow", kind="plastic", color=(0.8, 0.6, 0.04))
    b.material("btn_green", kind="plastic", color=(0.05, 0.45, 0.08))
    b.material("lamp", kind="plastic", color=(0.05, 0.3, 0.08), rough=0.2)
    b.material("candle_red", kind="plastic", color=(0.55, 0.04, 0.04), rough=0.15, dust=0.9)
    b.material("candle_white", kind="plastic", color=(0.72, 0.7, 0.64), rough=0.15, dust=0.9)


def stand(b, c, ys, z1):
    """The base cabinet the machine sits on, with a door and a kick plate."""
    hx = c["half"] - 0.01
    y0, y1 = ys
    b.box((-hx, y0, 0.0), (hx, y1, z1), "stand", skip="DT", texels={"B": 0.5})
    b.box((-hx - 0.004, y0 - 0.004, 0.0), (hx + 0.004, y1 + 0.004, 0.07), "metal_black", skip="DT", texel=0.6)
    with b.surface((y0, 0.07), (y0, z1)) as h:
        b.box((-hx + 0.04, 0.05, 0), (hx - 0.04, h - 0.05, 0.005), "stand", skip="D")
        with b.at(loc=(hx - 0.08, h * 0.62, 0.005)):
            b.lathe([(0.012, 0), (0.012, 0.004), (0.008, 0.007), (0, 0.007)], "chrome", 12)


def coin_tray(b, y_front, z, half_w=0.2, depth=0.15):
    """A chrome payout tray sticking out of the cabinet front at height z."""
    y0, y1 = y_front - depth, y_front + 0.005
    b.box((-half_w, y0, z - 0.02), (half_w, y1, z), "chrome", skip="B", texels={"D": 0.4})
    b.box((-half_w, y0, z), (half_w, y0 + 0.014, z + 0.065), "chrome", skip="D")
    for sx in (-1, 1):
        x0, x1 = (half_w - 0.014, half_w) if sx > 0 else (-half_w, -half_w + 0.014)
        b.box((x0, y0 + 0.014, z), (x1, y1, z + 0.065), "chrome", skip="DB")
    b.box((-half_w + 0.014, y0 + 0.014, z), (half_w - 0.014, y1, z + 0.0005), "hole", skip="D")
    # a few tokens left behind
    for i, (tx, ty) in enumerate(((-0.08, 0.05), (0.05, 0.07), (0.1, 0.035))):
        with b.at(loc=(tx, y0 + ty, z + 0.0005), rot=(0, 8 * i, 0)):
            b.cyl(0.013, 0.003, "trim", 10)


def candle(b, y, z):
    """The two-colour service light on top."""
    with b.at(loc=(0, y, z)):
        b.cyl(0.045, 0.018, "chrome", 14)
        with b.at(loc=(0, 0, 0.018)):
            b.cyl(0.037, 0.045, "candle_white", 14, caps="")
        with b.at(loc=(0, 0, 0.063)):
            b.cyl(0.037, 0.045, "candle_red", 14, caps="")
        with b.at(loc=(0, 0, 0.108)):
            b.cyl(0.041, 0.012, "chrome", 14)


def rect_button(b, x, y, w, h, mat):
    b.box((x - w / 2 - 0.004, y - h / 2 - 0.004, 0), (x + w / 2 + 0.004, y + h / 2 + 0.004, 0.004), "black_plastic", skip="D")
    b.rbox((x - w / 2, y - h / 2, 0.003), (x + w / 2, y + h / 2, 0.013), 0.003, mat, segs=1, skip_bottom=True)


def coin_entry(b, x, y):
    b.box((x - 0.035, y - 0.03, 0), (x + 0.035, y + 0.03, 0.006), "chrome", skip="D")
    b.box((x - 0.022, y - 0.018, 0.006), (x + 0.022, y + 0.018, 0.012), "coin_red", skip="D")
    b.box((x - 0.016, y - 0.0025, 0.012), (x + 0.016, y + 0.0025, 0.0125), "hole", skip="D")


def bill_acceptor(b, x, y):
    b.rbox((x - 0.055, y - 0.04, 0), (x + 0.055, y + 0.04, 0.03), 0.008, "black_plastic", segs=1, skip_bottom=True)
    b.box((x - 0.04, y - 0.004, 0.03), (x + 0.04, y + 0.004, 0.0305), "hole", skip="D")
    b.box((x - 0.045, y + 0.015, 0.03), (x + 0.045, y + 0.026, 0.032), "lamp", skip="D")


def reels(b, x0, x1, y0, y1, strip, symbols=7):
    """Three reels behind a window from (x0, y0) to (x1, y1) in the current surface frame.
    strip: the symbol each reel stops on (0 is the top of the strip art)."""
    hh = (y1 - y0) / 2
    yc = (y0 + y1) / 2
    r = max(0.085, hh * 1.28)
    zc = -(r + 0.01)
    # the window's walls and a black plate behind the reels: a closed box, so no line of sight
    # through the window reaches the inside of the cabinet
    wall = -zc
    b.quad((x0, y1, 0), (x0, y0, 0), (x0, y0, -wall), (x0, y1, -wall), "inside", texel=0.5)
    b.quad((x1, y0, 0), (x1, y1, 0), (x1, y1, -wall), (x1, y0, -wall), "inside", texel=0.5)
    b.quad((x0, y0, 0), (x1, y0, 0), (x1, y0, -wall), (x0, y0, -wall), "inside", texel=0.5)
    b.quad((x1, y1, 0), (x0, y1, 0), (x0, y1, -wall), (x1, y1, -wall), "inside", texel=0.5)
    b.quad((x0, y0, zc), (x1, y0, zc), (x1, y1, zc), (x0, y1, zc), "hole", texel=0.3)
    gap = 0.012
    rw = (x1 - x0 - 4 * gap) / 3
    lim = math.asin(min(0.98, (hh + 0.004) / r))
    segs = 10
    for i, sym in enumerate(strip):
        ra = x0 + gap + i * (rw + gap)
        rb = ra + rw
        vc = 1.0 - (sym + 0.5) / symbols
        for j in range(segs):
            a0 = -lim + 2 * lim * j / segs
            a1 = -lim + 2 * lim * (j + 1) / segs

            def p(x, a):
                return (x, yc + r * math.sin(a), zc + r * math.cos(a))

            uv = [(0, vc + a0 / (2 * math.pi)), (1, vc + a0 / (2 * math.pi)), (1, vc + a1 / (2 * math.pi)), (0, vc + a1 / (2 * math.pi))]
            b.face([p(ra, a0), p(rb, a0), p(rb, a1), p(ra, a1)], "reel", uv, texel=1.6)
    # the payline across the middle of the window
    b.box((x0 + 0.004, yc - 0.0015, -0.004), (x1 - 0.004, yc + 0.0015, -0.003), "btn_red", skip="D")


def handle(b, half, y, z):
    """The pull handle on the right side."""
    with b.at(loc=(half, y, z), rot=(0, 90, 0)):
        b.cyl(0.07, 0.022, "chrome", 16)
        with b.at(loc=(0, 0, 0.022)):
            b.cyl(0.05, 0.018, "chrome", 16)
    p0 = (half + 0.045, y, z)
    p1 = (half + 0.06, y - 0.035, z + 0.17)
    p2 = (half + 0.065, y - 0.05, z + 0.29)
    b.tube([p0, p1, p2], 0.012, "chrome", 8)
    with b.at(loc=(p2[0], p2[1], p2[2] + 0.025)):
        b.sphere(0.036, "knob", 14, 10)


def machine(b, c, side_lbl):
    materials(b, c)
    half = c["half"]
    kind = c["kind"]
    side = [(y, z) for y, z, _ in side_lbl]
    label = [l for _, _, l in side_lbl]
    n = len(side)
    z_base = side[0][1]
    ys = [p[0] for p in side]
    stand(b, c, (side[0][0] + 0.008, side[1][0] - 0.01), z_base)

    for sx in (1, -1):
        x0, x1 = (half - T, half) if sx > 0 else (-half, -half + T)
        outer, inner = ("R", "L") if sx > 0 else ("L", "R")
        b.extrude(side, x0, x1, "trim", cap_mat="body", caps=outer, skip_edges={label.index("bottom")},
                  edge_mats={label.index("back"): "body"}, cap_texel=0.9, texel=0.8)
        b.extrude(side, x0, x1, "inside", caps=inner, skip_edges=set(range(n)), cap_texel=0.4)

    w = half - T
    B = inset(side, 0.012)
    edge = {l: i for i, l in enumerate(label)}

    def ends(lbl):
        i = edge[lbl]
        return B[(i + 1) % n], B[i]

    for i, l in enumerate(label):
        if l in ("top", "back", "lip", "under"):
            a, d = B[(i + 1) % n], B[i]
            b.quad((-w, *a), (w, *a), (w, *d), (-w, *d), "body", texel=0.5 if l in ("back", "top") else 0.8)

    # belly glass in a trim frame
    with b.surface(*ends("belly")) as h:
        b.quad((-w, 0, 0), (w, 0, 0), (w, h, 0), (-w, h, 0), "body", texel=0.6)
        m = 0.025
        b.quad((-w + m, m, 0.004), (w - m, m, 0.004), (w - m, h - m, 0.004), (-w + m, h - m, 0.004), "belly", art=True, texel=1.4)
        for lo, hi in (((-w + 0.01, 0.01), (w - 0.01, m)), ((-w + 0.01, h - m), (w - 0.01, h - 0.01)),
                       ((-w + 0.01, m), (-w + m, h - m)), ((w - m, m), (w - 0.01, h - m))):
            b.box((*lo, 0), (*hi, 0.008), "trim", skip="D", texel=0.6)
        with b.at(loc=(w - 0.06, h * 0.5, 0.008)):
            b.lathe([(0.011, 0), (0.011, 0.004), (0.007, 0.007), (0, 0.007)], "chrome", 10)

    coin_tray(b, side[0][0] + 0.008, z_base - 0.07)

    # the deck: coin entry and buttons (and the bill acceptor on the video machines)
    with b.surface(*ends("deck")) as h:
        b.quad((-w, 0, 0), (w, 0, 0), (w, h, 0), (-w, h, 0), "body", texel=0.8)
        yc = h * 0.5
        if kind == "classic":
            rect_button(b, -0.17, yc, 0.05, 0.03, "btn_yellow")
            rect_button(b, -0.1, yc, 0.05, 0.03, "btn_red")
            rect_button(b, -0.01, yc, 0.07, 0.035, "btn_white")
            coin_entry(b, 0.15, yc)
        elif kind == "video":
            for i in range(5):
                rect_button(b, -0.21 + i * 0.065, h * 0.62, 0.05, 0.028, "btn_white" if i < 4 else "btn_yellow")
            rect_button(b, 0.15, h * 0.62, 0.07, 0.035, "btn_green")
            coin_entry(b, -0.17, h * 0.25)
            bill_acceptor(b, 0.15, h * 0.25)
        else:
            for i in range(5):
                rect_button(b, -0.2 + i * 0.075, h * 0.68, 0.058, 0.03, "btn_yellow")
            rect_button(b, -0.12, h * 0.28, 0.05, 0.028, "btn_white")
            rect_button(b, 0.12, h * 0.28, 0.08, 0.034, "btn_red")
            coin_entry(b, -0.2, h * 0.28)
            coin_entry(b, 0.21, h * 0.28)

    if kind == "classic":
        u0, u1, v0, v1 = c["window"]
        with b.surface(*ends("glass")) as h:
            hx0, hx1 = -w + u0 * 2 * w, -w + u1 * 2 * w
            hy0, hy1 = v0 * h, v1 * h
            parts.frame(b, (-w, 0), (w, h), (hx0, hy0), (hx1, hy1), "glass", art=True, texel=1.5)
            reels(b, hx0, hx1, hy0, hy1, c["reels"])
        handle(b, half, 0.03, 1.33)
    else:
        with b.surface(*ends("screen")) as h:
            sw, sh = 0.40, 0.30
            y0 = (h - sh) / 2 - 0.01
            parts.frame(b, (-w, 0), (w, h), (-sw / 2, y0), (sw / 2, y0 + sh), "bezel")
            parts.screen(b, -sw / 2, y0, sw / 2, y0 + sh, depth=0.025, bulge=0.004)
            if h - (y0 + sh) > 0.06:
                parts.slats(b, -0.12, y0 + sh + 0.015, 0.12, h - 0.015, 3, "metal_black")

    # topper box with its glass, and the service light
    tz0 = side[label.index("top")][1]
    if kind == "slant":
        ty0, ty1, th = side[label.index("screen")][0], max(ys), 0.18
    else:
        ty0, ty1, th = side[label.index(next(l for l in ("glass", "screen") if l in label))][0] - 0.012, max(ys) - 0.03, 0.2
    b.box((-half, ty0, tz0), (half, ty1, tz0 + th), "body", skip="DF", texels={"B": 0.5, "T": 0.6})
    with b.surface((ty0, tz0), (ty0, tz0 + th)) as h:
        b.quad((-half, 0, 0), (half, 0, 0), (half, h, 0), (-half, h, 0), "body", texel=0.5)
        b.quad((-half + 0.012, 0.012, 0.003), (half - 0.012, 0.012, 0.003), (half - 0.012, h - 0.012, 0.003), (-half + 0.012, h - 0.012, 0.003),
               "topper", art=True, texel=1.5)
        b.box((-half, h - 0.014, 0), (half, h, 0.01), "trim", skip="D", texel=0.5)
        b.box((-half, 0, 0), (half, 0.014, 0.01), "trim", skip="D", texel=0.5)
    top = tz0 + th
    candle(b, (ty0 + ty1) / 2, top)

    # back: an access panel with a lock and vents
    with b.surface(*ends("back")) as h:
        b.box((-w * 0.8, 0.08, 0), (w * 0.8, h - 0.08, 0.005), "body", skip="D", texel=0.5)
        parts.slats(b, -w * 0.6, h - 0.2, w * 0.6, h - 0.1, 4, "metal_black")
        with b.at(loc=(0, 0.2, 0.005)):
            b.lathe([(0.012, 0), (0.012, 0.004), (0, 0.004)], "chrome", 10)
    return top + 0.123
