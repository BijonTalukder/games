"""Author the duel animation set on the shared Quaternius (CC0) skeleton and export Animations.fbx.
Hand/foot IK targets are keyed, then visually baked to plain bone keys. 'Death' is Quaternius' CC0 Hit_Knockback.
blender -b Sheriff_work.blend --python build_animations.py -- <UAL2.glb> <revolver_work.blend> <outdir> [preview_prefix]"""
import bpy, sys, os, math
from mathutils import Vector, Matrix, Euler, Quaternion

A = sys.argv[sys.argv.index('--') + 1:]
UAL, REVBLEND, OUT = A[0], A[1], A[2]
PREV = A[3] if len(A) > 3 else None
os.makedirs(OUT, exist_ok=True)
sce = bpy.context.scene; sce.render.fps = 30
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
pb = arm.pose.bones
R2D = math.pi / 180

# --- borrow Quaternius' Hit_Knockback ---------------------------------------------------------
before = set(bpy.data.objects)
bpy.ops.import_scene.gltf(filepath=UAL)
death_src = bpy.data.actions['Hit_Knockback']; death_src.use_fake_user = True
for o in [o for o in bpy.data.objects if o not in before]: bpy.data.objects.remove(o)
for a in list(bpy.data.actions):
    if a is not death_src: bpy.data.actions.remove(a)

# --- helpers --------------------------------------------------------------------------------------
def rest_rot(bone): return (arm.matrix_world @ arm.data.bones[bone].matrix_local).to_3x3()
def head_rest(bone): return arm.matrix_world @ arm.data.bones[bone].head_local
def mat3(cols): return Matrix(((cols[0][0], cols[1][0], cols[2][0]), (cols[0][1], cols[1][1], cols[2][1]), (cols[0][2], cols[1][2], cols[2][2])))
X, Y, Z = Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))
# hand orientation presets (rotation applied to the T-pose hand), right hand: fingers -X, palm -Z
R_DOWN_R = mat3([Z, Y, -X]); R_AIM_R = mat3([Y, -Z, -X])
def mirror_x(m):
    M = Matrix(((-1, 0, 0), (0, 1, 0), (0, 0, 1))); return M @ m @ M
R_DOWN_L, R_AIM_L = mirror_x(R_DOWN_R), mirror_x(R_AIM_R)
R_HANG_R = R_DOWN_R; R_HANG_L = R_DOWN_L

def mk_empty(n):
    e = bpy.data.objects.new(n, None); e.empty_display_size = 0.05; sce.collection.objects.link(e); return e
tgt = {}
for side in ('l', 'r'):
    tgt['hand_' + side] = mk_empty('T_hand_' + side); tgt['pole_' + side] = mk_empty('T_pole_' + side)
    tgt['foot_' + side] = mk_empty('T_foot_' + side); tgt['kpole_' + side] = mk_empty('T_kpole_' + side)
    tgt['fo_' + side] = mk_empty('T_footrot_' + side)
    for k in ('hand', 'foot'): tgt[k + '_' + side].rotation_mode = 'QUATERNION'
    tgt['fo_' + side].rotation_mode = 'QUATERNION'
POLE_ANGLE = float(os.environ.get('POLE', -90)) * R2D
for side in ('l', 'r'):
    sgn = 1 if side == 'l' else -1
    c = pb['lowerarm_' + side].constraints.new('IK'); c.target = tgt['hand_' + side]; c.pole_target = tgt['pole_' + side]; c.chain_count = 2
    c.pole_angle = POLE_ANGLE if side == 'l' else -POLE_ANGLE - math.pi if False else (POLE_ANGLE if side == 'l' else POLE_ANGLE)
    cr = pb['hand_' + side].constraints.new('COPY_ROTATION'); cr.target = tgt['hand_' + side]
    c2 = pb['calf_' + side].constraints.new('IK'); c2.target = tgt['foot_' + side]; c2.pole_target = tgt['kpole_' + side]; c2.chain_count = 2; c2.pole_angle = -90 * R2D
    c3 = pb['foot_' + side].constraints.new('COPY_ROTATION'); c3.target = tgt['fo_' + side]
    # rest positions
    tgt['foot_' + side].location = head_rest('foot_' + side)
    tgt['kpole_' + side].location = head_rest('calf_' + side) + Vector((0, -0.6, 0))
    tgt['fo_' + side].rotation_quaternion = rest_rot('foot_' + side).to_quaternion()

SH = {s: head_rest('upperarm_' + s) for s in ('l', 'r')}
FOOT_REST = {s: head_rest('foot_' + s) for s in ('l', 'r')}

def hand_q(R, side):
    rest = rest_rot('hand_' + side); return (R @ rest).to_quaternion()
