"""The three fleets picked on 2026-12-01: Drum (Concord), Crescent (Ascendancy), Capsule (Chorus). Run inside mock3d.py ("fleets")."""
import bmesh
KIT_DIR = 'D:/AI3D/out/kit/'
_cache = {}


def kpart(name, m, e, loc, rot=(0, 0, 0), sc=(1, 1, 1), matrix=None):
    if name not in _cache:
        with bpy.data.libraries.load(f'{KIT_DIR}{name}.blend') as (src, dst):
            dst.objects = ['kit_' + name]
        _cache[name] = dst.objects[0].data
        _cache[name].materials.clear(); _cache[name].materials.append(m)
    o = bpy.data.objects.new('kit_' + name, _cache[name])
    scene.collection.objects.link(o); o.parent = e
    if matrix is not None:
        o.matrix_local = matrix
    else:
        o.location, o.rotation_euler, o.scale = loc, rot, sc
    return o


def lathe(prof, m, e, seg=96, a0=0, a1=360, loc=(0, 0, 0)):
    """A turned shape along x: prof is (x, radius)."""
    full = a1 - a0 >= 360
    n = seg if full else seg + 1
    v, f = [], []
    for x, r in prof:
        for i in range(n):
            q = math.radians(a0 + (a1 - a0) * i / seg)
            v.append((x, r * math.cos(q), r * math.sin(q)))
    for j in range(len(prof) - 1):
        for i in range(seg):
            k = (i + 1) % n
            f.append((j * n + i, j * n + k, (j + 1) * n + k, (j + 1) * n + i))
    o = add('lathe', v, f, m, True, e)
    o.location = loc
    return o


CLAY = mat('capsule', '#5d5869', .0, .55, wear=.30)
CLAYIN = mat('capsulein', '#17151c', .0, .8, wear=.2)
TEAL = mat('teal', '#3fe0b8', emit=2.2)
K_CER = kitmat('k_ceramic', '#e9edf3', '#d6dce6', wear='#c8963a', rough=.24, dirt=.55)
K_MACH = kitmat('k_mach', '#3b4049', '#2b2f37', wear='#9aa0aa', rough=.36, metal=.55, dirt=.85)
K_PROW = kitmat('k_prow', '#e2d6b8', '#cfc2a2', wear='#8c6a44', rough=.5, dirt=.8, bands=((-.55, .05),))
K_KEEL = kitmat('k_keel', '#26375e', '#1e2d50', wear='#b98a5c', rough=.44, dirt=.85, windows=(.07, .014, (-.30, -.22)))
K_ENG2 = kitmat('k_eng2', '#3c414b', '#2c3038', wear='#a9a49a', rough=.4, metal=.5, dirt=.8, bands=((-.40, .05),))


def gold_veins(M, mix, ramp, X, Y, Z, ao, ed, nz, tc, n, l, p):
    w = n.new('ShaderNodeTexNoise'); w.inputs['Scale'].default_value = 1.2; l.new(tc.outputs['Object'], w.inputs['Vector'])
    vm = n.new('ShaderNodeMixRGB'); vm.inputs[0].default_value = .25; l.new(tc.outputs['Object'], vm.inputs[1]); l.new(w.outputs[1], vm.inputs[2])
    v = n.new('ShaderNodeTexVoronoi'); v.feature = 'DISTANCE_TO_EDGE'; v.inputs['Scale'].default_value = 1.15; l.new(vm.outputs[0], v.inputs['Vector'])
    return M('MAXIMUM', M('LESS_THAN', v.outputs['Distance'], .011), M('GREATER_THAN', ed, .45))


kit_glow('k_ceramic', gold_veins, '#c8963a', 0)


