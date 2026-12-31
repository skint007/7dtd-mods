"""What every train car is built from: the builder, the shared materials, and the small parts
(couplers, ladders, grab irons, sill steps, brake wheels, hand rails) that all cars carry.

Blender space, metres. The origin is on the top of the rails, in the middle of the car. The car
runs along y with its A end toward -y (the B end, where the hand brake is, toward +y); +z is up.
Rails are GAUGE apart (centre to centre): wider than a real track's 1.435 m, because the game's
tracks are built from blocks and the narrowest pair of rails a 1 m grid gives is 1.8 m apart
(the fort's track: a 0.2 rail on the west edge of one cell and the east edge of the next). The
trucks are their own model (truck.py); a car only says where their centres are.

`wall(b, side)` gives a frame on one face of the car in which a part is built the way the arcade
machines are: local x runs along the face (to the right as you look at it), z up, -y straight out
of it, the origin on the face at rail height. Sides: "R" (+x), "L" (-x), "A" (-y end), "B" (+y end).
"""
import math
from contextlib import contextmanager

from cgarcade.build import Builder

GAUGE = 1.8
COUPLER_Z = 0.87         # coupler centre line above the rail (34.5 in)
WHEEL_R = 0.42           # freight wheel (33 in), what truck.py builds
SILL_STEP_Z = 0.42       # bottom of a sill step above the rail


class TrainBuilder(Builder):
    """The arcade builder plus what the car shader needs: a panel number per face (0 = not
    painted; 1 = the body; 2.. = parts that may come off another car in another paint) and a
    window number per glass face. `car` describes the car for make.py (see there)."""

    def __init__(self, name):
        super().__init__(name)
        self.panel_of = {"paint": 1}
        self.window_layer = self.bm.faces.layers.int.new("window")
        self.window = 0  # faces built while this is set are that window
        self.car = {}

    def face(self, pts, mat, art=None, smooth=False, texel=1.0):
        f = super().face(pts, mat, art, smooth, texel)
        if self.window:
            f[self.window_layer] = self.window
        return f

    def finish(self):
        layer = self.bm.faces.layers.int.new("panel")
        for f in self.bm.faces:
            f[layer] = self.panel_of.get(self.slots[f.material_index], 0)
        return super().finish()

    @contextmanager
    def glass(self, number):
        """Faces built inside are window `number` (1-based; the look may break it)."""
        was = self.window
        self.window = number
        try:
            yield
        finally:
            self.window = was


def materials(b, spec):
    """The materials every car shares. spec: rust (how far the body's paint is gone at worst),
    wear (scales everything), and the paint panels the car has beyond the body."""
    wear = spec.get("wear", 1.0)
    b.block = dict(title=spec["title"], wear=wear)

    def mat(key, **kw):
        b.material(key, live=True, **kw)

    rust = spec.get("rust", 0.8)
    # the body: one paint the look chooses, a livery on its sides
    mat("paint", kind="paint_metal", color=(0.74, 0.74, 0.74), rough=0.4, paint=True, bump="wrinkle", chips=0.55,
        scratch=0.35, rust=rust, edge_width=0.03)
    for key, n in spec.get("panels", {}).items():
        mat(key, kind="paint_metal", color=(0.74, 0.74, 0.74), rough=0.4, paint=True, bump="wrinkle", chips=0.55,
            scratch=0.35, rust=rust, edge_width=0.03)
        b.panel_of[key] = n
    # underframe, trucks, couplers: black paint gone brown, rust in every crease
    mat("under", kind="paint_metal", color=(0.06, 0.045, 0.035), rough=0.8, rust=1.45, chips=0.5)
    mat("frame", kind="paint_metal", color=(0.06, 0.045, 0.035), rough=0.8, rust=1.45, chips=0.5)  # small, gone far off
    mat("steel", kind="metal", color=(0.26, 0.24, 0.22), rough=0.6, rust=1.4)             # worn bare steel
    mat("grab", kind="paint_metal", color=(0.6, 0.5, 0.08), rough=0.5, rust=0.9, chips=0.6)  # safety appliances
    mat("white", kind="paint_metal", color=(0.78, 0.78, 0.74), rough=0.5, rust=0.6, chips=0.6)
    mat("hose", kind="rubber", color=(0.025, 0.025, 0.025), rough=0.8)
    mat("gap", kind="paint_metal", color=(0.02, 0.019, 0.018), rough=0.9, rust=0.3)       # seams and shadows
    mat("wood", kind="wood", wood=((0.36, 0.3, 0.22), (0.2, 0.16, 0.11)), grain="y", rough=0.8, scratch=0.4,
        under=(0.3, 0.27, 0.22))
    mat("lens_red", kind="plexi", color=(0.34, 0.025, 0.02), rough=0.12)
    mat("reflect", kind="plexi", color=(0.75, 0.62, 0.15), rough=0.2)                      # reflective tape
    for k, v in spec.get("extra", {}).items():
        mat(k, **v)


