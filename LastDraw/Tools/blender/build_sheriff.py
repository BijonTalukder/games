"""Build the rigged, decimated Sheriff from CC-BY 'Cowboy - western 01' (ALTEREGO).
Rig: Quaternius UAL2 (CC0) skeleton; skin weights transferred from the Quaternius mannequin.
Usage: blender -b --python build_sheriff.py -- <western01.glb> <UAL2_Standard.glb> <outdir> [target_tris]
Changes made to the original: merged, decimated, re-skinned to a humanoid skeleton, textures kept (1024px).
"""
import bpy, sys, os, math
import bmesh
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, UAL, OUT = argv[0], argv[1], argv[2]
TARGET = int(argv[3]) if len(argv) > 3 else 24000
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)

# --- 1. skeleton + mannequin donor ---------------------------------------------------------
bpy.ops.import_scene.gltf(filepath=UAL)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
mann = next(o for o in bpy.data.objects if o.type == 'MESH' and o.name == 'Mannequin')
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o is not mann:
        bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)           # UAL clips are used from the original FBX in Unity

# --- 2. character ---------------------------------------------------------------------------
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=SRC)
new = [o for o in bpy.data.objects if o not in before]
parts = [o for o in new if o.type == 'MESH']
for o in parts:
    o.parent = None
bpy.ops.object.select_all(action='DESELECT')
for o in new:
    if o.type != 'MESH':
        bpy.data.objects.remove(o)
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
# bake the (100x * 0.01) import scale into the geometry
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.object.join()
ch = bpy.context.view_layer.objects.active
ch.name = 'Sheriff_Body'

zmin = min((ch.matrix_world @ v.co).z for v in ch.data.vertices)
for v in ch.data.vertices:
    v.co.z -= zmin
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=0.00005)
bpy.ops.mesh.quads_convert_to_tris()
bpy.ops.object.mode_set(mode='OBJECT')
src_tris = len(ch.data.polygons)

# --- 3. decimate ----------------------------------------------------------------------------
mod = ch.modifiers.new('dec', 'DECIMATE')
mod.decimate_type = 'COLLAPSE'
mod.ratio = min(1.0, TARGET / max(1, src_tris))
mod.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='dec')
ch.data.calc_loop_triangles()
print('TRIS', src_tris, '->', len(ch.data.loop_triangles))

# --- 4. skin weights from the mannequin ------------------------------------------------------
for vg in mann.vertex_groups:
    if vg.name not in ch.vertex_groups:
        ch.vertex_groups.new(name=vg.name)
dt = ch.modifiers.new('wt', 'DATA_TRANSFER')
dt.object = mann
dt.use_vert_data = True
dt.data_types_verts = {'VGROUP_WEIGHTS'}
dt.vert_mapping = 'POLYINTERP_NEAREST'
dt.layers_vgroup_select_src = 'ALL'
dt.layers_vgroup_select_dst = 'NAME'
bpy.ops.object.modifier_apply(modifier='wt')

head = ch.vertex_groups['Head']
HAT_Z = float(os.environ.get('HAT_Z', 1.66))
hat_idx = [v.index for v in ch.data.vertices if v.co.z > HAT_Z]
for vg in ch.vertex_groups:
    vg.remove(hat_idx)
head.add(hat_idx, 1.0, 'REPLACE')

bpy.context.view_layer.objects.active = ch
bpy.ops.object.mode_set(mode='WEIGHT_PAINT')
bpy.ops.object.vertex_group_smooth(group_select_mode='ALL', factor=0.5, repeat=2)
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
bpy.ops.object.mode_set(mode='OBJECT')
# smoothing blurs the hat lock slightly; re-assert it
for vg in ch.vertex_groups:
    vg.remove(hat_idx)
head.add(hat_idx, 1.0, 'REPLACE')

# --- 5. bind -----------------------------------------------------------------------------------
am = ch.modifiers.new('Armature', 'ARMATURE')
am.object = arm
ch.parent = arm
ch.matrix_parent_inverse = arm.matrix_world.inverted()
bpy.data.objects.remove(mann)

# --- 6. export textures + fbx ----------------------------------------------------------------
tex_dir = os.path.join(OUT, 'textures'); os.makedirs(tex_dir, exist_ok=True)
for img in bpy.data.images:
    if img.size[0] and img.name not in ('Render Result',):
        img.filepath_raw = os.path.join(tex_dir, 'Sheriff_' + img.name.replace(' ', '_') + '.png')
        img.file_format = 'PNG'
        img.save()
        print('TEX', img.filepath_raw, img.size[:])
bpy.ops.object.select_all(action='DESELECT')
arm.select_set(True); ch.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Sheriff.fbx'), use_selection=True,
    object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False,
    apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP', mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Sheriff_work.blend'))
print('DONE')
