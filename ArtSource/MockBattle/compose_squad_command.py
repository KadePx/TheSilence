"""Mock-up 4: the holo table with an X-COM style command bar instead of a card hand."""
import sys
from PIL import Image, ImageDraw, ImageFont

P = 'C:/Users/Kade/TheSilence/'
BASE = sys.argv[1]       # the holo-table mock-up to build on
D = sys.argv[2] + '/'    # mock2 folder (lp sprites)
OUT = sys.argv[3]
W, H = 1920, 1080


def font(size, name='Label'):
    return ImageFont.truetype(P + f'Assets/_Project/Fonts/Pixel/Silence{name}.ttf', size)


F12, F16, H16, H32 = font(12), font(16, 'Body'), font(16, 'Heading'), font(32, 'Heading')
BRASS, BRASS_L, BRASS_D = (201, 162, 74), (232, 200, 112), (110, 86, 34)
TEXT, DIM, FAINT = (214, 218, 228), (138, 144, 160), (85, 91, 106)
GOOD, BAD, WARN, CYAN = (140, 196, 122), (217, 87, 63), (240, 160, 64), (127, 220, 242)


def kit(name):
    return Image.open(P + f'Assets/_Project/Art/UI/Kit/{name}.png').convert('RGBA')


def nine(src, w, h, b):
    """Nine-slice a kit sprite to w x h with border b (whole pixels, centre tiled)."""
    out = Image.new('RGBA', (w, h))
    sw, sh = src.size
    cx, cy = src.crop((b, b, sw - b, sh - b)), None
    for y in range(b, h - b, sh - 2 * b):
        for x in range(b, w - b, sw - 2 * b):
            out.alpha_composite(cx.crop((0, 0, min(sw - 2 * b, w - b - x), min(sh - 2 * b, h - b - y))), (x, y))
    for x in range(b, w - b, sw - 2 * b):
        piece = min(sw - 2 * b, w - b - x)
        out.alpha_composite(src.crop((b, 0, b + piece, b)), (x, 0))
        out.alpha_composite(src.crop((b, sh - b, b + piece, sh)), (x, h - b))
    for y in range(b, h - b, sh - 2 * b):
        piece = min(sh - 2 * b, h - b - y)
        out.alpha_composite(src.crop((0, b, b, b + piece)), (0, y))
        out.alpha_composite(src.crop((sw - b, b, sw, b + piece)), (w - b, y))
    out.alpha_composite(src.crop((0, 0, b, b)), (0, 0))
    out.alpha_composite(src.crop((sw - b, 0, sw, b)), (w - b, 0))
    out.alpha_composite(src.crop((0, sh - b, b, sh)), (0, h - b))
    out.alpha_composite(src.crop((sw - b, sh - b, sw, sh)), (w - b, h - b))
    return out


PLATE, WELL, SLOT, BUTTON, BAR = kit('ui_plate'), kit('ui_well'), kit('ui_slot'), kit('ui_button'), kit('ui_bar_thin')
img = Image.open(BASE).convert('RGBA')
# the holo table stays; the card hand and old hint go
img.alpha_composite(nine(PLATE, W, 310, 18), (0, 770))
d = ImageDraw.Draw(img)
# a fresh hint line over the old one
d.rectangle((400, 738, 1520, 766), fill=(10, 14, 20, 255), outline=(40, 60, 76, 255))
d.text((416, 744), 'Long Promise: 2 of 3 actions left. Drag its course on the table, then pick an ability below.', font=F16, fill=(190, 230, 245))


def bar(x, y, w, frac, col):
    img.alpha_composite(nine(BAR, w, 18, 8), (x, y))
    d.rectangle((x + 4, y + 4, x + 4 + int((w - 8) * frac), y + 13), fill=col)


def hexpip(x, y, on, col=BRASS_L):
    pts = [(x + 8, y), (x + 16, y + 5), (x + 16, y + 15), (x + 8, y + 20), (x, y + 15), (x, y + 5)]
    d.polygon(pts, fill=col if on else (30, 32, 38), outline=BRASS_D)


