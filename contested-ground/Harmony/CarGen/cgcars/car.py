"""Builds one car body from a spec (cars/*.py) on the lofted shell of shell.py. The wheels and
the steering wheel are separate models (cars/wheel.py), placed by the Unity script from `meta`.

Everything in a spec is in the reference frame of REFERENCE.md: x is the distance back from the
front bumper, w the distance out from the centre line, z the height above the ground, metres.
cars/sedan.py is the worked example.

Shape (see shell.py for how a section is put together):

  name, title, mass
  L, W             length and width of the body
  shell_L          the shell's own length when it is shorter than the vehicle (a truck's cab; the
                   rest is added by `after`)
  axles            x of the wheel centres; wheel_r, wheel_w the tyre; arch_gap between tyre and arch;
                   track_inset how far the tyre's face sits inside the body; half_track=[...] the
                   distance out to the tyre's face per axle, for axles the shell doesn't reach
  dual             axles (0 the front) that wear a second wheel inboard of each one, turning with it
  wheel_style      "alloy", "multi", "steel", "truck" or "trucka" (cars/wheel.py); wheel_styles=[...] the
                   ones a car of this type can turn up on (the first is the usual one)
  livery           where side graphics go: kind ("van", "box", "door", "taxi": which set of the
                   atlas), x=(x0, x1), z=(z0, z1) the rectangle on the body side
  lines            the curves along the car, each [(x, value) or (x, value, blend)...], straight
                   between keys and rounded over `blend` either side of one:
                     zu, wu   the underside and how far out it runs (the wheel wells' inner wall)
                     zb, wb   the sill's bottom corner
                     zw, ww   the waist, where the body is widest
                     zh, wh   the shoulder crease
                     zs, ws   the belt: fender top, bottom of the side glass, deck edge
                     zr, wr   the rail: hood edge, A pillar, roof edge, C pillar, deck edge
                     zt       the top on the centre line: hood, windshield, roof, rear glass, deck
                   zr / zt / wr are keyed where the *side* of the car has each feature (the A
                   pillar's foot, not the middle of the cowl); `bow` then moves the middle forward
  crown            how the top falls from the centre line to the rail: 2 a parabola, more is flatter
                   with a quicker roll at the edge; a number or keys along x
  radius           corner radii at U B W H S R (numbers or keys along x); bulge of each stretch
  front, rear      how the nose and tail close: pole (the height sections are drawn in toward),
                   half (half the length of that line across the car), and (depth, power) for top,
                   side and bottom: the rounding starts `depth` from the end, and power says how
                   square it is (2 an ellipse, 4 nearly a box)
  bow              how far the centre line leads the sides in plan view, keys along x (the
                   windshield's and rear glass's curve); negative trails
  nose, tail       lean_up over lean_z=(z0, z1): the upper end leans back by this much; tuck over
                   tuck_z=(z_full, z_none): the lower end tucks under; sweep: the corners sweep
                   back in plan; reach: how far along the car these fade out
  flare            how far the wheel arch edges stand out
  step, fine, exact   grid: the step between sections, (x0, x1) spans to slice finer, x of sections
                   that must exist (a seam only runs where there is a grid line)

What is on it:

  cabin            (x0, x1) the hollow part: firewall to the back wall; floor its height; wall the
                   thickness of the shell there
  seats            [(w across, x along, "bucket" or "bench")], the driver first (w > 0 is the
                   driver's side); seat_h the cushion's height off the floor
  dash_depth       how far the dash reaches back from the cabin's front (0.5); steer_reach how far
                   back the steering wheel sits (0.72), steer_up its height over the dash, steer_tilt
                   its angle. Keep the wheel clear behind the dash (steer_reach - dash_depth > 0.15)
  glass            windshield=(x0, x1), backlight=(x0, x1): the top between those sections;
                   side=[(x0, x1), ...]: the strip between belt and rail between those sections
  pillar_black     the door frames between side windows in gloss black
  panels           the shut lines: doors=[x...] (front edge, each pillar, rear edge), hood=(x0, x1),
                   trunk=(x0, x1), cowl=(x0, x1) on the centre line, bumper_f / bumper_r = x of the
                   seam on the body side
  features         shapes drawn onto the shell in a view, in order. Each has kind, name, view and
                   outline [(across, z)...] in that view's plane:
                     view "side"   (x, z)        "top"  (x, w)
                          "front"  (w, z)        "rear" (w, z)
                          "wrapf" / "wrapr"  the nose / tail unrolled with the corners beside it:
                                   across = w + distance back from that end, so a lamp can wrap
                                   round onto the fender
                     kind="panel"   a separate painted panel (a fuel door); a name that is already a
                                    panel joins it (name="trunk" drawn on the tail); drawn on
                                    both sides without meeting in the middle it is one panel a
                                    side (name_l, name_r)
                     kind="recess"  sunk in by depth along the normal, or along push=(X, Y, Z) in
                                    Blender space ((0, 1, 0) is back into the nose, (0, 0, -1) down:
                                    a pickup's bed); mat its material, wall the walls'; bars=n slats
                                    across it (bar_mat, bar_r); plate=z a licence plate on it
                     kind="lamp"    a lens (lens=material) over a housing sunk in by depth (mat);
                                    inner=[(across, z, radius, material)] bulbs in it
                     kind="glass"   a window; window=its number (20 and up; the other side gets +1)
                     kind="trim"    the faces take material mat and stay put (lift moves them out)
                   A feature's name must not be a panel's ("body", "hood", "trunk", "sill", "roof",
                   "bumper_f", "bumper_r") unless it is meant to join that panel.
                   Options: sides=(1, -1) (drawn on the driver's side and mirrored; None for an
                   outline that spans the centre line), round=n rounds the corners by n x 2 cm, reach=how far
                   from the end a nose / tail view takes hold, span=(x0, x1) the same for any view,
                   ring_min / ring_max = "B".."R" keep it between two of the section's keys,
                   replace=[owners] the only things it may take over.
                   Keep outlines a few grid cells apart (6 cm or more): two that touch tear.
  mirror           x, up, size, mat; handles=[x...], handle_drop, handle_mat; wipers=[(X0, X1)...]
                   in Blender X across the windshield; seal the window bead's material;
                   exhaust=[X...] tail pipes (Blender X); fin=x a shark-fin aerial on the roof at x
  after            a function (b, spec, ctx) called last, to add what a spec can't say (a truck's
                   box): b is the cgarcade Builder, ctx has sh, grid, P, N (the grid's points and
                   normals in Blender space), Y (x -> Blender Y), meta and on_side(x, z, side)

Blender space, for `push`, `wipers` and `after`: the middle of the vehicle on the ground, the
front toward -Y, +Z up, the driver's side at +X.
"""
import math

