"""Upright video cabinets. One builder, four cabinets that differ in outline, width, finish,
controls and artwork."""
from cgarcade.build import Builder

from . import parts

T = 0.019  # side panel thickness


def inset(poly, d, keep_bottom=True):
    """Shrink a counter-clockwise (y, z) outline by d. The floor edge stays on the floor."""
    n = len(poly)
    lines = []
    for i in range(n):
        (y0, z0), (y1, z1) = poly[i], poly[(i + 1) % n]
        dy, dz = y1 - y0, z1 - z0
        ln = (dy * dy + dz * dz) ** 0.5
        ny, nz = -dz / ln, dy / ln
        k = 0.0 if keep_bottom and abs(z0) < 1e-6 and abs(z1) < 1e-6 else d
        lines.append(((y0 + ny * k, z0 + nz * k), (dy, dz)))
    out = []
    for i in range(n):
        (p, r), (q, s) = lines[i - 1], lines[i]
        cross = r[0] * s[1] - r[1] * s[0]
        t = ((q[0] - p[0]) * s[1] - (q[1] - p[1]) * s[0]) / cross
        out.append((p[0] + r[0] * t, p[1] + r[1] * t))
    return out


CABINETS = {
    # classic early-80s shape, black with full side art
    "space": dict(
        name="arcadeUprightSpace", title="Arcade Cabinet (Void Lancer)", art="voidlancer", half=0.32,
        side=[(-0.30, 0.0, "bottom"), (0.40, 0.0, "back"), (0.40, 1.58, "body"), (0.20, 1.78, "top"), (-0.36, 1.78, "marquee"),
              (-0.36, 1.54, "speaker"), (-0.10, 1.45, "screen"), (-0.20, 0.99, "cp"), (-0.44, 0.93, "lip"), (-0.44, 0.85, "body"),
              (-0.30, 0.72, "front")],
        body=(0.028, 0.028, 0.03), tmold=(0.78, 0.6, 0.04), controls="single", screen=(0.40, 0.30), wear=1.0),
    # brighter, later cabinet: leaning marquee hood, slanted kick panel
    "gator": dict(
        name="arcadeUprightGator", title="Arcade Cabinet (Gator Gulch)", art="gator", half=0.31,
        side=[(-0.26, 0.0, "bottom"), (0.36, 0.0, "back"), (0.36, 1.42, "body"), (0.20, 1.72, "top"), (-0.40, 1.72, "marquee"),
              (-0.43, 1.49, "speaker"), (-0.13, 1.40, "screen"), (-0.22, 0.96, "cp"), (-0.46, 0.90, "lip"), (-0.46, 0.81, "body"),
              (-0.35, 0.69, "front"), (-0.26, 0.24, "body")],
        body=(0.62, 0.47, 0.03), tmold=(0.08, 0.3, 0.07), controls="jump", screen=(0.39, 0.29), wear=1.15),
    # late-70s cabinet: woodgrain sides, upright monitor, small marquee, no side art
    "lunar": dict(
        name="arcadeUprightLunar", title="Arcade Cabinet (Lunar Freight)", art="lunar", half=0.33,
        side=[(-0.30, 0.0, "bottom"), (0.34, 0.0, "back"), (0.34, 1.50, "body"), (0.24, 1.66, "top"), (-0.30, 1.66, "marquee"),
              (-0.34, 1.50, "speaker"), (-0.15, 1.44, "screen"), (-0.21, 1.00, "cp"), (-0.42, 0.95, "lip"), (-0.42, 0.87, "body"),
              (-0.30, 0.78, "front")],
        body=(0.03, 0.03, 0.03), tmold=(0.03, 0.03, 0.03), controls="lander", screen=(0.42, 0.31), wood_sides=True,
        stripe=(0.75, 0.3, 0.03), wear=1.3),
    # big 90s two-player showcase cabinet
    "knuckle": dict(
        name="arcadeFighter", title="Arcade Cabinet (Knuckle Kings)", art="knuckle", half=0.40,
        side=[(-0.30, 0.0, "bottom"), (0.44, 0.0, "back"), (0.44, 1.62, "body"), (0.28, 1.88, "top"), (-0.37, 1.88, "marquee"),
              (-0.41, 1.63, "speaker"), (-0.11, 1.55, "screen"), (-0.19, 1.02, "cp"), (-0.47, 0.96, "lip"), (-0.47, 0.86, "body"),
              (-0.30, 0.73, "front")],
        body=(0.03, 0.028, 0.028), tmold=(0.55, 0.04, 0.03), controls="dual", screen=(0.52, 0.39), wear=0.9),
    # big late-90s light-gun cabinet
    "graveyard": dict(
        name="arcadeGunShooter", title="Light Gun Cabinet (Graveyard Shift)", art="graveyard", half=0.44,
        side=[(-0.30, 0.0, "bottom"), (0.42, 0.0, "back"), (0.42, 1.70, "body"), (0.26, 1.98, "top"), (-0.38, 1.98, "marquee"),
              (-0.42, 1.72, "speaker"), (-0.14, 1.64, "screen"), (-0.20, 1.02, "cp"), (-0.46, 0.97, "lip"), (-0.46, 0.87, "body"),
              (-0.30, 0.76, "front")],
        body=(0.025, 0.028, 0.025), tmold=(0.12, 0.42, 0.05), controls="guns", screen=(0.64, 0.48), front_art=True, wear=1.25),
    # the screen end of the sit-down racer (machines/racer.py adds the seat)
    "dustdevil": dict(
        name="arcadeRacer", title="Racing Cabinet (Dust Devil Rally)", art="dustdevil", half=0.42,
        side=[(-0.30, 0.0, "bottom"), (0.42, 0.0, "back"), (0.42, 1.50, "body"), (0.30, 1.86, "top"), (-0.28, 1.86, "marquee"),
              (-0.32, 1.60, "speaker"), (-0.12, 1.54, "screen"), (-0.18, 1.02, "cp"), (-0.42, 0.95, "lip"), (-0.42, 0.83, "body"),
              (-0.30, 0.72, "front")],
        body=(0.03, 0.028, 0.028), tmold=(0.75, 0.42, 0.03), controls="wheel", screen=(0.60, 0.45),
        side_plain=(0.36, 0.035, 0.028), cp_plain=(0.035, 0.035, 0.038), wear=1.0),
}


