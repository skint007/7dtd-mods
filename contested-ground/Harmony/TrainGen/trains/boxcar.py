"""A 50 ft high-cube boxcar: steel sides on exterior posts, a 10 ft sliding door each side with a
corrugated face, improved corrugated ends, a low gable roof with seam caps, ladders and sill
steps at the corners, the hand brake high on the B end with a brake step under it, E couplers,
the air brake gear under the frame. The door is a panel of its own (panel 2), which a look may
paint off another car.

Real proportions (a 50 ft car: 15.9 m over the end sills, 3.25 m wide, 5.2 m to the roof),
riding on freight trucks 12.4 m apart.
"""
from trains import kit
from trains.kit import TrainBuilder, wall

L = 15.9            # over the end sills
W = 3.24            # over the side sheets (posts stand proud of this)
FLOOR = 1.02        # the body's bottom (side sill's bottom edge ~ 0.93)
EAVE = 5.0
RISE = 0.14
TRUCKS = 6.2        # truck centres at +-this
DOOR = 3.05         # door width
DOOR_H = 3.65
DOOR_X = 0.0        # the door's centre along the side
DOOR_Z0 = 1.12      # door opening's sill

VIEWS = ((-32, 9, 60), (148, 10, 60))
LOOK = ((-35, 12), (-90, 2), (145, 14), (0, 5), (180, 5), (-40, 50))


def side(b, s):
    """One side: the sheet, posts, side sill and top chord, the door and its track, ladder, steps."""
    with wall(b, s, W, L):
        # the sheet itself is the body box's face (built in build()); here what stands proud of it
        x_posts = []
        n = 6
        span_l = (-L / 2 + 0.35, DOOR_X - DOOR / 2 - 0.45)
        span_r = (DOOR_X + DOOR / 2 + 0.45, L / 2 - 0.35)
        for a, c in (span_l, span_r):
            for k in range(n):
                x_posts.append(a + (c - a) * k / (n - 1))
        for x in x_posts:
            # posts stop under the door track on the side the door slides open to
            kit.post(b, x, FLOOR + 0.08, EAVE - 0.08)
        # side sill: a deep flat strip along the bottom with a lip
        b.box((-L / 2, -0.06, FLOOR - 0.1), (L / 2, 0.0, FLOOR + 0.12), "paint")
        b.box((-L / 2, -0.085, FLOOR - 0.12), (L / 2, -0.06, FLOOR - 0.07), "paint")
        # top chord under the eave
        b.box((-L / 2, -0.07, EAVE - 0.12), (L / 2, 0.0, EAVE - 0.02), "paint")
        # door posts either side of the opening
        for x in (DOOR_X - DOOR / 2 - 0.12, DOOR_X + DOOR / 2 + 0.12):
            b.box((x - 0.08, -0.08, DOOR_Z0 - 0.05), (x + 0.08, 0.0, DOOR_Z0 + DOOR_H + 0.1), "paint")
        door(b)
        # tack boards, the placard holder, reflective strips along the sill
        kit.stencil_block(b, DOOR_X + DOOR / 2 + 0.6, DOOR_X + DOOR / 2 + 1.25, 1.55, 2.0)
        kit.stencil_block(b, -L / 2 + 0.6, -L / 2 + 1.1, 1.4, 1.75, mat="white")
        kit.reflectors(b, L, FLOOR + 0.0, n=9)
        # the ladder at the left end as you face the side, grab irons at the right
        lx = -L / 2 + 0.42
        kit.ladder(b, lx, FLOOR + 0.25, EAVE - 0.5, width=0.42, standoff=0.08)
        for z in (FLOOR + 0.2, FLOOR + 0.7):
            kit.grab_iron(b, L / 2 - 0.5, z, 0.46)
        kit.grab_iron(b, -L / 2 + 0.9, FLOOR + 0.5, 0.6, vertical=True)
        for x in (-L / 2 + 0.42, L / 2 - 0.42):
            kit.sill_step(b, x, FLOOR - 0.08)


