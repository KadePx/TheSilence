"""Draws the shipyard's own art, one pixel to one layout pixel like the ships that stand in it:

  berths     the bay a ship is docked in, behind its slots on the yard screen (628x136): pale ceramic and gold (asc),
             painted steel with hazard edges (con), a ribbed womb over a lit pool (cho). Dark on the left, where the
             name, the hull and the slots are read; lit on the right, where the ship is.
  arms       what holds the ship: a docking piston, or a grown limb. Drawn reaching down; the lower one is turned over.
  stamps     the words stamped over what has been bought, in white, coloured by the game

    python Tools/draw_yard.py [berths|arms|stamps ...]     (everything when none is named)
"""
import math
import os
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

OUT = os.path.join('Assets', '_Project', 'Art', 'UI', 'Yard')
FONT = os.path.join('Assets', '_Project', 'Fonts', 'Pixel', 'PixelOperator-Bold.ttf')
W, H = 628, 136
BAY = 474            # where the lit bay begins; the slots end left of it
MID = (546, 82)      # the middle of the ship
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 - 0.47


def ramp(text): return np.array([[int(h[i:i + 2], 16) for i in (0, 2, 4)] for h in text.split()], float)


def save(a, name):
    os.makedirs(OUT, exist_ok=True)
    im = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGBA')
    im.save(os.path.join(OUT, name + '.png'))
    print(f'{name}: {im.width}x{im.height}')


