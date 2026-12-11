"""Casino pieces that have to be exactly right or line up with geometry, drawn here instead of by
image generation: the roulette layout and wheel, the money wheel, a sheet of playing cards and a
dead LED jackpot counter.

    python casino_extras.py [art_dir]
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "art")
SANS = "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"
SERIF = "/usr/share/fonts/TTF/DejaVuSerif-Bold.ttf"
CONDENSED = "/usr/share/fonts/TTF/DejaVuSansCondensed-Bold.ttf"

FELT = (18, 92, 52)
LINE = (236, 230, 205)
GOLD = (214, 172, 70)
RED = (172, 22, 26)
BLACK = (18, 18, 20)
REDS = {1, 3, 5, 7, 9, 12, 14, 16, 18, 19, 21, 23, 25, 27, 30, 32, 34, 36}


def font(path, size):
    return ImageFont.truetype(path, size)


def centred(d, xy, text, f, fill, angle=0, img=None):
    """Text centred on xy. With angle, drawn on its own layer and rotated (img is the target)."""
    if not angle:
        box = d.textbbox((0, 0), text, font=f)
        d.text((xy[0] - (box[0] + box[2]) / 2, xy[1] - (box[1] + box[3]) / 2), text, font=f, fill=fill)
        return
    box = d.textbbox((0, 0), text, font=f)
    w, h = box[2] - box[0] + 8, box[3] - box[1] + 8
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(layer).text((4 - box[0], 4 - box[1]), text, font=f, fill=fill)
    layer = layer.rotate(angle, resample=Image.BICUBIC, expand=True)
    img.paste(layer, (int(xy[0] - layer.width / 2), int(xy[1] - layer.height / 2)), layer)


def diamond(d, cx, cy, rx, ry, fill):
    d.polygon([(cx - rx, cy), (cx, cy - ry), (cx + rx, cy), (cx, cy + ry)], fill=fill, outline=LINE, width=4)


# ---- roulette layout (American, double zero), seen from the players' side ------------------
# Long side along x; the zeros at the left, next to the wheel; outside bets nearest the players.
W, H = 2048, 1200
im = Image.new("RGB", (W, H), FELT)
d = ImageDraw.Draw(im)
m = 40
zx = 190  # width of the zero column
c2 = 150  # width of the "2 to 1" column
cw = (W - 2 * m - zx - c2) / 12
rows = 3
gy0, gy1 = m, m + 600  # number grid
ch = (gy1 - gy0) / rows
dz1 = gy1 + 170  # dozens row
ou1 = dz1 + 190  # outside bets row
lw = 5
fnum = font(SERIF, 66)
# zeros: two cells stacked, pointed toward the wheel
gx0 = m + zx
mid = (gy0 + gy1) / 2
for (ya, yb, t) in ((gy0, mid, "00"), (mid, gy1, "0")):
    d.polygon([(gx0, ya), (gx0, yb), (m + 50, yb), (m, (ya + yb) / 2), (m + 50, ya)], fill=FELT, outline=LINE, width=lw)
    centred(d, (m + zx / 2 + 20, (ya + yb) / 2), t, fnum, LINE)
for col in range(12):
    for r in range(rows):
        n = col * 3 + (3 - r)
        x0, y0 = gx0 + col * cw, gy0 + r * ch
        d.rectangle((x0, y0, x0 + cw, y0 + ch), fill=FELT, outline=LINE, width=lw)
        pad = 16
        d.rounded_rectangle((x0 + pad, y0 + pad, x0 + cw - pad, y0 + ch - pad), 26, fill=RED if n in REDS else BLACK)
        centred(d, (x0 + cw / 2, y0 + ch / 2), str(n), fnum, LINE)
gx1 = gx0 + 12 * cw
f2 = font(SANS, 46)
for r in range(rows):
    y0 = gy0 + r * ch
    d.rectangle((gx1, y0, gx1 + c2, y0 + ch), fill=FELT, outline=LINE, width=lw)
    centred(d, (gx1 + c2 / 2, y0 + ch / 2), "2 to 1", f2, LINE, angle=90, img=im)
fdz = font(SERIF, 84)
for k, t in enumerate(("1st 12", "2nd 12", "3rd 12")):
    x0 = gx0 + k * 4 * cw
    d.rectangle((x0, gy1, x0 + 4 * cw, dz1), fill=FELT, outline=LINE, width=lw)
    centred(d, (x0 + 2 * cw, (gy1 + dz1) / 2), t, fdz, LINE)
fout = font(SERIF, 52)
for k, t in enumerate(("1 to 18", "EVEN", "RED", "BLACK", "ODD", "19 to 36")):
    x0 = gx0 + k * 2 * cw
    d.rectangle((x0, dz1, x0 + 2 * cw, ou1), fill=FELT, outline=LINE, width=lw)
    cx, cy = x0 + cw, (dz1 + ou1) / 2
    if t in ("RED", "BLACK"):
        diamond(d, cx, cy, cw * 0.7, (ou1 - dz1) * 0.36, RED if t == "RED" else BLACK)
    else:
        centred(d, (cx, cy), t, fout, LINE)
# a small table-limit card and the house name along the players' edge
fsm = font(SERIF, 54)
centred(d, (W / 2 + 60, ou1 + (H - ou1) / 2), "LUCKY  BUZZARD  CASINO", fsm, GOLD)
centred(d, (m + zx / 2, ou1 - 80), "MIN $5", font(SANS, 34), GOLD)
im.save(os.path.join(out, "roulette_layout.png"))

# ---- roulette wheel, seen from above --------------------------------------------------------
ORDER = ["0", "28", "9", "26", "30", "11", "7", "20", "32", "17", "5", "22", "34", "15", "3", "24", "36", "13", "1", "00",
         "27", "10", "25", "29", "12", "8", "19", "31", "18", "6", "21", "33", "16", "4", "23", "35", "14", "2"]
S = 1024
c = S / 2
im = Image.new("RGB", (S, S), (70, 40, 20))
d = ImageDraw.Draw(im)
n = len(ORDER)
r_out, r_num, r_pocket, r_cone = 510, 450, 330, 250
fwh = font(SANS, 34)
for i, t in enumerate(ORDER):
    a0 = 360 * i / n - 90 - 180 / n
    a1 = a0 + 360 / n
    col = (20, 110, 50) if t in ("0", "00") else (RED if int(t) in REDS else BLACK)
    d.pieslice((c - r_out, c - r_out, c + r_out, c + r_out), a0, a1, fill=col, outline=GOLD, width=3)
    am = math.radians((a0 + a1) / 2)
    centred(d, (c + math.cos(am) * (r_out + r_num) / 2, c + math.sin(am) * (r_out + r_num) / 2), t, fwh, LINE,
            angle=-math.degrees(am) - 90, img=im)
# the pockets: the same colours, darker, with metal frets between them
d.ellipse((c - r_num, c - r_num, c + r_num, c + r_num), fill=(30, 22, 16))
for i, t in enumerate(ORDER):
    a0 = 360 * i / n - 90 - 180 / n
    a1 = a0 + 360 / n
    col = (14, 70, 32) if t in ("0", "00") else ((120, 14, 18) if int(t) in REDS else (10, 10, 12))
    d.pieslice((c - r_num + 6, c - r_num + 6, c + r_num - 6, c + r_num - 6), a0, a1, fill=col, outline=(190, 190, 185), width=4)
d.ellipse((c - r_pocket, c - r_pocket, c + r_pocket, c + r_pocket), fill=GOLD, outline=(120, 90, 30), width=6)
d.ellipse((c - r_cone, c - r_cone, c + r_cone, c + r_cone), fill=(92, 52, 24))
for k in range(4):  # the cone's wood segments
    a = math.radians(45 + 90 * k)
    d.line((c, c, c + math.cos(a) * r_cone, c + math.sin(a) * r_cone), fill=(60, 32, 14), width=6)
im.save(os.path.join(out, "roulette_wheel.png"))

# ---- money wheel (big six): 54 segments ---------------------------------------------------------
SEG = {"$1": ((236, 206, 60), BLACK), "$2": ((40, 90, 190), LINE), "$5": ((120, 40, 140), LINE), "$10": ((30, 130, 60), LINE),
       "$20": ((210, 80, 30), LINE), "JOKER": (BLACK, GOLD), "BUZZARD": ((150, 20, 24), GOLD)}
# spread the 24 x $1, 15 x $2, 7 x $5, 4 x $10, 2 x $20 and two specials round the wheel
counts = {"$20": 2, "$10": 4, "$5": 7, "$2": 15, "$1": 24}
seq = [None] * 54
seq[0], seq[27] = "BUZZARD", "JOKER"
for k, (t, v) in enumerate(counts.items()):
    for j in range(v):
        want = round((j + 0.5 + k * 0.17) * 54 / v) % 54
        i = min((s for s in range(54) if seq[s] is None), key=lambda s: min(abs(s - want), 54 - abs(s - want)))
        seq[i] = t
for t, v in counts.items():
    assert seq.count(t) == v, (t, seq.count(t), v)
S = 1600
c = S / 2
im = Image.new("RGB", (S, S), (60, 34, 18))
d = ImageDraw.Draw(im)
r_out, r_in = 790, 300
fseg = font(CONDENSED, 64)
fsp = font(CONDENSED, 34)
for i, t in enumerate(seq):
    a0 = 360 * i / 54 - 90 - 180 / 54
    a1 = a0 + 360 / 54
    bg, fg = SEG[t]
    d.pieslice((c - r_out, c - r_out, c + r_out, c + r_out), a0, a1, fill=bg, outline=(30, 20, 10), width=3)
    am = math.radians((a0 + a1) / 2)
    rr = (r_out * 0.62 + r_in * 0.38) if len(t) > 3 else r_out * 0.78
    # reads outward from the hub, like the denominations on a real wheel
    centred(d, (c + math.cos(am) * rr, c + math.sin(am) * rr), t, fsp if len(t) > 3 else fseg, fg, angle=-math.degrees(am), img=im)
d.ellipse((c - r_in, c - r_in, c + r_in, c + r_in), fill=(150, 20, 24), outline=GOLD, width=10)
centred(d, (c, c - 90), "LUCKY", font(SERIF, 120), GOLD)
centred(d, (c, c + 60), "BUZZARD", font(SERIF, 96), GOLD)
centred(d, (c, c + 170), "MONEY WHEEL", font(SANS, 40), LINE)
im.save(os.path.join(out, "bigsix_wheel.png"))

# ---- playing cards: eight faces in a 4 x 2 sheet ------------------------------------------------
CW, CH = 250, 350
cards = [("A", "♠"), ("K", "♥"), ("10", "♣"), ("10", "♦"), ("4", "♠"), ("Q", "♦"), ("7", "♥"), ("J", "♣")]
im = Image.new("RGB", (CW * 4, CH * 2), (250, 248, 240))
d = ImageDraw.Draw(im)
fr = font(SANS, 64)
fs = font("/usr/share/fonts/TTF/DejaVuSans.ttf", 56)
fbig = font("/usr/share/fonts/TTF/DejaVuSans.ttf", 170)
for i, (rank, suit) in enumerate(cards):
    x0, y0 = (i % 4) * CW, (i // 4) * CH
    col = RED if suit in "♥♦" else BLACK
    d.rounded_rectangle((x0 + 4, y0 + 4, x0 + CW - 4, y0 + CH - 4), 22, fill=(250, 248, 240), outline=(150, 150, 150), width=3)
    centred(d, (x0 + 42, y0 + 52), rank, fr, col)
    centred(d, (x0 + 42, y0 + 112), suit, fs, col)
    centred(d, (x0 + CW / 2, y0 + CH / 2 + 10), suit, fbig, col)
    if rank in "KQJ":
        d.rectangle((x0 + 70, y0 + 70, x0 + CW - 70, y0 + CH - 70), outline=GOLD, width=5)
im.save(os.path.join(out, "card_faces.png"))

# ---- the jackpot counter: unlit red LED digits behind smoked plastic -------------------------
w, h = 1400, 240
im = Image.new("RGB", (w, h), (16, 7, 7))
d = ImageDraw.Draw(im)
seg = (92, 26, 20)
cw, chh, t = 120, 170, 20
y0 = (h - chh) // 2
x = 70
digits = 9
for k in range(digits):
    if k in (3, 6):  # thousands separators
        d.rectangle((x - 18, y0 + chh - 26, x - 4, y0 + chh), fill=seg)
        x += 12
    for box in ((x + t, y0, x + cw - t, y0 + t), (x + t, y0 + chh // 2 - t // 2, x + cw - t, y0 + chh // 2 + t // 2),
                (x + t, y0 + chh - t, x + cw - t, y0 + chh), (x, y0 + t, x + t, y0 + chh // 2 - 5),
                (x, y0 + chh // 2 + 5, x + t, y0 + chh - t), (x + cw - t, y0 + t, x + cw, y0 + chh // 2 - 5),
                (x + cw - t, y0 + chh // 2 + 5, x + cw, y0 + chh - t)):
        d.rectangle(box, fill=seg)
    x += cw + 20
im.save(os.path.join(out, "jackpot_digits.png"))
print("casino extras written")
