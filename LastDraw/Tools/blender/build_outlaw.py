"""Derive the Outlaw from the rigged Sheriff (CC-BY 'Cowboy - western 01' by ALTEREGO): recolored texture
(black clothes/hat, crimson neck scarf), mirrored 2nd holster, procedurally modelled long-coat skirt.
blender -b Sheriff_work.blend --python build_outlaw.py -- <outdir>"""
import bpy, bmesh, sys, os, math, random
import numpy as np
from mathutils import Vector

def save_png(arr_bottom_up, path):
    h, w = arr_bottom_up.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    rgba = np.ones((h, w, 4), np.float32); rgba[..., :arr_bottom_up.shape[2]] = arr_bottom_up
    im.pixels = rgba.ravel().tolist(); im.filepath_raw = path; im.file_format = 'PNG'; im.save()
    bpy.data.images.remove(im)

OUT = sys.argv[sys.argv.index('--') + 1]
os.makedirs(os.path.join(OUT, 'textures'), exist_ok=True)
ch = bpy.data.objects['Sheriff_Body']; arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
img = bpy.data.images['Image_0']; W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)   # bottom-up rows, matches uv.y*H
bm = bmesh.new(); bm.from_mesh(ch.data); bm.faces.ensure_lookup_table()
uvl = bm.loops.layers.uv.active
HX, HY = 0.0, 0.08

def lum(c): return 0.299 * c[..., 0] + 0.587 * c[..., 1] + 0.114 * c[..., 2]
regions = {k: np.zeros((H, W), bool) for k in ('hat', 'scarf', 'mask', 'shirt', 'vest', 'pants')}

def raster(mask, tri):
    # scanline-free barycentric rasterisation of one uv triangle into mask
    pts = np.array([[u * W, v * H] for u, v in tri])
    x0, y0 = np.floor(pts.min(0)).astype(int) - 1; x1, y1 = np.ceil(pts.max(0)).astype(int) + 1
    x0, y0 = max(x0, 0), max(y0, 0); x1, y1 = min(x1, W - 1), min(y1, H - 1)
    if x1 < x0 or y1 < y0: return
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    a, b, c = pts
    d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(d) < 1e-9: return
    l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
    l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
    l3 = 1 - l1 - l2
    e = -0.08
    m = (l1 >= e) & (l2 >= e) & (l3 >= e)
    mask[y0:y1 + 1, x0:x1 + 1] |= m

for f in bm.faces:
    c = f.calc_center_median(); r = math.hypot(c.x - HX, c.y - HY)
    uv = [l[uvl].uv for l in f.loops]
    u = sum(p.x for p in uv) / 3; v = sum(p.y for p in uv) / 3
    col = px[min(H - 1, int(v * H)), min(W - 1, int(u * W))][:3]
    blue = col[2] >= col[0] - 0.02; orange = col[0] > 0.42 and col[0] - col[2] > 0.18
    key = None
    if c.z > 1.715: key = 'hat'
    elif 1.49 < c.z < 1.545 and abs(c.x) < 0.2 and orange: key = 'scarf'   # neck only: keep the face natural
    # (no face mask: it read as red paint on the cheeks in close-ups)
    elif blue and c.z > 0.98: key = 'shirt'
    elif 1.06 < c.z <= 1.52 and abs(c.x) < 0.30 and not (blue and col[2] > 0.5): key = 'vest'
    elif blue and c.z <= 0.98 and c.z > 0.40: key = 'pants'
    if key: raster(regions[key], [(p.x, p.y) for p in uv])

def dilate(m, n):
    for _ in range(n):
        m = m | np.roll(m, 1, 0) | np.roll(m, -1, 0) | np.roll(m, 1, 1) | np.roll(m, -1, 1)
    return m
for k in ('scarf', 'mask'):
    regions[k] = dilate(regions[k], 3)
regions['mask'] &= ~regions['hat']
out = px.copy(); L = lum(px[..., :3])
def tint(key, base, gain, offset, tintc=(1, 1, 1)):
    m = regions[key]
    for i in range(3): out[..., i] = np.where(m, np.clip(offset + gain * L, 0, 1) * tintc[i] * base[i], out[..., i])
