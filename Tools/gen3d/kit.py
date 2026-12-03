"""Clean one generated part for the ship kit.

blender --background --factory-startup --python Tools/gen3d/kit.py -- <in.glb> <out.blend> <name> <axes> <length> [faces] [mirror] [flip] [noturn]

axes: which way the part's bow and top point in the generated mesh, e.g. "-y+z". The result has its bow along +X, top +Z, is centred, and
carries two smooth attributes the paint uses: "ao" (how deep in a recess) and "edge" (how sharp an outer edge).
"mirror" makes the two sides identical, from the better side (+Y, or -Y with "flip").
"""
import bpy, bmesh, math, sys
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, NAME, AX, LEN = a[0], a[1], a[2], a[3], float(a[4])
FACES = int(a[5]) if len(a) > 5 and a[5].isdigit() else 120000
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
o = [x for x in bpy.context.selected_objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o
o.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
E = {'x': np.array([1, 0, 0]), 'y': np.array([0, 1, 0]), 'z': np.array([0, 0, 1])}
f_ = E[AX[1]] * (1 if AX[0] == '+' else -1)
t_ = E[AX[3]] * (1 if AX[2] == '+' else -1)
s_ = np.cross(t_, f_)
co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
co = np.stack([co @ f_, co @ s_, co @ t_], 1)
# true up the length axis: the generator leaves parts turned a degree or two
xy = co[:, :2] - co[:, :2].mean(0)
w = np.linalg.eigh(xy.T @ xy)[1][:, 1]
ang = math.atan2(w[1], w[0]); ang = ang if abs(ang) < math.pi / 2 else ang - math.copysign(math.pi, ang)
if LEN > 1.5 and abs(ang) < .35 and 'noturn' not in a:
    c, s = math.cos(-ang), math.sin(-ang)
    co[:, :2] = co[:, :2] @ np.array([[c, s], [-s, c]])
    print('TURNED', round(math.degrees(-ang), 1))
lo, hi = co.min(0), co.max(0)
co = (co - (lo + hi) / 2) * (LEN / (hi[0] - lo[0]))
me.vertices.foreach_set('co', co.ravel()); me.update()
bm = bmesh.new(); bm.from_mesh(me)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
seen, parts = set(), []
bm.verts.ensure_lookup_table()
for v in bm.verts:
    if v.index in seen:
        continue
    st, part = [v], []
    seen.add(v.index)
    while st:
        q = st.pop(); part.append(q)
        for e in q.link_edges:
            r = e.other_vert(q)
            if r.index not in seen:
                seen.add(r.index); st.append(r)
    parts.append(part)
big = max(len(p) for p in parts)
bmesh.ops.delete(bm, geom=[v for p in parts if len(p) < big * .02 for v in p], context='VERTS')
if 'mirror' in a:
    sg = -1 if 'flip' in a else 1
    r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(0, sg, 0), clear_inner=True)
    for v in bm.verts:
        if abs(v.co.y) < 1e-4:
            v.co.y = 0
    g = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']
    nv = [x for x in g if isinstance(x, bmesh.types.BMVert)]
    for v in nv:
        v.co.y = -v.co.y
    bmesh.ops.reverse_faces(bm, faces=[x for x in g if isinstance(x, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
bm.to_mesh(me); bm.free()
d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, FACES / len(me.polygons))
bpy.ops.object.modifier_apply(modifier='d')
me = o.data
n = len(me.vertices)
co = np.empty(n * 3); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
vn = np.array([tuple(v.normal) for v in me.vertices])
bvh = BVHTree.FromPolygons([Vector(p) for p in co], [tuple(p.vertices) for p in me.polygons])
dirs = []
for i in range(20):
    h = 1 - (i + .5) / 20; q = i * 2.399963; s = math.sqrt(1 - h * h); dirs.append(Vector((s * math.cos(q), s * math.sin(q), h)))
Z = Vector((0, 0, 1)); R = LEN * .05
ao = np.empty(n)
for i in range(n):
    nn = Vector(vn[i]); r = Z.rotation_difference(nn); p = Vector(co[i]) + nn * LEN * .0015
    ao[i] = 1 - sum(bvh.ray_cast(p, r @ t, R)[0] is not None for t in dirs) / 20
ed = np.empty(len(me.edges) * 2, int); me.edges.foreach_get('vertices', ed); ed = ed.reshape(-1, 2)
e = co[ed[:, 1]] - co[ed[:, 0]]; ln = np.linalg.norm(e, axis=1) + 1e-9
cur, cnt = np.zeros(n), np.zeros(n)
for i, sg in ((0, -1), (1, 1)):
    k = sg * (vn[ed[:, i]] * e).sum(1) / ln
    np.add.at(cur, ed[:, i], k); np.add.at(cnt, ed[:, i], 1)
cur /= np.maximum(cnt, 1)
for arr in (ao, cur):
    for _ in range(2):
        acc = np.zeros(n)
        np.add.at(acc, ed[:, 0], arr[ed[:, 1]]); np.add.at(acc, ed[:, 1], arr[ed[:, 0]])
        arr[:] = .5 * arr + .5 * acc / np.maximum(cnt, 1)
edge = np.clip((cur - np.quantile(cur, .80)) / (np.quantile(cur, .985) - np.quantile(cur, .80) + 1e-9), 0, 1)
for nm, v in (('ao', ao), ('edge', edge)):
    at = me.attributes.new(nm, 'FLOAT', 'POINT'); at.data.foreach_set('value', v.astype(np.float32))
for p in me.polygons:
    p.use_smooth = True
me.set_sharp_from_angle(angle=math.radians(30))
me.materials.clear()
o.name = me.name = 'kit_' + NAME
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('KIT', NAME, 'size', np.round(co.max(0) - co.min(0), 2), 'faces', len(me.polygons), 'bodies', len(parts))
