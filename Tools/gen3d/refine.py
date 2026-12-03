"""A downloaded ship -> a game model in our colours.

blender --background --factory-startup --python Tools/gen3d/refine.py -- <crescent|drum|fork> <in.glb> <out folder>

Repaints it (by colour, then by shape), marks what glows, cuts out what turns, thins it and bakes the lost detail. Writes
<name>.fbx, <name>_low.fbx, <name>_a.png (paint), <name>_m.png (metal, contact shading, glow, smoothness) and <name>_n.png (normals).
UV0 is where the paint is; UV1 is (material kind / 8, 1); vertex colour alpha is the part number the ink lines use.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

KIND, SRC, OUT = sys.argv[sys.argv.index('--') + 1:][:3]
CFG = {'crescent': dict(bow='-x', top='-y', length=9.6, faces=60000, low=20000), 'drum': dict(bow='-y', top='+z', length=7.8, faces=90000, low=30000),
       'fork': dict(bow='-y', top='+z', length=9.2, faces=30000, low=0)}[KIND]
NAME = 'fine_' + KIND
TEX = 2048
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=SRC)
o = [x for x in sc.objects if x.type == 'MESH'][0]
unit = lambda t: Vector([(1 if t[0] == '+' else -1) * (c == t[1]) for c in 'xyz'])
b, t = unit(CFG['bow']), unit(CFG['top'])
mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = Matrix.Identity(4)
o.data.transform(mw); o.data.transform(Matrix((b, t.cross(b), t)).to_4x4())


def verts():
    a = np.empty(len(o.data.vertices) * 3); o.data.vertices.foreach_get('co', a); return a.reshape(-1, 3)


if KIND == 'crescent':                       # level it by its lance
    for ax, sg in ((2, 1), (1, -1)):
        c = verts(); f = c[c[:, 0] > c[:, 0].max() - .55 * np.ptp(c[:, 0])]
        o.data.transform(Matrix.Rotation(sg * math.atan(np.polyfit(f[:, 0], f[:, ax], 1)[0]), 4, 'Y' if ax == 2 else 'Z'))
c = verts(); lo, hi = c.min(0), c.max(0)
o.data.transform(Matrix.Scale(CFG['length'] / (hi[0] - lo[0]), 4) @ Matrix.Translation(-Vector((lo + hi) / 2)))

if KIND == 'fork':                           # keep the good half, true up its prongs; it is mirrored at the end
    CY, CZ0 = .04, .19
    c = verts(); c[:, 1] -= CY; c[:, 2] -= CZ0; o.data.vertices.foreach_set('co', c.ravel()); o.data.update()
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, 1, 0), clear_inner=True)
    for v in bm.verts:
        if abs(v.co.y) < 1e-4:
            v.co.y = 0
    bm.to_mesh(o.data); bm.free()
    c = verts(); new = c.copy()
    x = c[:, 0]
    grid = np.arange(-2.6, 4.75, .05)

    def run(a, k, f):
        return np.array([f(a[max(0, i - k):i + k + 1]) for i in range(len(a))])

    for lo, hi, (y0, y1), (z0, z1) in ((.0, .42, (0, .19), (-.34, .36)), (.42, 1.24, (.63, 1.01), (-.34, .36)), (1.24, 3.0, (1.54, 2.10), (-.42, .42))):
        on = (x > -2.6) & (c[:, 1] >= lo - 1e-6) & (c[:, 1] < hi)
        q = c[on]
        st = []
        for g in grid:
            t_ = q[np.abs(q[:, 0] - g) < .06]
            st.append((t_[:, 1].min(), t_[:, 1].max(), t_[:, 2].min(), t_[:, 2].max()) if len(t_) > 6 else (np.nan,) * 4)
        st = np.array(st)
        for k in range(4):                    # fill the empty slices
            ok = ~np.isnan(st[:, k]); st[:, k] = np.interp(grid, grid[ok], st[ok, k])
        a0, a1 = run(st[:, 0], 6, np.min), run(st[:, 1], 6, np.max)
        b0, b1 = run(st[:, 2], 1, np.min), run(st[:, 3], 8, np.max)
        if lo == 0:
            a0[:] = 0
        # no widening where the prong meets the stern
        A0, A1, B0_, B1_ = (np.interp(q[:, 0], grid, v_) for v_ in (a0, a1, b0, b1))
        yy = y0 + (q[:, 1] - A0) / np.maximum(A1 - A0, .05) * (y1 - y0)
        zz = z0 + (q[:, 2] - B0_) / np.maximum(B1_ - B0_, .05) * (z1 - z0)
        i_ = np.where(np.abs(np.diff(b0)) > .06)[0]      # Rodin's step underneath: flat right through it
        for g_ in i_[grid[i_] > -1.8]:
            near = np.abs(q[:, 0] - grid[g_] - .025) < .16
            level = max(b0[max(0, g_ - 3):g_ + 5])
            zz[near & (q[:, 2] < level + .03)] = z0
        e_ = np.clip((q[:, 0] + 2.5) / .7, 0, 1); e_ = e_ * e_ * (3 - 2 * e_)
        new[on, 1] = q[:, 1] * (1 - e_) + yy * e_
        new[on, 2] = q[:, 2] * (1 - e_) + zz * e_
        tip = q[:, 0].max()
        # every prong ends on one line, outer pair and inner three
        ends = 4.45
        s_ = np.clip((q[:, 0] - 2.0) / (tip - 2.0), 0, 1)
        new[on, 0] = q[:, 0] + (ends - tip) * s_
    o.data.vertices.foreach_set('co', new.ravel()); o.data.update()

# --- paint -----------------------------------------------------------------------------------------------------------
src = {}
for im in bpy.data.images:
    if im.size[0]:
        a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a)
        src['n' if 'normal' in im.name else 'm' if 'rough' in im.name else 'd'] = (a.reshape(im.size[1], im.size[0], 4), im)
px = src['d'][0][..., :3].copy()
hexc = lambda h: np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
V = px.max(-1); mn = px.min(-1); S = (V - mn) / np.maximum(V, 1e-4); d_ = np.maximum(V - mn, 1e-5)
r_, g_, b_ = px[..., 0], px[..., 1], px[..., 2]
H = np.where(V == r_, ((g_ - b_) / d_) % 6, np.where(V == g_, (b_ - r_) / d_ + 2, (r_ - g_) / d_ + 4)) * 60


def ease(x, a, b):
    q = np.clip((x - a) / (b - a), 0, 1); return q * q * (3 - 2 * q)


def tone(col, k):
    """The colour at brightness k (1 is the colour itself), shading to a cold dark and up to pale."""
    k = k[..., None]; col = hexc(col)
    return np.clip(np.where(k < 1, col * k, col + (1 - col) * np.clip(k - 1, 0, 1) * .45), 0, 1)


L_ = px @ np.array([.3, .55, .15])
if KIND == 'crescent':
    white = ease(L_, .34, .62) * (1 - ease(S, .25, .45))
    gold = ease(S, .16, .30) * (np.abs(H - 44) < 24) * ease(V, .22, .4)
    glow = ((np.abs(H - 188) < 24) & (S > .35) & (V > .35)).astype(float)
    med = np.median(L_[(L_ < .3) & (L_ > .01)])
    mach = tone('#525b68', np.clip((L_ / med) ** 1.25, .25, 2.2) * .9)
    out = mach * (1 - white[..., None]) + tone('#e9edf3', np.clip(L_ / .93, .55, 1.0)) * white[..., None]
    out = out * (1 - gold[..., None]) + tone('#c8963a', np.clip(V / .78, .45, 1.25)) * gold[..., None]
    out = out * (1 - glow[..., None]) + hexc('#5fe0ff') * glow[..., None]
    plain = out
    metal = np.clip(.55 * (1 - white) + .55 * gold, 0, .8); smooth = .46 * (1 - white) + .72 * white
    ident = np.where(white > .5, .35, np.where(gold > .5, .8, .6))
elif KIND == 'fork':
    glow = np.zeros_like(V)
    med = np.median(L_[(L_ > .06)])
    k = np.clip((L_ / med) ** 1.35, .18, 2.6)
    white = np.zeros_like(V)
    out = plain = tone('#382e54', k * .95)
    metal = np.full_like(V, .12); smooth = np.clip(.34 + .10 * (k - 1), .25, .5)
    ident = np.full_like(V, .5)
else:
    glow = ((np.abs(H - 44) < 16) & (S > .62) & (V > .60)).astype(float)
    copper = ease(S, .34, .50) * (np.abs(H - 24) < 18) * (1 - glow)
    ivory = ease(V, .46, .62) * (1 - ease(S, .46, .6)) * (1 - copper) * (1 - glow)
    blue = ease(S, .16, .34) * (np.abs(H - 218) < 34)
    med = np.median(V[(ivory < .2) & (copper < .2) & (V > .04)])
    k = np.clip((V / med) ** 1.15, .22, 2.4)
    rest = tone('#434a57', k * .9) * (1 - blue[..., None]) + tone('#253a66', k * .98) * blue[..., None]
    plain = rest * (1 - copper[..., None]) + tone('#bb7238', np.clip(V / .48, .3, 1.5)) * copper[..., None]
    plain = plain * (1 - glow[..., None]) + hexc('#ffb452') * glow[..., None]
    out = plain * (1 - ivory[..., None]) + tone('#e8dcc0', np.clip(V / .78, .4, 1.1)) * ivory[..., None]
    plain = plain * (1 - ivory[..., None]) + tone('#253a66', np.clip(V / .8, .5, 1.1)) * ivory[..., None]
    metal = np.clip(.45 * (1 - blue) * (1 - ivory) + .4 * copper, 0, .7); smooth = .38 + .12 * copper
    ident = np.where(ivory > .5, .30, np.where(copper > .5, .85, np.where(blue > .5, .45, .65)))


def image(name, rgb, srgb):
    im = bpy.data.images.new(name, rgb.shape[1], rgb.shape[0], alpha=False, float_buffer=True); im.colorspace_settings.name = 'Non-Color'
    lin = np.where(rgb <= .04045, rgb / 12.92, ((rgb + .055) / 1.055) ** 2.4) if srgb else rgb
    im.pixels.foreach_set(np.concatenate([lin, np.ones((*rgb.shape[:2], 1))], -1).astype(np.float32).ravel()); im.update()
    return im


PAINT, PLAIN = image('paint', out, True), image('plain', plain, True)
MASK = image('maskim', np.stack([metal, glow, smooth], -1), False)
machine = 1 - (ivory if KIND == 'drum' else white)
MACH = image('mach', np.stack([machine * (1 - glow)] * 3, -1), False)
m = bpy.data.materials.new('hi'); m.use_nodes = True
n, l = m.node_tree.nodes, m.node_tree.links
p = n['Principled BSDF']


def tex(im):
    q = n.new('ShaderNodeTexImage'); q.image = im; q.interpolation = 'Linear'; return q.outputs[0]


def M(op, a, b=None):
    q = n.new('ShaderNodeMath'); q.operation = op
    for i, v in enumerate((a, b)):
        if isinstance(v, (int, float)):
            q.inputs[i].default_value = v
        elif v is not None:
            l.new(v, q.inputs[i])
    return q.outputs[0]


def mix(f, a, b, mode='MIX'):
    q = n.new('ShaderNodeMixRGB'); q.blend_type = mode
    for i, v in enumerate((f, a, b)):
        if isinstance(v, (int, float)):
            q.inputs[i].default_value = v
        elif isinstance(v, tuple):
            q.inputs[i].default_value = v
        else:
            l.new(v, q.inputs[i])
    return q.outputs[0]


lin_ = lambda h: tuple(((x + .055) / 1.055) ** 2.4 for x in hexc(h)) + (1,)
col = tex(PAINT)
geo = n.new('ShaderNodeNewGeometry')
point = geo.outputs['Pointiness']
rng = n.new('ShaderNodeMapRange'); rng.interpolation_type = 'SMOOTHSTEP'; rng.inputs[1].default_value = .515; rng.inputs[2].default_value = .58; l.new(point, rng.inputs[0])
if KIND == 'drum':
    # the ring's diamonds, drawn afresh on four sectors so every side has them
    at = n.new('ShaderNodeAttribute'); at.attribute_name = 'ring'
    tc = n.new('ShaderNodeTexCoord'); sp = n.new('ShaderNodeSeparateXYZ'); l.new(tc.outputs['Object'], sp.inputs[0]); X, Y, Z = sp.outputs
    ang = M('ARCTAN2', Z, Y)
    rad = M('SQRT', M('ADD', M('MULTIPLY', Y, Y), M('MULTIPLY', Z, Z)))
    sec = M('ABSOLUTE', M('SUBTRACT', M('FLOORED_MODULO', ang, math.pi / 2), math.pi / 4))
    u = M('MULTIPLY', ang, 1.22 / .30); v = M('DIVIDE', M('ADD', X, .2), .30)
    chk = M('LESS_THAN', M('FLOORED_MODULO', M('ADD', M('FLOOR', M('ADD', u, v)), M('FLOOR', M('SUBTRACT', u, v))), 2.0), .5)
    nz = n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 7; nz.inputs['Detail'].default_value = 8; l.new(tc.outputs['Object'], nz.inputs['Vector'])
    worn = M('GREATER_THAN', nz.outputs[0], .40)
    on = M('MULTIPLY', M('MULTIPLY', chk, worn), M('MULTIPLY', M('LESS_THAN', sec, .34), M('MULTIPLY', M('GREATER_THAN', rad, 1.09), M('LESS_THAN', M('ABSOLUTE', M('ADD', X, .2)), .46))))
    base = tex(PLAIN)
    col = mix(at.outputs['Fac'], col, mix(M('MULTIPLY', on, .92), base, lin_('#e8dcc0')))
if KIND == 'drum':                            # the engines are bare steel
    hs = n.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = .30; hs.inputs['Value'].default_value = 1.15; l.new(col, hs.inputs['Color'])
    col = mix(M('MULTIPLY', M('LESS_THAN', X, -2.62), tex(MACH)), col, hs.outputs[0])
col = mix(M('MULTIPLY', M('MULTIPLY', rng.outputs[0], tex(MACH)), .30 if KIND == 'fork' else .42), col, lin_('#b8c0cc') if KIND == 'crescent' else lin_('#a497c0') if KIND == 'fork' else lin_('#c9a57c'))
nm = n.new('ShaderNodeNormalMap'); nt = n.new('ShaderNodeTexImage'); nt.image = src['n'][1]; l.new(nt.outputs[0], nm.inputs['Color']); l.new(nm.outputs[0], p.inputs['Normal'])
em = n.new('ShaderNodeEmission')
o.data.materials.clear(); o.data.materials.append(m)

# --- what turns ------------------------------------------------------------------------------------------------------
bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
ring_layer = bm.faces.layers.int.new('cut')
CZ = .06
if KIND == 'drum':
    for x in (-.80, .40):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0))
    for f in bm.faces:
        q = f.calc_center_median(); rr = math.hypot(q.y, q.z - CZ); an = math.degrees(math.atan2(q.z - CZ, q.y)) % 180
        side = min(an, 180 - an) < 32
        f[ring_layer] = int(-.80 < q.x < .40 and .86 < rr < (1.36 if side else 1.7))
    seen = set()                              # scraps that only touch the ring stay with the hull
    for f in bm.faces:
        if not f[ring_layer] or f in seen:
            continue
        st, lot = [f], []
        seen.add(f)
        while st:
            q = st.pop(); lot.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g[ring_layer] and g not in seen:
                        seen.add(g); st.append(g)
        if len(lot) < 900:
            for q in lot:
                q[ring_layer] = 0
bm.to_mesh(o.data)
parts = {}
for key, val in (('hull', 0), ('ring', 1)):
    b2 = bm.copy()
    L2 = b2.faces.layers.int['cut']
    bmesh.ops.delete(b2, geom=[f for f in b2.faces if f[L2] != val], context='FACES')
    if len(b2.faces) > 50:
        me = bpy.data.meshes.new('hi_' + key); b2.to_mesh(me); me.materials.append(m)
        ob = bpy.data.objects.new('hi_' + key, me); sc.collection.objects.link(ob)
        if key == 'ring':
            me.transform(Matrix.Translation((.2 * 0, 0, -CZ))); ob.location = (0, 0, CZ)
        a = me.attributes.new('ring', 'FLOAT', 'POINT'); a.data.foreach_set('value', np.full(len(me.vertices), float(val), np.float32))
        for q in me.polygons:
            q.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(50))
        parts[key] = ob
    b2.free()
bm.free(); bpy.data.objects.remove(o)
total = sum(len(q.data.polygons) for q in parts.values())


def thin(faces, smooth_angle):
    made = {}
    for key, ob in parts.items():
        me = ob.data.copy(); q = bpy.data.objects.new('lo_' + key, me); sc.collection.objects.link(q); q.location = ob.location
        d = q.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, faces / total)
        bpy.context.view_layer.objects.active = q; q.select_set(True); bpy.ops.object.modifier_apply(modifier='d'); q.select_set(False)
        bm = bmesh.new(); bm.from_mesh(q.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(q.data); bm.free()
        for f in q.data.polygons:
            f.use_smooth = True
        q.data.set_sharp_from_angle(angle=math.radians(smooth_angle))
        made[key] = q
    return made


lows = thin(CFG['faces'], 60)
if KIND == 'fork':                           # the other half, only to cast its contact shading
    sh = bpy.data.objects.new('other', parts['hull'].data.copy()); sc.collection.objects.link(sh); sh.data.transform(Matrix.Scale(-1, 4, (0, 1, 0)))

# --- bake ------------------------------------------------------------------------------------------------------------
sc.render.engine = 'CYCLES'
pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
for q in pr.devices:
    q.use = q.type != 'CPU'
sc.cycles.device = 'GPU'; sc.cycles.use_denoising = False
w = bpy.data.worlds.new('w'); sc.world = w; w.light_settings.distance = .9
lm = bpy.data.materials.new('lo'); lm.use_nodes = True
bt = lm.node_tree.nodes.new('ShaderNodeTexImage'); lm.node_tree.nodes.active = bt
for q in lows.values():
    q.data.materials.clear(); q.data.materials.append(lm)
res = {}


def bake(tag, kind, samples):
    im = bpy.data.images.new(tag, TEX, TEX, float_buffer=True, alpha=False); im.colorspace_settings.name = 'Non-Color'
    if tag == 'n':
        im.generated_color = (.5, .5, 1, 1)
    bt.image = im
    sc.cycles.samples = samples
    first = True
    for key, q in lows.items():
        for x in lows.values():
            x.hide_render = x is not q                  # the low mesh must not shade the high one
        bpy.ops.object.select_all(action='DESELECT')
        parts[key].select_set(True); q.select_set(True); bpy.context.view_layer.objects.active = q
        bpy.ops.object.bake(type=kind, use_selected_to_active=True, cage_extrusion=.035, max_ray_distance=.09, margin=8, use_clear=first, normal_space='TANGENT')
        first = False
    a = np.empty(TEX * TEX * 4, np.float32); im.pixels.foreach_get(a); res[tag] = a.reshape(TEX, TEX, 4)[..., :3].copy()


surf = n['Material Output'].inputs[0]
bake('n', 'NORMAL', 8)
bake('ao', 'AO', 64)
l.new(em.outputs[0], surf)
l.new(col, em.inputs[0]); bake('a', 'EMIT', 8)
l.new(tex(MASK), em.inputs[0]); bake('m', 'EMIT', 4)
a = np.clip(res['a'], 0, 1); a = np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055)
one = np.ones((TEX, TEX, 1))
for tag, data in (('_a', np.concatenate([a, one], -1)), ('_m', np.stack([res['m'][..., 0], res['ao'][..., 0], (res['m'][..., 1] > .5) * 1.0, res['m'][..., 2]], -1)), ('_n', np.concatenate([res['n'], one], -1))):
    im = bpy.data.images.new(NAME + tag, TEX, TEX, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.colorspace_settings.name = 'Non-Color'
    im.pixels.foreach_set(np.clip(data, 0, 1).astype(np.float32).ravel()); im.filepath_raw = os.path.join(OUT, NAME + tag + '.png'); im.file_format = 'PNG'; im.save()


# --- write -----------------------------------------------------------------------------------------------------------
def finish(made, path):
    ih, iw = ident.shape
    for key, q in made.items():
        me = q.data; q.name = me.name = NAME if key == 'hull' else 'mov_drum'
        u0 = me.uv_layers[0]; u0.name = 'Tex'
        uv = np.empty(len(me.loops) * 2); u0.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
        tri = uv.reshape(-1, 3, 2).mean(1)
        pid = ident[np.clip((tri[:, 1] * ih).astype(int), 0, ih - 1), np.clip((tri[:, 0] * iw).astype(int), 0, iw - 1)] + (.08 if key == 'ring' else 0)
        u1 = me.uv_layers.new(name='Kind'); u1.data.foreach_set('uv', np.tile([1 / 8 + .03, 1.0], len(me.loops)))
        vc = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
        vc.data.foreach_set('color', np.concatenate([np.full((len(me.loops), 3), .5), np.repeat(pid, 3)[:, None]], 1).astype(np.float32).ravel())
    hull = made['hull']
    if 'ring' in made:
        made['ring'].parent = hull
    bpy.ops.object.select_all(action='DESELECT')
    for q in made.values():
        q.hide_render = False; q.select_set(True)
    bpy.context.view_layer.objects.active = hull
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_custom_props=False)
    print('FINE', os.path.basename(path), {k: len(q.data.polygons) for k, q in made.items()})


if KIND != 'fork':
    finish(lows, os.path.join(OUT, NAME + '.fbx'))
    for q in lows.values():
        q.name = q.name + '_done'; q.data.name += '_done'
    finish(thin(CFG['low'], 60), os.path.join(OUT, NAME + '_low.fbx'))
    sys.exit(0)

# --- the forks: five, three and two prongs from the one half -------------------------------------------------------------
TEALC = tuple(((int('3fe0b8'[k:k + 2], 16) / 255) ** 2.2) for k in (0, 2, 4))


def fork_out(n, ratio):
    half = lows['hull'].data.copy()
    ob = bpy.data.objects.new('h', half); sc.collection.objects.link(ob)
    if ratio < 1:
        d = ob.modifiers.new('d', 'DECIMATE'); d.ratio = ratio
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active = ob; ob.select_set(True); bpy.ops.object.modifier_apply(modifier='d')
        half = ob.data
    bm = bmesh.new(); bm.from_mesh(half)
    upper = lambda x: np.interp(x, [-3.2, -3.0, -2.6, -2.2], [.84, .85, 1.05, 1.25])
    if n < 5:
        kill = []
        for f in bm.faces:
            q = f.calc_center_median()
            if q.x > -3.2 and ((.40 < q.y < upper(q.x)) or (n == 2 and q.y <= .40 and q.x > -3.15 and abs(q.z) < .6)):
                kill.append(f)
        bmesh.ops.delete(bm, geom=kill, context='FACES')
        ss, outer_c, outer_w, mid_w = {3: (.60, 1.0, .80, .95), 2: (.44, .56, .74, 1)}[n]
        for v in bm.verts:
            x, y = v.co.x, v.co.y
            e_ = max(0, min(1, (x + 3.1) / .9)); e_ = e_ * e_ * (3 - 2 * e_)
            prong = outer_c + (y - 1.82) * outer_w if y > .7 else y * mid_w
            v.co.y = y * ss * (1 - e_) + prong * e_
    # the other half
    bmesh.ops.triangulate(bm, faces=bm.faces)
    uvl = bm.loops.layers.uv[0]
    g = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']
    for v in [x for x in g if isinstance(x, bmesh.types.BMVert)]:
        v.co.y = -v.co.y
    bmesh.ops.reverse_faces(bm, faces=[x for x in g if isinstance(x, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if abs(v.co.y) < 1e-4], dist=2e-4)
    tag = bm.faces.layers.float.new('pid')
    for f in bm.faces:
        q = f.calc_center_median(); ay = abs(q.y)
        f[tag] = .35 if q.x < -2.6 else .5 if ay < .4 else .62 if ay < 1.2 and n == 5 else .75
    ys = {5: [0, .82, 1.82], 3: [0, 1.0], 2: [.56]}[n]
    ws = {5: [.38, .38, .56], 3: [.36, .448], 2: [.414]}[n]
    glow = bm.faces.layers.int.new('glow')

    def box(x0, x1, y0, y1, z0, z1):
        v = [bm.verts.new((a, b_, c_)) for a in (x0, x1) for b_ in (y0, y1) for c_ in (z0, z1)]
        for i_ in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
            f = bm.faces.new([v[j] for j in i_]); f[glow] = 1; f[tag] = .04

    for sg in (1, -1):
        for y, w in zip(ys, ws):
            if y == 0 and sg < 0:
                continue
            tall = .30 if w > .4 else .24
            box(4.440, 4.462, sg * y - .03, sg * y + .03, -tall, tall)                               # the front slot
            for side in (1, -1):
                yf = y + side * w / 2
                if yf < max(ys) and (n != 2 or yf < y):                                              # each gap's lips
                    for zz in (.10, -.14):
                        box(-2.2, 3.75, sg * (yf - .004), sg * (yf + side * .014), zz - .012, zz + .012)
    span = {5: .50, 3: .30, 2: .18}[n]
    for i_ in range(n):
        y = (i_ - (n - 1) / 2) * (2 * span / max(1, n - 1))
        box(-4.625, -4.585, y - .045, y + .045, -.20, .20)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f[glow]])
    name = 'fine_fork' + ('' if n == 5 else str(n))
    me = bpy.data.meshes.new(name)
    flags = []
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.faces.ensure_lookup_table()
    flags = np.array([f[glow] for f in bm.faces]); pids = np.array([f[tag] for f in bm.faces])
    bm.to_mesh(me); bm.free()
    for f in me.polygons:
        f.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(50))
    me.materials.clear(); me.materials.append(lm)
    me.uv_layers[0].name = 'Tex'
    u1 = me.uv_layers.new(name='Kind'); k1 = np.repeat(np.where(flags > 0, 4 / 8 + .03, 1 / 8 + .03), 3)
    u1.data.foreach_set('uv', np.stack([k1, np.ones_like(k1)], 1).astype(np.float32).ravel())
    vc = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
    rgb = np.where(flags[:, None] > 0, np.array(TEALC), .5)
    vc.data.foreach_set('color', np.repeat(np.concatenate([rgb, pids[:, None]], 1), 3, 0).astype(np.float32).ravel())
    hull = bpy.data.objects.new(name, me); sc.collection.objects.link(hull)
    # the light between
    edges = sorted([sg * y + k * w / 2 for sg in (1, -1) for y, w in zip(ys, ws) if not (y == 0 and sg < 0) for k in (-1, 1)])
    v, f = [], []
    for a, b_ in zip(edges[1:-1:2], edges[2:-1:2]):
        for z in (.06, -.10):
            q = len(v); v += [(-2.95, a, z), (3.6, a, z), (3.6, b_, z), (-2.95, b_, z)]; f.append((q, q + 1, q + 2, q + 3))
    lme = bpy.data.meshes.new('mov_light'); lme.from_pydata(v, [], f)
    lit = bpy.data.objects.new('mov_light', lme); sc.collection.objects.link(lit); lit.parent = hull
    bpy.ops.object.select_all(action='DESELECT'); hull.select_set(True); lit.select_set(True); bpy.context.view_layer.objects.active = hull
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_custom_props=False)
    print('FINE', name, len(me.polygons), 'gaps', [(round(a, 2), round(b_, 2)) for a, b_ in zip(edges[1:-1:2], edges[2:-1:2])])
    lit.name = 'was_light'; bpy.data.objects.remove(ob)


for n_, q_ in ((5, 1), (3, .55), (2, .40)):
    fork_out(n_, q_)
