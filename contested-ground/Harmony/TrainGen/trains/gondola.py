"""A 52 ft 6 in mill gondola: an open steel box on a centre sill, the sides stiffened by pressed
hat-section posts outside and a heavy top chord, fixed ends with their own posts, rungs and sill
steps at the corners, the hand brake on the B end over a brake step, E couplers, the air brake
gear under the frame. Open on top: the inside of the sides and ends, the floor and the top chord
are built facing in, in a rusted, scraped interior finish of their own (not the body paint, so
the livery stays off them), with a little scrap left in it: two bent beams, a plate leaning on a
side and a heap of offcuts in the A end's left corner.

Real proportions (a 52 ft 6 in car: 16.0 m inside, 16.3 m over the end sills, 3.0 m over the
side sheets and 3.2 m over the posts and top chord, the floor 1.12 m and the top chord 2.55 m
above the rail), riding on freight trucks 12.1 m apart.
"""
import math
import random

from trains import kit
from trains.kit import TrainBuilder, wall

L = 16.3            # over the end sills
SILL_D = 0.14       # the end sill stands this far proud of the end sheet
HI = L / 2 - SILL_D  # the end sheet's outer face (y)
W = 3.0             # over the side sheets
T = 0.012           # sheet thickness
XI = W / 2 - T      # the side sheet's inner face (x)
YI = HI - T         # the end sheet's inner face (y)
SIDE_BOT = 0.88     # the side sheet's (and side sill's) bottom edge
SILL_TOP = 1.0      # the side sill's top: the posts stand on it
FLOOR_BOT = 1.02    # the floor plate's underside: the bolsters' tops
FLOOR = 1.12        # the floor's top inside: the deck
CHORD = (2.41, 2.55)  # the top chord, bottom and top
CHORD_OUT = 0.1     # how far the top chord stands out of the side sheet
POST_D = 0.085      # how far the posts stand out
TRUCKS = 6.05       # truck centres at +-this
N_PANELS = 14       # panels along a side between the corner posts

VIEWS = ((-32, 16, 60), (148, 22, 60))
LOOK = ((-35, 14), (-90, 2), (145, 16), (0, 5), (180, 5), (-30, 55))

POST_X = [-(HI - 0.04) + 2 * (HI - 0.04) * k / N_PANELS for k in range(1, N_PANELS)]
END_POSTS = (-1.1, -0.45, 0.45, 1.1)


def along_y(b, prof, y0, y1, mat, caps="LR"):
    """Extrude an (x, z) outline (counter-clockwise as drawn, x right, z up) along world y."""
    with b.at((0, 0, 0), rot=(0, 0, 90)):
        b.extrude([(-x, z) for x, z in prof][::-1], y0, y1, mat, caps=caps)


def along_x(b, prof, x0, x1, mat, caps="LR"):
    """Extrude a (y, z) outline (counter-clockwise as drawn, y right, z up) along world x."""
    b.extrude(prof, x0, x1, mat, caps=caps)


def mirror_x(prof):
    return [(-x, z) for x, z in prof][::-1]


