"""Draw the livery atlas: the side graphics of made-up companies that some vans, trucks and
taxis wear (the car shader lays one on a car's sides, Harmony/CarLook.cs picks which).

    python3 artgen/liveries.py [out_dir]     # writes liveries.png and liveries.txt into art/

The atlas is a grid of square cells; each livery is drawn at the shape of the panel it goes on
(a box truck's side is over twice as long as it is high) and squeezed into its cell, inside a
clear margin, and the shader stretches it back out. liveries.txt gives the grid and the margin
(as a fraction of a cell), then per kind of vehicle how often one turns up and its cells with the
body paint that goes with each. Fonts: Fira Sans and Liberation Serif.
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "art")
CELL = 512
PAD = 16  # clear pixels round each livery inside its cell, so filtering never reaches the next one
COLS = ROWS = 4
SS = 3  # drawn this many times larger, then scaled down

FONTS = {
    "black": "/usr/share/fonts/Fira_Sans/FiraSans-Black.ttf",
    "bold": "/usr/share/fonts/Fira_Sans/FiraSans-Bold.ttf",
    "xbold": "/usr/share/fonts/Fira_Sans/FiraSans-ExtraBold.ttf",
    "italic": "/usr/share/fonts/Fira_Sans/FiraSans-BlackItalic.ttf",
    "medium": "/usr/share/fonts/Fira_Sans/FiraSans-Medium.ttf",
    "serif": "/usr/share/fonts/liberation/LiberationSerif-Bold.ttf",
}


class Art:
    """A canvas w x h (in units of the panel's height = 1000), see-through where nothing is drawn."""

    def __init__(self, aspect):
        self.h = 1000
        self.w = int(1000 * aspect)
        self.img = Image.new("RGBA", (self.w * SS // 2, self.h * SS // 2), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)
        self.k = SS / 2

    def font(self, name, size):
        return ImageFont.truetype(FONTS[name], int(size * self.k))

    def text(self, xy, s, font, size, fill, anchor="mm", spacing=0, stroke=None):
        f = self.font(font, size)
        x, y = xy[0] * self.k, xy[1] * self.k
        if spacing:
            # letter-spaced: place glyph by glyph
            widths = [self.d.textlength(ch, font=f) for ch in s]
            total = sum(widths) + spacing * self.k * (len(s) - 1)
            x0 = x - total / 2 if anchor[0] == "m" else x
            for ch, w in zip(s, widths):
                self.d.text((x0, y), ch, font=f, fill=fill, anchor="l" + anchor[1])
                x0 += w + spacing * self.k
            return
        kw = dict(stroke_width=int(stroke[0] * self.k), stroke_fill=stroke[1]) if stroke else {}
        self.d.text((x, y), s, font=f, fill=fill, anchor=anchor, **kw)

    def rect(self, box, fill, radius=0):
        b = [v * self.k for v in box]
        if radius:
            self.d.rounded_rectangle(b, radius * self.k, fill=fill)
        else:
            self.d.rectangle(b, fill=fill)

    def poly(self, pts, fill):
        self.d.polygon([(x * self.k, y * self.k) for x, y in pts], fill=fill)

    def ellipse(self, box, fill=None, outline=None, width=0):
        self.d.ellipse([v * self.k for v in box], fill=fill, outline=outline, width=int(width * self.k))

    def line(self, pts, fill, width):
        self.d.line([(x * self.k, y * self.k) for x, y in pts], fill=fill, width=int(width * self.k), joint="curve")

    def cell(self):
        inner = self.img.resize((CELL - 2 * PAD, CELL - 2 * PAD), Image.LANCZOS)
        out = Image.new("RGBA", (CELL, CELL), (0, 0, 0, 0))
        out.paste(inner, (PAD, PAD))
        return out


def hx(s, a=255):
    return (int(s[0:2], 16), int(s[2:4], 16), int(s[4:6], 16), a)


def sun(a, cx, cy, r, fill, rays=12):
    a.ellipse((cx - r, cy - r, cx + r, cy + r), fill=fill)
    for i in range(rays):
        t = 2 * math.pi * i / rays
        p0 = (cx + math.cos(t) * r * 1.25, cy + math.sin(t) * r * 1.25)
        p1 = (cx + math.cos(t) * r * 1.7, cy + math.sin(t) * r * 1.7)
        a.line([p0, p1], fill, r * 0.16)


def mountains(a, x0, x1, base, h, fill):
    w = x1 - x0
    a.poly([(x0, base), (x0 + w * 0.28, base - h), (x0 + w * 0.45, base - h * 0.45), (x0 + w * 0.68, base - h * 0.85), (x1, base)], fill)


def bolt(a, cx, cy, s, fill):
    a.poly([(cx + 0.15 * s, cy - s), (cx - 0.45 * s, cy + 0.1 * s), (cx - 0.05 * s, cy + 0.1 * s), (cx - 0.2 * s, cy + s),
            (cx + 0.45 * s, cy - 0.15 * s), (cx + 0.05 * s, cy - 0.15 * s)], fill)


def drop(a, cx, cy, s, fill):
    a.ellipse((cx - s * 0.55, cy - s * 0.2, cx + s * 0.55, cy + s * 0.9), fill=fill)
    a.poly([(cx, cy - s), (cx - s * 0.5, cy + s * 0.15), (cx + s * 0.5, cy + s * 0.15)], fill)


def arrow(a, x0, x1, y, t, fill):
    a.poly([(x0, y - t), (x1 - 2.2 * t, y - t), (x1 - 2.2 * t, y - 2.2 * t), (x1, y), (x1 - 2.2 * t, y + 2.2 * t),
            (x1 - 2.2 * t, y + t), (x0, y + t)], fill)


# ---- box trucks: a long side, about 2.3 : 1 -------------------------------------------------------
def box_packroll():
    a = Art(2.3)
    orange, navy = hx("D9601A"), hx("1B2E4A")
    a.rect((0, 760, a.w, 880), orange)
    a.rect((0, 890, a.w, 915), navy)
    a.text((a.w / 2, 300), "PACK & ROLL", "black", 330, navy)
    a.text((a.w / 2, 560), "MOVING  ·  STORAGE  ·  TRUCK RENTAL", "bold", 105, orange)
    a.text((a.w / 2, 820), "LOCAL & LONG DISTANCE     555-0147", "xbold", 80, hx("FFFFFF"))
    return a.cell()


def box_northline():
    a = Art(2.3)
    blue, red = hx("123F7A"), hx("C4221B")
    arrow(a, 120, a.w - 120, 610, 28, red)
    a.text((a.w / 2, 360), "NORTHLINE", "italic", 360, blue)
    a.text((a.w / 2, 770), "F R E I G H T   L I N E S", "bold", 120, blue)
    a.text((a.w / 2, 910), "US DOT 0417720   ·   KINGMAN, AZ", "medium", 60, hx("3A3D40"))
    return a.cell()


def box_haulit():
    a = Art(2.3)
    green, yellow = hx("1E6B3A"), hx("F0C419")
    a.rect((0, 0, a.w, 1000), green)
    a.rect((0, 640, a.w, 700), yellow)
    a.text((a.w / 2, 300), "HAUL-IT", "black", 420, yellow)
    a.text((a.w / 2, 560), "YOURSELF TRUCK RENTAL", "xbold", 120, hx("FFFFFF"))
    a.text((a.w / 2, 840), "$19.95 A DAY  + MILEAGE", "black", 170, hx("FFFFFF"))
    return a.cell()


def box_bigsky():
    a = Art(2.3)
    brown, gold = hx("4A2E1C"), hx("C99A2E")
    sun(a, 330, 400, 150, gold)
    mountains(a, 80, 620, 640, 190, brown)
    a.text((1420, 300), "Big Sky", "serif", 330, brown)
    a.text((1420, 560), "FURNITURE & MATTRESS", "bold", 110, gold)
    a.rect((80, 700, a.w - 80, 716), brown)
    a.text((a.w / 2, 830), "Free delivery on orders over $300  ·  555-0190", "medium", 78, brown)
    return a.cell()


def box_mesa():
    a = Art(2.3)
    green, red = hx("2D6A2E"), hx("B8261E")
    a.ellipse((90, 170, 650, 730), fill=red)
    a.ellipse((320, 110, 470, 240), fill=green)
    a.text((370, 470), "MP", "black", 250, hx("FFFFFF"))
    a.text((1470, 310), "MESA PRODUCE", "black", 240, green)
    a.text((1470, 540), "Fresh from the valley since 1961", "serif", 100, red)
    a.rect((0, 800, a.w, 1000), green)
    a.text((a.w / 2, 900), "FRUIT  ·  VEGETABLES  ·  WHOLESALE", "bold", 96, hx("FFFFFF"))
    return a.cell()


def box_arrowhead():
    a = Art(2.3)
    teal, black = hx("15616D"), hx("16181B")
    a.poly([(140, 500), (420, 180), (420, 380), (700, 380), (700, 620), (420, 620), (420, 820)], teal)
    a.text((1500, 330), "ARROWHEAD", "black", 250, black)
    a.text((1500, 560), "SELF STORAGE & MOVING", "bold", 110, teal)
    a.text((1500, 760), "Units from $29 a month", "serif", 96, black)
    a.text((1500, 890), "555-0118", "black", 100, teal)
    return a.cell()


# ---- vans: the panel behind the cab door, about 2 : 1 ------------------------------------------------
def van_kessler():
    a = Art(2.0)
    blue = hx("1C4E8A")
    drop(a, 250, 420, 170, blue)
    a.text((1150, 290), "KESSLER", "black", 300, blue)
    a.text((1150, 520), "PLUMBING & HEATING", "bold", 118, hx("C4221B"))
    a.rect((100, 660, a.w - 100, 676), blue)
    a.text((a.w / 2, 790), "24 HOUR SERVICE   555-0142", "xbold", 104, blue)
    a.text((a.w / 2, 920), "Licensed  ·  Bonded  ·  Insured", "medium", 66, hx("3A3D40"))
    return a.cell()


def van_brightwire():
    a = Art(2.0)
    yellow, black = hx("E8B10C"), hx("16181B")
    a.ellipse((90, 190, 570, 670), fill=black)
    bolt(a, 330, 430, 190, yellow)
    a.text((1260, 300), "BRIGHTWIRE", "italic", 220, black)
    a.text((1260, 500), "ELECTRIC CO.", "black", 150, yellow, stroke=(5, black))
    a.text((a.w / 2, 800), "Residential · Commercial · 555-0163", "bold", 82, black)
    return a.cell()


def van_dawn():
    a = Art(2.0)
    brown, cream = hx("6B3F1D"), hx("E7B55A")
    sun(a, a.w / 2, 330, 150, cream, rays=14)
    a.rect((0, 380, a.w, 1000), (0, 0, 0, 0))
    a.text((a.w / 2, 560), "Dawn Bakery", "serif", 260, brown)
    a.text((a.w / 2, 770), "BREAD  ·  PIES  ·  DONUTS", "bold", 100, brown)
    a.text((a.w / 2, 900), "baked fresh every morning", "serif", 78, hx("9A6A2F"))
    return a.cell()


def van_canyon():
    a = Art(2.0)
    white, sky = hx("FFFFFF"), hx("7CC1E8")
    for k, r in enumerate((250, 180, 110)):
        a.ellipse((330 - r, 440 - r, 330 + r, 440 + r), outline=sky if k % 2 == 0 else white, width=30)
    a.ellipse((300, 410, 360, 470), fill=white)
    a.text((1280, 310), "CANYON", "black", 270, white)
    a.text((1280, 540), "CABLE & SATELLITE", "bold", 112, sky)
    a.text((a.w / 2, 830), "120 channels   ·   call 555-0171", "medium", 84, white)
    return a.cell()


# ---- a door or a pair of doors: about 2.4 : 1 across a car's side ------------------------------------
def door_county():
    a = Art(2.4)
    green, gold = hx("1F4D2E"), hx("C7A233")
    cx = a.w / 2
    a.ellipse((cx - 300, 200, cx + 300, 800), fill=green)
    a.ellipse((cx - 262, 238, cx + 262, 762), outline=gold, width=14)
    mountains(a, cx - 190, cx + 190, 600, 190, gold)
    a.text((cx, 690), "ROADS", "black", 78, gold)
    a.text((cx, 110), "MOHAVE COUNTY", "black", 120, green)
    a.text((cx, 900), "PUBLIC WORKS  ·  UNIT 27", "bold", 90, green)
    return a.cell()


def door_redrock():
    a = Art(2.4)
    red, green = hx("9C2F1C"), hx("FFFFFF")
    cx = a.w / 2
    mountains(a, cx - 520, cx + 520, 470, 300, red)
    a.text((cx, 600), "RED ROCK", "black", 200, green, stroke=(8, red))
    a.text((cx, 780), "LANDSCAPING & TREE SERVICE", "bold", 82, green)
    a.text((cx, 900), "555-0126", "black", 90, green)
    return a.cell()


def taxi():
    a = Art(2.4)
    black = hx("16181B")
    n = 24
    s = a.w / n
    for row in range(2):
        for i in range(n):
            if (i + row) % 2 == 0:
                a.rect((i * s, 150 + row * s, (i + 1) * s, 150 + (row + 1) * s), black)
    a.text((a.w * 0.3, 620), "TAXI", "black", 330, black)
    a.text((a.w * 0.72, 560), "Desert Cab Co.", "serif", 130, black)
    a.text((a.w * 0.72, 720), "555-0100   ·   No. 214", "bold", 90, black)
    return a.cell()


def driving_school():
    a = Art(2.4)
    red = hx("C4221B")
    a.rect((0, 380, a.w, 640), red)
    a.text((a.w / 2, 510), "STUDENT DRIVER", "black", 210, hx("FFFFFF"))
    a.text((a.w / 2, 240), "Sunrise Driving School", "serif", 150, red)
    a.text((a.w / 2, 780), "PLEASE BE PATIENT  ·  555-0155", "bold", 96, red)
    return a.cell()


# kind -> (how often a vehicle of that kind wears one, [(drawing, body paint)])
SETS = {
    "box": (0.8, [(box_packroll, "E9E9E6"), (box_northline, "EDEDEA"), (box_haulit, "E9E9E6"), (box_bigsky, "D9D0B8"),
                  (box_mesa, "F2F1EC"), (box_arrowhead, "E9E9E6")]),
    "van": (0.55, [(van_kessler, "E9E9E6"), (van_brightwire, "F2F1EC"), (van_dawn, "D9D0B8"), (van_canyon, "1E3B66")]),
    "door": (0.22, [(door_county, "E9E9E6"), (door_redrock, "2E4733")]),
    "taxi": (0.09, [(taxi, "D4A914"), (driving_school, "E9E9E6")]),
}


def main():
    atlas = Image.new("RGBA", (CELL * COLS, CELL * ROWS), (0, 0, 0, 0))
    lines = [f"{COLS}x{ROWS} {PAD / CELL}"]
    cell = 0
    for kind, (chance, items) in SETS.items():
        parts = []
        for draw, paint in items:
            atlas.paste(draw(), ((cell % COLS) * CELL, (cell // COLS) * CELL))
            parts.append(f"{cell}:{paint}")
            cell += 1
        lines.append(f"{kind}={chance}|" + ",".join(parts))
    if cell > COLS * ROWS:
        raise SystemExit("more liveries than cells")
    atlas.save(os.path.join(out_dir, "liveries.png"))
    with open(os.path.join(out_dir, "liveries.txt"), "w") as f:
        f.write("\n".join(lines) + "\n")
    print("wrote", cell, "liveries")


if __name__ == "__main__":
    main()
