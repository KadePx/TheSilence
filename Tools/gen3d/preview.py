"""Clay turnaround of generated meshes: blender --background --factory-startup --python Tools/gen3d/preview.py -- <out.png> a.glb b.glb ..."""
import bpy, math, sys
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
OUT, files = args[0], args[1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
m = bpy.data.materials.new('clay'); m.use_nodes = True
p = m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value = (.62, .62, .64, 1); p.inputs['Roughness'].default_value = .55
views = (205, 115, 25, 295)
for r, f in enumerate(files):
    bpy.ops.import_scene.gltf(filepath=f)
    o = [x for x in bpy.context.selected_objects if x.type == 'MESH'][0]
    o.data.materials.clear(); o.data.materials.append(m)
    for q in o.data.polygons:
        q.use_smooth = True
    o.data.set_sharp_from_angle(angle=math.radians(40))
    o.parent = None
    print('MESH', f, len(o.data.polygons), [round(v, 2) for v in o.dimensions])
    for c, a in enumerate(views):
        d = o.copy(); sc.collection.objects.link(d)
        d.rotation_mode = 'XYZ'; d.rotation_euler = (o.rotation_euler.x, 0, math.radians(a)) if False else (d.matrix_world.to_euler().x, 0, math.radians(a))
        d.location = (c * 2.3, -r * 2.2, 0)
    bpy.data.objects.remove(o)
cam = bpy.data.cameras.new('c'); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
cam.type = 'ORTHO'
w, h = 2.3 * len(views), 2.2 * len(files)
cam.ortho_scale = w
ctr = Vector(((len(views) - 1) * 1.15, -(len(files) - 1) * 1.1, 0))
e = math.radians(52)
co.location = ctr + Vector((0, -20 * math.cos(e), 20 * math.sin(e))); co.rotation_euler = (math.pi / 2 - e, 0, 0)
for rot, en in (((.8, 0, .7), 3.2), ((-.9, 0, -2.4), .9)):
    l = bpy.data.lights.new('s', 'SUN'); l.energy = en; lo = bpy.data.objects.new('s', l); sc.collection.objects.link(lo); lo.rotation_euler = rot
wd = bpy.data.worlds.new('w'); sc.world = wd; wd.use_nodes = True; wd.node_tree.nodes['Background'].inputs[0].default_value = (.05, .07, .09, 1)
sc.render.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices:
        d.use = d.type != 'CPU'
    sc.cycles.device = 'GPU'
except Exception as ex:
    print(ex)
sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x, sc.render.resolution_y = 1920, int(1920 * h * math.sin(e) / w * 1.12)
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
