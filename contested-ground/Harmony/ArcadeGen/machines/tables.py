"""Casino gaming tables: roulette, poker, blackjack and craps. Each is a felt top inside a wooden
chip track and a padded rail, with what the last game left on it: chip stacks, cards, dice.

The dealer works the +y side; players stand at -y, the side that faces whoever places the block."""
import math

from cgarcade.build import Builder

VIEWS = ((-30, 38), (150, 30))

CHIPS = ("chip_red", "chip_green", "chip_black", "chip_blue", "chip_white")


# ---- outlines (x, y) counter-clockwise seen from above ------------------------------------------
def stadium(hx, hy, n=12):
    """A rectangle with half-round ends along x: hx is the half length, hy the radius."""
    pts = []
    cx = hx - hy
    for i in range(n + 1):
        a = -math.pi / 2 + math.pi * i / n
        pts.append((cx + hy * math.cos(a), hy * math.sin(a)))
    for i in range(n + 1):
        a = math.pi / 2 + math.pi * i / n
        pts.append((-cx + hy * math.cos(a), hy * math.sin(a)))
    return pts


def rounded_rect(hx, hy, r, n=5):
    pts = []
    for cx, cy, a0 in ((hx - r, -hy + r, -90), (hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def grow(poly, d):
    """Move every edge of a counter-clockwise outline outward by d (mitred corners)."""
    n = len(poly)
    out = []
    for i in range(n):
        (x0, y0), (x1, y1), (x2, y2) = poly[i - 1], poly[i], poly[(i + 1) % n]
        e0 = (x1 - x0, y1 - y0)
        e1 = (x2 - x1, y2 - y1)
        l0 = math.hypot(*e0) or 1.0
        l1 = math.hypot(*e1) or 1.0
        n0 = (e0[1] / l0, -e0[0] / l0)
        n1 = (e1[1] / l1, -e1[0] / l1)
        mx, my = n0[0] + n1[0], n0[1] + n1[1]
        ml = math.hypot(mx, my) or 1.0
        mx, my = mx / ml, my / ml
        k = d / max(0.3, mx * n1[0] + my * n1[1])
        out.append((x1 + mx * k, y1 + my * k))
    return out


# ---- surfaces -------------------------------------------------------------------------------
def cap(b, poly, z, mat, up=True, art_box=None, texel=1.0):
    """A flat face over an outline. art_box (x0, y0, x1, y1) maps the art image over it."""
    pts = [(x, y, z) for x, y in poly]
    uv = None
    if art_box:
        x0, y0, x1, y1 = art_box
        uv = [((x - x0) / (x1 - x0), (y - y0) / (y1 - y0)) for x, y in poly]
    if not up:
        pts.reverse()
        if uv:
            uv.reverse()
    b.face(pts, mat, uv, texel=texel)


def ring(b, inner, outer, z_in, z_out, mat, texel=1.0, closed=True):
    """A band between two outlines with the same number of points, facing up."""
    n = len(inner)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        b.face([(*inner[i], z_in), (*outer[i], z_out), (*outer[j], z_out), (*inner[j], z_in)], mat, texel=texel)


def wall(b, poly, z0, z1, mat, inward=False, texel=1.0, closed=True):
    """Vertical faces along an outline, facing out (or in)."""
    n = len(poly)
    for i in range(n if closed else n - 1):
        j = (i + 1) % n
        (xa, ya), (xb, yb) = poly[i], poly[j]
        q = [(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)]
        if inward:
            q.reverse()
        b.face(q, mat, texel=texel)


def rail(b, poly, z, r, mat, closed=True):
    """The padded armrest: a fat round bar along the outline."""
    b.tube([(x, y, z) for x, y in poly], r, mat, segs=10, closed=closed, caps=not closed)


# ---- things on the felt ---------------------------------------------------------------------
def chips(b, x, y, z, n, mat, lean=0.0):
    """A stack of n chips."""
    with b.at(loc=(x, y, z), rot=(lean, 0, 0)):
        b.cyl(0.02, 0.0034 * n, mat, 14)


def loose_chip(b, x, y, z, mat, tilt=0.0, turn=0.0):
    with b.at(loc=(x, y, z), rot=(tilt, 0, turn)):
        b.cyl(0.02, 0.0034, mat, 12)


def card(b, x, y, z, turn, face=None):
    """A playing card lying flat. face: 0-7 picks a face from card_faces, None shows the back."""
    w, h = 0.032, 0.045
    with b.at(loc=(x, y, z), rot=(0, 0, turn)):
        if face is None:
            b.quad((-w, -h, 0), (w, -h, 0), (w, h, 0), (-w, h, 0), "card_back", art=True, texel=1.3)
        else:
            u0, v1 = (face % 4) / 4, 1 - (face // 4) / 2
            b.quad((-w, -h, 0), (w, -h, 0), (w, h, 0), (-w, h, 0), "card_face", art=(u0, v1 - 0.5, u0 + 0.25, v1), texel=1.3)


def chip_rack(b, x, y, z, cols=6, length=0.24, sunk=0.012):
    """The dealer's float: a tray of chips lying in rows."""
    w = cols * 0.042 + 0.02
    b.box((x - w / 2, y - length / 2, z - sunk), (x + w / 2, y + length / 2, z + 0.006), "black_plastic", skip="D", texels={"T": 0.6})
    for i in range(cols):
        cx = x - w / 2 + 0.03 + i * 0.042
        fill = length * (0.45 + 0.5 * ((i * 37) % 7) / 7)
        with b.at(loc=(cx, y - length / 2 + 0.01, z + 0.012), rot=(-90, 0, 0)):
            b.cyl(0.019, fill, CHIPS[i % len(CHIPS)], 12)


def materials(b, felt_image):
    b.material("felt", kind="felt", image=felt_image, fade=0.25, dust=0.35, grime=0.4)
    b.material("rail", kind="vinyl", color=(0.035, 0.022, 0.016), rough=0.45, under=(0.5, 0.4, 0.22))
    b.material("track", kind="wood", wood=((0.3, 0.15, 0.06), (0.14, 0.065, 0.025)), grain="x", rough=0.3, chips=0.3, under="board")
    b.material("apron", kind="laminate", color=(0.06, 0.035, 0.022))
    b.material("base", kind="paint_metal", color=(0.03, 0.03, 0.032), rust=0.5)
    b.material("chrome", kind="chrome")
    b.material("black_plastic", kind="plastic", color=(0.02, 0.02, 0.02), rough=0.4)
    b.material("card_back", kind="plexi", image="card_back.jpg", rough=0.45, scratch=0.3, dust=0.9, fade=0.4)
    b.material("card_face", kind="plexi", image="card_faces.png", rough=0.45, scratch=0.3, dust=0.9, fade=0.4)
    for name, col in (("chip_red", (0.5, 0.04, 0.035)), ("chip_green", (0.04, 0.3, 0.09)), ("chip_black", (0.025, 0.025, 0.028)),
                      ("chip_blue", (0.04, 0.1, 0.42)), ("chip_white", (0.7, 0.68, 0.62))):
        b.material(name, kind="plastic", color=col, rough=0.35, scratch=0.5)


def top(b, felt, z, track=0.075, rail_r=0.042, art_box=None, felt_mat="felt", rail_closed=True, apron_drop=0.1):
    """Felt, chip track, padded rail, apron and underside around a felt outline at height z.
    Returns the rail's outer outline."""
    xs = [p[0] for p in felt]
    ys = [p[1] for p in felt]
    cap(b, felt, z, felt_mat, art_box=art_box or (min(xs), min(ys), max(xs), max(ys)), texel=1.6)
    tr = grow(felt, track)
    ring(b, felt, tr, z, z + 0.012, "track", texel=0.9)
    if rail_closed:
        mid = grow(felt, track + rail_r * 0.85)
        rail(b, mid, z + 0.012 + rail_r * 0.6, rail_r, "rail")
        outer = grow(felt, track + rail_r * 1.8)
        # a flat ring under the rail closes the slit between the track and the rail
        ring(b, tr, outer, z + 0.012, z + 0.012, "apron", texel=0.3)
    else:
        outer = tr
    wall(b, outer, z - apron_drop, z + 0.012, "apron", texel=0.7)
    cap(b, outer, z - apron_drop, "apron", up=False, texel=0.3)
    return outer


def pedestal(b, x, y, z_top, hx=0.16, hy=0.12):
    """A boxed pedestal on a wide foot."""
    b.box((x - hx - 0.06, y - hy - 0.06, 0.0), (x + hx + 0.06, y + hy + 0.06, 0.05), "base", skip="D", texel=0.6)
    b.box((x - hx, y - hy, 0.05), (x + hx, y + hy, z_top), "base", skip="DT", texel=0.6)


# ---- the tables ----------------------------------------------------------------------------------
def poker():
    b = Builder("casinoTablePoker")
    b.block = dict(dim=(2, 1, 1), title="Poker Table", wear=1.15)
    materials(b, "felt_poker.jpg")
    z = 0.76
    felt = stadium(0.78, 0.315)
    top(b, felt, z)
    for x in (-0.45, 0.45):
        pedestal(b, x, 0, z - 0.1, hx=0.1, hy=0.1)
    # the dealer's tray sunk into the felt
    chip_rack(b, 0.0, 0.24, z, cols=7, length=0.08, sunk=0.01)
    zf = z + 0.0006
    # the board: five cards face up, and a pot
    for i, f in enumerate((0, 1, 2, 3, 6)):
        card(b, -0.16 + i * 0.075, 0.03, zf + 0.0002 * i, 0, f)
    for k, (dx, dy, n, m) in enumerate(((-0.02, -0.08, 6, "chip_red"), (0.03, -0.075, 9, "chip_black"), (0.0, -0.035, 4, "chip_green"),
                                         (0.06, -0.11, 3, "chip_blue"))):
        chips(b, dx, dy, zf, n, m)
    loose_chip(b, -0.07, -0.12, zf, "chip_red", tilt=0, turn=0)
    loose_chip(b, 0.1, -0.05, zf, "chip_white")
    # what the players left at their seats
    seats = ((-0.6, -0.12, 30), (-0.3, -0.2, 10), (0.05, -0.22, -5), (0.35, -0.19, -12), (0.62, -0.1, -30), (-0.62, 0.12, 150), (0.6, 0.13, 200))
    for i, (sx, sy, turn) in enumerate(seats):
        if i % 3 != 2:
            card(b, sx, sy, zf + 0.0004, turn + 8, None)
            card(b, sx + 0.025, sy + 0.01, zf + 0.0008, turn - 6, None)
        chips(b, sx - 0.06 * math.copysign(1, sx), sy + 0.06 * (-1 if sy < 0 else 1) * -1, zf, 3 + (i * 5) % 9, CHIPS[i % 5])
        if i % 2 == 0:
            chips(b, sx - 0.1 * math.copysign(1, sx), sy + 0.02, zf, 2 + (i * 3) % 6, CHIPS[(i + 2) % 5])
    b.collider((-0.95, -0.47, 0.0), (0.95, 0.47, z + 0.07))
    return b


def blackjack():
    b = Builder("casinoTableBlackjack")
    b.block = dict(dim=(2, 1, 1), title="Blackjack Table", wear=1.2)
    materials(b, "felt_blackjack.jpg")
    b.material("shoe", kind="plastic", color=(0.35, 0.05, 0.05), rough=0.15, scratch=0.8)
    z = 0.76
    yb = 0.30
    n = 22
    # the players' arc, counter-clockwise: left end of the dealer edge, round the front, right end
    arc = [(-0.82 * math.cos(math.pi * i / n), yb - 0.62 * math.sin(math.pi * i / n)) for i in range(n + 1)]
    cap(b, arc, z, "felt", art_box=(-0.82, yb - 0.62, 0.82, yb), texel=1.6)
    track = grow_open(arc, 0.07)
    ring(b, arc, track, z, z + 0.012, "track", texel=0.9, closed=False)
    rail(b, grow_open(arc, 0.105), z + 0.037, 0.042, "rail", closed=False)
    outer = grow_open(arc, 0.15)
    ring(b, track, outer, z + 0.012, z + 0.012, "apron", texel=0.3, closed=False)
    wall(b, outer, z - 0.1, z + 0.012, "apron", texel=0.7, closed=False)
    cap(b, outer, z - 0.1, "apron", up=False, texel=0.3)
    # the dealer's edge: a raised wooden lip the length of the table
    lip_y1 = yb + 0.06
    b.box((-0.97, yb, z - 0.1), (0.97, lip_y1, z + 0.02), "track", texels={"T": 0.7, "D": 0.3})
    for x in (-0.5, 0.5):
        pedestal(b, x, 0.05, z - 0.1, hx=0.1, hy=0.1)
    zf = z + 0.0006
    chip_rack(b, 0.0, 0.215, z, cols=8, length=0.1, sunk=0.01)
    # card shoe on the dealer's left, discard holder on the right
    with b.at(loc=(0.5, 0.2, zf)):
        b.extrude([(-0.08, 0.0), (0.08, 0.0), (0.08, 0.1), (0.02, 0.1), (-0.08, 0.035)], -0.06, 0.06, "shoe", texel=0.9)
        b.box((-0.055, -0.083, 0.03), (0.055, -0.081, 0.04), "card_back", texel=0.5)
    with b.at(loc=(-0.5, 0.2, zf)):
        b.box((-0.05, -0.065, 0), (0.05, 0.065, 0.06), "shoe", skip="D", texel=0.8)
    # a hand dealt and abandoned
    card(b, -0.03, 0.06, zf, 2, 1)
    card(b, 0.03, 0.065, zf + 0.0003, -4, None)
    spots = 7
    for i in range(spots):
        t = math.pi * (i + 0.5) / spots
        sx, sy = 0.62 * math.cos(-t) * 0.95, yb - 0.5 * math.sin(t)
        turn = math.degrees(-t) + 90
        if i in (1, 3, 4, 6):
            card(b, sx - 0.02, sy + 0.05, zf, turn + 5, (2 * i) % 8)
            card(b, sx + 0.015, sy + 0.06, zf + 0.0004, turn - 8, (2 * i + 3) % 8)
        if i != 5:
            chips(b, sx, sy - 0.005, zf, 2 + (i * 4) % 7, CHIPS[i % 5])
    b.collider((-0.97, -0.49, 0.0), (0.97, lip_y1, z + 0.08))
    return b


def grow_open(poly, d):
    """Offset an open polyline to its right-hand side: outward for a counter-clockwise arc."""
    n = len(poly)
    out = []
    for i in range(n):
        a = poly[max(0, i - 1)]
        c = poly[min(n - 1, i + 1)]
        tx, ty = c[0] - a[0], c[1] - a[1]
        tl = math.hypot(tx, ty) or 1.0
        nx, ny = ty / tl, -tx / tl
        out.append((poly[i][0] + nx * d, poly[i][1] + ny * d))
    return out


def roulette():
    b = Builder("casinoTableRoulette")
    b.block = dict(dim=(2, 1, 1), title="Roulette Table", wear=1.1)
    materials(b, "roulette_layout.png")
    b.material("bowl", kind="wood", wood=((0.28, 0.13, 0.05), (0.12, 0.05, 0.02)), grain="z", rough=0.25, chips=0.3, under="board")
    b.material("wheel", kind="print", image="roulette_wheel.png", under=None, rough=0.25, peel=0.0, chips=0.0, fade=0.3, dust=0.8)
    b.material("ball", kind="plastic", color=(0.8, 0.8, 0.76), rough=0.15)
    z = 0.76
    felt = rounded_rect(0.85, 0.33, 0.06)
    top(b, felt, z, art_box=(-0.29, -0.33, 0.85, 0.33))
    for x in (-0.5, 0.45):
        pedestal(b, x, 0, z - 0.1, hx=0.11, hy=0.11)
    # the wheel head at the left end, in a wooden bowl
    wx = -0.575
    with b.at(loc=(wx, 0.0, z)):
        R = 0.27
        b.lathe([(R, 0.0), (R, 0.1), (R - 0.025, 0.11), (R - 0.04, 0.1), (R - 0.075, 0.072), (0.2, 0.065)], "bowl", segs=40, hard=30)
        n = 40
        pts = [(0.2 * math.cos(2 * math.pi * i / n), 0.2 * math.sin(2 * math.pi * i / n), 0.064) for i in range(n)]
        b.face(pts, "wheel", [(0.5 + p[0] / 0.4, 0.5 + p[1] / 0.4) for p in pts], texel=2.0)
        # turret: a cone and a spindle with four arms
        with b.at(loc=(0, 0, 0.064)):
            b.lathe([(0.06, 0), (0.035, 0.025), (0.012, 0.03), (0.008, 0.075), (0.016, 0.085), (0, 0.095)], "chrome", segs=16)
            for k in range(4):
                with b.at(loc=(0, 0, 0.06), rot=(0, 0, 45 + 90 * k)):
                    b.tube([(0.0, 0, 0), (0.05, 0, 0.004), (0.07, 0, -0.006)], 0.0045, "chrome", 6)
                    with b.at(loc=(0.075, 0, -0.01)):
                        b.sphere(0.008, "chrome", 8, 6)
        # the ball, sitting in a pocket
        with b.at(loc=(0.145 * math.cos(1.1), 0.145 * math.sin(1.1), 0.073)):
            b.sphere(0.0095, "ball", 10, 6)
    zf = z + 0.0006
    chip_rack(b, -0.18, 0.25, z, cols=5, length=0.08, sunk=0.01)
    # bets nobody collected
    lay = (-0.29, -0.33, 0.85, 0.33)

    def at_layout(u, v):
        return lay[0] + (lay[2] - lay[0]) * u, lay[1] + (lay[3] - lay[1]) * v

    for k, (u, v, n, m) in enumerate(((0.24, 0.78, 3, "chip_red"), (0.47, 0.5, 5, "chip_blue"), (0.62, 0.22, 2, "chip_green"),
                                      (0.36, 0.17, 4, "chip_black"), (0.8, 0.62, 2, "chip_white"), (0.55, 0.07, 6, "chip_red"))):
        x, y = at_layout(u, v)
        chips(b, x, y, zf, n, m)
    b.collider((-0.95, -0.44, 0.0), (0.95, 0.44, z + 0.12))
    return b


def craps():
    b = Builder("casinoTableCraps")
    b.block = dict(dim=(3, 1, 1), title="Craps Table", wear=1.2)
    materials(b, "felt_craps.jpg")
    b.material("bumper", kind="rubber", color=(0.06, 0.05, 0.045), rough=0.7)
    b.material("dice", kind="plastic", color=(0.62, 0.04, 0.05), rough=0.12)
    b.material("pip", kind="plastic", color=(0.85, 0.84, 0.8), rough=0.3, dust=0.3)
    b.material("stick", kind="wood", wood=((0.55, 0.42, 0.25), (0.4, 0.28, 0.14)), grain="x", rough=0.4)
    zb, zt = 0.70, 0.92  # the felt bed and the top of the walls
    outer = rounded_rect(1.42, 0.47, 0.22)
    inner = rounded_rect(1.30, 0.345, 0.14)
    # outer wall and base
    zu = zb - 0.12  # underside of the tub, which stands on three pedestals
    wall(b, outer, zu, zt, "apron", texel=0.6)
    cap(b, outer, zu, "apron", up=False, texel=0.3)
    for x in (-0.95, 0.0, 0.95):
        pedestal(b, x, 0.0, zu, hx=0.12, hy=0.16)
    rail(b, grow(outer, -0.04), zt + 0.02, 0.045, "rail")
    # the flat top inside the rail, the chip groove, then the inside walls: rubber bumpers at the ends
    groove = grow(inner, 0.025)
    ring(b, groove, grow(outer, -0.075), zt + 0.005, zt + 0.005, "track", texel=0.8)
    ring(b, inner, groove, zt - 0.01, zt - 0.01, "black_plastic", texel=0.5)
    wall(b, groove, zt - 0.01, zt + 0.005, "track", inward=True, texel=0.4)
    n = len(inner)
    for i in range(n):
        j = (i + 1) % n
        (xa, ya), (xbb, ybb) = inner[i], inner[j]
        mat = "bumper" if min(abs(xa), abs(xbb)) > 1.05 else "apron"
        b.face([(xbb, ybb, zb), (xa, ya, zb), (xa, ya, zt - 0.01), (xbb, ybb, zt - 0.01)], mat, texel=0.8)
    cap(b, inner, zb, "felt", art_box=(-1.30, -0.345, 1.30, 0.345), texel=1.7)
    zf = zb + 0.0006
    # two dice at rest, the stick, the bank and a few bets
    for k, (dx, dy, turn) in enumerate(((0.62, -0.05, 20), (0.7, 0.02, -35))):
        with b.at(loc=(dx, dy, zf), rot=(0, 0, turn)):
            s = 0.0095
            b.rbox((-s, -s, 0), (s, s, 2 * s), 0.002, "dice", segs=1)
            for px, py in ((-0.5, -0.5), (0.5, 0.5), (0, 0), (-0.5, 0.5), (0.5, -0.5))[: 3 + k * 2]:
                b.box((px * s - 0.0016, py * s - 0.0016, 2 * s), (px * s + 0.0016, py * s + 0.0016, 2 * s + 0.0004), "pip", skip="D")
    with b.at(loc=(-0.2, -0.12, zf + 0.006), rot=(0, 90, 12)):
        b.cyl(0.006, 0.95, "stick", 8)
    chip_rack(b, 0.0, 0.28, zb + 0.012, cols=10, length=0.07, sunk=0.0)
    for k, (x, y, n, m) in enumerate(((-1.05, -0.28, 3, "chip_red"), (-0.6, -0.31, 5, "chip_green"), (0.6, -0.3, 2, "chip_black"),
                                      (1.0, -0.27, 4, "chip_blue"), (-0.82, 0.02, 3, "chip_red"), (0.85, 0.1, 2, "chip_white"))):
        chips(b, x, y, zf, n, m)
    # players' chips in the rail groove
    for k, x in enumerate((-1.1, -0.7, -0.3, 0.45, 0.95)):
        with b.at(loc=(x, -0.357, zt - 0.01), rot=(0, 90, 0)):
            b.cyl(0.019, 0.03 + 0.02 * (k % 3), CHIPS[k % 5], 12)
    b.collider((-1.45, -0.49, 0.0), (1.45, 0.49, zt + 0.07))
    return b


TABLES = {"poker": poker, "blackjack": blackjack, "roulette": roulette, "craps": craps}


def build(variant="poker"):
    return TABLES[variant]()