def body(b):
    """The open box: side and end sheets (paint outside, interior finish inside), the floor, the
    top chord round the top."""
    for sx in (-1, 1):
        x0, x1 = (XI, W / 2) if sx > 0 else (-W / 2, -XI)
        out, inn = ("R", "L") if sx > 0 else ("L", "R")
        b.box((x0, -HI, SIDE_BOT), (x1, HI, CHORD[0]), "paint", skip="TFB", mats={inn: "inside", "D": "under"})
    for sy in (-1, 1):
        y0, y1 = (YI, HI) if sy > 0 else (-HI, -YI)
        out, inn = ("B", "F") if sy > 0 else ("F", "B")
        b.box((-XI, y0, FLOOR - 0.02), (XI, y1, CHORD[0]), "paint", skip="TDLR", mats={inn: "inside"})
    # the floor plate: its top is the deck; its underside dark under the frame
    b.box((-XI, -YI, FLOOR_BOT), (XI, YI, FLOOR), "inside", skip="LRFB", mats={"D": "under"})
    # welded seams across the floor plates and a rubbing strip along the foot of each side
    for k in range(1, 8):
        y = -YI + 2 * YI * k / 8
        b.box((-XI, y - 0.02, FLOOR), (XI, y + 0.02, FLOOR + 0.006), "steel", skip="DLR")
    for sx in (-1, 1):
        xa, xb = (XI - 0.06, XI) if sx > 0 else (-XI, -XI + 0.06)
        b.box((xa, -YI, FLOOR), (xb, YI, FLOOR + 0.05), "inside", skip="DFB" + ("R" if sx > 0 else "L"))
    # the posts' welds show through inside as seams up the sheets
    for sx in (-1, 1):
        for y in POST_X:
            xa, xb = (XI - 0.005, XI) if sx > 0 else (-XI, -XI + 0.005)
            b.box((xa, y - 0.015, FLOOR + 0.05), (xb, y + 0.015, CHORD[0] - 0.03), "steel",
                  skip="TD" + ("R" if sx > 0 else "L"))
    for x in END_POSTS:
        for sy in (-1, 1):
            ya, yb = (YI - 0.005, YI) if sy > 0 else (-YI, -YI + 0.005)
            b.box((x - 0.015, ya, FLOOR), (x + 0.015, yb, CHORD[0] - 0.03), "steel", skip="TD" + ("B" if sy > 0 else "F"))
    # lading tie-down anchors along the inside of each side just above the floor
    for sx in (-1, 1):
        for k in range(8):
            y = -YI + 1.0 + (2 * YI - 2.0) * k / 7
            xa, xb = (XI - 0.11, XI - 0.06) if sx > 0 else (-XI + 0.06, -XI + 0.11)
            b.box((xa, y - 0.07, FLOOR + 0.02), (xb, y + 0.07, FLOOR + 0.1), "steel", skip="D")
    # the top chord: a heavy rounded section along each side and across each end
    c0, c1 = CHORD
    cr = W / 2 + CHORD_OUT
    side = [(XI - 0.03, c0), (cr, c0), (cr, c1 - 0.035), (cr - 0.03, c1), (XI - 0.005, c1), (XI - 0.03, c1 - 0.025)]
    ye = HI + POST_D + 0.005   # the end chord covers the end posts' tops
    yi = YI - 0.03
    for sx in (-1, 1):
        along_y(b, side if sx > 0 else mirror_x(side), -yi, yi, "paint", caps="")
    end_prof = [(yi, c0), (ye, c0), (ye, c1 - 0.035), (ye - 0.03, c1), (yi + 0.025, c1), (yi, c1 - 0.025)]
    for sy in (-1, 1):
        prof = end_prof if sy > 0 else [(-y, z) for y, z in end_prof][::-1]
        along_x(b, prof, -cr, cr, "paint")


def side(b, s):
    """One side's outside: the side sill, posts, corner posts, rungs, sill steps, reflectors and
    a placard holder."""
    with wall(b, s, W, L):
        # side sill: a flat strip along the foot of the sheet with a lip
        b.box((-HI, -0.07, SIDE_BOT), (HI, 0.0, SILL_TOP), "paint", skip="LR")
        b.box((-HI, -0.09, SIDE_BOT), (HI, -0.07, SIDE_BOT + 0.035), "paint", skip="LR")
        for x in POST_X:
            kit.post(b, x, SILL_TOP, CHORD[0], face=0.08, base=0.16, depth=POST_D)
        # corner posts: an angle round each corner, the end's leg built in end()
        for sx in (-1, 1):
            xa, xb = (HI - 0.16, HI + POST_D + 0.005) if sx > 0 else (-HI - POST_D - 0.005, -HI + 0.16)
            b.box((xa, -POST_D - 0.005, SIDE_BOT), (xb, 0.0, CHORD[0]), "paint", skip="T")
        # rungs at both ends, a sill step under each
        for sx in (-1, 1):
            x = sx * (HI - 0.5)
            for z in (FLOOR + 0.12, FLOOR + 0.57, FLOOR + 1.02):
                kit.grab_iron(b, x, z, 0.4, 0.15)
            kit.sill_step(b, sx * (HI - 0.38), SIDE_BOT + 0.02, width=0.36)
        # reflective strips on the side sill, between the posts' feet
        with b.at((0, -0.07, 0)):
            for k in range(2, N_PANELS - 1, 2):
                x = (POST_X[k - 1] + POST_X[k]) / 2
                b.box((x - 0.22, -0.006, SIDE_BOT + 0.04), (x + 0.22, 0.0, SILL_TOP - 0.01), "reflect", skip="B")
        # placard holder low in the second panel from the right
        xa, xb = POST_X[-2] + 0.15, POST_X[-1] - 0.15
        kit.stencil_block(b, xa, xb, SILL_TOP + 0.06, SILL_TOP + 0.36)
        b.box((xa, -0.025, SILL_TOP + 0.33), (xb, 0.0, SILL_TOP + 0.36), "frame", skip="B")  # its clip bar


