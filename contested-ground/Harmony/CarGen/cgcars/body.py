"""A parametric car body built from a handful of profiles, on top of cgarcade's Builder.

Blender space, metres: the origin is the middle of the car on the ground and the front faces
-Y, so +X is the car's left (the driver's side) and -X its right. In Unity (see make.py) that is
front +Z and the driver at -X, the same as the game's own 4x4.

The body is three kinds of piece:

- two side slabs (the outer skin from sill to beltline, with the wheel arches cut out), whose
  inner faces are the door cards inside the cabin;
- a core between them (no arches, so its sides are the wheel housings seen through the
  arches), whose top is the hood, the cabin floor, and the trunk or bed;
- a greenhouse above the beltline made of pillars and a roof slab, with the windows left open:
  the glass is gone, so a driver in first person can see out.
"""
import math

from mathutils import Vector


def lerp(a, b, t):
    return a + (b - a) * t


def z_on(line, y):
    """Height of a (y, z) polyline (sorted by y) at y."""
    if y <= line[0][0]:
        return line[0][1]
    for (y0, z0), (y1, z1) in zip(line, line[1:]):
        if y0 <= y <= y1:
            return z0 if y1 == y0 else lerp(z0, z1, (y - y0) / (y1 - y0))
    return line[-1][1]


def arch_points(ax, za, r, zs, n=12):
    """The top of a wheel arch cut into a slab whose bottom is at zs: (y, z) from front to rear."""
    dz = za - zs
    dx = math.sqrt(max(r * r - dz * dz, 0.0))
    a0 = math.atan2(-dz, -dx)  # just below the left horizontal
    a1 = math.atan2(-dz, dx)
    a0 = a0 + 2 * math.pi if a0 < 0 else a0
    pts = []
    for i in range(n + 1):
        a = lerp(a0, a1, i / n)
        pts.append((ax + r * math.cos(a), za + r * math.sin(a)))
    return pts


def slab(b, top, zs, x0, x1, mat, arches=(), caps="LR", skip_edges=None, edge_mats=None, cap_mat=None):
    """Extrude a side outline along x from x0 to x1. top: (y, z) from the front bottom corner over
    the top to the rear bottom corner. arches: (axle y, axle z, radius) cut up from the bottom."""
    bottom = [(top[0][0], zs)]
    for ax, za, r in sorted(arches):
        bottom += arch_points(ax, za, r, zs)
    bottom.append((top[-1][0], zs))
    # outline counter-clockwise seen from +x (y to the right, z up): bottom front to rear, then
    # the top from rear to front
    outline = bottom + list(reversed(top))
    clean = [outline[0]]
    for p in outline[1:]:
        if (Vector(p) - Vector(clean[-1])).length > 1e-5:
            clean.append(p)
    if (Vector(clean[0]) - Vector(clean[-1])).length < 1e-5:
        clean.pop()
    b.extrude(clean, x0, x1, mat, cap_mat=cap_mat, caps=caps, edge_mats=edge_mats or {}, texel=1.0)
    return clean


def rounded(b, build, radius=0.05, segs=3, min_angle=25.0, keep=None, cuts=(), sharp=35.0):
    """Build a piece into a scratch mesh with build(scratch_builder), weld it, round its convex
    edges sharper than min_angle and copy it into b. keep(edge) -> False leaves an edge sharp.

    cuts: (axis, value) planes to slice the piece along afterwards, so its big flat panels have
    vertices for car.shape() to bend. The piece shades smooth, with edges sharper than `sharp`
    degrees kept hard."""
    import bmesh

    from cgarcade.build import Builder

    tmp = Builder(b.name + "_tmp")
    tmp.specs = b.specs
    build(tmp)
    bm = tmp.bm
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.normal_update()
    edges = []
    for e in bm.edges:
        if len(e.link_faces) != 2:
            continue
        f1, f2 = e.link_faces
        if f1.normal.angle(f2.normal, 0.0) < math.radians(min_angle):
            continue
        # convex: the second face's middle is behind the first face's plane
        if (f2.calc_center_median() - f1.calc_center_median()).dot(f1.normal) > 1e-6:
            continue
        if keep is not None and not keep(e):
            continue
        edges.append(e)
    new_faces = set()
    if edges:
        res = bmesh.ops.bevel(bm, geom=edges, offset=radius, segments=segs, profile=0.5, affect="EDGES",
                              clamp_overlap=True, harden_normals=False)
        new_faces = set(res["faces"])
        bm.normal_update()
        # a rounded edge takes the material of the side it turns most like (bevel copies one
        # neighbour's at random, which put the core's dark sides on the trunk's rounded edge)
        todo = set(new_faces)
        while todo:
            done = []
            for f in todo:
                best, best_dot = None, -2.0
                for e in f.edges:
                    for g in e.link_faces:
                        if g is f or g in todo:
                            continue
                        d = g.normal.dot(f.normal)
                        if d > best_dot:
                            best, best_dot = g, d
                if best is not None and best_dot > 0.3:
                    f.material_index = best.material_index
                    done.append(f)
            if not done:
                break
            todo.difference_update(done)
    for axis, value in cuts:
        no = Vector((1, 0, 0)) if axis == "x" else Vector((0, 1, 0)) if axis == "y" else Vector((0, 0, 1))
        co = no * value
        geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=no)
    bm.normal_update()
    hard = set()
    for e in bm.edges:
        if len(e.link_faces) != 2 or e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0) > math.radians(sharp):
            hard.add((e.verts[0], e.verts[1]))
    texel = bm.faces.layers.float.get("texel")
    vmap = {v: b.bm.verts.new(b._p(v.co)) for v in bm.verts}
    flip = b._flipped()
    for f in bm.faces:
        vs = [vmap[v] for v in f.verts]
        if flip:
            vs.reverse()
        try:
            nf = b.bm.faces.new(vs)
        except ValueError:
            continue
        key = tmp.slots[f.material_index] if f.material_index < len(tmp.slots) else tmp.slots[0]
        nf.material_index = b.slot(key)
        nf.smooth = True
        nf[b.texel] = f[texel] if texel else 1.0
    for v0, v1 in hard:
        e = b.bm.edges.get((vmap[v0], vmap[v1]))
        if e is not None:
            e.smooth = False
    tmp.bm.free()