tint('hat', (1, 1, 1), 0.28, 0.03)
tint('shirt', (1, 1, 1), 0.30, 0.04, (0.95, 0.95, 1.0))
tint('vest', (1, 1, 1), 0.34, 0.035, (0.9, 0.92, 1.0))
tint('pants', (1, 1, 1), 0.30, 0.05, (0.95, 0.95, 1.0))
for k in ('scarf', 'mask'):
    m = regions[k]; Ln = np.clip(L * 1.5, 0.15, 1.0)
    out[..., 0] = np.where(m, 0.62 * Ln + 0.06, out[..., 0]); out[..., 1] = np.where(m, 0.04 * Ln, out[..., 1]); out[..., 2] = np.where(m, 0.07 * Ln, out[..., 2])
# silver pinstripes on the vest
ys, xs = np.mgrid[0:H, 0:W]
stripe = ((xs % 9) == 0) & regions['vest']
for i in range(3): out[..., i] = np.where(stripe, np.clip(out[..., i] + 0.22, 0, 1), out[..., i])
save_png(out[..., :3], os.path.join(OUT, 'textures', 'Outlaw_Image_0.png'))
print('REGIONS', {k: int(v.sum()) for k, v in regions.items()})

# --- second holster: mirror leather faces on the right hip to the left hip ---------------------
def leather(col): return (not (col[2] >= col[0] - 0.02)) and col[0] < 0.40
sel = []
for f in bm.faces:
    c = f.calc_center_median()
    if -0.36 < c.x < -0.15 and 0.55 < c.z < 0.97 and -0.14 < c.y < 0.12:
        uv = [l[uvl].uv for l in f.loops]; u = sum(p.x for p in uv) / 3; v = sum(p.y for p in uv) / 3
        if leather(px[min(H - 1, int(v * H)), min(W - 1, int(u * W))][:3]): sel.append(f)
print('HOLSTER faces', len(sel))
dup = bmesh.ops.duplicate(bm, geom=sel)
newv = [g for g in dup['geom'] if isinstance(g, bmesh.types.BMVert)]
newf = [g for g in dup['geom'] if isinstance(g, bmesh.types.BMFace)]
for v in newv: v.co.x = -v.co.x
bmesh.ops.reverse_faces(bm, faces=newf)
dl = bm.verts.layers.deform.active
names = {vg.index: vg.name for vg in ch.vertex_groups}; idx = {vg.name: vg.index for vg in ch.vertex_groups}
def mirror(n):
    return n[:-2] + '_r' if n.endswith('_l') else (n[:-2] + '_l' if n.endswith('_r') else n)
for v in newv:
    old = dict(v[dl].items()); v[dl].clear()
    for gi, w in old.items(): v[dl][idx[mirror(names[gi])]] = w
bm.to_mesh(ch.data); bm.free()
mat = ch.data.materials[0]
for n in mat.node_tree.nodes:
    if n.type == 'TEX_IMAGE':
        n.image = bpy.data.images.load(os.path.join(OUT, 'textures', 'Outlaw_Image_0.png'))
ch.name = 'Outlaw_Body'

# --- long-coat skirt ---------------------------------------------------------------------------
random.seed(4)
segs, rings = 28, 7
z_top, z_hem = 1.00, 0.34
bmk = bmesh.new(); grid = []
for ri in range(rings):
    t = ri / (rings - 1); z = z_top + (z_hem - z_top) * t
    rx = 0.25 + 0.15 * t ** 1.2; ry = 0.20 + 0.09 * t ** 1.2
    row = []
    for si in range(segs):
        a = si / segs * 2 * math.pi
        # slit at the front (-Y): skip handled by not bridging that gap
        wob = 1 + (0.035 * math.sin(a * 5 + t * 3) * t)
        row.append(bmk.verts.new((math.sin(a) * rx * wob, -math.cos(a) * ry * wob, z - (0.02 * random.random() * t))))
    grid.append(row)
