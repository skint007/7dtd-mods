"""Draw the licence plate the car bodies use (art/plate.png). Made up: no real state's design.

    uv run --with pillow python artgen/plate.py
"""
import os

from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.abspath(__file__))
W, H = 512, 256
img = Image.new("RGB", (W, H), (226, 222, 205))
d = ImageDraw.Draw(img)
d.rounded_rectangle((6, 6, W - 7, H - 7), radius=18, outline=(40, 52, 88), width=8)
d.rectangle((14, 14, W - 15, 58), fill=(40, 52, 88))


def font(size):
    for path in ("/usr/share/fonts/TTF/DejaVuSans-Bold.ttf", "/usr/share/fonts/dejavu/DejaVuSans-Bold.ttf",
                 "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


d.text((W / 2, 36), "NAVEZGANE", fill=(226, 222, 205), font=font(34), anchor="mm")
d.text((W / 2, 150), "4RK 719", fill=(40, 52, 88), font=font(100), anchor="mm")
d.text((W / 2, 226), "LAND OF THE LIVING", fill=(110, 40, 36), font=font(24), anchor="mm")
for x in (40, W - 40):
    d.ellipse((x - 9, 80 - 9, x + 9, 80 + 9), fill=(150, 150, 150), outline=(80, 80, 80))
img.save(os.path.join(here, "..", "art", "plate.png"))
print("wrote art/plate.png")