def capsule(e, L=7.4, R=1.02, n=7):
    """Identical slices, no front. Two have slid, one is parting to fire."""
    gap = .075
    w = L / n

    def moving(name, loc):
        o = bpy.data.objects.new('mov_' + name, None); scene.collection.objects.link(o); o.parent = e; o.location = loc
        return o

    def r_at(x):
        q = min(1, abs(x) / (L / 2))
        return R * (1 - q ** 3.2) ** .5
    for i in range(n):
        x0, x1 = -L / 2 + i * w + (gap / 2 if i else 0), -L / 2 + (i + 1) * w - (gap / 2 if i < n - 1 else 0)   # the end slices close at a point
        prof = [] if i == 0 else [(x0, r_at(x0) * .80), (x0, r_at(x0) - .05), (x0 + .012, r_at(x0) - .02)]
        for k in range(41):
            t_ = k / 40
            t_ = 1 - (1 - t_) ** 3 if i == n - 1 else t_ ** 3 if i == 0 else t_
            a_, b_ = (x0 if i == 0 else x0 + .04), (x1 if i == n - 1 else x1 - .04)
            x_ = a_ + (b_ - a_) * t_
            prof.append((x_, max(.004, r_at(x_))))
        prof += [] if i == n - 1 else [(x1 - .012, r_at(x1) - .02), (x1, r_at(x1) - .05), (x1, r_at(x1) * .80)]
        off = {2: .09, 4: -.07}.get(i, 0)
        if i == 4:
            lathe(prof, CLAY, moving('slice4', (0, 0, off)), 72, 60, 330)
            lathe(prof, CLAY, moving('petal', (.0, .16, .10)), 24, -27, 57)
            core = [(x0 + .03, R * .72), (x1 - .03, R * .72)]
            lathe(core, CLAYIN, e, 72)
            for k in range(3):
                lathe([(x0 + .22 + k * .22, R * .735), (x0 + .29 + k * .22, R * .735)], TEAL, e, 24, -20, 50)
        else:
            lathe(prof, CLAY, moving(f'slice{i}', (0, 0, off)) if off else e, 96)
        if i:
            lathe([(x0 - gap + .004, r_at(x0) * .95), (x0 - .004, r_at(x0) * .95)], TEAL, e, 96)
    lathe([(-L / 2 + .3, R * .3), (-L / 2 + 1, R * .62), (L / 2 - 1, R * .62), (L / 2 - .3, R * .3)], CLAYIN, e, 48)


def crescent(e):
    """Two pairs of crescent fins on a spine, and a lance as long as the ship."""
    from mathutils import Matrix
    kpart('asc_spine', K_MACH, e, (-.9, .35, 0), sc=(1, 1.25, 1.25))   # the part itself lies .28 to one side
    def fin(sg, x, y, z, k, roll, fwd):
        zx = -1 if fwd else 1
        X, Zc = Vector((0, sg, 0)), Vector((zx, 0, 0))
        Y = Vector((0, 0, 1))
        m = Matrix((X * k, Y * k, Zc * k)).transposed().to_4x4()
        rl = Matrix.Rotation(sg * math.radians(roll), 4, 'X')
        kpart('asc_fin', K_CER, e, None, matrix=Matrix.Translation((x, y, z)) @ rl @ Matrix.Translation((0, sg * 1.05 * k, 0)) @ m)
    for sg in (1, -1):
        fin(sg, -1.75, sg * .20, .10, 1.28, 11, False)
        fin(sg, -.35, sg * .18, .12, .78, 9, True)
        fin(sg, -2.15, sg * .18, -.14, .80, -24, False)
        fin(sg, -1.1, sg * .16, -.14, .48, -22, True)
    shell([(-2.6, .34, .34, 0, .06), (-1.6, .46, .46, 0, .06), (-.2, .42, .42, 0, .06), (.75, .26, .26, 0, .04)], 32, 148, CERAM, GOLD, e, .05)
    shell([(-2.5, .32, .32, 0, -.06), (-1.2, .42, .42, 0, -.06), (.55, .26, .26, 0, -.04)], 222, 318, CERAM, GOLD, e, .05)
    # the lance
    pr = [(.9, .22), (1.5, .19), (2.6, .145), (3.8, .10), (5.0, .062), (5.55, .02)]
    lathe(pr, DARK, e, 40)
    for i in range(15):
        x = 1.15 + i * .28
        r = .205 - (x - 1) * .034
        lathe([(x, r * .9), (x, r + .035), (x + .05, r + .035), (x + .05, r * .9)], STEEL if i % 3 else GOLD, e, 36)
        if i % 3 == 1:
            lathe([(x + .10, r + .006), (x + .16, r + .004)], CYAN, e, 36)
    for a in range(3):
        q = a * 2.094 + .52
        tube([(1.1, .20 * math.cos(q), .20 * math.sin(q)), (4.6, .085 * math.cos(q), .085 * math.sin(q))], .018, STEEL, e)
    lathe([(4.9, .075), (5.1, .06)], CYANHOT, e, 30)
    for y, z, k in ((.26, .08, .62), (-.26, .08, .62), (0, -.22, .5), (0, .34, .42)):
        x = -3.05
        kpart('engine', K_ENG2, e, (x, y, z), sc=(k, k, k))
        loft([(x - .34 * k, .22 * k, .22 * k, y, z), (x - .8 * k, .16 * k, .16 * k, y, z), (x - 2.0 * k, .01, .01, y, z)], CYANHOT, e, 16, 2)
        lathe([(x - .30 * k, .20 * k), (x - .32 * k, .05 * k)], CYAN, e, 24, loc=(0, y, z))


