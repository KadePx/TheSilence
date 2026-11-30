"""Compose store-page style shots from raw captures.

python Tools/make_store_shots.py <folder of raw captures> <output folder>

Clean shots are copied as they are. Info shots get a caption band and labels in the game's own pixel fonts, at whole
multiples of their native size. Everything is 1920x1080.
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, 'Assets', '_Project', 'Art')
FONTS = os.path.join(ROOT, 'Assets', '_Project', 'Fonts', 'Pixel')
W, H = 1920, 1080
HOLO, BRASS, WHITE, MUTED, RED, WARN = (92, 219, 255), (200, 163, 74), (238, 241, 246), (180, 186, 200), (217, 87, 63), (240, 160, 64)
NATIVE = {'Heading': 16, 'Body': 16, 'Label': 12, 'Logo': 32}


def text(s, font, k, col):
    """A line of pixel text as an RGBA image, k times its native size."""
    s = s.upper() if font == 'Heading' else s  # as in the game
    f = ImageFont.truetype(os.path.join(FONTS, f'Silence{font}.ttf'), NATIVE[font])
    box = f.getbbox(s)
    m = Image.new('1', (box[2] + 2, NATIVE[font] * 2))
    d = ImageDraw.Draw(m)
    d.fontmode = '1'
    d.text((0, 0), s, font=f, fill=1)
    crop = m.getbbox()
    m = m.crop((crop[0], 0, crop[2], m.height)).convert('L').resize(((crop[2] - crop[0]) * k, m.height * k), Image.NEAREST)
    out = Image.new('RGBA', m.size, col + (0,))
    out.putalpha(m)
    return out


def put(im, s, font, k, col, x, y, align='l', shadow=True):
    t = text(s, font, k, col)
    x = x - t.width // 2 if align == 'c' else x - t.width if align == 'r' else x
    if shadow:
        sh = Image.new('RGBA', t.size, (0, 0, 0, 0))
        sh.putalpha(t.getchannel('A'))
        im.alpha_composite(sh, (x + k, y + k))
    im.alpha_composite(t, (x, y))
    return t.width


def rect(im, box, col):
    layer = Image.new('RGBA', (box[2] - box[0], box[3] - box[1]), col)
    im.alpha_composite(layer, (box[0], box[1]))


def fade(im):
    """Sink the picture into the caption band, where the band would cut a screen across."""
    for i in range(120):
        rect(im, (0, H - 300 + i, W, H - 299 + i), (3, 9, 14, i * 255 // 120))


def band(im, title, lines, accent):
    """The caption: a dark band along the bottom with a lit rim, a heading and up to two lines."""
    y = H - 180
    rect(im, (0, y, W, H), (3, 9, 14, 255))
    rect(im, (0, y, W, y + 3), accent + (255,))
    rect(im, (0, y + 8, W, y + 9), accent + (70,))
    put(im, title, 'Heading', 3, WHITE, 80, y + 30)
    for i, l in enumerate(lines):
        put(im, l, 'Body', 2, MUTED, 80, y + 94 + i * 38)
    put(im, 'The Silence', 'Logo', 2, WHITE, W - 80, y + 56, 'r')


def label(im, s, sub, x, y, to, accent):
    """A tag with a leader line to the thing it names; x, y is the tag's top-left."""
    a, b = text(s, 'Heading', 2, WHITE), text(sub, 'Body', 1, MUTED)
    w, h = max(a.width, b.width) + 36, 74
    d = ImageDraw.Draw(im)
    px, py = min(max(to[0], x), x + w), y if to[1] < y else y + h
    if y <= to[1] <= y + h:
        px, py = (x if to[0] < x else x + w), to[1]
    d.line((px, py, to[0], to[1]), fill=accent + (255,), width=3)
    d.rectangle((to[0] - 5, to[1] - 5, to[0] + 5, to[1] + 5), fill=accent + (255,))
    rect(im, (x, y, x + w, y + h), (3, 12, 18, 240))
    d.rectangle((x, y, x + w - 1, y + h - 1), outline=accent + (255,), width=2)
    im.alpha_composite(a, (x + 18, y + 10))
    im.alpha_composite(b, (x + 18, y + 46))