# ---------------------------------------------------------------- selected ship
img.alpha_composite(nine(WELL, 380, 270, 14), (18, 790))
lp = Image.open(D + 'lp/south_east.png').convert('RGBA')
lp = lp.crop(lp.getbbox())
img.alpha_composite(lp, (30, 820))
d.text((176, 806), 'LP', font=H16, fill=BRASS_L)
d.text((210, 806), 'LONG PROMISE', font=H16, fill=TEXT)
d.text((176, 830), 'FLAGSHIP  -  VETERAN', font=F12, fill=BRASS)
d.text((176, 856), 'HULL', font=F12, fill=GOOD); bar(220, 852, 160, 25 / 30, GOOD); d.text((176, 874), '25/30', font=F12, fill=DIM)
d.text((176, 896), 'HEAT', font=F12, fill=WARN); bar(220, 892, 160, 3 / 8, WARN)
d.text((176, 920), 'SHIELDS  F4  P2  S4  A1', font=F12, fill=CYAN)
d.text((34, 960), 'ACTIONS', font=F12, fill=BRASS)
for i in range(3):
    hexpip(110 + i * 26, 954, i < 2)
d.text((196, 960), '2 OF 3 LEFT', font=F12, fill=DIM)
d.text((34, 990), 'FITTED  MASS DRIVER MK II  SHIELD PROJECTOR', font=F12, fill=FAINT)
d.text((34, 1008), '        MISSILE RACKS  DRONE BAY', font=F12, fill=FAINT)
d.text((34, 1032), 'OFFICER  ORLA TEAGUE, CHIEF ENGINEER', font=F12, fill=FAINT)

