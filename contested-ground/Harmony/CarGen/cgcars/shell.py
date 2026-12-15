"""The car body as one smooth surface: cross-sections lofted along the length, closed at the nose
and tail by rounding every section in toward a point.

Reference frame (the same as REFERENCE.md and the car specs): s is the distance back from the front
bumper, w the distance out from the centre line (the half section is built for w >= 0 and
mirrored), z the height above the ground. `to_blender` turns that into the props' Blender space
(front toward -Y, the driver's side at +X).

A section at s runs from the middle of the underside out and up the body side and over the top
to the centre line, through these key points, each a curve along the car:

    C  the underside on the centre line         (0,  zu)
    U  under the sill, a little inboard         (wu, zu)
    B  the bottom corner of the sill            (wb, zb)
    W  the waist, where the body is widest      (ww, zw)
    H  the shoulder crease                      (wh, zh)
    S  the belt: fender top, bottom of the glass (ws, zs)
    R  the rail: hood edge, pillars, roof edge  (wr, zr)
    T  the top on the centre line               (0,  zt)

Corners are rounded by a radius per key, the stretches between them can bulge, and the top
(R to T) is a crown: z = zt - (zt - zr) * (w / wr) ** crown. Every section has the same number
of points in the same order, so neighbouring sections join into a regular grid of quads.

The nose and tail: within `depth` of each end a ring point is drawn in toward a pole on the centre
line by rho = (1 - ((depth - d) / depth) ** p) ** (1 / p), d being the distance from the end, so
the tube closes like a rounded box. depth and p are given per key (a hood edge rolls over in a
few centimetres, a bumper corner sweeps round over half a metre).

After that come deformations (`warps`), smooth functions of position: the bow of the windshield
and nose in plan view, the lean of the nose, wheel arch flares.
"""
import math

import numpy as np

KEYS = ("C", "U", "B", "W", "H", "S", "R")


class Line:
    """y(x) through key points, straight between them and rounded at each: (x, y) or
    (x, y, blend), blend being the half length of the rounding along x."""

    def __init__(self, keys, blend=0.12):
        ks = sorted((float(k[0]), float(k[1]), float(k[2]) if len(k) > 2 else blend) for k in keys)
        if len(ks) == 1:
            ks = [(ks[0][0] - 1.0, ks[0][1], 0.0), (ks[0][0] + 1.0, ks[0][1], 0.0)]
        self.x = np.array([k[0] for k in ks])
        self.y = np.array([k[1] for k in ks])
        h = np.array([k[2] for k in ks])
        seg = np.diff(self.x)
        self.m = np.diff(self.y) / seg
        lim = np.zeros_like(h)
        lim[1:-1] = 0.5 * np.minimum(seg[:-1], seg[1:])
        self.h = np.minimum(h, lim)

    def __call__(self, x):
        x = np.asarray(x, float)
        i = np.clip(np.searchsorted(self.x, x) - 1, 0, len(self.x) - 2)
        y = self.y[i] + self.m[i] * (x - self.x[i])
        for k in range(1, len(self.x) - 1):
            h = self.h[k]
            if h <= 0:
                continue
            d = np.abs(x - self.x[k])
            y = y + np.where(d < h, (self.m[k] - self.m[k - 1]) * (h - d) ** 2 / (4 * h), 0.0)
        return y


def curve(v, blend=0.12):
    """A Line from a number, a list of keys, or a ready function."""
    if callable(v):
        return v
    if isinstance(v, (int, float)):
        c = float(v)
        return lambda x: np.full(np.shape(x), c)
    return Line(v, blend)


def smoothstep(x, lo, hi):
    t = np.clip((np.asarray(x, float) - lo) / (hi - lo), 0.0, 1.0)
    return t * t * (3 - 2 * t)


