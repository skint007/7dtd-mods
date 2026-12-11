"""DUST DEVIL RALLY: a mid-90s sit-down racing cabinet. A monitor cabinet (the upright builder)
with a seat pod bolted on the front. Two blocks long."""
from cgarcade.build import Builder

from . import upright

VIEWS = ((-40, 16), (140, 18))
CAB_Y = 0.53  # where the monitor cabinet stands


def build():
    c = upright.CABINETS["dustdevil"]
    b = Builder(c["name"])
    b.block = dict(dim=(1, 2, 2), title=c["title"], wear=c["wear"])
    with b.at(loc=(0, CAB_Y, 0)):
        upright.cabinet(b, c)
    b.material("pod_art", kind="print", image="dustdevil_side.png")
    b.material("mat", kind="rubber", color=(0.025, 0.025, 0.025))
    b.material("seat", kind="vinyl", color=(0.34, 0.03, 0.025), chips=0.6)
    b.material("pedal", kind="metal", rough=0.4, rust=0.5)

    hx = c["half"]
    y0, y1 = -0.95, CAB_Y - 0.30
    b.box((-hx + 0.02, y0, 0.0), (hx - 0.02, y1, 0.13), "body", skip="DB", mats={"T": "mat"}, texels={"T": 0.8})

    # low walls either side of the driver, with the art on the outside
    wall = [(y0, 0.0), (y1, 0.0), (y1, 0.78), (-0.22, 0.5), (y0, 0.4)]
    for sx in (1, -1):
        x0, x1 = (hx - 0.02, hx) if sx > 0 else (-hx, -hx + 0.02)
        outer, inner = ("R", "L") if sx > 0 else ("L", "R")
        b.extrude(wall, x0, x1, "tmold", cap_mat="pod_art", cap_art=True, caps=outer, skip_edges={0, 1}, cap_texel=1.3)
        b.extrude(wall, x0, x1, "inside", caps=inner, skip_edges=set(range(len(wall))), cap_texel=0.5)

    # seat on a steel pedestal
    b.box((-0.19, -0.8, 0.13), (0.19, -0.4, 0.34), "metal_black", skip="DT")
    b.rbox((-0.23, -0.84, 0.34), (0.23, -0.36, 0.45), 0.035, "seat")
    with b.at(loc=(0, -0.8, 0.43), rot=(13, 0, 0)):
        b.rbox((-0.23, -0.06, 0.0), (0.23, 0.05, 0.58), 0.04, "seat")
        b.rbox((-0.13, -0.05, 0.57), (0.13, 0.04, 0.74), 0.035, "seat")

    # pedals
    for x, tall in ((0.1, 0.16), (-0.06, 0.13)):
        with b.at(loc=(x, y1 - 0.14, 0.13), rot=(-55, 0, 0)):
            b.box((-0.035, 0, 0), (0.035, 0.012, tall), "pedal")

    b.collider((-hx, y0, 0.0), (hx, y1, 0.9))
    b.collider((-hx, y1, 0.0), (hx, 0.95, 1.86))
    return b