# ---------------------------------------------------------------- the action bar
abilities = [
    ('mass_driver', 'MASS DRIVER', 2, 2, 0, '1'),
    ('ripple_salvo', 'MISSILE SALVO', 1, 1, 0, '2'),
    ('ring_shield', 'RING SHIELD', 1, 0, 2, '3'),
    ('patch_crews', 'PATCH CREWS', 2, 0, 0, '4'),
    ('burn', 'BURN', 1, 1, 0, '5'),
    ('brace', 'BRACE', 1, 0, 0, '6'),
    ('flak_lattice', 'GUARD', 1, 0, 0, '7'),
]
x0, y0, size, gap = 420, 856, 84, 10
d.text((x0, 830), 'LONG PROMISE  -  ABILITIES', font=F12, fill=BRASS)
for i, (icon, name, ap, heat, cd, key) in enumerate(abilities):
    x = x0 + i * (size + gap)
    img.alpha_composite(nine(WELL, size, size, 14), (x, y0))
    ic = Image.open(P + f'Assets/_Project/Art/UI/Cards/Icons/card_{icon}.png').convert('RGBA')
    img.alpha_composite(ic, (x + (size - ic.width) // 2, y0 + (size - ic.height) // 2))
    if i == 0:  # selected
        d.rectangle((x - 3, y0 - 3, x + size + 2, y0 + size + 2), outline=BRASS_L, width=2)
    if cd:      # cooling down
        shade = Image.new('RGBA', (size - 8, size - 8), (0, 0, 0, 170))
        img.alpha_composite(shade, (x + 4, y0 + 4))
        d.text((x + size // 2, y0 + size // 2), str(cd), font=H32, fill=CYAN, anchor='mm')
        d.text((x + size // 2, y0 + size - 14), 'TURNS', font=F12, fill=CYAN, anchor='mm')
    d.text((x + 6, y0 + 4), key, font=F12, fill=DIM)
    for k in range(ap):
        hexpip(x + size - 20 - k * 18, y0 - 12, True)
    d.text((x + size // 2, y0 + size + 14), name, font=F12, fill=TEXT if not cd else FAINT, anchor='mm')
    if heat:
        d.text((x + size // 2, y0 + size + 30), f'+{heat} HEAT', font=F12, fill=WARN, anchor='mm')
d.text((x0, 1010), 'MASS DRIVER  12 dmg, fore arc, range 7, pushes the target 1 span.  2 actions, +2 heat.', font=F16, fill=TEXT)
d.text((x0, 1034), 'Pick a target in the lit arc. Missiles and Guard can still use the action this leaves.', font=F12, fill=DIM)

# ---------------------------------------------------------------- fleet strip, above the bar
fleet = [('LP', 25 / 30, 2, 3, True), ('CC', 1.0, 2, 2, False), ('MO', 0.7, 0, 2, False), ('OU', 1.0, 2, 2, False), ('QL', 0.4, 1, 2, False), ('OH', 1.0, 2, 2, False)]
fx = 420
for cs, hull, left, total, sel in fleet:
    img.alpha_composite(nine(SLOT, 104, 34, 10), (fx, 786))
    if sel:
        d.rectangle((fx - 2, 784, fx + 105, 821), outline=GOOD, width=2)
    d.text((fx + 10, 794), cs, font=H16, fill=BRASS_L if left else FAINT)
    d.rectangle((fx + 40, 798, fx + 92, 802), fill=(30, 32, 38))
    d.rectangle((fx + 40, 798, fx + 40 + int(52 * hull), 802), fill=GOOD if hull > 0.5 else WARN)
    for k in range(total):
        d.rectangle((fx + 40 + k * 10, 807, fx + 46 + k * 10, 812), fill=BRASS_L if k < left else (50, 52, 60))
    fx += 112
d.text((fx - 4, 796), 'TAB  NEXT SHIP', font=F12, fill=DIM)

# ---------------------------------------------------------------- faction: council vote, fleet orders (option B)
img.alpha_composite(nine(WELL, 300, 128, 14), (1110, 790))
d.text((1126, 800), 'COUNCIL VOTE  -  CHOOSE ONE', font=F12, fill=BRASS)
for i, (name, text) in enumerate([('EMERGENCY REPAIRS', 'Every ship mends 4 hull'), ('ONE TARGET', 'All hits on the marked ship +2')]):
    img.alpha_composite(nine(BUTTON, 132, 72, 12), (1124 + i * 140, 824))
    d.text((1190 + i * 140, 846), name.split(' ')[0], font=F12, fill=BRASS_L, anchor='mm')
    d.text((1190 + i * 140, 862), ' '.join(name.split(' ')[1:]), font=F12, fill=BRASS_L, anchor='mm')
    d.text((1190 + i * 140, 882), text[:18], font=F12, fill=DIM, anchor='mm')
img.alpha_composite(nine(WELL, 300, 128, 14), (1110, 930))
d.text((1126, 940), 'FLEET ORDERS  -  COMMAND 2 OF 3', font=F12, fill=BRASS)
for i, (cost, name) in enumerate([(1, 'CONCENTRATE FIRE'), (0, 'EMERGENCY BURN'), (2, 'HOLD THE LINE')]):
    x = 1122 + i * 94
    img.alpha_composite(nine(SLOT, 88, 72, 10), (x, 962))
    hexpip(x + 6, 968, True)
    d.text((x + 11, 973), str(cost), font=F12, fill=(30, 22, 8))
    words = name.split(' ')
    d.text((x + 44, 1000), words[0], font=F12, fill=TEXT, anchor='mm')
    d.text((x + 44, 1016), ' '.join(words[1:]), font=F12, fill=TEXT, anchor='mm')

# ---------------------------------------------------------------- end turn
img.alpha_composite(nine(BUTTON, 224, 76, 12), (1664, 884))
d.text((1776, 922), 'END TURN', font=H32, fill=BRASS, anchor='mm')
d.text((1776, 980), '3 SHIPS STILL HAVE ACTIONS', font=F12, fill=WARN, anchor='mm')
img.convert('RGB').save(OUT)
print('saved', OUT)
