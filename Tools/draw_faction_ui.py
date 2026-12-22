"""Draws the faction-specific interface art that was made by hand rather than in PixelLab:

  kit        the drawn UI kit (ui2_*) in each fleet's own metal: gilt and ivory (asc), scratched steel with
             identification plates (con), chitin and bone (cho); same sizes and the same lit strips as the kit
  ornament   what sits on a window's frame: the Prime's sun crest, a riveted name plate, living tendrils
  decrees    the Edicts' pictures: the game's own scenes engraved in gold (one per Edict, one per hunted commander)
  seals      the Prime's wax seal, whole, broken and kept
  council    signal lamps and the officers' identification photographs

    python Tools/draw_faction_ui.py [kit|ornament|decrees|seals|council ...]     (everything when none is named)
"""
import math
import os
import sys
import numpy as np
from PIL import Image

ART = os.path.join('Assets', '_Project', 'Art')
KIT, OUT = os.path.join(ART, 'UI', 'Kit'), os.path.join(ART, 'UI', 'Faction')
rng = np.random.default_rng(4)


def ramp(text): return np.array([[int(h[i:i + 2], 16) for i in (0, 2, 4)] for h in text.split()], float)


def save(a, name, folder=OUT):
    os.makedirs(folder, exist_ok=True)
    im = a if isinstance(a, Image.Image) else Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGBA')
    im.save(os.path.join(folder, name + '.png'))
    print(f'{name}: {im.width}x{im.height}')


def load(*path): return np.array(Image.open(os.path.join(ART, *path) + '.png').convert('RGBA')).astype(float)


def blank(w, h): return np.zeros((h, w, 4))


def dot(a, x, y, c, alpha=255):
    x, y = int(round(x)), int(round(y))
    if 0 <= y < a.shape[0] and 0 <= x < a.shape[1]: a[y, x] = (*c, alpha)


def outline(a, c):
    """A one-pixel dark line round everything drawn, on the empty pixels beside it."""
    solid = a[:, :, 3] > 0
    near = np.zeros_like(solid)
    near[1:] |= solid[:-1]; near[:-1] |= solid[1:]; near[:, 1:] |= solid[:, :-1]; near[:, :-1] |= solid[:, 1:]
    a[near & ~solid] = (*c, 255)


# ---------------------------------------------------------------- the kit in three metals

# dark line to highlight; the last entry is the interior's colour
METAL = {
    'asc': (ramp('0a0705 231710 463322 77603f a68e64 cfbd95 ece2c6 fffaee'), (23, 19, 20)),
    'con': (ramp('07090d 161b24 2b3542 435162 63768a 8fa5b6 bfd0da f2f8fb'), (22, 29, 44)),
    'cho': (ramp('07060d 1a1230 2c2447 2f4a56 477a72 82ad92 c4d3ac f4f2d6'), (14, 24, 34)),
}
PLATES = {'ui2_window': (96, 80), 'ui2_panel': (12, 18), 'ui2_well': (12, 16), 'ui2_key': (17, 17), 'ui2_chip': (12, 12)}


