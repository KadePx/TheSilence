"""A game ship -> the wreck of one: broken in two at a jagged cut, the halves drifting apart, shards around them.

blender --background --factory-startup --python Tools/gen3d/wreck.py -- <in.fbx> <out.fbx> <seed>

Takes a refined model (refine.py's <name>_low.fbx), so the wreck keeps the ship's paint: same UVs, same textures. The
broken faces get their own part number (vertex colour alpha), so the pixel outlines draw the break. The game darkens
and dulls it (InkHull's _Char).
"""
import bpy, bmesh, math, random, sys
from mathutils import Vector, Matrix

SRC, OUT, SEED = sys.argv[sys.argv.index('--') + 1:][:3]
rnd = random.Random(int(SEED))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=SRC)
meshes = [o for o in sc.objects if o.type == 'MESH']
for o in meshes:                                   # bake transforms, then one mesh: nothing turns on a wreck
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
bpy.ops.object.select_all(action='DESELECT')
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[-1]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
ship = bpy.context.view_layer.objects.active
ship.name = 'wreck'
lo = min(v.co.x for v in ship.data.vertices); hi = max(v.co.x for v in ship.data.vertices)
L = hi - lo


def half(keep_stern, cut, tilt):
    """One half: a copy cut at a slanted, jagged plane, capped, with the cap marked as its own part."""
    o = ship.copy(); o.data = ship.data.copy(); sc.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(o.data)
    n = Vector((1, math.tan(tilt[0]), math.tan(tilt[1]))).normalized()
    res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(cut, 0, 0), plane_no=n,
                                 clear_inner=keep_stern, clear_outer=not keep_stern)
    cut_edges = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
    filled = bmesh.ops.holes_fill(bm, edges=cut_edges, sides=0)['faces']
    bmesh.ops.triangulate(bm, faces=filled)
    # tear the break: the cut's vertices pushed in and out along the keel
    for v in {v for e in cut_edges for v in e.verts}:
        v.co += n * rnd.uniform(-.22, .22) * L / 8
    col = bm.loops.layers.float_color.get('Col') or bm.loops.layers.float_color.new('Col')
    for f in filled:
        for l in f.loops: l[col] = (.5, .5, .5, .93)
    bm.to_mesh(o.data); bm.free()
    return o


cut = lo + L * rnd.uniform(.4, .52)
bow = half(False, cut, (rnd.uniform(-.5, .5), rnd.uniform(-.4, .4)))
stern = half(True, cut, (rnd.uniform(-.5, .5), rnd.uniform(-.4, .4)))
bpy.data.objects.remove(ship)
# drift apart: the bow away along the keel and turned, both rolled over a little
bow.matrix_world = (Matrix.Translation((-L * .12, rnd.uniform(-.4, .4) * L / 8, rnd.uniform(-.3, .1)))
                    @ Matrix.Rotation(math.radians(rnd.uniform(14, 30) * rnd.choice((-1, 1))), 4, 'Z')
                    @ Matrix.Rotation(math.radians(rnd.uniform(-35, 35)), 4, 'X'))
stern.matrix_world = Matrix.Rotation(math.radians(rnd.uniform(-20, 20)), 4, 'X') @ Matrix.Rotation(math.radians(rnd.uniform(-6, 6)), 4, 'Z')

# shards of hull between and around the halves: small broken plates in the ship's darkest paint
uv_dark = None
me = stern.data
for poly in me.polygons:                          # the paint under a cap face is as good as any for a burnt shard
    if me.color_attributes['Col'].data[poly.loop_start].color[3] > .9:
        uv_dark = me.uv_layers['Tex'].data[poly.loop_start].uv.copy(); break
bm = bmesh.new()
for i in range(rnd.randint(9, 14)):
    r = L * rnd.uniform(.015, .04)
    s = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
    vs = s['verts']
    k = Vector((rnd.uniform(.6, 1.6), rnd.uniform(.6, 1.6), rnd.uniform(.25, .6)))   # flat, like torn plating
    rot = Matrix.Rotation(rnd.uniform(0, 6.3), 3, Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized())
    at = Vector((cut + rnd.gauss(0, L * .12) - L * .06, rnd.gauss(0, L * .1), rnd.gauss(0, L * .05)))
    for v in vs:
        v.co = rot @ Vector((v.co.x * k.x, v.co.y * k.y, v.co.z * k.z)) + at
shards = bpy.data.meshes.new('shards'); bm.to_mesh(shards); bm.free()
uv = shards.uv_layers.new(name='Tex'); kind = shards.uv_layers.new(name='Kind')
for l in uv.data: l.uv = uv_dark or (.5, .5)
for l in kind.data: l.uv = (1 / 8 + .03, 1.0)
vc = shards.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
for l in vc.data: l.color = (.5, .5, .5, .97)
so = bpy.data.objects.new('shards', shards); sc.collection.objects.link(so)

bpy.ops.object.select_all(action='DESELECT')
for o in (stern, bow, so): o.select_set(True)
bpy.context.view_layer.objects.active = stern
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
w = bpy.context.view_layer.objects.active
w.name = 'wreck'
# centre it on its middle, sitting on the plane
c = [v.co for v in w.data.vertices]
mid = Vector(((max(v.x for v in c) + min(v.x for v in c)) / 2, (max(v.y for v in c) + min(v.y for v in c)) / 2, (max(v.z for v in c) + min(v.z for v in c)) / 2))
w.data.transform(Matrix.Translation(-mid))
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y',
                         bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='OFF', use_custom_props=False)
print('WRECK', OUT, len(w.data.polygons), round(L, 2))
