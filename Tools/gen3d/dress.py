"""Clean a generated mesh and paint our materials on it by shape.

blender --background --factory-startup --python Tools/gen3d/dress.py -- <in.glb> <out.blend> <con|asc> <bow axis: -y|-x|+x|+y> <length> [faces]

Every face gets a label from where it is and how it is shaped (recess, sharp edge, facing), and each label becomes one object
named "gen_<material>", which mock3d.py dresses in the faction's materials.
"""
import bpy, bmesh, math, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, KIND, BOW, LEN = a[0], a[1], a[2], a[3], float(a[4])
FACES = int(a[5]) if len(a) > 5 else 160000
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
o = [x for x in bpy.context.selected_objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o
o.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# weld, then drop loose crumbs
bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
seen, parts = set(), []
bm.verts.ensure_lookup_table()
for v in bm.verts:
    if v.index in seen:
        continue
    stack, part = [v], []
    seen.add(v.index)
    while stack:
        w = stack.pop(); part.append(w)
        for e in w.link_edges:
            q = e.other_vert(w)
            if q.index not in seen:
                seen.add(q.index); stack.append(q)
    parts.append(part)
big = max(len(p) for p in parts)
crumbs = [v for p in parts if len(p) < big * .01 for v in p]
bmesh.ops.delete(bm, geom=crumbs, context='VERTS')
bm.to_mesh(o.data); bm.free()
print('PARTS', len(parts), 'kept', sum(len(p) >= big * .01 for p in parts))
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(o.data.polygons))
bpy.ops.object.modifier_apply(modifier='d')
me = o.data
co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
x, y, z = co.T
u, v = {'-y': (-y, x), '+y': (y, -x), '-x': (-x, -y), '+x': (x, y)}[BOW]
co = np.stack([u, v, z], 1)
lo, hi = co.min(0), co.max(0)
co = (co - (lo + hi) / 2) * (LEN / (hi[0] - lo[0])) * (1, .80 if KIND == 'con' else 1, 1)
me.vertices.foreach_set('co', co.ravel()); me.update()
L, W, HT = co.max(0) - co.min(0)
nf = len(me.polygons)
tri = np.empty(nf * 3, int); me.polygons.foreach_get('vertices', tri); tri = tri.reshape(-1, 3)
P = co[tri]; C = P.mean(1)
N = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-12
VN = np.zeros_like(co)
for k in range(3):
    np.add.at(VN, tri[:, k], N)
VN /= np.linalg.norm(VN, axis=1, keepdims=True) + 1e-12
# how deep in a recess, and how sharp an outer edge
bvh = BVHTree.FromPolygons([Vector(p) for p in co], tri.tolist())
dirs = []
for i in range(16):
    h = 1 - (i + .5) / 16; q = i * 2.399963; s = math.sqrt(1 - h * h); dirs.append(Vector((s * math.cos(q), s * math.sin(q), h)))
Z = Vector((0, 0, 1)); R = L * .075
ao = np.empty(len(co))
for i in range(len(co)):
    n = Vector(VN[i]); r = Z.rotation_difference(n); p = Vector(co[i]) + n * L * .002
    ao[i] = 1 - sum(bvh.ray_cast(p, r @ t, R)[0] is not None for t in dirs) / 16
cur = np.zeros(len(co)); cnt = np.zeros(len(co))
for s_, t_ in ((0, 1), (1, 2), (2, 0)):
    i, j = tri[:, s_], tri[:, t_]
    e = co[j] - co[i]; ln = np.linalg.norm(e, axis=1) + 1e-9
    k = -(VN[i] * e).sum(1) / ln
    np.add.at(cur, i, k); np.add.at(cnt, i, 1)
    k = (VN[j] * e).sum(1) / ln
    np.add.at(cur, j, k); np.add.at(cnt, j, 1)
cur /= np.maximum(cnt, 1)
for _ in range(2):
    acc = np.zeros(len(co)); n_ = np.zeros(len(co))
    for s_, t_ in ((0, 1), (1, 2), (2, 0)):
        np.add.at(acc, tri[:, s_], cur[tri[:, t_]]); np.add.at(n_, tri[:, s_], 1)
        np.add.at(acc, tri[:, t_], cur[tri[:, s_]]); np.add.at(n_, tri[:, t_], 1)
    cur = .5 * cur + .5 * acc / np.maximum(n_, 1)
