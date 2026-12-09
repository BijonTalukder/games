"""Export Quaternius' CC0 Hit_Knockback as 'Death' (armature + one action).
blender -b --python export_death.py -- <UAL2_Standard.glb> <outdir>"""
import bpy, sys, os
UAL, OUT = sys.argv[sys.argv.index('--') + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=UAL)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
for o in [o for o in bpy.data.objects if o.type != 'ARMATURE']: bpy.data.objects.remove(o)
keep = bpy.data.actions['Hit_Knockback']
for a in list(bpy.data.actions):
    if a is not keep: bpy.data.actions.remove(a)
keep.name = 'Death'
arm.animation_data_create(); arm.animation_data.action = keep
if hasattr(arm.animation_data, 'action_slot') and keep.slots: arm.animation_data.action_slot = keep.slots[0]
print('DEATH frames', keep.frame_range[:], 'fps', bpy.context.scene.render.fps)
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Death.fbx'), use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP')
print('DONE')
