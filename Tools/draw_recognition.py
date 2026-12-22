"""Draws the marks of recognition that were made by hand rather than in PixelLab:

  insignia   the badge a ship wears once it is Veteran II or III, 24x24, in each fleet's own metal:
             the Prime's gilt shield (asc), a riveted service plate (con), a living shell (cho)
  frames     what the Fleet Log puts round a rare variant's picture, 200x236: gilt for a Gilded hull,
             a red banner for a Red Banner one

    python Tools/draw_recognition.py [insignia|frames ...]     (both when none is named)
"""
import math
import os
import sys
import numpy as np
from PIL import Image

OUT = os.path.join('Assets', '_Project', 'Art', 'UI', 'Recognition')


def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def save(a, name):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name + '.png'))
    print(f'{name}: {a.shape[1]}x{a.shape[0]}')


def put(a, x, y, c, alpha=255):
    x, y = int(x), int(y)
    if 0 <= y < a.shape[0] and 0 <= x < a.shape[1]: a[y, x] = (*rgb(c), alpha)


def box(a, x, y, w, h, c, alpha=255):
    for j in range(int(h)):
        for i in range(int(w)): put(a, x + i, y + j, c, alpha)


def edge(mask):
    """The cells of a shape that touch its outside."""
    pad = np.pad(mask, 1)
    inner = pad[:-2, 1:-1] & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:]
    return mask & ~inner


# ---------------------------------------------------------------- insignia

def shape(rows):
    """A 24-wide mask from the half-width of each row (0: empty), even about the middle."""
    m = np.zeros((24, 24), bool)
    for y, h in enumerate(rows): m[y, 12 - h:12 + h] = h > 0
    return m


def plated(m, dark, rim_lo, rim_hi, face_lo, face_hi):
    """A dark outline, a two-tone rim lit from the upper left, and a face that darkens downward."""
    a = np.zeros((24, 24, 4))
    out = edge(m)
    rim = edge(m & ~out)
    face = m & ~out & ~rim
    for y, x in zip(*np.nonzero(m)):
        c = dark if out[y, x] else (rim_hi if x + y < 23 else rim_lo) if rim[y, x] else face_hi if y < 11 else face_lo
        put(a, x, y, c)
    return a, face


def asc(rank):
    # a pointed shield with the Prime's stone at its head and a ray either side of it
    a, face = plated(shape([0, 2, 4, 10, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 9, 8, 7, 5, 4, 2, 1, 0]),
                     '150c06', 'a3763a', 'ffe9a8', '2a1410', '47201a')
    box(a, 11, 2, 2, 4, '7ff0ff'); box(a, 11, 2, 2, 1, 'ffffff')
    for x in (7, 16): box(a, x, 1, 1, 3, 'ffe9a8'); put(a, x, 0, '150c06'); put(a, x - 1, 1, '150c06'); put(a, x + 1, 1, '150c06')
    y0 = 6 if rank == 3 else 8
    for k in range(rank):                                  # chevrons, ivory over gilt, kept inside the rim
        for dx in range(9):
            for x in (11 - dx, 12 + dx):
                y = y0 + k * 4 + dx // 2
                if face[y, x]: put(a, x, y, 'fff6da')
                if face[y + 1, x]: put(a, x, y + 1, 'd39d47')
    return a


def con(rank):
    # a hexagonal plate, a rivet in each corner, and a red service bar for each rank
    a, _ = plated(shape([0, 0, 6, 7, 8, 9, 10, 11, 11, 11, 11, 11, 11, 11, 11, 11, 11, 10, 9, 8, 7, 6, 0, 0]),
                  '070a10', '5d7388', 'd3e2ea', '141f30', '22314a')
    for x, y in ((7, 5), (16, 5), (7, 18), (16, 18)): put(a, x, y, 'f2f8fb')
    h, gap = 3, 1 if rank == 3 else 2
    y0 = 12 - (rank * h + (rank - 1) * gap) // 2
    for k in range(rank):
        y = y0 + k * (h + gap)
        box(a, 6, y, 12, h, 'c23a34'); box(a, 6, y, 12, 1, 'ff8b6e'); box(a, 6, y + h - 1, 12, 1, '7a1d22')
        box(a, 11, y, 2, h, 'f6ead0')
    return a


def cho(rank):
    # a seed standing on its point between two horns, and a light alive in it for each rank, one above another
    m = shape([1, 2, 3, 4, 5, 5, 6, 6, 6, 7, 7, 7, 7, 7, 6, 6, 6, 5, 5, 4, 3, 2, 1, 0])
    for y, (x0, x1) in {5: (1, 2), 6: (0, 3), 7: (0, 3), 8: (1, 4), 9: (1, 5), 10: (2, 6), 11: (3, 6), 12: (4, 6)}.items():
        m[y, x0:x1 + 1] = True
        m[y, 23 - x1:24 - x0] = True
    a, _ = plated(m, '07060d', '6b9a86', 'f1f2d2', '1b1230', '33244f')
    for cy in ((5.5, 11.5, 17) if rank == 3 else (8, 15)):
        for y in range(24):
            for x in range(24):
                d = abs(x - 11.5) * 0.9 + abs(y - cy)
                if d < 1: put(a, x, y, 'f4ffe9')
                elif d < 2.1: put(a, x, y, '7df0c6')
                elif d < 3.1: put(a, x, y, '5a4a9c')
    return a


def insignia():
    for name, draw in (('asc', asc), ('con', con), ('cho', cho)):
        for rank in (2, 3): save(draw(rank), f'insignia_{name}_{rank}')