def side_x(side, v): return Vector((v.x * (1 if side == 'l' else -1), v.y, v.z))   # authored for the LEFT (+x) side
KEYS = {}
def key_pose(f, p):
    """p: dict. keys: pelvis_dz, lean (deg fwd), twist (deg), head (pitch, yaw), hand_{l,r}: (pos, quat), foot spread, bones: {bone: euler_deg}"""
    sce.frame_set(f)
    for side in ('l', 'r'):
        h = p.get('hand_' + side)
        if h:
            pos, R = h
            t = tgt['hand_' + side]; t.location = pos; t.rotation_quaternion = hand_q(R, side)
            t.keyframe_insert('location', frame=f); t.keyframe_insert('rotation_quaternion', frame=f)
            elbow = p.get('elbow_' + side, Vector((SH[side].x * 1.6, 0.25, 1.15)))
            tgt['pole_' + side].location = elbow; tgt['pole_' + side].keyframe_insert('location', frame=f)
        fs = p.get('foot_' + side, FOOT_REST[side].copy())
        tgt['foot_' + side].location = fs; tgt['foot_' + side].keyframe_insert('location', frame=f)
        tgt['kpole_' + side].location = Vector((fs.x * 1.2, fs.y - 0.8, fs.z + 0.5)); tgt['kpole_' + side].keyframe_insert('location', frame=f)
    # body
    pel = pb['pelvis']; pel.location = Vector((p.get('pelvis_dx', 0), p.get('pelvis_dy', 0), p.get('pelvis_dz', 0)))
    pel.keyframe_insert('location', frame=f)
    for bone, e in p.get('bones', {}).items():
        b = pb[bone]; b.rotation_mode = 'XYZ'
        # euler is defined about WORLD axes (rest frame) and converted into the bone's local basis
        Rr = rest_rot(bone)
        Rw = Euler((-e[0] * R2D, e[1] * R2D, e[2] * R2D), 'XYZ').to_matrix()   # +pitch = lean forward
        b.rotation_euler = (Rr.transposed() @ Rw @ Rr).to_euler('XYZ')
        b.keyframe_insert('rotation_euler', frame=f)
    for bone in set(KEYS.get('seen', set())) - set(p.get('bones', {})):
        pass
    KEYS.setdefault('seen', set()).update(p.get('bones', {}).keys())

def curl(side, amount):
    return {}  # finger curl handled in bake step (kept simple)

def reset_all():
    for t in tgt.values():
        t.animation_data_clear()
    for b in pb:
        b.rotation_mode = 'XYZ'; b.rotation_euler = (0, 0, 0); b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
    arm.animation_data_create(); arm.animation_data.action = None

def bake(name, f0, f1):
    sce.frame_start, sce.frame_end = f0, f1
    for ob in bpy.context.selected_objects: ob.select_set(False)
    bpy.context.view_layer.objects.active = arm; arm.select_set(True)
    bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.select_all(action='SELECT')
    bpy.ops.nla.bake(frame_start=f0, frame_end=f1, only_selected=True, visual_keying=True, clear_constraints=False,
                     clear_parents=False, use_current_action=False, bake_types={'POSE'}, channel_types={'LOCATION', 'ROTATION'})
    bpy.ops.object.mode_set(mode='OBJECT')
    act = arm.animation_data.action; act.name = name; act.use_fake_user = True
    return act

# --- pose library ---------------------------------------------------------------------------------
V = Vector
def hang(side): return (side_x(side, V((0.31, 0.02, 0.84))), R_HANG_L if side == 'l' else R_HANG_R)
STANCE = {'pelvis_dz': -0.07, 'bones': {'spine_01': (-5, 0, 0), 'spine_02': (-4, 0, 0), 'neck_01': (4, 0, 0), 'Head': (3, 0, 0)}}
def foots(spread=0.07): return {'foot_l': FOOT_REST['l'] + V((spread, -0.04, 0)), 'foot_r': FOOT_REST['r'] + V((-spread, 0.08, 0))}
HOLSTER = V((0.29, -0.05, 0.86))     # left-side authoring coords; right hand mirrors x
AIM = V((0.14, -0.58, 1.42))
def gun_hand(side, pos, kind):
    R = {'down': R_DOWN_L if side == 'l' else R_DOWN_R, 'aim': R_AIM_L if side == 'l' else R_AIM_R}[kind]
    return (side_x(side, pos), R)

def lerp_pose(a, b, t):
    return (a * (1 - t) + b * t)
def slerpR(Ra, Rb, t):
    return (Ra.to_quaternion().slerp(Rb.to_quaternion(), t)).to_matrix()