class Shell:
    """The surface. See the module text; `spec` keys are listed in car.py."""

    # points along each stretch between two corners, as fractions of its straight part
    FRACS = {
        "CU": (0.14, 0.28, 0.42, 0.56, 0.7, 0.85),
        "UB": (0.5,),
        "BW": (0.2, 0.4, 0.6, 0.8),
        "WH": (0.25, 0.5, 0.75),
        "HS": (0.5,),
        "SR": (0.045, 0.09, 0.26, 0.42, 0.58, 0.74, 0.91, 0.955),
    }
    # points round each corner
    NFIL = {"U": 1, "B": 4, "W": 4, "H": 3, "S": 3, "R": 5}
    # points across the top, as fractions from the end of the rail's rounding to the centre
    TOP = (0.035, 0.08, 0.16, 0.24, 0.33, 0.42, 0.51, 0.6, 0.7, 0.8, 0.9, 1.0)

    def __init__(self, spec):
        self.L = spec.get("shell_L", spec["L"])  # the shell's own length (a truck's cab is shorter than the truck)
        self.y0 = spec["L"] / 2  # where the middle of the whole vehicle is
        g = spec["lines"]
        self.c = {k: curve(g[k]) for k in ("wu", "zu", "wb", "zb", "ww", "zw", "wh", "zh", "ws", "zs", "wr", "zr", "zt")}
        self.radius = {k: curve(spec.get("radius", {}).get(k, d)) for k, d in
                       (("U", 0.0), ("B", 0.04), ("W", 0.6), ("H", 0.03), ("S", 0.02), ("R", 0.05))}
        self.bulge = dict(CU=0.0, UB=0.0, BW=0.02, WH=0.01, HS=0.0, SR=0.012)
        self.bulge.update(spec.get("bulge", {}))
        self.crown = curve(spec.get("crown", 2.0))
        self.fracs = dict(self.FRACS)
        self.fracs.update(spec.get("fracs", {}))
        self.top = tuple(spec.get("top_fracs", self.TOP))
        self.warps = []
        # ring layout: name -> (first index, count)
        self.blocks = {}
        n = 0

        def block(name, count):
            nonlocal n
            self.blocks[name] = (n, count)
            n += count

        block("C", 1)
        for a, b in zip(KEYS[:-1], KEYS[1:]):
            block(a + b, len(self.fracs[a + b]))
            block(b, self.NFIL[b])
        block("RT", len(self.top))
        self.NR = n
        # the caps: (depth, power) at the top, the side and the bottom, blended by the direction of
        # a ring point from the pole as seen from the end
        self.caps = [dict(pole=spec[end]["pole"], half=spec[end].get("half", 0.4), top=spec[end]["top"], side=spec[end]["side"],
                          bottom=spec[end]["bottom"]) for end in ("front", "rear")]

    @staticmethod
    def cap_shape(cap, w, z):
        """Depth and power of a cap for ring points at (w, z), before they are drawn in."""
        dz = z - cap["pole"]
        dw = w - np.clip(w, 0.0, cap["half"])
        c2 = dw * dw / np.maximum(dw * dw + dz * dz, 1e-12)
        dv = np.where(dz > 0, cap["top"][0], cap["bottom"][0])
        pv = np.where(dz > 0, cap["top"][1], cap["bottom"][1])
        return cap["side"][0] * c2 + dv * (1 - c2), cap["side"][1] * c2 + pv * (1 - c2)

    # ---- one ring per station -------------------------------------------------------------
    def keys(self, s):
        c = self.c
        K = np.stack([np.stack([np.zeros_like(s), c["zu"](s)], -1)] +
                     [np.stack([c["w" + k](s), c["z" + k](s)], -1) for k in ("u", "b", "w", "h", "s", "r")], 1)
        return K, c["zt"](s)

    def ring(self, s):
        """Sections at stations s (M,), before the caps and warps: points (M, NR, 2) as (w, z) and
        the top fraction (M, NR): 0 up to the rail, rising to 1 on the centre line."""
        s = np.atleast_1d(np.asarray(s, float))
        M = len(s)
        K, zt = self.keys(s)
        pc = self.crown(s)
        last = len(KEYS) - 1
        wr, zr = K[:, last, 0], K[:, last, 1]
        seg = K[:, 1:] - K[:, :-1]
        length = np.maximum(np.linalg.norm(seg, axis=-1), 1e-6)
        d = seg / length[..., None]
        # the top's tangent at R, heading inboard
        dtop = np.stack([-wr, pc * (zt - zr)], -1)
        ltop = np.maximum(np.linalg.norm(dtop, axis=-1), 1e-6)
        dtop = dtop / ltop[:, None]
        P = np.zeros((M, self.NR, 2))
        ftop = np.zeros((M, self.NR))
        P[:, 0] = K[:, 0]
        start = K[:, 0]  # where the current stretch begins (after the previous corner's rounding)
        for k in range(1, last + 1):
            key = KEYS[k]
            din = d[:, k - 1]
            dout = d[:, k] if k < last else dtop
            lin = length[:, k - 1]
            lout = length[:, k] if k < last else 0.5 * wr
            cosang = np.clip((din * dout).sum(-1), -1.0, 1.0)
            half = np.arccos(cosang) / 2
            t = self.radius[key](s) * np.tan(half)
            t = np.minimum(t, 0.45 * np.minimum(lin, lout))
            A = K[:, k] - din * t[:, None]
            Bp = K[:, k] + dout * t[:, None]
            # the stretch before this corner
            name = KEYS[k - 1] + key
            a0, cnt = self.blocks[name]
            fr = np.array(self.fracs[name])
            span = A - start
            slen = np.linalg.norm(span, axis=-1)
            nrm = np.stack([din[:, 1], -din[:, 0]], -1)  # outward
            off = self.bulge[name] * 4 * fr * (1 - fr)
            P[:, a0:a0 + cnt] = start[:, None] + span[:, None] * fr[None, :, None] + nrm[:, None] * (off[None] * slen[:, None])[..., None]
            # the corner: an arc from A to Bp (a rational quadratic with the key as control point)
            a0, cnt = self.blocks[key]
            tau = np.linspace(0, 1, cnt)
            wgt = np.cos(half)[:, None]
            b0 = (1 - tau) ** 2
            b1 = 2 * tau * (1 - tau) * wgt
            b2 = tau ** 2
            den = b0 + b1 + b2
            P[:, a0:a0 + cnt] = (b0[..., None] * A[:, None] + b1[..., None] * K[:, k][:, None] + b2[..., None] * Bp[:, None]) / den[..., None]
            start = Bp
        # the top: the crown from where the rail's rounding ends to the centre line
        a0, cnt = self.blocks["RT"]
        f0 = np.clip(1 - start[:, 0] / np.maximum(wr, 1e-6), 0.0, 0.9)
        f = f0[:, None] + (1 - f0[:, None]) * np.array(self.top)[None]
        P[:, a0:a0 + cnt, 0] = wr[:, None] * (1 - f)
        P[:, a0:a0 + cnt, 1] = zt[:, None] - (zt - zr)[:, None] * (1 - f) ** pc[:, None]
        ftop[:, a0:a0 + cnt] = f
        return P, ftop

    # ---- the surface ----------------------------------------------------------------------------
    def eval(self, s, u):
        """Points (.., 3) as (x, w, z) at stations s and ring coordinates u: 0 on the top centre
        line, running down the driver's side to NR - 1 under the sill and down the other side to
        -(NR - 1). u may be fractional."""
        s = np.asarray(s, float)
        u = np.asarray(u, float)
        shape = s.shape
        sf, uf = s.ravel(), u.ravel()
        side = np.where(uf < 0, -1.0, 1.0)
        ua = np.clip(self.NR - 1 - np.abs(uf), 0, self.NR - 1)
        P, ftop = self.ring(sf)
        i0 = np.minimum(np.floor(ua).astype(int), self.NR - 2)
        t = ua - i0
        rows = np.arange(len(sf))
        p = P[rows, i0] * (1 - t)[:, None] + P[rows, i0 + 1] * t[:, None]
        f = ftop[rows, i0] * (1 - t) + ftop[rows, i0 + 1] * t
        w, z = p[:, 0], p[:, 1]
        for cap, dist in ((self.caps[0], sf), (self.caps[1], self.L - sf)):
            depth, power = self.cap_shape(cap, p[:, 0], p[:, 1])
            q = np.clip((depth - dist) / depth, 0.0, 1.0)
            rho = (1 - q ** power) ** (1 / power)
            pw = np.clip(w, 0.0, cap["half"])
            w = pw + (w - pw) * rho
            z = cap["pole"] + (z - cap["pole"]) * rho
        x = sf.copy()
        for warp in self.warps:
            dx, dw, dz = warp(x, w, z, f, sf)
            x, w, z = x + dx, w + dw, z + dz
        return np.stack([x, w * side, z], -1).reshape(*shape, 3)

    def to_blender(self, p):
        """(x back from the front, w out to the driver's side, z) -> Blender (X, Y, Z)."""
        p = np.asarray(p)
        return np.stack([p[..., 1], p[..., 0] - self.y0, p[..., 2]], -1)

    # ---- where things are on the ring -------------------------------------------------------------
    def at(self, name, k=0):
        """Ring index of point k of a block (negative k counts from its end)."""
        a, cnt = self.blocks[name]
        return a + (k if k >= 0 else cnt + k)