# ---------------------------------------------------------------- frames for the rare

W, H = 200, 236


def mirror(a, both=True):
    """Finish a drawing made in its left half (and top half) by turning it over."""
    a[:, W // 2:] = a[:, :W // 2][:, ::-1]
    if both: a[H // 2:] = a[:H // 2][::-1]


def gilt():
    a = np.zeros((H, W, 4))
    G = ('3a2408', '8a6026', 'd9a94e', 'ffe9a8')
    # a double line with a dark ground between
    for i, c in enumerate((G[0], G[3], G[2], G[1], G[0], None, None, G[1], G[0])):
        if c is None: continue
        box(a, i, i, W - 2 * i, 1, c); box(a, i, i, 1, H - 2 * i, c)
    # a leaf curling out of each corner along both sides
    for along in (True, False):
        for t in range(46):
            x, y = 9 + t, 9 + round(9 * math.sin(math.pi * min(1, t / 40)) * (1 - t / 60))
            for k, c in ((-1, G[0]), (0, G[3] if t < 30 else G[2]), (1, G[2]), (2, G[0])):
                put(a, *((x, y + k) if along else (y + k, x)), c)
        for t0, n in ((13, 9), (24, 8), (34, 6)):            # its leaves
            for t in range(n):
                x, y = 9 + t0 + t, 20 - t0 // 6 + t // 2
                fat = 1 + (0 < t < n - 2)
                for k in range(-1, fat + 1): put(a, *((x, y + k) if along else (y + k, x)), G[0] if k in (-1, fat) else G[3] if k == 0 else G[2])
    for r in range(7, 0, -1):                                # a stone set in the corner
        for x in range(24):
            for y in range(24):
                if abs(x - 11) + abs(y - 11) < r: put(a, x, y, {7: G[0], 6: G[2], 5: G[3]}.get(r, '12323c' if r == 4 else '3fc6dc' if r > 1 else 'ffffff'))
    mirror(a)
    # the Prime's sun at the head of it: rays either side of a disc
    cx = W / 2 - 0.5
    for y in range(0, 26):
        for x in range(60, 140):
            dx, dy = x - cx, y - 4
            d, ang = math.hypot(dx, dy), math.degrees(math.atan2(dy, dx)) % 360
            ray = min(abs((ang - k * 22.5 + 180) % 360 - 180) for k in range(16))
            if d < 5: put(a, x, y, 'fff6da')
            elif d < 7: put(a, x, y, G[2])
            elif d < 8.2: put(a, x, y, G[0])
            elif d < (21 if round(ang / 22.5) % 2 == 0 else 15) and ray * d < 95: put(a, x, y, G[3] if ray * d < 50 else G[1])
    return a


def banner():
    a = np.zeros((H, W, 4))
    S = ('0a0e14', '2b3542', '63768a', 'bfd0da')
    for i, c in enumerate((S[0], S[3], S[2], S[1], S[0])):
        box(a, i, i, W - 2 * i, 1, c); box(a, i, i, 1, H - 2 * i, c)
    # riveted brackets
    for x in range(30):
        for y in range(30):
            if x + y > 31 or x < 5 and y < 5 and x + y < 2: continue
            if x < 5 or y < 5 or x + y > 28: c = S[3] if x == 1 or y == 1 else S[2] if x < 4 or y < 4 else S[0]
            else: c = S[2] if (x * 7 + y * 3) % 11 else S[1]
            put(a, x, y, c)
    for x, y in ((9, 9), (19, 8), (8, 19)):
        box(a, x - 2, y - 2, 5, 5, S[0]); box(a, x - 1, y - 1, 3, 3, S[3]); put(a, x + 1, y + 1, S[2])
    mirror(a)
    # the banner: a strip of red cloth hung across the head of it, its two ends cut and hanging down the sides
    R = ('3a0b10', '7d1a20', 'b92f2c', 'e2553f')
    def cloth(x, y, top, bottom, fold):
        c = R[0] if y in (top, bottom) else R[1 + (0 if fold < -0.35 else 2 if fold > 0.55 else 1)]
        put(a, x, y, c)
    for x in range(34, W - 34):
        sag = round(5 * math.sin(math.pi * (x - 34) / (W - 69)))
        for y in range(2 + sag, 15 + sag): cloth(x, y, 2 + sag, 14 + sag, math.sin(x * 0.17 + y * 0.22))
    for side in (0, 1):
        for i in range(17):
            x = 32 + i if side == 0 else W - 33 - i
            cut = 52 - abs(i - 8) * 1.2 + (8 if side else 0)       # a swallowtail
            for y in range(1, int(cut)):
                put(a, x, y, R[0] if i in (0, 16) or y == int(cut) - 1 else R[1 + (0 if math.sin(i * 0.8 + y * 0.12) < -0.35 else 2 if math.sin(i * 0.8 + y * 0.12) > 0.6 else 1)])
        x0 = 32 if side == 0 else W - 49
        box(a, x0 + 6, 5, 5, 5, S[0]); box(a, x0 + 7, 6, 3, 3, S[3])
    # the Council's three bars on the cloth
    for k in range(3): box(a, W // 2 - 13 + k * 10, 9, 6, 6, 'f6ead0')
    for k in range(3): box(a, W // 2 - 13 + k * 10, 14, 6, 1, 'b79f7c')
    return a


def frames():
    save(gilt(), 'log_frame_gilded')
    save(banner(), 'log_frame_banner')


if __name__ == '__main__':
    for name in sys.argv[1:] or ('insignia', 'frames'): globals()[name]()
