"""Render turnaround + wireframe + posed previews of a rigged character .blend.
blender -b <work.blend> --python preview.py -- <outprefix> [UAL2.glb action frame]"""
import bpy, sys, math, os
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]
prefix = argv[0]
sce = bpy.context.scene
sce.render.engine = 'BLENDER_EEVEE'
sce.render.resolution_x, sce.render.resolution_y = 520, 860
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
if len(argv) >= 4:
    ual, action, frame = argv[1], argv[2], int(argv[3])
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=ual)
    other = [o for o in bpy.data.objects if o not in before]
    act = bpy.data.actions[action]
    arm.animation_data_create(); arm.animation_data.action = act
    if hasattr(arm.animation_data,'action_slot') and act.slots: arm.animation_data.action_slot = act.slots[0]
    sce.frame_set(frame)
    for o in other: o.hide_render = True; o.hide_viewport = True
w = bpy.data.worlds.new('w'); w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.35, 0.36, 0.4, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.2
sce.world = w
for n, (rot, e) in {'k': ((0.9, 0.1, 0.6), 3.0), 'f': ((1.2, 0.1, -2.5), 1.2)}.items():
    l = bpy.data.objects.new(n, bpy.data.lights.new(n, 'SUN')); l.data.energy = e; l.rotation_euler = rot; sce.collection.objects.link(l)
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sce.collection.objects.link(cam); sce.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = float(os.environ.get('ORTHO', 2.15))
_wired=[]
def make_wire():
    if _wired: return
    dark=bpy.data.materials.new('dark'); dark.use_nodes=True; dark.node_tree.nodes['Principled BSDF'].inputs[0].default_value=(0.03,0.03,0.035,1)
    white=bpy.data.materials.new('white'); white.use_nodes=True
    n=white.node_tree.nodes; n.clear(); e=n.new('ShaderNodeEmission'); o=n.new('ShaderNodeOutputMaterial'); white.node_tree.links.new(e.outputs[0],o.inputs[0])
    for m in meshes:
        m.data.materials.clear(); m.data.materials.append(dark)
        w=m.copy(); w.data=m.data.copy(); sce.collection.objects.link(w); w.parent=m.parent; w.matrix_parent_inverse=m.matrix_parent_inverse
        for md in list(w.modifiers):
            if md.type!='ARMATURE': w.modifiers.remove(md)
        wm=w.modifiers.new('wf','WIREFRAME'); wm.thickness=0.0012; wm.use_replace=False
        w.data.materials.clear(); w.data.materials.append(white); wm.material_offset=0
        _wired.append(w)
def shot(name, azimuth, wire=False, zc=0.92, hide_arm=True):
    d = 6
    cam.location = Vector((math.sin(azimuth) * d, -math.cos(azimuth) * d, zc))
    cam.rotation_euler = (math.pi / 2, 0, azimuth)
    for m in meshes:
        for mod in list(m.modifiers):
            pass
    sce.render.filepath = f'{prefix}_{name}.png'
    sce.render.engine = 'BLENDER_EEVEE'
    if wire:
        make_wire()
    bpy.ops.render.render(write_still=True)
shot('front', 0); shot('side', math.pi / 2); shot('back', math.pi); shot('wire', 0, wire=True)