def stations(shell, body_step=0.07, fine=(), fine_step=0.028, exact=(), cap_rings=15, min_gap=0.012):
    """The station of every grid vertex, (rows, NR). Inside a cap a row is one scale of the ring (so
    the rows are rounded copies of the section closing on the pole, each ring point at the station
    that gives it that scale); a few rows then straighten out into flat sections, which run along
    the body at an even step, a finer one inside each (s0, s1) of `fine` (wheel arches), and
    through the exact stations asked for (door seams, pillar edges)."""
    L = shell.L
    rhos = np.linspace(0.0, 1.0, cap_rings + 1) ** 0.8
    rows_f, rows_r = [], []
    ends = []
    for cap, rows, at in ((shell.caps[0], rows_f, 0.3), (shell.caps[1], rows_r, L - 0.3)):
        ring, _ = shell.ring(np.array([at]))
        depth, power = shell.cap_shape(cap, ring[0, :, 0], ring[0, :, 1])
        for rho in rhos:
            rows.append(depth * (1 - (1 - rho ** power) ** (1 / power)))
        flat = depth.max() + 0.02
        n = max(2, int(math.ceil((depth.max() - depth.min()) / body_step)))
        for k in range(1, n):
            rows.append(depth + (flat - depth) * k / n)
        ends.append(flat)
    s0, s1 = ends[0], L - ends[1]
    pts = [s0]
    s = s0
    while s < s1 - 1e-6:
        step = body_step
        for a, b in fine:
            if a - body_step <= s <= b:
                step = fine_step
        s = min(s + step, s1)
        pts.append(s)
    wanted = sorted(e for e in exact if s0 + min_gap < e < s1 - min_gap)
    exact = []
    for e in wanted:  # two asked for at (nearly) the same place are one
        if not exact or e - exact[-1] > min_gap:
            exact.append(e)
    keep = [p for p in pts if all(abs(p - e) > min_gap for e in exact)]
    body = sorted(keep + list(exact))
    nr = shell.NR
    return np.array(rows_f + [np.full(nr, v) for v in body] + [L - r for r in reversed(rows_r)])