def door(b):
    """The sliding door, proud of the side on its track: a corrugated face in panel 2, a frame
    round it, two locking bars with handles, the top track running back over the side it opens
    to, guides at its foot."""
    x0, x1 = DOOR_X - DOOR / 2, DOOR_X + DOOR / 2
    z0, z1 = DOOR_Z0, DOOR_Z0 + DOOR_H
    out = -0.11
    # the door slab
    b.box((x0, out, z0), (x1, -0.02, z1), "door")
    # its edge frame
    for xa, xb in ((x0, x0 + 0.07), (x1 - 0.07, x1)):
        b.box((xa, out - 0.03, z0), (xb, out, z1), "door")
    for za, zb in ((z0, z0 + 0.08), (z1 - 0.08, z1)):
        b.box((x0 + 0.07, out - 0.03, za), (x1 - 0.07, out, zb), "door")
    # corrugations: wide shallow bands across the face
    with b.at((0, out, 0)):
        kit.corrugations(b, x0 + 0.07, x1 - 0.07, z0 + 0.1, z1 - 0.12, 7, 0.04, "door")
    # locking bars: vertical rods with cams, a handle low on each
    for x in (x0 + 0.35, x1 - 0.35):
        kit.bar(b, [(x, out - 0.09, z0 - 0.05), (x, out - 0.09, z1 + 0.04)], 0.018, "frame")
        for z in (z0 + 0.05, z1 - 0.02):
            b.box((x - 0.05, out - 0.11, z - 0.04), (x + 0.05, out - 0.03, z + 0.04), "frame")
        kit.bar(b, [(x, out - 0.09, z0 + 1.15), (x - 0.04, out - 0.2, z0 + 1.15), (x - 0.04, out - 0.2, z0 + 0.6),
                    (x, out - 0.09, z0 + 0.55)], 0.014, "frame")
    # top track: from the far door post over the opening and on along the side it slides to
    tx0, tx1 = x0 - 0.3, x1 + DOOR + 0.25
    b.box((tx0, -0.2, z1 + 0.06), (tx1, 0.0, z1 + 0.16), "paint")
    b.box((tx0, -0.2, z1 + 0.0), (tx1, -0.17, z1 + 0.06), "paint")
    # bottom guides and the door stop past the open end
    for x in (x0 + 0.3, x1 - 0.3):
        b.box((x - 0.07, out - 0.02, z0 - 0.12), (x + 0.07, 0.0, z0 + 0.02), "frame")
    b.box((tx1 - 0.08, -0.22, z1 - 0.15), (tx1, 0.0, z1 + 0.06), "frame")


def end(b, e):
    """An end: corner posts, the improved corrugated sheet, the end sill with its coupler, the
    end ladder on the right, grab irons; on the B end the hand brake and its step."""
    with wall(b, e, W, L):
        hw = W / 2
        # corner posts (angles round the corners)
        for sx in (-1, 1):
            x = sx * (hw - 0.04)
            b.box((x - 0.07, -0.07, FLOOR - 0.1), (x + 0.07, 0.0, EAVE - 0.02), "paint")
        # the corrugations: three deep bands low, smaller ones up to the roof, as stamped ends are
        kit_bands = [(FLOOR + 0.2, FLOOR + 1.35, 2, 0.08), (FLOOR + 1.45, EAVE - 0.25, 5, 0.06)]
        for za, zb, n, d in kit_bands:
            kit.corrugations(b, -hw + 0.12, hw - 0.12, za, zb, n, d, "paint")
        # end sill: a heavy plate across under the sheet
        b.box((-hw - 0.02, -0.14, FLOOR - 0.28), (hw + 0.02, 0.0, FLOOR + 0.06), "under")
        # the coupler stands out past the end sill
        with b.at((0, -0.14, 0)):
            kit.coupler(b)
        # end ladder (rungs as grab irons) on the right, a corner grab
        for k in range(7):
            kit.grab_iron(b, hw - 0.42, FLOOR + 0.35 + 0.46 * k, 0.42, 0.1)
        kit.grab_iron(b, -hw + 0.35, FLOOR + 0.4, 0.4, 0.1)
        if e == "B":
            kit.brake_wheel(b, -hw + 0.75, EAVE - 1.35, standoff=0.24)
            # the brake step: a grating shelf under the wheel on two brackets
            kit.end_platform_grating(b, -hw + 0.2, -hw + 1.4, -0.42, -0.08, EAVE - 2.15, bars=8)
            for x in (-hw + 0.3, -hw + 1.3):
                kit.bar(b, [(x, -0.4, EAVE - 2.18), (x, -0.02, EAVE - 2.55)], 0.016, "frame", segs=6)
            # the chain from the housing down to the brake gear
            kit.bar(b, [(-hw + 0.75, -0.1, EAVE - 1.85), (-hw + 0.75, -0.1, FLOOR - 0.15)], 0.012, "frame", segs=5)


def build():
    b = TrainBuilder("cgTrainBoxcar")
    kit.materials(b, dict(title="Boxcar", rust=0.85, panels={"door": 2}))
    # the body: a box the sides and ends are built on (the floor's underside left open: the
    # underframe covers it)
    b.box((-W / 2, -L / 2, FLOOR), (W / 2, L / 2, EAVE), "paint", skip="T", mats={"D": "under"})
    kit.gable_roof(b, W, L, EAVE, RISE)
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        end(b, e)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    kit.underframe(b, L, trucks, W, deck_z=FLOOR)
    # colliders: the body, and the frame under it between the trucks
    b.collider((-W / 2 - 0.1, -L / 2, FLOOR - 0.12), (W / 2 + 0.1, L / 2, EAVE + RISE))
    b.collider((-0.3, -L / 2 - 0.7, 0.62), (0.3, L / 2 + 0.7, FLOOR))
    kit.describe(b, L, W + 0.2, EAVE + RISE, trucks, livery=dict(x=(0.35, L - 0.35), z=(FLOOR + 0.15, EAVE - 0.15)),
                 kind="boxcar", palette="boxcar", odd=1 << 1, deck=EAVE + RISE, wrecks=("tipped",), loot=True)
    return b
