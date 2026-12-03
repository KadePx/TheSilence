"""Faceted stones for the battle's rock fields: few, large flat faces, which read as clean shapes when drawn as pixels.

blender --background --factory-startup --python Tools/gen3d/stones.py -- <out folder>

Writes stone_0.fbx .. stone_2.fbx: a chunky boulder, a long shard and a split slab. Vertex colour is the stone's grey-blue,
a little different per face; alpha is the part number (one part, so the outline goes round the outside only).
UV0 is (material kind / 8, contact shading): matte, fully lit.
"""
import bpy, bmesh, os, random, sys
from mathutils import Vector, Matrix

OUT = sys.argv[sys.argv.index('--') + 1:][0]
os.makedirs(OUT, exist_ok=True)
STONE = [(.050, .058, .085), (.065, .072, .105), (.040, .045, .066), (.080, .082, .115), (.058, .050, .085)]   # linear: cold slate, like the old rocks


def stone(name, seed, stretch, cuts):
    rnd = random.Random(seed)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1)
    for v in bm.verts:                                   # knock it out of round
        v.co *= rnd.uniform(.78, 1.15)
        v.co = Vector((v.co.x * stretch[0], v.co.y * stretch[1], v.co.z * stretch[2]))
    for _ in range(cuts):                                # sheared faces, as if split off something larger
        n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-.6, 1))).normalized()
        d = rnd.uniform(.35, .7) * max(stretch)
        res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=n * d, plane_no=n, clear_outer=True)
        edges = [e for e in res['geom_cut'] if isinstance(e, bmesh.types.BMEdge)]
        bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    uv = bm.loops.layers.uv.new('UVMap')
    col = bm.loops.layers.float_color.new('Col')
    for f in bm.faces:
        c = rnd.choice(STONE)
        k = rnd.uniform(.9, 1.1)
        for l in f.loops:
            l[uv].uv = (.03, 1.0)
            l[col] = (c[0] * k, c[1] * k, c[2] * k, .5)
    lo = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= lo * .6                                # sits a little into the plane
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = False
    o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, object_types={'MESH'}, colors_type='LINEAR', add_leaf_bones=False,
                             bake_anim=False, axis_forward='-Z', axis_up='Y', bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL',
                             mesh_smooth_type='FACE', use_custom_props=False)
    print('STONE', name, len(me.polygons))


stone('stone_0', 3, (1.1, 1.0, .85), 3)        # boulder
stone('stone_1', 8, (1.7, .65, .7), 2)         # shard
stone('stone_2', 21, (1.2, 1.1, .5), 4)        # slab