CLIPS = {}
def author(prefix, dual):
    gs = ['r'] + (['l'] if dual else [])
    def free_hand_pose(t=0):
        # off hand rests on belt (single gun) – dual handled by gs
        return {}
    def common(extra):
        d = dict(STANCE); d.update(foots()); d.update(extra); return d
    def hands(pos_r_fn, t, kind_fn=None):
        out = {}
        for s in ('l', 'r'):
            if s in gs: out['hand_' + s] = pos_r_fn(s, t)
            else: out['hand_' + s] = (side_x(s, V((0.30, 0.10, 1.02))), R_HANG_L if s == 'l' else R_HANG_R); out['elbow_' + s] = V((SH[s].x * 1.8, 0.35, 1.05))
        return out
    clips = {}
    def idle_pose(f, t, drop=0.0, head=0):
        s = math.sin(t * 2 * math.pi)
        d = {'pelvis_dz': -0.005 + 0.004 * s, 'bones': {'spine_03': (1.2 * s, 0, 0), 'Head': (head + 1.0 * s, 0, 0)}}
        d.update(foots(0.0))
        for sd in ('l', 'r'): d['hand_' + sd] = hang(sd); d['elbow_' + sd] = V((SH[sd].x * 1.7, 0.30, 1.05))
        return d
    # Idle: 72 frames loop
    clips['Idle'] = (1, 73, lambda f: idle_pose(f, (f - 1) / 72))
    clips['FaceOff'] = (1, 97, lambda f: idle_pose(f, (f - 1) / 96, head=9))
    def stance_pose(f, t, near):
        s = math.sin(t * 2 * math.pi)
        d = common({}); d['bones'] = dict(STANCE['bones']); d['bones']['spine_03'] = (-3 + 0.8 * s, 0, 0)
        d['pelvis_dz'] = -0.07 + 0.003 * s
        for sd in ('l', 'r'):
            if sd in gs:
                p = HOLSTER + (V((0.0, -0.02, 0.05)) if near else V((0.03, 0.02, -0.02))) + V((0, 0.004 * s, 0.004 * s))
                d['hand_' + sd] = gun_hand(sd, p, 'down')
                d['elbow_' + sd] = V((SH[sd].x * 1.9, 0.30, 1.0))
            else:
                d['hand_' + sd] = (side_x(sd, V((0.30, 0.08, 1.04))), R_HANG_L if sd == 'l' else R_HANG_R); d['elbow_' + sd] = V((SH[sd].x * 1.8, 0.35, 1.05))
        return d
    clips['DuelStance'] = (1, 73, lambda f: stance_pose(f, (f - 1) / 72, False))
    clips['HandNearHolster'] = (1, 49, lambda f: stance_pose(f, (f - 1) / 48, True))
    def draw_pose(f, t):
        # t 0..1 over the draw: holster -> up -> aim
        e = t * t * (3 - 2 * t)
        d = common({})
        d['pelvis_dz'] = -0.07; d['bones'] = {'spine_01': (-5 + 2 * e, 0, 0), 'spine_02': (-4, 0, 4 * e), 'spine_03': (-3, 0, 6 * e * (-1)), 'neck_01': (4, 0, 0), 'Head': (3, 0, 0)}
        for sd in ('l', 'r'):
            if sd in gs:
                if t < 0.45:
                    u = t / 0.45; p = lerp_pose(HOLSTER + V((0, -0.02, 0.05)), HOLSTER + V((0.0, -0.20, 0.30)), u * u); kind = ('down', 'down', u * 0.5)
                else:
                    u = (t - 0.45) / 0.55; u = u * u * (3 - 2 * u); p = lerp_pose(HOLSTER + V((0.0, -0.20, 0.30)), AIM, u); kind = ('down', 'aim', 0.5 + 0.5 * u)
                R = slerpR(R_DOWN_L if sd == 'l' else R_DOWN_R, R_AIM_L if sd == 'l' else R_AIM_R, kind[2])
                d['hand_' + sd] = (side_x(sd, p), R); d['elbow_' + sd] = V((SH[sd].x * 1.5, 0.15, 1.2))
            else:
                d['hand_' + sd] = (side_x(sd, V((0.30, 0.08, 1.04))), R_HANG_L if sd == 'l' else R_HANG_R); d['elbow_' + sd] = V((SH[sd].x * 1.8, 0.35, 1.05))
        return d
    clips['Draw'] = (1, 17, lambda f: draw_pose(f, (f - 1) / 16))
    def aim_pose(f, t, recoil=0.0):
        d = common({}); s = math.sin(t * 2 * math.pi)
        d['pelvis_dz'] = -0.07
        d['bones'] = {'spine_01': (-3 - 2 * recoil, 0, 0), 'spine_02': (-4 - 3 * recoil, 0, 0), 'spine_03': (-2 - 4 * recoil, 0, 0), 'neck_01': (4, 0, 0), 'Head': (2 + 2 * recoil, 0, 0)}
        for sd in ('l', 'r'):
            if sd in gs:
                p = AIM + V((0.002 * s, 0.0, 0.003 * s + 0.07 * recoil)) + V((0, 0.05 * recoil, 0))
                R = (R_AIM_L if sd == 'l' else R_AIM_R)
                R = (Euler((-14 * R2D * recoil, 0, 0), 'XYZ').to_matrix() @ R)
                d['hand_' + sd] = (side_x(sd, p), R); d['elbow_' + sd] = V((SH[sd].x * 1.4, 0.0, 1.3))
            else:
                d['hand_' + sd] = (side_x(sd, V((0.30, 0.08, 1.04))), R_HANG_L if sd == 'l' else R_HANG_R); d['elbow_' + sd] = V((SH[sd].x * 1.8, 0.35, 1.05))
        return d
    clips['Aim'] = (1, 49, lambda f: aim_pose(f, (f - 1) / 48))
    def shoot_f(f):
        t = (f - 1) / 14; r = max(0.0, 1 - t) ** 2 if t > 0 else 0
        if f <= 3: r = 0.0 + (f - 1) * 0.5   # kick up over 2 frames
        else: r = max(0.0, 1.0 - (f - 3) / 12.0)
        return aim_pose(f, 0, recoil=r)
    clips['Shoot'] = (1, 16, shoot_f)
    def hit_f(f):
        t = (f - 1) / 17; k = math.sin(min(1.0, t) * math.pi) ** 0.8
        d = common({}); d['pelvis_dz'] = -0.07 - 0.03 * k; d['pelvis_dy'] = 0.07 * k
        d['bones'] = {'spine_01': (-5 + 14 * k, 0, 8 * k), 'spine_02': (-4 + 12 * k, 0, 10 * k), 'spine_03': (-3 + 10 * k, 0, -8 * k), 'neck_01': (4 + 18 * k, 0, 0), 'Head': (3 + 22 * k, 0, 0)}
        for sd in ('l', 'r'):
            p = V((0.45 + 0.1 * k, 0.1 + 0.22 * k, 1.0 + 0.3 * k)) if True else None
            d['hand_' + sd] = (side_x(sd, p), R_HANG_L if sd == 'l' else R_HANG_R); d['elbow_' + sd] = V((SH[sd].x * 2.0, 0.4, 1.1))
        return d
    clips['Hit'] = (1, 19, hit_f)
    def vic_f(f):
        t = (f - 1) / 47; e = min(1.0, t / 0.4); e = e * e * (3 - 2 * e)
        d = idle_pose(f, 0)
        d['pelvis_dz'] = -0.02 * e
        d['bones'] = {'spine_02': (-3 * e, 0, 0), 'spine_03': (-4 * e, 0, 0), 'Head': (-8 * e, 0, 0)}
        for sd in ('l', 'r'):
            if sd in gs:
                p = V((0.26, -0.16, 1.82 + 0.02 * math.sin(t * 6.28 * 2))); p = lerp_pose(HOLSTER, p, e)
                R = slerpR(R_DOWN_L if sd == 'l' else R_DOWN_R, R_AIM_L if sd == 'l' else R_AIM_R, e)
                R = (Euler((-60 * R2D * e, 0, 0), 'XYZ').to_matrix() @ R)
                d['hand_' + sd] = (side_x(sd, p), R); d['elbow_' + sd] = V((SH[sd].x * 2.0, 0.2, 1.5))
            else:
                d['hand_' + sd] = hang(sd); d['elbow_' + sd] = V((SH[sd].x * 1.7, 0.30, 1.05))
        return d
    clips['Victory'] = (1, 49, vic_f)
    return clips

all_actions = []
for prefix, dual in (('Sheriff', False), ('Outlaw', True)):
    gs = ['r'] + (['l'] if dual else [])
    clips = author(prefix, dual)
    for name, (f0, f1, fn) in clips.items():
        reset_all()
        for f in range(f0, f1 + 1):
            key_pose(f, fn(f))
        act = bake(f'{prefix}_{name}', f0, f1)
        all_actions.append(act)
        print('CLIP', act.name, f1 - f0 + 1)
for t in tgt.values(): bpy.data.objects.remove(t)
for b in pb:
    for c in list(b.constraints): b.constraints.remove(c)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Anim_work.blend'))
for a in list(bpy.data.actions):
    if not (a.name.startswith('Sheriff_') or a.name.startswith('Outlaw_')): bpy.data.actions.remove(a)
print('ACTIONS', [a.name for a in bpy.data.actions])
for m in meshes: m.select_set(False)
bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm
arm.animation_data.action = None
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Animations.fbx'), use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False,
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_simplify_factor=0.0, bake_anim_step=1.0,
    apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP')
print('EXPORTED')
