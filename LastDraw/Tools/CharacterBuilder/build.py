"""Builds a Last Draw character with MPFB (MakeHuman, CC0): body, real eyes/teeth, cowboy hat, vest, bandana, belt, stubble, face shape keys."""
import bpy, bmesh, sys, os, math, json, traceback
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from expr import EXPR
from chars import CHARS
from bl_ext.blender_org.mpfb.services.humanservice import HumanService
from bl_ext.blender_org.mpfb.services.targetservice import TargetService
a = sys.argv[sys.argv.index("--") + 1:]
NAME, OUT, PREVIEW = a[0], a[1], a[2]
C = CHARS[NAME]
U = os.path.expanduser("~/.config/blender/4.5/extensions/.user/blender_org/mpfb/data/")
X = os.path.expanduser("~/.config/blender/4.5/extensions/blender_org/mpfb/data/targets/expression/units/caucasian/")
TEX = os.path.join(OUT, "Textures"); os.makedirs(TEX, exist_ok=True)
rng = np.random.default_rng(C.get("seed", 1))
LIGHT = C.get("light", False)     # crowd build: low-poly eyes, no tongue, decimated parts, 6 material slots

def active(o):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
def coords(me_or_key, n):
    arr = np.empty(n * 3, np.float32); me_or_key.foreach_get("co", arr); return arr.reshape(-1, 3)

# ------------------------------------------------------------------ human
bpy.ops.wm.read_factory_settings(use_empty=True)
md = TargetService.get_default_macro_info_dict(); md.update(C["macro"]); md["race"] = C.get("race", {"asian": 0.0, "caucasian": 1.0, "african": 0.0})
base = HumanService.create_human(scale=C.get("scale", 0.108), macro_detail_dict=md)
for path, w in C.get("targets", {}).items():
    TargetService.load_target(base, os.path.expanduser("~/.config/blender/4.5/extensions/blender_org/mpfb/data/targets/") + path + ".target.gz", weight=w, name=os.path.basename(path))
rig = HumanService.add_builtin_rig(base, "game_engine")
HumanService.set_character_skin(U + "skins/%s/%s.mhmat" % (C["skin"], C["skin"]), base, skin_type="MAKESKIN", material_instances=False)
parts = {}
def add(key, typ, rel):
    before = set(bpy.data.objects)
    HumanService.add_mhclo_asset(U + rel, base, asset_type=typ, subdiv_levels=0, material_type="MAKESKIN")
    parts[key] = [o for o in bpy.data.objects if o not in before][0]
add("eyes", "Eyes", "eyes/low-poly/low-poly.mhclo" if LIGHT else "eyes/high-poly/high-poly.mhclo")
add("brows", "Eyebrows", "eyebrows/%s/%s.mhclo" % (C["brows"], C["brows"]))
add("lashes", "Eyelashes", "eyelashes/eyelashes01/eyelashes01.mhclo")
add("teeth", "Teeth", "teeth/teeth_base/teeth_base.mhclo")
if not LIGHT: add("tongue", "Tongue", "tongue/tongue01/tongue01.mhclo")
if C.get("hair"): add("hair", "Hair", "hair/%s/%s.mhclo" % (C["hair"], C["hair"]))
add("suit", "Clothes", "clothes/%s/%s.mhclo" % (C["suit"], C["suit"]))
add("boots", "Clothes", "clothes/%s/%s.mhclo" % (C.get("shoes", "shoes03"), C.get("shoes", "shoes03")))

# ------------------------------------------------------------------ expressions -> shape keys
for f in sorted(os.listdir(X)):
    TargetService.load_target(base, X + f, weight=0.0, name=f.replace(".target.gz", ""))
kb = base.data.shape_keys.key_blocks; nb = len(base.data.vertices)
units = [k for k in kb if not k.name.startswith("$") and k.name != "Basis" and (k.name + ".target.gz") in os.listdir(X)]
kids = [parts[k] for k in ("brows", "lashes", "teeth", "tongue") if k in parts]
def base_mix():
    b = coords(kb[0].data, nb); out = b.copy()
    for k in kb[1:]:
        if k.value != 0.0: out += k.value * (coords(k.data, nb) - b)
    return out
def pose(rec):
    for k in units: k.value = rec.get(k.name, 0.0)
    bpy.context.view_layer.update()
    try: HumanService.refit(base)
    except Exception: traceback.print_exc()
    bpy.context.view_layer.update()
    return base_mix(), [coords(o.data.vertices, len(o.data.vertices)).copy() for o in kids]
purse = coords(kb["mouth-pursing"].data, nb) - coords(kb[0].data, nb)
shapes = {n: pose(r) for n, r in EXPR.items() if n != "Neutral"}
neutral = pose({})
active(base); bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
def set_keys(o, basis, recs):
    o.shape_key_add(name="Basis")
    for n, arr in recs.items():
        k = o.shape_key_add(name=n, from_mix=False); k.data.foreach_set("co", arr.astype(np.float32).ravel())