def drum(e):
    """A keel, a blunt prow with a cannon, a turning drum, and two flight decks that do not match."""
    kpart('con_keel', K_KEEL, e, (-.35, 0, 0), sc=(1, .78, .86))
    kpart('con_prow', K_PROW, e, (2.75, 0, 0), sc=(1, .74, 1))
    cyl(3.2, 4.15, .17, .14, 0, -.06, STEEL, e); cyl(3.92, 4.2, .22, .22, 0, -.06, COPPER, e); cyl(4.19, 4.22, .11, .10, 0, -.06, AMBER, e)
    for x in (3.35, 3.55, 3.75):
        cyl(x, x + .07, .2, .2, 0, -.06, DARK, e)
    # the drum
    R, w, cx = 1.72, 1.15, -.15
    d = bpy.data.objects.new('mov_drum', None); scene.collection.objects.link(d); d.parent = e; d.location = (cx, 0, 0); d.rotation_euler = (.07, 0, 0)
    lathe([(-w / 2, R - .20), (-w / 2, R - .06), (w / 2, R - .06), (w / 2, R - .20), (-w / 2, R - .20)], DARK, d, 96)
    N = 28
    for i in range(N):
        q = 2 * math.pi * (i + .5) / N
        m_ = IVORY if i % 7 in (0, 1) else NAVY
        o = box(0, 0, 0, w * .80, 2 * math.pi * R / N * .93, .10, m_, d)
        o.location = (0, (R) * math.cos(q), (R) * math.sin(q)); o.rotation_euler = (q - math.pi / 2, 0, 0)
        for k in range(-3, 4):
            for row in (-1, 1):
                if (i * 5 + k * 3 + row) % 4:
                    q2 = q + row * .035
                    b_ = box(0, 0, 0, .055, .045, .03, WINDOW, d)
                    b_.location = (k * .115, (R + .045) * math.cos(q2), (R + .045) * math.sin(q2)); b_.rotation_euler = (q2 - math.pi / 2, 0, 0)
        for sx in (-1, 1):
            g_ = box(0, 0, 0, w * .16, 2 * math.pi * R / N * .5, .05, DARK if i % 3 else STEEL, d)
            g_.location = (sx * w * .30, (R + .035) * math.cos(q), (R + .035) * math.sin(q)); g_.rotation_euler = (q - math.pi / 2, 0, 0)
        if i % 2:
            for sgn in (-1, 1):
                c_ = box(0, 0, 0, .10, .16, .16, COPPER, d); c_.location = (sgn * w * .46, (R + .01) * math.cos(q), (R + .01) * math.sin(q)); c_.rotation_euler = (q - math.pi / 2, 0, 0)
    for sgn in (-1, 1):
        lathe([(sgn * w * .42, R - .05), (sgn * w * .42, R + .085), (sgn * w * .5, R + .085), (sgn * w * .5, R - .05)], COPPER, d, 96)
        lathe([(sgn * w * .505, R - .10), (sgn * w * .52, R - .13)], WINDOW, d, 96)
    for i in range(6):
        q = i * math.pi / 3 + .3
        for x in (-.32, .32):
            tube([(x, .45 * math.cos(q), .42 * math.sin(q)), (x, (R - .15) * math.cos(q), (R - .15) * math.sin(q))], .055, COPPER, d)
        tube([(-.32, .9 * math.cos(q), .9 * math.sin(q)), (.32, 1.3 * math.cos(q), 1.3 * math.sin(q))], .03, STEEL, d)
    lathe([(-.45, .42), (-.45, .56), (.45, .56), (.45, .42)], STEEL, d, 48)
    # two flight decks
    def deck(x, y, z, lx, ly, m_, box_at):
        box(x, y, z, lx, ly, .12, m_, e)
        box(x, y, z - .10, lx * .94, ly * .9, .12, DARK, e)
        for sy in (-1, 1):
            box(x, y + sy * ly / 2, z + .09, lx, .06, .10, COPPER, e)
        for k in range(5):
            box(x - lx * .38 + k * lx * .19, y, z + .064, lx * .10, ly * .10, .012, WINDOW if k % 2 else IVORY, e)
        for k in range(4):
            box(x - lx * .33 + k * lx * .22, y - ly * .28, z + .063, lx * .15, ly * .22, .02, STEEL, e)
        box(x + box_at * lx * .40, y + (.34 if y > 0 else -.34) * ly, z + .24, .34, .26, .34, IVORY, e)
        box(x + box_at * lx * .40 + .02, y + (.34 if y > 0 else -.34) * ly, z + .30, .345, .265, .07, WINDOW, e)
        greeble(x - lx * .4, x + lx * .4, y, z - .22, ly * .34, .05, 22, e, [NAVY, DARK, STEEL, COPPER], .13)
        for k in (-.32, .32):
            kpart('strut', K_COP2, e, (x + k * lx, y * .56, z - .12), (0, 0, math.pi / 2), (abs(y) * .95, 1.5, 1.2))
    deck(1.35, 1.62, .06, 2.3, 1.15, NAVY, -1)
    deck(-1.95, -1.55, -.10, 1.75, 1.35, STEEL, 1)
    kpart('round', K_RND2, e, (1.25, -1.42, -.12), sc=(.46, .50, .48))
    for k in (-.5, .5):
        kpart('strut', K_COP2, e, (1.25 + k, -.85, -.12), (0, 0, math.pi / 2), (.8, 1.4, 1.1))
    for y, z, k in ((.36, .16, .95), (-.34, .20, .72), (-.30, -.30, .85), (.38, -.32, .62), (.02, .44, .5)):
        x = -3.15
        kpart('engine', K_ENG2, e, (x, y, z), sc=(k, k, k))
        cyl(x - .30 * k, x - .34 * k, .2 * k, .18 * k, y, z, AMBER, e)
        loft([(x - .38 * k, .2 * k, .2 * k, y, z), (x - .75 * k, .155 * k, .155 * k, y, z), (x - 1.6 * k, .01, .01, y, z)], FLAME, e, 16, 2)
        loft([(x - .38 * k, .12 * k, .12 * k, y, z), (x - 1.05 * k, .01, .01, y, z)], AMBER, e, 14, 2)
    for x, y, z, s_, m_, rot in ((2.5, 0, .56, .46, NAVY, 0), (2.0, 1.95, .16, .30, IVORY, .2), (-2.3, 0, .60, .40, IVORY, 0)):
        turret(x, y, z, s_, e, m_, rot=rot)