@contextmanager
def wall(b, side, W, L, at=0.0):
    """A frame on a face of the car (see the module's docstring). `at` slides the origin along the
    face (local x)."""
    if side == "R":
        loc, rot = (W / 2, 0, 0), (0, 0, 90)
    elif side == "L":
        loc, rot = (-W / 2, 0, 0), (0, 0, -90)
    elif side == "A":
        loc, rot = (0, -L / 2, 0), (0, 0, 0)
    elif side == "B":
        loc, rot = (0, L / 2, 0), (0, 0, 180)
    else:
        raise ValueError(side)
    with b.at(loc, rot):
        with b.at((at, 0, 0)):
            yield


def bar(b, pts, r, mat="grab", segs=8):
    """A round bar along a polyline in the current frame."""
    b.tube(pts, r, mat, segs=segs)


def grab_iron(b, x, z, length=0.46, standoff=0.065, r=0.0125, mat="grab", vertical=False):
    """A grab iron on a face: a bar `length` long standing `standoff` off it, bent back into it at
    both ends, centred on (x, z)."""
    h = length / 2
    if vertical:
        pts = [(x, 0.0, z - h), (x, -standoff, z - h + 0.03), (x, -standoff, z + h - 0.03), (x, 0.0, z + h)]
    else:
        pts = [(x - h, 0.0, z), (x - h + 0.03, -standoff, z), (x + h - 0.03, -standoff, z), (x + h, 0.0, z)]
    bar(b, pts, r, mat)


def ladder(b, x, z0, z1, width=0.46, standoff=0.07, pitch=0.46, mat="grab", stiles=True):
    """A ladder on a face, rungs from z0 to z1 centred on x: flat stiles bolted to the face (or
    no stiles: rungs as grab irons, as on the ends of many cars)."""
    n = max(2, int(round((z1 - z0) / pitch)) + 1)
    step = (z1 - z0) / (n - 1)
    h = width / 2
    if stiles:
        for sx in (x - h, x + h):
            b.box((sx - 0.025, -standoff - 0.012, z0 - 0.1), (sx + 0.025, -standoff + 0.012, z1 + 0.06), mat)
            for z in (z0 - 0.05, z1):  # the stile's feet bolted to the face
                b.box((sx - 0.025, -standoff, z - 0.02), (sx + 0.025, 0.0, z + 0.02), mat)
        for k in range(n):
            z = z0 + step * k
            bar(b, [(x - h, -standoff, z), (x + h, -standoff, z)], 0.0125, mat, segs=6)
    else:
        for k in range(n):
            grab_iron(b, x, z0 + step * k, width, standoff, mat=mat)


