"""Export the three picked ships for Unity, run inside mock3d.py: mock3d.py -- <folder> <samples> fleets unity=<drum|crescent|capsule>

Per ship: <name>.fbx, <name>_low.fbx (same textures), <name>_a.png (paint) and <name>_m.png (metal, contact shading, glow, smoothness).
Vertex colour is the flat colour with the part number in alpha; UV0 is (material kind / 8, 1); UV1 is where the paint is.
Turrets ("turret...") and moving parts ("mov_...") stay separate objects.
"""
import os
import numpy as np

BUDGET = {'asc_spine': 12000, 'asc_fin': 5000, 'con_keel': 22000, 'con_prow': 11000, 'engine': 3200, 'strut': 1100, 'round': 7000}
SHIPS3 = {'drum': 0, 'crescent': 4, 'capsule': 5, 'fork': 5, 'fork3': 5, 'fork2': 8}      # the forks also want "fork" (and "fork3") in the arguments
TEX = 2048


def emissive(o):
    return o.data.materials[0].name in EMIT


def flatten(e):
    """Every part as a plain mesh in its own space, thinned; returns {group object: [parts]}."""
    bpy.context.view_layer.update()
    groups = {}
    for o in list(e.children_recursive):
        if o.type not in ('MESH', 'CURVE') or not o.data.materials:
            continue
        if o.type == 'MESH':
            key = o.name.split('.')[0][4:] if o.name.startswith('kit_') else None
            if key:
                d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, BUDGET[key] / len(o.data.polygons))
            if emissive(o):
                for m_ in list(o.modifiers):
                    if m_.type == 'BEVEL':
                        o.modifiers.remove(m_)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    rr = random.Random(5)
    for o in list(e.children_recursive):
        if o.type not in ('MESH', 'CURVE') or not o.data.materials:
            continue
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
        q = bpy.data.objects.new('part', me); scene.collection.objects.link(q)
        q.matrix_world = o.matrix_world.copy()
        q['kit'] = int(o.name.startswith('kit_'))
        at = me.attributes.new('pid', 'FLOAT', 'FACE'); at.data.foreach_set('value', np.full(len(me.polygons), rr.uniform(.12, 1), np.float32))
        p = o.parent
        groups.setdefault(p if p is not e and p.name.startswith(('tur', 'mov_')) else e, []).append((q, o.name.startswith('kit_')))
    for o in list(scene.objects):
        if o.type in ('MESH', 'CURVE') and o.name.split('.')[0] != 'part':
            bpy.data.objects.remove(o)
    # small hand-made parts of one paint become one object: baking goes object by object
    out = {}
    for key, parts in groups.items():
        out[key] = [q for q, kit in parts if kit]
        by = {}
        for q, kit in parts:
            if not kit:
                by.setdefault(tuple(m.name for m in q.data.materials), []).append(q)
        for lot in by.values():
            bpy.ops.object.select_all(action='DESELECT')
            for q in lot:
                q.data.transform(q.matrix_world); q.matrix_world.identity(); q.select_set(True)
            bpy.context.view_layer.objects.active = lot[0]
            if len(lot) > 1:
                bpy.ops.object.join()
            out[key].append(lot[0])
    return out


def unwrap(parts):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        if o.data.uv_layers:
            for u in list(o.data.uv_layers):
                o.data.uv_layers.remove(u)
        o.data.uv_layers.new(name='Tex'); o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0)
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in parts:                                                      # the same texel size everywhere
        me = o.data; me.calc_loop_triangles()
        sc_ = np.array(o.matrix_world.to_scale())
        co_ = np.array([tuple(v.co) for v in me.vertices]) * sc_
        tv = np.array([t.vertices[:] for t in me.loop_triangles]); tl = np.array([t.loops[:] for t in me.loop_triangles])
        uv = np.empty(len(me.loops) * 2); me.uv_layers['Tex'].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
        a3 = np.linalg.norm(np.cross(co_[tv[:, 1]] - co_[tv[:, 0]], co_[tv[:, 2]] - co_[tv[:, 0]]), axis=1).sum()
        d1, d2 = uv[tl[:, 1]] - uv[tl[:, 0]], uv[tl[:, 2]] - uv[tl[:, 0]]
        a2 = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]).sum()
        uv = uv * math.sqrt(a3 / max(a2, 1e-9)) * .05
        me.uv_layers['Tex'].data.foreach_set('uv', uv.ravel())
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='FRACTION', margin=.0012)
    bpy.ops.object.mode_set(mode='OBJECT')


