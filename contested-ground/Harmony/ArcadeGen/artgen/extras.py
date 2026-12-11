"""Small printed pieces that have to line up with the geometry, drawn here instead of by image
generation: score numbers for the alley roller's rings and a dead seven-segment score display.

    python extras.py [art_dir]
"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "art")
FONT = "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"

# alley roller ring numbers: six cells in a row, red on cream
cells = ["10", "20", "30", "40", "50", "100"]
size = 256
im = Image.new("RGB", (size * len(cells), size), (222, 208, 170))
d = ImageDraw.Draw(im)
for i, t in enumerate(cells):
    f = ImageFont.truetype(FONT, 150 if len(t) < 3 else 108)
    box = d.textbbox((0, 0), t, font=f)
    x = i * size + (size - (box[2] - box[0])) / 2 - box[0]
    y = (size - (box[3] - box[1])) / 2 - box[1]
    d.text((x + 5, y + 5), t, font=f, fill=(40, 30, 60))
    d.text((x, y), t, font=f, fill=(170, 28, 24))
im.save(f"{out}/alley_numbers.png")

# an unlit red LED score display behind smoked plastic
w, h = 512, 160
im = Image.new("RGB", (w, h), (14, 6, 6))
d = ImageDraw.Draw(im)
seg = (46, 12, 12)
for k in range(4):
    x0 = 40 + k * 112
    cw, chh, t = 72, 100, 12
    y0 = 30
    for box in ((x0 + t, y0, x0 + cw - t, y0 + t), (x0 + t, y0 + chh // 2 - t // 2, x0 + cw - t, y0 + chh // 2 + t // 2),
                (x0 + t, y0 + chh - t, x0 + cw - t, y0 + chh), (x0, y0 + t, x0 + t, y0 + chh // 2 - 4),
                (x0, y0 + chh // 2 + 4, x0 + t, y0 + chh - t), (x0 + cw - t, y0 + t, x0 + cw, y0 + chh // 2 - 4),
                (x0 + cw - t, y0 + chh // 2 + 4, x0 + cw, y0 + chh - t)):
        d.rectangle(box, fill=seg)
im.save(f"{out}/score_display.png")
print("extras written")