# angle a=0 -> +Y?? keep ring symmetric about x; orient slit toward -Y (front)
front_gap = set()
for si in range(segs):
    a = si / segs * 2 * math.pi
    if math.cos(a) > 0.80: front_gap.add(si)   # a=0 -> y=-ry = front (-Y)
for ri in range(rings - 1):
    for si in range(segs):
        sj = (si + 1) % segs
        if si in front_gap and sj in front_gap: continue
        bmk.faces.new((grid[ri][si], grid[ri][sj], grid[ri + 1][sj], grid[ri + 1][si]))
uvk = bmk.loops.layers.uv.new('UVMap')
for f in bmk.faces:
    for l in f.loops:
        l[uvk].uv = (l.vert.co.x * 1.6 + l.vert.co.y * 1.1, l.vert.co.z * 2.0)
dk = bmk.verts.layers.deform.new()
gi = lambda n: idx[n]
for v in bmk.verts:
    t = (z_top - v.co.z) / (z_top - z_hem); t = max(0.0, min(1.0, t))
    wt = min(1.0, t ** 0.9 * 1.15)
    side = 1 if v.co.x >= 0 else -1                     # +x is the character's left (_l)
    s = min(1.0, abs(v.co.x) / 0.12)
    wl = wt * (0.5 + 0.5 * s * side); wr = wt - wl
    v[dk][gi('pelvis')] = max(0.0, 1.0 - wt)
    v[dk][gi('thigh_l')] = wl; v[dk][gi('thigh_r')] = wr
sk_mesh = bpy.data.meshes.new('Outlaw_Coat'); bmk.to_mesh(sk_mesh); bmk.free()
sk = bpy.data.objects.new('Outlaw_Coat', sk_mesh); bpy.context.scene.collection.objects.link(sk)
for vg in ch.vertex_groups: sk.vertex_groups.new(name=vg.name)
# deform layer needs group order identical to ch (it is, created in same order)
sol = sk.modifiers.new('sol', 'SOLIDIFY'); sol.thickness = 0.012; sol.offset = 1
bpy.context.view_layer.objects.active = sk
bpy.ops.object.modifier_apply(modifier='sol')
for p in sk.data.polygons: p.use_smooth = True
# cloth texture
rng = np.random.default_rng(3); n = 512
base = 0.045 + 0.03 * rng.random((n, n)); warp = ((np.arange(n)[:, None] // 2) % 2) ^ ((np.arange(n)[None, :] // 2) % 2)
cloth = np.clip(base + 0.015 * warp, 0, 1)
cimg = np.stack([cloth * 1.0, cloth * 1.02, cloth * 1.08, np.ones_like(cloth)], -1)
save_png(cimg, os.path.join(OUT, 'textures', 'Outlaw_Coat.png'))
cm = bpy.data.materials.new('Outlaw_Coat'); cm.use_nodes = True
cm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.92
ti = cm.node_tree.nodes.new('ShaderNodeTexImage'); ti.image = bpy.data.images.load(os.path.join(OUT, 'textures', 'Outlaw_Coat.png'))
cm.node_tree.links.new(ti.outputs[0], cm.node_tree.nodes['Principled BSDF'].inputs[0]); sk.data.materials.append(cm)
sk.parent = arm; sk.matrix_parent_inverse = arm.matrix_world.inverted()
am = sk.modifiers.new('Armature', 'ARMATURE'); am.object = arm
# limit/normalise coat weights
bpy.ops.object.select_all(action='DESELECT'); sk.select_set(True); bpy.context.view_layer.objects.active = sk
bpy.ops.object.mode_set(mode='WEIGHT_PAINT'); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False); bpy.ops.object.mode_set(mode='OBJECT')

# --- export ------------------------------------------------------------------------------------
for im in bpy.data.images: im.filepath_raw = im.filepath_raw  # no-op keep
bpy.ops.object.select_all(action='DESELECT')
for o in (arm, ch, sk): o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Outlaw.fbx'), use_selection=True, object_types={'ARMATURE', 'MESH'},
    add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', path_mode='STRIP', mesh_smooth_type='FACE')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'Outlaw_work.blend'))
print('DONE')