base.data.vertices.foreach_set("co", neutral[0].ravel()); base.data.update()
set_keys(base, neutral[0], {n: s[0] for n, s in shapes.items()})
for i, o in enumerate(kids):
    o.data.vertices.foreach_set("co", neutral[1][i].ravel()); o.data.update()
    set_keys(o, neutral[1][i], {n: s[1][i] for n, s in shapes.items()})

# ------------------------------------------------------------------ landmarks (before deleting anything)
bones = {b.name: (rig.matrix_world @ b.head_local, rig.matrix_world @ b.tail_local) for b in rig.data.bones}
P = neutral[0]
def group_w(o, name):
    gi = o.vertex_groups[name].index if name in o.vertex_groups else -1; w = np.zeros(len(o.data.vertices), np.float32)
    if gi < 0: return w
    for v in o.data.vertices:
        for g in v.groups:
            if g.group == gi: w[v.index] = g.weight
    return w
body_w = group_w(base, "body") > 0; head_w = group_w(base, "head")
headv = (head_w > 0.6) & body_w
ec = coords(parts["eyes"].data.vertices, len(parts["eyes"].data.vertices))
EYE_Z = float(ec[:, 2].mean()); EYE_X = float(np.abs(ec[:, 0]).mean()); EYE_Y = float(ec[:, 1].min())
pm = np.linalg.norm(purse, axis=1); lips = pm > 0.35 * pm.max()
MOUTH = P[lips].mean(axis=0); MOUTH_Z = float(MOUTH[2])
HEAD_TOP = float(P[headv][:, 2].max())
front = headv & (np.abs(P[:, 0]) < 0.012) & (P[:, 1] < MOUTH[1] + 0.03)
CHIN_Z = float(P[front][:, 2].min())
HW = float(np.abs(P[headv & (np.abs(P[:, 2] - MOUTH_Z) < 0.02)][:, 0]).max())      # half face width at mouth height
FACE_H = EYE_Z - CHIN_Z
print("LM eye", EYE_Z, EYE_X, "mouth", MOUTH, "chin", CHIN_Z, "top", HEAD_TOP, "hw", HW, "height", P[body_w][:, 2].max() - P[body_w][:, 2].min())

# ------------------------------------------------------------------ texture helpers
def img_of(o):
    for n in o.material_slots[0].material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image is not None and 'normal' not in n.image.name and '_ao' not in n.image.name: return n.image
def load_px(img, size):
    w, h = img.size; px = np.empty(w * h * 4, np.float32); img.pixels.foreach_get(px); px = px.reshape(h, w, 4)
    while px.shape[0] > size: px = (px[0::2, 0::2] + px[1::2, 0::2] + px[0::2, 1::2] + px[1::2, 1::2]) * 0.25
    return px
def save_px(px, name):
    h, w = px.shape[:2]; im = bpy.data.images.new(name, w, h, alpha=True); im.pixels.foreach_set(np.clip(px, 0, 1).astype(np.float32).ravel())
    im.filepath_raw = os.path.join(TEX, name + ".png"); im.file_format = 'PNG'; im.save(); return im
def raster(o, vals, W):
    """Rasterises a per-vertex value into the mesh's UV space (max blend)."""
    me = o.data; me.calc_loop_triangles(); uv = me.uv_layers.active.data; mask = np.zeros((W, W), np.float32)
    for t in me.loop_triangles:
        w = [vals[v] for v in t.vertices]
        if max(w) <= 0: continue
        p = [(uv[l].uv[0] * W, uv[l].uv[1] * W) for l in t.loops]
        x0 = max(int(min(q[0] for q in p)) - 1, 0); x1 = min(int(max(q[0] for q in p)) + 2, W); y0 = max(int(min(q[1] for q in p)) - 1, 0); y1 = min(int(max(q[1] for q in p)) + 2, W)
        if x1 <= x0 or y1 <= y0: continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        d = (p[1][1] - p[2][1]) * (p[0][0] - p[2][0]) + (p[2][0] - p[1][0]) * (p[0][1] - p[2][1])
        if abs(d) < 1e-9: continue
        l0 = ((p[1][1] - p[2][1]) * (gx - p[2][0]) + (p[2][0] - p[1][0]) * (gy - p[2][1])) / d
        l1 = ((p[2][1] - p[0][1]) * (gx - p[2][0]) + (p[0][0] - p[2][0]) * (gy - p[2][1])) / d
        l2 = 1 - l0 - l1; ins = (l0 >= -0.08) & (l1 >= -0.08) & (l2 >= -0.08)
        val = np.clip(l0, 0, 1) * w[0] + np.clip(l1, 0, 1) * w[1] + np.clip(l2, 0, 1) * w[2]
        sub = mask[y0:y1, x0:x1]; sub[ins] = np.maximum(sub[ins], val[ins])
    return mask
def blur(m, n=2):
    for _ in range(n): m = (m + np.roll(m, 1, 0) + np.roll(m, -1, 0) + np.roll(m, 1, 1) + np.roll(m, -1, 1)) / 5.0
    return m
