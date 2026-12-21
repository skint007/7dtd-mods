"""Draw the train livery atlas: the lettering of made-up railroads and leasing companies that the
train cars wear on their sides (the car shader lays one over the body paint; Harmony/CarLook.cs
picks which, from where the car stands).

    python3 artgen/liveries.py [out_dir]     # writes liveries.png and liveries.txt into art/

The atlas is one column of wide cells (CELL_W x CELL_H). Each livery is drawn at the shape of the
rectangle it is laid on (KINDS: the car's `livery` in trains/<car>.py, in metres) and squeezed
into its cell inside a clear margin; the shader stretches it back. Parts of the side the lettering
must keep off (a boxcar's door, a caboose's windows) are listed per kind as `clear` spans of u.
liveries.txt: the grid and margin, then per kind how often a car wears one and its cells with the
body paint that goes with each. Every railroad here is made up.
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
out_dir = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, "..", "art")
CELL_W, CELL_H = 2048, 256
ROWS = 16
MARGIN = 0.02            # of a cell, both ways (the shader's _LiveryGrid.z)
SS = 2                   # drawn this many times larger, then scaled down
PX_PER_M = 220           # drawing resolution before the squeeze

FONTS = {
    "black": "/usr/share/fonts/Fira_Sans/FiraSans-Black.ttf",
    "bold": "/usr/share/fonts/Fira_Sans/FiraSans-Bold.ttf",
    "xbold": "/usr/share/fonts/Fira_Sans/FiraSans-ExtraBold.ttf",
    "medium": "/usr/share/fonts/Fira_Sans/FiraSans-Medium.ttf",
    "serif": "/usr/share/fonts/liberation/LiberationSerif-Bold.ttf",
}

# kind: the livery rectangle (metres: length along the side, height) and the spans of u (0 at the
# left as you face either side) that must stay bare
KINDS = {
    "boxcar": dict(size=(15.2, 3.73), clear=[(0.37, 0.63)]),
    "hopper": dict(size=(13.6, 2.5), clear=[]),
    "tank": dict(size=(14.0, 1.6), clear=[(0.44, 0.56)]),
    "gondola": dict(size=(15.4, 1.41), clear=[]),
    "flatcar": dict(size=(17.5, 0.40), clear=[]),
    "caboose": dict(size=(9.4, 0.98), clear=[]),
    "switcher": dict(size=(7.7, 1.05), clear=[]),
}

# (kind, road name lines, reporting marks, number, body paint, ink, how it is laid out)
LIVERIES = [
    ("boxcar", ["GREAT BASIN", "& NORTHERN"], "GBN", "41207", "6B2F1F", "EDEAE0", "name"),
    ("boxcar", ["CASCADE", "PACIFIC"], "CPAC", "200418", "2F4A36", "E8D27A", "name"),
    ("boxcar", ["OZARK CENTRAL"], "OZC", "7731", "7A2E1F", "EDEAE0", "herald"),
    ("boxcar", ["PRAIRIE LINE"], "PRL", "51066", "24406A", "EDEAE0", "name"),
    ("boxcar", ["TRI-STATE"], "TSR", "8822", "C9A227", "1A1A1A", "band"),
    ("hopper", ["CENTRAL GRAIN", "LEASING"], "CGLX", "30455", "C9C8C2", "1A1A1A", "name"),
    ("hopper", ["PRAIRIE LINE"], "PRL", "40912", "B8B9B6", "24406A", "herald"),
    ("tank", ["GENERAL TANK LINES"], "GTLX", "310227", "1A1A1C", "EDEAE0", "name"),
    ("tank", ["MIDWEST CHEMICAL"], "MWCX", "1104", "D9D8D2", "1A1A1A", "name"),
    ("gondola", ["GREAT BASIN & NORTHERN"], "GBN", "352210", "2A2726", "EDEAE0", "name"),
    ("gondola", ["OZARK CENTRAL"], "OZC", "60417", "5C2A1E", "EDEAE0", "name"),
    ("flatcar", ["CASCADE PACIFIC"], "CPAC", "93002", "1D1D1F", "E8D27A", "marks"),
    ("caboose", ["GREAT BASIN & NORTHERN"], "GBN", "C-14", "8C2A1E", "E8D27A", "name"),
    ("caboose", ["CASCADE PACIFIC"], "CPAC", "906", "2F4A36", "E8D27A", "name"),
    ("switcher", ["OZARK CENTRAL"], "OZC", "1204", "1D1D1F", "C9A227", "band"),
    ("switcher", ["TRI-STATE"], "TSR", "52", "C9A227", "1A1A1A", "name"),
]
# how often a car of each kind wears a railroad's livery (otherwise a plain paint off its palette)
CHANCE = {"boxcar": 0.85, "hopper": 0.7, "tank": 0.75, "gondola": 0.7, "flatcar": 0.6, "caboose": 0.9, "switcher": 0.9}


def rgba(hexs, a=255):
    return tuple(int(hexs[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


class Canvas:
    def __init__(self, size_m):
        self.wm, self.hm = size_m
        self.w = int(self.wm * PX_PER_M * SS)
        self.h = int(self.hm * PX_PER_M * SS)
        self.img = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def px(self, x, y):
        """Metres from the rectangle's bottom left to pixels."""
        return x * PX_PER_M * SS, (self.hm - y) * PX_PER_M * SS

    def font(self, name, size_m):
        return ImageFont.truetype(FONTS[name], max(4, int(size_m * PX_PER_M * SS)))

    def text(self, x, y, s, font, size, fill, anchor="lm", spacing=0.0):
        f = self.font(font, size)
        px, py = self.px(x, y)
        if spacing:
            widths = [self.d.textlength(ch, font=f) for ch in s]
            sp = spacing * PX_PER_M * SS
            total = sum(widths) + sp * (len(s) - 1)
            x0 = px - (total / 2 if anchor[0] == "m" else total if anchor[0] == "r" else 0)
            for ch, w in zip(s, widths):
                self.d.text((x0, py), ch, font=f, fill=fill, anchor="l" + anchor[1])
                x0 += w + sp
            return total / (PX_PER_M * SS)
        self.d.text((px, py), s, font=f, fill=fill, anchor=anchor)
        return self.d.textlength(s, font=f) / (PX_PER_M * SS)

    def width(self, s, font, size):
        return self.d.textlength(s, font=self.font(font, size)) / (PX_PER_M * SS)

    def rect(self, x0, y0, x1, y1, fill):
        a, b = self.px(x0, y1), self.px(x1, y0)
        self.d.rectangle([a, b], fill=fill)

    def ring(self, cx, cy, r, width, fill):
        a, b = self.px(cx - r, cy + r), self.px(cx + r, cy - r)
        self.d.ellipse([a, b], outline=fill, width=int(width * PX_PER_M * SS))

    def cell(self):
        img = self.img.resize((self.w // SS, self.h // SS), Image.LANCZOS)
        pad_x, pad_y = int(MARGIN * CELL_W), int(MARGIN * CELL_H)
        inner = img.resize((CELL_W - 2 * pad_x, CELL_H - 2 * pad_y), Image.LANCZOS)
        cell = Image.new("RGBA", (CELL_W, CELL_H), (0, 0, 0, 0))
        cell.paste(inner, (pad_x, pad_y))
        return cell


def free_spans(clear):
    spans, at = [], 0.0
    for a, b in sorted(clear):
        if a > at:
            spans.append((at, a))
        at = max(at, b)
    if at < 1.0:
        spans.append((at, 1.0))
    return spans


def fit(c, s, font, size, room):
    """The text size (at most `size`) that fits `room` metres."""
    w = c.width(s, font, size)
    return size if w <= room else size * room / w


def data_block(c, x, y, ink, scale, number):
    """The small stencilled capacity and weight lines under the reporting marks."""
    lines = [f"CAPY {int(number) % 97 * 1000 + 186000}" if number.isdigit() else "CAPY 200000",
             "LD LMT 205300", "LT WT 80700", "BLT 6-81"]
    h = 0.075 * scale
    for i, s in enumerate(lines):
        c.text(x, y - i * h * 1.45, s, "bold", h, ink)


def herald(c, cx, cy, r, marks, ink):
    """A round herald: a ring, the marks inside."""
    c.ring(cx, cy, r, r * 0.1, ink)
    c.ring(cx, cy, r * 0.78, r * 0.04, ink)
    size = fit(c, marks, "black", r * 0.7, r * 1.25)
    c.text(cx, cy, marks, "black", size, ink, anchor="mm")


def draw(kind, name, marks, number, ink, style):
    k = KINDS[kind]
    c = Canvas(k["size"])
    W, H = k["size"]
    ink_c = rgba(ink)
    spans = [(a * W, b * W) for a, b in free_spans(k["clear"])]
    big = max(spans, key=lambda s: s[1] - s[0])
    left = spans[0]
    pad = min(0.25, H * 0.1)
    if style == "band":
        # a broad stripe along the side with the name reversed out of it, marks above at the left
        bh = H * 0.24
        by = H * 0.38
        for a, b in spans:
            c.rect(a + 0.05, by, b - 0.05, by + bh, ink_c)
        # the name cut out of the band in the biggest span (the paint shows through), the marks in
        # the others
        title = " ".join(name)
        for a, b in spans:
            s = title if (a, b) == big else f"{marks} {number}"
            size = fit(c, s, "black", bh * 0.72, b - a - 2 * pad)
            _knockout(c, (a + b) / 2, by + bh / 2, s, size)
        if len(spans) == 1:
            c.text(left[0] + pad, H * 0.82, f"{marks} {number}", "black", min(H * 0.13, 0.28), ink_c)
        data_block(c, left[0] + pad, H * 0.22, ink_c, H / 3.7, number)
        return c.cell()
    if style == "marks" or H < 0.6:
        # a sill: just the marks and number at both ends
        size = H * 0.62
        c.text(pad, H / 2, f"{marks} {number}", "black", size, ink_c)
        c.text(W - pad, H / 2, f"{marks} {number}", "black", size, ink_c, anchor="rm")
        return c.cell()
    # reporting marks and number at the left, the data block under them
    ms = min(H * 0.12, 0.3)
    room = left[1] - left[0] - 2 * pad
    c.text(left[0] + pad, H * 0.8, marks, "black", fit(c, marks, "black", ms * 1.25, room), ink_c)
    c.text(left[0] + pad, H * 0.8 - ms * 1.45, number, "black", fit(c, number, "black", ms, room), ink_c)
    if H > 1.5:
        data_block(c, left[0] + pad, H * 0.2, ink_c, H / 3.7, number)
    # the road's name (or its herald) in the biggest free span; past the marks if they share it
    a, b = big
    if big == left:
        a = left[0] + max(c.width(marks, "black", ms * 1.25), c.width(number, "black", ms)) + 3 * pad
    room = b - a - 2 * pad
    cx = (a + b) / 2
    if style == "herald":
        r = min(H * 0.32, room / 2)
        herald(c, cx, H * 0.55, r, marks, ink_c)
        size = fit(c, " ".join(name), "xbold", H * 0.09, room)
        c.text(cx, H * 0.55 - r - H * 0.1, " ".join(name), "xbold", size, ink_c, anchor="mm", spacing=size * 0.08)
    else:
        lines = name
        size = min(H * (0.2 if len(lines) > 1 else 0.24), 0.62)
        size = min(fit(c, s, "black", size, room) for s in lines)
        y = H * 0.55 + (len(lines) - 1) * size * 0.6
        for s in lines:
            c.text(cx, y, s, "black", size, ink_c, anchor="mm")
            y -= size * 1.2
    return c.cell()


def _knockout(c, x, y, s, size):
    """Make the text at (x, y) see-through in the canvas (the paint shows through the band)."""
    mask = Image.new("L", c.img.size, 0)
    md = ImageDraw.Draw(mask)
    f = c.font("black", size)
    md.text(c.px(x, y), s, font=f, fill=255, anchor="mm")
    clear = Image.new("RGBA", c.img.size, (0, 0, 0, 0))
    c.img.paste(clear, (0, 0), mask)


def main():
    atlas = Image.new("RGBA", (CELL_W, CELL_H * ROWS), (0, 0, 0, 0))
    cells = {}
    for i, (kind, name, marks, number, paint, ink, style) in enumerate(LIVERIES):
        if i >= ROWS:
            raise SystemExit(f"more liveries than {ROWS} rows")
        atlas.paste(draw(kind, name, marks, number, ink, style), (0, i * CELL_H))
        cells.setdefault(kind, []).append(f"{i}:{paint}")
    os.makedirs(out_dir, exist_ok=True)
    atlas.save(os.path.join(out_dir, "liveries.png"))
    with open(os.path.join(out_dir, "liveries.txt"), "w") as f:
        f.write(f"1x{ROWS} {MARGIN}\n")
        for kind, cs in cells.items():
            f.write(f"{kind}={CHANCE[kind]}|{','.join(cs)}\n")
    print("wrote", os.path.join(out_dir, "liveries.png"))


if __name__ == "__main__":
    main()