def bar(b, p0, p1, w, t, mat, up=(0, 0, 1), texel=1.0):
    """A box of section w x t from p0 to p1 (3D). w lies across `up` x direction, t along the
    remaining axis."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    length = d.length
    if length < 1e-6:
        return
    f = d / length
    u = Vector(up)
    s = f.cross(u)
    if s.length < 1e-6:
        s = f.orthogonal()
    s.normalize()
    u = s.cross(f).normalized()
    hw, ht = w / 2, t / 2
    corners = []
    for p in (p0, p1):
        corners.append([p + s * a * hw + u * c * ht for a, c in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    a, c = corners
    # sides (counter-clockwise from outside)
    for i in range(4):
        j = (i + 1) % 4
        b.face([a[i], a[j], c[j], c[i]], mat, texel=texel)
    b.face([a[3], a[2], a[1], a[0]], mat, texel=texel * 0.5)
    b.face([c[0], c[1], c[2], c[3]], mat, texel=texel * 0.5)


def prism(b, outer, inner, mat, inner_mat=None, edge_mat=None, texel=1.0, closed_edges=True):
    """A thin panel: two matching loops of 3D points (outer counter-clockwise seen from outside,
    inner the same points pushed inward), joined round the edge."""
    n = len(outer)
    b.face(outer, mat, texel=texel)
    b.face(list(reversed(inner)), inner_mat or mat, texel=texel * 0.7)
    if closed_edges:
        for i in range(n):
            j = (i + 1) % n
            b.face([outer[j], outer[i], inner[i], inner[j]], edge_mat or mat, texel=texel * 0.5)


class Greenhouse:
    """The part above the beltline. Side view: the windshield runs from (ws, belt) up to
    (roof_f, roof_z - arc), the roof arcs up to roof_z in the middle and back down to
    (roof_r, roof_z - arc), and the back drops to (rw, back_z). The sides lean in from half width
    xb at the beltline to xr at the roof; crown is how much the roof rises across."""

    def __init__(self, ws, roof_f, roof_r, rw, belt, roof_z, xb, xr, back_z=None, crown=0.03, arc=0.0, arc_r=None,
                 ramp=0.5, ramp_r=None):
        self.ws, self.roof_f, self.roof_r, self.rw = ws, roof_f, roof_r, rw
        self.belt, self.roof_z, self.xb, self.xr = belt, roof_z, xb, xr
        self.back_z = belt if back_z is None else back_z
        self.crown = crown
        # the roof rises arc over the first `ramp` of its length, stays flat, and falls arc_r over
        # the last ramp_r (both halves by default: one arc, like a sedan's)
        self.arc, self.arc_r = arc, arc if arc_r is None else arc_r
        self.ramp, self.ramp_r = ramp, ramp if ramp_r is None else ramp_r
        self.roof_end = roof_z - arc
        self.roof_end_r = roof_z - self.arc_r

    def x_at(self, z):
        t = (z - self.belt) / (self.roof_z - self.belt)
        return lerp(self.xb, self.xr, max(0.0, min(1.0, t)))

    def side_point(self, y, z, side, inset=0.0):
        """A point on the leaning side surface (side +1 or -1), pushed `inset` inward."""
        return Vector((side * (self.x_at(z) - inset), y, z))

    def rz(self, y):
        """Height of the roof's side edge at y (between roof_f and roof_r)."""
        u = (y - self.roof_f) / (self.roof_r - self.roof_f)
        u = max(0.0, min(1.0, u))
        if u < self.ramp:
            return self.roof_z - self.arc * (1 - u / self.ramp) ** 2
        if u > 1 - self.ramp_r:
            return self.roof_z - self.arc_r * ((u - (1 - self.ramp_r)) / self.ramp_r) ** 2
        return self.roof_z

    def top_z(self, y):
        """Height of the greenhouse outline at y."""
        if y <= self.ws:
            return self.belt
        if y < self.roof_f:
            return lerp(self.belt, self.roof_end, (y - self.ws) / (self.roof_f - self.ws))
        if y <= self.roof_r:
            return self.rz(y)
        if y < self.rw:
            return lerp(self.roof_end_r, self.back_z, (y - self.roof_r) / (self.rw - self.roof_r))
        return self.back_z

    def roof(self, b, mat, under, t=0.05, overhang=0.0):
        """The roof skin, arched along and crowned across, with its headliner underneath."""
        nx, ny = 6, 8
        y0, y1 = self.roof_f - overhang, self.roof_r + overhang
        xs = [lerp(-self.xr, self.xr, i / nx) for i in range(nx + 1)]
        ys = [lerp(y0, y1, j / ny) for j in range(ny + 1)]

        def top(i, j):
            return Vector((xs[i], ys[j], self.rz(ys[j]) + self.crown * (1 - (2 * i / nx - 1) ** 2)))

        def bot(i, j):
            return Vector((xs[i], ys[j], self.rz(ys[j]) - t))

        for j in range(ny):
            for i in range(nx):
                f = b.face([top(i, j), top(i + 1, j), top(i + 1, j + 1), top(i, j + 1)], mat)
                f.smooth = True
                f = b.face([bot(i, j + 1), bot(i + 1, j + 1), bot(i + 1, j), bot(i, j)], under, texel=0.6)
                f.smooth = True
            # side rails
            b.face([bot(nx, j), bot(nx, j + 1), top(nx, j + 1), top(nx, j)], mat, texel=0.5)
            b.face([bot(0, j + 1), bot(0, j), top(0, j), top(0, j + 1)], mat, texel=0.5)
        # front and back edges
        for i in range(nx):
            b.face([bot(i, 0), bot(i + 1, 0), top(i + 1, 0), top(i, 0)], mat, texel=0.5)
            b.face([bot(i + 1, ny), bot(i, ny), top(i, ny), top(i + 1, ny)], mat, texel=0.5)

    def side_panel(self, b, pts_yz, mat, inner, t=0.05):
        """A solid piece of the side (a pillar, or a closed panel on a van), both sides of the car.
        pts_yz: its outline in side view, counter-clockwise seen from +x."""
        for side in (-1, 1):
            outer = [self.side_point(y, z, side) for y, z in pts_yz]
            inn = [self.side_point(y, z, side, t) for y, z in pts_yz]
            if side < 0:
                outer.reverse()
                inn.reverse()
            prism(b, outer, inn, mat, inner_mat=inner)

    def a_pillar(self, b, mat, inner, w=0.075):
        y0, y1 = self.ws, self.roof_f
        self.side_panel(b, [(y0, self.belt), (y0 + w * 1.6, self.belt), (y1 + w, self.rz(y1 + w)), (y1, self.roof_end)], mat, inner)

    def b_pillar(self, b, mat, inner, y, w=0.09):
        self.side_panel(b, [(y - w / 2, self.belt), (y + w / 2, self.belt), (y + w / 2, self.top_z(y + w / 2)),
                            (y - w / 2, self.top_z(y - w / 2))], mat, inner)

    def c_pillar(self, b, mat, inner, w_belt=0.35, w_roof=0.12):
        """The rear pillar along the back slope (a wide one hides the rear seat, as on a sedan)."""
        yr, yb = self.roof_r, self.rw
        self.side_panel(b, [(yb - w_belt, self.belt), (yb, self.back_z), (yr, self.roof_end_r), (yr - w_roof, self.rz(yr - w_roof))],
                        mat, inner)

    def windshield_frame(self, b, mat, w=0.06, t=0.05):
        """The bars across the bottom (cowl) and top of the windshield opening."""
        zb = self.belt + 0.02
        bar(b, (-self.xb + 0.03, self.ws + 0.03, zb), (self.xb - 0.03, self.ws + 0.03, zb), w, t, mat)
        bar(b, (-self.xr, self.roof_f + 0.02, self.roof_end - 0.04), (self.xr, self.roof_f + 0.02, self.roof_end - 0.04), w, t, mat)


