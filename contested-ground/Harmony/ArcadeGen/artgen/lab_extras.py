"""The lab props' label sheet (art/lab_labels.png): freezer heads and door labels, the autoclave's
panel and vessel plate, the biosafety cabinet's strip, the HEPA plate and bank 3's tag, the decon
shower sign, Chamber B's stencil, a gauge face and a filter face. Text has to be exact, so it is
drawn here, not generated. The layout is machines/lab_art.py.

    uv run --with pillow python -I lab_extras.py [art_dir]
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "machines"))
from lab_art import RECTS, SHEET  # noqa: E402

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "art")
SANS = "/usr/share/fonts/noto/NotoSans-Bold.ttf"
PLAIN = "/usr/share/fonts/noto/NotoSans-Regular.ttf"
COND = "/usr/share/fonts/noto/NotoSans-Bold.ttf"
MONO = "/usr/share/fonts/noto/NotoSansMono-Bold.ttf"

WHITE = (232, 232, 226)
BLACK = (22, 22, 24)
GREY = (70, 72, 76)
DARK = (36, 38, 42)
RED = (178, 28, 30)
YELLOW = (236, 186, 30)
ORANGE = (226, 112, 26)
GREEN = (24, 128, 62)
LCD = (128, 140, 112)

im = Image.new("RGB", SHEET, (128, 128, 128))
d = ImageDraw.Draw(im)


def font(path, size):
    return ImageFont.truetype(path, size)


def box(name, pad=0):
    x0, y0, x1, y1 = RECTS[name]
    return x0 + pad, y0 + pad, x1 - pad, y1 - pad


def text(xy, s, f, fill, anchor="mm"):
    d.text(xy, s, font=f, fill=fill, anchor=anchor)


def biohazard(cx, cy, r, ink, bg):
    """The biohazard trefoil, drawn at 4x and scaled down: three rings cut by three smaller circles,
    a ring through them and a hole in the middle."""
    s = 4
    size = int(r * 2 * s) + 8
    layer = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    g = ImageDraw.Draw(layer)
    c = size / 2
    R = r * s

    def circle(x, y, rad, fill):
        g.ellipse((x - rad, y - rad, x + rad, y + rad), fill=fill)

    dirs = [(math.cos(math.radians(a)), -math.sin(math.radians(a))) for a in (90, 210, 330)]
    for dx, dy in dirs:
        circle(c + dx * 0.4 * R, c + dy * 0.4 * R, 0.5 * R, ink)
    g.ellipse((c - 0.62 * R, c - 0.62 * R, c + 0.62 * R, c + 0.62 * R), outline=ink, width=int(0.1 * R))
    for dx, dy in dirs:
        circle(c + dx * 0.63 * R, c + dy * 0.63 * R, 0.36 * R, bg)
    circle(c, c, 0.13 * R, bg)
    for dx, dy in dirs:
        g.line((c, c, c + dx * 0.3 * R, c + dy * 0.3 * R), fill=bg, width=int(0.06 * R))
    layer = layer.resize((size // s, size // s), Image.LANCZOS)
    im.paste(layer, (int(cx - layer.width / 2), int(cy - layer.height / 2)), layer)


def warning_triangle(cx, cy, side):
    """A yellow warning triangle with the trefoil in it."""
    h = side * math.sqrt(3) / 2
    pts = [(cx, cy - h * 0.62), (cx - side / 2, cy + h * 0.38), (cx + side / 2, cy + h * 0.38)]
    d.polygon(pts, fill=BLACK)
    inset = side * 0.09
    s2 = side - inset * 2 * math.sqrt(3)
    h2 = s2 * math.sqrt(3) / 2
    d.polygon([(cx, cy - h2 * 0.62), (cx - s2 / 2, cy + h2 * 0.38), (cx + s2 / 2, cy + h2 * 0.38)], fill=YELLOW)
    biohazard(cx, cy + h * 0.05, side * 0.2, BLACK, YELLOW)


def seven_seg(x, y, w, h, s, ink, off):
    """A row of seven-segment digits (and '-'), left to right from (x, y). off: the unlit segments."""
    segs = {"0": "abcdef", "1": "bc", "2": "abged", "3": "abgcd", "4": "fgbc", "5": "afgcd", "6": "afgedc",
            "7": "abc", "8": "abcdefg", "9": "abcdfg", "-": "g", " ": ""}
    t = max(6, int(w * 0.2))
    for i, ch in enumerate(s):
        ox = x + i * (w * 1.6)
        lines = {"a": ((ox + t, y), (ox + w - t, y)), "b": ((ox + w, y + t), (ox + w, y + h / 2 - t)),
                 "c": ((ox + w, y + h / 2 + t), (ox + w, y + h - t)), "d": ((ox + t, y + h), (ox + w - t, y + h)),
                 "e": ((ox, y + h / 2 + t), (ox, y + h - t)), "f": ((ox, y + t), (ox, y + h / 2 - t)),
                 "g": ((ox + t, y + h / 2), (ox + w - t, y + h / 2))}
        for k, (p, q) in lines.items():
            d.line((p, q), fill=ink if k in segs[ch] else off, width=t)


# ---- ultra-low freezer: the control head ----------------------------------------------------------
for name, on in (("ult_head_on", True), ("ult_head_off", False)):
    x0, y0, x1, y1 = box(name)
    d.rectangle((x0, y0, x1, y1), fill=DARK)
    d.rectangle((x0 + 10, y0 + 10, x1 - 10, y1 - 10), outline=GREY, width=3)
    text((x0 + 40, y0 + 50), "NORDVALE", font(SANS, 44), WHITE, "lm")
    text((x0 + 40, y0 + 96), "ULT-780  -86°C UPRIGHT FREEZER", font(PLAIN, 26), (180, 182, 186), "lm")
    # the display window
    lx0, ly0, lx1, ly1 = x0 + 470, y0 + 36, x0 + 760, y0 + 200
    d.rectangle((lx0 - 8, ly0 - 8, lx1 + 8, ly1 + 8), fill=BLACK)
    if on:
        d.rectangle((lx0, ly0, lx1, ly1), fill=LCD)
        seven_seg(lx0 + 34, ly0 + 24, 44, 90, "-79", (28, 34, 26), (125, 137, 110))
        text((lx1 - 18, ly0 + 40), "°C", font(SANS, 30), (28, 34, 26), "rm")
        text((lx0 + 14, ly1 - 16), "SET -80", font(MONO, 20), (40, 48, 36), "lm")
        text((lx1 - 14, ly1 - 16), "ON BATT", font(MONO, 20), (40, 48, 36), "rm")
    else:
        d.rectangle((lx0, ly0, lx1, ly1), fill=(26, 28, 26))
    # keypad labels and the alarm lamp
    for i, k in enumerate(("SET", "ALARM", "MUTE")):
        kx = x0 + 60 + i * 120
        d.rounded_rectangle((kx, y0 + 140, kx + 96, y0 + 196), 8, fill=(54, 56, 60), outline=(90, 92, 96), width=2)
        text((kx + 48, y0 + 168), k, font(SANS, 20), WHITE)
    d.ellipse((x1 - 110, y0 + 70, x1 - 50, y0 + 130), fill=(120, 24, 20) if on else (50, 20, 18), outline=GREY, width=4)
    text((x1 - 80, y0 + 160), "ALARM", font(SANS, 18), (180, 182, 186))

# ---- the freezer door labels ----------------------------------------------------------------------
for name, four in (("ult_label_4", True), ("ult_label", False)):
    x0, y0, x1, y1 = box(name)
    d.rectangle((x0, y0, x1, y1), fill=WHITE)
    d.rectangle((x0 + 8, y0 + 8, x1 - 8, y1 - 8), outline=BLACK, width=5)
    warning_triangle(x0 + 86, y0 + 104, 128)
    if four:
        text((x0 + 286, y0 + 72), "FREEZER", font(SANS, 46), BLACK)
        text((x0 + 286, y0 + 140), "4", font(SANS, 96), RED)
        d.rectangle((x0 + 20, y0 + 196, x1 - 20, y1 - 20), fill=RED)
        text(((x0 + x1) / 2, y0 + 220), "NB REPOSITORY  BSL-3", font(SANS, 26), WHITE)
        text(((x0 + x1) / 2, y0 + 252), "AUTHORIZED STAFF ONLY", font(SANS, 22), WHITE)
    else:
        text((x0 + 286, y0 + 70), "SAMPLE", font(SANS, 44), BLACK)
        text((x0 + 286, y0 + 120), "STORAGE", font(SANS, 44), BLACK)
        d.rectangle((x0 + 20, y0 + 196, x1 - 20, y1 - 20), fill=BLACK)
        text(((x0 + x1) / 2, y0 + 220), "-80°C  DO NOT LEAVE OPEN", font(SANS, 24), WHITE)
        text(((x0 + x1) / 2, y0 + 252), "LOG EVERY REMOVAL", font(SANS, 22), WHITE)

# ---- autoclave: control panel and vessel plate ------------------------------------------------------
x0, y0, x1, y1 = box("clave_panel")
d.rectangle((x0, y0, x1, y1), fill=(196, 198, 200))
d.rectangle((x0 + 12, y0 + 12, x1 - 12, y1 - 12), outline=GREY, width=4)
text(((x0 + x1) / 2, y0 + 60), "STEAM STERILIZER", font(SANS, 40), BLACK)
text(((x0 + x1) / 2, y0 + 104), "PREVAC 2400  ·  CHAMBER 2", font(PLAIN, 24), GREY)
# the gauges are geometry; these are their captions (gauge centres at 0.27 and 0.73 across, 0.27 down)
for gx, cap in ((0.27, "JACKET"), (0.73, "CHAMBER")):
    text((x0 + (x1 - x0) * gx, y0 + (y1 - y0) * 0.39), cap, font(SANS, 24), BLACK)
# the dead screen and the cycle buttons
sx0, sy0, sx1, sy1 = x0 + 60, y0 + 330, x1 - 60, y0 + 470
d.rectangle((sx0 - 8, sy0 - 8, sx1 + 8, sy1 + 8), fill=BLACK)
d.rectangle((sx0, sy0, sx1, sy1), fill=(20, 24, 26))
for i, k in enumerate(("GRAVITY", "PREVAC", "LIQUIDS", "STOP")):
    bx = x0 + 52 + i * 96
    d.rounded_rectangle((bx, y0 + 510, bx + 84, y0 + 570), 6, fill=RED if k == "STOP" else (60, 64, 70))
    text((bx + 42, y0 + 540), k, font(COND, 17), WHITE)
d.rectangle((x0 + 40, y0 + 610, x1 - 40, y0 + 720), fill=YELLOW)
text(((x0 + x1) / 2, y0 + 640), "CAUTION: HOT SURFACES", font(SANS, 28), BLACK)
text(((x0 + x1) / 2, y0 + 686), "DO NOT OPEN UNDER PRESSURE", font(SANS, 24), BLACK)

x0, y0, x1, y1 = box("clave_plate")
d.rectangle((x0, y0, x1, y1), fill=(170, 160, 132))
d.rectangle((x0 + 8, y0 + 8, x1 - 8, y1 - 8), outline=(80, 72, 54), width=3)
for i, line in enumerate(("PRESSURE VESSEL", "MAWP 45 PSI @ 300°F", "HYDRO TEST 68 PSI", "NAT'L BD NO. 41887", "YEAR BUILT 2009")):
    text(((x0 + x1) / 2, y0 + 40 + i * 40), line, font(SANS if i == 0 else PLAIN, 30 if i == 0 else 24), (40, 34, 24))
for cx, cy in ((x0 + 22, y0 + 22), (x1 - 22, y0 + 22), (x0 + 22, y1 - 22), (x1 - 22, y1 - 22)):
    d.ellipse((cx - 7, cy - 7, cx + 7, cy + 7), fill=(90, 82, 64))

# ---- biosafety cabinet: the strip over the sash -----------------------------------------------------
x0, y0, x1, y1 = box("bsc_strip")
d.rectangle((x0, y0, x1, y1), fill=(208, 210, 210))
text((x0 + 60, y0 + 70), "CLASS II  TYPE A2", font(SANS, 54), BLACK, "lm")
text((x0 + 60, y0 + 150), "BIOLOGICAL SAFETY CABINET", font(PLAIN, 44), GREY, "lm")
d.rectangle((x0 + 900, y0 + 30, x0 + 1240, y1 - 30), fill=BLACK)
d.rectangle((x0 + 912, y0 + 42, x0 + 1228, y1 - 42), fill=(20, 24, 26))
text((x0 + 1070, y1 - 14), "AIRFLOW", font(SANS, 16), GREY, "mb")
for i, k in enumerate(("BLOWER", "LIGHT", "UV", "OUTLET")):
    bx = x0 + 1290 + i * 120
    d.ellipse((bx, y0 + 60, bx + 70, y0 + 130), fill=(60, 64, 70), outline=GREY, width=3)
    text((bx + 35, y0 + 170), k, font(SANS, 20), BLACK)
warning_triangle(x1 - 120, y0 + 116, 150)

# ---- HEPA housing plate and bank 3's tag --------------------------------------------------------------
x0, y0, x1, y1 = box("hepa_plate")
d.rectangle((x0, y0, x1, y1), fill=(186, 188, 184))
d.rectangle((x0 + 8, y0 + 8, x1 - 8, y1 - 8), outline=BLACK, width=4)
text(((x0 + x1) / 2, y0 + 48), "EXHAUST HEPA", font(SANS, 44), BLACK)
text(((x0 + x1) / 2, y0 + 96), "BAG-IN / BAG-OUT HOUSING", font(PLAIN, 26), GREY)
d.rectangle((x0 + 24, y0 + 130, x1 - 24, y0 + 200), fill=ORANGE)
text(((x0 + x1) / 2, y0 + 165), "CONTAMINATED FILTERS", font(SANS, 30), BLACK)
text(((x0 + x1) / 2, y0 + 232), "CHANGE BY BAG-OUT ONLY", font(SANS, 26), BLACK)
text(((x0 + x1) / 2, y0 + 268), "FULL PPE  ·  NOTIFY BIOSAFETY", font(PLAIN, 22), GREY)

x0, y0, x1, y1 = box("hepa_tag")
d.rectangle((x0, y0, x1, y1), fill=WHITE)
d.rectangle((x0, y0, x1, y0 + 110), fill=RED)
d.ellipse(((x0 + x1) / 2 - 16, y0 + 14, (x0 + x1) / 2 + 16, y0 + 46), fill=(150, 150, 150), outline=BLACK, width=3)
text(((x0 + x1) / 2, y0 + 82), "DANGER", font(SANS, 36), WHITE)
for i, line in enumerate(("OUT OF", "SERVICE", "", "DO NOT", "OPERATE")):
    text(((x0 + x1) / 2, y0 + 150 + i * 40), line, font(SANS, 30), BLACK)
d.line((x0 + 20, y1 - 70, x1 - 20, y1 - 70), fill=GREY, width=2)
text((x0 + 20, y1 - 46), "BANK 3", font(MONO, 22), (30, 40, 120), "lm")
text((x0 + 20, y1 - 18), "filters out", font(MONO, 18), (30, 40, 120), "lm")

# ---- decon shower sign -------------------------------------------------------------------------------
x0, y0, x1, y1 = box("decon_sign")
d.rectangle((x0, y0, x1, y1), fill=GREEN)
d.rectangle((x0 + 10, y0 + 10, x1 - 10, y1 - 10), outline=WHITE, width=5)
# a figure under a shower, in simple shapes
fx, fy = x0 + 100, y0 + 150
d.line((fx - 40, fy - 90, fx + 30, fy - 90), fill=WHITE, width=10)
d.line((fx + 30, fy - 90, fx + 30, fy - 110), fill=WHITE, width=10)
for k in range(5):
    d.line((fx - 36 + k * 16, fy - 78, fx - 44 + k * 16, fy - 50), fill=WHITE, width=4)
d.ellipse((fx - 18, fy - 40, fx + 18, fy - 4), fill=WHITE)
d.line((fx, fy, fx, fy + 60), fill=WHITE, width=16)
d.line((fx, fy + 10, fx - 30, fy + 40), fill=WHITE, width=10)
d.line((fx, fy + 10, fx + 30, fy + 40), fill=WHITE, width=10)
d.line((fx, fy + 58, fx - 22, fy + 110), fill=WHITE, width=12)
d.line((fx, fy + 58, fx + 22, fy + 110), fill=WHITE, width=12)
for i, line in enumerate(("EMERGENCY", "DECON", "SHOWER")):
    text((x0 + 268, y0 + 80 + i * 56), line, font(SANS, 36), WHITE)
text((x0 + 270, y1 - 44), "PULL HANDLE", font(SANS, 26), WHITE)

# ---- Chamber B's stencil -------------------------------------------------------------------------------
x0, y0, x1, y1 = box("hatch_stencil")
d.rectangle((x0, y0, x1, y1), fill=(150, 154, 156))
stencil = font(SANS, 100)
text((x0 + 340, y0 + 110), "CHAMBER B", stencil, (24, 24, 26))
text((x0 + 320, y0 + 222), "AEROSOL TEST  ·  NEGATIVE PRESSURE", font(SANS, 30), (24, 24, 26))
text((x0 + 320, y0 + 264), "DO NOT OPEN DURING RUN", font(SANS, 26), RED)
warning_triangle(x1 - 140, y0 + 150, 210)

# ---- a gauge face (0 to 60, a needle) --------------------------------------------------------------------
x0, y0, x1, y1 = box("gauge")
cx, cy, r = (x0 + x1) / 2, (y0 + y1) / 2, (x1 - x0) / 2
d.ellipse((x0, y0, x1, y1), fill=WHITE)
for i in range(31):
    a = math.radians(225 - 270 * i / 30)
    big = i % 5 == 0
    r0 = r * (0.72 if big else 0.8)
    d.line((cx + math.cos(a) * r0, cy - math.sin(a) * r0, cx + math.cos(a) * r * 0.9, cy - math.sin(a) * r * 0.9),
           fill=BLACK, width=5 if big else 2)
    if big:
        text((cx + math.cos(a) * r * 0.56, cy - math.sin(a) * r * 0.56), str(i * 2), font(SANS, 22), BLACK)
d.arc((x0 + r * 0.12, y0 + r * 0.12, x1 - r * 0.12, y1 - r * 0.12), -45 + 270 * 0.75 - 270, -45, fill=RED, width=8)
text((cx, cy + r * 0.45), "PSI", font(SANS, 22), GREY)
a = math.radians(225)  # dead: the needle rests on zero
d.line((cx, cy, cx + math.cos(a) * r * 0.78, cy - math.sin(a) * r * 0.78), fill=(20, 20, 20), width=8)
d.ellipse((cx - 14, cy - 14, cx + 14, cy + 14), fill=BLACK)

# ---- a HEPA filter's face: pleats in an aluminium frame -----------------------------------------------------
x0, y0, x1, y1 = box("filter")
d.rectangle((x0, y0, x1, y1), fill=(176, 178, 180))
d.rectangle((x0 + 22, y0 + 22, x1 - 22, y1 - 22), fill=(226, 224, 214))
for x in range(x0 + 26, x1 - 22, 12):
    d.line((x, y0 + 22, x, y1 - 22), fill=(170, 166, 150), width=3)
for y in (y0 + 80, y0 + 150):
    d.line((x0 + 22, y, x1 - 22, y), fill=(120, 118, 110), width=3)

# ---- a biohazard sticker --------------------------------------------------------------------------------------
x0, y0, x1, y1 = box("biohazard")
d.rectangle((x0, y0, x1, y1), fill=WHITE)
warning_triangle((x0 + x1) / 2, (y0 + y1) / 2 + 10, (x1 - x0) * 0.9)

im.save(os.path.join(out, "lab_labels.png"))
print("wrote", os.path.join(out, "lab_labels.png"))