def sill_step(b, x, z_top, width=0.38, drop=0.42, depth=0.16, mat="grab"):
    """A stirrup step hanging under a sill at x: two flat legs down from z_top, a tread of round bar."""
    z = z_top - drop
    h = width / 2
    for sx in (x - h, x + h):
        b.box((sx - 0.02, -depth - 0.01, z), (sx + 0.02, -depth + 0.012, z_top), mat)
    bar(b, [(x - h, -depth, z + 0.015), (x + h, -depth, z + 0.015)], 0.014, mat, segs=6)
    bar(b, [(x - h, -depth + 0.07, z + 0.015), (x + h, -depth + 0.07, z + 0.015)], 0.014, mat, segs=6)
    b.box((x - h, -depth, z_top - 0.05), (x + h, 0.0, z_top), mat, skip="T")  # bracket under the sill


def coupler(b, reach=0.62, z=COUPLER_Z, mat="under"):
    """An E-type coupler with its draft gear, in an end's frame (-y outward from the end sill at
    y = 0): the striker casting on the sill, the shank out of it, the knuckle head with its jaw
    open to the car's right (+x local), the uncoupling lever across the sill, the air hose."""
    # striker and the coupler carrier under the shank
    b.box((-0.25, -0.06, z - 0.24), (0.25, 0.0, z + 0.2), mat)
    b.box((-0.16, -0.12, z - 0.17), (0.16, -0.06, -0.06 + z - 0.06 + 0.02), mat)
    # the shank
    b.box((-0.085, -reach + 0.2, z - 0.07), (0.085, -0.06, z + 0.07), mat)
    hy = -reach
    # the head: a block with a guard arm on the left and the knuckle curled to the right
    b.box((-0.2, hy, z - 0.2), (0.04, hy + 0.22, z + 0.2), mat)
    b.box((-0.25, hy - 0.04, z - 0.16), (-0.12, hy + 0.08, z + 0.16), mat)  # guard arm
    with b.at((0.1, hy + 0.1, z - 0.18)):
        b.cyl(0.12, 0.36, mat, segs=12)                                     # the knuckle
    with b.at((0.1, hy + 0.1, z + 0.18)):
        b.cyl(0.03, 0.06, mat, segs=8)                                      # knuckle pin
    # uncoupling lever: from the car's left corner across to the lift pin over the head
    bar(b, [(-1.25, -0.08, z + 0.32), (-0.3, -0.08, z + 0.32), (-0.08, hy + 0.16, z + 0.24)], 0.014, "frame", segs=6)
    b.box((-1.3, -0.05, z + 0.28), (-1.22, 0.0, z + 0.36), "frame")
    # the air hose hanging from under the sill to its glad hand, off to the car's left
    bar(b, [(-0.42, -0.05, z - 0.05), (-0.44, -0.14, z - 0.3), (-0.42, -0.3, z - 0.42), (-0.36, -0.42, z - 0.36)],
        0.028, "hose", segs=8)
    b.box((-0.4, -0.48, z - 0.4), (-0.31, -0.4, z - 0.32), "frame")


def brake_wheel(b, x, z, r=0.28, standoff=0.2, mat="frame"):
    """A hand brake wheel on an end, its housing behind it on the face."""
    b.box((x - 0.18, -0.12, z - 0.5), (x + 0.18, 0.0, z + 0.16), mat)  # the housing
    with b.at((x, -standoff, z), rot=(90, 0, 0)):
        rim = [(r - 0.022, -0.016), (r, -0.006), (r, 0.006), (r - 0.022, 0.016)]
        b.lathe(rim + [(r - 0.022, -0.016)], mat, segs=24, hard=60)
        for k in range(3):  # three spokes and a hub
            a = math.radians(90 + 120 * k)
            bar(b, [(0, 0, 0), (math.cos(a) * (r - 0.015), math.sin(a) * (r - 0.015), 0.01)], 0.012, mat, segs=6)
        b.cyl(0.05, 0.06, mat, segs=10)
    b.box((x - 0.03, -standoff, z - 0.03), (x + 0.03, -0.12, z + 0.03), mat)  # the shaft