def bake(parts, folder, name):
    mats = {m for o in parts for m in o.data.materials}
    px = {}
    scene.cycles.use_denoising = False
    scene.render.bake.margin = 6
    scene.render.bake.use_selected_to_active = False
    world = scene.world.light_settings; world.distance = .8

    def run(kind, tag, samples):
        im = bpy.data.images.new(name + tag, TEX, TEX, float_buffer=True, alpha=False)
        im.colorspace_settings.name = 'Non-Color'
        for m in mats:
            n = m.node_tree.nodes
            t = n.get('bakeimg') or n.new('ShaderNodeTexImage'); t.name = 'bakeimg'; t.image = im
            n.active = t
        scene.cycles.samples = samples
        bpy.ops.object.bake(type=kind, margin=6, use_clear=True)
        a = np.empty(TEX * TEX * 4, np.float32); im.pixels.foreach_get(a)
        px[tag] = a.reshape(TEX, TEX, 4)[..., :3]

    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    run('AO', 'ao', 48)
    for m in mats:
        n, l = m.node_tree.nodes, m.node_tree.links
        p = n['Principled BSDF']
        em = n.new('ShaderNodeEmission'); em.name = 'bk'
        l.new(em.outputs[0], n['Material Output'].inputs[0])
        l.new(ALBEDO[m.name], em.inputs[0])
    run('EMIT', 'albedo', 8)
    for m in mats:
        n, l = m.node_tree.nodes, m.node_tree.links
        p = n['Principled BSDF']; c = n.new('ShaderNodeCombineColor')
        c.inputs[0].default_value = p.inputs['Metallic'].default_value
        r = p.inputs['Roughness']
        if r.links:
            l.new(r.links[0].from_socket, c.inputs[1])
        else:
            c.inputs[1].default_value = r.default_value
        if p.inputs['Emission Color'].links and p.inputs['Emission Strength'].default_value > 0:
            b = n.new('ShaderNodeRGBToBW'); l.new(p.inputs['Emission Color'].links[0].from_socket, b.inputs[0])
            g = n.new('ShaderNodeMath'); g.operation = 'GREATER_THAN'; g.inputs[1].default_value = .05; l.new(b.outputs[0], g.inputs[0]); l.new(g.outputs[0], c.inputs[2])
        l.new(c.outputs[0], n['bk'].inputs[0])
    run('EMIT', 'mre', 4)
    a = np.clip(px['albedo'], 0, 1)
    a = np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055)
    ao, q = px['ao'][..., 0], px['mre']
    for tag, data in (('_a', np.concatenate([a, np.ones((TEX, TEX, 1))], -1)), ('_m', np.stack([q[..., 0], ao, q[..., 2], 1 - np.clip(q[..., 1], 0, 1)], -1))):
        im = bpy.data.images.new(name + tag, TEX, TEX, alpha=True); im.alpha_mode = 'CHANNEL_PACKED'; im.colorspace_settings.name = 'Non-Color'
        im.pixels.foreach_set(np.clip(data, 0, 1).astype(np.float32).ravel())
        im.filepath_raw = os.path.join(folder, name + tag + '.png'); im.file_format = 'PNG'; im.save()