def noise(w, h, cell, seed):
    """Smooth value noise, 0 to 1."""
    r = np.random.default_rng(seed)
    g = r.random((h // cell + 3, w // cell + 3))
    y, x = np.mgrid[0:h, 0:w] / cell
    yi, xi = y.astype(int), x.astype(int)
    fy, fx = y - yi, x - xi
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    return (g[yi, xi] * (1 - fx) + g[yi, xi + 1] * fx) * (1 - fy) + (g[yi + 1, xi] * (1 - fx) + g[yi + 1, xi + 1] * fx) * fy


class Paint:
    """A picture kept as brightness steps on a ramp until the end, so shading, light and dither stay in the palette."""

    def __init__(self, colours, base):
        self.ramp = ramp(colours)
        self.v = np.full((H, W), float(base))
        self.over = np.zeros((H, W, 4))

    def rect(self, x, y, w, h, v): self.v[max(0, y):max(0, y + h), max(0, x):max(0, x + w)] = v

    def add(self, x, y, w, h, dv): self.v[max(0, y):max(0, y + h), max(0, x):max(0, x + w)] += dv

    def beam(self, x, y, w, h, v, upright=True):
        """A girder: lit edge, body, dark edge, a dark line round it."""
        self.rect(x - 1, y - 1, w + 2, h + 2, 0)
        self.rect(x, y, w, h, v)
        if upright:
            self.rect(x, y, 2, h, v + 1.2)
            self.rect(x + w - 2, y, 2, h, v - 0.9)
        else:
            self.rect(x, y, w, 1, v + 1.4)
            self.rect(x, y + h - 2, w, 2, v - 0.9)

    def ink(self, x, y, w, h, c, a=255): self.over[max(0, y):y + h, max(0, x):x + w] = (*c, a)

    def done(self, light, floor=0.0):
        v = self.v * light + floor
        y, x = np.mgrid[0:H, 0:W]
        i = np.clip(np.floor(v + 0.5 + BAYER[y % 4, x % 4] * 0.8), 0, len(self.ramp) - 1).astype(int)
        out = np.zeros((H, W, 4))
        out[:, :, :3] = self.ramp[i]
        out[:, :, 3] = 255
        a = self.over[:, :, 3:] / 255.0
        lit = np.clip(0.35 + light[:, :, None] * 0.65, 0, 1)
        out[:, :, :3] = out[:, :, :3] * (1 - a) + self.over[:, :, :3] * lit * a
        return out


def spill(lamps, reach=150.0, left=0.30):
    """Light on the wall: cones under the lamps, falling away to the dim left side where things are read."""
    y, x = np.mgrid[0:H, 0:W].astype(float)
    side = np.clip((x - BAY + 60) / 130.0, 0, 1)
    light = left + (0.88 - left) * side * side
    for lx, ly, width, gain in lamps:
        down = np.clip((y - ly) / reach, 0, 1)
        off = np.abs(x - lx) / (width * 0.35 + down * width)
        light += gain * np.clip(1 - off, 0, 1) ** 0.8 * (1 - down) ** 1.1 * (y >= ly)
    return np.clip(light, 0, 1.6)


# ---------------------------------------------------------------- the two built yards

def steel(name, colours, trim, lampcol, seed):
    p = Paint(colours, 2.6)
    r = np.random.default_rng(seed)
    asc = name == 'asc'
    # back wall: plates, each a little lighter or darker, with a seam and rivets
    step = 38 if asc else 30
    for i, x in enumerate(range(0, W, step)):
        for j, y in enumerate((22, 66)):
            shade = 2.5 + r.random() * 0.7
            p.rect(x, y, step, 44, shade)
            p.rect(x, y, step, 1, shade + 0.7)
            p.rect(x + step - 1, y, 1, 44, 0.8)
            p.rect(x, y + 43, step, 1, 0.8)
            for c in (4, step - 6): p.rect(x + c, y + 4, 1, 1, shade + 1.5)
            if not asc and r.random() < 0.35:
                p.rect(x + 7, y + 13, step - 14, 16, shade - 0.8)   # a louvre
                for k in range(4): p.rect(x + 8, y + 15 + k * 4, step - 16, 1, shade + 0.8)
    if asc:   # tall ceramic ribs with a gold seam up the middle
        for x in range(20, W, 76):
            p.beam(x, 20, 12, 92, 4.2)
            p.ink(x + 5, 20, 2, 92, trim[1])
            p.ink(x + 5, 20, 1, 92, trim[2])
    else:     # pipes along the wall, with couplings
        for y, w in ((50, 5), (58, 3)):
            p.rect(0, y - 1, W, w + 2, 0.4)
            p.rect(0, y, W, w, 3.0)
            p.rect(0, y, W, 1, 4.4)
            for x in range(14, W, 62): p.rect(x, y - 1, 5, w + 2, 4.2)
    # overhead: the rail the crane runs on
    p.rect(0, 0, W, 20, 1.0)
    p.beam(0, 12, W, 7, 3.6, False)
    for x in range(-6, W, 18):   # trusses above the rail
        for k in range(11):
            for t in (0, 1): p.rect(x + k + t, 11 - k, 1, 1, 2.6); p.rect(x + 18 - k + t, 11 - k, 1, 1, 2.2)
    # deck: plates running away from us, then the lip
    p.rect(0, 110, W, 26, 2.2)
    for y, v in ((111, 3.8), (115, 1.2), (121, 1.0), (129, 0.8)): p.rect(0, y, W, 1, v)
    for x in range(-60, W + 60, 34):
        for y in range(112, 129):
            xx = int(MID[0] + (x - MID[0]) * (0.86 + (y - 112) * 0.018))
            if 0 <= xx < W: p.v[y, xx] = 1.0
    p.rect(0, 129, W, 7, 3.2)
    p.rect(0, 129, W, 1, 4.8)
    if asc:
        p.ink(0, 131, W, 1, trim[2]); p.ink(0, 132, W, 1, trim[1])
        for x in range(8, W, 24): p.ink(x, 130, 3, 4, trim[2])
    else:
        for x in range(W):
            for y in range(130, 136):
                if (x + y) % 16 < 8: p.over[y, x] = (*trim[2], 255)
                else: p.over[y, x] = (*trim[0], 255)
    # the frame of the bay itself
    for x in (BAY - 4, W - 12):
        p.beam(x, 0, 12, 130, 4.4)
        for y in range(6, 128, 12): p.rect(x + 5, y, 2, 2, 1.2)
        if asc:
            p.ink(x + 5, 0, 2, 130, trim[1]); p.ink(x + 5, 0, 1, 130, trim[2])
        else:
            for y in range(84, 126):
                for xx in range(x + 1, x + 11):
                    if (xx + y) % 14 < 7: p.over[y, xx] = (*trim[2], 255)
    # crane trolley parked at the end of its rail
    p.beam(BAY - 58, 8, 26, 14, 3.4)
    p.rect(BAY - 46, 22, 1, 18, 0.3); p.rect(BAY - 45, 22, 1, 18, 3.6)
    p.beam(BAY - 50, 40, 10, 5, 3.6)
    lamps = [(MID[0] - 40, 20, 60, 0.95), (MID[0] + 40, 20, 60, 0.95)]
    out = p.done(spill(lamps))
    for lx, ly, _, _ in lamps:
        for dy, half, a in ((-1, 9, 255), (0, 9, 255), (1, 7, 255)):
            out[ly + dy, lx - half:lx + half, :3] = lampcol[0] if dy < 1 else lampcol[1]
        out[ly - 4:ly - 1, lx - 11:lx + 11, :3] = p.ramp[2]
        out[ly - 4, lx - 11:lx + 11, :3] = p.ramp[4]
    return out


# ---------------------------------------------------------------- the grown one

def womb():
    cols = '05060d 0b0d1c 151430 241d47 33305c 3f4c6b 4c7a78 7fb39a c6e0b4'
    p = Paint(cols, 2.0)
    y, x = np.mgrid[0:H, 0:W].astype(float)
    n = noise(W, H, 22, 1) * 0.6 + noise(W, H, 9, 2) * 0.4
    p.v = 1.3 + n * 2.1
    # membrane folds, slow bands bent by the noise
    p.v += 0.65 * np.sin(x * 0.055 + n * 7.0 + y * 0.03)
    # veins: the thin places between two noises
    m = noise(W, H, 34, 5) - noise(W, H, 34, 6)
    p.v[np.abs(m) < 0.022] += 1.3
    # ribs arching over from the back, meeting above and below
    for k, cx in enumerate(range(-20, W + 60, 46)):
        for yy in range(H):
            t = (yy - 66) / 70.0
            bow = 24 * (1 - t * t)
            wide = 4.0 + 3.4 * abs(t) ** 1.5
            at = cx + bow
            for xx in range(int(at - wide - 1), int(at + wide + 2)):
                if not 0 <= xx < W: continue
                d = (xx - at) / wide
                if abs(d) > 1: p.v[yy, xx] *= 0.45; continue
                p.v[yy, xx] = 4.3 - d * 1.9 - abs(d) ** 3 * 1.2 + (0.8 if (yy + k * 5) % 13 == 0 else 0)
    # the pool it all stands in
    pool = 114 + np.round(1.6 * np.sin(np.arange(W) * 0.10) + 1.2 * np.sin(np.arange(W) * 0.037 + 2)).astype(int)
    glow = np.zeros((H, W))
    for xx in range(W):
        p.v[pool[xx]:, xx] = 2.4 + 1.1 * np.sin(np.arange(pool[xx], H) * 0.9 + xx * 0.05) * 0.5
        p.v[pool[xx], xx] = 6.2
        p.v[pool[xx] + 1, xx] = 4.4
        glow[:pool[xx], xx] = np.clip(1 - (pool[xx] - np.arange(pool[xx])) / 60.0, 0, 1) ** 2
    side = np.clip((x - BAY + 60) / 130.0, 0, 1) ** 1.4
    light = 0.36 + 0.44 * side + 0.42 * glow * side
    # light from inside the wall around the ship
    d = np.hypot((x - MID[0]) / 92.0, (y - MID[1]) / 62.0)
    light += 0.55 * np.clip(1 - d, 0, 1)
    out = p.done(np.clip(light, 0, 1.5))
    # lit nodes, brighter toward the ship
    r = np.random.default_rng(9)
    for i in range(46):
        nx, ny = int(r.random() * (W - 12)) + 6, int(r.random() * 100) + 6
        bright = 0.30 + 0.70 * side[ny, nx]
        core, rim = np.array((190, 255, 226.)), np.array((52, 150, 132.))
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                q = abs(dx) + abs(dy)
                if q > 2: continue
                c = core if q == 0 else rim
                a = bright * (1.0 if q == 0 else 0.62 if q == 1 else 0.26)
                out[ny + dy, nx + dx, :3] = out[ny + dy, nx + dx, :3] * (1 - a) + c * a
    # mouth of the bay: a thick lip of bone
    for yy in range(H):
        t = (yy - 68) / 68.0
        for base, sign in ((BAY + 2, 1), (W - 6, -1)):
            at, wide = base + sign * 9 * t * t, 6 + 3 * t * t
            for xx in range(int(at - wide - 1), int(at + wide + 2)):
                if not 0 <= xx < W: continue
                d = (xx - at) / wide
                k = 0 if abs(d) > 1 else 6.3 - (d * 0.5 + 0.5) * 3.2 - (0.9 if (yy // 5) % 4 == 0 else 0)
                out[yy, xx, :3] = p.ramp[int(np.clip(round(k), 0, 8))]
    return out


GOLD, HAZARD = ((54, 34, 12), (150, 108, 48), (238, 200, 118)), ((22, 20, 18), (120, 86, 22), (196, 142, 40))
ASC = '060507 100d10 1c181c 2c2729 443d3a 6b6156 9c8f7a cfc3a6 f2ead2'
CON = '04060a 0a0f18 131b28 1f2b3c 304056 485d76 6b839b 9db2c4 dbe7ee'


def berths():
    save(steel('asc', ASC, GOLD, ((255, 255, 255), (170, 240, 246)), 3), 'berth_asc')
    save(steel('con', CON, HAZARD, ((255, 250, 230), (255, 206, 120)), 4), 'berth_con')
    save(womb(), 'berth_cho')


# ---------------------------------------------------------------- what holds the ship

def arms():
    w, h = 18, 76
    for name, cols, trim in (('asc', ramp(ASC), GOLD), ('con', ramp(CON), HAZARD)):
        a = np.zeros((h, w, 4))

        def box(x, y, bw, bh, v, c=None):
            a[y:y + bh, x:x + bw] = (*(cols[v] if c is None else c), 255)
        box(2, 0, 14, 34, 0); box(3, 0, 12, 33, 4); box(3, 0, 3, 33, 6); box(12, 0, 3, 33, 2)      # housing
        for y in range(5, 32, 9): box(3, y, 12, 2, 1)
        box(4, 30, 10, 3, 5, trim[2] if name == 'asc' else None)
        box(6, 34, 6, 30, 0); box(7, 34, 4, 30, 6); box(7, 34, 1, 30, 8); box(10, 34, 1, 30, 3)     # polished rod
        box(1, 62, 16, 14, 0); box(2, 63, 14, 7, 5); box(2, 63, 14, 1, 7); box(2, 69, 14, 1, 2)     # the pad
        for x in (2, 12): box(x, 70, 4, 5, 4); box(x, 70, 1, 5, 6)
        box(6, 70, 6, 3, 1)
        for x in range(2, 16):
            if name == 'con' and (x % 6) < 3: a[65:68, x] = (*trim[2], 255)
        if name == 'asc': box(4, 65, 10, 2, 5, trim[2])
        save(a, 'arm_' + name)
    a = np.zeros((h, w, 4))
    c = ramp('07060d 1a1230 33305c 3f5a6b 4c8a7c 7fbd9e c6ecc0')
    for y in range(h):
        t = y / (h - 1.0)
        cx = 9 + 2.6 * math.sin(t * 5.2)
        half = 5.6 - 3.2 * t if t < 0.8 else 2.4 + (t - 0.8) * 22
        half = min(half, 6.6)
        for x in range(w):
            d = (x + 0.5 - cx) / half
            if abs(d) > 1.0 + 1.1 / half: continue
            v = 0 if abs(d) > 1 else 4.6 - (d * 0.5 + 0.5) * 3.6 + (1.0 if y % 7 == 0 else 0)
            a[y, x] = (*c[int(np.clip(round(v), 0, 6))], 255)
    for x, y in ((6, 71), (9, 73), (12, 71)): a[y - 1:y + 1, x - 1:x + 1] = (198, 255, 226, 255)
    a[74:, 7:11] = 0
    save(a, 'arm_cho')


# ---------------------------------------------------------------- the stamps

def stamps():
    for word, tilt, seed in (('SOLD', 9, 1), ('GROWN', 7, 2), ('REPAIRED', 6, 3), ('HEALED', 7, 4)):
        font = ImageFont.truetype(FONT, 16)
        probe = Image.new('L', (400, 40)); d = ImageDraw.Draw(probe); d.fontmode = '1'
        d.text((8, 8), word, 255, font)
        box = probe.getbbox()
        k = 3 if len(word) < 6 else 2
        worn = 0.27 if k == 3 else 0.18   # thin letters cannot lose as much
        text = probe.crop(box)
        text = text.resize((text.width * k, text.height * k), 0)
        w, h = text.width + 36, text.height + 30
        plate = Image.new('L', (w, h))
        d = ImageDraw.Draw(plate)
        d.rectangle((0, 0, w - 1, h - 1), 255); d.rectangle((4, 4, w - 5, h - 5), 0)
        d.rectangle((7, 7, w - 8, h - 8), 255); d.rectangle((9, 9, w - 10, h - 10), 0)
        for at in ((0, 0), (w - 3, 0), (0, h - 3), (w - 3, h - 3)): d.rectangle((*at, at[0] + 2, at[1] + 2), 0)
        plate.paste(text, (18, 15))
        big = plate.resize((w * 4, h * 4), 0).rotate(tilt, resample=Image.BICUBIC, expand=True)
        a = np.array(big.resize((big.width // 4, big.height // 4), Image.BOX)).astype(float)
        hh, ww = a.shape
        # the pad was not evenly wet: thin patches, and specks where it missed
        wet = noise(ww, hh, 11, seed * 7) * 0.65 + noise(ww, hh, 3, seed * 7 + 1) * 0.35
        out = np.full((hh, ww, 4), 255.0)
        out[:, :, 3] = np.where(a > 118, np.where(wet < worn, 0, np.where(wet < worn + 0.13, 165, 255)), 0)
        save(out, 'stamp_' + word.lower())


JOBS = {'berths': berths, 'arms': arms, 'stamps': stamps}
if __name__ == '__main__':
    for job in sys.argv[1:] or JOBS: JOBS[job]()