def seat(b, x, y, z, mat, frame, w=0.5, depth=0.5, back=0.5, recline=14, bench=False):
    """A car seat facing -y: cushion on a frame, a reclined back with a headrest."""
    cz = z
    b.box((x - w / 2 + 0.04, y - depth / 2 + 0.05, cz - 0.16), (x + w / 2 - 0.04, y + depth / 2 - 0.05, cz - 0.06), frame, skip="", texel=0.4)
    b.rbox((x - w / 2, y - depth / 2, cz - 0.07), (x + w / 2, y + depth / 2, cz + 0.06), 0.04, mat, segs=2, texel=0.8)
    with b.at(loc=(x, y + depth / 2 - 0.06, cz + 0.02), rot=(-recline, 0, 0)):
        b.rbox((-w / 2, -0.06, 0), (w / 2, 0.08, back), 0.045, mat, segs=2, texel=0.8)
        if not bench:
            b.rbox((-w * 0.28, -0.03, back + 0.04), (w * 0.28, 0.07, back + 0.17), 0.035, mat, segs=2, texel=0.6)
            for sx in (-0.08, 0.08):
                b.box((sx * w / 0.5 - 0.008, -0.0, back - 0.01), (sx * w / 0.5 + 0.008, 0.02, back + 0.05), frame, texel=0.3)