def lum(px): return px[..., 0] * 0.3 + px[..., 1] * 0.59 + px[..., 2] * 0.11
def tint(px, mask, col, gain=1.0):
    l = lum(px); wm = mask * (px[..., 3] > 0.1); mean = max(float((l * wm).sum() / max(wm.sum(), 1)), 1e-3); m = np.clip(mask, 0, 1)[..., None]
    out = px.copy(); out[..., :3] = px[..., :3] * (1 - m) + np.clip((l / mean)[..., None] * np.array(col) * gain, 0, 1) * m; return out
def smooth(e0, e1, x): t = np.clip((x - e0) / (e1 - e0), 0, 1); return t * t * (3 - 2 * t)

# ------------------------------------------------------------------ skin + stubble
skin = load_px(img_of(base), 1024)
u = (P[:, 2] - CHIN_Z) / FACE_H; ax = np.abs(P[:, 0]) / HW
lim = 0.60 - 0.24 * smooth(0.30, 0.62, ax) + 0.42 * smooth(0.86, 0.98, ax)        # moustache in the middle, clean cheeks, sideburns at the side
lower = smooth(lim, lim - 0.10, u) * smooth(-0.42, -0.12, u)
side = 0 * u
beard = np.maximum(lower, side) * headv * (P[:, 1] < MOUTH[1] + 0.085)
beard[lips] *= 0.0; beard *= smooth(1.15, 1.02, ax)
bm_ = blur(raster(base, beard, 1024), 4)
noise = rng.random((1024, 1024)).astype(np.float32); noise = (noise + np.roll(noise, 1, 0) + np.roll(noise, 2, 0)) / 3.0     # short vertical hairs
k = np.clip(bm_ * C.get("beard", 0.85) * (0.55 + 0.9 * noise), 0, 0.93)[..., None]
skin[..., :3] = skin[..., :3] * np.array(C.get("skin_tint", (1, 1, 1)))
skin[..., :3] = skin[..., :3] * (1 - k) + np.array(C.get("beard_col", (0.13, 0.085, 0.06))) * k
skin[..., 3] = 1
T = {"Skin": save_px(skin, NAME + "_Skin")}

# ------------------------------------------------------------------ clothes recolour
suit = parts["suit"]; sp = coords(suit.data.vertices, len(suit.data.vertices)); WAIST = bones["spine_01"][0].z
spx = load_px(img_of(suit), 1024); top = (sp[:, 2] > WAIST - 0.03).astype(np.float32)
SPLIT_Z = bones['pelvis'][0].z + C.get('belt_up', 0.075)
isl = (sp[:, 2] > SPLIT_Z).astype(np.float32)
shirt_m = raster(suit, isl, 1024) > 0.5; pants_m = (raster(suit, 1 - isl, 1024) > 0.0) & ~shirt_m
if C.get("flat"):                                   # modern prints (logos, stripes) off: keep only the soft shading of the cloth
    for m_ in (shirt_m, pants_m):
        mf = m_.astype(np.float32); l_ = lum(spx); lb = blur(l_ * mf, 40) / np.maximum(blur(mf, 40), 1e-3); k_ = (mf * C["flat"])[..., None]
        spx[..., :3] = spx[..., :3] * (1 - k_) + (0.85 * lb + 0.15 * l_)[..., None] * k_
