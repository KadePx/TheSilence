"""Cuts the PixelLab UI sheets in this folder into the game's kit (Assets/_Project/Art/UI/Kit/ui2_*.png).
Each plate is split in two: the body, and its lit strip alone in white so the game can colour it."""
from PIL import Image
import os
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', '..', 'Assets', '_Project', 'Art', 'UI', 'Kit') + os.sep
SOCKET = (30, 38, 54, 255)
def cut(sheet, box, name, lit_colours, region=None, slim=None):
    im = Image.open(os.path.join(HERE, sheet + '_full.png')).convert('RGBA').crop(box)
    lit = Image.new('RGBA', im.size, (0, 0, 0, 0))
    top = max(sum(c[:3]) for c in lit_colours)
    px, lp = im.load(), lit.load()
    for y in range(im.height):
        for x in range(im.width):
            p = px[x, y]
            if p in lit_colours and (region is None or (region[0] <= x < region[2] and region[1] <= y < region[3])):
                v = int(255 * (0.55 + 0.45 * sum(p[:3]) / top))
                lp[x, y] = (v, v, v, 255)
                px[x, y] = SOCKET
    if slim:
        # the drawn left end is too deep for text that starts 8 px in: use the thin right end mirrored,
        # and set a 4 px lit strip into its frame between the corners
        skip, end, c0 = slim
        thin = im.crop((im.width - end, 0, im.width, im.height)).transpose(Image.FLIP_LEFT_RIGHT)
        body = Image.new('RGBA', (im.width - skip + end, im.height), (0, 0, 0, 0))
        body.paste(thin, (0, 0)); body.paste(im.crop((skip, 0, im.width, im.height)), (end, 0))
        im = body; lit = Image.new('RGBA', im.size, (0, 0, 0, 0))
        px, lp = im.load(), lit.load()
        for y in range(13, im.height - 13):
            for x in range(c0, c0 + 4):
                px[x, y] = SOCKET; lp[x, y] = (255, 255, 255, 255)
    # the lit pixels are found by exact colour: a regenerated sheet with other colours would give an empty strip
    count = sum(1 for p in lit.getdata() if p[3])
    assert count > 0, f'{name}: no lit pixels found; the sheet changed, update the colours and boxes in this script'
    im.save(OUT + name + '.png'); lit.save(OUT + name + '_lit.png')
    print(f'{name}: {im.width}x{im.height}, {count} lit pixels')
    return im
cut('window', (16, 38, 240, 218), 'ui2_window', {(201, 225, 241, 255), (155, 186, 232, 255)}, (30, 10, 194, 17))
cut('wells', (13, 165, 244, 221), 'ui2_well', {(214, 254, 255, 255)}, slim=(21, 12, 3))
cut('slabs', (13, 162, 243, 243), 'ui2_panel', {(194, 220, 236, 255)}, slim=(21, 12, 2))
cut('keys', (47, 30, 209, 91), 'ui2_key', {(208, 250, 255, 255), (195, 225, 247, 255), (121, 162, 211, 255)}, (0, 10, 9, 52))
cut('keys', (78, 200, 179, 236), 'ui2_chip', {(208, 250, 255, 255), (195, 225, 247, 255), (121, 162, 211, 255)}, (0, 6, 8, 30))
# selection frame: the chip's frame alone, in grey so it takes any colour
im = Image.open(os.path.join(HERE, 'keys_full.png')).convert('RGBA').crop((78, 200, 179, 236))
px = im.load(); w, h = im.size
centre = px[w // 2, h // 2]
stack, seen = [(w // 2, h // 2)], set()
while stack:
    x, y = stack.pop()
    if (x, y) in seen or not (0 <= x < w and 0 <= y < h): continue
    seen.add((x, y))
    p = px[x, y]
    if abs(p[0] - centre[0]) + abs(p[1] - centre[1]) + abs(p[2] - centre[2]) > 24: continue
    px[x, y] = (0, 0, 0, 0)
    stack += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
for y in range(h):
    for x in range(w):
        p = px[x, y]
        if p[3]:
            v = min(255, int(sum(p[:3]) / 3 * 1.7) + 40)
            if sum(p[:3]) > 600: v = 235
            px[x, y] = (v, v, v, 255)
im.save(OUT + 'ui2_select.png')