def gun(b, x, y, mat, turn):
    """A plastic pistol in its holster on the shelf, with its cable."""
    with b.at(loc=(x, y, 0)):
        b.rbox((-0.05, -0.05, 0), (0.05, 0.05, 0.05), 0.012, "black_plastic", segs=1, skip_bottom=True)
        with b.at(loc=(0, -0.01, 0.035), rot=(-74, 0, turn)):
            b.rbox((-0.019, -0.03, 0.0), (0.019, 0.03, 0.2), 0.008, mat, segs=1)
            b.box((-0.016, 0.03, 0.01), (0.016, 0.13, 0.055), mat, skip="F")
            b.box((-0.011, -0.022, 0.2), (0.011, 0.022, 0.215), "black_plastic", skip="D")
        b.tube([(0.03, 0.09, 0.07), (0.06, 0.13, 0.03), (0.09, 0.1, 0.004), (0.13, 0.12, 0.004)], 0.005, "black_plastic", 5)


def controls(b, kind, h):
    if kind == "single":
        parts.joystick(b, -0.115, h * 0.45)
        for i, x in enumerate((0.05, 0.105, 0.16)):
            parts.button(b, x, h * 0.42 + i * 0.012, "btn_red" if i == 0 else "btn_yellow")
        parts.button(b, -0.03, h * 0.8, "btn_white", r=0.013)
        parts.button(b, 0.03, h * 0.8, "btn_white", r=0.013)
    elif kind == "jump":
        parts.joystick(b, -0.12, h * 0.48, ball="btn_red", ball_r=0.02)
        parts.button(b, 0.11, h * 0.45, "btn_green", r=0.02)
        parts.button(b, -0.025, h * 0.82, "btn_white", r=0.013)
        parts.button(b, 0.025, h * 0.82, "btn_white", r=0.013)
    elif kind == "lander":
        # two rotate buttons, a big thrust lever slot stand-in and abort
        parts.button(b, -0.2, h * 0.5, "btn_white", r=0.018)
        parts.button(b, -0.135, h * 0.5, "btn_white", r=0.018)
        parts.button(b, 0.19, h * 0.5, "btn_red", r=0.018)
        b.box((0.03, h * 0.22, 0), (0.09, h * 0.8, 0.004), "chrome", skip="D")
        b.box((0.054, h * 0.28, 0.004), (0.066, h * 0.74, 0.0045), "black_plastic", skip="D")
        with b.at(loc=(0.06, h * 0.42, 0.004), rot=(-18, 0, 0)):
            b.cyl(0.006, 0.07, "chrome", 8, caps="")
            with b.at(loc=(0, 0, 0.07)):
                b.rbox((-0.03, -0.012, 0), (0.03, 0.012, 0.03), 0.008, "btn_red")
    elif kind == "guns":
        gun(b, -0.2, h * 0.5, "btn_red", 12)
        gun(b, 0.16, h * 0.5, "btn_blue", -10)
        parts.button(b, -0.03, h * 0.78, "btn_white", r=0.013)
        parts.button(b, 0.03, h * 0.78, "btn_white", r=0.013)
    elif kind == "wheel":
        with b.at(loc=(0, h * 0.4, 0), rot=(62, 0, 0)):
            b.cyl(0.03, 0.15, "black_plastic", 10, caps="")
            with b.at(loc=(0, 0, 0.15)):
                b.cyl(0.05, 0.03, "black_plastic", 12)
                b.tube(parts.ring_pts(0.15, 18, 0.02), 0.016, "black_plastic", 6, closed=True)
                for k in range(3):
                    with b.at(rot=(0, 0, 90 + k * 120)):
                        b.box((0.03, -0.014, 0.012), (0.14, 0.014, 0.026), "chrome")
        parts.button(b, 0.27, h * 0.55, "btn_yellow", r=0.016)
        parts.button(b, 0.33, h * 0.55, "btn_white", r=0.013)
        # gear shifter
        b.box((-0.36, h * 0.25, 0), (-0.26, h * 0.9, 0.006), "chrome", skip="D")
        with b.at(loc=(-0.31, h * 0.5, 0.006), rot=(-14, 6, 0)):
            b.cyl(0.006, 0.075, "chrome", 6, caps="")
            with b.at(loc=(0, 0, 0.085)):
                b.sphere(0.018, "black_plastic", 10, 6)
    elif kind == "dual":
        for side in (-1, 1):
            cx = side * 0.2
            parts.joystick(b, cx - 0.085, h * 0.5, ball="btn_red" if side < 0 else "btn_blue", ball_r=0.019)
            for row in range(2):
                for col in range(3):
                    parts.button(b, cx - 0.01 + col * 0.045, h * 0.34 + row * 0.2 * h + col * 0.008,
                                 "btn_red" if side < 0 else "btn_blue", r=0.0145)
        parts.button(b, -0.03, h * 0.86, "btn_white", r=0.012)
        parts.button(b, 0.03, h * 0.86, "btn_white", r=0.012)


