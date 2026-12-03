"""Full-3D mock-up of a field battle, built from code and rendered with Cycles.

blender --background --factory-startup --python Tools/mock3d.py -- <out.png> [samples] [close] [ink] [turn] [export] [pix<ship>] [gen<ship>=<blend>] [kit] [cho] [fleets] [fork] [fork3] [unity=<drum|crescent|capsule|fork|fork3|fork2>] [glb=<ship>:<file>@<bow><top>] [level]

"ink" writes the layers Tools/mock_ink.py turns into a drawing, in the folder <out.png>; "turn" is one ship turning round.
"""
import bpy, math, os, random, sys
from mathutils import Vector, noise

args = sys.argv[sys.argv.index('--') + 1:]
OUT, SAMPLES, CLOSE = args[0], int(args[1]) if len(args) > 1 else 64, 'close' in args
EXPORT = 'export' in args
PIX = [int(a[3:]) for a in args if a.startswith('pix')]
INK, TURN = 'ink' in args or bool(PIX), 'turn' in args or bool(PIX)
ALBEDO, GLOSS, EMIT, COLS, KIT_ = {}, {}, {}, {}, {}
rnd = random.Random(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def rgb(h):
    return tuple(((int(h[i:i + 2], 16) / 255) ** 2.2) for i in (1, 3, 5)) + (1,)


# --- materials ---------------------------------------------------------------------------------------------------

def mat(name, col, metal=0.0, rough=0.5, emit=0.0, panels=0.0, veins=False, wear=0.35, col2=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    COLS[name] = (col, 4 if emit else 2 if veins else 1 if panels else 3 if metal > .6 else 0)
    n, l = m.node_tree.nodes, m.node_tree.links
    p = n['Principled BSDF']
    p.inputs['Base Color'].default_value = rgb(col)
    p.inputs['Metallic'].default_value = metal
    p.inputs['Roughness'].default_value = rough
    GLOSS[name] = 0 if rough > .45 else 1
    if emit:
        EMIT[name] = col
        p.inputs['Emission Color'].default_value = rgb(col)
        p.inputs['Emission Strength'].default_value = emit
        return m
    tc = n.new('ShaderNodeTexCoord')
    sep = n.new('ShaderNodeSeparateXYZ'); l.new(tc.outputs['Object'], sep.inputs[0])
    add = n.new('ShaderNodeMath'); l.new(sep.outputs[1], add.inputs[0]); l.new(sep.outputs[2], add.inputs[1])
    com = n.new('ShaderNodeCombineXYZ'); l.new(sep.outputs[0], com.inputs[0]); l.new(add.outputs[0], com.inputs[1])
    # grime
    g = n.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = 1.1 if veins else 2.2; g.inputs['Detail'].default_value = 9; g.inputs['Roughness'].default_value = .68
    l.new(tc.outputs['Object'], g.inputs['Vector'])
    ramp = n.new('ShaderNodeValToRGB'); ramp.color_ramp.elements[0].position = .3; ramp.color_ramp.elements[1].position = .46 if veins else .6
    l.new(g.outputs[0], ramp.inputs[0])
    base = n.new('ShaderNodeRGB'); base.outputs[0].default_value = rgb(col)
    last = base.outputs[0]
    if panels:
        b = n.new('ShaderNodeTexBrick'); b.inputs['Scale'].default_value = panels
        b.inputs['Color1'].default_value = rgb(col); b.inputs['Color2'].default_value = rgb(col2 or col)
        b.inputs['Mortar'].default_value = tuple(c * .42 for c in rgb(col)[:3]) + (1,)
        b.inputs['Mortar Size'].default_value = .012; b.offset = .37; b.offset_frequency = 2; b.inputs['Row Height'].default_value = .46; b.inputs['Brick Width'].default_value = 1.3
        l.new(com.outputs[0], b.inputs['Vector']); last = b.outputs['Color']
        bump = n.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = .25; bump.inputs['Distance'].default_value = .02; bump.invert = True
        l.new(b.outputs['Fac'], bump.inputs['Height']); l.new(bump.outputs[0], p.inputs['Normal'])
    mix = n.new('ShaderNodeMixRGB'); mix.inputs[0].default_value = wear; mix.blend_type = 'MULTIPLY'
    l.new(last, mix.inputs[1]); l.new(ramp.outputs[0], mix.inputs[2]); last = mix.outputs[0]
    if veins:
        warp = n.new('ShaderNodeTexNoise'); warp.inputs['Scale'].default_value = 1.1; l.new(tc.outputs['Object'], warp.inputs['Vector'])
        vm = n.new('ShaderNodeMixRGB'); vm.inputs[0].default_value = .22; l.new(tc.outputs['Object'], vm.inputs[1]); l.new(warp.outputs[1], vm.inputs[2])
        v = n.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value = 1.7; l.new(vm.outputs[0], v.inputs['Vector'])
        lt = n.new('ShaderNodeMath'); lt.operation = 'LESS_THAN'; lt.inputs[1].default_value = .011; l.new(v.outputs['Distance'], lt.inputs[0])
        gold = n.new('ShaderNodeMixRGB'); gold.inputs[2].default_value = rgb('#b9822a')
        l.new(lt.outputs[0], gold.inputs[0]); l.new(last, gold.inputs[1]); last = gold.outputs[0]
        l.new(last, p.inputs['Base Color'])
    ALBEDO[name] = last
    if INK:
        mix.inputs[0].default_value = .22
    return m


NAVY = mat('navy', '#26375e', .25, .45, panels=1.1, col2='#1f2f54', wear=.55)
IVORY = mat('ivory', '#e6d9ba', .05, .5, panels=1.3, col2='#dccfb0', wear=.6)
COPPER = mat('copper', '#c9793c', .9, .34, wear=.5)
DARK = mat('dark', '#2c3038', .75, .42, panels=3.2, col2='#22262d', wear=.4)
CERAM = mat('ceramic', '#e9edf3', .0, .28, veins=True, wear=.5)
GOLD = mat('gold', '#c8922e', .7, .33, wear=.4)
STEEL = mat('steel', '#7d8594', .85, .35, wear=.5)
ROCK = mat('rock', '#465468', 0, .92, wear=.7)
WRECK = mat('wreck', '#28363a', .6, .6, panels=1.2, col2='#1b2629', wear=.9)
RUST = mat('rust', '#3c2f28', .5, .75, wear=.8)
AMBER = mat('amber', '#ffa640', emit=2)
WINDOW = mat('window', '#ffb860', emit=2)
FLAME = mat('flame', '#ff7a1c', emit=2.2)
CYAN = mat('cyan', '#1cb8e8', emit=1.5)
CYANHOT = mat('cyanhot', '#4cdcff', emit=2)
TENDRIL = mat('tendril', '#4a1c5e', .1, .3, wear=.5)
SYN = mat('synapse', '#46e8b4', emit=2.4)
WHITE = mat('whitehot', '#eafcff', emit=3)
HOLO = mat('holo', '#22b4e0', emit=.8)
HOLODIM = mat('holodim', '#1f86ac', emit=.16)
RED = mat('red', '#ff3826', emit=1.1)
GREEN = mat('green', '#58d048', emit=.9)


# --- geometry ----------------------------------------------------------------------------------------------------

def add(name, verts, faces, m, smooth=True, parent=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.materials.append(m)
    for p in me.polygons:
        p.use_smooth = smooth
    me.update()
    o = bpy.data.objects.new(name, me)
    scene.collection.objects.link(o)
    o.parent = parent
    if smooth:
        me.set_sharp_from_angle(angle=math.radians(38))
    return o


def loft(secs, m, parent=None, seg=20, power=2.6):
    """secs: (x, half width, half height, centre y, centre z); closed superellipse hull along x."""
    v, f = [], []
    for x, w, h, cy, cz in secs:
        for i in range(seg):
            a = 2 * math.pi * i / seg
            c, s = math.cos(a), math.sin(a)
            v.append((x, cy + w * math.copysign(abs(c) ** (2 / power), c), cz + h * math.copysign(abs(s) ** (2 / power), s)))
    for j in range(len(secs) - 1):
        for i in range(seg):
            k = (i + 1) % seg
            f.append((j * seg + i, j * seg + k, (j + 1) * seg + k, (j + 1) * seg + i))
    f.append(tuple(reversed(range(seg))))
    f.append(tuple((len(secs) - 1) * seg + i for i in range(seg)))
    return add('loft', v, f, m, True, parent)


def shell(secs, a0, a1, m, rim, parent=None, thick=.07, seg=18, sx=1.0):
    """secs: (x, radius y, radius z, cy, cz); an open plate from angle a0 to a1 (degrees, 90 is up) with a coloured rim."""
    v, f = [], []
    for x, ry, rz, cy, cz in secs:
        for i in range(seg + 1):
            a = math.radians(a0 + (a1 - a0) * i / seg)
            v.append((x, cy + ry * math.cos(a), cz + rz * math.sin(a)))
    for j in range(len(secs) - 1):
        for i in range(seg):
            q = j * (seg + 1) + i
            f.append((q, q + 1, q + seg + 2, q + seg + 1))
    o = add('shell', v, f, m, True, parent)
    o.data.materials.append(rim)
    s = o.modifiers.new('s', 'SOLIDIFY'); s.thickness = thick; s.offset = 0; s.material_offset_rim = 1
    b = o.modifiers.new('b', 'BEVEL'); b.width = .015; b.segments = 2; b.limit_method = 'ANGLE'
    # a raised gold lip along the cut edges
    ring = [0] + [len(secs) - 1]
    for j in ring:
        pts = [v[j * (seg + 1) + i] for i in range(seg + 1)]
        tube(pts, .035, rim, parent)
    for i in (0, seg):
        tube([v[j * (seg + 1) + i] for j in range(len(secs))], .035, rim, parent)
    return o


def tube(pts, r, m, parent=None, cyclic=False):
    c = bpy.data.curves.new('t', 'CURVE'); c.dimensions = '3D'; c.bevel_depth = r; c.bevel_resolution = 2
    s = c.splines.new('POLY'); s.points.add(len(pts) - 1)
    for p, q in zip(s.points, pts):
        p.co = (*q, 1)
    s.use_cyclic_u = cyclic
    c.materials.append(m)
    o = bpy.data.objects.new('t', c); scene.collection.objects.link(o); o.parent = parent
    return o


def box(x, y, z, a, b, c, m, parent=None, rot=0):
    v = [(sx * a / 2, sy * b / 2, sz * c / 2) for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    o = add('box', v, f, m, False, parent)
    o.location = (x, y, z); o.rotation_euler = (0, 0, rot)
    b_ = o.modifiers.new('b', 'BEVEL'); b_.width = min(a, b, c) * .12; b_.segments = 1
    return o


def cyl(x0, x1, r0, r1, y, z, m, parent=None, seg=24):
    return loft([(x0, r0, r0, y, z), (x1, r1, r1, y, z)], m, parent, seg, 2)


def engine(x, y, z, r, parent, hot, flame):
    cyl(x + r * 1.3, x - r * .4, r * .82, r, y, z, DARK, parent)
    cyl(x - r * .4, x - r * .55, r, r * .9, y, z, STEEL, parent)
    cyl(x - r * .5, x - r * .58, r * .76, r * .7, y, z, hot, parent)
    if flame:
        loft([(x - r * .6, r * .55, r * .55, y, z), (x - r * 1.6, r * .45, r * .45, y, z), (x - r * 3.6, .01, .01, y, z)], flame, parent, 14, 2)
        if INK:
            loft([(x - r * .62, r * .4, r * .4, y, z + r * .25), (x - r * 2.4, .01, .01, y, z + r * .2)], AMBER if flame is FLAME else WHITE, parent, 12, 2)


def turret(x, y, z, s, parent, m, side=0, barrels=2, rot=0.0):
    e = bpy.data.objects.new('tur', None); scene.collection.objects.link(e); e.parent = parent
    e.location = (x, y, z); e.rotation_euler = (0, 0, rot)
    loft([(-.5 * s, .42 * s, .25 * s, 0, 0), (.1 * s, .5 * s, .32 * s, 0, .05 * s), (.5 * s, .3 * s, .2 * s, 0, 0)], m, e, 12, 4)
    for i in range(barrels):
        yy = (i - (barrels - 1) / 2) * .34 * s
        cyl(.3 * s, 1.4 * s, .07 * s, .06 * s, yy, .08 * s, DARK, e, 10)
        cyl(1.3 * s, 1.48 * s, .1 * s, .1 * s, yy, .08 * s, STEEL, e, 10)


def kitmat(name, base, base2, bands=(), tip=None, quilt=None, wear='#8f8a80', bandcol='#9a5a2c', tipcol='#e6d9ba', rough=.45, metal=.0, dirt=.75, windows=None):
    """Paint for a generated part, from where it is (part coordinates) and how it is shaped (its "ao" and "edge" attributes)."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    p = n['Principled BSDF']
    COLS[name] = (base, 1); GLOSS[name] = 1 if rough < .46 else 0

    def math_(op, a, b=None, c=None):
        k = n.new('ShaderNodeMath'); k.operation = op
        for i, v in enumerate((a, b, c)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                k.inputs[i].default_value = v
            else:
                l.new(v, k.inputs[i])
        return k.outputs[0]

    def mix(f, a, b, mode='MIX'):
        k = n.new('ShaderNodeMixRGB'); k.blend_type = mode
        for i, v in enumerate((f, a, b)):
            if isinstance(v, (int, float)):
                k.inputs[i].default_value = v
            elif isinstance(v, tuple):
                k.inputs[i].default_value = v
            else:
                l.new(v, k.inputs[i])
        return k.outputs[0]

    def ramp(v, a, b):
        k = n.new('ShaderNodeMapRange'); k.interpolation_type = 'SMOOTHSTEP'; k.inputs[1].default_value = a; k.inputs[2].default_value = b; l.new(v, k.inputs[0])
        return k.outputs[0]

    tc = n.new('ShaderNodeTexCoord'); sp = n.new('ShaderNodeSeparateXYZ'); l.new(tc.outputs['Object'], sp.inputs[0]); X, Y, Z_ = sp.outputs
    nz = n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 1.6; nz.inputs['Detail'].default_value = 8; l.new(tc.outputs['Object'], nz.inputs['Vector'])
    fine = n.new('ShaderNodeTexNoise'); fine.inputs['Scale'].default_value = 14; fine.inputs['Detail'].default_value = 8; l.new(tc.outputs['Object'], fine.inputs['Vector'])
    col = mix(ramp(nz.outputs[0], .42, .60), rgb(base), rgb(base2))
    if quilt:
        x0, x1, d = quilt
        th = math_('MULTIPLY', math_('ARCTAN2', Z_, Y), .62)
        a_ = math_('FLOOR', math_('DIVIDE', math_('ADD', X, th), d)); b_ = math_('FLOOR', math_('DIVIDE', math_('SUBTRACT', X, th), d))
        chk = math_('LESS_THAN', math_('FLOORED_MODULO', math_('ADD', a_, b_), 2.0), .5)
        zone = math_('MULTIPLY', math_('GREATER_THAN', X, x0), math_('LESS_THAN', X, x1))
        col = mix(zone, col, mix(chk, rgb(base2), rgb(tipcol)))
    if tip is not None:
        col = mix(math_('GREATER_THAN', X, tip), col, rgb(tipcol))
    for b, hw in bands:
        col = mix(math_('LESS_THAN', math_('ABSOLUTE', math_('SUBTRACT', X, b)), hw), col, rgb(bandcol))
    ao = n.new('ShaderNodeAttribute'); ao.attribute_name = 'ao'; ed = n.new('ShaderNodeAttribute'); ed.attribute_name = 'edge'
    chip = math_('MULTIPLY', ed.outputs['Fac'], ramp(fine.outputs[0], .30, .56))
    col = mix(math_('MULTIPLY', ramp(chip, .12, .40), .9), col, rgb(wear))
    rec = math_('SUBTRACT', 1.0, ramp(ao.outputs['Fac'], .18, .72))
    col = mix(math_('MULTIPLY', rec, dirt), col, rgb('#0b0d12'))
    streak = ramp(fine.outputs[0], .52, .70)
    col = mix(math_('MULTIPLY', streak, .18), col, rgb('#15161a'))
    if windows:
        wx, wz, zs = windows
        wm = math_('LESS_THAN', math_('FRACT', math_('DIVIDE', X, wx)), .42)
        row = None
        for z0 in zs:
            q = math_('LESS_THAN', math_('ABSOLUTE', math_('SUBTRACT', Z_, z0)), wz); row = q if row is None else math_('MAXIMUM', row, q)
        geo = n.new('ShaderNodeNewGeometry'); vt = n.new('ShaderNodeVectorTransform'); vt.vector_type = 'NORMAL'; vt.convert_from = 'WORLD'; vt.convert_to = 'OBJECT'; l.new(geo.outputs['Normal'], vt.inputs[0])
        sn = n.new('ShaderNodeSeparateXYZ'); l.new(vt.outputs[0], sn.inputs[0])
        sid = math_('GREATER_THAN', math_('ABSOLUTE', sn.outputs[1]), .75)
        grp = math_('LESS_THAN', math_('FRACT', math_('DIVIDE', X, wx * 11)), .62)
        wmask = math_('MULTIPLY', math_('MULTIPLY', wm, row), math_('MULTIPLY', sid, grp))
        if tip is not None:
            wmask = math_('MULTIPLY', wmask, math_('LESS_THAN', X, tip - .1))
        col = mix(wmask, col, rgb('#ffbf66'))
        l.new(mix(wmask, (0, 0, 0, 1), rgb('#ff9a3c')), p.inputs['Emission Color']); p.inputs['Emission Strength'].default_value = 2.2
    l.new(col, p.inputs['Base Color'])
    p.inputs['Metallic'].default_value = metal
    l.new(math_('ADD', math_('MULTIPLY', fine.outputs[0], .35), rough - .12), p.inputs['Roughness'])
    bp = n.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = .08; bp.inputs['Distance'].default_value = .02; l.new(fine.outputs[0], bp.inputs['Height']); l.new(bp.outputs[0], p.inputs['Normal'])
    ALBEDO[name] = col
    KIT_[name] = (math_, mix, ramp, X, Y, Z_, ao.outputs['Fac'], ed.outputs['Fac'], nz, tc, n, l, p)
    return m


def kit_glow(name, build, col, strength):
    """Light up part of a kit material: build(helpers) gives the mask."""
    h = KIT_[name]
    f = build(*h)
    mix, l, p = h[1], h[11], h[12]
    c = mix(f, ALBEDO[name], rgb(col))
    l.new(c, p.inputs['Base Color']); ALBEDO[name] = c
    l.new(mix(f, (0, 0, 0, 1), rgb(col)), p.inputs['Emission Color']); p.inputs['Emission Strength'].default_value = strength


def kit_concord(e):
    """Long Promise from generated parts (Tools/gen3d): one hull, two outriggers that do not match, struts, engines; turrets made here."""
    def part(name, m, loc, rot=(0, 0, 0), sc=(1, 1, 1)):
        with bpy.data.libraries.load(f'D:/AI3D/out/kit/{name}.blend') as (src, dst):
            dst.objects = ['kit_' + name]
        o = dst.objects[0]
        scene.collection.objects.link(o); o.parent = e; o.rotation_mode = 'XYZ'; o.location = loc; o.rotation_euler = rot; o.scale = sc
        o.data.materials.clear(); o.data.materials.append(m)
        return o
    navy = kitmat('k_hull', '#26375e', '#1d2b4c', bands=((-1.55, .05), (.35, .05), (1.75, .05)), tip=2.28, wear='#b98a5c', windows=(.06, .013, (-.085, .03, .075)))
    ang = kitmat('k_ang', '#2b3d68', '#22325a', bands=((-1.2, .045), (1.15, .045)), tip=1.55, wear='#c08a58')
    rnd_ = kitmat('k_round', '#26375e', '#213154', bands=((-1.35, .045), (1.25, .045)), quilt=(-1.3, 1.2, .34), wear='#8f7a5c', rough=.5)
    cop = kitmat('k_copper', '#b3703a', '#8c5226', wear='#e8b17a', rough=.36, metal=.55, dirt=.85)
    eng = kitmat('k_engine', '#3c414b', '#2c3038', wear='#a9a49a', rough=.4, metal=.5, dirt=.8, bands=((-.40, .05),))
    h = part('hull', navy, (0, 0, 0), sc=(1, 1.32, 1.18))
    part('angular', ang, (.1, 1.62, -.12), sc=(1, .80, .95))
    part('round', rnd_, (-.05, -1.66, -.12), sc=(1, .78, .74))
    for sg in (1, -1):
        for x in (-1.05, .85):
            part('strut', cop, (x, sg * .98, -.10), (0, 0, math.pi / 2), (1.02, 1.5, 1.15))
    for y, z, k in ((.33, .02, 1.0), (-.33, .02, 1.0), (1.62, -.12, .62), (-1.66, -.12, .62)):
        x = -3.05 if abs(y) < 1 else -2.12
        part('engine', eng, (x, y, z), sc=(k, k, k))
        rr = .25 * k
        cyl(x - .30 * k, x - .34 * k, rr * .8, rr * .74, y, z, AMBER, e)
        loft([(x - .38 * k, rr * .8, rr * .8, y, z), (x - .75 * k, rr * .62, rr * .62, y, z), (x - 1.7 * k, .01, .01, y, z)], FLAME, e, 16, 2)
        loft([(x - .38 * k, rr * .5, rr * .5, y, z), (x - 1.1 * k, .01, .01, y, z)], AMBER, e, 14, 2)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()

    def top(x, y):
        for o in e.children:
            if o.name.startswith('kit_') and o.type == 'MESH':
                im = o.matrix_world.inverted()
                a = im @ (e.matrix_world @ Vector((x, y, 3))); b = im @ (e.matrix_world @ Vector((x, y, -3)))
                ok, loc, *_ = o.ray_cast(a, (b - a).normalized())
                if ok:
                    yield (e.matrix_world.inverted() @ (o.matrix_world @ loc)).z
    for x, y, s_, m, rot in ((1.65, 0, .50, IVORY, 0), (-1.75, 0, .46, IVORY, 0), (.75, 1.62, .40, NAVY, .25), (-.85, 1.62, .36, NAVY, .1), (.95, -1.66, .40, IVORY, -.25)):
        zz = max(list(top(x, y)) or [.3])
        cyl_ = loft([(-.001, .001, .001, 0, 0), (.001, .001, .001, 0, 0)], DARK, e, 8, 2)
        turret(x, y, zz + .10 * s_, s_, e, m, rot=rot)
        bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=.42 * s_, depth=.16 * s_, location=(0, 0, 0)); c = bpy.context.object
        c.parent = e; c.location = (x, y, zz); c.data.materials.append(STEEL)
    cyl(2.2, 3.12, .13, .11, 0, .0, STEEL, e); cyl(2.95, 3.16, .17, .17, 0, .0, COPPER, e); cyl(3.15, 3.18, .085, .08, 0, .0, AMBER, e)


def kit_chorus(e):
    """The First Cantor from generated parts: one body, one mandible, one spine, and tendrils made here."""
    def load(name):
        with bpy.data.libraries.load(f'D:/AI3D/out/kit/{name}.blend') as (src, dst):
            dst.objects = ['kit_' + name]
        return dst.objects[0]
    flesh = kitmat('k_flesh', '#5a2470', '#3a1450', wear='#b878bd', rough=.30, dirt=.92)
    bone = kitmat('k_bone', '#c4b698', '#a3906c', wear='#f0e6cc', rough=.48, dirt=.8)
    tipb = kitmat('k_spine', '#c4b698', '#a8966f', wear='#efe4c8', rough=.45, dirt=.8)
    for q in ('k_flesh',):
        KIT_[q][12].inputs['Coat Weight'].default_value = .5; KIT_[q][12].inputs['Coat Roughness'].default_value = .18

    def veins(M, mix, ramp, X, Y, Z, ao, ed, nz, tc, n, l, p):
        w = n.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value = 1.8; l.new(tc.outputs['Object'], w.inputs['Vector'])
        vm = n.new('ShaderNodeMixRGB'); vm.inputs[0].default_value = .30; l.new(tc.outputs['Object'], vm.inputs[1]); l.new(w.outputs[1], vm.inputs[2])
        v = n.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value = 1.9; l.new(vm.outputs[0], v.inputs['Vector'])
        ay = M('ABSOLUTE', Y)
        wob = M('MULTIPLY', M('SUBTRACT', w.outputs[0], .5), .12)
        line = M('LESS_THAN', M('ABSOLUTE', M('ADD', Y, wob)), M('ADD', .035, M('MULTIPLY', M('GREATER_THAN', X, -1.9), .022)))
        thin = M('SUBTRACT', .030, M('MULTIPLY', ay, .026))
        br = M('MULTIPLY', M('LESS_THAN', v.outputs['Distance'], thin), M('MULTIPLY', M('LESS_THAN', ay, .95), M('LESS_THAN', X, 2.1)))
        up = M('GREATER_THAN', Z, .0)
        return M('MULTIPLY', M('MAXIMUM', line, br), up)
    kit_glow('k_flesh', veins, '#46e8b4', 2.6)
    kit_glow('k_spine', lambda M, mix, ramp, X, *a: ramp(X, .12, .42), '#46e8b4', 2.2)
    body = load('cho_body'); scene.collection.objects.link(body); body.parent = e; body.rotation_mode = 'XYZ'; body.scale = (1, 1, 1.35)
    body.data.materials.clear(); body.data.materials.append(flesh)
    vs = [v.co for v in body.data.vertices]
    tz = [v.z * 1.35 for v in vs if v.x < -2.55]
    tz = sum(tz) / len(tz)
    for sg in (1, -1):
        for x, y, q in ((2.42, .34, .10), (2.28, .56, .12), (2.02, .40, .085), (2.04, .74, .10), (2.44, .62, .07), (1.82, .60, .07)):
            z = max((v.z * 1.35 for v in vs if abs(v.x - x) < .05 and abs(v.y - sg * y) < .05), default=0)
            for rad, mm, up in ((q * 1.25, TENDRIL, -.35), (q, SYN, 0)):
                bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=rad); o = bpy.context.object
                o.parent = e; o.location = (x, sg * y, z + up * q); o.data.materials.append(mm)
                for pp in o.data.polygons:
                    pp.use_smooth = True
    man = load('cho_mandible'); sp = load('cho_spine')
    man.data.materials.clear(); man.data.materials.append(bone); sp.data.materials.clear(); sp.data.materials.append(tipb)

    def put(src, loc, rot, k, mirror=False):
        o = src.copy(); scene.collection.objects.link(o); o.parent = e; o.rotation_mode = 'XYZ'; o.location = loc; o.rotation_euler = rot
        o.scale = (k, k, k)
        return o
    for sg in (1, -1):
        o = put(man, (3.30, sg * 1.02, -.12), (sg * math.radians(86), 0, sg * math.radians(20)), .92)
        for i in range(7):
            t = i / 6
            x = 1.75 - t * 3.75
            w = max(abs(v.y) for v in vs if abs(v.x - x) < .12)
            k = .62 + .48 * math.sin(math.pi * (.15 + .75 * (1 - t)))
            yaw = sg * math.radians(66 + t * 62)
            d = Vector((math.cos(yaw), math.sin(yaw), 0))
            lift = math.radians(26 - 10 * t)
            c = Vector((x, sg * (w - .16), -.16)) + d * (.40 * k) * math.cos(lift) + Vector((0, 0, .40 * k * math.sin(lift)))
            o = put(sp, c, (0, 0, 0), k)
            from mathutils import Matrix
            m4 = Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Rotation(-lift, 4, 'Y')
            o.rotation_euler = m4.to_euler()
    for i in range(9):
        a0 = (i - 4) / 4
        pts, rad = [], []
        for j in range(22):
            q = j / 21
            pts.append((-2.35 - q * (2.3 - .5 * abs(a0)), a0 * (.10 + .62 * q) + .16 * math.sin(q * 7 + i * 1.7) * q, tz + .12 * math.sin(q * 5 + i) * q - .12 * q))
            rad.append(1 - .86 * q)
        c = bpy.data.curves.new('tendril', 'CURVE'); c.dimensions = '3D'; c.bevel_depth = .075; c.bevel_resolution = 4
        s_ = c.splines.new('POLY'); s_.points.add(21)
        for pnt, q, rr in zip(s_.points, pts, rad):
            pnt.co = (*q, 1); pnt.radius = rr
        c.materials.append(TENDRIL)
        o = bpy.data.objects.new('tendril', c); scene.collection.objects.link(o); o.parent = e
        if i % 2 == 0:
            tube(pts[-4:], .018, SYN, e)
    print('CHORUS', len(e.children))


def greeble(x0, x1, y, z, sy, sz, n, parent, mats, size=.16):
    for _ in range(n):
        x = rnd.uniform(x0, x1)
        a, b, c = (rnd.uniform(.4, 1.5) * size for _ in range(3))
        box(x, y + rnd.uniform(-sy, sy), z + rnd.uniform(-sz, sz), a * 1.5, b, c, rnd.choice(mats), parent)


def ship(x, y, yaw, scale=1.0):
    e = bpy.data.objects.new('ship', None); scene.collection.objects.link(e)
    e.location = (x, y, 0); e.rotation_euler = (0, 0, math.radians(yaw)); e.scale = (scale,) * 3
    return e


# --- the Concord ----------------------------------------------------------------------------------------------------

def trimaran(e, quilt, ivory_bow):
    loft([(-2.6, .42, .4, 0, .1), (-2.3, .58, .52, 0, .12), (-.6, .62, .58, 0, .14), (.6, .52, .46, 0, .1), (1.6, .42, .36, 0, .04),
          (2.5, .24, .2, 0, -.02), (2.95, .06, .06, 0, -.06)], NAVY, e, 24, 3.2)
    if ivory_bow:
        loft([(1.55, .45, .39, 0, .04), (2.2, .34, .29, 0, 0), (2.62, .22, .18, 0, -.03)], IVORY, e, 24, 3.2)
    for x, w in ((-2.0, .61), (-.55, .65), (.62, .55)):
        loft([(x - .07, w, w * .93, 0, .14), (x + .07, w, w * .93, 0, .14)], COPPER, e, 24, 3.2)
    loft([(-1.9, .3, .16, 0, .66), (-1.2, .34, .24, 0, .72), (-.8, .24, .16, 0, .66)], NAVY, e, 16, 4)
    loft([(-1.5, .2, .12, 0, .93), (-1.1, .2, .12, 0, .93)], IVORY, e, 16, 4)
    for x in (-1.45, -1.3, -1.15):
        for s in (-1, 1):
            box(x, s * .3, .78, .07, .04, .05, WINDOW, e)
    # sigil ring
    tube([(-.05 + .24 * math.cos(a), .24 * math.sin(a), .74) for a in [i * math.pi / 12 for i in range(24)]], .05, COPPER, e, True)
    for s in (-1, 1):
        for x in (-1.6, .5):
            tube([(x, s * .45, .0), (x + .1, s * .85, .12), (x, s * 1.2, 0)], .07, COPPER, e)
        tube([(-1.5, s * .5, .1), (.4, s * 1.1, .05)], .035, COPPER, e)
        pw = 5 if s > 0 else 2.2
        loft([(-2.5, .28, .28, s * 1.35, 0), (-2.2, .38, .38, s * 1.35, 0), (1.2, .38, .38, s * 1.35, 0), (1.9, .3, .3, s * 1.35, 0), (2.25, .1, .1, s * 1.35, 0)], NAVY, e, 24, pw)
        for x in (-2.15, -1.1, 1.15):
            loft([(x - .06, .41, .41, s * 1.35, 0), (x + .06, .41, .41, s * 1.35, 0)], COPPER, e, 24, pw)
        if quilt:
            for i in range(9):
                for k, (dy, dz) in enumerate(((0, .4), (.28 * -s, .27))):
                    o = box(-.85 + i * .22 + (.11 if k else 0), s * 1.35 + dy, dz, .13, .13, .03, IVORY, e, math.pi / 4)
        else:
            loft([(1.3, .4, .4, s * 1.35, 0), (1.85, .33, .33, s * 1.35, 0)], IVORY, e, 24, pw)
            greeble(-1, 1, s * 1.35, .4, .18, .02, 12, e, [NAVY, COPPER, DARK], .13)
        engine(-2.5, s * 1.35, 0, .3, e, AMBER, FLAME)
        turret(.1, s * 1.35, .46, .3, e, IVORY, rot=0)
        for i in range(8):
            box(-.9 + i * .27, s * 1.74 if pw > 3 else s * 1.73, .0, .08, .03, .05, WINDOW, e)
    engine(-2.65, 0, .1, .36, e, AMBER, FLAME)
    turret(1.0, 0, .48, .42, e, IVORY)
    greeble(-2.2, .4, 0, .66, .36, .04, 46, e, [NAVY, NAVY, DARK, STEEL], .12)
    greeble(.5, 2.0, 0, .4, .22, .04, 18, e, [NAVY, DARK], .09)
    for s in (-1, 1):
        greeble(-2.2, 1.6, s * .58, .1, .03, .2, 50, e, [NAVY, DARK, COPPER], .1)
        greeble(-2.2, 1.6, s * 1.35, .36, .2, .03, 34, e, [NAVY, DARK, STEEL], .085)
        tube([(-2, s * .3, .68), (-.7, s * .34, .7), (.4, s * .26, .58)], .025, COPPER, e)
    for s in (-1, 1):
        for i in range(10):
            box(-2 + i * .28, s * .64, .12, .09, .03, .05, WINDOW, e)


def skiff(e):
    loft([(-1.0, .22, .2, 0, .05), (-.4, .28, .24, 0, .06), (.6, .18, .15, 0, 0), (1.6, .03, .03, 0, -.02)], NAVY, e, 20, 2.6)
    loft([(-.5, .16, .1, 0, .24), (.1, .13, .08, 0, .22)], IVORY, e, 16, 4)
    for s in (-1, 1):
        tube([(-.5, s * .2, 0), (-.3, s * .6, .02)], .06, COPPER, e)
        tube([(.2, s * .16, 0), (.1, s * .6, .02)], .045, COPPER, e)
        loft([(-1.0, .14, .14, s * .68, 0), (-.8, .19, .19, s * .68, 0), (.5, .17, .17, s * .68, 0)], NAVY, e, 18, 3)
        loft([(.5, .175, .175, s * .68, 0), (1.15, .03, .03, s * .68, 0)], IVORY, e, 18, 2.4)
        loft([(-.1, .2, .2, s * .68, 0), (0, .2, .2, s * .68, 0)], COPPER, e, 18, 3)
        engine(-1.0, s * .68, 0, .15, e, AMBER, FLAME)
    engine(-1.05, 0, .05, .18, e, AMBER, FLAME)


# --- the Ascendancy -------------------------------------------------------------------------------------------------

def horn(e, pts, m, rim, parent=None):
    """A curved, tapering plate through pts (x, y, z, r)."""
    n = 14
    out = []
    for i in range(n + 1):
        t = i / n * (len(pts) - 1); k = min(int(t), len(pts) - 2); u = t - k
        u2 = u * u * (3 - 2 * u)
        a, b = pts[k], pts[k + 1]
        x = a[0] + (b[0] - a[0]) * u
        q = [a[j] + (b[j] - a[j]) * u2 for j in (1, 2, 3)]
        out.append((x, max(q[2] * .75, .012), max(q[2], .012), q[0], q[1]))
    loft(out, m, e, 18, 2.2)
    s = 1 if pts[0][1] > 0 else -1
    tube([(x, cy + s * ry * .3, cz + rz * .97) for x, ry, rz, cy, cz in out], .035, rim, e)
    tube([(x, cy - s * ry * .99, cz) for x, ry, rz, cy, cz in out], .03, rim, e)


def battleship(e):
    cyl(-3.2, 2.0, .62, .56, 0, 0, DARK, e)
    for i in range(14):
        x = -2.6 + i * .32
        loft([(x, .68, .68, 0, 0), (x + .12, .68, .68, 0, 0)], STEEL if i % 2 else DARK, e, 24, 2)
    for s in (-1, 1):
        cyl(-3.0, 1.2, .3, .26, s * .72, -.2, DARK, e)
        greeble(-1.2, .9, s * .85, 0, .14, .25, 60, e, [DARK, STEEL, DARK], .15)
        tube([(-2.5, s * .9, .22), (-1, s * 1.02, .1), (.9, s * .9, .12)], .06, STEEL, e)
        tube([(-2.5, s * .95, -.1), (-1, s * 1.08, -.15), (.9, s * .95, -.1)], .05, GOLD, e)
    shell([(-3.4, .78, .78, 0, .1), (-3.0, 1.0, .98, 0, .1), (-2.0, 1.02, .98, 0, .1), (-1.7, .9, .88, 0, .1)], 28, 152, CERAM, GOLD, e)
    shell([(-1.55, .8, .8, 0, .06), (-.8, .9, .84, 0, .06), (.3, .88, .8, 0, .06)], 35, 145, CERAM, GOLD, e)
    shell([(.4, .84, .76, 0, .02), (1.2, .8, .7, 0, .02), (1.9, .62, .56, 0, 0)], 22, 158, CERAM, GOLD, e)
    for s in (-1, 1):
        a = (-40, 40) if s > 0 else (140, 220)
        shell([(-3.5, .5, .55, s * .85, -.15), (-3.0, .66, .68, s * .85, -.15), (-1.5, .62, .64, s * .85, -.15)], *a, CERAM, GOLD, e)
        horn(e, [(.2, s * .95, -.12, .42), (1.4, s * 1.22, -.12, .5), (2.8, s * 1.12, -.1, .36), (4.0, s * .72, -.1, .2), (4.7, s * .42, -.1, .02)], CERAM, GOLD)
        turret(-.6, s * 1.15, .05, .5, e, CERAM, rot=s * .9)
        turret(.35, s * 1.2, .1, .34, e, CERAM, rot=s * .5)
    for x, r in ((2.0, .6), (2.25, .5), (2.5, .42)):
        loft([(x, r, r, 0, 0), (x + .16, r, r, 0, 0)], STEEL, e, 24, 2)
    cyl(2.5, 2.75, .34, .28, 0, 0, GOLD, e)
    cyl(2.6, 4.1, .15, .09, 0, 0, CYANHOT, e)
    for x in (2.9, 3.3, 3.7):
        tube([(x, .24 * math.cos(a), .24 * math.sin(a)) for a in [i * math.pi / 10 for i in range(20)]], .03, STEEL, e, True)
    # sun medallion
    cyl_o = add('sun', [(-.25 + .3 * math.cos(i * math.pi / 12), .3 * math.sin(i * math.pi / 12), .95) for i in range(24)], [tuple(range(24))], GOLD, False, e)
    tube([(-.25 + .3 * math.cos(i * math.pi / 12), .3 * math.sin(i * math.pi / 12), .94) for i in range(24)], .05, GOLD, e, True)
    for i in range(12):
        a = i * math.pi / 6
        tube([(-.25 + r * math.cos(a), r * math.sin(a), .94 - .14 * (r * math.sin(a)) ** 2) for r in (.34, .5)], .035, GOLD, e)
    turret(-1.35, 0, 1.0, .42, e, STEEL)
    for y, z, r in ((0, .42, .34), (-.62, .05, .34), (.62, .05, .34), (-.3, -.42, .3), (.3, -.42, .3)):
        engine(-3.45, y, z, r, e, CYANHOT, CYAN)


def cruiser(e):
    loft([(-2.2, .34, .4, 0, 0), (-1, .4, .42, 0, 0), (1.6, .24, .25, 0, 0), (2.4, .1, .1, 0, 0)], DARK, e, 20, 2.4)
    for s in (-1, 1):
        shell([(-1.3, .5, .55, s * .12, 0), (-.4, .72, .62, s * .12, 0), (.9, .64, .5, s * .12, 0), (2.0, .4, .3, s * .1, 0), (2.9, .06, .05, s * .1, 0)],
              *((-35, 68) if s > 0 else (112, 215)), CERAM, GOLD, e)
        greeble(-1, 1, s * .5, -.35, .12, .1, 24, e, [DARK, STEEL], .12)
        horn(e, [(-2.2, s * .5, -.1, .2), (-1.9, s * .95, -.05, .24), (-2.3, s * 1.3, 0, .16), (-2.95, s * 1.42, .05, .02)], CERAM, GOLD)
        turret(.1, s * .72, -.02, .24, e, STEEL, rot=s * .8, barrels=2)
        turret(.9, s * .62, -.02, .22, e, STEEL, rot=s * .6, barrels=2)
    shell([(-2.4, .5, .52, 0, .1), (-2.0, .64, .64, 0, .1), (-1.35, .62, .62, 0, .1)], 15, 165, CERAM, GOLD, e)
    loft([(-1.3, .24, .18, 0, .58), (-.6, .28, .22, 0, .6), (-.3, .16, .14, 0, .58)], STEEL, e, 16, 4)
    cyl(-.4, 2.3, .11, .085, 0, .58, DARK, e)
    for x in (0, .5, 1, 1.5):
        loft([(x, .15, .15, 0, .58), (x + .08, .15, .15, 0, .58)], STEEL, e, 16, 2)
    cyl(2.28, 2.36, .09, .07, 0, .58, CYAN, e)
    for y, z in ((0, .3), (-.42, -.05), (.42, -.05)):
        engine(-2.4, y, z, .27, e, CYANHOT, CYAN)


def escort(e):
    cyl(-1.1, .8, .42, .36, 0, 0, DARK, e)
    for x0, x1, r0, r1 in ((-1.1, -.35, .58, .7), (-.4, .35, .64, .68), (.3, .95, .62, .46)):
        shell([(x0, r0, r0 * .9, 0, 0), ((x0 + x1) / 2, (r0 + r1) / 2 + .05, ((r0 + r1) / 2 + .05) * .9, 0, 0), (x1, r1, r1 * .9, 0, 0)], 8, 172, CERAM, GOLD, e)
    for s in (-1, 1):
        greeble(-.7, .5, s * .5, -.1, .1, .12, 20, e, [DARK, STEEL], .12)
        horn(e, [(.45, s * .46, -.1, .26), (1.0, s * .6, -.1, .27), (1.6, s * .4, -.1, .14), (2.0, s * .18, -.1, .02)], CERAM, GOLD)
        turret(0, s * .72, -.12, .3, e, STEEL, rot=s * .5)
        engine(-1.15, s * .3, 0, .27, e, CYANHOT, CYAN)
    cyl(.9, 1.55, .1, .05, 0, -.05, CYANHOT, e)


# --- the field -----------------------------------------------------------------------------------------------------

def rock(x, y, z, r, seed):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=5, radius=r, location=(x, y, z))
    o = bpy.context.object
    off = Vector((seed * 13.7, seed * 3.1, seed * 7.7))
    for v in o.data.vertices:
        d = v.co.normalized()
        k = 1 + .42 * noise.noise(d * 1.3 + off) + .2 * noise.noise(d * 3 + off) + .07 * noise.noise(d * 9 + off)
        c = noise.cell(d * 2.2 + off)
        v.co = d * r * (k + .12 * c)
    o.data.materials.append(ROCK)
    o.scale = (1, rnd.uniform(.75, 1.05), rnd.uniform(.75, 1.0))


def rocks(x, y, n, r, seed):
    for i in range(n):
        a = rnd.uniform(0, 6.28); d = 0 if i == 0 else rnd.uniform(.8, 1.5) * r
        rock(x + d * math.cos(a), y + d * math.sin(a), rnd.uniform(-.4, .4), r * (1 if i == 0 else rnd.uniform(.2, .55)), seed + i)
    for i in range(7 if INK else 26):
        a = rnd.uniform(0, 6.28); d = rnd.uniform(1.0, 2.6) * r
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=rnd.uniform(.03, .11), location=(x + d * math.cos(a), y + d * math.sin(a), rnd.uniform(-.7, .7)))
        bpy.context.object.data.materials.append(ROCK)


def wreck(x, y, yaw):
    e = ship(x, y, yaw)
    e.rotation_euler = (.5, .1, math.radians(yaw))
    n, seg, v, f = 14, 34, [], []
    for j in range(n + 1):
        for i in range(seg):
            a = 2 * math.pi * i / seg
            xx = -2 + 4 * j / n
            if j in (0, n):
                xx += rnd.uniform(-.5, .5)
            v.append((xx, 1.15 * math.cos(a), 1.15 * math.sin(a)))
    for j in range(n):
        for i in range(seg):
            if noise.noise(Vector((j * .45, math.cos(i / seg * 6.28) * 1.6, math.sin(i / seg * 6.28) * 1.6))) > .06:
                continue
            k = (i + 1) % seg
            f.append((j * seg + i, j * seg + k, (j + 1) * seg + k, (j + 1) * seg + i))
    o = add('wreck', v, f, WRECK, False, e)
    s = o.modifiers.new('s', 'SOLIDIFY'); s.thickness = .09
    for j in range(0, n + 1, 2):
        xx = -2 + 4 * j / n; a0 = rnd.uniform(0, 6)
        tube([(xx, 1.08 * math.cos(a), 1.08 * math.sin(a)) for a in [a0 + i * math.pi / 16 for i in range(rnd.randint(14, 30))]], .045, DARK, e)
    for i in range(7):
        a = i * .9
        tube([(-2.2 + rnd.uniform(-.4, 1.5), .95 * math.cos(a), .95 * math.sin(a)), (2.2 + rnd.uniform(-1.6, .4), .95 * math.cos(a), .95 * math.sin(a))], .04, RUST, e)
    cyl(-1.9, 1.6, .3, .3, 0, 0, RUST, e)
    greeble(-1.6, 1.6, 0, 1.1, .5, .1, 24, e, [WRECK, RUST, DARK], .2)
    for i in range(30):
        box(rnd.uniform(-3.4, 3.4), rnd.uniform(-2, 2), rnd.uniform(-1.2, 1.2), rnd.uniform(.08, .4), rnd.uniform(.05, .3), .04, rnd.choice([WRECK, RUST]), e, rnd.uniform(0, 3))


FLOOR = -1.25


def ring(x, y, r, m, w=.02, a0=0, a1=360):
    pts = [(x + r * math.cos(math.radians(a)), y + r * math.sin(math.radians(a)), FLOOR) for a in [a0 + (a1 - a0) * i / 96 for i in range(97)]]
    tube(pts if a1 - a0 < 360 else pts[:-1], w, m, None, a1 - a0 >= 360)


def dash(a, b, m, w=.025):
    a, b = Vector(a), Vector(b); n = int((b - a).length / .5)
    for i in range(n):
        tube([a.lerp(b, i / n), a.lerp(b, (i + .55) / n)], w, m)


def base(e, r, m, shields=3):
    x, y = e.location[0], e.location[1]
    ring(x, y, r, m, .035)
    for q in range(4):
        for k in range(shields):
            c = math.degrees(e.rotation_euler[2]) + q * 90
            ring(x, y, r + .25 + k * .16, HOLO, .022, c - 36, c + 36)
    tube([(x, y, FLOOR), (x, y, -.7)], .012, m)


def grid():
    for i in range(-12, 13):
        tube([(i * 4, -46, FLOOR - .05), (i * 4, 46, FLOOR - .05)], .01, HOLODIM)
        tube([(-48, i * 4, FLOOR - .05), (48, i * 4, FLOOR - .05)], .01, HOLODIM)
    for r in (5, 10, 15, 20, 26):
        ring(0, 0, r, HOLODIM, .016)


grid()
SHIPS = [(trimaran, (True, False), -8.6, 1.4, 6, 1.0, 3.0, GREEN), (trimaran, (False, True), -13.4, -2.2, 0, .84, 2.6, GREEN),
         (trimaran, (False, True), -7.0, -6.6, 24, .84, 2.6, GREEN), (skiff, (), -3.6, 7.4, -14, 1.1, 1.8, GREEN),
         (battleship, (), 7.6, 1.6, 184, 1.1, 4.0, RED), (cruiser, (), 10.6, -5.6, 160, 1.0, 2.6, RED),
         (escort, (), 3.4, -5.6, 172, .85, 1.7, RED), (escort, (), 6.0, 8.6, 200, .85, 1.7, RED), (escort, (), 14.6, 5.6, 188, .85, 1.7, RED)]
objs = []
for fn, a, x, y, yaw, sc, r, m in SHIPS:
    e = ship(x, y, yaw, sc)
    fn(e, *a)
    base(e, r * .72, m, 3 if r > 2 else 2)
    objs.append(e)
for spec in [a[3:] for a in args if a.startswith('gen')]:      # gen<ship>=<dressed.blend>: a generated model instead of the code-built one
    i_, path = spec.split('=')
    e = objs[int(i_)]
    for o in list(e.children_recursive):
        bpy.data.objects.remove(o)
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = [n for n in src.objects if n.startswith('gen_')]
    table = {'navy': NAVY, 'ivory': IVORY, 'copper': COPPER, 'dark': DARK, 'ceramic': CERAM, 'gold': GOLD, 'steel': STEEL, 'amber': AMBER, 'window': WINDOW, 'cyan': CYANHOT}
    for o in dst.objects:
        scene.collection.objects.link(o); o.parent = e
        o.data.materials.clear(); o.data.materials.append(table[o.name.split('.')[0][4:]])
if 'fleets' in args:
    import os
    exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'mock3d_fleets.py')).read())
for spec in [a[4:] for a in args if a.startswith('glb=')]:      # glb=<ship>:<file>@<bow><top>: a bought or generated model instead, e.g. @-x-y; Rodin does not always face the same way
    import numpy as np
    from mathutils import Matrix
    i_, path = spec.split(':', 1)
    path, ax_ = path.split('@')
    unit = lambda t_: Vector([(1 if t_[0] == '+' else -1) * (c == t_[1]) for c in 'xyz'])
    bow, top_ = unit(ax_[:2]), unit(ax_[2:])
    e = objs[int(i_)]
    for o in list(e.children_recursive):
        bpy.data.objects.remove(o)
    had = set(scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    o = [x for x in scene.objects if x not in had and x.type == 'MESH'][0]
    mw = o.matrix_world.copy(); o.parent = None
    o.data.transform(mw)
    o.data.transform(Matrix((bow, top_.cross(bow), top_)).to_4x4())
    co_ = np.array([tuple(v.co) for v in o.data.vertices])
    lance = 'level' in args
    f_ = co_[co_[:, 0] > co_[:, 0].max() - .55 * np.ptp(co_[:, 0])]            # level it by its lance
    for ax, sg in ((2, 1), (1, -1)) if lance else ():
        o.data.transform(Matrix.Rotation(sg * math.atan(np.polyfit(f_[:, 0], f_[:, ax], 1)[0]), 4, 'Y' if ax == 2 else 'Z'))
    co_ = np.array([tuple(v.co) for v in o.data.vertices]); lo_, hi_ = co_.min(0), co_.max(0)
    o.data.transform(Matrix.Scale((9.6 if lance else 7.8) / (hi_[0] - lo_[0]), 4) @ Matrix.Translation(-Vector((lo_ + hi_) / 2)))
    o.matrix_world = Matrix.Identity(4); o.rotation_mode = 'XYZ'; o.location = (0, 0, 0); o.rotation_euler = (0, 0, 0); o.scale = (1, 1, 1); o.parent = e
    print('GLB', path, len(o.data.polygons))
if 'cho' in args:
    for o in list(objs[4].children_recursive):
        bpy.data.objects.remove(o)
    kit_chorus(objs[4])
if 'kit' in args:
    for o in list(objs[0].children_recursive):
        bpy.data.objects.remove(o)
    kit_concord(objs[0])
rocks(-.4, -2.4, 4, 1.25, 1); rocks(-10.6, 9.4, 4, 1.5, 9); rocks(12.6, 11.6, 4, 1.5, 21); rocks(-3.2, -11.0, 4, 1.2, 33); rocks(17.6, -1.4, 3, 1.2, 41); rocks(-17.5, 5, 3, 1.2, 52)
wreck(.6, 11.0, 28); wreck(6.4, -10.6, 150)
# planned course, declared fire
dash((-6.4, 1.7, FLOOR), (-3.0, 2.6, FLOOR), GREEN); ring(-2.6, 2.7, 2, GREEN, .02)
dash((-5.4, -6.0, FLOOR), (-2.6, -5.2, FLOOR), GREEN); ring(-2.3, -5.1, 1.7, GREEN, .02)
# the lance strikes the flagship's shield
src, hit = Vector((2.6, .9, 0)), Vector((-5.15, 1.85, .1))
bpy.context.view_layer.update()
src = objs[4].matrix_world @ Vector((4.0, 0, 0))
tube([src, hit], .07, CYANHOT); tube([src, hit], .02, mat('white', '#ffffff', emit=10))
sh = bpy.data.materials.new('shield'); sh.use_nodes = True
n, l = sh.node_tree.nodes, sh.node_tree.links
em = n.new('ShaderNodeEmission'); em.inputs[0].default_value = rgb('#58d8ff'); em.inputs[1].default_value = .55
tr = n.new('ShaderNodeBsdfTransparent'); lw = n.new('ShaderNodeLayerWeight'); lw.inputs[0].default_value = .12
mx = n.new('ShaderNodeMixShader'); l.new(lw.outputs['Facing'], mx.inputs[0]); l.new(tr.outputs[0], mx.inputs[1]); l.new(em.outputs[0], mx.inputs[2])
l.new(mx.outputs[0], n['Material Output'].inputs[0])
bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=1, location=objs[0].location)
b = bpy.context.object; b.scale = (3.5, 2.35, 1.25); b.rotation_euler = objs[0].rotation_euler; b.data.materials.append(sh)
for p in b.data.polygons:
    p.use_smooth = True
for i in range(46):
    d = Vector((rnd.uniform(.1, 1), rnd.uniform(-1, 1), rnd.uniform(-.6, 1))).normalized() * rnd.uniform(.2, 1.3)
    tube([hit + d * .5, hit + d], .016, CYANHOT)
# a broadside going back, and a hit on the escort
for i in range(3):
    s = objs[2].matrix_world @ Vector((1.8 + i * .9, 0, .4)); t = objs[6].matrix_world @ Vector((1.2, 0, 0))
    tube([s.lerp(t, .1 + .26 * i), s.lerp(t, .22 + .26 * i)], .035, FLAME)
t = objs[6].matrix_world @ Vector((1.1, .1, .1))
for i in range(70):
    d = Vector((rnd.uniform(-1, .6), rnd.uniform(-1, 1), rnd.uniform(-.4, 1))).normalized() * rnd.uniform(.3, 1.4)
    tube([t + d * .4, t + d], .02, FLAME if i % 3 else AMBER)
bpy.ops.mesh.primitive_uv_sphere_add(radius=.3, location=t); bpy.context.object.data.materials.append(mat('flash', '#ffdca0', emit=4))


def light(loc, energy, col, kind='POINT', size=.5):
    d = bpy.data.lights.new('l', kind); d.energy = energy; d.color = rgb(col)[:3]
    if kind == 'POINT':
        d.shadow_soft_size = size
    o = bpy.data.objects.new('l', d); scene.collection.objects.link(o); o.location = loc
    return o


light(hit, 500, '#58d8ff'); light(t, 600, '#ff9a40')
sun = light((0, 0, 20), 3.1, '#fff2e2', 'SUN'); sun.data.angle = .02; sun.rotation_euler = (math.radians(52), 0, math.radians(62))
fill = light((0, 0, 20), 1.5, '#6fb4ff', 'SUN'); fill.rotation_euler = (math.radians(-62), 0, math.radians(-150))
# world: dark nebula and stars
w = bpy.data.worlds.new('w'); scene.world = w; w.use_nodes = True
n, l = w.node_tree.nodes, w.node_tree.links
bg = n['Background']; tc = n.new('ShaderNodeTexCoord')
nz = n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 3.2; nz.inputs['Detail'].default_value = 10; l.new(tc.outputs['Generated'], nz.inputs['Vector'])
r = n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = .42; r.color_ramp.elements[0].color = (.0015, .004, .008, 1)
r.color_ramp.elements[1].position = .75; r.color_ramp.elements[1].color = (.02, .06, .085, 1)
l.new(nz.outputs[0], r.inputs[0])
st = n.new('ShaderNodeTexNoise'); st.inputs['Scale'].default_value = 420; l.new(tc.outputs['Generated'], st.inputs['Vector'])
sr = n.new('ShaderNodeValToRGB'); sr.color_ramp.elements[0].position = .74; sr.color_ramp.elements[1].position = .8; l.new(st.outputs[0], sr.inputs[0])
ad = n.new('ShaderNodeMixRGB'); ad.blend_type = 'ADD'; ad.inputs[0].default_value = 1; l.new(r.outputs[0], ad.inputs[1]); l.new(sr.outputs[0], ad.inputs[2])
l.new(ad.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 1

# camera
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); scene.collection.objects.link(co); scene.camera = co
if CLOSE:
    tgt, pos, cam.lens = Vector((3.4, .6, 0)), Vector((-9, -15, 7.5)), 48
    cam.dof.use_dof = True; cam.dof.focus_distance = (Vector((4, .5, 0)) - pos).length; cam.dof.aperture_fstop = .35
else:
    tgt, pos, cam.lens = Vector((0, .2, 0)), Vector((9.5, -35, 31)), 46
co.location = pos; co.rotation_euler = (tgt - pos).to_track_quat('-Z', 'Y').to_euler()

scene.render.engine = 'CYCLES'
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons['cycles'].preferences
    pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices:
        d.use = d.type != 'CPU'
    scene.cycles.device = 'GPU'
except Exception as ex:
    print('cpu', ex)
scene.view_settings.view_transform = 'Standard'
scene.view_settings.exposure = -.05
scene.render.resolution_x, scene.render.resolution_y = 1920, 1080
scene.render.image_settings.file_format = 'PNG'


def ink_layers(folder, names):
    """Flat layers, the same a real-time renderer would draw: colour, light, normals, part ids, hatching, glow, holo lines."""
    import os, colorsys
    os.makedirs(folder, exist_ok=True)
    mats = [m for m in bpy.data.materials if m.use_nodes]
    holo = {'holo', 'holodim', 'red', 'green'}
    rr = random.Random(3)
    roots = {}
    for o in scene.objects:
        if o.type not in ('MESH', 'CURVE') or not o.data.materials:
            continue
        top = o
        while top.parent:
            top = top.parent
        k = roots.setdefault(top.name, len(roots) % 60 + 1)
        o.color = (rr.uniform(.1, 1), rr.uniform(.1, 1), k / 61, 1)
        o.pass_index = 2 if o.data.materials[0].name in holo else 3 if o.data.materials[0].name == 'shield' else 1
    outs = {}
    for m in mats:
        n, l = m.node_tree.nodes, m.node_tree.links
        e = n.new('ShaderNodeEmission'); outs[m.name] = e
        out = n['Material Output']
        l.new(e.outputs[0], out.inputs[0])
    w.node_tree.nodes['Background'].inputs[1].default_value = 0
    for k in list(w.node_tree.links):
        if k.to_node.name == 'Background':
            w.node_tree.links.remove(k)
    w.node_tree.nodes['Background'].inputs[0].default_value = (0, 0, 0, 1)
    scene.cycles.use_denoising = False
    scene.render.dither_intensity = 0
    scene.view_settings.exposure = 0

    def link(m, sock):
        for k in list(outs[m.name].inputs[0].links):
            m.node_tree.links.remove(k)
        if isinstance(sock, tuple):
            outs[m.name].inputs[0].default_value = sock
        else:
            m.node_tree.links.new(sock, outs[m.name].inputs[0])

    def show(kinds):
        for o in scene.objects:
            if o.type in ('MESH', 'CURVE') and o.data.materials:
                o.hide_render = o.pass_index not in kinds

    cache = {}

    def node(m, what):
        if (m.name, what) in cache:
            return cache[m.name, what]
        n, l = m.node_tree.nodes, m.node_tree.links
        if what == 'id':
            s = n.new('ShaderNodeObjectInfo').outputs['Color']
        elif what == 'normal':
            g = n.new('ShaderNodeNewGeometry'); v = n.new('ShaderNodeVectorTransform'); v.vector_type = 'NORMAL'; v.convert_from = 'WORLD'; v.convert_to = 'CAMERA'
            l.new(g.outputs['Normal'], v.inputs[0])
            a = n.new('ShaderNodeVectorMath'); a.operation = 'MULTIPLY_ADD'; a.inputs[1].default_value = (.5, .5, .5); a.inputs[2].default_value = (.5, .5, .5)
            l.new(v.outputs[0], a.inputs[0]); s = a.outputs[0]
        elif what == 'hatch':
            t = n.new('ShaderNodeTexCoord'); nz = n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 1.6
            l.new(t.outputs['Object'], nz.inputs['Vector'])
            chans = []
            for d, f in (((1, .45, .8), 4.6), ((.75, -.6, -.9), 4.6)):
                dot = n.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'; dot.inputs[1].default_value = d; l.new(t.outputs['Object'], dot.inputs[0])
                ad = n.new('ShaderNodeMath'); ad.operation = 'MULTIPLY_ADD'; ad.inputs[1].default_value = .45; l.new(nz.outputs[0], ad.inputs[0]); l.new(dot.outputs['Value'], ad.inputs[2])
                mu = n.new('ShaderNodeMath'); mu.operation = 'MULTIPLY'; mu.inputs[1].default_value = f; l.new(ad.outputs[0], mu.inputs[0])
                pp = n.new('ShaderNodeMath'); pp.operation = 'PINGPONG'; pp.inputs[1].default_value = .5; l.new(mu.outputs[0], pp.inputs[0])
                db = n.new('ShaderNodeMath'); db.operation = 'MULTIPLY'; db.inputs[1].default_value = 2; l.new(pp.outputs[0], db.inputs[0])
                chans.append(db.outputs[0])
            c = n.new('ShaderNodeCombineColor'); l.new(chans[0], c.inputs[0]); l.new(chans[1], c.inputs[1]); l.new(nz.outputs[0], c.inputs[2]); s = c.outputs[0]
        elif what == 'fresnel':
            s = n.new('ShaderNodeLayerWeight').outputs['Facing']
        cache[m.name, what] = s
        return s

    def render(name, samples, view='Raw', width=.01):
        scene.view_settings.view_transform = view
        scene.cycles.samples = samples
        scene.cycles.filter_width = width
        scene.render.filepath = os.path.join(folder, name + '.png')
        bpy.ops.render.render(write_still=True)

    def all_layers(tag=''):
        show({1})
        for m in mats:
            c = rgb(EMIT[m.name]) if m.name in EMIT else None
            link(m, c or ALBEDO.get(m.name, (0, 0, 0, 1)))
        render('albedo' + tag, 8, 'Standard', .8)
        for m in mats:
            link(m, (1.0 if m.name in EMIT else 0.0, GLOSS.get(m.name, 0), 1 if m.name not in EMIT else 0.0, 1))
        render('mask' + tag, 4, 'Raw', .8)
        for m in mats:
            link(m, node(m, 'id'))
        render('id' + tag, 1)
        for m in mats:
            link(m, node(m, 'normal'))
        render('normal' + tag, 1)
        for m in mats:
            link(m, node(m, 'hatch'))
        render('hatch' + tag, 4, 'Raw', .8)
        # light on clay
        fill.hide_render = True
        bs = []
        for m in mats:
            n, l = m.node_tree.nodes, m.node_tree.links
            b = n.get('clay') or n.new('ShaderNodeBsdfDiffuse'); b.name = 'clay'; b.inputs[0].default_value = (.8, .8, .8, 1)
            if m.name not in EMIT:
                l.new(b.outputs[0], n['Material Output'].inputs[0])
            else:
                link(m, (0, 0, 0, 1))
        w.node_tree.nodes['Background'].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .22
        render('light' + tag, 48, 'Raw', .8)
        w.node_tree.nodes['Background'].inputs[1].default_value = 0
        for m in mats:
            m.node_tree.links.new(outs[m.name].outputs[0], m.node_tree.nodes['Material Output'].inputs[0])

    if TURN:
        me = objs[PIX[0] if PIX else 4]
        hull = {o.name for o in me.children_recursive}
        for o in list(scene.objects):
            if o.type in ('MESH', 'CURVE') and o.name not in hull:
                o.pass_index = 9
        me.location = (0, 0, 0); me.scale = (1, 1, 1)
        n_ = 16 if PIX else 24
        for i in range(n_):
            me.rotation_euler = (0, 0, math.radians(i * 22.5 if PIX else 184 + i * 15))
            all_layers('_%02d' % i)
        return
    all_layers()
    if 'hololess' not in args:
        show({1, 2})
        for m in mats:
            link(m, rgb(EMIT[m.name]) if m.name in holo else (0, 0, 0, 1))
        render('holo', 8, 'Standard', .8)
        show({1, 3})
        for m in mats:
            link(m, node(m, 'fresnel') if m.name == 'shield' else (0, 0, 0, 1))
        render('shield', 4, 'Raw', .8)


def export(folder):
    """One FBX per ship for Unity: hull and turrets. Vertex colour is the flat colour with the part number in alpha; the UV
    holds the material kind (0 matte, 1 plated, 2 ceramic, 3 metal, 4 glow) and baked contact shading."""
    import os
    from mathutils import Matrix
    from mathutils.bvhtree import BVHTree
    os.makedirs(folder, exist_ok=True)
    rr = random.Random(5)
    names = {0: 'con_flagship', 1: 'con_frigate', 3: 'con_skiff', 4: 'asc_battleship', 5: 'asc_cruiser', 6: 'asc_escort'}
    todo = [(names[i], objs[i]) for i in names]
    stones = [o for o in scene.objects if o.type == 'MESH' and o.parent is None and o.data.materials and o.data.materials[0].name == 'rock' and len(o.data.vertices) > 2000]
    todo += [('rock_%d' % i, o) for i, o in enumerate(stones[:3])]
    todo += [('wreck', [o for o in scene.objects if o.type == 'EMPTY' and o.name.startswith('ship') and o not in objs][0])]
    for name, root in todo:
        root.location = (0, 0, 0); root.rotation_euler = (0, 0, 0); root.scale = (1, 1, 1)
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        groups = {}
        for o in ([root] if root.type == 'MESH' else root.children_recursive):
            if o.type not in ('MESH', 'CURVE'):
                continue
            key = o.parent if o.parent and o.parent.name.startswith('tur') else root
            groups.setdefault(key, []).append(o)
        made, all_v, all_f = [], [], []
        raw = {}
        for key, parts in groups.items():
            inv = key.matrix_world.inverted()
            v, f, nrm, col, kind = [], [], [], [], []
            for o in parts:
                ev = o.evaluated_get(dg); me = ev.to_mesh(); M = inv @ ev.matrix_world; N = M.to_3x3().inverted().transposed()
                base = len(v); pid = rr.uniform(.12, 1)
                v += [M @ x.co for x in me.vertices]
                cn = me.corner_normals
                for poly in me.polygons:
                    mt = me.materials[min(poly.material_index, len(me.materials) - 1)].name
                    c, k = COLS[mt]
                    f.append([base + i for i in poly.vertices])
                    for li in poly.loop_indices:
                        nrm.append((N @ cn[li].vector).normalized()); col.append((*rgb(c)[:3], pid if mt not in ('gold',) or len(me.materials) < 2 else min(1, pid * .5 + .06))); kind.append(k)
                ev.to_mesh_clear()
            raw[key] = (v, f, nrm, col, kind)
            off = len(all_v); Mk = key.matrix_world
            all_v += [Mk @ x for x in v]; all_f += [[off + i for i in q] for q in f]
        bvh = BVHTree.FromPolygons(all_v, all_f)
        dirs = []
        for i in range(14):
            z = 1 - (i + .5) / 14; a = i * 2.399963
            q = math.sqrt(1 - z * z); dirs.append(Vector((q * math.cos(a), q * math.sin(a), z)))
        tris = 0
        for key, (v, f, nrm, col, kind) in raw.items():
            me = bpy.data.meshes.new(name if key is root else 'turret')
            me.from_pydata(v, [], f)
            for q in me.polygons:
                q.use_smooth = True
            vc = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER'); uv = me.uv_layers.new(name='UVMap')
            Mk = key.matrix_world; R = Mk.to_3x3()
            ao = {}
            li = 0
            for q in f:
                for vi in q:
                    vc.data[li].color = col[li]
                    k2 = (vi, round(nrm[li].x, 1), round(nrm[li].y, 1), round(nrm[li].z, 1))
                    if k2 not in ao:
                        nw = (R @ nrm[li]).normalized(); pw = Mk @ v[vi] + nw * .012; rot = Vector((0, 0, 1)).rotation_difference(nw)
                        ao[k2] = 1 - sum(1 for d in dirs if bvh.ray_cast(pw, rot @ d, .55)[0] is not None) / len(dirs)
                    uv.data[li].uv = (kind[li] / 8 + .03, ao[k2])
                    li += 1
                tris += len(q) - 2
            me.normals_split_custom_set([tuple(x) for x in nrm])
            ob = bpy.data.objects.new(name if key is root else 'turret', me); scene.collection.objects.link(ob)
            ob.matrix_world = key.matrix_world.copy()
            made.append((ob, key))
        hullob = [o for o, k in made if k is root][0]
        for o, k in made:
            if k is not root:
                o.parent = hullob
        bpy.ops.object.select_all(action='DESELECT')
        for o, k in made:
            o.select_set(True)
        bpy.context.view_layer.objects.active = hullob
        bpy.ops.export_scene.fbx(filepath=os.path.join(folder, name + '.fbx'), use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False,
                                 bake_anim=False, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_custom_props=False)
        print('EXPORT', name, 'tris', tris, 'turrets', len(made) - 1)


PORTRAIT = [int(a[8:]) for a in args if a.startswith('portrait') and a[8:]]
if PORTRAIT:                                                        # 'portrait'<ship>: one ship, lit for a picture
    keep = {o.name for o in objs[PORTRAIT[0]].children_recursive}
    for o in scene.objects:
        if o.type in ('MESH', 'CURVE') and o.name not in keep:
            o.hide_render = True
        if o.type == 'LIGHT' and o.data.type == 'POINT':
            o.hide_render = True
    e = objs[PORTRAIT[0]]; e.location = (0, 0, 0); e.rotation_euler = (0, 0, math.radians(200 if PORTRAIT[0] > 3 else -22))
    k = 1.35 if PORTRAIT[0] > 3 else 1.0
    co.location = Vector((-2.5 if PORTRAIT[0] > 3 else 4.5, -11.5, 4.6)) * k; co.rotation_euler = (Vector((0, 0, -.1)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    cam.dof.use_dof = False; cam.lens = 52
    sun.data.energy = 3.6; sun.rotation_euler = (math.radians(38), math.radians(-28), 0); fill.data.energy = 3.2; fill.rotation_euler = (math.radians(-70), math.radians(25), 0)
    scene.view_settings.view_transform = 'AgX'; scene.view_settings.look = 'AgX - Medium High Contrast'
if PORTRAIT and 'fleets' in args:
    q_ = PORTRAIT[0]
    e.scale = (1, 1, 1)
    e.rotation_euler = (0, 0, math.radians({0: -28, 4: 212, 5: 205}.get(q_, 200)))
    if 'fork' in args and q_ == 5:
        e.rotation_euler = (0, 0, math.radians(-38))
    k = {0: .95, 4: 1.12, 5: .95}.get(q_, 1)
    e.location = -(e.rotation_euler.to_matrix() @ Vector(({0: .5, 4: .9, 5: 0}.get(q_, 0), 0, 0)))
    co.location = (Vector((1.8, -16.2, 11.8)) if 'fork' in args and q_ == 5 else Vector((1.5, -12.5, 5.6))) * k; co.rotation_euler = (Vector((0, 0, -.1)) - co.location).to_track_quat('-Z', 'Y').to_euler()
if any(a.startswith('unity=') for a in args):
    exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'mock3d_unity.py')).read())
elif EXPORT:
    export(OUT)
elif INK:
    cam.dof.use_dof = False
    scene.render.resolution_x, scene.render.resolution_y = (1440, 1080) if TURN else (2880, 1620)
    if TURN:
        co.location = (2.6, -13, 11.5); co.rotation_euler = (Vector((0, 0, 0)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    if PIX:
        # the field's own view: straight on, thirty degrees down, no perspective
        scene.render.resolution_x = scene.render.resolution_y = 1360
        cam.type = 'ORTHO'; cam.ortho_scale = 10.4
        co.location = (0, -30 * math.cos(math.radians(35)), 30 * math.sin(math.radians(35))); co.rotation_euler = (Vector((0, 0, 0)) - co.location).to_track_quat('-Z', 'Y').to_euler()
    scene.cycles.max_bounces = 3
    scene.render.use_persistent_data = True
    ink_layers(OUT, None)
else:
    scene.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
print('DONE', len(bpy.data.objects))