def interior(a):
    """The flat middle of a plate: everything reached from the centre without crossing the frame."""
    h, w = a.shape[:2]
    c = a[h // 2, w // 2, :3]
    seen, stack = np.zeros((h, w), bool), [(h // 2, w // 2)]
    while stack:
        y, x = stack.pop()
        if not (0 <= y < h and 0 <= x < w) or seen[y, x] or np.abs(a[y, x, :3] - c).sum() > 30: continue
        seen[y, x] = True
        stack += [(y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)]
    return seen


def kit():
    for fac, (metal, floor) in METAL.items():
        for name in PLATES:
            if fac == 'cho':
                save(shell(name), f'{name}_{fac}')
                continue
            a = load('UI', 'Kit', name)
            inside = interior(a)
            h, w = a.shape[:2]
            lum = a[:, :, :3] @ (0.3, 0.55, 0.15)
            # brighter plates reach further up the ramp: the kit's own shading picks the step, so its rivets and seams stay
            k = np.clip((lum / 200.0) ** 0.72 * (len(metal) - 1), 0, len(metal) - 1)
            if name == 'ui2_well': k = np.where(k > 1, 1 + (k - 1) * .52, k)     # a sunk tray is in shadow: what is picked must outshine it
            out = a.copy()
            out[:, :, :3] = metal[np.rint(k).astype(int)]
            shade = lum / max(1, lum[h // 2, w // 2])
            out[inside, :3] = np.array(floor) * shade[inside][:, None]
            frame = (a[:, :, 3] > 0) & ~inside
            if fac == 'con': worn(out, frame, name)
            if fac == 'asc': gilt(out, frame, k)
            save(out, f'{name}_{fac}')
    save(pores(), 'ui2_window_lit_cho')


def worn(out, frame, name):
    """Scratches: short bright diagonal nicks with a dark lip, only on the frame's corners (the middle is stretched)."""
    h, w = frame.shape
    bx, by = PLATES[name]
    for _ in range({'ui2_window': 34, 'ui2_panel': 5, 'ui2_key': 4}.get(name, 0)):
        x, y = rng.integers(0, bx), rng.integers(0, by)
        if rng.random() < .5: x = w - 1 - x
        if rng.random() < .5: y = h - 1 - y
        for i in range(rng.integers(2, 6)):
            px, py = x + i, y - i // 2
            if 0 <= px < w and 0 <= py < h - 1 and frame[py, px] and out[py, px, :3].sum() > 180:
                out[py, px, :3] = np.minimum(255, out[py, px, :3] * 1.35 + 20)
                if frame[py + 1, px]: out[py + 1, px, :3] *= .72


def gilt(out, frame, k):
    """The brightest metal is ivory ceramic, and the seam beside every dark line is polished gold."""
    dark = frame & (k < 1.6)
    beside = np.zeros_like(dark)
    beside[1:] |= dark[:-1]; beside[:, 1:] |= dark[:, :-1]
    seam = beside & frame & (k >= 2.4)
    out[seam, :3] = (214, 160, 58)


def shell(name):
    """A Chorus plate: a rounded ridge of bone over dark chitin, ribbed at the corners, lit where it meets the inside.
    Between the corners the plate is stretched, so there it is the same all the way along."""
    metal, floor = METAL['cho']
    w, h = Image.open(os.path.join(KIT, name + '.png')).size
    thick, radius = {'ui2_window': (25, 40), 'ui2_panel': (8, 15), 'ui2_well': (7, 13), 'ui2_key': (10, 17), 'ui2_chip': (7, 12)}[name]
    out = blank(w, h)
    for y in range(h):
        for x in range(w):
            # distance in from a rounded outline, and the way the outline faces there
            qx, qy = max(radius - x, x - (w - 1 - radius), 0), max(radius - y, y - (h - 1 - radius), 0)
            if qx and qy: d, ang = radius - math.hypot(qx, qy), math.atan2(qy, qx)
            else: d, ang = min(x, y, w - 1 - x, h - 1 - y), 0
            if d < 0: continue
            if d >= thick:
                near = min(1, (d - thick) / 5)
                out[y, x] = (*(np.array(floor) * (.62 + .38 * near)), 255)
                continue
            k = d / thick
            # lit from the top left like the kit, by the way the edge faces, blended round the corners
            side = .35 if x < w / 2 else -.35
            level = .75 if y < h / 2 else -.75
            if qx and qy: lit = side + (level - side) * ang / (math.pi / 2)
            else: lit = level if min(y, h - 1 - y) == d else side
            tone = [5.6, 4.6, 3.4, 2.6][int(k * 4)] + lit * 1.7 if k < .56 else 1.5 + lit * .5
            if qx and qy and thick > 9 and k < .56:                                 # ribs across the ridge
                along = ang * radius
                step = 11 if thick > 20 else 7
                tone += (-1.5, .7)[int(along % step) > 1] if int(along % step) < 4 else 0
            if name == 'ui2_well': tone = 1 + (tone - 1) * .6
            if d < 1: tone = 0
            if .56 <= k < .56 + 1.2 / thick: tone = 0                            # the groove under the ridge
            c = metal[int(np.clip(round(tone), 0, 7))]
            if d >= thick - 1: c = np.array((30, 104, 96))                       # light seeping out of the seam
            out[y, x] = (*c, 255)
    return out


def pores():
    """The window's lit strips for the Chorus: a row of pores that shrinks along the ridge (white, coloured by the game)."""
    a = blank(224, 180)
    for i, (x, r) in enumerate(((36, 1.6), (44, 2.4), (54, 3.2), (65, 2.6), (74, 1.8))):
        for cx in (x, 223 - x):
            for y in range(180):
                for xx in range(int(cx - 6), int(cx + 7)):
                    q = math.hypot((xx - cx) / 1.35, y - 6.5)
                    if q <= r: a[y, xx] = (255, 255, 255, 255) if q < r - .9 else (190, 190, 190, 255)
    return a


# ---------------------------------------------------------------- what sits on the frame

GOLD = ramp('3a220c 7a4f1a b98a36 e6bf62 fff0b4')


def stroke(a, pts, width, colours):
    """A tapering metal line along points: dark below, light above."""
    n = len(pts)
    for i, (x, y) in enumerate(pts):
        r = max(.5, width * (1 - i / n * .75) / 2)
        for dy in np.arange(-r, r + .1, .5):
            for dx in np.arange(-r, r + .1, .5):
                if dx * dx + dy * dy <= r * r + .1:
                    c = colours[int(np.clip(round((1 - (dy + dx * .4) / max(r, .8)) / 2 * (len(colours) - 1)), 0, len(colours) - 1))]
                    dot(a, x + dx, y + dy, c)


def scroll(cx, cy, r0, r1, a0, a1, n=120):
    """A spiral from radius r0 at angle a0 to r1 at a1 (degrees)."""
    t = np.linspace(0, 1, n)
    r, ang = r0 + (r1 - r0) * t, np.radians(a0 + (a1 - a0) * t)
    return [(cx + math.cos(b) * q, cy + math.sin(b) * q) for q, b in zip(r, ang)]


def crest():
    """The Prime's sun between two scrolls: the middle of an Ascendancy window's top edge."""
    w, h = 172, 40
    a = blank(w, h)
    cx, cy = 86, 20
    for s in (-1, 1):
        def side(pts): return [(cx + s * (x - cx), y) for x, y in pts]
        t = np.linspace(0, 1, 160)
        stem = [(cx + 16 + 62 * q, cy + 3 - 7 * math.sin(q * math.pi * 1.5)) for q in t]
        stroke(a, side(stem), 4, GOLD)
        stroke(a, side(scroll(cx + 34, cy + 6, 9, 2, -100, 330)), 2.6, GOLD)
        stroke(a, side(scroll(cx + 54, cy - 3, 8, 2, 100, -320)), 2.6, GOLD)
        stroke(a, side(scroll(cx + 73, cy + 4, 7, 1.5, -80, 340)), 2.4, GOLD)
    for i in range(16):
        ang = math.radians(i * 22.5)
        long = 19 if i % 2 == 0 else 14
        for q in np.arange(9, long, .4):
            wide = (1 - (q - 9) / (long - 9)) * 1.6
            for o in np.arange(-wide, wide + .1, .5):
                x, y = cx + math.cos(ang) * q - math.sin(ang) * o, cy + math.sin(ang) * q + math.cos(ang) * o
                dot(a, x, y, GOLD[3 if o * math.cos(ang) - .3 < 0 else 1])
    for y in range(h):
        for x in range(w):
            d = math.hypot(x - cx, y - cy)
            if d <= 10.4:
                lit = (cx - x + cy - y) / 15
                c = GOLD[int(np.clip(round(2.4 + lit * 2), 1, 4))]
                if 6.6 < d < 7.8: c = GOLD[0]
                a[y, x] = (*c, 255)
            # the lidded eye in it
            if abs(y - cy) <= 3.2 * math.sqrt(max(0, 1 - ((x - cx) / 6.2) ** 2)): a[y, x] = (26, 14, 12, 255)
            if d <= 2.2: a[y, x] = (255, 244, 200, 255)
    outline(a, (18, 10, 6))
    save(a, 'dress_asc')


def nameplate():
    """A riveted aluminium identification plate, scratched, with a hazard tab: a Concord window's bottom edge."""
    w, h = 148, 24
    a = blank(w, h)
    m = METAL['con'][0]
    for y in range(h):
        for x in range(w):
            if x + y < 4 or (w - 1 - x) + y < 4 or x + (h - 1 - y) < 4 or (w - 1 - x) + (h - 1 - y) < 4: continue
            c = m[5]
            if y <= 1 or x <= 1: c = m[7]
            elif y >= h - 2 or x >= w - 2: c = m[3]
            elif y % 3 == 0: c = m[5] * .95
            a[y, x] = (*c, 255)
    for x in range(98, 134):
        for y in range(7, 17): a[y, x] = (*((222, 160, 44) if (x + y) // 5 % 2 else (30, 28, 34)), 255)
    # stamped digits: 3 x 5 strokes, two pixels thick would not fit, so one pixel with a lit lower edge
    glyph = {'C': '111100100100111', 'O': '111101101101111', 'N': '101111111111101', '-': '000000111000000', '0': '111101101101111',
             '7': '111001010010010', '4': '101101111001001', 'D': '110101101101110'}
    x0 = 18
    for ch in 'CON-0704':
        for i, b in enumerate(glyph[ch]):
            if b == '1':
                for dy in range(2):
                    for dx in range(2): a[7 + i // 3 * 2 + dy, x0 + i % 3 * 2 + dx] = (*m[1], 255)
        x0 += 9
    for x, y in ((8, 11), (w - 10, 11)):
        for dy in range(-2, 3):
            for dx in range(-2, 3):
                if dx * dx + dy * dy <= 5: a[y + dy, x + dx] = (*(m[6] if dx + dy < 0 else m[2]), 255)
    for x, y, n in ((52, 17, 14), (24, 5, 9), (76, 14, 12), (112, 18, 8)):
        for i in range(n):
            if a[y - i // 3, x + i, 3]: a[y - i // 3, x + i, :3] = np.minimum(255, a[y - i // 3, x + i, :3] * 1.25 + 24)
    outline(a, (6, 8, 12))
    save(a, 'dress_con')


def tendrils():
    """Growth out of a Chorus window's corner, in four stages, and the light inside it (white, coloured by the game).
    Drawn for the top left; the game mirrors it."""
    bone = METAL['cho'][0]
    w, h = 214, 170
    # each arm: where it starts, which way it runs, how far, how far it sways off the frame's middle, width
    arms = [((26, 24), 'x', 176, 5.5, 6.4), ((24, 26), 'y', 134, 5.5, 6.4), ((40, 20), 'x', 96, -8.5, 3.6), ((20, 40), 'y', 72, -8.5, 3.6)]
    for stage in range(4):
        a, light = blank(w, h), blank(w, h)
        for (x0, y0), axis, length, sway, width in arms:
            pts = []
            for i in range(length * 2):
                q = i / 2
                off = sway * math.sin(q * .105) * (1 - .35 * q / length) - 2 - 9 * max(0, q / length - .82) / .18
                pts.append((x0 + q, y0 + off) if axis == 'x' else (x0 + off, y0 + q))
            keep = pts[:max(2, int(len(pts) * (stage + 1) / 4))]
            stroke(a, keep, width, bone[[1, 2, 3, 4, 5]])
            for i, (px, py) in enumerate(keep[6:-4:1]):
                dot(light, px, py, (255, 255, 255), 230 if i % 22 < 15 else 90)
            for i in range(24, len(keep) - 8, 30):  # barbs
                (px, py), (qx, qy) = keep[i], keep[i + 1]
                n = math.atan2(qy - py, qx - px) + math.radians(118 if i % 60 < 30 else -118)
                for q in range(1, 5): dot(a, px + math.cos(n) * (q + 1), py + math.sin(n) * (q + 1), bone[6 if q > 2 else 5])
        for y in range(h):
            for x in range(w):
                d = math.hypot(x - 25, y - 25)
                if d < 11:
                    a[y, x] = (*bone[int(np.clip(round(3.2 + (25 - x + 25 - y) / 9), 1, 6))], 255)
                    if d < 5.6: a[y, x] = (*bone[0], 255)
                    if d < 4.8: light[y, x] = (255, 255, 255, 255 if d < 3 else 160)
        outline(a, tuple(bone[0]))
        light[a[:, :, 3] == 0] = 0
        save(a, f'dress_cho_{stage}')
        save(light, f'dress_cho_{stage}_lit')


# ---------------------------------------------------------------- the Edicts' pictures

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 - .47
INKS = ramp('120b08 2c1a0e 553616 8c6126 c4953f ecca78 fff4cf')
DECREE_W, DECREE_H = 257, 84     # drawn at twice this, like the event pictures

# picture, the crop's top left corner, and how much light to give it
SCENES = {
    'tithe_of_blood': ('Events/event_edict', 44, 68, 1.0), 'no_quarter': ('Events/event_wrecks', 20, 30, .8),
    'first_through': ('Events/event_colony', 30, 72, 1.5), 'austerity': ('UI/Menu/shipyard_bg', None, None, .62),
    'cull_the_strong': ('Events/faction_concord', 26, 38, 1.35), 'no_blade_lost': ('Events/faction_ascendancy', 87, 56, .85),
}


def engrave(rgb, gain, spread=.85):
    """A picture in gold leaf: its light alone, stretched to the full range, on seven inks with an ordered dither."""
    lum = rgb[:, :, :3] @ (0.32, 0.5, 0.18)
    lo, hi = np.percentile(lum, 4), np.percentile(lum, 99.2)
    k = np.clip((lum - lo) / max(1, hi - lo), 0, 1) ** (.8 / gain) * (len(INKS) - 1)
    k += np.tile(BAYER, (k.shape[0] // 4 + 1, k.shape[1] // 4 + 1))[:k.shape[0], :k.shape[1]] * spread
    out = np.zeros((*k.shape, 4))
    out[:, :, :3], out[:, :, 3] = INKS[np.clip(np.rint(k), 0, len(INKS) - 1).astype(int)], 255
    return out


def illuminate(a):
    """Doubles a picture to its size on the card and sets the manuscript border over its edge at single pixels."""
    a = a.repeat(2, 0).repeat(2, 1)
    h, w = a.shape[:2]
    for i, c in enumerate((GOLD[0], GOLD[3], GOLD[4], GOLD[2], GOLD[0])):
        a[i, i:w - i] = a[h - 1 - i, i:w - i] = a[i:h - i, i] = a[i:h - i, w - 1 - i] = (*c, 255)
    leaf = blank(w, h)
    for fx in (0, 1):
        for fy in (0, 1):
            def at(pts): return [(w - 1 - x if fx else x, h - 1 - y if fy else y) for x, y in pts]
            stroke(leaf, at([(5 + 58 * q, 9 + 5 * math.sin(q * 7)) for q in np.linspace(0, 1, 130)]), 3.4, GOLD)
            stroke(leaf, at([(9 + 5 * math.sin(q * 6), 5 + 44 * q) for q in np.linspace(0, 1, 100)]), 3.4, GOLD)
            stroke(leaf, at(scroll(20, 20, 10, 2, 180, 560)), 2.8, GOLD)
            stroke(leaf, at(scroll(42, 15, 6, 1.5, 200, 560)), 2.2, GOLD)
            stroke(leaf, at(scroll(14, 38, 6, 1.5, 250, 620)), 2.2, GOLD)
    outline(leaf, INKS[0])
    on = leaf[:, :, 3] > 0
    a[on] = leaf[on]
    return a


def decrees():
    for name, (art, x, y, gain) in SCENES.items():
        im = Image.open(os.path.join(ART, *art.split('/')) + '.png').convert('RGB')
        if x is None:                                       # a wide backdrop: its middle, brought down to the event pictures' size
            k = max(1, im.width // 340)
            im = im.resize((im.width // k, im.height // k), Image.BOX)
            x, y = (im.width - DECREE_W) // 2, (im.height - DECREE_H) // 2
        save(illuminate(engrave(np.array(im.crop((x, y, x + DECREE_W, y + DECREE_H))).astype(float), gain)), 'edict_' + name)
    # the hunt: the one who is hunted, with the name and the eyes struck out
    for who in ('marrow', 'rask', 'koyl', 'dray'):
        face = Image.open(os.path.join(ART, 'Portraits', f'portrait_{who}.png')).convert('RGB')
        plate = Image.new('RGB', (DECREE_W, DECREE_H))
        plate.paste(face.crop((0, 14, 118, 14 + DECREE_H)), ((DECREE_W - 118) // 2, 0))
        a = engrave(np.array(plate).astype(float), 1.15)
        yy, xx = np.mgrid[0:DECREE_H, 0:DECREE_W]
        rays = np.abs(np.sin(np.arctan2(yy - 40, xx - DECREE_W / 2) * 14)) ** 3
        side = np.abs(xx - DECREE_W / 2) > 59
        k = np.rint(rays * 2.4 * np.clip(1.2 - np.abs(xx - DECREE_W / 2) / 150, 0, 1) + np.tile(BAYER, (22, 65))[:DECREE_H, :DECREE_W] * .8).astype(int)
        a[side, :3] = INKS[np.clip(k, 0, 6)][side]
        for x in range(DECREE_W // 2 - 44, DECREE_W // 2 + 44):       # the bar across the eyes, ragged at both ends
            for y in range(24, 36):
                if abs(x - DECREE_W // 2) < 38 + rng.integers(0, 6): a[y, x, :3] = INKS[1] if y in (24, 35) else (120, 22, 20) if y > 25 else (168, 40, 30)
        save(illuminate(a), 'edict_the_hunt_' + who)


# ---------------------------------------------------------------- the Prime's seal

WAX = ramp('1e0508 3f0a10 661019 8f1a22 b82c30 dd5648 f7a188')


def seal(size, broken=False, kept=False):
    """A blob of red wax with the lidded sun pressed into it. Broken: split and pulled apart. Kept: the sun is gilded."""
    a = blank(size, size)
    c, r = size / 2 - .5, size * .43
    blobs = [(.6, .09), (1.9, .05), (2.8, .08), (4.1, .06), (5.2, .09)]
    def height(x, y):
        """How thick the wax is at a point, or None off its edge."""
        dx, dy = x - c, y - c
        ang, d = math.atan2(dy, dx), math.hypot(dx, dy) / r
        edge = 1 + sum(k * max(0, math.cos(ang - o)) ** 14 for o, k in blobs)
        if d > edge: return None
        z = .55 * math.sqrt(max(0, 1 - (d / edge) ** 4))
        if d < .74: z -= .16                                           # the pressed field
        if .70 < d < .77: z += .05
        ray = (ang / (math.pi / 6)) % 1                                 # twelve pointed rays, every other one long
        star = .36 + (.30 if int((ang + 2 * math.pi) / (math.pi / 6)) % 2 else .19) * (1 - abs(ray - .5) * 2)
        if .30 < d < star: z += .10                                    # rays
        if d < .30: z += .13
        if abs(dy / r) < .11 * math.sqrt(max(0, 1 - (dx / r / .24) ** 2)): z -= .16
        if d < .07: z += .16
        return z
    for y in range(size):
        for x in range(size):
            sx, sy = x, y
            if broken:                                                # two halves, drawn apart along a jagged line
                q = y / size * 7
                jag = c + (y - c) * .22 + size * .07 * (abs(q % 2 - 1) * 2 - 1)
                gap = size * .032
                if abs(x - jag) < gap: continue
                sx, sy = x + (gap if x < jag else -gap), y + (-size * .02 if x < jag else size * .02)
            z = height(sx, sy)
            if z is None: continue
            zx, zy = height(sx - 1, sy - 1), height(sx + 1, sy + 1)
            slope = ((z if zy is None else zy) - (z if zx is None else zx)) * size / 12
            tone = 3.1 + slope * 2.6 + (z - .4) * 1.5
            d = math.hypot(sx - c, sy - c) / r
            if zx is None or zy is None: tone = 1 if zy is None else 5
            metal = GOLD[np.clip(int(round(tone * .62)), 0, 4)] if kept and d < .64 and z > .44 else None
            a[y, x] = (*(metal if metal is not None else WAX[int(np.clip(round(tone), 0, 6))]), 255)
    outline(a, (16, 4, 6))
    return a


def seals():
    for size, tag in ((112, ''), (44, '_s')):
        save(seal(size), 'seal_edict' + tag)
        save(seal(size, broken=True), 'seal_edict_broken' + tag)
        save(seal(size, kept=True), 'seal_edict_kept' + tag)


# ---------------------------------------------------------------- the Council

SCAN = ramp('0a1020 122040 1d3a6c 2f5f9e 5c90cf a5c8f0 eaf6ff')      # an identification photograph on a blue tube
FACES = {'': 60, '_l': 92}      # the fleet panel's size and the Council's


def lamp(core, rim, glow):
    """A round signal lamp in a steel bezel, 22 pixels across."""
    a, steel, c = blank(22, 22), METAL['con'][0], 10.5
    for y in range(22):
        for x in range(22):
            d, lit = math.hypot(x - c, y - c), (c - x + c - y) / 15
            if d <= 10.2: a[y, x] = (*steel[int(np.clip(round(3.4 + lit * 2.6), 1, 7))], 255)
            if d <= 7.6: a[y, x] = (*steel[0], 255)
            if d <= 6.6:
                q = math.hypot(x - c + 1.6, y - c + 1.8)
                a[y, x] = (*(np.array(core) if q < 2.7 else np.array(glow) if d < 5.4 else np.array(rim)), 255)
    return a


def lamps():
    save(lamp((62, 70, 86), (24, 28, 38), (36, 42, 54)), 'lamp_off')
    save(lamp((255, 246, 214), (150, 74, 26), (240, 160, 64)), 'lamp_amber')
    save(lamp((240, 250, 255), (40, 82, 156), (112, 170, 250)), 'lamp_blue')
    save(lamp((255, 214, 196), (110, 24, 24), (214, 74, 56)), 'lamp_red')


def ell(p, at, r):
    q = (p - np.array(at)) / np.array(r)
    n = np.sqrt((q * q).sum(-1))
    return (n - 1) * min(r)


def cap(p, a, b, r):
    a, b = np.array(a, float), np.array(b, float)
    t = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
    return np.sqrt((((p - a) - t[:, None] * (b - a)) ** 2).sum(-1)) - r


def meld(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def bust(who):
    """One officer as solid shapes: (brightness, distance) pairs. x right, y up, z to the camera; the head is about 1 tall."""
    skin = who.get('skin', .74)
    jaw, wide = who.get('jaw', .30), who.get('wide', .36)

    def shapes(p):
        side = p * np.array([1, 1, 1]); side[:, 0] = np.abs(side[:, 0])
        head = meld(ell(p, (0, .16, 0), (wide, .44, .42)), ell(p, (0, -.17, .08), (jaw, .27, .30)), .10)
        head = meld(head, ell(side, (.15, .16, .33), (.13, .05, .08)), .05)                 # brows
        head = meld(head, cap(p, (0, .10, .41), (0, -.05, .49), .038), .06)                  # nose
        head = meld(head, ell(p, (0, -.055, .45), (.075, .04, .06)), .03)
        head = np.maximum(head, -ell(side, (.145, .075, .43), (.085, .052, .09)))            # eye sockets
        head = meld(head, ell(p, (0, -.215, .385), (.105, .022, .03)), .02)                  # lower lip
        head = np.maximum(head, -ell(p, (0, -.178, .43), (.12, .012, .09)))                  # mouth
        head = np.minimum(head, ell(side, (wide + .01, .06, -.02), (.05, .10, .06)))         # ears
        parts = [(skin, meld(head, cap(p, (0, -.2, -.05), (0, -.62, -.08), .17), .06)),
                 (skin * 1.25 + .1, ell(side, (.145, .072, .345), (.052, .030, .035))),      # eyes
                 (.03, ell(side, (.145, .072, .374), (.020, .024, .018)))]
        coat = meld(cap(side, (.12, -.72, -.05), (.62, -.92, -.08), .24), ell(p, (0, -1.02, 0), (.5, .38, .30)), .1)
        parts += [(who.get('coat', .30), coat),
                  (who.get('collar', .62), np.maximum(np.abs(np.hypot(p[:, 0], p[:, 2] + .03) - .25) - .035, np.abs(p[:, 1] + .60) - .085)),
                  (.82, np.maximum(ell(side, (.46, -.78, .16), (.17, .035, .12)), -.9 - p[:, 1]))]   # shoulder boards
        return parts + who['more'](p, side)
    return shapes


def hair(p, wide, top=.63, back=0, low=.22):
    """A cap of hair over the skull, open at the face."""
    skull = ell(p, (0, .20, -.05), (wide + .055, top - .17, .46))
    return np.maximum(skull, -np.maximum(np.maximum(.16 - p[:, 2], p[:, 1] - .43), np.abs(p[:, 0]) - wide * .86 + back)) if low is None else \
        np.maximum(np.maximum(skull, low - p[:, 1] - np.where(p[:, 2] < .05, .5, 0)), -np.maximum(.14 - p[:, 2], p[:, 1] - .41 - .1 * p[:, 0]))


OFFICERS = {
    # goggles pushed up into cropped curls
    'teague': dict(skin=.80, jaw=.27, wide=.35, coat=.34, more=lambda p, s: [
        (.30, np.minimum.reduce([hair(p, .35, low=.24)] + [ell(p, (math.cos(a) * .37, .30 + math.sin(a) * .30, .02 + .12 * math.sin(a * 5)), (.11, .11, .13)) for a in np.linspace(-.3, 3.44, 11)])),
        (.62, np.abs(np.hypot(np.hypot(s[:, 0] - .155, s[:, 1] - .47), (s[:, 2] - .36) * .5) - .115) - .032),
        (1.25, ell(s, (.155, .47, .37), (.09, .09, .03))), (.18, np.maximum(ell(p, (0, .44, -.02), (.42, .2, .46)), np.abs(p[:, 1] - .46) - .035))]),
    # an old navigator: white beard, thin hair swept back
    'solano': dict(skin=.72, jaw=.29, wide=.35, coat=.24, more=lambda p, s: [
        (1.02, hair(p, .345, top=.58, low=.30)),
        (.98, np.maximum(meld(ell(p, (0, -.33, .16), (.27, .23, .26)), ell(s, (.27, -.10, .06), (.07, .22, .15)), .08), -ell(p, (0, -.175, .44), (.115, .035, .12)))),
        (1.0, ell(s, (.075, -.125, .42), (.085, .028, .05)))]),
    # bald, heavy jaw, a ranging monocle and ear defenders
    'calloway': dict(skin=.86, jaw=.36, wide=.38, coat=.28, more=lambda p, s: [
        (.52, ell(s, (.43, .06, -.02), (.09, .17, .16))), (.40, np.maximum(np.abs(np.hypot(p[:, 0], p[:, 1] - .10) - .53) - .028, np.abs(p[:, 2] + .04) - .05) + np.where(p[:, 1] < .1, .5, 0)),
        (.66, np.abs(np.hypot(p[:, 0] - .15, p[:, 1] - .075) - .098) - .022 + np.maximum(0, np.abs(p[:, 2] - .43) - .04)), (1.5, ell(p, (.15, .075, .42), (.08, .08, .018))),
        (.25, ell(s, (.15, .20, .385), (.10, .022, .035)))]),
    # a flight boss: dark skin, hair tied high, headset and boom microphone
    'idowu': dict(skin=.50, jaw=.27, wide=.345, coat=.46, collar=.85, more=lambda p, s: [
        (.24, hair(p, .345, top=.60, low=.27)), (.27, ell(p, (0, .66, -.10), (.19, .15, .18))), (.75, ell(p, (0, .57, -.06), (.13, .035, .14))),
        (.80, ell(s, (.41, .05, 0), (.065, .12, .11))), (.70, np.minimum(cap(p, (-.42, -.02, .08), (-.30, -.22, .36), .020), cap(p, (-.30, -.22, .36), (-.13, -.21, .47), .020))),
        (.9, ell(p, (-.11, -.21, .48), (.045, .03, .03)))]),
    # a quartermaster: peaked cap and round spectacles
    'imre': dict(skin=.78, jaw=.26, wide=.34, coat=.30, more=lambda p, s: [
        (.40, np.maximum(ell(p, (0, .46, -.02), (.50, .24, .50)), .40 - p[:, 1])), (.80, np.maximum(ell(p, (0, .38, 0), (.40, .2, .45)), np.abs(p[:, 1] - .375) - .045)),
        (.12, ell(p, (0, .315, .36), (.31, .026, .20))), (1.3, ell(p, (0, .50, .44), (.06, .07, .05))), (.22, hair(p, .33, low=.05) + np.where(p[:, 1] > .36, .5, 0)),
        (.95, np.minimum(np.abs(np.hypot(s[:, 0] - .15, s[:, 1] - .07) - .092) - .014 + np.maximum(0, np.abs(s[:, 2] - .45) - .02), cap(p, (-.06, .08, .47), (.06, .08, .47), .012)))]),
    # a shield technician: pale hair to the shoulders, a lit visor over one eye
    'vance': dict(skin=.88, jaw=.26, wide=.34, coat=.36, more=lambda p, s: [
        (.92, np.minimum(hair(p, .35, low=.20), np.maximum(cap(s, (.36, .20, -.06), (.43, -.52, -.02), .125), -ell(p, (0, -.1, .4), (.33, .5, .36))))),
        (.16, np.maximum(np.abs(np.hypot(p[:, 0], p[:, 2]) - .445) - .022, np.abs(p[:, 1] - .085) - .035) + np.where((p[:, 0] > -.02) | (p[:, 2] < 0), 0, .5)),
        (1.7, ell(p, (.15, .085, .435), (.12, .055, .03)))]),
}


def photograph(who, face):
    k = 3 if face < 80 else 2
    n = face * k
    ys, xs = np.mgrid[0:n, 0:n]
    x, y = (xs.ravel() + .5) / n * 1.52 - .76, .80 - (ys.ravel() + .5) / n * 1.52
    p = np.stack([x, y, np.full(x.shape, 1.2)], 1)
    shapes = bust(who)
    near = lambda q: np.stack([d for _, d in shapes(q)], 0)
    for _ in range(44): p[:, 2] -= np.clip(near(p).min(0), -.02, .3) * .8
    d = near(p)
    hit = (d.min(0) < .02) & (p[:, 2] > -.9)
    tone = np.array([t for t, _ in shapes(p[:1])])[d.argmin(0)]
    e, grad = .012, []
    for axis in range(3):
        o = np.zeros(3); o[axis] = e
        grad.append(near(p + o).min(0) - near(p - o).min(0))
    g = np.stack(grad, 1); g /= np.linalg.norm(g, axis=1, keepdims=True) + 1e-9
    key, rim = np.array([-.55, .55, .63]), np.array([.85, .1, -.25])
    light = .16 + .80 * np.clip(g @ key, 0, 1) + .42 * np.clip(g @ rim, 0, 1) ** 2
    lum = np.where(hit, np.clip(tone * light * 1.18, 0, 1.15), -1).reshape(n, n)
    # height lines on the wall behind
    wall = np.where((ys // k) % 10 == 0, .245, .125)
    lum = np.where(lum < 0, wall, lum).reshape(face, k, face, k).mean((1, 3))
    q = np.clip(lum, 0, 1) ** .82 * (len(SCAN) - 1) + np.tile(BAYER, (face // 4, face // 4)) * .5
    out = blank(face, face)
    out[:, :, :3], out[:, :, 3] = SCAN[np.clip(np.rint(q), 0, len(SCAN) - 1).astype(int)], 255
    return out


def officers():
    for name, who in OFFICERS.items():
        for tag, face in FACES.items(): save(photograph(who, face), 'officer_' + name + tag)


def council():
    lamps()
    officers()


def ornament():
    crest()
    nameplate()
    tendrils()


if __name__ == '__main__':
    jobs = {k: v for k, v in globals().items() if k in ('kit', 'ornament', 'decrees', 'seals', 'council')}
    for job in sys.argv[1:] or jobs: jobs[job]()