def end(b, e):
    """An end: the end sill with its coupler, the end sheet's posts and corner legs, rungs on the
    right, a corner grab on the left; on the B end the hand brake over a brake step."""
    with wall(b, e, W, L):
        hw = W / 2
        # the end sill, from the sill face back under the end sheet
        b.box((-hw - CHORD_OUT, 0.0, 0.74), (hw + CHORD_OUT, SILL_D + 0.02, FLOOR), "under")
        b.box((-hw - CHORD_OUT, -0.02, FLOOR - 0.06), (hw + CHORD_OUT, 0.0, FLOOR), "under", skip="B")  # its top flange
        kit.coupler(b)
        with b.at((0, SILL_D, 0)):
            # end posts: channels up the sheet from the sill to the chord, the corner legs
            for x in END_POSTS:
                kit.post(b, x, FLOOR, CHORD[0], face=0.08, base=0.16, depth=POST_D)
            for sx in (-1, 1):
                xa, xb = (hw - 0.2, hw) if sx > 0 else (-hw, -hw + 0.2)
                b.box((xa, -POST_D - 0.005, FLOOR), (xb, 0.0, CHORD[0]), "paint", skip="T")
            # a horizontal brace across between the posts, low on the sheet
            zb = FLOOR + 0.42
            for xa, xb in ((-hw + 0.2, END_POSTS[0] - 0.08), (END_POSTS[0] + 0.08, END_POSTS[1] - 0.08),
                           (END_POSTS[1] + 0.08, END_POSTS[2] - 0.08), (END_POSTS[2] + 0.08, END_POSTS[3] - 0.08),
                           (END_POSTS[3] + 0.08, hw - 0.2)):
                b.box((xa, -0.06, zb), (xb, 0.0, zb + 0.08), "paint", skip="LR")
            # rungs on the right between the outer posts, a corner grab on the left
            xr = (END_POSTS[2] + END_POSTS[3]) / 2
            for z in (FLOOR + 0.12 + 0.03, FLOOR + 0.62, FLOOR + 1.07):
                kit.grab_iron(b, xr, z, 0.36, 0.15)
            kit.grab_iron(b, -hw + 0.1, FLOOR + 0.75, 0.5, 0.15, vertical=True)
            if e == "B":
                xw = (END_POSTS[0] + END_POSTS[1]) / 2
                kit.brake_wheel(b, xw, CHORD[0] - 0.3, r=0.26, standoff=0.3)
                # the brake step: a grating shelf under the wheel on two brackets
                zs = FLOOR + 0.3
                kit.end_platform_grating(b, -hw + 0.12, -0.2, -0.46, -0.1, zs, bars=9)
                for x in (-hw + 0.22, -0.3):
                    kit.bar(b, [(x, -0.44, zs - 0.03), (x, 0.0, zs - 0.36)], 0.016, "frame", segs=6)
                # the chain from the housing down past the sill to the brake gear
                kit.bar(b, [(xw, -0.1, CHORD[0] - 0.8), (xw, -0.1, FLOOR - 0.1), (xw + 0.2, 0.25, 0.8)], 0.012,
                        "frame", segs=5)


def ibeam(b, length, h, w, mat, tf=0.022, tw=0.012):
    """A rolled I-beam along local x from 0 to length, standing on local z = 0."""
    hw, ht = w / 2, tw / 2
    prof = [(-hw, 0), (hw, 0), (hw, tf), (ht, tf), (ht, h - tf), (hw, h - tf), (hw, h), (-hw, h), (-hw, h - tf),
            (-ht, h - tf), (-ht, tf), (-hw, tf)]
    b.extrude(prof, 0.0, length, mat)


def bent_beam(b, loc, yaw, a, c, bend, h, w, mat, roll=0.0):
    """An I-beam a + c long kinked by `bend` degrees at a, lying from loc along yaw (degrees)."""
    with b.at(loc, rot=(roll, 0, yaw)):
        ibeam(b, a + 0.03, h, w, mat)
        with b.at((a, 0, 0), rot=(0, -abs(bend) * 0.35, bend)):
            ibeam(b, c, h, w, mat)