spx = tint(spx, shirt_m.astype(np.float32), C["shirt"], 1.0); spx = tint(spx, (pants_m & ~shirt_m).astype(np.float32), C["pants"], 1.0); spx[..., 3] = 1
if C.get("vest", True):
    NECK_Z0 = bones["neck_01"][0].z; CH0 = NECK_Z0 - WAIST
    aw = sum(group_w(suit, n) for n in ("upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "hand_l", "hand_r"))
    ow = 0.020 + 0.080 * np.clip((sp[:, 2] - (WAIST + 0.25 * CH0)) / (0.75 * CH0), 0, 1)
    f_open = np.where(sp[:, 1] < -0.02, (np.abs(sp[:, 0]) - ow) / 0.03, 1.0)
    f_arm = (0.34 - aw) / 0.20; f_low = (sp[:, 2] - (SPLIT_Z + 0.035)) / 0.03
    f_col = np.where(sp[:, 2] > NECK_Z0 - 0.06, (np.abs(sp[:, 0]) - 0.07) / 0.03, 1.0)
    field = np.clip(np.minimum.reduce([f_open, f_arm, f_low, f_col]) + 0.5, 0, 1) * isl
    vf = raster(suit, field, 1024); vm = smooth(0.46, 0.54, vf); edge = smooth(0.40, 0.50, vf) * (1 - smooth(0.50, 0.62, vf))
    grain = blur(rng.random((1024, 1024)).astype(np.float32), 3)
    leather = np.array(C["palette"]["vest"])[None, None, :] * (0.55 + 0.5 * lum(spx)[..., None] / max(float(lum(spx)[shirt_m].mean()), 1e-3)) * (0.8 + 0.5 * grain[..., None])
    spx[..., :3] = spx[..., :3] * (1 - vm[..., None]) + np.clip(leather, 0, 1) * vm[..., None]
    spx[..., :3] *= (1 - 0.55 * edge[..., None])
T["Suit"] = save_px(spx, NAME + "_Suit")
bpx = load_px(img_of(parts["boots"]), 512); bpx[..., :3] = np.clip(np.array(C["boots"]) * (0.75 + 3.0 * lum(bpx)[..., None]), 0, 1); bpx[..., 3] = 1
T["Boots"] = save_px(bpx, NAME + "_Boots")
epx = load_px(img_of(parts["eyes"]), 256); el = lum(epx); sat = epx[..., 0] - epx[..., 2]; iris = np.clip((sat - 0.12) / 0.2, 0, 1)[..., None]
epx[..., :3] = epx[..., :3] * (1 - iris) + np.clip(el[..., None] * np.array(C.get("iris", (1.25, 0.95, 0.62))) * 1.15, 0, 1) * iris; epx[..., 3] = 1
T["Eyes"] = save_px(epx, NAME + "_Eyes")
eo = parts["eyes"]; b_ = bmesh.new(); b_.from_mesh(eo.data); uvl_ = b_.loops.layers.uv.active                    # drop the transparent cornea shell
if not LIGHT: bmesh.ops.delete(b_, geom=[f for f in b_.faces if all(l[uvl_].uv[0] > 0.84 and l[uvl_].uv[1] < 0.16 for l in f.loops)], context='FACES'); b_.to_mesh(eo.data); b_.free()
for key, nm, size in (("brows", "Brows", 256), ("lashes", "Lashes", 256), ("teeth", "Teeth", 256), ("tongue", "Tongue", 128), ("hair", "Hair", 512)):
    if key not in parts: continue
    px = load_px(img_of(parts[key]), size)
    if key in ("hair", "brows") and "hair_col" in C:
        al = px[..., 3].copy(); px[..., :3] = np.array(C["hair_col"]) * (0.55 + 0.9 * np.clip(lum(px), 0, 1))[..., None] if key == "brows" else tint(px, np.ones(px.shape[:2], np.float32), C["hair_col"], 1.0)[..., :3]; px[..., 3] = al
    T[nm] = save_px(px, NAME + "_" + nm)
# props palette: 4x4 swatches of worn leather / cloth
PAL = C["palette"]; pal = np.ones((256, 256, 4), np.float32); n2 = blur(rng.random((256, 256)).astype(np.float32), 2)
for i, (nm, col) in enumerate(PAL.items()):
    r, c = divmod(i, 4); pal[r * 64:(r + 1) * 64, c * 64:(c + 1) * 64, :3] = np.array(col) * (0.82 + 0.36 * n2[r * 64:(r + 1) * 64, c * 64:(c + 1) * 64, None])
T["Props"] = save_px(pal, NAME + "_Props")
def swatch_uv(o, name, scale=0.25):
    """Maps every face of o into the named palette swatch (planar, so the leather noise varies)."""
    i = list(PAL).index(name); r, c = divmod(i, 4); me = o.data
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    uvl = me.uv_layers.active.data
    for l in me.loops:
        co = me.vertices[l.vertex_index].co; fu = (co.x * 3.1 + co.y * 1.7) % 1.0; fv = (co.z * 3.3 + co.y * 0.9) % 1.0
        uvl[l.index].uv = ((c + 0.12 + 0.76 * fu) / 4.0, (r + 0.12 + 0.76 * fv) / 4.0)

# ------------------------------------------------------------------ delete helpers and skin hidden by clothes
def delete_verts(o, kill):
    b = bmesh.new(); b.from_mesh(o.data); b.verts.ensure_lookup_table()
    bmesh.ops.delete(b, geom=[v for v in b.verts if kill[v.index]], context='VERTS'); b.to_mesh(o.data); b.free(); o.data.update()
kill = ~body_w
for m in list(base.modifiers):
    if m.type == 'MASK':
        if m.vertex_group != "body": kill |= group_w(base, m.vertex_group) > 0
        base.modifiers.remove(m)
delete_verts(base, kill)
bone_names = set(bones)
for o in [base] + list(parts.values()):
    for g in list(o.vertex_groups):
        if g.name not in bone_names: o.vertex_groups.remove(g)

# ------------------------------------------------------------------ props
def new_obj(name, verts, faces, bone_weights):
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for bn, w in bone_weights.items(): o.vertex_groups.new(name=bn).add(list(range(len(verts))), w, 'REPLACE')
    o.parent = rig; o.modifiers.new("Armature", 'ARMATURE').object = rig
    for p in me.polygons: p.use_smooth = True
    return o
def copy_part(src, name, keep_face, inflate):
    o = src.copy(); o.data = src.data.copy(); o.name = name; bpy.context.scene.collection.objects.link(o)
    b = bmesh.new(); b.from_mesh(o.data); b.normal_update()
    bmesh.ops.delete(b, geom=[f for f in b.faces if not keep_face(f)], context='FACES')
    for v in b.verts: v.co += v.normal * inflate
    b.to_mesh(o.data); b.free(); return o
props = []
# --- cowboy hat
hp = P[headv]; RIM_Z = HEAD_TOP - C.get("hat_drop", 0.078)
ring = hp[np.abs(hp[:, 2] - RIM_Z) < 0.012]
cx = 0.0; cy = float((ring[:, 1].max() + ring[:, 1].min()) / 2); ra = float(np.abs(ring[:, 0]).max()) * 1.11; rb = float((ring[:, 1].max() - ring[:, 1].min()) / 2) * 1.10
N = 28; verts = []; faces = []
def ring_add(pts): i0 = len(verts); verts.extend(pts); return i0
def ell(t, sa, sb, z, tilt=0.0):
    out = []
    for i in range(N):
        th = 2 * math.pi * i / N; x = math.sin(th) * ra * sa; y = -math.cos(th) * rb * sb          # i=0 is the front (-Y)
        zz = z(th) if callable(z) else z
        out.append((cx + x, cy + y, zz + tilt * (y / rb)))
    return out
TILT = 0.012                                                        # front sits a little lower than the back
def brim_z(t):                                                      # t: 0 at the crown, 1 at the edge
    return lambda th: RIM_Z + 0.050 * (math.sin(th) ** 2) * t * t - 0.010 * (math.cos(th) ** 2) * t
BW = C.get("brim", 0.105); rows = []
for t in (1.0, 0.72, 0.4, 0.0):                                     # brim, outside in
    rows.append(ring_add(ell(None, 1 + t * BW / ra, 1 + t * BW * 0.92 / rb, brim_z(t), TILT)))
CH = C.get("crown", 0.108)
for h, s in ((0.0, 1.0), (0.30, 0.97), (0.62, 0.90), (0.86, 0.80), (0.97, 0.70)):  # crown
    if h == 0.0: continue
    rows.append(ring_add(ell(None, s, s, RIM_Z + CH * h, TILT * (1 - h))))
def crease(th): return RIM_Z + CH * (1.0 - 0.16 * (math.cos(th) > 0) * math.cos(th) ** 2)        # front pinch
rows.append(ring_add(ell(None, 0.52, 0.62, crease, 0.0)))
rows.append(ring_add(ell(None, 0.30, 0.50, RIM_Z + CH * 0.84, 0.0)))
rows.append(ring_add(ell(None, 0.10, 0.40, RIM_Z + CH * 0.74, 0.0)))                             # centre dent
for r0, r1 in zip(rows[:-1], rows[1:]):
    for i in range(N): j = (i + 1) % N; faces.append((r0 + i, r0 + j, r1 + j, r1 + i))
faces.append(tuple(rows[-1] + i for i in range(N)))
nv = len(verts)
under = ring_add([(x, y, z - 0.004) for (x, y, z) in verts[rows[0]:rows[3] + N]])                # brim underside
for k_ in range(3):
    for i in range(N): j = (i + 1) % N; a0 = under + k_ * N; a1 = under + (k_ + 1) * N; faces.append((a0 + j, a0 + i, a1 + i, a1 + j))
for i in range(N): j = (i + 1) % N; faces.append((rows[0] + j, rows[0] + i, under + i, under + j))
HAT = C.get("hat", True)
if HAT: hat = new_obj("Hat", verts, faces, {"head": 1.0}); swatch_uv(hat, "hat"); props.append(hat)
verts = []; faces = []                                              # band + star
b0 = ring_add(ell(None, 1.012, 1.012, RIM_Z + 0.004, TILT)); b1 = ring_add(ell(None, 1.004, 1.004, RIM_Z + 0.030, TILT * 0.75))
for i in range(N): j = (i + 1) % N; faces.append((b0 + i, b0 + j, b1 + j, b1 + i))
if HAT: band = new_obj("HatBand", verts, faces, {"head": 1.0}); swatch_uv(band, "band"); props.append(band)
verts = []; faces = []; sy = cy - rb * 1.03; sz = RIM_Z + 0.017 - TILT
c0 = ring_add([(0, sy - 0.004, sz)])
for i in range(10):
    th = math.pi * 2 * i / 10; r = 0.016 if i % 2 == 0 else 0.007; verts.append((math.sin(th) * r, sy - 0.001, sz + math.cos(th) * r))
for i in range(10): faces.append((c0, c0 + 1 + (i + 1) % 10, c0 + 1 + i))
if C.get("badge", False):
    star = new_obj("HatStar", verts, faces, {"head": 1.0}); swatch_uv(star, "brass"); props.append(star)
# --- hair: drop what the hat hides
if "hair" in parts and HAT:
    h = parts["hair"]; hc = coords(h.data.vertices, len(h.data.vertices)); delete_verts(h, hc[:, 2] > RIM_Z - 0.024)
# --- vest (from the shirt torso), belt (from the trousers)
def wsum(o, names):
    w = np.zeros(len(o.data.vertices), np.float32)
    for n in names: w += group_w(o, n)
    return w
arm_w = wsum(suit, ["upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r", "hand_l", "hand_r"])
NECK_Z = bones["neck_01"][0].z; CHEST_H = NECK_Z - WAIST
HIP_Z = bones["pelvis"][0].z + C.get("belt_up", 0.075)
BELT = C.get("belt", True)
belt = copy_part(suit, "Belt", lambda f: isl[f.verts[0].index] < 0.5 and abs(f.calc_center_median().z - HIP_Z) < 0.024, 0.011); swatch_uv(belt, "belt")
if BELT: props.append(belt)
else: bpy.data.objects.remove(belt); belt = None
bc = coords(belt.data.vertices, len(belt.data.vertices)) if BELT else []; fy = float(bc[np.abs(bc[:, 0]) < 0.03][:, 1].min()) if len(bc) else -0.12
verts = []; faces = []
for sx in (-1, 1):
    for sz_ in (-1, 1):
        for d in (0, 1): verts.append((sx * 0.028, fy - 0.004 - 0.008 * d, HIP_Z + sz_ * 0.022))
faces += [(1, 3, 7, 5), (0, 1, 5, 4), (2, 6, 7, 3), (0, 2, 3, 1), (4, 5, 7, 6)]
if BELT:
    buckle = new_obj("Buckle", verts, faces, {"pelvis": 1.0}); swatch_uv(buckle, "brass"); props.append(buckle)
    for p_ in buckle.data.polygons: p_.use_smooth = False
# --- gloves: a thin shell over the hands
if C.get("gloves", True):
    hand_w = wsum(base, [b for b in bones if b.startswith(("hand_", "index_", "middle_", "ring_", "pinky_", "thumb_"))]); fore_w = wsum(base, ["lowerarm_l", "lowerarm_r"])
    bq = coords(base.data.vertices, len(base.data.vertices)); wr = {s_: bones["hand_" + s_][0] for s_ in "lr"}
    def glove_face(f):
        for v in f.verts:
            if hand_w[v.index] > 0.5: continue
            if fore_w[v.index] > 0.3 and min((v.co - wr["l"]).length, (v.co - wr["r"]).length) < 0.065: continue
            return False
        return True
    gl = copy_part(base, "Gloves", glove_face, 0.0035)
    while gl.data.shape_keys: gl.shape_key_remove(gl.data.shape_keys.key_blocks[-1])
    swatch_uv(gl, "glove"); props.append(gl)
# --- sheriff star on the vest, holster on the right hip
if C.get("badge", False):
    cs = sp[(np.abs(sp[:, 0] - 0.085) < 0.02) & (np.abs(sp[:, 2] - (NECK_Z - 0.14)) < 0.025)]; by = float(cs[:, 1].min()) - 0.014 if len(cs) else -0.2
    verts = []; faces = []; c0 = ring_add([(0.085, by - 0.003, NECK_Z - 0.14)])
    for i in range(10):
        th = math.pi * 2 * i / 10; r = 0.024 if i % 2 == 0 else 0.010; verts.append((0.085 + math.sin(th) * r, by, NECK_Z - 0.14 + math.cos(th) * r))
    for i in range(10): faces.append((c0, c0 + 1 + (i + 1) % 10, c0 + 1 + i))
    bd = new_obj("Badge", verts, faces, {"spine_03": 1.0}); swatch_uv(bd, "brass"); props.append(bd)
    for p_ in bd.data.polygons: p_.use_smooth = False
# --- bandana round the neck
if C.get("bandana", True):
    bp = coords(base.data.vertices, len(base.data.vertices)); nwt = group_w(base, "neck_01") + group_w(base, "head")
    nz = NECK_Z - 0.020; nr = sp[(sp[:, 2] > NECK_Z - 0.05) & (np.abs(sp[:, 0]) < 0.10)]
    ncx = 0.0; ncy = float((nr[:, 1].max() + nr[:, 1].min()) / 2); nra = min(float(np.abs(nr[:, 0]).max()), 0.085); nrb = float((nr[:, 1].max() - nr[:, 1].min()) / 2)
    cz_ = NECK_Z - 0.115; chest_y = float(sp[(np.abs(sp[:, 0]) < 0.03) & (np.abs(sp[:, 2] - cz_) < 0.03)][:, 1].min())
    print("NECK", NECK_Z, nz, nra, nrb, ncy, chest_y, len(nr))
    verts = []; faces = []; M = 24; rws = []
    for lvl, (dz, s) in enumerate(((0.030, 0.98), (0.006, 1.10), (-0.024, 1.22))):
        row = []
        for i in range(M):
            th = 2 * math.pi * i / M; f = max(0.0, math.cos(th)) ** 3                                # front drape
            x = math.sin(th) * nra * s; y = ncy - math.cos(th) * nrb * s; z = nz + dz
            if lvl == 2: z = z * (1 - f) + (cz_ - 0.03) * f; y = y * (1 - f) + (chest_y - 0.014) * f; x *= (1 - 0.8 * f)
            if lvl == 1: z -= 0.012 * f; y -= 0.010 * f
            row.append((ncx + x, y, z))
        rws.append(ring_add(row))
    for r0, r1 in zip(rws[:-1], rws[1:]):
        for i in range(M): j = (i + 1) % M; faces.append((r0 + i, r0 + j, r1 + j, r1 + i))
    ban = new_obj("Bandana", verts, faces, {"neck_01": 0.45, "spine_03": 0.55}); swatch_uv(ban, "bandana"); props.append(ban)
    b_ = bmesh.new(); b_.from_mesh(ban.data); bmesh.ops.recalc_face_normals(b_, faces=b_.faces[:]); b_.to_mesh(ban.data); b_.free()

# ------------------------------------------------------------------ simple materials, join, export
def mat(name, img):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
    m.node_tree.links.new(t.outputs[0], m.node_tree.nodes["Principled BSDF"].inputs[0]); return m
def setmat(o, m): o.data.materials.clear(); o.data.materials.append(mats[m])
def tris_of(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def decimate(o, target):
    """Collapse-decimates to about target triangles; shape keys ride through as point attributes."""
    n0 = tris_of(o)
    if n0 <= target: return
    names = []
    if o.data.shape_keys:
        kk = o.data.shape_keys.key_blocks; n = len(o.data.vertices); b0 = coords(kk[0].data, n)
        for k_ in kk[1:]:
            at = o.data.attributes.new("sk_" + k_.name, 'FLOAT_VECTOR', 'POINT'); at.data.foreach_set("vector", (coords(k_.data, n) - b0).ravel()); names.append(k_.name)
        o.data.vertices.foreach_set("co", b0.ravel())
        o.shape_key_clear(); o.data.vertices.foreach_set("co", b0.ravel()); o.data.update()
    active(o); m = o.modifiers.new("dec", 'DECIMATE'); m.ratio = target / n0
    if "dec_keep" in o.vertex_groups: m.vertex_group = "dec_keep"; m.invert_vertex_group = True; m.vertex_group_factor = 1.0
    bpy.ops.object.modifier_move_to_index(modifier="dec", index=0); bpy.ops.object.modifier_apply(modifier="dec")
    if names:
        n = len(o.data.vertices); b0 = coords(o.data.vertices, n); o.shape_key_add(name="Basis")
        for nm_ in names:
            d = np.empty(n * 3, np.float32); o.data.attributes["sk_" + nm_].data.foreach_get("vector", d)
            k_ = o.shape_key_add(name=nm_, from_mix=False); k_.data.foreach_set("co", (b0 + d.reshape(-1, 3)).ravel())
        for nm_ in names: o.data.attributes.remove(o.data.attributes["sk_" + nm_])
    print("DEC", o.name, n0, "->", tris_of(o))
def atlas(name, tiles, W, H):
    """Packs several part textures into one and moves the parts' UVs into their tile. tiles: (object, image, u0, v0, u1, v1)."""
    px = np.zeros((H, W, 4), np.float32)
    for o, im, u0, v0, u1, v1 in tiles:
        w, h = int((u1 - u0) * W), int((v1 - v0) * H); w0, h0 = im.size; t = np.empty(w0 * h0 * 4, np.float32); im.pixels.foreach_get(t); t = t.reshape(h0, w0, 4)
        px[int(v0 * H):int(v0 * H) + h, int(u0 * W):int(u0 * W) + w] = t[((np.arange(h) + 0.5) * h0 / h).astype(int)][:, ((np.arange(w) + 0.5) * w0 / w).astype(int)]
        uvl = o.data.uv_layers.active.data; uv = np.empty(len(uvl) * 2, np.float32); uvl.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
        uv = np.clip(uv, 0.004, 0.996); uv[:, 0] = u0 + uv[:, 0] * (u1 - u0); uv[:, 1] = v0 + uv[:, 1] * (v1 - v0); uvl.foreach_set("uv", uv.ravel())
    return save_px(px, name)
if LIGHT:
    hw_ = group_w(base, "head"); kp = base.vertex_groups.new(name="dec_keep")           # keep the face dense, thin out skull, neck and hands
    bq_ = coords(base.data.vertices, len(base.data.vertices))
    for v in base.data.vertices:
        face = hw_[v.index] > 0.5 and bq_[v.index, 1] < MOUTH[1] + 0.075 and bq_[v.index, 2] < EYE_Z + 0.05
        kp.add([v.index], 0.75 if face else 0.0, 'REPLACE')
    for o, key in ((base, "body"), (suit, "suit"), (parts["boots"], "boots"), (parts.get("hair"), "hair"), (parts["teeth"], "teeth"), (parts["lashes"], "lashes"), (parts["brows"], "brows")):
        if o is None: continue
        print("PART", key, tris_of(o))
        decimate(o, C.get("budget", {}).get(key, {"body": 5400, "suit": 3000, "boots": 600, "hair": 1100, "teeth": 260, "lashes": 200, "brows": 120}[key]))
    for o in props:
        print("PROP", o.name, tris_of(o)); decimate(o, {"Belt": 120, "Gloves": 900, "Hat": 420}.get(o.name, 10 ** 6))
    base.vertex_groups.remove(base.vertex_groups["dec_keep"])
    tl = [(parts["brows"], T["Brows"], 0.0, 0.5, 0.5, 1.0), (parts["lashes"], T["Lashes"], 0.5, 0.5, 1.0, 1.0)]
    if "hair" in parts: tl.append((parts["hair"], T["Hair"], 0.0, 0.0, 1.0, 0.5))
    hair_im = atlas(NAME + "_Hair", tl, 512, 512)
    eyes_im = atlas(NAME + "_Eyes", [(parts["eyes"], T["Eyes"], 0.0, 0.0, 0.5, 1.0), (parts["teeth"], T["Teeth"], 0.5, 0.0, 1.0, 1.0)], 512, 256)
    for k_ in ("Brows", "Lashes", "Teeth"): T.pop(k_); os.remove(os.path.join(TEX, NAME + "_" + k_ + ".png"))
    T["Hair"] = hair_im; T["Eyes"] = eyes_im
mats = {k_: mat(k_, im) for k_, im in T.items()}
setmat(base, "Skin"); setmat(parts["eyes"], "Eyes")
for k_, m_ in (("brows", "Hair" if LIGHT else "Brows"), ("lashes", "Hair" if LIGHT else "Lashes"), ("teeth", "Eyes" if LIGHT else "Teeth"), ("tongue", "Tongue")):
    if k_ in parts: setmat(parts[k_], m_)
setmat(suit, "Suit"); setmat(parts["boots"], "Boots")
if "hair" in parts: setmat(parts["hair"], "Hair")
for o in props: setmat(o, "Props")
allm = [base] + list(parts.values()) + props
for o in allm:
    for m in list(o.modifiers):
        if m.type not in ('ARMATURE',): o.modifiers.remove(m)
bpy.ops.object.select_all(action='DESELECT')
for o in allm: o.select_set(True)
bpy.context.view_layer.objects.active = base; bpy.ops.object.join()
base.name = NAME + "_Body"; base.data.name = NAME + "_Body"; rig.name = "Armature"
print("FINAL verts", len(base.data.vertices), "tris", sum(len(p.vertices) - 2 for p in base.data.polygons), "keys", [k.name for k in base.data.shape_keys.key_blocks], "mats", [s.material.name for s in base.material_slots])
json.dump({"materials": [s.material.name for s in base.material_slots], "alpha": ["Hair"] if LIGHT else ["Brows", "Lashes", "Hair"]}, open(os.path.join(OUT, NAME + ".json"), "w"))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(PREVIEW), NAME + ".blend"))
bpy.ops.object.select_all(action='DESELECT'); base.select_set(True); rig.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, bake_anim=False,
    mesh_smooth_type='FACE', path_mode='AUTO', axis_forward='-Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL')

