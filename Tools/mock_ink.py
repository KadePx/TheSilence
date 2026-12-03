"""Draw the flat layers from mock3d.py as an inked comic panel.

python Tools/mock_ink.py <layer folder> <out.png> [tag] [width]

Every step reads only a pixel and its neighbours, so it could be a full-screen shader.
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter


def noise(h, w, cell, seed):
    r = np.random.default_rng(seed)
    g = (r.random((h // cell + 3, w // cell + 3)) * 255).astype(np.uint8)
    im = Image.fromarray(g).resize((g.shape[1] * cell, g.shape[0] * cell), Image.BICUBIC)
    return np.asarray(im)[:h, :w].astype(np.float32) / 255


def fbm(h, w, cells, seed):
    return sum(noise(h, w, c, seed + i) * .5 ** i for i, c in enumerate(cells)) / sum(.5 ** i for i in range(len(cells)))


def blur(a, r):
    if a.ndim == 3:
        return np.dstack([blur(a[..., i], r) for i in range(3)])
    return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255


def grow(a, n):
    return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(n))).astype(np.float32) / 255


def step(a, lo, hi):
    t = np.clip((a - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def jump(a):
    d = np.zeros(a.shape[:2], np.float32)
    dx = np.abs(a[:, 1:] - a[:, :-1]).max(-1); dy = np.abs(a[1:] - a[:-1]).max(-1)
    d[:, 1:] = np.maximum(d[:, 1:], dx); d[1:] = np.maximum(d[1:], dy)
    return d


def wobble(a, nx, ny, amp):
    h, w = a.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    x = np.clip(xx + ((nx - .5) * amp).round().astype(int), 0, w - 1); y = np.clip(yy + ((ny - .5) * amp).round().astype(int), 0, h - 1)
    return a[y, x]


def draw(folder, out, tag='', width=1920):
    def load(n):
        p = os.path.join(folder, n + '.png')
        return np.asarray(Image.open(p).convert('RGB')).astype(np.float32) / 255 if os.path.exists(p) else None

    alb, mask, ids, nor, hat, lig = (load(n + tag) for n in ('albedo', 'mask', 'id', 'normal', 'hatch', 'light'))
    holo, shield = load('holo'), load('shield')
    if tag:
        holo = shield = None
    h, w = alb.shape[:2]
    u = w / 1920                          # one screen pixel
    solid = (ids.sum(-1) > .03).astype(np.float32)
    glow = np.clip(mask[..., 0], 0, 1); gloss = np.clip(mask[..., 1], 0, 1)
    body = solid * (glow < .5)
    nx, ny = fbm(h, w, (int(46 * u), int(17 * u)), 1), fbm(h, w, (int(46 * u), int(17 * u)), 2)
    grain = fbm(h, w, (max(2, int(2 * u)), int(5 * u)), 5)
    wash = fbm(h, w, (int(150 * u), int(60 * u), int(22 * u)), 9)

    # --- light in flat bands with a brushed edge
    L = lig.mean(-1) / .8
    L = L + (nx - .5) * .05 + (grain - .5) * .05
    up = (nor[..., 1] - .5) * 2; right = (nor[..., 0] - .5) * 2; face = (nor[..., 2] - .5) * 2
    key = np.clip(up * .55 + right * .62 + np.abs(face) * .35, -1, 1)
    sun = .5 * np.clip(L / .75, 0, 1.4) + .5 * np.clip(.5 + .5 * key, 0, 1)
    lit = step(sun, .775, .80); mid = step(sun, .53, .56); deep = 1 - step(sun, .33, .36)
    a = np.clip(alb, 0, 1)
    sat = a.mean(-1, keepdims=True) + (a - a.mean(-1, keepdims=True)) * 1.25
    shade = sat * np.array([.34, .42, .60]) + np.array([.0, .012, .035])
    half = sat * np.array([.70, .75, .84])
    full = np.clip(sat * np.array([1.02, 1.03, 1.03]), 0, 1)
    col = shade + (half - shade) * mid[..., None]; col = col + (full - col) * lit[..., None]
    col *= (.93 + .14 * wash)[..., None]
    # a hard brush-stroke of highlight on glossy parts
    hl = np.clip(nor - .5, -1, 1) * 2
    sp = hl[..., 0] * .30 + hl[..., 1] * .80 + np.abs(hl[..., 2]) * .52
    stroke = step(sp + (ny - .5) * .06, .955, .965) * gloss * lit
    col = col + (np.array([1, .99, .95]) - col) * (stroke * .9)[..., None]
    # cold bounce on the far edge
    rim = step(np.clip(-right * .7 - up * .35, 0, 1), .62, .7) * (1 - mid)
    col = col + np.array([.06, .20, .26]) * rim[..., None]

    # --- hatching that follows the hull
    ink = np.array([.014, .018, .034])
    t = np.clip((.70 - sun) / .42, 0, 1)
    h1 = step(hat[..., 0], 1 - t * .62 - .02, 1 - t * .62 + .16) * (sun < .67)
    h2 = step(hat[..., 1], 1 - (t - .4) * .75, 1 - (t - .4) * .75 + .16) * (sun < .47)
    hatch = np.maximum(h1, h2) * (noise(h, w, int(7 * u), 12) > .22) * .78
    lum = a.mean(-1)
    hatch *= np.clip(.35 + lum * 1.6, .35, 1)
    hatch = np.maximum(hatch, deep * .55)

    # --- lines: silhouettes heavy, parts thinner, creases thinnest
    ship = ids[..., 2:3]
    big = (jump(ship) > .008).astype(np.float32)
    edge = (np.maximum(jump(ids[..., :2]), jump(solid[..., None])) > .02).astype(np.float32)
    crease = (jump(nor) > .16).astype(np.float32)
    big = np.maximum(big, (jump(solid[..., None]) > .5))
    inside = grow(body, 3)

    def odd(v):
        return max(3, int(round(v)) | 1)

    thick = grow(big, odd(2.6 * u)); thicker = grow(big, odd(5.0 * u))
    heavy = np.maximum(thick, thicker * (blur((sun * body + (1 - body) * .5), 3 * u) < .55))
    fine = grow(edge, odd(1.6 * u)) * np.where(mid > .5, .95, 1)
    hair = crease * (noise(h, w, int(13 * u), 21) > .3) * .85
    lines = np.maximum(np.maximum(heavy, fine), hair)
    soft = blur(1.0 - (glow * solid), 1) > .6
    lines = lines * soft * np.maximum(grow(body, odd(5 * u)), 0)
    lines = wobble(lines, nx, ny, 5 * u)
    lines = blur(lines, .55 * u)

    # --- the paper: a painted teal ground
    yy = np.linspace(0, 1, h)[:, None]; xx = np.linspace(0, 1, w)[None, :]
    v = 1 - .55 * np.clip(((xx - .5) ** 2 * 1.6 + (yy - .52) ** 2 * 1.9) * 1.7, 0, 1)
    brush = fbm(h, w, (int(210 * u), int(90 * u), int(34 * u), int(9 * u)), 40)
    ground = np.array([.040, .185, .235]) + (brush - .5)[..., None] * np.array([.10, .30, .34])
    q = np.floor(brush * 9) / 9
    ground = ground * (.9 + .25 * q)[..., None] * v[..., None]
    if holo is not None:
        hm = wobble(holo, nx, ny, 3 * u)
        k = hm.max(-1)
        dry = .45 + .55 * (noise(h, w, int(9 * u), 60) > .3)
        big_ring = (k > .55)
        c = np.where(big_ring[..., None], hm * 1.08, hm * .75)
        bl = np.clip(k * 2.2, 0, 1) * dry
        ground = ground * (1 - bl)[..., None] + c * bl[..., None]
        ground = 1 - (1 - ground) * (1 - .35 * blur(hm, 6 * u))
    # a cast shadow brushed on the ground
    sh = np.roll(np.roll(blur(body, 5 * u), int(26 * u), 0), int(10 * u), 1)
    ground *= (1 - .5 * step(sh, .35, .6) * (1 - body) * (0 if tag else 1))[..., None]

    img = ground * (1 - body)[..., None] + (col * (1 - hatch)[..., None] + ink * hatch[..., None]) * body[..., None]
    img = img * (1 - lines)[..., None] + ink * lines[..., None]

    # --- energy: flat colour, white heart, painted halo
    g = glow * solid
    gc = a * g[..., None]
    if shield is not None:
        f = shield.max(-1); n = wobble(f, nx, ny, 9 * u)
        inside_s = grow((f > .02).astype(np.float32), 3)
        rimline = step(n, .62, .66)
        cells = np.abs(fbm(h, w, (int(30 * u), int(14 * u)), 77) - .5)
        web = step(.022 - cells, 0, .012) * inside_s * step(n, .1, .5)
        img = 1 - (1 - img) * (1 - (np.array([.10, .34, .42]) * (inside_s * .42)[..., None]))
        e = np.clip(rimline * .85 + web * .55, 0, 1)
        img = img * (1 - e)[..., None] + np.array([.42, .92, 1.0]) * e[..., None]
        gc = np.maximum(gc, np.array([.25, .75, .9]) * (rimline * .8)[..., None])
    img = img * (1 - g)[..., None] + np.clip(a * 1.1, 0, 1) * g[..., None]
    for r, k in ((4, .55), (13, .5), (44, .55)):
        img = 1 - (1 - np.clip(img, 0, 1)) * (1 - np.clip(blur(np.clip(gc, 0, 1), r * u) * k, 0, 1))

    img = img * (.955 + .09 * grain)[..., None]
    paper = noise(h, w, max(2, int(3 * u)), 91)
    img = np.clip(img + (paper - .5)[..., None] * .028, 0, 1)
    im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((width, round(h * width / w)), Image.LANCZOS)
    im.save(out)


if __name__ == '__main__':
    draw(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else '', int(sys.argv[4]) if len(sys.argv) > 4 else 1920)
