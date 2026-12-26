"""Where each label sits on the lab props' label sheet (art/lab_labels.png, drawn by
artgen/lab_extras.py). Both sides read this, so a label moved here moves in the art and the UVs.

Rectangles are pixels on the sheet, (x0, y0, x1, y1) from its top-left corner. Each one has the
shape of the label it becomes on the model, so nothing is stretched.
"""
SHEET = (2048, 2048)

RECTS = {
    # ultra-low freezer: the control head across the top of the door (0.76 x 0.2 m)
    "ult_head_on": (0, 0, 912, 240),
    "ult_head_off": (0, 240, 912, 480),
    # the parts of ult_head_on that light up: the LCD window and the alarm lamp
    "ult_lcd_on": (470, 36, 760, 200),
    "ult_alarm_on": (804, 72, 860, 128),
    # its door label (0.36 x 0.24 m)
    "ult_label_4": (912, 0, 1344, 288),
    "ult_label": (912, 288, 1344, 576),
    # autoclave: the control panel beside the door (0.5 x 0.8 m) and the vessel plate (0.3 x 0.18 m)
    "clave_panel": (1344, 0, 1824, 768),
    "clave_plate": (0, 480, 400, 720),
    # biosafety cabinet: the strip over the sash (1.6 x 0.18 m)
    "bsc_strip": (0, 1296, 2048, 1526),
    # HEPA housing: the plate on the housing (0.5 x 0.3 m) and bank 3's tag (0.12 x 0.24 m)
    "hepa_plate": (400, 480, 900, 780),
    "hepa_tag": (912, 576, 1112, 976),
    # decon shower sign (0.4 x 0.3 m)
    "decon_sign": (1112, 768, 1512, 1068),
    # the chamber hatch: the stencil across its face (1.2 x 0.4 m)
    "hatch_stencil": (0, 780, 900, 1080),
    # a round gauge face and a HEPA filter's pleated face
    "gauge": (1512, 768, 1792, 1048),
    "filter": (1112, 1068, 1512, 1296),
    # a biohazard sticker on its own (square)
    "biohazard": (1792, 768, 2048, 1024),
}


def uv(name):
    """The (u0, v0, u1, v1) a Builder quad takes for a label (v runs up from the image's bottom)."""
    x0, y0, x1, y1 = RECTS[name]
    w, h = SHEET
    return (x0 / w, 1 - y1 / h, x1 / w, 1 - y0 / h)
