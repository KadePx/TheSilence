"""Draws the relic and yard icons that were made by hand rather than in PixelLab.

Each icon is a small solid shape lit from the top left, sampled once per pixel at 48x48 and put on a short
colour ramp per material, with a dark outline: the same look as the PixelLab icons beside them. No smoothing.

    python Tools/draw_relics.py [output folder]      (default Assets/_Project/Art/Icons: Relics and Resources in it)
"""
import os
import sys
import numpy as np
from PIL import Image

N = 48
INK = (13, 10, 14)
RAMPS = {k: [tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) for h in v.split()] for k, v in {
    'brass': '2e1c10 53381c 7d5a2a a87f3c cfa957 ebcf86 fbf0c0',
    'gold': '4a2a10 7c4c18 b57a22 dfa938 f6d465 fff3b4',
    'copper': '32140f 5c2718 8b4224 b96238 dd8d5c f6c49a',
    'steel': '14181f 272f3a 414c5a 647283 8f9eac bdcad3 eef5f7',
    'iron': '0c0d12 181b23 282d38 3d4552 5b6675 8593a1',
    'red': '2b0a10 561119 8a1c22 bb3130 e0584a f79a80',
    'wood': '1f110c 3a2014 5a3420 7c4c2d a06a42 c4915f',
    'paper': '54432f 85704e b39c72 d6c398 ede0bb fbf5dd',
    'blue': '0d1a30 163051 1f4a73 2f6f9a 58a3c4 a4dcea',
    'wax': '8a8272 b5ad98 d8d1bc f0ead8 fffcf0',
    'hazard': '6b4a0c a5760f d9a51c f5cd45 ffeb9a',
    'cyan': '0f5a6e 1f9ab0 3fd3e0 9cf3f7 f0ffff',
    'violet': '2c1450 53239a 8442d6 b884f5 ecd9ff',
    'green': '0d4a38 158a5c 35c884 8df0b8 e6fff0',
    'hot': '7a1a0c c23c12 f0761c ffb83e fff0a8',
    'glass': '20303c 38505e 5a7a88 8fb2bc cde6ea f5ffff',
}.items()}
GLOW = {'cyan', 'violet', 'green', 'hot'}


# ---- shapes: each returns a distance for an (n, 3) array of points, y up, z to the viewer

def ln(v): return np.sqrt((v * v).sum(-1))


def turn(p, x=0, y=0, z=0, at=(0, 0, 0)):
    """The points seen from a shape that is moved to `at` and turned by these angles (degrees)."""
    p = p - np.array(at, float)
    for axis, deg in ((2, z), (1, y), (0, x)):
        a = -np.radians(deg)
        i, j = [(1, 2), (2, 0), (0, 1)][axis]
        q = p.copy()
        q[:, i] = np.cos(a) * p[:, i] - np.sin(a) * p[:, j]
        q[:, j] = np.sin(a) * p[:, i] + np.cos(a) * p[:, j]
        p = q
    return p


def poly(x, y, pts):
    """Signed distance to a closed polygon."""
    pts = np.array(pts, float)
    d = np.full(x.shape, 1e9)
    inside = np.zeros(x.shape, bool)
    for a, b in zip(pts, np.roll(pts, -1, 0)):
        e = b - a
        if not e.any(): continue
        wx, wy = x - a[0], y - a[1]
        t = np.clip((wx * e[0] + wy * e[1]) / (e @ e), 0, 1)
        d = np.minimum(d, np.hypot(wx - e[0] * t, wy - e[1] * t))
        crosses = (a[1] > y) != (b[1] > y)
        if e[1] != 0:
            inside ^= crosses & (x < e[0] * (y - a[1]) / e[1] + a[0])
    return np.where(inside, -d, d)


def lathe(p, side):
    """A shape turned on the y axis from its right-hand side, listed bottom to top as (radius, height)."""
    side = [(max(r, 0.0), y) for r, y in side]
    left = [(-r, y) for r, y in reversed(side)]
    return poly(np.hypot(p[:, 0], p[:, 2]), p[:, 1], side + left)