# --- the Chorus's second design: a fork of identical prongs holding a sheet of light -------------------------------------
SLAB = kitmat('slab', '#51486a', '#443b5a', wear='#8d81a0', rough=.42, metal=.35, dirt=.0)
SLABD = mat('slabdark', '#0e0c13', .1, .6, wear=.3)
CELL = kitmat('cell', '#625780', '#544a70', wear='#8d81a0', rough=.36, metal=.35, dirt=.0)
TEALHOT = mat('tealhot', '#3fe8c0', emit=3)


def light_sheet():
    m = bpy.data.materials.new('sheet'); m.use_nodes = True
    EMIT['sheet'] = '#3fe0b8'; COLS['sheet'] = ('#3fe0b8', 4)
    n, l = m.node_tree.nodes, m.node_tree.links
    tc = n.new('ShaderNodeTexCoord'); mp = n.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (.55, 3.2, 1); l.new(tc.outputs['Object'], mp.inputs[0])
    nz = n.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 1.6; nz.inputs['Detail'].default_value = 5; nz.inputs['Distortion'].default_value = .7; l.new(mp.outputs[0], nz.inputs['Vector'])
    r = n.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].position = .34; r.color_ramp.elements[0].color = (.01, .16, .13, 1); r.color_ramp.elements[1].position = .72; r.color_ramp.elements[1].color = (.16, .85, .62, 1)
    l.new(nz.outputs[0], r.inputs[0])
    e = n.new('ShaderNodeEmission'); l.new(r.outputs[0], e.inputs[0]); e.inputs[1].default_value = 1.5
    t = n.new('ShaderNodeBsdfTransparent'); mx = n.new('ShaderNodeMixShader'); f = n.new('ShaderNodeMapRange'); f.inputs[1].default_value = .30; f.inputs[2].default_value = .62; f.inputs[3].default_value = .35; f.inputs[4].default_value = .95
    l.new(nz.outputs[0], f.inputs[0]); l.new(f.outputs[0], mx.inputs[0]); l.new(t.outputs[0], mx.inputs[1]); l.new(e.outputs[0], mx.inputs[2]); l.new(mx.outputs[0], n['Material Output'].inputs[0])
    return m


