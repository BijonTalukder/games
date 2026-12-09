"""Convert Poly Haven (CC0) glTF props to FBX for Unity. blender -b --python convert_props.py -- <srcdir> <outdir> id1 id2 ..."""
import bpy, sys, os
a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, ids = a[0], a[1], a[2:]
os.makedirs(OUT, exist_ok=True)
for i in ids:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, i, i + '.gltf'))
    for o in [o for o in bpy.data.objects if o.type != 'MESH']:
        if o.type == 'EMPTY' and o.children: continue
    tris = sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == 'MESH' for p in o.data.polygons)
    print('PROP', i, 'tris', tris, 'mats', [m.name for m in bpy.data.materials])
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, i + '.fbx'), use_selection=True, object_types={'MESH', 'EMPTY'}, add_leaf_bones=False,
        bake_anim=False, apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP')