def hand_rail(b, pts, posts=(), r=0.02, mat="grab", post_to=None):
    """A pipe rail along pts with posts down from the listed points to height post_to."""
    bar(b, pts, r, mat)
    for p in posts:
        bar(b, [p, (p[0], p[1], post_to)], r, mat)


def end_platform_grating(b, x0, x1, y0, y1, z, mat="frame", bars=12):
    """A strip of open grating: a frame and bars across (a crossover or end platform)."""
    t = 0.035
    b.box((x0, y0, z - t), (x1, y0 + 0.04, z), mat)
    b.box((x0, y1 - 0.04, z - t), (x1, y1, z), mat)
    b.box((x0, y0, z - t), (x0 + 0.04, y1, z), mat)
    b.box((x1 - 0.04, y0, z - t), (x1, y1, z), mat)
    for k in range(1, bars):
        x = x0 + (x1 - x0) * k / bars
        b.box((x - 0.01, y0, z - t), (x + 0.01, y1, z - 0.004), mat)


def stencil_block(b, x0, x1, z0, z1, mat="white"):
    """A raised white panel (the load limit board, a placard holder)."""
    b.box((x0, -0.01, z0), (x1, 0.0, z1), mat, skip="B")


def side_sill(b, W, L, z0, z1, depth=0.12, mat="paint"):
    """The side sills under the body's sides, the full length, a little proud of them."""
    for sx in (-1, 1):
        x0, x1 = (W / 2 - 0.02, W / 2 + depth - 0.1) if sx > 0 else (-W / 2 - depth + 0.1, -W / 2 + 0.02)
        b.box((x0, -L / 2, z0), (x1, L / 2, z1), mat)


def corrugations(b, x0, x1, z0, z1, n, depth, mat, axis="z", proud=0.0):
    """Stamped ribs across a face (local frame, face at y = 0, -y out): n raised ribs with sloped
    sides, along x (axis="z": ribs are horizontal bands stacked in z) or along z (axis="x")."""
    if axis == "z":
        pitch = (z1 - z0) / n
        for k in range(n):
            a, c = z0 + pitch * (k + 0.2), z0 + pitch * (k + 0.8)
            m1, m2 = a + pitch * 0.12, c - pitch * 0.12
            # extruded along x; the (y, z) outline counter-clockwise seen from +x, its first edge
            # (against the face) left out
            b.extrude([(0.0, a), (0.0, c), (-depth - proud, m2), (-depth - proud, m1)], x0, x1, mat, skip_edges=(0,))
    else:
        pitch = (x1 - x0) / n
        for k in range(n):
            a, c = x0 + pitch * (k + 0.2), x0 + pitch * (k + 0.8)
            m1, m2 = a + pitch * 0.12, c - pitch * 0.12
            _prism_xy(b, [(a, 0.0), (m1, -depth - proud), (m2, -depth - proud), (c, 0.0)], z0, z1, mat)


def _prism_xy(b, pts, z0, z1, mat):
    """A prism standing up z from z0 to z1 over an (x, y) outline, counter-clockwise from above."""
    n = len(pts)
    b.face([(x, y, z1) for x, y in pts], mat)
    b.face([(x, y, z0) for x, y in reversed(pts)], mat)
    for i in range(n):
        (xa, ya), (xb, yb) = pts[i], pts[(i + 1) % n]
        b.face([(xa, ya, z0), (xb, yb, z0), (xb, yb, z1), (xa, ya, z1)], mat)


def prism(b, pts, z0, z1, mat):
    """Public form of _prism_xy: an (x, y) outline (counter-clockwise from above) stood up z0..z1."""
    _prism_xy(b, pts, z0, z1, mat)