SHEET = light_sheet()


def prism(pts, lo, hi, m, e, axis='z', bevel=.035):
    """A flat outline (x, other axis) pushed from lo to hi along the given axis, every edge one clean chamfer."""
    k = len(pts)
    put = (lambda p_, q_: (p_[0], p_[1], q_)) if axis == 'z' else (lambda p_, q_: (p_[0], q_, p_[1]))
    v = [put(p_, lo) for p_ in pts] + [put(p_, hi) for p_ in pts]
    f = [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, (i + 1) % k, k + (i + 1) % k, k + i) for i in range(k)]
    o = add('prism', v, f, m, False, e)
    bm_ = bmesh.new(); bm_.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm_, faces=bm_.faces); bm_.to_mesh(o.data); bm_.free()
    for nm in ('ao', 'edge'):                     # the kit paint asks for these
        a = o.data.attributes.new(nm, 'FLOAT', 'POINT'); a.data.foreach_set('value', [1.0 if nm == 'ao' else 0.0] * len(o.data.vertices))
    if bevel:
        b_ = o.modifiers.new('b', 'BEVEL'); b_.width = bevel; b_.segments = 1; b_.limit_method = 'ANGLE'; b_.angle_limit = math.radians(20)
    return o


def flush_cells(e, at, count, step, wide, up, sides=1):
    """A dark channel with identical cells set flush in it. at(t, u) gives a point: t along the row, u across (-1 to 1); up is the outward step."""
    def quad(t0, t1, u, k, m_):
        pts = [Vector(at(t0, -u)), Vector(at(t1, -u)), Vector(at(t1, u)), Vector(at(t0, u))]
        o = add('cell', [q + Vector(up) * k for q in pts], [(0, 1, 2, 3)], m_, False, e)
        for nm in ('ao', 'edge'):
            a = o.data.attributes.new(nm, 'FLOAT', 'POINT'); a.data.foreach_set('value', [1.0 if nm == 'ao' else 0.0] * 4)
    quad(0, count * step, 1, .004, SLABD)
    for i in range(count):
        quad(i * step + .025, (i + 1) * step - .025, 1 - .03 / wide, .014, CELL)