class Surface:
    """Ray casts against the finished body, so lights, grilles, seams and handles can be laid
    onto its curved panels instead of stuck on as flat boxes."""

    def __init__(self, b):
        from mathutils.bvhtree import BVHTree

        b.bm.normal_update()
        self.tree = BVHTree.FromBMesh(b.bm)

    def hit(self, origin, direction, reach=3.0):
        loc, normal, _, _ = self.tree.ray_cast(Vector(origin), Vector(direction).normalized(), reach)
        return (loc, normal) if loc is not None else (None, None)


def decal(b, surf, outline, axis, sign, mat, lift=0.004, grid=(8, 4), texel=1.2, start=3.0, art=False):
    """Lay a flat outline onto the body along one axis.

    outline: four corners (u, v) in the plane across `axis` ("y": u=x, v=z, seen from the front
    or back; "x": u=y, v=z, seen from the side; "z": u=x, v=y, from above), counter-clockwise as
    seen looking along -sign*axis (that is, from where the rays start). The quad is split into a
    grid, each point cast onto the body from `start` metres out, and lifted off it by `lift` along
    the surface normal. depth > 0 also sinks the middle in (a recessed lamp or grille) by walls
    round the edge. Returns False when part of it missed the body."""
    a, bq, c, d = [Vector(p) for p in outline]
    nu, nv = grid
    ai = {"x": 0, "y": 1, "z": 2}[axis]
    pts = []
    for j in range(nv + 1):
        row = []
        for i in range(nu + 1):
            s, t = i / nu, j / nv
            p2 = (a * (1 - s) + bq * s) * (1 - t) + (d * (1 - s) + c * s) * t
            o = [0.0, 0.0, 0.0]
            if axis == "y":
                o = [p2.x, sign * start, p2.y]
            elif axis == "x":
                o = [sign * start, p2.x, p2.y]
            else:
                o = [p2.x, p2.y, sign * start]
            dirv = [0.0, 0.0, 0.0]
            dirv[ai] = -sign
            loc, n = surf.hit(o, dirv, start * 2)
            # a corner past the edge of a tapered panel: slide it in toward the middle until it lands
            k = 0
            while loc is None and k < 8:
                k += 1
                o2 = list(o)
                for ax in range(3):
                    if ax != ai:
                        o2[ax] = o[ax] * (1 - 0.02 * k) if ax == 0 else o[ax]
                loc, n = surf.hit(o2, dirv, start * 2)
            row.append((loc + n * lift, n) if loc is not None else None)
        pts.append(row)
    for j in range(nv):
        for i in range(nu):
            q = [pts[j][i], pts[j][i + 1], pts[j + 1][i + 1], pts[j + 1][i]]
            if any(p is None for p in q):
                continue
            vs = [p for p, _ in q]
            uv = [(i / nu, j / nv), ((i + 1) / nu, j / nv), ((i + 1) / nu, (j + 1) / nv), (i / nu, (j + 1) / nv)]
            n = (vs[1] - vs[0]).cross(vs[3] - vs[0])
            if n.dot(sum((m for _, m in q), Vector())) < 0:
                vs.reverse()
                uv.reverse()
            f = b.face(vs, mat, art=uv if art else None, texel=texel)
            f.smooth = True
    return True