def build(variant="space"):
    c = CABINETS[variant]
    b = Builder(c["name"])
    b.block = dict(dim=(1, 2, 1), title=c["title"], wear=c["wear"])
    cabinet(b, c)
    side = c["side"]
    b.collider((-c["half"], min(p[0] for p in side), 0.0), (c["half"], max(p[0] for p in side), max(p[1] for p in side)))
    return b


def cabinet(b, c):
    """Add one cabinet to the builder, standing at the current local origin."""
    art, half = c["art"], c["half"]
    b.material("body", kind="laminate", color=c["body"])
    b.material("inside", kind="laminate", color=(0.02, 0.02, 0.02), chips=0.2)
    if c.get("wood_sides"):
        b.material("side_art", kind="wood", wood=((0.24, 0.13, 0.055), (0.11, 0.055, 0.025)), grain="z", rough=0.45, chips=0.5, scratch=0.4,
                   under="board")
        b.material("stripe", kind="laminate", color=c["stripe"], chips=0.7, scratch=0.8)
    elif c.get("side_plain"):
        b.material("side_art", kind="laminate", color=c["side_plain"])
    else:
        b.material("side_art", kind="print", image=f"{art}_side.png")
    if c.get("front_art"):
        b.material("front_art", kind="print", image=f"{art}_front.png")
    b.material("tmold", kind="plastic", color=c["tmold"], scratch=0.9)
    b.material("marquee", kind="plexi", image=f"{art}_marquee.png")
    if c.get("cp_plain") or c.get("front_art"):
        b.material("cpo", kind="paint_metal", color=c.get("cp_plain", (0.03, 0.03, 0.032)), scratch=0.9)
    else:
        b.material("cpo", kind="print", image=f"{art}_cpo.png", under="steel", rough=0.35, scratch=0.9, chips=0.6, peel=0.25)
    b.material("bezel", kind="plastic", color=(0.012, 0.012, 0.013), rough=0.16, dust=0.9)
    b.material("screen", kind="screen")
    b.material("metal_black", kind="paint_metal", color=(0.022, 0.022, 0.024))
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("btn_red", kind="plastic", color=(0.62, 0.03, 0.03))
    b.material("btn_blue", kind="plastic", color=(0.04, 0.12, 0.6))
    b.material("btn_green", kind="plastic", color=(0.05, 0.45, 0.08))
    b.material("btn_white", kind="plastic", color=(0.75, 0.74, 0.7))
    b.material("btn_yellow", kind="plastic", color=(0.8, 0.6, 0.04))
    b.material("coin_red", kind="plastic", color=(0.5, 0.04, 0.03), rough=0.2)

    side = [(y, z) for y, z, _ in c["side"]]
    label = [l for _, _, l in c["side"]]
    n = len(side)
    for sx in (1, -1):
        x0, x1 = (half - T, half) if sx > 0 else (-half, -half + T)
        outer, inner = ("R", "L") if sx > 0 else ("L", "R")
        b.extrude(side, x0, x1, "tmold", cap_mat="side_art", cap_art=not (c.get("wood_sides") or c.get("side_plain")), caps=outer,
                  skip_edges={label.index("bottom")}, edge_mats={label.index("back"): "body"}, cap_texel=1.25, texel=0.9)
        b.extrude(side, x0, x1, "inside", caps=inner, skip_edges=set(range(n)), cap_texel=0.45)
        if c.get("wood_sides"):
            # a painted racing stripe across the woodgrain, the only decoration these had
            xs = half + 0.0006 if sx > 0 else -half - 0.0006
            y0, y1 = (-0.1, 0.32) if sx > 0 else (0.32, -0.1)
            rise = 0.14 if sx > 0 else -0.14
            for z0, z1 in ((1.06, 1.13), (1.15, 1.17)):
                lo, hi = (z0, z1) if sx > 0 else (z0 + 0.14, z1 + 0.14)
                b.quad((xs, y0, lo), (xs, y1, lo + rise), (xs, y1, hi + rise), (xs, y0, hi), "stripe")

    w = half - T
    B = inset(side, 0.012)
    edge = {l: i for i, l in enumerate(label)}

    def ends(lbl):
        i = edge[lbl]
        return B[(i + 1) % n], B[i]

    for i, l in enumerate(label):
        if l in ("body", "top", "back", "lip", "front", "speaker"):
            a, d = B[(i + 1) % n], B[i]
            b.quad((-w, *a), (w, *a), (w, *d), (-w, *d), "body", texel=0.6 if l in ("back", "top") else 0.9)

    with b.surface(*ends("marquee")) as h:
        b.quad((-w, 0.014, 0.0), (w, 0.014, 0.0), (w, h - 0.014, 0.0), (-w, h - 0.014, 0.0), "marquee", art=True, texel=1.5)
        b.box((-w, 0, 0), (w, 0.016, 0.008), "metal_black", skip="DLR")
        b.box((-w, h - 0.016, 0), (w, h, 0.008), "metal_black", skip="DLR")

    with b.surface(*ends("speaker")) as h:
        parts.slats(b, -w * 0.55, h * 0.25, w * 0.55, h * 0.8, 6, "metal_black")

    with b.surface(*ends("screen")) as h:
        sw, sh = c["screen"]
        y0 = (h - sh) / 2 + 0.01
        parts.frame(b, (-w, 0), (w, h), (-sw / 2, y0), (sw / 2, y0 + sh), "bezel")
        parts.screen(b, -sw / 2, y0, sw / 2, y0 + sh)

    with b.surface(*ends("cp")) as h:
        b.quad((-w, 0, 0), (w, 0, 0), (w, h, 0), (-w, h, 0), "cpo", art=True, texel=1.4)
        controls(b, c["controls"], h)

    with b.surface(*ends("front")) as h:
        if c.get("front_art"):
            s = min(2 * w - 0.04, h - 0.05)
            b.quad((-s / 2, h - s - 0.02, 0.0008), (s / 2, h - s - 0.02, 0.0008), (s / 2, h - 0.02, 0.0008), (-s / 2, h - 0.02, 0.0008),
                   "front_art", art=True, texel=1.3)
            parts.coin_door(b, -0.11, 0.04, w=0.22, h=0.22, slots=2)
        else:
            dw = 0.30 if half < 0.38 else 0.44
            parts.coin_door(b, -dw / 2, max(0.1, h * 0.22), w=dw, h=min(0.40, h * 0.6), slots=2)

    with b.surface(*ends("back")) as h:
        b.box((-w * 0.8, 0.25, 0), (w * 0.8, min(1.15, h - 0.3), 0.006), "body", skip="D", texel=0.6)
        parts.slats(b, -w * 0.6, 0.08, w * 0.6, 0.17, 4, "metal_black")
        with b.at(loc=(0, 0.33, 0.006)):
            b.lathe([(0.012, 0), (0.012, 0.004), (0, 0.004)], "chrome", 10)