def fork(e, n=5):
    """n prongs: 2 for the small ships, 3 for the middle, 5 for the flagship. Long, thinning a little to the bow, and cut off square."""
    wide = {2: .92, 3: .86, 5: .78}[n]
    ys = [(i - (n - 1) / 2) * wide for i in range(n)]
    half = ys[-1]
    B0, GAP0, STEP = -2.3, -1.9, .34

    for i, y in enumerate(ys):
        outer = i in (0, n - 1)
        w, h0, h1, bow = (.42, .62, .44, 5.0) if outer else (.28, .46, .34, 4.5)
        ch = .09
        at_z = lambda x: h0 + (h1 - h0) * (x - B0) / (bow - B0)
        prism([(B0 - .4, -at_z(B0 - .4)), (bow - ch, -at_z(bow - ch)), (bow, -h1 + ch), (bow, h1 - ch), (bow - ch, at_z(bow - ch)), (B0 - .4, at_z(B0 - .4))], y - w / 2, y + w / 2, SLAB, e, 'y', .035)
        count = int((bow - .55 + 1.7) / STEP)
        q = w / 2 - .075
        for sg in (1, -1):
            flush_cells(e, lambda t, u, sg=sg: (-1.7 + t, y + u * q, sg * at_z(-1.7 + t)), count, STEP, q, (0, 0, sg))
        if outer:
            sd = 1 if y > 0 else -1
            for lo_, hi_ in ((.06, .80), (-.80, -.06)):
                flush_cells(e, lambda t, u, lo_=lo_, hi_=hi_: (-1.4 + t, y + sd * w / 2, at_z(-1.4 + t) * ((lo_ + hi_) / 2 + u * (hi_ - lo_) / 2)), int((bow - .55 + 1.4) / (STEP * 2)), STEP * 2, .2, (0, sd, 0))
        # the square end: a plain inset face with a lit slot
        box(bow - .004, y, 0, .012, w * .62, h1 * 1.35, SLABD, e)
        box(bow + .003, y, 0, .012, w * .10, h1 * 1.05, TEALHOT, e)
        for s_ in (1, -1):                        # each gap's lips
            if abs(y + s_ * .3) < half:
                for zz in (.12, -.12):
                    prism([(GAP0, zz - .012), (bow - .5, zz - .012), (bow - .5, zz + .012), (GAP0, zz + .012)], *sorted((y + s_ * w / 2, y + s_ * (w / 2 + .012))), TEALHOT, e, 'y', 0)
    lit = bpy.data.objects.new('mov_light', None); scene.collection.objects.link(lit); lit.parent = e
    for a_, b_ in zip(ys, ys[1:]):                # the light between, in two layers, ending square
        for z0 in (.15, -.15):
            add('sheet', [(-2.2, a_, z0), (3.75, a_, z0), (3.75, b_, z0), (-2.2, b_, z0)], [(0, 1, 2, 3)], SHEET, False, lit)
    # the stern: one faceted block that the prongs run into, flat toward the bow
    o_ = half + .21
    k_ = max(.50, half * .55)
    prism([(-1.9, -o_), (-1.9, o_), (-2.7, o_), (-3.7, k_ + .10), (-4.1, k_ * .8), (-4.1, -k_ * .8), (-3.7, -k_ - .10), (-2.7, -o_)], -.50, .50, SLAB, e, 'z', .07)
    prism([(-1.55, -k_ * .62), (-1.55, k_ * .62), (-2.0, k_ * .9), (-3.5, k_ * .72), (-3.9, k_ * .4), (-3.9, -k_ * .4), (-3.5, -k_ * .72), (-2.0, -k_ * .9)], -.70, .70, SLAB, e, 'z', .07)
    for sg in (1, -1):                            # cells in three rows on the block
        for r_ in (-1, 0, 1):
            flush_cells(e, lambda t, u, sg=sg, r_=r_: (-3.35 + t, r_ * k_ * .44 + u * k_ * .17, sg * .70), 4, .38, k_ * .17, (0, 0, sg))
    for s_ in (1, -1):
        prism([(-1.45, s_ * (o_ - .32)), (-1.45, s_ * (o_ + .03)), (-2.65, s_ * (o_ + .06)), (-3.25, s_ * (o_ * .5 + k_ * .5)), (-2.6, s_ * (o_ - .36))], -.68, .68, SLAB, e, 'z', .05)
        flush_cells(e, lambda t, u: (-2.55 + t, s_ * (o_ - .13 + u * .10), .68), 3, .34, .10, (0, 0, 1))
        for zz in (-.26, .26):
            flush_cells(e, lambda t, u: (-2.5 + t, s_ * (o_ + .052), zz + u * .20), 3, .32, .20, (0, s_, 0))
    for i in range(n):                            # one drive slot for each prong
        y = (i - (n - 1) / 2) * (2 * k_ * .66 / max(1, n - 1))
        box(-4.09, y, 0, .10, .20, .66, SLABD, e); box(-4.13, y, 0, .04, .11, .54, TEALHOT, e)


K_COP2 = kitmat('k_cop2', '#b3703a', '#8c5226', wear='#e8b17a', rough=.36, metal=.55, dirt=.85)
K_RND2 = kitmat('k_rnd2', '#26375e', '#213154', bands=((-1.35, .05), (1.25, .05)), quilt=(-1.3, 1.2, .34), wear='#8f7a5c', rough=.5)
CHO_ = (lambda e_: fork(e_, 3 if 'fork3' in args else 5), lambda e_: fork(e_, 2)) if 'fork' in args else (capsule, capsule)
for i_, fn_, k_ in ((0, drum, .92), (1, drum, .55), (2, drum, .55), (3, drum, .36), (4, crescent, 1.0), (6, crescent, .5), (7, crescent, .5), (5, CHO_[0], .78), (8, CHO_[1], .42)):
    e_ = objs[i_]
    for o_ in list(e_.children_recursive):
        bpy.data.objects.remove(o_)
    e_.scale = (k_,) * 3
    fn_(e_)
    if fn_ is crescent:                       # the lance is as long as the ship, so the ship turns about its middle
        for o_ in e_.children:
            o_.location.x -= .6
    if 'fork' in args and i_ in (5, 8):       # about its middle
        for o_ in e_.children:
            o_.location.x -= .45
print('FLEETS built')
