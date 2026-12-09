"""Prepare the CC-BY '1851 Colt Navy Revolver' (Steven Jurriaans) for mobile: join, merge, decimate, orient.
blender -b --python build_revolver.py -- <revolver.glb> <outdir> [target_tris]"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
SRC, OUT = sys.argv[sys.argv.index('--') + 1:][:2]
TARGET = int(sys.argv[sys.argv.index('--') + 3]) if len(sys.argv) > sys.argv.index('--') + 3 else 4500
os.makedirs(os.path.join(OUT, 'textures'), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
# the source holds two copies of every part; keep one assembled revolver (the '.001' set + its frame)
KEEP = os.environ.get('REV_SET', 'A')
def in_set(n):
    if n.startswith('Frame_LP'): return n.startswith('Frame_LP.002') if KEEP == 'A' else n.startswith('Frame_LP.003')
    return ('.001' in n) if KEEP == 'A' else ('.001' not in n)
for o in list(meshes):
    if not in_set(o.name): bpy.data.objects.remove(o)
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
print('KEPT', len(meshes))
for o in bpy.data.objects:
    if o.type != 'MESH': o.select_set(False)
for o in meshes: o.parent = None
bpy.ops.object.select_all(action='DESELECT')
for o in bpy.data.objects:
    if o.type != 'MESH': bpy.data.objects.remove(o)
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
g = bpy.context.view_layer.objects.active; g.name = 'Revolver'
ws = np.array([tuple(v.co) for v in g.data.vertices]); mn, mx = ws.min(0), ws.max(0)
print('RAW bounds', mn.round(3), mx.round(3), 'tris', sum(len(p.vertices) - 2 for p in g.data.polygons), 'mats', len(g.data.materials))
dims = mx - mn; print('DIMS', dims.round(3))

bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-4); bpy.ops.object.mode_set(mode='OBJECT')
# orientation: length axis is X, height axis is Y (see DIMS); work out signs from the profile
V = np.array([tuple(v.co) for v in g.data.vertices])
xs = V[:, 0]; lo, hi = xs.min(), xs.max()
def yext(sel): return (V[sel, 1].max() - V[sel, 1].min()) if sel.any() else 0
left = V[:, 0] < lo + 0.25 * (hi - lo); right = V[:, 0] > hi - 0.25 * (hi - lo)
barrel_sign = 1.0 if yext(right) < yext(left) else -1.0     # thin end = barrel
grip_end = left if barrel_sign > 0 else right
up_sign = -1.0 if V[grip_end, 1].mean() > V[:, 1].mean() else 1.0    # grip hangs towards -up
b_o = np.array([barrel_sign, 0, 0]); u_o = np.array([0, up_sign, 0]); s_o = np.cross(b_o, u_o)
b_t = np.array([0, -1, 0]); u_t = np.array([0, 0, 1]); s_t = np.cross(b_t, u_t)
R = np.stack([b_t, u_t, s_t], 1) @ np.stack([b_o, u_o, s_o], 1).T
sc = 0.33 / (hi - lo)
for v in g.data.vertices: v.co = Vector((R @ np.array(v.co)) * sc)
V2 = np.array([tuple(v.co) for v in g.data.vertices]); mn, mx = V2.min(0), V2.max(0)
grip = Vector((0.0, mx[1] - (mx[1] - mn[1]) * 0.16, mn[2] + (mx[2] - mn[2]) * 0.30))
grip.x = (mn[0] + mx[0]) / 2
for v in g.data.vertices: v.co -= grip
muzzle = Vector((((mn[0] + mx[0]) / 2) - grip.x, mn[1] - grip.y, ((mn[2] + mx[2]) / 2 + 0.012) - grip.z))
print('BARREL sign', barrel_sign, 'up', up_sign, 'muzzle', muzzle, 'new dims', (mx - mn).round(3))
# decimate
mod = g.modifiers.new('d1', 'DECIMATE'); mod.decimate_type = 'DISSOLVE'; mod.angle_limit = math.radians(2)
bpy.ops.object.modifier_apply(modifier='d1')
n = len(g.data.polygons)
mod = g.modifiers.new('d2', 'DECIMATE'); mod.decimate_type = 'COLLAPSE'; mod.ratio = min(1.0, TARGET / max(1, sum(len(p.vertices) - 2 for p in g.data.polygons))); mod.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='d2')
print('TRIS', sum(len(p.vertices) - 2 for p in g.data.polygons))
for p in g.data.polygons: p.use_smooth = True
# textures: downscale to 512 and save
for im in bpy.data.images:
    if im.size[0] > 512: im.scale(512, 512)
    im.filepath_raw = os.path.join(OUT, 'textures', 'Revolver_' + im.name.replace(' ', '_') + '.png'); im.file_format = 'PNG'; im.save()
    print('TEX', im.filepath_raw)
for m in g.data.materials: print('MAT', m.name)
m = bpy.data.objects.new('Muzzle', None); bpy.context.scene.collection.objects.link(m); m.location = muzzle; m.parent = g
bpy.ops.object.select_all(action='DESELECT'); g.select_set(True); m.select_set(True); bpy.context.view_layer.objects.active = g
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Revolver.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'}, add_leaf_bones=False, apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP', bake_anim=False)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Revolver_work.blend'))
print('DONE')