class Grid:
    """Sections joined into a grid of quads: vertex (i, j) is station S[i, j] and ring coordinate
    U[i, j]. Both start regular and can be nudged per vertex (`snap`) so that grid lines follow an
    outline drawn in a side, front, rear or top view; the vertex stays on the surface."""

    def __init__(self, shell, st):
        self.shell = shell
        nr = shell.NR
        js = np.arange(-(nr - 1), nr)
        st = np.asarray(st, float)
        self.S = st[:, nr - 1 - np.abs(js)]
        self.U = np.repeat(js[None].astype(float), len(st), 0)
        self.half = nr - 1 - np.abs(js)  # ring index of each column
        self.side = np.sign(js)  # -1 the passenger's side, +1 the driver's, 0 the centre line
        self.locked = np.zeros(self.S.shape, bool)  # vertices an outline has already placed

    def points(self):
        return self.shell.eval(self.S, self.U)

    def project(self, p, view):
        """A view's plane: "side" (x, z), "front" / "rear" (w, z), "top" (x, w), and the wrapped
        views "wrapf" / "wrapr", which unroll a nose or tail and the corners beside it: across is
        the distance out from the centre line plus the distance back from that end."""
        if view == "side":
            return p[..., 0], p[..., 2]
        if view in ("front", "rear"):
            return p[..., 1], p[..., 2]
        if view == "wrapf":
            return np.sign(p[..., 1]) * (np.abs(p[..., 1]) + p[..., 0]), p[..., 2]
        if view == "wrapr":
            return np.sign(p[..., 1]) * (np.abs(p[..., 1]) + self.shell.L - p[..., 0]), p[..., 2]
        return p[..., 0], p[..., 1]

    def _move(self, ii, jj, target, view, iters=6):
        """Slide vertices (ii, jj) over the surface until they sit on `target` in the view's plane,
        without leaving the grid cell around them."""
        s0, u0 = self.S[ii, jj].copy(), self.U[ii, jj].copy()
        s, u = s0.copy(), u0.copy()
        s_lo = self.S[np.maximum(ii - 1, 0), jj]
        s_hi = self.S[np.minimum(ii + 1, self.S.shape[0] - 1), jj]
        # steps for the slopes: small beside the rows they sit between (a cap's first rings are
        # micrometres apart along the car), and back into the ring at its last column
        ds = np.clip(0.2 * np.minimum(np.abs(s_hi - s0), np.abs(s0 - s_lo)), 1e-9, 1e-3)
        ds = np.where(ds < 1e-8, np.clip(0.2 * np.maximum(np.abs(s_hi - s0), np.abs(s0 - s_lo)), 1e-9, 1e-3), ds)
        du = np.where(u0 + 0.02 > self.shell.NR - 1, -0.02, 0.02)
        for _ in range(iters):
            p0 = np.stack(self.project(self.shell.eval(s, u), view), -1)
            ps = np.stack(self.project(self.shell.eval(s + ds, u), view), -1)
            pu = np.stack(self.project(self.shell.eval(s, u + du), view), -1)
            J = np.stack([(ps - p0) / ds[:, None], (pu - p0) / du[:, None]], -1)
            r = target - p0
            det = J[:, 0, 0] * J[:, 1, 1] - J[:, 0, 1] * J[:, 1, 0]
            ok = np.abs(det) > 1e-9
            det = np.where(ok, det, 1.0)
            dsv = np.where(ok, (r[:, 0] * J[:, 1, 1] - r[:, 1] * J[:, 0, 1]) / det, 0.0)
            duv = np.where(ok, (J[:, 0, 0] * r[:, 1] - J[:, 1, 0] * r[:, 0]) / det, 0.0)
            # stay well inside the neighbouring grid lines
            lo_s, hi_s = np.minimum(s_lo, s_hi), np.maximum(s_lo, s_hi)
            s = np.clip(s + np.clip(dsv, -0.05, 0.05), lo_s + 0.2 * (s0 - lo_s), hi_s - 0.2 * (hi_s - s0))
            u = np.clip(u + np.clip(duv, -0.5, 0.5), u0 - 0.8, u0 + 0.8)
            u = np.clip(u, -(self.shell.NR - 1), self.shell.NR - 1)
        self.S[ii, jj], self.U[ii, jj] = s, u

    def snap(self, poly, view, mask, reach=0.75, iters=6, corners=35.0):
        """Make grid lines follow a closed outline drawn in a view's plane. First each sharp corner
        of the outline (turning more than `corners` degrees) takes the nearest vertex, so corners
        stay corners; then wherever a grid edge between two masked vertices crosses the outline,
        the nearer end moves onto it. Vertices stay on the surface. Returns (inside, on): the
        masked vertices inside the outline and the ones now on it. reach is how far a vertex may
        move, as a fraction of the edge it sits on."""
        poly = np.asarray(poly, float)
        closed = np.vstack([poly, poly[:1]])
        q = np.stack(self.project(self.points(), view), -1)
        pick = np.zeros(mask.shape, bool)
        free = ~self.locked
        # corners first
        prev, nxt = np.roll(poly, 1, axis=0), np.roll(poly, -1, axis=0)
        d0, d1 = poly - prev, nxt - poly
        l0, l1 = np.linalg.norm(d0, axis=-1), np.linalg.norm(d1, axis=-1)
        cosang = (d0 * d1).sum(-1) / np.maximum(l0 * l1, 1e-12)
        sharp = np.degrees(np.arccos(np.clip(cosang, -1, 1))) > corners
        if sharp.any():
            cand = mask & free
            ci, cj = np.nonzero(cand)
            if len(ci):
                cq = q[ci, cj]
                # how big the grid is around each candidate, from its neighbours in the view
                ni, nj = mask.shape
                step = np.maximum(np.linalg.norm(q[np.minimum(ci + 1, ni - 1), cj] - q[np.maximum(ci - 1, 0), cj], axis=-1),
                                  np.linalg.norm(q[ci, np.minimum(cj + 1, nj - 1)] - q[ci, np.maximum(cj - 1, 0)], axis=-1)) / 2
                taken = np.zeros(len(ci), bool)
                mi, mj, mt = [], [], []
                for c in poly[sharp]:
                    d = np.linalg.norm(cq - c, axis=-1)
                    d = np.where(taken, np.inf, d)
                    k = int(np.argmin(d))
                    if d[k] < 0.8 * max(step[k], 1e-6):
                        taken[k] = True
                        mi.append(ci[k])
                        mj.append(cj[k])
                        mt.append(c)
                if mi:
                    mi, mj = np.array(mi), np.array(mj)
                    self._move(mi, mj, np.array(mt), view, iters)
                    pick[mi, mj] = True
                    free = free & ~pick
                    q = np.stack(self.project(self.points(), view), -1)
        inside = inside_polygon(q, poly) & mask
        near, dist = closest_on_polyline(q.reshape(-1, 2), closed)
        dist = dist.reshape(q.shape[:2])
        near = near.reshape(*q.shape[:2], 2)
        # a vertex an earlier outline placed that lies on this one too is on both (two shapes that
        # share an edge or a corner): it stays where it is and nothing next to it moves for it
        held = mask & self.locked & ~pick & (dist < 0.004)
        edge_pick = np.zeros(mask.shape, bool)
        # where each moved vertex goes: the point at which its edge crosses the outline (the
        # outline's nearest point can be on another side of a corner), the nearer if it has two
        goal = near.copy()
        goal_d = np.full(mask.shape, np.inf)
        for axis in (0, 1):
            a = [slice(None)] * 2
            b = [slice(None)] * 2
            a[axis], b[axis] = slice(0, -1), slice(1, None)
            a, b = tuple(a), tuple(b)
            cross = (inside[a] != inside[b]) & mask[a] & mask[b] & ~pick[a] & ~pick[b] & ~held[a] & ~held[b]
            length = np.linalg.norm(q[a] - q[b], axis=-1)
            # the nearer end moves, unless an earlier outline already holds it
            can_a = free[a] & (dist[a] < reach * length)
            can_b = free[b] & (dist[b] < reach * length)
            first = can_a & ((dist[a] <= dist[b]) | ~can_b)
            pa = np.zeros(mask.shape, bool)
            pb = np.zeros(mask.shape, bool)
            pa[a] = cross & first
            pb[b] = cross & ~first & can_b
            edge_pick |= pa | pb
            ci, cj = np.nonzero(cross)
            if len(ci):
                qa, qb = q[a][ci, cj], q[b][ci, cj]
                hit = crossing(qa, qb, closed)
                for sel, (di, dj) in ((first[ci, cj], (0, 0)), (~first[ci, cj] & can_b[ci, cj], (int(axis == 0), int(axis == 1)))):
                    vi, vj = ci[sel] + di, cj[sel] + dj
                    h = hit[sel]
                    d = np.linalg.norm(h - q[vi, vj], axis=-1)
                    ok = np.isfinite(d) & (d < goal_d[vi, vj])
                    goal[vi[ok], vj[ok]] = h[ok]
                    goal_d[vi[ok], vj[ok]] = d[ok]
        ii, jj = np.nonzero(edge_pick)
        if len(ii):
            self._move(ii, jj, goal[ii, jj], view, iters)
        pick |= edge_pick | held
        self.locked |= pick
        return inside & ~pick, pick