def describe(b, L, W, H, trucks, livery=None, kind="box", palette="freight", odd=None, windows=0, deck=None,
             wrecks=("tipped",), loot=False, title=None):
    """What make.py writes beside the bake (<name>.train.json) and the bundle reads: the car's size,
    the trucks' centres along y and which truck model, the livery's rectangle on the sides
    (x = metres back from the A end's coupler face, z = height above the rail) and kind, the
    paint palette, which panels may be another paint (a bit per panel number - 1), windows,
    the top of a walkable deck, the wrecked versions to make and whether it holds loot."""
    b.car = dict(L=L, W=W, H=H, trucks=trucks, livery=livery, livery_kind=kind if livery else "", palette=palette,
                 odd_ok=odd or 0, windows=windows, deck=deck, wrecks=list(wrecks), loot=loot)


def post(b, x, z0, z1, face=0.09, base=0.17, depth=0.065, mat="paint"):
    """An exterior post (a hat section) up a face at x, from z0 to z1."""
    _prism_xy(b, [(x - base / 2, 0.0), (x - face / 2, -depth), (x + face / 2, -depth), (x + base / 2, 0.0)], z0, z1, mat)


def gable_roof(b, W, L, z_eave, rise, over=0.05, rib_pitch=1.2, rib=0.025, mat="paint", ends=True):
    """A low gable roof over the whole body: two sloped sheets meeting at the ridge, an overhang all
    round with a fascia, raised seam caps across it every rib_pitch."""
    hw = W / 2 + over
    hl = L / 2 + over
    zr = z_eave + rise
    t = 0.04  # the fascia's depth below the eave
    # the two sheets (counter-clockwise from above-outside)
    b.face([(-hw, -hl, z_eave), (0, -hl, zr), (0, hl, zr), (-hw, hl, z_eave)], mat)
    b.face([(0, -hl, zr), (hw, -hl, z_eave), (hw, hl, z_eave), (0, hl, zr)], mat)
    # fascia round the edge and the underside of the overhang
    for sx in (-1, 1):
        x = sx * hw
        if sx > 0:
            b.face([(x, -hl, z_eave - t), (x, hl, z_eave - t), (x, hl, z_eave), (x, -hl, z_eave)], mat)
            b.face([(W / 2, -hl, z_eave - t), (W / 2, hl, z_eave - t), (x, hl, z_eave - t), (x, -hl, z_eave - t)][::-1], mat)
        else:
            b.face([(x, hl, z_eave - t), (x, -hl, z_eave - t), (x, -hl, z_eave), (x, hl, z_eave)], mat)
            b.face([(x, -hl, z_eave - t), (x, hl, z_eave - t), (-W / 2, hl, z_eave - t), (-W / 2, -hl, z_eave - t)][::-1], mat)
    if ends:
        for sy in (-1, 1):
            y = sy * hl
            pts = [(-hw, y, z_eave - t), (hw, y, z_eave - t), (hw, y, z_eave), (0, y, zr), (-hw, y, z_eave)]
            if sy > 0:
                pts.reverse()
            b.face(pts, mat)
            under = [(-hw, y, z_eave - t), (-hw, sy * L / 2, z_eave - t), (hw, sy * L / 2, z_eave - t), (hw, y, z_eave - t)]
            b.face(under if sy > 0 else under[::-1], mat)
    # seam caps across the roof
    n = int(L // rib_pitch)
    for k in range(1, n + 1):
        y = -L / 2 + L * k / (n + 1)
        for sx in (-1, 1):
            a = (sx * hw, z_eave)
            c = (0.0, zr)
            # a thin ridge over the seam: a triangular bar along the slope
            p0 = (a[0], y - rib, a[1] + 0.002)
            p1 = (a[0], y + rib, a[1] + 0.002)
            q0 = (c[0], y - rib, c[1] + 0.002)
            q1 = (c[0], y + rib, c[1] + 0.002)
            m0 = (a[0], y, a[1] + rib * 1.2)
            m1 = (c[0], y, c[1] + rib * 1.2)
            if sx > 0:
                b.face([q0, p0, m0, m1], mat)
                b.face([m1, m0, p1, q1], mat)
            else:
                b.face([p0, q0, m1, m0], mat)
                b.face([m0, m1, q1, p1], mat)


def underframe(b, L, trucks, W, sill_z=(0.6, 0.98), centre_w=0.56, deck_z=1.0, mat="under"):
    """What hangs under a car body: the centre sill the full length, a body bolster over each truck
    (sitting on its centre plate), crossbearers between, and the air brake gear on one side (the
    reservoir, the control valve, the brake cylinder and its rods)."""
    z0, z1 = sill_z
    # the centre sill, raised over each truck to clear its bolster (the body bolster sits on the centre plate)
    cuts = sorted(t[0] for t in trucks)
    ys = [-L / 2]
    for y in cuts:
        ys += [y - 0.3, y + 0.3]
    ys.append(L / 2)
    for k in range(0, len(ys) - 1):
        lo_z = z0 if k % 2 == 0 else 0.86
        b.box((-centre_w / 2, ys[k], lo_z), (centre_w / 2, ys[k + 1], z1), mat)
    for y, _ in trucks:
        # bolster: deep in the middle, tapering out to the side sills
        prof = [(-W / 2 + 0.05, deck_z - 0.02), (-centre_w / 2, 0.86), (centre_w / 2, 0.86), (W / 2 - 0.05, deck_z - 0.02),
                (W / 2 - 0.05, deck_z), (-W / 2 + 0.05, deck_z)]
        with b.at((0, y, 0), rot=(0, 0, 90)):
            # turned: the extrude runs along y; the outline is drawn across the car (x) and up
            b.extrude([(-p[0], p[1]) for p in prof][::-1], -0.22, 0.22, mat)
        with b.at((0, y, 0.86)):
            b.cyl(0.2, 0.1, "frame", segs=16)  # the body's centre bowl
    ys = sorted(t[0] for t in trucks)
    if len(ys) == 2:
        for f in (0.33, 0.66):
            y = ys[0] + (ys[1] - ys[0]) * f
            b.box((-W / 2 + 0.08, y - 0.1, deck_z - 0.22), (W / 2 - 0.08, y + 0.1, deck_z), "frame")
        # air brake gear off the centre sill on the car's left (-x)
        ym = (ys[0] + ys[1]) / 2
        with b.at((-0.75, ym + 1.6, 0.78), rot=(90, 0, 0)):
            b.cyl(0.23, 1.5, mat, segs=18)                                 # the reservoir
        b.box((-0.62, ym - 0.6, 0.6), (-0.3, ym - 0.2, 0.95), mat)          # the control valve
        with b.at((-0.62, ym - 1.4, 0.8), rot=(90, 0, 0)):
            b.cyl(0.17, 0.45, mat, segs=16)                                  # the brake cylinder
        bar(b, [(-0.4, ys[0] + 1.1, 0.72), (-0.4, ym - 1.6, 0.72)], 0.02, "frame", segs=6)
        bar(b, [(0.4, ym + 0.4, 0.72), (0.4, ys[1] - 1.1, 0.72)], 0.02, "frame", segs=6)
        bar(b, [(-0.3, ym - 1.0, 0.65), (0.3, ym - 1.0, 0.65), (0.4, ym + 0.4, 0.72)], 0.02, "frame", segs=6)
        bar(b, [(-0.3, ys[0] + 1.6, 0.94), (-0.3, ys[1] - 1.6, 0.94)], 0.016, "frame", segs=6)  # train line


def reflectors(b, L, z, n=8, size=(0.1, 0.45), mat="reflect"):
    """Reflective strips along a side, as in a face frame (x along the side)."""
    for k in range(n):
        x = -L / 2 + 0.6 + (L - 1.2) * k / (n - 1)
        b.box((x - size[1] / 2, -0.006, z), (x + size[1] / 2, 0.0, z + size[0]), mat, skip="B")