def slab(p, pts, thick, bevel=0.0):
    d = poly(p[:, 0], p[:, 1], pts) + bevel * np.abs(p[:, 2]) / max(thick, 1e-6)
    return np.maximum(d, np.abs(p[:, 2]) - thick)


def box(p, half, r=0.02):
    q = np.abs(p) - np.array(half) + r
    return ln(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - r


def rod(p, a, b, r):
    a, b = np.array(a, float), np.array(b, float)
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return ln(p - a - t[:, None] * (b - a)) - r


def ring(p, big, small):
    """A ring lying in the xy plane, facing the viewer."""
    return np.hypot(np.hypot(p[:, 0], p[:, 1]) - big, p[:, 2]) - small


def ball(p, at, r): return ln(p - np.array(at, float)) - r


# ---- drawing

def draw(scene, over=None):
    ys, xs = np.mgrid[0:N, 0:N]
    p = np.stack([(xs.ravel() + 0.5 - N / 2) / 23, (N / 2 - ys.ravel() - 0.5) / 23, np.full(N * N, 2.0)], -1)
    mats = [m for m, _ in scene(p[:1])]

    def field(q): return np.stack([d for _, d in scene(q)], -1)
    for _ in range(110):
        p[:, 2] -= np.clip(field(p).min(-1), -0.05, 0.2) * 0.8
    f = field(p)
    hit = (f.min(-1) < 0.012) & (p[:, 2] > -2)
    mat = f.argmin(-1)
    e = 0.012
    n = np.stack([field(p + np.eye(3)[i] * e).min(-1) - field(p - np.eye(3)[i] * e).min(-1) for i in range(3)], -1)
    n /= np.maximum(ln(n), 1e-6)[:, None]
    light = np.array([-0.52, 0.66, 0.54])
    lit = np.clip(n @ light, 0, 1)
    half = light + np.array([0, 0, 1.0])
    shine = np.clip(n @ (half / np.linalg.norm(half)), 0, 1) ** 26
    img = np.zeros((N * N, 4), np.uint8)
    for k, name in enumerate(mats):
        on = hit & (mat == k)
        ramp = np.array(RAMPS[name])
        v = 0.16 + 0.48 * np.clip(n[:, 2], 0, 1) + 0.26 * lit if name in GLOW else 0.10 + 0.72 * lit + 0.34 * shine
        idx = np.clip((v * len(ramp)).astype(int), 0, len(ramp) - 1)
        img[on, :3] = ramp[idx[on]]
        img[on, 3] = 255
    img, hit = img.reshape(N, N, 4), hit.reshape(N, N)
    mat, z = mat.reshape(N, N), p[:, 2].reshape(N, N)
    line = np.zeros((N, N), bool)
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        near = np.roll(hit, (dy, dx), (0, 1))
        near[{(0, 1): np.s_[:, 0], (1, 0): np.s_[0], (0, -1): np.s_[:, -1], (-1, 0): np.s_[-1]}[dy, dx]] = False   # not round the edge
        line |= ~hit & near                                                       # round the whole shape
        line |= hit & near & (np.roll(z, (dy, dx), (0, 1)) - z > 0.16)            # behind a nearer part
    img[line] = (*INK, 255)
    if over: over(img)
    return Image.fromarray(img, 'RGBA')


def dot(img, x, y, colour, behind=False):
    x, y = int(round(x)), int(round(y))
    if 0 <= x < N and 0 <= y < N and not (behind and img[y, x, 3]):
        c = colour.lstrip('#')
        img[y, x] = (int(c[:2], 16), int(c[2:4], 16), int(c[4:], 16), 255)


def path(img, pts, colour, behind=False):
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        k = int(max(abs(x1 - x0), abs(y1 - y0), 1))
        for i in range(k + 1):
            dot(img, x0 + (x1 - x0) * i / k, y0 + (y1 - y0) * i / k, colour, behind)


def spark(img, x, y, core, edge):
    for dx, dy in ((0, 1), (1, 0), (0, -1), (-1, 0)): dot(img, x + dx, y + dy, edge)
    dot(img, x, y, core)


# ---- the relics

def lodestone():
    def s(p):
        q = turn(p, x=-12, y=24, z=-28, at=(-0.06, 0.04, 0))
        leg = np.where(q[:, 1] > 0, np.hypot(q[:, 0], q[:, 1]) - 0.46, np.abs(q[:, 0]) - 0.46)
        bar = np.maximum(np.maximum(np.abs(leg) - 0.17, np.abs(q[:, 2]) - 0.17), -0.72 - q[:, 1])
        return [('red', np.maximum(bar, -0.36 - q[:, 1])), ('steel', np.maximum(bar, q[:, 1] + 0.36))]

    def o(img):
        for pts in ([(10, 41), (13, 44), (18, 45), (22, 43)], [(7, 37), (5, 42), (9, 46)], [(27, 45), (32, 46), (36, 43)]):
            path(img, pts, 'b884f5', True)
        spark(img, 22, 38, 'ecd9ff', '8442d6')
        spark(img, 4, 32, 'ecd9ff', '8442d6')
    return draw(s, o)


def plumb_line():
    def s(p):
        q = turn(p, x=14, z=14, at=(0.08, -0.12, 0))
        bob = lathe(q, [(0, -0.84), (0.05, -0.74), (0.36, 0.0), (0.38, 0.14), (0.30, 0.24), (0.16, 0.30), (0.16, 0.42), (0, 0.42)])
        return [('steel', np.maximum(bob, q[:, 1] + 0.52)), ('brass', np.maximum(bob, -0.52 - q[:, 1])),
                ('gold', np.minimum(ring(turn(q, x=90, at=(0, 0.14, 0)), 0.37, 0.05), ring(turn(q, y=30, at=(0, 0.5, 0)), 0.09, 0.035))),
                ('paper', rod(q, (0, 0.58, 0), (0.0, 1.3, 0), 0.028))]
    return draw(s)


def copper_halo():
    def s(p):
        q = turn(p, x=-52, y=0, z=-16)
        a = np.arctan2(q[:, 1], q[:, 0])
        tube = np.hypot(np.hypot(q[:, 0], q[:, 1]) - 0.68, q[:, 2])
        return [('copper', (tube - 0.19 - 0.045 * np.cos(a * 18)) * 0.6),
                ('steel', np.minimum(box(turn(q, z=0, at=(0.68, 0, 0)), (0.25, 0.10, 0.25)), box(turn(q, at=(-0.68, 0, 0)), (0.25, 0.10, 0.25))))]

    def o(img):
        for pts in ([(14, 24), (18, 21), (20, 26), (25, 22), (28, 27), (33, 23)], [(24, 11), (26, 7), (23, 5), (26, 1)], [(35, 35), (39, 38), (38, 42), (42, 45)]):
            path(img, pts, '9cf3f7')
        for x, y in ((14, 24), (33, 23), (24, 11), (35, 35)): spark(img, x, y, 'f0ffff', '3fd3e0')
    return draw(s, o)


def lone_star():
    star = [((0.62 if i % 2 == 0 else 0.26) * np.sin(i * np.pi / 5), (0.62 if i % 2 == 0 else 0.26) * np.cos(i * np.pi / 5)) for i in range(10)]

    def s(p):
        q = turn(p, x=-10, y=-22, z=8, at=(0, -0.24, 0))
        r = turn(p, x=-10, y=-22, z=8, at=(0.0, -0.24, 0))
        return [('gold', slab(q, star, 0.26, 0.24) * 0.7), ('brass', ring(q, 0.63, 0.055)),
                ('blue', slab(r, [(-0.28, 0.62), (0.28, 0.62), (0.34, 1.16), (0, 1.02), (-0.34, 1.16)], 0.05)),
                ('wax', slab(r, [(-0.07, 0.62), (0.07, 0.62), (0.08, 1.06), (-0.08, 1.06)], 0.08))]
    return draw(s, lambda img: spark(img, 17, 22, 'ffffff', 'fff3b4'))


def quorum_bell():
    def s(p):
        q = turn(p, x=16, z=-26, at=(-0.1, -0.1, 0))
        bell = [(0.60, -0.62), (0.62, -0.52), (0.46, -0.34), (0.38, 0.0), (0.27, 0.18), (0, 0.24)]
        cup = np.maximum(lathe(q, [(0, -0.62)] + bell), -lathe(q, [(0, -0.9), (0.52, -0.9), (0.52, -0.56), (0.36, -0.34), (0.28, 0.0), (0, 0.08)]))
        return [('gold', cup), ('brass', np.minimum(lathe(q, [(0, 0.2), (0.12, 0.2), (0.12, 0.32), (0, 0.32)]), ring(turn(q, x=90, at=(0, -0.44, 0)), 0.53, 0.035))),
                ('wood', lathe(q, [(0, 0.3), (0.08, 0.32), (0.13, 0.55), (0.10, 0.80), (0.15, 0.95), (0.10, 1.06), (0, 1.08)])),
                ('iron', ball(q, (0, -0.66, 0), 0.13))]

    def o(img):
        for pts in ([(2, 30), (1, 34), (2, 38)], [(5, 32), (4, 35), (5, 37)], [(39, 34), (41, 37), (40, 41)], [(42, 31), (45, 36), (44, 42)]):
            path(img, pts, 'f6d465', True)
    return draw(s, o)


def tungsten_cores():
    def s(p):
        out = {'steel': [], 'hot': [], 'brass': []}
        for x, y, z in ((-0.40, -0.06, 0.0), (0.02, 0.10, 0.25), (0.44, -0.10, -0.1)):
            q = turn(p, x=10, z=-32, at=(x, y, z))
            core = lathe(q, [(0, -0.70), (0.17, -0.70), (0.17, 0.30), (0.10, 0.58), (0, 0.84)])
            out['hot'].append(np.maximum(core, 0.56 - q[:, 1]))
            out['steel'].append(np.maximum(core, q[:, 1] - 0.56))
            out['brass'].append(np.minimum(lathe(q, [(0, -0.5), (0.20, -0.5), (0.20, -0.36), (0, -0.36)]), lathe(q, [(0, -0.72), (0.21, -0.72), (0.21, -0.62), (0, -0.62)])))
        return [(k, np.min(v, 0)) for k, v in out.items()]
    return draw(s)


def patient_hull():
    def s(p):
        q = turn(p, x=18, z=-12)
        glass = lathe(q, [(0, -0.62), (0.36, -0.60), (0.40, -0.36), (0.07, 0.0), (0.40, 0.36), (0.36, 0.60), (0, 0.62)])
        sand = np.minimum(np.maximum(glass - 0.012, np.maximum(q[:, 1] + 0.30, -0.6 - q[:, 1])), np.maximum(glass - 0.012, np.maximum(q[:, 1] - 0.26, -q[:, 1])))
        cap = np.minimum(lathe(q, [(0, 0.60), (0.52, 0.60), (0.52, 0.76), (0, 0.76)]), lathe(q, [(0, -0.76), (0.52, -0.76), (0.52, -0.60), (0, -0.60)]))
        posts = np.min([rod(q, (0.45 * np.cos(a), -0.6, 0.45 * np.sin(a)), (0.45 * np.cos(a), 0.6, 0.45 * np.sin(a)), 0.045) for a in np.radians([20, 160, 270])], 0)
        return [('glass', glass), ('cyan', sand), ('steel', cap), ('brass', posts)]
    return draw(s)


def feverglass():
    def s(p):
        q = turn(p, x=8, z=-38, at=(0.02, 0.02, 0))
        tube = lathe(q, [(0, -0.66), (0.13, -0.60), (0.13, 0.80), (0, 0.80)])
        return [('glass', np.maximum(tube, 0.18 - q[:, 1])), ('hot', np.minimum(np.maximum(tube, q[:, 1] - 0.18), ball(q, (0, -0.70, 0), 0.27))),
                ('brass', np.minimum(lathe(q, [(0, 0.78), (0.19, 0.78), (0.19, 0.96), (0, 1.0)]), ring(turn(q, x=90, at=(0, -0.42, 0)), 0.16, 0.05))),
                ('steel', np.min([rod(q, (0.12, y, 0.05), (0.27, y, 0.05), 0.022) for y in (-0.2, 0.0, 0.2, 0.4, 0.6)], 0))]

    def o(img):
        for pts in ([(5, 27), (3, 24), (5, 21), (3, 18)], [(11, 23), (9, 20), (11, 17), (9, 14)]): path(img, pts, 'f0761c', True)
    return draw(s, o)


def prize_court_seal():
    def s(p):
        q = turn(p, x=8, y=-18)
        out = [('brass', np.min([lathe(q, [(0, -0.92), (0.40, -0.92), (0.38, -0.80), (0.10, -0.72), (0.06, -0.5), (0.06, 0.70), (0.11, 0.78), (0, 0.92)]),
                                 rod(q, (-0.72, 0.42, 0), (0.72, 0.66, 0), 0.05), ball(q, (0, 0.54, 0), 0.12)], 0))]
        chains, pans = [], []
        for x, top in ((-0.72, 0.42), (0.72, 0.66)):
            for dx in (-0.24, 0.24): chains.append(rod(q, (x, top, 0), (x + dx, top - 0.56, 0), 0.018))
            m = turn(q, at=(x, top - 0.56, 0))
            pans.append(lathe(m, [(0, -0.16), (0.18, -0.12), (0.30, 0.02), (0, 0.02)]))
        return out + [('steel', np.min(chains, 0)), ('gold', np.min(pans, 0)), ('red', slab(turn(q, at=(-0.72, -0.10, 0.02)), [(-0.17, 0), (0.17, 0), (0.12, 0.15), (-0.12, 0.15)], 0.12))]
    return draw(s)


def tow_charts():
    def s(p):
        q = turn(p, x=14, z=-48)
        a = np.arctan2(q[:, 2], q[:, 0])
        wound = np.hypot(np.hypot(q[:, 0], q[:, 2]) - 0.27, (((q[:, 1] - a * 0.045) + 0.14) % 0.28) - 0.14)
        cable = np.maximum(wound - 0.055, np.abs(q[:, 1]) - 0.40) * 0.7
        h = turn(q, at=(0.0, 0.0, 0.0))
        hook = np.maximum(ring(turn(h, at=(0.52, -0.44, 0.1)), 0.17, 0.06), -(0.1 - (h[:, 0] - 0.52) - (h[:, 1] + 0.44)) * 0 + np.where((h[:, 0] < 0.52) & (h[:, 1] > -0.44), 0.1, -1))
        return [('blue', lathe(q, [(0, -0.86), (0.25, -0.86), (0.25, 0.86), (0, 0.86)])),
                ('paper', np.minimum(lathe(q, [(0, -0.92), (0.19, -0.92), (0.19, 0.92), (0, 0.92)]), lathe(q, [(0, 0.80), (0.265, 0.80), (0.265, 0.87), (0, 0.87)]))),
                ('steel', np.min([cable, rod(q, (0.24, -0.34, 0.1), (0.52, -0.27, 0.1), 0.05), hook], 0))]
    return draw(s)


def last_light():
    def s(p):
        q = turn(p, x=20, at=(0, -0.1, 0))
        dish = lathe(q, [(0, -0.78), (0.44, -0.78), (0.66, -0.60), (0.62, -0.54), (0.40, -0.66), (0, -0.66)])
        wax = lathe(q, [(0, -0.68), (0.30, -0.68), (0.27, -0.50), (0.25, -0.02), (0.20, 0.03), (0, 0.0)])
        drips = np.min([rod(q, (0.24 * np.cos(a), 0.0, 0.24 * np.sin(a)), (0.25 * np.cos(a), y, 0.25 * np.sin(a)), 0.055) for a, y in ((0.9, -0.34), (1.9, -0.2), (2.7, -0.46))], 0)
        flame = lathe(q, [(0, 0.12), (0.10, 0.18), (0.13, 0.32), (0.07, 0.54), (0, 0.80)])
        return [('iron', np.minimum(dish, ring(turn(q, y=30, at=(0.74, -0.52, 0)), 0.15, 0.045))), ('wax', np.minimum(wax, drips)),
                ('iron', rod(q, (0, 0, 0), (0, 0.16, 0), 0.03)), ('hot', flame)]

    def o(img):
        for pts in ([(12, 13), (10, 9), (13, 5)], [(35, 13), (37, 9), (34, 5)], [(8, 20), (6, 17)], [(39, 20), (41, 17)]): path(img, pts, '8442d6', True)
    return draw(s, o)


def damage_control_drills():
    def s(p):
        q = turn(p, x=12, z=-14, at=(0.08, -0.08, 0))
        return [('red', lathe(q, [(0, -0.84), (0.36, -0.84), (0.38, -0.76), (0.38, 0.22), (0.26, 0.42), (0, 0.44)])),
                ('steel', np.min([lathe(q, [(0, 0.42), (0.13, 0.42), (0.13, 0.62), (0, 0.62)]), rod(q, (0.04, 0.66, 0), (0.40, 0.78, 0), 0.05), rod(q, (0.04, 0.58, 0), (0.42, 0.56, 0), 0.045)], 0)),
                ('wax', np.maximum(np.abs(np.hypot(q[:, 0], q[:, 2]) - 0.38) - 0.02, np.abs(q[:, 1] + 0.26) - 0.17)),
                ('iron', np.min([rod(q, a, b, 0.06) for a, b in (((-0.1, 0.56, 0), (-0.46, 0.56, 0.1)), ((-0.46, 0.56, 0.1), (-0.60, 0.2, 0.15)), ((-0.60, 0.2, 0.15), (-0.58, -0.3, 0.2)))], 0)),
                ('brass', rod(q, (-0.58, -0.3, 0.2), (-0.57, -0.56, 0.2), 0.10))]
    return draw(s)


def plate(p, w=0.70, h=0.74):
    return turn(p, x=-14, y=26, z=-8), [(-w, -h), (w - 0.18, -h), (w, -h + 0.18), (w, h), (-w + 0.18, h), (-w, h - 0.18)]


def rivets(q, places, z):
    return np.min([ball(q, (x, y, z), 0.075) for x, y in places], 0)


def self_sealing_hull():
    gash = [(-0.44, 0.44), (-0.12, 0.30), (-0.02, 0.06), (0.24, -0.04), (0.42, -0.42), (0.14, -0.24), (-0.10, -0.12), (-0.24, 0.12)]

    def s(p):
        q, shape = plate(p)
        body = np.maximum(slab(q, shape, 0.13), -slab(turn(q, at=(0, 0, 0.14)), gash, 0.10))
        drops = np.minimum(rod(q, (0.0, -0.10, 0.13), (0.0, -0.40, 0.14), 0.05), rod(q, (0.30, -0.22, 0.13), (0.30, -0.56, 0.14), 0.055))
        return [('steel', body), ('green', np.minimum(slab(turn(q, at=(0, 0, 0.09)), gash, 0.05), drops)),
                ('brass', rivets(q, ((-0.52, -0.56), (0.42, -0.58), (0.54, 0.56), (-0.40, 0.58), (0.56, 0.0), (-0.54, 0.0)), 0.13))]
    return draw(s)


def last_ditch_plating():
    def s(p):
        q, shape = plate(p)
        face = slab(q, shape, 0.10)
        stripe = np.maximum(face - 0.012, np.minimum(np.abs(q[:, 0] + q[:, 1] * 0.8 + 0.42), np.abs(q[:, 0] + q[:, 1] * 0.8 - 0.42)) - 0.11)
        front = turn(q, z=-14, at=(0.10, -0.30, 0.24))
        patch = slab(front, [(-0.62, -0.30), (0.56, -0.34), (0.62, 0.22), (-0.52, 0.30)], 0.08)
        return [('iron', face), ('hazard', stripe), ('steel', patch),
                ('brass', np.minimum(rivets(front, ((-0.48, -0.18), (0.44, -0.22), (0.48, 0.10), (-0.42, 0.16)), 0.08), rivets(q, ((-0.40, 0.58), (0.54, 0.56)), 0.10)))]
    return draw(s)


def yard_contracts():
    def s(p):
        q = turn(p, x=-16, y=24, z=-8)
        a = np.arctan2(q[:, 1] + 0.40, q[:, 0] - 0.34)
        g = turn(q, at=(0.34, -0.40, 0.16))
        r = np.hypot(g[:, 0], g[:, 1])
        gear = np.maximum(np.maximum((r - 0.33 - 0.06 * np.sign(np.cos(a * 8))) * 0.7, 0.13 - r), np.abs(g[:, 2]) - 0.09)
        text = np.min([box(turn(q, at=(x, y, 0.07)), (w, 0.028, 0.03), 0.01) for x, y, w in ((-0.05, 0.42, 0.36), (-0.09, 0.26, 0.32), (-0.03, 0.10, 0.38), (-0.26, -0.06, 0.16), (-0.28, -0.22, 0.14))], 0)
        return [('wood', box(q, (0.64, 0.82, 0.05))), ('paper', box(turn(q, at=(0, -0.04, 0.05)), (0.54, 0.70, 0.03))), ('iron', text),
                ('brass', gear), ('steel', box(turn(q, at=(0, 0.76, 0.09)), (0.26, 0.12, 0.08)))]
    return draw(s)


def beacon():
    def s(p):
        q = turn(p, x=16, z=10, at=(0, -0.1, 0))
        fins = np.min([box(turn(q, y=a, at=(0, -0.42, 0)), (0.62, 0.05, 0.10)) for a in (20, 80, 140)], 0)
        return [('steel', np.minimum(lathe(q, [(0, -0.72), (0.18, -0.62), (0.40, -0.34), (0.40, 0.06), (0.24, 0.22), (0, 0.22)]), fins)),
                ('red', lathe(q, [(0, -0.22), (0.425, -0.22), (0.425, -0.04), (0, -0.04)])),
                ('brass', np.min([rod(q, (0.17 * np.cos(a), 0.2, 0.17 * np.sin(a)), (0, 0.62, 0), 0.03) for a in (0.4, 2.5, 4.6)], 0)),
                ('hot', ball(q, (0, 0.70, 0), 0.14))]

    def o(img):
        for r in (8, 13):
            for side in (-1, 1):
                path(img, [(22 + side * r * np.cos(t), 11 - r * np.sin(t)) for t in np.linspace(-0.6, 0.6, 7)], 'f0761c' if r == 13 else 'ffb83e', True)
    return draw(s, o)


def sickbay():
    def s(p):
        q = turn(p, x=-16, y=28, z=-4, at=(0, -0.08, 0))
        case = box(q, (0.72, 0.50, 0.26), 0.08)
        cross = np.minimum(box(turn(q, at=(0, 0, 0.26)), (0.28, 0.09, 0.04)), box(turn(q, at=(0, 0, 0.26)), (0.09, 0.28, 0.04)))
        hand = np.min([rod(q, a, b, 0.055) for a, b in (((-0.24, 0.5, 0), (-0.24, 0.70, 0)), ((-0.24, 0.70, 0), (0.24, 0.70, 0)), ((0.24, 0.70, 0), (0.24, 0.5, 0)))], 0)
        clasps = np.minimum(box(turn(q, at=(-0.52, 0.30, 0.26)), (0.07, 0.12, 0.04)), box(turn(q, at=(0.52, 0.30, 0.26)), (0.07, 0.12, 0.04)))
        return [('wax', case), ('green', cross), ('iron', hand), ('brass', clasps)]
    return draw(s)


ALL = [lodestone, plumb_line, copper_halo, lone_star, quorum_bell, tungsten_cores, patient_hull, feverglass, prize_court_seal,
       tow_charts, last_light, damage_control_drills, self_sealing_hull, yard_contracts, last_ditch_plating]
YARD = [beacon, sickbay]

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else 'Assets/_Project/Art/Icons'
    for folder, prefix, drawn in (('Relics', 'relic_', ALL), ('Resources', 'icon_', YARD)):
        os.makedirs(f'{out}/{folder}', exist_ok=True)
        for f in drawn:
            f().save(f'{out}/{folder}/{prefix}{f.__name__}.png')
    print(len(ALL) + len(YARD), 'icons in', out)
