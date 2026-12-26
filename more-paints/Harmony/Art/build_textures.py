#!/usr/bin/env python3
"""Builds the More Paints textures from the generated surface photos in Harmony/Art/sources.

Each texture covers 2x2 block faces (1024 px, 512 px per face, like the game's own 2x2
textures). Wood planks, parquet and tiles are laid out on a pixel grid that divides 1024 so
boards and grout line up across blocks; plain surfaces (metals) are made to wrap with a
variance-preserving seam blend.

Writes, per texture, into ../Textures:
  <name>_d.jpg  colour
  <name>_n.jpg  tangent-space normal (RGB, +Y up)
  <name>_s.jpg  R metallic, G ambient occlusion, B roughness (the game's own maps use these)
and textures.xml, the list the mod reads. Paint ids and names are in ../Config.

Usage: python3 build_textures.py [name ...]     (needs numpy and pillow)
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SRC = HERE / "sources"
OUT = HERE.parents[1] / "Textures"
S = 1024  # 2 x 2 faces of 512 px


# ---------------------------------------------------------------- helpers

def load(key):
    im = Image.open(SRC / f"{key}.jpg").convert("RGB").resize((S, S), Image.LANCZOS)
    return np.asarray(im, np.float32) / 255.0


def blur(a, sigma):
    """Gaussian blur (sigma in px) that wraps at the edges, done in the frequency domain."""
    h, w = a.shape[:2]
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    k = np.exp(-2 * (math.pi * sigma) ** 2 * (fx ** 2 + fy ** 2))
    if a.ndim == 2:
        return np.fft.irfft2(np.fft.rfft2(a) * k, s=(h, w)).astype(np.float32)
    return np.stack([np.fft.irfft2(np.fft.rfft2(a[..., c]) * k, s=(h, w)) for c in range(a.shape[2])],
                    -1).astype(np.float32)


def flatten(a, radius=160, amount=0.85):
    """Removes slow lighting gradients from a photo, keeping its detail."""
    low = blur(a, radius)
    mean = a.reshape(-1, a.shape[-1]).mean(0)
    flat = a / np.maximum(low, 1e-3) * mean
    return np.clip(a + (flat - a) * amount, 0, 1)


def make_wrap(a, axes=(0, 1), band=0.5):
    """Variance-preserving blend with a half-offset copy so the image wraps on `axes`."""
    h, w = a.shape[:2]
    mean = a.reshape(-1, a.shape[-1]).mean(0) if a.ndim == 3 else a.mean()
    weight = np.ones((h, w), np.float32)
    for ax in axes:
        n = a.shape[ax]
        t = np.abs(np.arange(n) - (n - 1) / 2) / ((n - 1) / 2)  # 0 centre, 1 edge
        ramp = np.clip((1 - t) / band, 0, 1)
        ramp = ramp * ramp * (3 - 2 * ramp)
        weight *= ramp[:, None] if ax == 0 else ramp[None, :]
    b = a
    for ax in axes:
        b = np.roll(b, a.shape[ax] // 2, axis=ax)
    if a.ndim == 3:
        weight = weight[..., None]
    out = mean + (weight * (a - mean) + (1 - weight) * (b - mean)) / np.sqrt(weight ** 2 + (1 - weight) ** 2)
    return np.clip(out, 0, 1)


def grade(a, target, contrast=1.0):
    """Scales the photo so its mean colour is `target` (0-255 sRGB)."""
    target = np.array(target, np.float32) / 255.0
    mean = a.reshape(-1, 3).mean(0)
    lum = a.mean(-1, keepdims=True)
    out = a * (target / np.maximum(mean, 1e-3))
    if contrast != 1.0:
        m = out.reshape(-1, 3).mean(0)
        out = m + (out - m) * contrast
    return np.clip(out, 0, 1)


def luminance(a):
    return a[..., 0] * 0.299 + a[..., 1] * 0.587 + a[..., 2] * 0.114


def highpass(x, radius=12):
    return x - blur(x, radius)


def normals(height, strength):
    """Tangent-space normals from a height map (image rows top-down, +Y up), wrapping."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    dy = (np.roll(height, 1, 0) - np.roll(height, -1, 0)) * 0.5  # row above minus row below
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(height)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def occlusion(height, radius=4, amount=1.2):
    """Darkens creases: where the surface is below its surroundings."""
    cavity = np.clip(blur(height, radius) - height, 0, None)
    return np.clip(1 - cavity * amount, 0, 1)