def crossing(qa, qb, poly):
    """Where each segment qa -> qb (N, 2) first crosses a polyline (M, 2); nan where it doesn't."""
    out = np.full(qa.shape, np.nan)
    best = np.full(len(qa), np.inf)
    d = qb - qa
    for k in range(len(poly) - 1):
        p, r = poly[k], poly[k + 1] - poly[k]
        den = d[:, 0] * r[1] - d[:, 1] * r[0]
        ok = np.abs(den) > 1e-12
        den = np.where(ok, den, 1.0)
        w = p - qa
        t = (w[:, 0] * r[1] - w[:, 1] * r[0]) / den
        s = (w[:, 0] * d[:, 1] - w[:, 1] * d[:, 0]) / den
        hit = ok & (t >= -1e-9) & (t <= 1 + 1e-9) & (s >= -1e-9) & (s <= 1 + 1e-9) & (t < best)
        out[hit] = qa[hit] + d[hit] * t[hit, None]
        best = np.where(hit, t, best)
    return out


def closest_on_polyline(q, poly):
    """For points q (N, 2): the closest point on a polyline (M, 2) and its distance."""
    a, b = poly[:-1], poly[1:]
    ab = b - a
    ab2 = np.maximum((ab * ab).sum(-1), 1e-12)
    best = np.full(len(q), np.inf)
    out = np.zeros_like(q)
    for k in range(len(a)):
        t = np.clip(((q - a[k]) * ab[k]).sum(-1) / ab2[k], 0, 1)
        c = a[k] + ab[k] * t[:, None]
        d = np.linalg.norm(q - c, axis=-1)
        m = d < best
        best = np.where(m, d, best)
        out[m] = c[m]
    return out, best