AO, CU = ao[tri].mean(1), cur[tri].mean(1)
U, V, H = C.T
fu, fv = U / L, V / W                      # -.5 stern to .5 bow; -.5 to .5 across
lab = np.full(nf, '', dtype=object)
if KIND == 'con':
    lab[:] = 'navy'
    mid, out_ = np.abs(fv) < .19, np.abs(fv) > .30
    round_side = 1 if np.abs(CU[(fv > .3)]).mean() < np.abs(CU[(fv < -.3)]).mean() else -1
    side = fv * round_side > .30
    cv, ch = np.median(V[side]), np.median(H[side])
    th = np.arctan2(H[side] - ch, V[side] - cv) * W * .085
    ds = L * .045
    dia = (np.floor((U[side] + th) / ds) + np.floor((U[side] - th) / ds)) % 2 == 0
    zone = (fu[side] > -.22) & (fu[side] < .16)
    s_ = np.where(side)[0]
    lab[s_[zone & dia]] = 'ivory'
    lab[mid & (fu > .30)] = 'ivory'
    lab[~side & out_ & (fu > .20) & (fu < .30)] = 'ivory'
    lab[(np.abs(fv) >= .19) & (np.abs(fv) <= .29) & (AO > .25)] = 'copper'
    for b in (-.17, .02, .27):
        lab[mid & (np.abs(fu - b) < .0075)] = 'copper'
    for b in (-.27, .20):
        lab[out_ & (np.abs(fu - b) < .0075)] = 'copper'
    lab[(AO < .40) & (lab != 'copper')] = 'dark'
    lab[(CU > np.quantile(CU, .975)) & (AO > .6) & (lab == 'navy')] = 'copper'
    lab[mid & (fu < -.33)] = 'dark'
    lab[(fu < -.40) & (N[:, 0] < -.35) & (AO < .72)] = 'amber'
else:
    lab[:] = 'ceramic'
    lab[(CU > np.quantile(CU, .90)) & (AO > .5)] = 'gold'
    lab[AO < .56] = 'dark'
    lab[(np.abs(fv) > .30) & (AO < .58) & (np.abs(fu) < .28)] = 'steel'
    top = (N[:, 2] > .3) & (np.abs(V) < L * .055)
    hz = np.where(top & (np.abs(fu) < .2))[0]
    lab[(fu > .20) & (np.abs(V) < L * .042)] = 'steel'
    lab[(fu > .335) & (np.abs(V) < L * .036)] = 'cyan'
    lab[fu < -.395] = 'steel'
    lab[(fu < -.40) & (N[:, 0] < -.35) & (AO < .72)] = 'cyan'
    # the raised medallion on its back
    if len(hz):
        c = U[hz][np.argsort(H[hz])[-max(40, len(hz) // 60):]].mean() if a[6:] == [] else float(a[6]) * L
        disc = (np.hypot(U - c, V) < L * .052) & (N[:, 2] > .2) & (H > np.quantile(H[hz], .35))
        lab[disc] = 'gold'
# tidy speckle: each face takes what most of its neighbours are
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
nb = [[g.index for e in f.edges for g in e.link_faces if g is not f] for f in bm.faces]
bm.free()
for _ in range(3):
    new = lab.copy()
    for i, q in enumerate(nb):
        if len(q) == 3 and not (KIND == 'asc' and lab[i] == 'gold'):
            b = lab[q[0]]
            m_ = lab[q[1]] if lab[q[1]] == lab[q[2]] else b if b in (lab[q[1]], lab[q[2]]) else lab[i]
            new[i] = m_
    lab = new
# smooth normals with hard edges kept
for p in me.polygons:
    p.use_smooth = True
me.set_sharp_from_angle(angle=math.radians(32))
cn = np.array([tuple(c.vector) for c in me.corner_normals])
for name in sorted(set(lab)):
    f = np.where(lab == name)[0]
    vs, inv = np.unique(tri[f], return_inverse=True)
    m2 = bpy.data.meshes.new('gen_' + name)
    m2.from_pydata(co[vs].tolist(), [], inv.reshape(-1, 3).tolist())
    for p in m2.polygons:
        p.use_smooth = True
    m2.normals_split_custom_set(cn[(f[:, None] * 3 + np.arange(3)).ravel()].tolist())
    ob = bpy.data.objects.new('gen_' + name, m2); bpy.context.scene.collection.objects.link(ob)
    print('LABEL', name, len(f))
bpy.data.objects.remove(o)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('DRESSED', OUT, 'L', round(L, 2), 'W', round(W, 2), 'H', round(HT, 2), 'faces', nf)
