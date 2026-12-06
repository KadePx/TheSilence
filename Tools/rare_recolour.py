"""Rare variants for the Fleet Log: recolour a ship's 16 field facings.

Gilded (Ascendancy): the white ceramic turns to gold leaf; cyan light stays.
Red Banner (Concord): the navy hull plates turn crimson; cream, brass and engine light stay.

python Tools/rare_recolour.py <src dir> <dst dir> <art> [...]
reads iso_<art>_<facing>.png, writes iso_<art>_rare_<facing>.png
"""
import colorsys, os, sys
from PIL import Image

def gilded(r, g, b):
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    # pale, unsaturated pixels are the ceramic: gold leaf, darker in shadow
    if s < 0.28 and v > 0.25:
        return colorsys.hsv_to_rgb(0.115, 0.45 + 0.25 * (1 - v), min(1.0, v * 0.98))
    return None

def red_banner(r, g, b):
    h, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
    # navy and slate blues are the hull plates
    if 0.52 < h < 0.72 and s > 0.15 and v < 0.75:
        return colorsys.hsv_to_rgb(0.985, min(1.0, s * 1.25 + 0.25), min(1.0, v * 1.15 + 0.05))
    return None

def recolour(src, dst, fn):
    im = Image.open(src).convert('RGBA')
    px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a == 0:
                continue
            out = fn(r, g, b)
            if out:
                px[x, y] = (round(out[0] * 255), round(out[1] * 255), round(out[2] * 255), a)
    im.save(dst)

if __name__ == '__main__':
    src, dst, arts = sys.argv[1], sys.argv[2], sys.argv[3:]
    for art in arts:
        fn = gilded if art.startswith('asc') else red_banner
        for f in sorted(os.listdir(src)):
            pre = f'iso_{art}_'
            if f.startswith(pre) and f.endswith('.png') and not f[len(pre):].startswith('rare'):
                recolour(os.path.join(src, f), os.path.join(dst, f'iso_{art}_rare_' + f[len(pre):]), fn)