def inside_polygon(q, poly):
    """Even-odd test of points q (.., 2) against a closed polygon (M, 2)."""
    q = np.asarray(q, float)
    x, y = q[..., 0], q[..., 1]
    inside = np.zeros(x.shape, bool)
    n = len(poly)
    for k in range(n):
        x0, y0 = poly[k]
        x1, y1 = poly[(k + 1) % n]
        cond = (y0 > y) != (y1 > y)
        with np.errstate(divide="ignore", invalid="ignore"):
            xi = x0 + (y - y0) * (x1 - x0) / (y1 - y0)
        inside ^= cond & (x < xi)
    return inside


def soften(poly, rounds=2, radius=0.02):
    """Round a closed polygon's corners: each is cut back by rounds * radius metres along its two
    edges (never more than 0.4 of either) and replaced by a short arc."""
    pts = np.asarray(poly, float)
    r = rounds * radius
    prev, nxt = np.roll(pts, 1, axis=0), np.roll(pts, -1, axis=0)
    out = []
    for p, a, c in zip(pts, prev, nxt):
        da, dc = a - p, c - p
        la, lc = np.linalg.norm(da), np.linalg.norm(dc)
        if la < 1e-9 or lc < 1e-9:
            out.append(p)
            continue
        t = min(r, 0.4 * la, 0.4 * lc)
        p0, p1 = p + da / la * t, p + dc / lc * t
        for k in (0.0, 0.5, 1.0):
            # a quadratic through the two cut points, pulled toward the corner
            out.append((1 - k) ** 2 * p0 + 2 * k * (1 - k) * p + k ** 2 * p1)
    return np.array(out)


def circle(cx, cy, r, n=64):
    a = np.linspace(0, 2 * math.pi, n, endpoint=False)
    return np.stack([cx + r * np.cos(a), cy + r * np.sin(a)], -1)


def rounded_rect(x0, y0, x1, y1, r, n=6):
    """A closed outline, counter-clockwise, corners rounded by r."""
    r = min(r, (x1 - x0) / 2, (y1 - y0) / 2)
    pts = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return np.array(pts)