import numpy as np
from mathutils import Vector

from cgarcade.build import Builder

from . import parts
from .shell import Grid, Shell, circle, curve, smoothstep, soften, stations


def make_shell(spec):
    sh = Shell(spec)
    L = sh.L
    bow = curve(spec.get("bow", 0.0))
    b0, b1 = (bow.x[0], bow.x[-1]) if hasattr(bow, "x") else (0.0, L)

    def w_bow(x, w, z, f, s):
        # held at its first and last key beyond them, not carried on along their slope
        return -bow(np.clip(s, b0, b1)) * (1 - (1 - f) ** 2), 0.0, 0.0

    sh.warps.append(w_bow)
    for end, sign in (("nose", 1.0), ("tail", -1.0)):
        n = spec.get(end)
        if not n:
            continue

        def w_lean(x, w, z, f, s, n=n, sign=sign):
            d = s if sign > 0 else L - s
            m = 1 - smoothstep(d, 0.0, n["reach"])
            up = n["lean_up"] * smoothstep(z, *n["lean_z"])
            lo, hi = n["tuck_z"][1], n["tuck_z"][0]
            dn = n["tuck"] * (1 - smoothstep(z, lo, hi))
            sweep = n.get("sweep", 0.0) * (np.abs(w) / (spec["W"] / 2)) ** 2
            return sign * (up + dn + sweep) * m, 0.0, 0.0

        sh.warps.append(w_lean)
    flare = spec.get("flare", 0.0)
    if flare:
        r = spec["wheel_r"] + spec.get("arch_gap", 0.04)

        def w_flare(x, w, z, f, s):
            dw = 0.0
            for sa in spec["axles"]:
                if sa > L - 0.3:
                    continue
                d = np.sqrt((x - sa) ** 2 + (z - spec["wheel_r"]) ** 2) - r
                dp = np.maximum(d, 0.0)
                dw = dw + (flare * np.exp(-(dp / 0.03) ** 2) + 0.6 * flare * np.exp(-(dp / 0.13) ** 2)) * (f <= 0)
            side = smoothstep(np.abs(w), 0.5 * spec["W"] / 2, 0.8 * spec["W"] / 2)
            return 0.0, np.sign(w) * dw * side, 0.0

        sh.warps.append(w_flare)
    return sh


def make_grid(spec, sh):
    r = spec["wheel_r"] + spec.get("arch_gap", 0.04)
    fine = [(sa - r - 0.05, sa + r + 0.05) for sa in spec["axles"] if sa < sh.L - 0.3]
    fine += list(spec.get("fine", ()))
    exact = list(spec.get("exact", ()))
    g = spec.get("glass", {})
    for key in ("windshield", "backlight"):
        if key in g:
            exact += list(g[key])
    for a, b in g.get("side", ()):
        exact += [a, b]
    exact += list(spec.get("cabin", ()))
    st = stations(sh, fine=fine, exact=exact, body_step=spec.get("step", 0.07))
    return Grid(sh, st)


def materials(b, spec):
    wear = spec.get("wear", 1.0)
    b.block = dict(title=spec["title"], wear=wear)

    def mat(key, **kw):
        b.material(key, live=True, **kw)

    mat("paint", kind="paint_metal", color=(0.74, 0.74, 0.74), rough=0.22, paint=True, bump="none",
        chips=0.5, scratch=0.3, rust=spec.get("rust", 0.6), edge_width=0.025)
    mat("trim", kind="plastic", color=(0.035, 0.035, 0.037), rough=0.6, scratch=0.5)
    mat("trim_gloss", kind="plastic", color=(0.012, 0.012, 0.013), rough=0.12, scratch=0.5)
    mat("rubber", kind="rubber", color=(0.02, 0.02, 0.02), rough=0.8)
    mat("flap", kind="rubber", color=(0.02, 0.02, 0.02), rough=0.8)  # the same rubber on parts seen from afar (mud flaps)
    mat("chrome", kind="chrome", rust=0.25)
    mat("under", kind="paint_metal", color=(0.05, 0.048, 0.045), rough=0.8, rust=0.9)
    mat("glass", kind="plexi", color=(0.03, 0.04, 0.04), rough=0.06, scratch=0.5)
    mat("lens", kind="plexi", color=(0.55, 0.56, 0.55), rough=0.1)
    mat("lamp", kind="chrome", color=(0.62, 0.63, 0.64), rust=0.1)
    mat("lens_red", kind="plexi", color=(0.34, 0.025, 0.02), rough=0.12)
    mat("lens_amber", kind="plexi", color=(0.6, 0.27, 0.02), rough=0.12)
    mat("proj", kind="plexi", color=(0.5, 0.52, 0.55), rough=0.05, glow=1.0)
    mat("bulb_amber", kind="plexi", color=(0.75, 0.33, 0.03), rough=0.1)
    mat("lamp_red", kind="plexi", color=(0.42, 0.03, 0.025), rough=0.25, glow=0.5)
    mat("lamp_stop", kind="plexi", color=(0.42, 0.03, 0.025), rough=0.25)  # a brake lamp: dark with the running lights
    mat("seat", kind="vinyl", color=spec.get("seat_color", (0.16, 0.13, 0.11)), rough=0.6, under=(0.42, 0.36, 0.22), chips=0.4)
    mat("dash", kind="plastic", color=(0.06, 0.055, 0.05), rough=0.65)
    mat("card", kind="plastic", color=spec.get("card_color", (0.11, 0.1, 0.09)), rough=0.7)
    mat("carpet", kind="felt", color=(0.09, 0.08, 0.07))
    mat("liner", kind="felt", color=(0.42, 0.39, 0.34), chips=0.0)
    mat("frame", kind="paint_metal", color=(0.05, 0.05, 0.05), rust=0.6)  # small parts: dropped from the distant mesh
    mat("chassis", kind="paint_metal", color=(0.05, 0.05, 0.05), rust=0.6)  # the same paint on parts seen from afar
    mat("gap", kind="rubber", color=(0.004, 0.004, 0.004), rough=0.95)
    mat("grille", kind="plastic", color=(0.012, 0.012, 0.013), rough=0.55, scratch=0.2)
    mat("plate", kind="print", image="plate.png", under="steel", rough=0.4, chips=0.4, peel=0.0, fade=0.4)


