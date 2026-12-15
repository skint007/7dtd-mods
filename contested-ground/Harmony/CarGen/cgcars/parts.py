"""The pieces that sit on or in a car's shell: mirrors, door handles, window seals, wipers,
plates, seats, the dash. Blender space (front toward -Y, the driver's side at +X)."""
import math

import numpy as np
from mathutils import Vector



def _seat(b, x, y, z, mat, frame, w=0.5, depth=0.5, back=0.5, recline=14, bench=False):
    """A car seat facing -y: cushion on a frame, a reclined back with a headrest."""
    cz = z
    b.box((x - w / 2 + 0.04, y - depth / 2 + 0.05, cz - 0.16), (x + w / 2 - 0.04, y + depth / 2 - 0.05, cz - 0.06), frame, skip="", texel=0.2)
    b.rbox((x - w / 2, y - depth / 2, cz - 0.07), (x + w / 2, y + depth / 2, cz + 0.06), 0.04, mat, segs=2, texel=0.4)
    with b.at(loc=(x, y + depth / 2 - 0.06, cz + 0.02), rot=(-recline, 0, 0)):
        b.rbox((-w / 2, -0.06, 0), (w / 2, 0.08, back), 0.045, mat, segs=2, texel=0.4)
        if not bench:
            b.rbox((-w * 0.28, -0.03, back + 0.04), (w * 0.28, 0.07, back + 0.17), 0.035, mat, segs=2, texel=0.3)
            for sx in (-0.08, 0.08):
                b.box((sx * w / 0.5 - 0.008, -0.0, back - 0.01), (sx * w / 0.5 + 0.008, 0.02, back + 0.05), frame, texel=0.3)


def chain_loops(edges):
    """Join (a, b) edges (hashable ends) into closed loops; open runs are returned too."""
    nxt = {}
    for a, b in edges:
        nxt.setdefault(a, []).append(b)
        nxt.setdefault(b, []).append(a)
    seen = set()
    loops = []
    for start in list(nxt):
        if start in seen:
            continue
        loop = [start]
        seen.add(start)
        cur = start
        while True:
            step = [n for n in nxt[cur] if n not in seen]
            if not step:
                break
            cur = step[0]
            seen.add(cur)
            loop.append(cur)
        closed = loop[0] in nxt[loop[-1]] and len(loop) > 2
        loops.append((loop, closed))
    return loops


def seals(b, loops, mat="rubber", radius=0.007):
    """A bead round each window opening. loops: [(points, closed)]."""
    for pts, closed in loops:
        if len(pts) < 3:
            continue
        b.tube([tuple(p) for p in pts], radius, mat, 4, closed=closed, caps=not closed, texel=0.15)


def mirror(b, at, normal, side, size=(0.2, 0.09, 0.125), mat="paint"):
    """A door mirror: a foot on the door at `at`, a rounded housing, the glass set in its back."""
    at, n = Vector(at), Vector(normal)
    out = Vector((side, 0, 0))
    c = at + out * (size[0] * 0.5 + 0.045) + Vector((0, 0.0, 0.04))
    foot = [at - n * 0.01, at + out * 0.03 + Vector((0, 0, 0.012)), c - out * (size[0] * 0.3) - Vector((0, 0, size[2] * 0.25))]
    b.tube([tuple(p) for p in foot], 0.02, "trim", 6, texel=0.3)
    lo = c - Vector((size[0] / 2, size[1] / 2, size[2] / 2))
    hi = c + Vector((size[0] / 2, size[1] / 2, size[2] / 2))
    b.rbox(tuple(lo), tuple(hi), 0.035, mat, segs=3, texel=0.6)
    # the glass, a rounded rectangle just proud of the back (+y)
    y = hi.y + 0.002
    gx, gz = size[0] / 2 - 0.022, size[2] / 2 - 0.02
    ring = []
    for cx, cz, a0 in ((gx - 0.02, -gz + 0.02, -90), (gx - 0.02, gz - 0.02, 0), (-gx + 0.02, gz - 0.02, 90), (-gx + 0.02, -gz + 0.02, 180)):
        for k in range(4):
            a = math.radians(a0 + 90 * k / 3)
            ring.append((c.x + cx + 0.02 * math.cos(a), y, c.z + cz + 0.02 * math.sin(a)))
    ring.reverse()
    b.face(ring, "chrome", texel=0.5)