def join(groups, e, name):
    out = []
    for key, parts in groups.items():
        inv = key.matrix_world.inverted()
        v, f, nrm, col, kind, uv, kit = [], [], [], [], [], [], []
        for o in parts:
            me = o.data; M = inv @ o.matrix_world; N = M.to_3x3().inverted().transposed(); flip = M.determinant() < 0
            base = len(v)
            if o['kit']:
                kit += range(base, base + len(me.vertices))
            v += [M @ x.co for x in me.vertices]; cn = me.corner_normals; pids = me.attributes['pid'].data
            t = me.uv_layers.get('Tex')
            for poly in me.polygons:
                mt = me.materials[min(poly.material_index, len(me.materials) - 1)].name
                c, k = COLS[mt]; pid = pids[poly.index].value
                ls = list(poly.loop_indices); ls = ls[::-1] if flip else ls
                f.append([base + me.loops[i].vertex_index for i in ls])
                pd = pid if mt != 'gold' or len(me.materials) < 2 else min(1, pid * .5 + .06)
                for li in ls:
                    nrm.append((N @ cn[li].vector).normalized()); col.append((*rgb(c)[:3], pd)); kind.append(k); uv.append(tuple(t.data[li].uv) if t else (0, 0))
        nm = name if key is e else ('turret' if key.name.startswith('tur') else key.name.split('.')[0])
        me = bpy.data.meshes.new(nm); me.from_pydata(v, [], f)
        for q in me.polygons:
            q.use_smooth = True
        vc = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER'); u0 = me.uv_layers.new(name='UVMap'); u1 = me.uv_layers.new(name='Tex')
        vc.data.foreach_set('color', np.array(col, np.float32).ravel())
        u0.data.foreach_set('uv', np.array([(k / 8 + .03, 1) for k in kind], np.float32).ravel())
        u1.data.foreach_set('uv', np.array(uv, np.float32).ravel())
        me.normals_split_custom_set([tuple(x) for x in nrm])
        ob = bpy.data.objects.new(nm, me); ob.vertex_groups.new(name='kit').add(kit, 1, 'REPLACE'); ob['kit'] = len(kit); scene.collection.objects.link(ob); ob.matrix_world = key.matrix_world.copy()
        out.append((ob, key is e))
    root = [o for o, r_ in out if r_][0]
    for o, r_ in out:
        if not r_:
            mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
    return root, [o for o, _ in out]


def write(root, obs, path):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_custom_props=False)
    n = 0
    for o in obs:
        o.data.calc_loop_triangles(); n += len(o.data.loop_triangles)
    print('UNITY', os.path.basename(path), 'tris', n, 'objects', [o.name for o in obs])


def unity(folder):
    os.makedirs(folder, exist_ok=True)
    only = [a[6:] for a in args if a.startswith('unity=')]
    name = only[0]; e = objs[SHIPS3[name]]
    e.location = (0, 0, 0); e.rotation_euler = (0, 0, 0); e.scale = (1, 1, 1)
    keep = {o.name for o in e.children_recursive} | {e.name}
    for o in list(scene.objects):
        if o.name not in keep:
            bpy.data.objects.remove(o)
    groups = flatten(e)
    paint = [o for g in groups.values() for o in g if not emissive(o)]
    unwrap(paint)
    bake(paint, folder, name)
    root, obs = join(groups, e, name)
    for g in groups.values():
        for o in g:
            bpy.data.objects.remove(o)
    write(root, obs, os.path.join(folder, name + '.fbx'))
    for o in obs:
        bpy.context.view_layer.objects.active = o
        if o['kit'] or name != 'drum':           # thin the generated parts; hand-made ones are plain already
            d = o.modifiers.new('d', 'DECIMATE'); d.ratio = .40 if name == 'drum' else .34
            if o['kit']:
                d.vertex_group = 'kit'
            bpy.ops.object.modifier_apply(modifier='d')
            if 'custom_normal' in o.data.attributes:
                o.data.attributes.remove(o.data.attributes['custom_normal'])
            o.data.set_sharp_from_angle(angle=math.radians(40))
    write(root, obs, os.path.join(folder, name + '_low.fbx'))


unity(OUT)
