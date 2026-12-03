"""Turn the flat layers from mock3d.py (pix<ship>) into pixel-art sprites, one per heading.

python Tools/mock_pixel.py <layer folder> <output folder> <name> <canvas> <palette: asc|con|cho|cap>

The model is the only drawing: every heading gets the same ship, the same palette and the same light.
"""
import os
import sys
import numpy as np
from PIL import Image

PAL = {
    'asc': '#06070a #14161c #2b2f3b #4f5668 #7c8499 #a9b0c0 #d3d8e2 #f4f6fa #4a3712 #8a6a24 #c89e40 #e8c870 #fff0b8 #1f6276 #3aa0bc #7fdcf2 #c8f6ff',
    'cap': '#08070b #131118 #1f1c26 #2d2936 #3d3848 #4f495c #635c71 #7b7489 #968fa2 #b4aebd #0e3a34 #1a6e5c #2fb58f #56f0c0 #c4ffe9',
    'cho': '#0a0610 #1a0b24 #2e1040 #43185a #5e2a74 #7e3c8c #a860b0 #d090cc #3a3224 #6e6046 #a39474 #c4b698 #e8dcc0 #fff6e0 #0e4a40 #1f8a70 #46d8a4 #5fffc8 #c8ffe8 #ff5a9a',
    'con': '#07080d #10162a #18213f #26375e #3a5088 #5a73ad #4f4536 #8c7f66 #c9bb9a #ebe0c6 #fff7e2 #4a2410 #8a4f22 #d0864a #f0b070 #5a3010 #c86a18 #ffa640 #ffe0a0 #3c4250 #7c8494',
}


def lab(c):
    c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    m = np.array([[.4122, .5363, .0514], [.2119, .6807, .1074], [.0883, .2817, .6300]])
    l = np.cbrt(np.maximum(c @ m.T, 0))
    n = np.array([[.2105, .7936, -.0041], [1.9780, -2.4286, .4506], [.0259, .7828, -.8087]])
    return l @ n.T


def run(folder, out, name, size, pal):
    os.makedirs(out, exist_ok=True)
    P = np.array([[int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)] for h in PAL[pal].split()])
    PL = lab(P)
    frames = []
    for k in range(16):
        L = {n: np.asarray(Image.open(os.path.join(folder, f'{n}_{k:02d}.png')).convert('RGB')).astype(np.float32) / 255 for n in ('albedo', 'mask', 'id', 'normal', 'light')}
        h = L['id'].shape[0]
        f = h // size

        def down(a):
            a = a[:size * f, :size * f]
            return a.reshape(size, f, size, f, -1).mean((1, 3))

        solid = (L['id'].sum(-1, keepdims=True) > .03).astype(np.float32)
        glow = L['mask'][..., :1] * solid
        cover = down(solid)
        # light in four steps, before shrinking, so each step keeps a hard edge
        n = (L['normal'] - .5) * 2
        key = np.clip(n[..., 1] * .62 + n[..., 0] * -.38 + np.abs(n[..., 2]) * .42, -1, 1)
        sun = .55 * np.clip(L['light'].mean(-1) / .62, 0, 1.3) + .45 * (.5 + .5 * key)
        step = np.select([sun > .86, sun > .62, sun > .42], [1.08, .80, .52], .28)[..., None]
        a = np.clip(L['albedo'], 0, 1)
        tint = np.where(step < .6, np.array([.86, .95, 1.16]), 1.0)
        col = np.where(glow > .5, a * 1.05, a * step * tint * {'con': 1.5, 'cho': 1.45, 'cap': 1.15}.get(pal, 1))  # dark paint needs the lift
        c = down(col * solid) / np.maximum(cover, 1e-4)
        # keep thin bright marks (veins, windows) that averaging would lose
        hot = down((a[..., :1] - a[..., 2:] > .25).astype(np.float32) * solid * (1 - glow)) / np.maximum(cover, 1e-4)
        c = c + np.clip(hot - .18, 0, 1) * np.array([.16, .06, -.12])
        g = down(glow) / np.maximum(cover, 1e-4)
        # part lines: the darker side of a change of part
        idl = L['id'][f // 2::f, f // 2::f][:size, :size]
        ed = np.zeros((size, size), bool)
        ed[:, 1:] |= np.abs(idl[:, 1:, :2] - idl[:, :-1, :2]).max(-1) > .03
        ed[1:] |= np.abs(idl[1:, :, :2] - idl[:-1, :, :2]).max(-1) > .03
        c = np.where((ed & (g[..., 0] < .3))[..., None], c * .58, c)
        q = PL[None, None] - lab(np.clip(c, 0, 1))[:, :, None]
        ix = (q ** 2 * np.array([1, 1.6, 1.6])).sum(-1).argmin(-1)
        body = cover[..., 0] > .5
        body[:, [0, -1]] = False; body[[0, -1]] = False   # the outline must not wrap round the canvas
        # tidy single stray pixels
        for _ in range(1):
            nb = np.stack([np.roll(ix, s, ax) for s, ax in ((1, 0), (-1, 0), (1, 1), (-1, 1))])
            same = (nb == ix).sum(0)
            lone = (same == 0) & (np.abs(lab(P[ix]) - lab(P[nb[0]]))[..., 0] < .10)
            ix = np.where(lone, nb[0], ix)
        rgb = P[ix]
        grow = np.zeros_like(body)
        for s, ax in ((1, 0), (-1, 0), (1, 1), (-1, 1)):
            grow |= np.roll(body, s, ax)
        line = grow & ~body & ~(np.roll(g[..., 0] > .5, 1, 1) | np.roll(g[..., 0] > .5, -1, 1) | np.roll(g[..., 0] > .5, 1, 0) | np.roll(g[..., 0] > .5, -1, 0))
        rgb = np.where(line[..., None], P[0], rgb)
        al = (body | line).astype(np.float32)[..., None]
        im = Image.fromarray((np.concatenate([rgb, al], -1) * 255).round().astype(np.uint8), 'RGBA')
        im.save(os.path.join(out, f'{name}_{k:02d}.png'))
        frames.append(im)
    return frames


if __name__ == '__main__':
    run(sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), sys.argv[5])