# ------------------------------------------------------------------ previews
sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'TEXTURE'; sh.show_shadows = False; sh.show_cavity = True; sh.show_specular_highlight = False
sc.render.film_transparent = False; sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.75, 0.72, 0.68)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
def shot(tag, loc, rot, scale, res=(420, 420)):
    cam.location = loc; cam.rotation_euler = rot; cam.data.ortho_scale = scale; sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = PREVIEW + tag + ".png"; bpy.ops.render.render(write_still=True)
if LIGHT:                                            # the workbench preview has no alpha clip: drop the transparent hair-card faces, as the game shader will
    hp_ = np.empty(512 * 512 * 4, np.float32); T["Hair"].pixels.foreach_get(hp_); hp_ = hp_.reshape(512, 512, 4)
    hi = [i for i, s_ in enumerate(base.material_slots) if s_.material.name == "Hair"][0]
    b_ = bmesh.new(); b_.from_mesh(base.data); uvl_ = b_.loops.layers.uv.active; dead = []
    for f in b_.faces:
        if f.material_index != hi: continue
        u_ = sum(l[uvl_].uv[0] for l in f.loops) / len(f.loops); v_ = sum(l[uvl_].uv[1] for l in f.loops) / len(f.loops)
        if hp_[min(int(v_ * 512), 511), min(int(u_ * 512), 511), 3] < 0.3: dead.append(f)
    bmesh.ops.delete(b_, geom=dead, context='FACES'); b_.to_mesh(base.data); b_.free()
kbs = base.data.shape_keys.key_blocks; hz = EYE_Z + 0.03
for n in (["Neutral", "Blink", "Talk", "Happy"] if LIGHT else ["Neutral"] + [k_ for k_ in EXPR if k_ != "Neutral"]):
    for k_ in kbs: k_.value = 1.0 if k_.name == n else 0.0
    shot("f_" + n, (0, -3, hz), (math.radians(90), 0, 0), 0.46)
for k_ in kbs: k_.value = 0.0
shot("body_front", (0, -5, 0.95), (math.radians(90), 0, 0), 2.1, (420, 760))
shot("body_side", (-5, 0, 0.95), (math.radians(90), 0, math.radians(-90)), 2.1, (420, 760))
shot("head_34", (-1.6, -2.6, hz + 0.25), (math.radians(84), 0, math.radians(-31.6)), 0.52)