class Skin:
    """Puts grid faces into the builder's mesh with shared vertices, so they shade smooth."""

    def __init__(self, b, P):
        self.b, self.P = b, P
        self.verts = {}

    def vert(self, p):
        key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
        v = self.verts.get(key)
        if v is None:
            v = self.verts[key] = self.b.bm.verts.new(p)
        return v

    def face(self, pts, mat, texel=1.0):
        vs = []
        for p in pts:
            v = self.vert(p)
            if v not in vs:
                vs.append(v)
        if len(vs) < 3:
            return None
        try:
            f = self.b.bm.faces.new(vs)
        except ValueError:
            return None
        f.material_index = self.b.slot(mat)
        f.smooth = True
        f[self.b.texel] = texel
        return f


def grid_normals(P):
    """Outward unit normals of a grid of points (rows along the car, columns round the ring)."""
    ti = np.zeros_like(P)
    tj = np.zeros_like(P)
    ti[1:-1] = P[2:] - P[:-2]
    ti[0], ti[-1] = P[1] - P[0], P[-1] - P[-2]
    tj[:, 1:-1] = P[:, 2:] - P[:, :-2]
    tj[:, 0], tj[:, -1] = P[:, 1] - P[:, 0], P[:, -1] - P[:, -2]
    n = np.cross(tj, ti)
    ln = np.linalg.norm(n, axis=-1, keepdims=True)
    n = n / np.maximum(ln, 1e-9)
    # the first and last rows are the pole lines, where every ring point has run together
    n[0] = (0.0, -1.0, 0.0)
    n[-1] = (0.0, 1.0, 0.0)
    return n


PAINTED = {"body", "hood", "trunk", "bumper_f", "bumper_r", "sill", "roof"}