def handle(b, at, normal, side, mat="chrome", length=0.17):
    """A pull handle on a door, lying along the car, over a dark recess."""
    at, n = Vector(at), Vector(normal)
    along = Vector((0, 1, 0))
    up = n.cross(along).normalized() * (1 if side > 0 else -1)
    if up.z < 0:
        up = -up
    cup = [at + along * (sy * length * 0.55) + up * (sz * 0.028) + n * 0.002 for sy, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    if (cup[1] - cup[0]).cross(cup[3] - cup[0]).dot(n) < 0:
        cup.reverse()
    b.face([tuple(p) for p in cup], "gap", texel=0.4)
    pts = [at + along * (-length / 2) + n * 0.006, at + along * (-length / 2 + 0.025) + n * 0.022,
           at + along * (length / 2 - 0.025) + n * 0.022, at + along * (length / 2) + n * 0.006]
    b.tube([tuple(p) for p in pts], 0.011, mat, 6, texel=0.6)


def wiper(b, pivot, tip, normal, mat="trim"):
    """An arm from the pivot to the middle of a blade lying along pivot -> tip."""
    pivot, tip, n = Vector(pivot), Vector(tip), Vector(normal).normalized()
    mid = (pivot + tip) / 2
    d = (tip - pivot)
    b.tube([tuple(pivot + n * 0.012), tuple(mid + n * 0.03)], 0.007, mat, 4, texel=0.15)
    a = pivot + d * 0.12 + n * 0.014
    c = tip + n * 0.014
    b.tube([tuple(a), tuple((a + c) / 2 + n * 0.006), tuple(c)], 0.008, mat, 4, texel=0.15)
    with b.at(loc=tuple(pivot + n * 0.006)):
        b.sphere(0.018, mat, segs=8, rings=4)


def exhaust(b, x, y_end, z, r=0.032, length=0.3):
    """A tail pipe ending at the back of the car: a chrome tip on a dark pipe."""
    b.tube([(x, y_end - length, z + 0.02), (x, y_end - 0.1, z)], r * 0.8, "under", 8, texel=0.2)
    with b.at(loc=(x, y_end - 0.1, z), rot=(-90, 0, 0)):
        b.lathe([(r * 0.85, 0.0), (r, 0.01), (r, 0.11), (r * 0.9, 0.115), (r * 0.82, 0.02)], "chrome", 10, hard=60, texel=0.4)


def fin(b, y, z, length=0.15, height=0.05, width=0.05, mat="trim_gloss"):
    """A shark-fin aerial on the roof, its tail at y: a low drop shape, half sunk into the roof."""
    with b.at(loc=(0.0, y - length / 2, z - 0.004), scale=(width / 0.2, length / 0.2, height / 0.1)):
        b.sphere(0.1, mat, segs=8, rings=6, texel=0.3)


def interior(b, spec, Y, xin, belt, zf):
    """Seats, dash, console and steering column. Returns the seats and steering wheel for meta."""
    cab0, cab1 = spec["cabin"]
    seats = []
    sh = spec.get("seat_h", 0.27)
    drv = None
    for sx, sx_along, kind in spec.get("seats", ()):
        sy = Y(sx_along)
        if kind == "bench":
            _seat(b, sx, sy, zf + sh, "seat", "frame", w=2 * xin - 0.1, bench=True, back=0.5, recline=20)
        else:
            _seat(b, sx, sy, zf + sh, "seat", "frame", w=0.5, back=0.56, recline=18)
        seats.append((sx, sy, zf + sh, kind))
        if drv is None:
            drv = sx
    drv = 0.38 if drv is None else drv
    d0 = Y(cab0)
    # the dash: a shelf under the windshield (dash_depth back from the cabin's front: shallower in
    # a short cab, so it stays ahead of the steering wheel), a cowl over the instruments, a centre stack
    top = belt + 0.02
    dd = d0 + spec.get("dash_depth", 0.5)
    b.rbox((-xin, d0 - 0.02, top - 0.28), (xin, dd, top), 0.05, "dash", segs=2, texel=0.4)
    b.rbox((drv - 0.2, dd - 0.14, top - 0.03), (drv + 0.2, dd + 0.06, top + 0.06), 0.04, "dash", segs=2, texel=0.4)
    b.rbox((-0.14, dd - 0.1, zf + 0.05), (0.14, dd + 0.1, top - 0.05), 0.03, "dash", segs=2, texel=0.4)
    # the console between the front seats
    first = seats[0][1] if seats else d0 + 1.0
    b.rbox((-0.11, dd, zf), (0.11, first + 0.25, zf + 0.28), 0.03, "dash", segs=2, texel=0.3)
    steer = (drv, d0 + spec.get("steer_reach", 0.72), top + spec.get("steer_up", 0.0))
    b.tube([(drv, dd - 0.1, top - 0.1), steer], 0.03, "dash", 6)
    return seats, steer