GRIME = None


def grime(strength):
    """A soft dirt multiplier, mean 1."""
    global GRIME
    if GRIME is None:
        g = luminance(flatten(load("grime"), 200, 1.0))
        g = make_wrap(g[..., None])[..., 0]
        GRIME = (g - g.mean()) / max(g.std(), 1e-3)
    return np.clip(1 + GRIME * 0.12 * strength, 0.6, 1.3)[..., None]


def rng(name):
    """Same layout on every run for a given texture."""
    return np.random.default_rng(sum(map(ord, name)) * 7919)


# ---------------------------------------------------------------- layouts

def planks(name, src, boards, gap, groove, joints, tint, nails=False, depth=1.0):
    """Vertical boards side by side. Returns colour, height, a 0-1 'in a gap' mask."""
    r = rng(name)
    grain = make_wrap(flatten(src), axes=(0,))
    bw = S // boards
    color = np.zeros((S, S, 3), np.float32)
    height = np.ones((S, S), np.float32)
    gapmask = np.zeros((S, S), np.float32)
    x = np.arange(bw)
    # profile across a board: 1 on the face, falling to 0 in the gap
    edge = np.minimum(x + 0.5, bw - x - 0.5)
    prof = np.clip((edge - gap / 2) / max(groove, 0.5), 0, 1)
    prof = np.sin(prof * math.pi / 2)
    for i in range(boards):
        # Joints split the board into pieces; the last piece runs over the wrap into the first,
        # so the texture repeats without a seam.
        if joints:
            first = r.uniform(0, S / joints)
            cuts = sorted((first + k * S / joints + r.uniform(-0.25, 0.25) * S / joints) % S
                          for k in range(joints))
        else:
            cuts = []
        segs = [(cuts[k], cuts[(k + 1) % len(cuts)] + (S if k == len(cuts) - 1 else 0))
                for k in range(len(cuts))] if cuts else [(0, S)]
        x0 = i * bw
        for y0, y1 in segs:
            sx = int(r.uniform(0, S - bw))
            sy = int(r.uniform(0, S))
            strip = np.roll(grain[:, sx:sx + bw], sy, axis=0)
            if r.random() < 0.5:
                strip = strip[::-1]  # flip the board end for end
            t = 1 + r.normal(0, tint)
            hue = 1 + r.normal(0, tint * 0.1, 3)
            ys = np.arange(int(y0), int(y1)) % S
            color[ys, x0:x0 + bw] = np.clip(strip[ys] * t * hue, 0, 1)
        height[:, x0:x0 + bw] = prof[None, :]
        gapmask[:, x0:x0 + bw] = (1 - prof)[None, :]
        for y in cuts:
            yi = int(y)
            for d in range(-gap, gap + 1):
                f = 0.15 if abs(d) < max(gap, 1) else 0.6
                height[(yi + d) % S, x0:x0 + bw] *= f
                gapmask[(yi + d) % S, x0:x0 + bw] = np.maximum(gapmask[(yi + d) % S, x0:x0 + bw], 1 - f)
            if nails:
                for nx in (x0 + bw // 4, x0 + 3 * bw // 4):
                    for ny in ((yi - 10) % S, (yi + 10) % S):
                        stamp_nail(color, height, nx, ny)
    # grain relief
    height += highpass(luminance(color), 6) * 1.5 * depth
    dark = np.array([0.06, 0.05, 0.04], np.float32)
    color = color * (1 - gapmask[..., None] * 0.85) + dark * gapmask[..., None] * 0.85
    return color, height, gapmask


def stamp_nail(color, height, cx, cy, r=4):
    yy, xx = np.mgrid[-r - 1:r + 2, -r - 1:r + 2]
    d = np.sqrt(xx ** 2 + yy ** 2)
    m = np.clip(r + 0.5 - d, 0, 1)
    ys = (cy + yy) % S
    xs = (cx + xx) % S
    head = np.array([0.20, 0.16, 0.13], np.float32)
    color[ys, xs] = color[ys, xs] * (1 - m[..., None]) + head * m[..., None]
    height[ys, xs] += m * 0.4 * np.cos(np.clip(d / r, 0, 1) * math.pi / 2)


def parquet(name, src, cell, slats, tint):
    """Basket-weave parquet: square cells of parallel slats, alternating direction."""
    r = rng(name)
    grain = flatten(src)
    grain_h = np.rot90(grain).copy()  # horizontal grain for the crosswise slats
    sw = cell // slats
    color = np.zeros((S, S, 3), np.float32)
    height = np.ones((S, S), np.float32)
    gapmask = np.zeros((S, S), np.float32)
    n = S // cell
    a = np.arange(sw)
    edge = np.minimum(a + 0.5, sw - a - 0.5)
    prof = np.sin(np.clip((edge - 0.75) / 1.5, 0, 1) * math.pi / 2)
    ac = np.arange(cell)
    edge_c = np.minimum(ac + 0.5, cell - ac - 0.5)
    prof_c = np.sin(np.clip((edge_c - 0.75) / 1.5, 0, 1) * math.pi / 2)
    for cy in range(n):
        for cx in range(n):
            vertical = (cx + cy) % 2 == 0
            for k in range(slats):
                t = 1 + r.normal(0, tint)
                hue = 1 + r.normal(0, tint * 0.1, 3)
                if vertical:
                    sx = int(r.uniform(0, S - sw)); sy = int(r.uniform(0, S - cell))
                    piece = grain[sy:sy + cell, sx:sx + sw]
                    ys = slice(cy * cell, (cy + 1) * cell); xs = slice(cx * cell + k * sw, cx * cell + (k + 1) * sw)
                    p = np.minimum(prof[None, :], prof_c[:, None])
                else:
                    sx = int(r.uniform(0, S - cell)); sy = int(r.uniform(0, S - sw))
                    piece = grain_h[sy:sy + sw, sx:sx + cell]
                    ys = slice(cy * cell + k * sw, cy * cell + (k + 1) * sw); xs = slice(cx * cell, (cx + 1) * cell)
                    p = np.minimum(prof[:, None], prof_c[None, :])
                color[ys, xs] = np.clip(piece * t * hue, 0, 1)
                height[ys, xs] = p
                gapmask[ys, xs] = 1 - p
    height += highpass(luminance(color), 6) * 1.2
    dark = np.array([0.08, 0.06, 0.04], np.float32)
    color = color * (1 - gapmask[..., None] * 0.8) + dark * gapmask[..., None] * 0.8
    return color, height, gapmask


def tiles(name, tw, th, grout, bond, face, grout_color, bevel, tint, rotate_src=None):
    """A tile grid. `face(i, j, r)` returns a (th, tw, 3) tile surface."""
    r = rng(name)
    color = np.zeros((S, S, 3), np.float32)
    height = np.zeros((S, S), np.float32)
    gapmask = np.zeros((S, S), np.float32)
    ay = np.arange(th); ax = np.arange(tw)
    ey = np.minimum(ay + 0.5, th - ay - 0.5); ex = np.minimum(ax + 0.5, tw - ax - 0.5)
    py = np.clip((ey - grout / 2) / bevel, 0, 1); px = np.clip((ex - grout / 2) / bevel, 0, 1)
    p = np.minimum(np.sin(py * math.pi / 2)[:, None], np.sin(px * math.pi / 2)[None, :])
    rows, cols = S // th, S // tw
    for j in range(rows):
        off = (tw // 2) if (bond and j % 2) else 0
        for i in range(cols):
            surf = face(i, j, r) * (1 + r.normal(0, tint))
            ys = (np.arange(th) + j * th) % S
            xs = (np.arange(tw) + i * tw + off) % S
            color[np.ix_(ys, xs)] = surf * p[..., None] + grout_color * (1 - p[..., None])
            height[np.ix_(ys, xs)] = p
            gapmask[np.ix_(ys, xs)] = 1 - p
    return np.clip(color, 0, 1), height, gapmask


# ---------------------------------------------------------------- the textures

def wood(name, key, target, boards, gap, groove, joints, rough, tint=0.06, nails=False,
         horizontal=False, contrast=1.0, grime_amt=0.6, depth=1.0):
    src = grade(load(key), target, contrast)
    c, h, g = planks(name, src, boards, gap, groove, joints, tint, nails, depth)
    if horizontal:
        c, h, g = np.rot90(c).copy(), np.rot90(h).copy(), np.rot90(g).copy()
    c = np.clip(c * grime(grime_amt), 0, 1)
    rough_map = np.clip(rough / 255 + g * 0.15 + highpass(luminance(c), 20) * -0.3, 0, 1)
    return dict(color=c, height=h, strength=6.0, metal=np.zeros((S, S)), rough=rough_map, material="wood")


def metal(name, key, target, metal_v, rough, strength, contrast=1.0, grime_amt=0.5,
          brushed=False, mask=None):
    src = make_wrap(flatten(load(key), 180, 0.9))
    c = grade(src, target, contrast)
    m = None
    if mask is not None:
        # 1 where the surface is not bare metal (paint, patina). Only that part is colour-graded;
        # bare metal keeps its own colour and just follows the brightness change.
        m = mask(src)
        gain = luminance(c).mean() / max(luminance(src).mean(), 1e-3)
        c = c * m[..., None] + np.clip(src * gain, 0, 1) * (1 - m[..., None])
    c = np.clip(c * grime(grime_amt), 0, 1)
    lum = luminance(c)
    h = blur(lum, 1.0) if not brushed else lum
    met = np.full((S, S), metal_v / 255.0, np.float32)
    rgh = np.clip(rough / 255.0 + highpass(lum, 16) * -0.6, 0, 1)
    if m is not None:
        met = met * (1 - m)
        rgh = rgh * (1 - m) + m * mask.rough / 255.0
        h = h + m * mask.relief
    return dict(color=c, height=h, strength=strength, metal=met, rough=rgh, material="metal")


class Mask:
    def __init__(self, fn, rough, relief):
        self.fn, self.rough, self.relief = fn, rough, relief

    def __call__(self, c):
        return np.clip(self.fn(c), 0, 1)


def verdigris_mask():
    # patina is green-blue; bare copper is red-brown
    return Mask(lambda c: blur(((c[..., 1] - c[..., 0]) * 6 + 0.3), 1.2), 235, 0.25)


def yellow_mask():
    # paint is yellow (R and G well above B); chips are dark grey
    return Mask(lambda c: blur(((np.minimum(c[..., 0], c[..., 1]) - c[..., 2]) * 5 - 0.6), 1.0), 165, 0.35)


def marble():
    src = grade(flatten(load("marble"), 200, 0.8), (205, 203, 198), 1.15)
    crops = [np.rot90(src[:512, :512], k).copy() for k in range(2)] + \
            [np.rot90(src[512:, 512:], k).copy() for k in (1, 3)]
    def face(i, j, r):
        return crops[(j * 2 + i) % 4]
    c, h, g = tiles("marble", 512, 512, 2, False, face, np.array([0.55, 0.54, 0.52], np.float32), 1.0, 0.02)
    c = np.clip(c * grime(0.25), 0, 1)
    rough = np.clip(0.18 + g * 0.7 + highpass(luminance(c), 30) * 0.2, 0, 1)
    return dict(color=c, height=h, strength=5.0, metal=np.zeros((S, S)), rough=rough, material="stone")


def subway():
    base = np.array([0.82, 0.82, 0.79], np.float32)
    glaze = luminance(flatten(load("grime"), 120, 1.0))
    glaze = (glaze - glaze.mean()) * 0.10
    def face(i, j, r):
        y = int(r.uniform(0, S - 64)); x = int(r.uniform(0, S - 128))
        return base + glaze[y:y + 64, x:x + 128, None]
    c, h, g = tiles("subway", 128, 64, 4, True, face, np.array([0.58, 0.57, 0.54], np.float32), 4.0, 0.015)
    c = np.clip(c * grime(0.7), 0, 1)
    rough = np.clip(0.27 + g * 0.65, 0, 1)
    return dict(color=c, height=h, strength=4.0, metal=np.zeros((S, S)), rough=rough, material="stone")


def checker():
    lum = luminance(flatten(load("grime"), 120, 1.0))
    lum = (lum - lum.mean()) * 0.12
    white = np.array([0.80, 0.79, 0.75], np.float32)
    black = np.array([0.11, 0.11, 0.11], np.float32)
    def face(i, j, r):
        y = int(r.uniform(0, S - 128)); x = int(r.uniform(0, S - 128))
        return (white if (i + j) % 2 == 0 else black) + lum[y:y + 128, x:x + 128, None]
    c, h, g = tiles("checker", 128, 128, 2, False, face, np.array([0.30, 0.29, 0.27], np.float32), 1.5, 0.02)
    c = np.clip(c * grime(1.0), 0, 1)
    rough = np.clip(0.42 + g * 0.5 + highpass(luminance(c), 20) * -0.4, 0, 1)
    return dict(color=c, height=h, strength=3.0, metal=np.zeros((S, S)), rough=rough, material="stone")


def slate():
    src = grade(flatten(load("slate"), 180, 0.8), (70, 74, 78), 1.1)
    def face(i, j, r):
        y = int(r.uniform(0, S - 256)); x = int(r.uniform(0, S - 256))
        return np.rot90(src[y:y + 256, x:x + 256], int(r.integers(4))).copy()
    c, h, g = tiles("slate", 256, 256, 4, False, face, np.array([0.17, 0.17, 0.16], np.float32), 2.0, 0.06)
    lum = luminance(c)
    h = h + highpass(lum, 10) * 2.0 * (1 - g)
    c = np.clip(c * grime(0.5), 0, 1)
    rough = np.clip(0.78 + g * 0.2 + highpass(lum, 10) * -0.5, 0, 1)
    return dict(color=c, height=h, strength=6.0, metal=np.zeros((S, S)), rough=rough, material="stone")


# name -> (builder, English name, paint group). Order sets the texture ids.
TEXTURES = [
    ("maple", lambda: wood("maple", "maple", (176, 146, 108), 8, 2, 1.5, 2, 120), "Maple Planks", "wood"),
    ("walnut", lambda: wood("walnut", "walnut", (86, 60, 46), 8, 2, 1.5, 2, 110), "Walnut Planks", "wood"),
    ("espresso", lambda: wood("espresso", "espresso", (50, 38, 31), 8, 2, 1.5, 2, 95, tint=0.08), "Espresso Stained Planks", "wood"),
    ("mahogany", lambda: wood("mahogany", "mahogany", (112, 56, 38), 16, 1, 2.5, 0, 90, contrast=0.8), "Mahogany Paneling", "wood"),
    ("whitepine", lambda: wood("whitepine", "whitepine", (176, 170, 160), 8, 4, 1.0, 0, 232, tint=0.04, horizontal=True), "Whitewashed Shiplap", "wood"),
    ("knottypine", lambda: wood("knottypine", "knottypine", (170, 124, 72), 8, 2, 3.0, 0, 150, contrast=0.9), "Knotty Pine Paneling", "wood"),
    ("parquet", None, "Oak Parquet", "wood"),
    ("cedar", lambda: wood("cedar", "cedar", (126, 118, 108), 8, 3, 1.0, 2, 246, tint=0.07, nails=True, grime_amt=0.9, depth=2.0), "Weathered Cedar Boards", "wood"),
    ("aluminum", lambda: metal("aluminum", "aluminum", (166, 168, 171), 215, 105, 3.0, brushed=True), "Brushed Aluminum", "metal"),
    ("copper", lambda: metal("copper", "copper", (172, 100, 66), 220, 95, 3.0, contrast=0.9), "Copper Sheet", "metal"),
    ("verdigris", lambda: metal("verdigris", "verdigris", (96, 146, 126), 210, 120, 8.0, mask=verdigris_mask()), "Verdigris Copper", "metal"),
    ("brass", lambda: metal("brass", "brass", (168, 136, 66), 220, 100, 3.0, contrast=0.9, brushed=True), "Brushed Brass", "metal"),
    ("galvanized", lambda: metal("galvanized", "galvanized", (150, 154, 156), 200, 125, 3.0), "Galvanized Steel", "metal"),
    ("gunmetal", lambda: metal("gunmetal", "gunmetal", (58, 62, 68), 190, 110, 4.0, contrast=1.1), "Gunmetal Steel", "metal"),
    ("corten", lambda: metal("corten", "corten", (118, 62, 36), 25, 238, 9.0, grime_amt=0.3), "Weathering Steel", "metal"),
    ("yellowsteel", lambda: metal("yellowsteel", "yellowsteel", (182, 148, 44), 185, 140, 7.0, mask=yellow_mask()), "Safety Yellow Steel", "metal"),
    ("subway", subway, "White Subway Tile", "tile"),
    ("checker", checker, "Checkerboard Tile", "tile"),
    ("marble", marble, "White Marble", "stone"),
    ("slate", slate, "Slate Tile", "stone"),
]


def build_parquet():
    src = grade(load("oak"), (140, 100, 62), 1.0)
    c, h, g = parquet("parquet", src, 128, 4, 0.07)
    c = np.clip(c * grime(0.6), 0, 1)
    rough = np.clip(140 / 255 + g * 0.15, 0, 1)
    return dict(color=c, height=h, strength=5.0, metal=np.zeros((S, S)), rough=rough, material="wood")


def save(name, t):
    OUT.mkdir(exist_ok=True)
    c8 = (np.clip(t["color"], 0, 1) * 255 + 0.5).astype(np.uint8)
    Image.fromarray(c8, "RGB").save(OUT / f"{name}_d.jpg", quality=93, subsampling=0)
    n = normals(t["height"], t["strength"])
    Image.fromarray((n * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / f"{name}_n.jpg", quality=92, subsampling=0)
    ao = occlusion(t["height"])
    spec = np.stack([t["metal"], ao, t["rough"]], -1)
    Image.fromarray((np.clip(spec, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / f"{name}_s.jpg", quality=90, subsampling=0)
    mean = t["color"].reshape(-1, 3).mean(0)
    return mean


MATERIAL = {"wood": "wood", "metal": "metal", "stone": "stone", "tile": "stone"}
FIRST_ID = 1000


def main(only):
    lines = ['<?xml version="1.0" encoding="UTF-8"?>',
             "<!-- Generated by Harmony/Art/build_textures.py. id = the TextureId in Config/painting.xml. -->",
             "<textures>"]
    for i, (name, fn, english, group) in enumerate(TEXTURES):
        tid = FIRST_ID + i
        xml_path = OUT / "textures.xml"
        if only and name not in only:
            # keep the previous colour for textures not rebuilt
            prev = xml_path.read_text() if xml_path.exists() else ""
            line = next((l for l in prev.splitlines() if f'name="{name}"' in l), None)
            if line:
                lines.append(line)
                continue
        t = build_parquet() if name == "parquet" else fn()
        mean = save(name, t)
        col = ",".join(f"{v:.4f}" for v in mean)
        lines.append(f'  <texture id="{tid}" name="{name}" material="{t["material"]}" blocks="2" color="{col}" />')
        print(f"{tid} {name:12} mean={np.round(mean * 255).astype(int)}", flush=True)
    lines.append("</textures>")
    (OUT / "textures.xml").write_text("\n".join(lines) + "\n")


if __name__ == "__main__":
    main(set(sys.argv[1:]))