def art(*path):
    return Image.open(os.path.join(ART, *path)).convert('RGBA')


def cover(im):
    """Whole-number scale up to cover the frame, centred."""
    k = -(-max(W * 1000 // im.width, H * 1000 // im.height) // 1000)
    im = im.resize((im.width * k, im.height * k), Image.NEAREST)
    x, y = (im.width - W) // 2, (im.height - H) // 2
    return im.crop((x, y, x + W, y + H))


def dim(im, f):
    return Image.blend(Image.new('RGBA', im.size, (0, 0, 0, 255)), im, f)


def ship(im, name, facing, k, cx, cy):
    s = art('Ships', 'IsoDemo', f'iso_{name}_{facing}.png')
    s = s.crop(s.getbbox())
    s = s.resize((s.width * k, s.height * k), Image.NEAREST)
    im.alpha_composite(s, (cx - s.width // 2, cy - s.height // 2))


def main(raw, out):
    os.makedirs(out, exist_ok=True)

    def load(n):
        return Image.open(os.path.join(raw, n + '.png')).convert('RGBA')

    def save(im, n):
        assert im.size == (W, H), (n, im.size)
        im.convert('RGB').save(os.path.join(out, n + '.png'))

    for name, src in [('shot_1_fleets_meet', 'h_2x'), ('shot_2_mass_driver', 'h_v_0_01'), ('shot_3_broadside', 'z1_t5_aim2'),
                      ('shot_4_lance_kill', 'z1_t4_g06'), ('shot_5_star_map', 'r_ascendancy_Map1__3'), ('shot_6_sector_two', 'r_ascendancy_Map2__2'),
                      ('shot_7_nemesis', 'r_concord_Hail_1'), ('shot_8_event', 'r_ascendancy_Event_1')]:
        im = load(src)
        if src.startswith('z1'):  # an empty image drew a grey square in the corner of these captures (fixed in the game since)
            im.paste(im.getpixel((14, 3)), (0, 0, 12, 12))
        save(im, name)

    # 1: title
    im = dim(cover(art('UI', 'Menu', 'title_keyart.png')), 0.8)
    put(im, 'The Silence', 'Logo', 6, WHITE, W // 2, 150, 'c')
    put(im, 'IT WAS BROADCAST TO EVERYONE AT ONCE', 'Heading', 2, BRASS, W // 2, 360, 'c')
    rect(im, (0, H - 150, W, H), (3, 5, 10, 215))
    rect(im, (0, H - 150, W, H - 147), BRASS + (255,))
    put(im, 'A grimdark fleet roguelike', 'Heading', 3, WHITE, W // 2, H - 128, 'c')
    put(im, 'Command capital ships. Race two rival fleets. Reach the Silence first.', 'Body', 2, MUTED, W // 2, H - 66, 'c')
    save(im, 'info_1_title')

    # 2: movement
    im = load('h_2x')
    band(im, 'No grid. Real momentum.', ['Drag a course and the ship keeps its speed. Turn wide, brake early,', 'and bring the right guns round before the enemy does.'], HOLO)
    label(im, 'Planned course', 'Where it will be when the turn ends', 1010, 190, (1100, 290), HOLO)
    label(im, 'The helm', 'How far it can turn this turn', 560, 190, (640, 345), HOLO)
    label(im, 'Wreckage', 'Blocks fire. Costs hull to hit.', 560, 786, (430, 790), HOLO)
    save(im, 'info_2_momentum')

    # 3: shields and arcs
    im = load('h_aim_0_mass_driver')
    band(im, 'Every side has its own shields', ['A shot lands on the side it comes from. Wear one down with a frontal duel,', 'or send the fast ships round to where the armor is thin.'], HOLO)
    label(im, 'Firing arc', 'Each gun bears on its own sides', 840, 196, (1040, 360), WARN)
    label(im, 'Shields, side by side', 'One line per point. White is where it lands.', 1080, 780, (1222, 515), HOLO)
    save(im, 'info_3_shields')

    # 4: enemy intent
    im = load('z1_t5_aim2')
    im.paste(im.getpixel((14, 3)), (0, 0, 12, 12))
    band(im, 'They tell you who they will shoot', ['Enemies declare their targets before you move. Break the line behind a wreck,', 'get out of the arc, or kill the gun first.'], RED)
    label(im, 'Declared fire', 'Mass Driver 4, aimed at Blade', 1190, 800, (1370, 566), RED)
    label(im, 'What your shot does', 'Hull or shields, and which side', 560, 180, (1030, 270), WARN)
    save(im, 'info_4_intent')

    # 5: race
    im = load('r_ascendancy_Map1__3')
    fade(im)
    band(im, 'You are not the only one going', ['Every jump moves the rival fleets along the track. Fall behind', 'and they mine the lanes and reinforce the gate.'], BRASS)
    label(im, 'The race', 'Two rivals, always in view', 1330, 136, (1207, 118), BRASS)
    label(im, 'A commander, hunting you', 'Meets you again if it escapes', 1360, 400, (1300, 285), RED)
    save(im, 'info_5_race')

    # 6: nemesis
    im = load('r_concord_Hail_1')
    fade(im)
    band(im, 'They remember you', ['Enemy commanders break off, come back scarred by what you used on them,', 'and refit against it.'], RED)
    label(im, 'Scarred by your broadsides', 'Refit: more armor on the flanks', 1040, 440, (945, 305), WARN)
    label(im, 'Rank and grudge', 'A grudge brings it back stronger', 590, 440, (470, 492), RED)
    save(im, 'info_6_nemesis')

    # 7: events
    im = load('r_ascendancy_Event_1')
    up = Image.new('RGBA', im.size, (0, 0, 0, 255))
    up.paste(im, (0, -70))  # so the whole dialog clears the caption
    im = up
    band(im, 'No clean choices', ['Crew, scrap, time, people. Events say what each answer costs.', 'They do not say what it makes you.'], BRASS)
    save(im, 'info_7_choices')

    # 8: factions
    im = dim(cover(art('battle_bg_kessane.png') if os.path.exists(os.path.join(ART, 'battle_bg_kessane.png')) else art('Board', 'battle_bg_kessane.png')), 0.45)
    rect(im, (0, 0, W // 2, H - 180), (40, 26, 8, 70))
    rect(im, (W // 2, 0, W, H - 180), (8, 20, 54, 90))
    rect(im, (W // 2 - 1, 60, W // 2 + 2, H - 240), (120, 130, 150, 160))
    for x, name, sub, col in [(W // 4, 'The Ascendancy', 'Blades, lances, and crew spent as fuel', BRASS), (W * 3 // 4, 'The Concord', 'Flagships, gunships, and a council that votes', HOLO)]:
        put(im, name, 'Logo', 3, WHITE, x, 56, 'c')
        put(im, sub, 'Body', 2, col, x, 170, 'c')
    ship(im, 'asc_battleship', 'south_east', 3, 300, 500)
    ship(im, 'asc_cruiser', 'south_east', 3, 690, 430)
    ship(im, 'asc_blade', 'south_east', 3, 560, 740)
    ship(im, 'asc_escort', 'south_east', 3, 200, 790)
    ship(im, 'con_longpromise', 'south_west', 3, 1600, 500)
    ship(im, 'con_frigate', 'south_west', 3, 1200, 430)
    ship(im, 'con_outrider', 'south_west', 3, 1340, 740)
    ship(im, 'con_skiff', 'south_west', 3, 1720, 790)
    band(im, 'Two factions playable so far', ['Each with its own ships, crew rules, commanders, events and enemies.', 'The third, the Chorus, races you as a rival.'], BRASS)
    save(im, 'info_8_factions')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
