"""A contact sheet of the livery atlas, each livery stretched back to its rectangle's shape over
its body paint: python3 dev/liveries_sheet.py <out.png>"""
import os
import sys

from PIL import Image

here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "artgen"))
import liveries as L  # noqa: E402

atlas = Image.open(os.path.join(here, "..", "art", "liveries.png"))
rows = []
for i, (kind, name, marks, number, paint, ink, style) in enumerate(L.LIVERIES):
    w, h = L.KINDS[kind]["size"]
    cell = atlas.crop((0, i * L.CELL_H, L.CELL_W, (i + 1) * L.CELL_H))
    px = int(1400 * min(1.0, w / 18.0))
    img = cell.resize((px, max(8, int(px * h / w))), Image.LANCZOS)
    bg = Image.new("RGBA", img.size, L.rgba(paint))
    bg.alpha_composite(img)
    rows.append(bg)
sheet = Image.new("RGB", (1420, sum(r.height + 10 for r in rows) + 10), (60, 60, 60))
y = 10
for r in rows:
    sheet.paste(r.convert("RGB"), (10, y))
    y += r.height + 10
sheet.save(sys.argv[1])