def build(spec):
    b = Builder(spec["name"])
    materials(b, spec)
    sh = make_shell(spec)
    grid = make_grid(spec, sh)
    L, hw = sh.L, spec["W"] / 2  # L: the shell's length; Y() places things along the whole vehicle
    ni, nj = grid.S.shape
    NR = sh.NR
    half = grid.half
    fh = np.minimum(half[:-1], half[1:])  # ring index of the lower edge of each column of faces
    fside = np.where(np.arange(nj - 1) < NR - 1, -1, 1)
    r, gap = spec["wheel_r"], spec.get("arch_gap", 0.04)
    panel_layer = b.bm.faces.layers.int.new("panel")
    window_layer = b.bm.faces.layers.int.new("window")

    def Y(x):
        return x - sh.y0

    axles = [sa for sa in spec["axles"] if sa < L - 0.3]  # the ones under the shell (a truck's rear axle is not)
    sc = 0.5 * (grid.S[:-1, NR - 1] + grid.S[1:, NR - 1])  # station of each row of faces on the centre line
    jwaist = 2 * (NR - 1) - sh.at("W", 1)  # the waist's column on the driver's side
    sw = 0.5 * (grid.S[:-1, jwaist] + grid.S[1:, jwaist])  # ... and on the body side

    # ---- what each face is, by where it sits on the grid -------------------------------------------
    owner = np.full((ni - 1, nj - 1), "body", dtype=object)
    pn = spec.get("panels", {})
    painted = set(PAINTED)
    rail = sh.at("R", 1)
    sill = sh.at("BW", 0)
    if "bumper_f" in pn:
        owner[(sw < pn["bumper_f"])[:, None] & np.ones(nj - 1, bool)[None]] = "bumper_f"
    if "bumper_r" in pn:
        # the rear bumper stops at the height of the tail's pole line: that ring line runs level
        # along the side and round the corner into the pole line, a level seam right across
        ring, _ = sh.ring(np.array([L - 0.5]))
        jb = int(np.argmin(np.abs(ring[0, :sh.at("S", 0), 1] - sh.caps[1]["pole"])))
        owner[(sw > pn["bumper_r"])[:, None] & (fh < jb)[None]] = "bumper_r"
    a0 = axles[0]
    a1 = axles[1] if len(axles) > 1 else L
    owner[((sw > a0) & (sw < a1))[:, None] & (fh < sill)[None]] = "sill"
    # the underside between the nose and tail
    under0, under1 = sh.caps[0]["side"][0] + 0.05, L - sh.caps[1]["side"][0] - 0.05
    belly = ((sw > under0) & (sw < under1))[:, None] & (fh < sh.at("U", 0))[None]
    owner[belly] = "belly"
    doors = pn.get("doors", ())
    for k, (x0, x1) in enumerate(zip(doors[:-1], doors[1:])):
        for side, tag in ((1, "l"), (-1, "r")):
            name = f"door_{k}{tag}"
            painted.add(name)
            owner[((sw > x0) & (sw < x1))[:, None] & ((fh >= sill) & (fh < rail) & (fside == side))[None]] = name
    for key in ("hood", "trunk"):
        if key in pn:
            x0, x1 = pn[key]
            owner[((sc > x0) & (sc < x1))[:, None] & (fh >= rail)[None]] = key
    flat = {}  # owners that are neither paint nor glass -> their material
    if "cowl" in pn:
        x0, x1 = pn["cowl"]
        owner[((sc > x0) & (sc < x1))[:, None] & (fh >= rail)[None]] = "cowl"
        flat["cowl"] = "trim"
    g = spec.get("glass", {})
    top0 = sh.at("RT", 1)
    # every window has a number (the shader can leave any of them out as broken): the windshield
    # 1, the rear glass 2, then the side windows front to back, the driver's side first
    for wid, key in ((1, "windshield"), (2, "backlight")):
        if key in g:
            x0, x1 = g[key]
            owner[((sc > x0) & (sc < x1))[:, None] & (fh >= top0)[None]] = f"glass:{wid}"
    s0, s1 = sh.at("SR", 0), sh.at("SR", -1)
    side_glass = list(g.get("side", ()))
    for k, (x0, x1) in enumerate(side_glass):
        for side, wid in ((1, 3 + 2 * k), (-1, 4 + 2 * k)):
            owner[((sc > x0) & (sc < x1))[:, None] & ((fh >= s0) & (fh < s1) & (fside == side))[None]] = f"glass:{wid}"
    if spec.get("pillar_black") and len(side_glass) > 1:
        # the strips of door frame between the side windows, gloss black like the glass
        for (_, x0), (x1, _) in zip(side_glass[:-1], side_glass[1:]):
            owner[((sc > x0) & (sc < x1))[:, None] & ((fh >= s0) & (fh < s1))[None]] = "pillar"
        flat["pillar"] = "trim_gloss"

    # ---- shapes drawn onto the shell: grid lines pulled onto each outline -------------------------
    cuts = []  # (inside, on, owner, the owners it may replace)
    low = (half <= sh.at("H", -1)) & (half >= sh.at("U", 0))
    for sa in axles:
        mask = np.broadcast_to(low, (ni, nj)) & (np.abs(grid.S - sa) < r + gap + 0.3)
        inside, on = grid.snap(circle(sa, r, r + gap, 96), "side", mask)
        cuts.append((inside, on, "hole", None))
    arch_on = np.zeros((ni, nj), bool)
    for c in cuts:
        arch_on |= c[1]
    features = {}
    for ft in spec.get("features", ()):
        view = ft["view"]
        outline = np.asarray(ft["outline"], float)
        if ft.get("round"):
            outline = soften(outline, ft["round"])
        if view in ("wrapf", "front"):
            rows = grid.S < ft.get("reach", 1.5)
        elif view in ("wrapr", "rear"):
            rows = grid.S > L - ft.get("reach", 1.5)
        else:
            rows = np.ones((ni, nj), bool)
        rmin = ft.get("ring_min", 0)
        rows = rows & (half >= (sh.at(rmin, 0) if isinstance(rmin, str) else rmin))[None]
        if "ring_max" in ft:
            rows = rows & (half <= sh.at(ft["ring_max"], -1))[None]
        if "span" in ft:
            rows = rows & (grid.S > ft["span"][0]) & (grid.S < ft["span"][1])
        sides = ft.get("sides", (1, -1))
        features[ft["name"]] = ft
        if "replace" in ft:
            repl = set(ft["replace"])
        elif ft["kind"] == "panel":
            repl = set(painted)
        else:
            repl = None
        made = []
        for side in (sides or (0,)):
            # an outline is drawn on the driver's side: in the side and top views that is the same
            # outline for both sides, in the others it is mirrored
            flip = np.array([side if side and view not in ("side", "top") else 1, 1.0])
            if view == "top" and side:
                flip = np.array([1.0, side])
            poly = outline * flip
            mask = rows if not side else rows & ((grid.side == side) | (grid.side == 0))[None]
            if view == "side":
                mask = mask & (half <= sh.at("R", 0))[None]
            inside, on = grid.snap(poly, view, mask)
            name = ft["name"]
            if ft["kind"] == "glass":
                name = f"glass:{ft['window'] + (0 if side >= 0 else 1)}"
            made.append([inside, on, name, repl, side])
        if ft["kind"] == "panel":
            # a panel drawn on both sides that doesn't join up over the centre line is two panels
            # (a van's front doors), so one of them can be the odd one on its own; not when it
            # carries the name of a panel there already (a bumper's ends), which it joins
            if ft["name"] not in painted and len(made) == 2 and not ((made[0][0] | made[0][1]) & (made[1][0] | made[1][1])).any():
                for m in made:
                    m[2] = f"{ft['name']}_{'l' if m[4] > 0 else 'r'}"
            painted.update(m[2] for m in made)
        cuts.extend(tuple(m[:4]) for m in made)

    P = sh.to_blender(grid.points())
    N = grid_normals(P)

    # ---- pieces: each face, split where an outline cuts across a corner of it -------------------
    pieces = []  # (corners [(i, j)...], owner)
    touched = np.zeros((ni - 1, nj - 1), bool)
    for inside, on, _, _ in cuts:
        io = inside | on
        touched |= (inside[:-1, :-1] | inside[1:, :-1] | inside[:-1, 1:] | inside[1:, 1:]) | \
                   (io[:-1, :-1] & io[1:, :-1] & io[:-1, 1:] & io[1:, 1:])
    for i in range(ni - 1):
        for j in range(nj - 1):
            corners = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
            mine = [(corners, owner[i, j])]
            if touched[i, j]:
                for inside, on, name, repl in cuts:
                    nxt = []
                    for cs, o in mine:
                        if o == "hole" or (repl is not None and o not in repl):
                            nxt.append((cs, o))
                            continue
                        ins = [bool(inside[c]) for c in cs]
                        inon = [bool(inside[c] or on[c]) for c in cs]
                        if all(inon) and (any(ins) or len(cs) == 4):
                            # every corner on the outline and none inside: decide by the middle
                            if not any(ins):
                                nxt.append((cs, o))
                            else:
                                nxt.append((cs, name))
                        elif any(ins):
                            # the outline runs through the face between two corners it placed:
                            # split there. Without two such corners (a vertex another outline
                            # holds, or too far to move) there is no clean cut, and the whole
                            # face goes to whichever side has more of its corners.
                            keep = [c for c, k in zip(cs, ins) if not k]
                            take = [c for c, k in zip(cs, inon) if k]
                            placed = sum(1 for k, a in zip(ins, inon) if a and not k)
                            if placed >= 2 and len(keep) >= 3 and len(take) >= 3:
                                nxt.append((keep, o))
                                nxt.append((take, name))
                            else:
                                inner, outer = sum(ins), len(cs) - sum(inon)
                                nxt.append((cs, name if inner >= outer else o))
                        else:
                            nxt.append((cs, o))
                    mine = nxt
            pieces += mine

    # grid vertices that have run together (along the pole lines and the centre lines) count as
    # one, so the faces either side of a pole line share an edge and get a seam like any others
    first = {}
    canon = {}
    for i in range(ni):
        for j in range(nj):
            key = (round(float(P[i, j, 0]), 5), round(float(P[i, j, 1]), 5), round(float(P[i, j, 2]), 5))
            canon[(i, j)] = first.setdefault(key, (i, j))
    merged = []
    for cs, o in pieces:
        out = []
        for k in cs:
            c = canon[k]
            if c not in out:
                out.append(c)
        if len(out) >= 3:
            merged.append((out, o))
    pieces = merged

    # ---- shut lines: where two painted panels meet, each pulls its edge back from the seam ---------
    seam_gap, seam_depth = spec.get("seam", (0.0028, 0.007))
    around = {}  # corner -> [(piece centroid, owner)]
    for cs, o in pieces:
        if o not in painted:
            continue
        c = np.mean([P[k] for k in cs], axis=0)
        for k in cs:
            around.setdefault(k, []).append((c, o))
    shift = {}
    for k, lst in around.items():
        owners = {o for _, o in lst}
        if len(owners) < 2:
            continue
        for o in owners:
            d = sum((c - P[k] for c, oo in lst if oo == o), np.zeros(3))
            d = d - N[k] * float(d.dot(N[k]))
            ln = float(np.linalg.norm(d))
            if ln > 1e-9:
                shift[(k, o)] = d / ln * seam_gap

    def pos(k, o):
        s = shift.get((k, o))
        return P[k] if s is None else P[k] + s

    skin = Skin(b, P)
    gskin = Skin(b, None)
    has_faces = set()  # the painted panels that came out with any faces
    recess = 0.005
    regions = {}
    edges = {}
    for cs, o in pieces:
        if o in ("hole", "belly"):
            continue
        if o in painted:
            f = skin.face([pos(k, o) for k in cs], "paint")
            if f is not None:
                f[panel_layer] = sorted(painted).index(o) + 1
                has_faces.add(o)
            for k0, k1 in zip(cs, cs[1:] + cs[:1]):
                edges.setdefault(frozenset((k0, k1)), []).append((o, k0, k1))
        elif o.startswith("glass"):
            f = gskin.face([P[k] - N[k] * recess for k in cs], "glass", texel=0.6)
            if f is not None:
                f[window_layer] = int(o.split(":")[1])
        elif o in flat:
            gskin.face([P[k] - N[k] * 0.002 for k in cs], flat[o], texel=0.6)
        else:
            regions.setdefault(o, []).append(cs)
    gap_skin = Skin(b, None)
    for lst in edges.values():
        if len(lst) != 2 or lst[0][0] == lst[1][0]:
            continue
        (o0, k0, k1), (o1, _, _) = lst
        b0, b1 = P[k0] - N[k0] * seam_depth, P[k1] - N[k1] * seam_depth
        # piece o0 runs k0 -> k1 counter-clockwise seen from outside, so the seam is on its right
        gap_skin.face([pos(k1, o0), pos(k0, o0), b0, b1], "gap", texel=0.08)
        gap_skin.face([pos(k0, o1), pos(k1, o1), b1, b0], "gap", texel=0.08)

    # ---- drawn features: recesses, lamps, trim --------------------------------------------------------
    meta_lights = dict(head=[], tail=[])
    for name, plist in regions.items():
        ft = features[name]
        kind = ft["kind"]
        if kind == "trim":
            sk = Skin(b, None)
            for cs in plist:
                sk.face([P[k] + N[k] * ft.get("lift", 0.0) for k in cs], ft["mat"])
            if ft["mat"].startswith("lens"):
                # a lens laid on the body (a reflector) is see-through: bright metal under it
                under = Skin(b, None)
                for cs in plist:
                    under.face([P[k] - N[k] * 0.002 for k in cs], "lamp", texel=0.3)
            continue
        depth = ft.get("depth", 0.04)
        push = np.array(ft["push"], float) if "push" in ft else None

        def sunk(k):
            return P[k] + push * depth if push is not None else P[k] - N[k] * depth

        count = {}
        for cs in plist:
            for k0, k1 in zip(cs, cs[1:] + cs[:1]):
                count.setdefault(frozenset((k0, k1)), []).append((k0, k1))
        # a painted recess (the plate's pocket in a trunk lid) is part of the panel round it, and
        # takes that panel's number so it changes colour with it
        votes = {}
        for key, lst in count.items():
            if len(lst) == 1:
                for o, _, _ in edges.get(key, ()):
                    votes[o] = votes.get(o, 0) + 1
        panel_id = sorted(painted).index(max(votes, key=votes.get)) + 1 if votes else 0

        def sink(skin, pts, mat, texel):
            f = skin.face(pts, mat, texel=texel)
            if f is not None and mat == "paint":
                f[panel_layer] = panel_id

        back = Skin(b, None)
        for cs in plist:
            sink(back, [sunk(k) for k in cs], ft.get("mat", "lamp"), ft.get("texel", 0.5))
        wall = Skin(b, None)
        for lst in count.values():
            if len(lst) == 1:
                k0, k1 = lst[0]
                # a lamp's housing has a dark surround unless the spec says otherwise. The edge runs
                # counter-clockwise round the shape seen from outside, so this order faces the
                # wall into the recess.
                sink(wall, [P[k0], P[k1], sunk(k1), sunk(k0)], ft.get("wall", "trim_gloss" if kind == "lamp" else ft.get("mat", "lamp")), 0.3)
        sv = np.array([sunk(k) for cs in plist for k in cs])
        fwd = -1.0 if sv[:, 1].mean() < 0 else 1.0  # which way the end faces along y

        def back_at(x, z):
            """The sunk surface nearest (x, z) seen from the end."""
            k = int(np.argmin(np.abs(sv[:, 0] - x) + 2 * np.abs(sv[:, 2] - z)))
            return sv[k]

        if ft.get("bars"):
            zs_ = sv[:, 2]
            z0, z1 = float(zs_.min()), float(zs_.max())
            n = ft["bars"]
            for kb in range(n):
                z = z0 + (z1 - z0) * (kb + 0.5) / n
                row = sv[np.abs(sv[:, 2] - z) < (z1 - z0) / n * 0.75]
                if len(row) < 2:
                    continue
                x0, x1 = float(row[:, 0].min()) + 0.01, float(row[:, 0].max()) - 0.01
                pts = []
                for x in np.linspace(x0, x1, 11):
                    q = back_at(x, z)
                    pts.append((float(x), float(q[1]) + fwd * depth * 0.55, z))
                b.tube(pts, ft.get("bar_r", 0.007), ft.get("bar_mat", "trim_gloss"), 4, texel=0.2)
        for (a, z, rad, mat) in ft.get("inner", ()):
            for side in (1, -1):
                q = back_at(side * a, z)
                c = (float(q[0]), float(q[1]) + fwd * 0.004, float(q[2]))
                with b.at(loc=c, scale=(1, 0.6, 1)):
                    b.sphere(rad, mat, segs=10, rings=6)
                ring = [(c[0] + math.cos(2 * math.pi * i / 12) * rad * 1.15, c[1] + fwd * rad * 0.2, c[2] + math.sin(2 * math.pi * i / 12) * rad * 1.15)
                        for i in range(12)]
                b.tube(ring, rad * 0.16, "chrome", 4, closed=True, texel=0.4)
        if "plate" in ft:
            z = ft["plate"]
            q = back_at(0.0, z)
            y = float(q[1]) + fwd * (depth + 0.012) if ft.get("plate_proud", True) else float(q[1]) + fwd * 0.006
            x0, x1 = (0.155, -0.155) if fwd > 0 else (-0.155, 0.155)
            b.quad((x0, y, z - 0.078), (x1, y, z - 0.078), (x1, y, z + 0.078), (x0, y, z + 0.078), "plate", art=True, texel=1.6)
            # the holder behind it, a millimetre back so its rim shows round the plate
            b.box((-0.17, min(y, y - fwd * 0.012) + 0.001, z - 0.09), (0.17, max(y, y - fwd * 0.012) - 0.001, z + 0.09), "trim", texel=0.4)
        if kind == "lamp":
            lens = Skin(b, None)
            for cs in plist:
                lens.face([P[k] for k in cs], ft.get("lens", "lens"), texel=0.8)
            for side in (1, -1):
                pts = [P[k] for cs in plist for k in cs if P[k][0] * side > 0]
                if pts:
                    c = np.mean(pts, axis=0)
                    which = "head" if c[1] < 0 else "tail"
                    if ft.get("light", True):
                        meta_lights[which].append((float(c[0]) * 0.8, float(c[1]), float(c[2])))

    glass = np.array([[o.startswith("glass") for o in row] for row in owner])

    # ---- window seals: a bead round every opening -------------------------------------------------
    gedge = {}
    for cs, o in pieces:
        if not o.startswith("glass"):
            continue
        for k0, k1 in zip(cs, cs[1:] + cs[:1]):
            gedge.setdefault(frozenset((k0, k1)), []).append((k0, k1))
    border = [lst[0] for lst in gedge.values() if len(lst) == 1]
    loops = [([P[k] - N[k] * 0.001 for k in loop], closed) for loop, closed in parts.chain_loops(border)]
    parts.seals(b, loops, spec.get("seal", "rubber"))
    glass_border = border

    def on_side(x, z, side):
        """The point of the body side at station x and height z, and the normal there."""
        i = int(np.argmin(np.abs(grid.S[:, jwaist] - x)))
        cols = [j for j in range(nj) if grid.side[j] == side and sh.at("B", 0) <= half[j] <= sh.at("R", 0)]
        j = min(cols, key=lambda c: abs(P[i, c, 2] - z))
        return P[i, j], N[i, j]

    belt_z = lambda x: float(sh.c["zs"](np.array([x]))[0])  # noqa: E731
    mr = spec.get("mirror")
    if mr:
        for side in (1, -1):
            p, n = on_side(mr["x"], belt_z(mr["x"]) + mr.get("up", 0.03), side)
            parts.mirror(b, p, n, side, size=mr.get("size", (0.2, 0.1, 0.13)), mat=mr.get("mat", "paint"))
    for x in spec.get("handles", ()):
        for side in (1, -1):
            p, n = on_side(x, belt_z(x) - spec.get("handle_drop", 0.1), side)
            parts.handle(b, p, n, side, mat=spec.get("handle_mat", "chrome"))
    wp = spec.get("wipers")
    if wp and "windshield" in g:
        i = int(np.argmin(np.abs(grid.S[:, NR - 1] - (g["windshield"][0] + 0.05))))
        for x0, x1 in wp:
            ja = int(np.argmin(np.abs(P[i, :, 0] - x0) + (half < top0) * 9))
            jb = int(np.argmin(np.abs(P[i, :, 0] - x1) + (half < top0) * 9))
            parts.wiper(b, P[i, ja], P[i, jb], N[i, ja])
    # ---- cabin: the inside of the shell from the waist up, a floor, a firewall and a back wall ----
    cab0, cab1 = spec["cabin"]
    zf = spec["floor"]
    t_in = spec.get("wall", 0.045)
    Pi = P - N * t_in
    iskin = Skin(b, Pi)
    w0 = sh.at("W", 1)
    incab = ((sc > cab0) & (sc < cab1))[:, None] & (fh >= w0)[None, :]
    belt = sh.at("S", 1)
    roof_edge = sh.at("R", 2)
    row_s = grid.S[:, jwaist]

    def in_cabin(cs):
        i = min(k[0] for k in cs)
        j = min(cs, key=lambda k: half[k[1]])[1]
        return cab0 < 0.5 * (row_s[i] + row_s[min(i + 1, ni - 1)]) < cab1 and half[j] >= w0

    for cs, o in pieces:
        if o == "hole" or o.startswith("glass") or not in_cabin(cs):
            continue
        h = min(half[k[1]] for k in cs)
        mat = "liner" if h >= roof_edge else "card"
        iskin.face([Pi[k] for k in reversed(cs)], mat, texel=0.4)
    # reveals round each window, from the outer skin to the inner
    for k0, k1 in glass_border:
        if in_cabin([k0, k1]):
            b.face([P[k0], P[k1], Pi[k1], Pi[k0]], "rubber", texel=0.15)  # facing into the opening
    # the lower door: from the inner waist line straight down to the floor, and the floor itself
    rows = [i for i in range(ni) if cab0 - 1e-6 <= grid.S[i, sh.NR - 1] <= cab1 + 1e-6]
    jw = {-1: w0, 1: 2 * (NR - 1) - w0}  # columns of the waist line, either side
    # A wheel well under the cabin (a hatchback's or wagon's rear wheels, a sedan's behind the
    # back seat) stands up into it as a housing: the wall and floor stop at the well, and the
    # well's own lining, seen from this side, closes it (see the wells below).
    wu = float(sh.c["wu"](np.array([L / 2]))[0])
    ra = r + gap
    housed = [Y(sa) for sa in axles if cab0 - ra < sa < cab1 + ra]

    def well(y):
        """Half the height of a wheel well's opening at y (0 clear of every well)."""
        return max([math.sqrt(max(ra * ra - (y - ya) ** 2, 0.0)) for ya in housed] or [0.0])

    for side in (-1, 1):
        j = jw[side]
        for a, c in zip(rows[:-1], rows[1:]):
            p0, p1 = Pi[a, j], Pi[c, j]
            h0, h1 = well(p0[1]), well(p1[1])
            if h0 <= 0 and h1 <= 0:
                spans = [((p0[2], p1[2]), (zf, zf))]
            else:
                # above the well, and below it where it has curved back in over the floor
                spans = [((p0[2], p1[2]), (min(r + h0, p0[2]), min(r + h1, p1[2]))),
                         ((max(r - h0, zf), max(r - h1, zf)), (zf, zf))]
            for (t0, t1), (u0, u1) in spans:
                if t0 - u0 < 1e-4 and t1 - u1 < 1e-4:
                    continue
                quad_ = [(p0[0], p0[1], t0), (p1[0], p1[1], t1), (p1[0], p1[1], u1), (p0[0], p0[1], u0)]
                b.face(quad_ if side > 0 else quad_[::-1], "card", texel=0.35)
    reach = math.sqrt(max(ra * ra - (r - zf) ** 2, 0.0)) if zf < r + ra else 0.0  # the well's half length at floor height
    for a, c in zip(rows[:-1], rows[1:]):
        l0, l1, r0, r1 = Pi[a, jw[1]], Pi[c, jw[1]], Pi[a, jw[-1]], Pi[c, jw[-1]]
        ym = 0.5 * (l0[1] + l1[1])
        if any(abs(ym - ya) < reach for ya in housed):
            # between the wells only
            b.face([(-wu, r0[1], zf), (wu, l0[1], zf), (wu, l1[1], zf), (-wu, r1[1], zf)], "carpet", texel=0.3)
        else:
            b.face([(r0[0], r0[1], zf), (l0[0], l0[1], zf), (l1[0], l1[1], zf), (r1[0], r1[1], zf)], "carpet", texel=0.3)
    # firewall and back wall: fans from the floor's middle to the inner section
    for row, facing in ((rows[0], 1), (rows[-1], -1)):
        ring = [Pi[row, j] for j in range(jw[-1], jw[1] + 1)]
        loop = [(ring[0][0], ring[0][1], zf)] + [tuple(p) for p in ring] + [(ring[-1][0], ring[-1][1], zf)]
        # the fan's centre lies on the floor's own end edge (the straight line between the wall's
        # two feet), so wall and floor meet along it with no gap
        c = (0.0, 0.5 * (ring[0][1] + ring[-1][1]), zf)
        for p0, p1 in zip(loop[:-1], loop[1:]):
            # facing the cabin: the firewall looks back (+y), the back wall forward
            ny = (p0[2] - c[2]) * (p1[0] - c[0]) - (p0[0] - c[0]) * (p1[2] - c[2])
            b.face([c, p0, p1] if ny * facing > 0 else [c, p1, p0], "card", texel=0.25)

    # ---- wheel wells and the underside ---------------------------------------------------------
    for sa in axles:
        for side in (-1, 1):
            cols = [j for j in range(nj) if grid.side[j] == side or (side > 0 and grid.side[j] == 0)]
            edge = []
            for i in range(ni):
                for j in cols:
                    if not arch_on[i, j] or abs(grid.S[i, j] - sa) > r + gap + 0.3:
                        continue
                    edge.append(P[i, j])
            if len(edge) < 3:
                continue
            cy, cz = Y(sa), r
            edge.sort(key=lambda p: np.arctan2(p[2] - cz, p[1] - cy))
            edge = [p for p in edge if p[2] >= cz - (r + gap)]
            xin = side * wu
            ws = Skin(b, None)
            tub = Skin(b, None) if Y(sa) in housed else None  # the lining's other side, in the cabin
            for p0, p1 in zip(edge[:-1], edge[1:]):
                q0, q1 = (xin, p0[1], p0[2]), (xin, p1[1], p1[2])
                pts = [tuple(p0), tuple(p1), q1, q0]
                n = (Vector(pts[1]) - Vector(pts[0])).cross(Vector(pts[3]) - Vector(pts[0]))
                mid = (Vector(pts[0]) + Vector(pts[2])) / 2
                if n.dot(Vector((mid.x, cy, cz)) - mid) < 0:
                    pts.reverse()
                ws.face(pts, "under", texel=0.25)
                tri = [(xin, cy, cz), q0, q1]
                n = (Vector(tri[1]) - Vector(tri[0])).cross(Vector(tri[2]) - Vector(tri[0]))
                if n.x * side < 0:
                    tri.reverse()
                b.face(tri, "under", texel=0.15)
                if tub is not None:
                    tub.face(pts[::-1], "carpet", texel=0.25)
                    b.face(tri[::-1], "carpet", texel=0.15)
    # the belly: one wide strip between the sills instead of the grid's many narrow ones
    ju = sh.at("U", 0)
    jl, jr = NR - 1 + (NR - 1 - ju), NR - 1 - (NR - 1 - ju)
    for i in range(ni - 1):
        if belly[i, 0]:
            b.face([tuple(P[i, jr]), tuple(P[i + 1, jr]), tuple(P[i + 1, jl]), tuple(P[i, jl])], "under", texel=0.15)

    seats, steer = parts.interior(b, spec, Y, float(abs(Pi[rows[len(rows) // 2], jw[1]][0])) - 0.01,
                                  belt_z(cab0 + 0.3), zf)

    # colliders: the block's bounds first, then the greenhouse
    ztop = float(P[..., 2].max())
    zs_mid = float(sh.c["zs"](np.array([L / 2]))[0])
    b.collider((-hw, Y(0) - 0.05, spec["wheel_r"] * 0.6), (hw, Y(spec["L"]) + 0.05, zs_mid))
    if "glass" in spec and "windshield" in g:
        b.collider((-hw + 0.2, Y(g["windshield"][0]), zs_mid), (hw - 0.2, Y(g.get("backlight", (0, cab1))[1]), ztop))
    meta = dict(L=spec["L"], W=spec["W"], wheel_r=r, wheel_w=spec["wheel_w"], mass=spec.get("mass", 1400), roof_z=ztop, belt=zs_mid,
                seats=seats, steer=steer, steer_tilt=spec.get("steer_tilt", 62), lights=meta_lights, extra={},
                wheel_style=spec.get("wheel_style", "alloy"), wheel_styles=spec.get("wheel_styles"),
                panels=len(painted),
                odd_ok=sum(1 << i for i, n in enumerate(sorted(painted))
                           if n in has_faces and n.startswith(("door_", "hood", "trunk", "bumper_"))),
                windows=max([int(o.split(":")[1]) for _, o in pieces if o.startswith("glass")] or [0]),
                livery=spec.get("livery"), dual=list(spec.get("dual", ())))
    track = spec.get("track_inset", 0.03)
    half_track = spec.get("half_track")  # to the outside of each axle's tyres, where the body doesn't say
    meta["wheels"] = []
    for n, sa in enumerate(spec["axles"]):
        out = half_track[n] if half_track else float(sh.c["ww"](np.array([min(sa, L)]))[0]) - track
        meta["wheels"] += [(side * (out - spec["wheel_w"] / 2), Y(sa), r) for side in (1, -1)]
    for ex in spec.get("exhaust", ()):
        zb_tail = float(sh.c["zb"](np.array([L - 0.15]))[0])
        parts.exhaust(b, ex, Y(L) - spec.get("exhaust_in", 0.02), zb_tail - 0.03)
    if "fin" in spec:
        i = int(np.argmin(np.abs(grid.S[:, NR - 1] - spec["fin"])))
        parts.fin(b, float(P[i, NR - 1, 1]), float(P[i, NR - 1, 2]))
    if "after" in spec:
        spec["after"](b, spec, dict(sh=sh, grid=grid, P=P, N=N, Y=Y, meta=meta, on_side=on_side))
    b.car = meta
    return b