def scrap(b):
    """What the last load left: two bent beams on the floor, a plate leaning on the left side, a
    heap of offcuts in the A end's left corner."""
    f = FLOOR
    bent_beam(b, (0.7, -1.6, f), 104, 2.2, 1.6, 18, 0.25, 0.15, "steel")
    bent_beam(b, (-0.2, 2.6, f + 0.125), 80, 1.4, 2.3, -20, 0.15, 0.25, "steel", roll=90)
    # a rusty plate leaning against the left side
    with b.at((-XI + 0.38, 4.3, f), rot=(0, -18, 0)):
        b.box((0.0, -1.0, 0.0), (0.025, 1.0, 1.15), "steel")
    # the heap: offcuts, short angles and pipe, piled highest in the corner
    rnd = random.Random(52)
    cx, cy = -XI + 0.15, -YI + 0.15
    for k in range(26):
        r = rnd.uniform(0.0, 1.0) ** 0.7 * 1.45
        a = rnd.uniform(0.0, math.pi / 2)
        x, y = cx + 0.3 + math.cos(a) * r * 0.75, cy + 0.3 + math.sin(a) * r
        top = 0.55 * (1 - r / 1.6)
        z = f + rnd.uniform(0.0, max(0.02, top))
        mat = rnd.choice(("steel", "steel", "under", "steel"))
        rot = (rnd.uniform(-30, 30), rnd.uniform(-30, 30), rnd.uniform(0, 180))
        kind = rnd.random()
        with b.at((x, y, z), rot=rot):
            if kind < 0.45:
                sx, sy, sz = rnd.uniform(0.2, 0.7), rnd.uniform(0.1, 0.5), rnd.uniform(0.015, 0.05)
                b.box((-sx / 2, -sy / 2, 0.0), (sx / 2, sy / 2, sz), mat)            # plate offcut
            elif kind < 0.75:
                s, n = rnd.uniform(0.06, 0.12), rnd.uniform(0.4, 0.8)
                b.box((-n / 2, 0.0, 0.0), (n / 2, 0.012, s), mat)                   # an angle
                b.box((-n / 2, 0.0, 0.0), (n / 2, s, 0.012), mat, skip="L")
            else:
                with b.at((0, 0, 0.06), rot=(0, 90, 0)):
                    b.cyl(rnd.uniform(0.04, 0.09), rnd.uniform(0.3, 0.6), mat, segs=8)  # pipe
    # a few lumps under it so the heap reads solid
    with b.at((cx + 0.3, cy + 0.35, f), rot=(0, 0, 20)):
        b.box((-0.4, -0.35, 0.0), (0.4, 0.35, 0.28), "under", skip="D")
    with b.at((cx + 0.15, cy + 0.15, f + 0.25), rot=(8, -6, 35)):
        b.box((-0.25, -0.2, 0.0), (0.25, 0.2, 0.18), "steel", skip="D")


def build():
    b = TrainBuilder("cgTrainGondola")
    kit.materials(b, dict(title="Gondola", rust=0.9, extra={
        # the inside: paint long scraped off by loads, rust over all of it
        "inside": dict(kind="paint_metal", color=(0.17, 0.1, 0.07), rough=0.85, rust=1.6, chips=0.7, scratch=0.6),
    }))
    body(b)
    for s in ("R", "L"):
        side(b, s)
    for e in ("A", "B"):
        end(b, e)
    trucks = [(-TRUCKS, "freight"), (TRUCKS, "freight")]
    kit.underframe(b, L, trucks, W, deck_z=FLOOR_BOT)
    scrap(b)
    # colliders: the floor and frame, the four walls, the heap in the corner, the centre sill
    b.collider((-W / 2, -L / 2, 0.74), (W / 2, L / 2, FLOOR))
    for sx in (-1, 1):
        x0, x1 = (XI, W / 2 + POST_D) if sx > 0 else (-W / 2 - POST_D, -XI)
        b.collider((x0, -HI, FLOOR), (x1, HI, CHORD[1]))
    for sy in (-1, 1):
        y0, y1 = (YI, HI + POST_D) if sy > 0 else (-HI - POST_D, -YI)
        b.collider((-XI, y0, FLOOR), (XI, y1, CHORD[1]))
    b.collider((-XI, -YI, FLOOR), (-XI + 0.7, -YI + 0.8, FLOOR + 0.3))
    b.collider((-0.3, -L / 2 - 0.6, 0.62), (0.3, L / 2 + 0.6, 0.74))
    kit.describe(b, L, W + 2 * CHORD_OUT, CHORD[1], trucks, livery=dict(x=(0.45, L - 0.45), z=(SILL_TOP, CHORD[0])),
                 kind="gondola", palette="gondola", deck=FLOOR, wrecks=("derailed",), loot=False)
    return b
