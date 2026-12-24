"""모든 모델이 함께 쓰는 도구: 형태 만들기, 굽기, 재질 합성, 내보내기.

좌표: 앞 = -Y, 위 = +Z, 오른쪽 = -X (Unity로 가면 앞 = +Z). 단위는 m, mm()로 바꿔 쓴다.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", ".."))
OUT = os.environ.get("ART_OUT", os.path.join(PROJECT, "Assets", "Game", "Art"))
PREVIEW = os.environ.get("ART_PREVIEW", os.path.join(PROJECT, "Art", "preview"))


def mm(*v):
    return [x * .001 for x in v] if len(v) > 1 else v[0] * .001


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.unit_settings.system = "METRIC"
    os.makedirs(OUT, exist_ok=True)
    os.makedirs(PREVIEW, exist_ok=True)


# ------------------------------------------------------------------ 물체
def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def activate(ob, *others):
    bpy.ops.object.select_all(action="DESELECT")
    for o in (ob, *others):
        o.select_set(True)
    bpy.context.view_layer.objects.active = ob


def mesh_object(name, verts, faces, mat=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    me.validate()
    ob = link(bpy.data.objects.new(name, me))
    if mat:
        me.materials.append(mat)
    return ob


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)
    ob.modifiers.clear()
    ob.data = me
    return ob


def fix_normals(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()


def bevel(ob, width, segs=2, angle=30):
    if width <= 0:
        return ob
    m = ob.modifiers.new("b", "BEVEL")
    m.width = width; m.segments = segs; m.limit_method = "ANGLE"; m.angle_limit = math.radians(angle)
    m.use_clamp_overlap = True; m.miter_outer = "MITER_ARC"
    return apply_mods(ob)


def prism(name, pts, half, mat, bev=.6, segs=2, x=0.0):
    """옆모습 (u 앞, v 위) mm 점들을 좌우로 half mm만큼 두껍게 한 덩어리."""
    n = len(pts)
    h = half if isinstance(half, (tuple, list)) else (-half, half)
    v = [((x + h[0]) * .001, -u * .001, w * .001) for u, w in pts] + [((x + h[1]) * .001, -u * .001, w * .001) for u, w in pts]
    f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    ob = mesh_object(name, v, f, mat)
    fix_normals(ob)
    return bevel(ob, bev * .001, segs)


def box(name, u, v, x, mat, bev=.5, segs=2):
    return prism(name, [(u[0], v[0]), (u[1], v[0]), (u[1], v[1]), (u[0], v[1])], x, mat, bev, segs)


def lathe(name, prof, mat, seg=32, axis_v=0.0, x=0.0, close=True):
    """u축을 도는 회전체. prof = [(u, 반지름)] mm."""
    v, f = [], []
    for u, r in prof:
        for k in range(seg):
            a = 2 * math.pi * k / seg
            v.append(((x + r * math.cos(a)) * .001, -u * .001, (axis_v + r * math.sin(a)) * .001))
    for i in range(len(prof) - 1):
        for k in range(seg):
            a, b = i * seg + k, i * seg + (k + 1) % seg
            f.append((a, b, b + seg, a + seg))
    if close:
        f.append(tuple(range(seg)))
        f.append(tuple(range((len(prof) - 1) * seg, len(prof) * seg)))
    ob = mesh_object(name, v, f, mat)
    fix_normals(ob)
    return ob


def rod(name, a, b, r, mat, seg=16, bev=.3, r2=None):
    """두 점(m)을 잇는 원기둥. r은 mm."""
    a, b = Vector(a), Vector(b)
    d = b - a
    q = d.to_track_quat("Z", "Y").to_matrix()
    v = []
    for p, rr in ((a, r), (b, r2 if r2 is not None else r)):
        for k in range(seg):
            t = 2 * math.pi * k / seg
            v.append(p + q @ Vector((rr * .001 * math.cos(t), rr * .001 * math.sin(t), 0)))
    f = [tuple(range(seg)), tuple(range(seg, 2 * seg))] + [(k, (k + 1) % seg, seg + (k + 1) % seg, seg + k) for k in range(seg)]
    ob = mesh_object(name, v, f, mat)
    fix_normals(ob)
    return bevel(ob, bev * .001, 2)


def wire(name, pts, r, mat, seg=10, closed=False):
    """점들을 잇는 둥근 철사. pts는 m, r은 mm."""
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"; cu.bevel_depth = r * .001; cu.bevel_resolution = max(1, seg // 4); cu.use_fill_caps = True
    sp = cu.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for p, c in zip(sp.points, pts):
        p.co = (*c, 1)
    sp.use_cyclic_u = closed
    tmp = link(bpy.data.objects.new(name, cu))
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(tmp)
    ob = link(bpy.data.objects.new(name, me))
    me.materials.clear(); me.materials.append(mat)
    return ob


def loft(name, sections, mat, caps=True):
    """같은 점 수의 단면(m 좌표 목록)을 이어 붙인다."""
    n = len(sections[0])
    v = [p for s in sections for p in s]
    f = []
    for i in range(len(sections) - 1):
        for k in range(n):
            a, b = i * n + k, i * n + (k + 1) % n
            f.append((a, b, b + n, a + n))
    if caps:
        f += [tuple(range(n)), tuple(range((len(sections) - 1) * n, len(sections) * n))]
    ob = mesh_object(name, v, f, mat)
    fix_normals(ob)
    return ob


def cut(ob, *tools):
    for t in tools:
        m = ob.modifiers.new("c", "BOOLEAN")
        m.operation = "DIFFERENCE"; m.object = t; m.solver = "EXACT"
        apply_mods(ob)
        bpy.data.objects.remove(t)
    return ob


def join(name, obs):
    activate(obs[0], *obs[1:])
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    return ob


def smooth(ob, angle=40, weighted=True):
    activate(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    if weighted:
        m = ob.modifiers.new("w", "WEIGHTED_NORMAL")
        m.keep_sharp = True; m.weight = 60
        apply_mods(ob)
    return ob


def tris(ob):
    ob.data.calc_loop_triangles()
    return len(ob.data.loop_triangles)


# ------------------------------------------------------------------ 재질 번호
_ids = {}


def slot(name):
    """부위별 재질 번호. 굽기에서 번호로 바뀌고, 합성할 때 구분에 쓴다."""
    if name not in _ids or name not in bpy.data.materials:
        m = bpy.data.materials.new(name)
        _ids[name] = len(_ids) + 1 if name not in _ids else _ids[name]
        m["id"] = _ids[name]
    return bpy.data.materials[name]


def slot_id(name):
    return _ids[name]


# ------------------------------------------------------------------ UV와 굽기
def unwrap(ob, angle=60, margin=.002):
    activate(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=.3, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin=margin, shape_method="CONCAVE" if len(ob.data.polygons) < 60000 else "AABB")
    bpy.ops.object.mode_set(mode="OBJECT")


def _image(name, size, data=True):
    im = bpy.data.images.new(name, size, size, alpha=False, float_buffer=True)
    if data:
        im.colorspace_settings.name = "Non-Color"
    return im


def read(im):
    w, h = im.size
    a = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(a)
    return a.reshape(h, w, 4)[..., :3].copy()


def _emit(mat, build):
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], out.inputs[0])
    build(nt, em.inputs[0])


def bake(ob, size, what, samples=1, radius=.0012, high=None, extrusion=.01, distance=.25):
    """what: position, id, edge, ao, normal(하이폴리에서), objnormal"""
    s = bpy.context.scene
    im = _image("bake_" + what, size)
    src = high or ob
    mats = {m for o in ({ob} | ({high} if high else set())) for m in o.data.materials if m}

    def build(nt, sock, m):
        if what == "position":
            n = nt.nodes.new("ShaderNodeNewGeometry"); nt.links.new(n.outputs["Position"], sock)
        elif what == "id":
            sock.default_value = (m.get("id", 0) / 64.0,) * 3 + (1,)
        elif what == "edge":
            g = nt.nodes.new("ShaderNodeNewGeometry"); b = nt.nodes.new("ShaderNodeBevel")
            b.samples = 12; b.inputs["Radius"].default_value = radius
            d = nt.nodes.new("ShaderNodeVectorMath"); d.operation = "DOT_PRODUCT"
            nt.links.new(g.outputs["Normal"], d.inputs[0]); nt.links.new(b.outputs[0], d.inputs[1])
            c = nt.nodes.new("ShaderNodeCombineXYZ")
            nt.links.new(d.outputs["Value"], c.inputs[0]); nt.links.new(g.outputs["Pointiness"], c.inputs[1])
            nt.links.new(c.outputs[0], sock)
        elif what == "ao":
            a = nt.nodes.new("ShaderNodeAmbientOcclusion"); a.samples = 8; a.inputs["Distance"].default_value = distance
            nt.links.new(a.outputs["AO"], sock)
        elif what == "objnormal":
            g = nt.nodes.new("ShaderNodeNewGeometry"); v = nt.nodes.new("ShaderNodeVectorMath"); v.operation = "MULTIPLY_ADD"
            v.inputs[1].default_value = v.inputs[2].default_value = (.5, .5, .5)
            nt.links.new(g.outputs["Normal"], v.inputs[0]); nt.links.new(v.outputs[0], sock)

    for m in mats:
        if what == "normal":
            m.use_nodes = True; m.node_tree.nodes.clear()
            o = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); d = m.node_tree.nodes.new("ShaderNodeBsdfDiffuse")
            m.node_tree.links.new(d.outputs[0], o.inputs[0])
        else:
            _emit(m, lambda nt, sock, m=m: build(nt, sock, m))
    for m in ob.data.materials:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im
        m.node_tree.nodes.active = t; t.select = True
    s.cycles.samples = samples
    s.cycles.use_denoising = False
    s.render.bake.margin = max(4, size // 256)
    s.render.bake.margin_type = "EXTEND"
    s.render.bake.use_selected_to_active = high is not None
    s.render.bake.cage_extrusion = extrusion
    s.render.bake.max_ray_distance = extrusion * 2.2
    activate(ob, *([high] if high else []))
    bpy.ops.object.bake(type="NORMAL" if what == "normal" else "EMIT")
    a = read(im)
    bpy.data.images.remove(im)
    return a


def shade_ao(obs, distance=.12, samples=24):
    """정밀한 모양의 꼭짓점마다 가림(틈의 어두움)을 계산해 둔다. 모든 부위가 서로를 가린다."""
    s = bpy.context.scene
    for o in obs:
        for m in o.data.materials:
            _emit(m, lambda nt, sock: _ao_node(nt, sock, distance))
        a = o.data.color_attributes.new("ao", "FLOAT_COLOR", "POINT"); o.data.color_attributes.active_color = a
    s.cycles.samples = samples; s.render.bake.target = "VERTEX_COLORS"; s.render.bake.use_selected_to_active = False
    for o in obs:
        activate(o); bpy.ops.object.bake(type="EMIT")
    s.render.bake.target = "IMAGE_TEXTURES"


def _ao_node(nt, sock, distance):
    a = nt.nodes.new("ShaderNodeAmbientOcclusion"); a.samples = 4; a.inputs["Distance"].default_value = distance; nt.links.new(a.outputs["AO"], sock)


def transfer(pairs, size, extrusion=.006):
    """정밀한 모양(high)의 요철, 굴곡, 가림을 가벼운 모양(low)의 텍스처로 옮긴다. low들은 UV를 이미 나눠 가졌다고 본다."""
    s = bpy.context.scene; nor = np.zeros((size, size, 3), np.float32); dat = np.zeros_like(nor); has = np.zeros((size, size), bool)
    s.cycles.samples = 1; s.cycles.use_denoising = False; b = s.render.bake; b.margin = 0; b.use_selected_to_active = True; b.cage_extrusion = extrusion; b.max_ray_distance = extrusion * 2.4
    everyone = [o for p in pairs for o in p]
    for low, high in pairs:
        for o in everyone: o.hide_render = o not in (low, high)
        for kind in ("n", "d"):
            for m in {*low.data.materials, *high.data.materials}:
                if kind == "d":
                    def build(nt, sock):
                        v = nt.nodes.new("ShaderNodeVertexColor"); v.layer_name = "ao"; g = nt.nodes.new("ShaderNodeNewGeometry"); c = nt.nodes.new("ShaderNodeCombineXYZ")
                        sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(v.outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[0], c.inputs[0]); nt.links.new(g.outputs["Pointiness"], c.inputs[1])
                        pt = nt.nodes.new("ShaderNodeAttribute"); pt.attribute_name = "part"; mt = nt.nodes.new("ShaderNodeMath"); mt.operation = "MULTIPLY_ADD"; mt.inputs[1].default_value = -.4; mt.inputs[2].default_value = 1; nt.links.new(pt.outputs["Fac"], mt.inputs[0]); nt.links.new(mt.outputs[0], c.inputs[2])
                        nt.links.new(c.outputs[0], sock)
                    _emit(m, build)
                else:
                    m.use_nodes = True; m.node_tree.nodes.clear(); o = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); d = m.node_tree.nodes.new("ShaderNodeBsdfDiffuse"); m.node_tree.links.new(d.outputs[0], o.inputs[0])
            im = _image("t", size)
            for m in low.data.materials:
                t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; m.node_tree.nodes.active = t; t.select = True
            activate(low, high); bpy.context.view_layer.objects.active = low
            bpy.ops.object.bake(type="NORMAL" if kind == "n" else "EMIT"); a = read(im); bpy.data.images.remove(im)
            if kind == "n":
                n = a                                                  # 법선 굽기는 빈 자리도 (0, 0, 1)로 채운다. 닿은 곳은 자료 굽기로 가린다
            else:
                hit = a[..., 2] > .5; nor[hit] = n[hit] * 2 - 1; dat[hit] = a[hit]; has |= hit
    for o in everyone: o.hide_render = False
    nor[~has] = (0, 0, 1); dat[~has] = (1, .5, 0)
    return nor, dat, has


def grow(a, has, rounds=12):
    """빈 텍셀을 이웃 값으로 채운다 (UV 경계가 밉맵에서 새지 않게)."""
    a = a.copy(); w = has.astype(np.float32)
    for r in range(rounds):
        k = 1 << (r // 2) if r < 10 else 32; b = np.zeros_like(a); c = np.zeros_like(w)
        for dy, dx in ((k, 0), (-k, 0), (0, k), (0, -k)):
            b += np.roll(a * w[..., None], (dy, dx), (0, 1)); c += np.roll(w, (dy, dx), (0, 1))
        f = (w == 0) & (c > 0); a[f] = b[f] / c[f][:, None]; w[f] = 1
    return a


def part(o, w):
    """꼭짓점마다 0~1의 부위 값을 적는다. 정밀한 모양의 경계를 텍스처로 옮길 때 쓴다 (dat의 파랑 = 1 - .4 * 값)."""
    a = o.data.attributes.new("part", "FLOAT", "POINT"); a.data.foreach_set("value", np.asarray(w, np.float32))


def part_of(dat): return np.clip((1 - dat[..., 2]) / .4, 0, 1)


def lighten(high, target, name):
    """면을 줄인 가벼운 모양."""
    o = link(bpy.data.objects.new(name, high.data.copy())); m = o.modifiers.new("d", "DECIMATE"); m.ratio = min(1, target / max(1, tris(high))); apply_mods(o); o.data.shade_smooth(); return o


def pack(lows, angle=70, margin=.003):
    """여러 모양이 한 장의 텍스처를 나눠 쓰도록 UV를 함께 편다."""
    for o in lows:
        if not o.data.uv_layers: o.data.uv_layers.new(name="UVMap")
    activate(lows[0], *lows[1:]); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin, area_weight=.4, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin=margin, shape_method="CONCAVE"); bpy.ops.object.mode_set(mode="OBJECT")


# ------------------------------------------------------------------ 잡음


def _volume(n, beta, seed):
    """주기적인 3차원 잡음. beta가 클수록 부드럽다."""
    r = np.random.default_rng(seed)
    f = np.fft.rfftn(r.standard_normal((n, n, n)).astype(np.float32))
    k = np.fft.fftfreq(n)[:, None, None] ** 2 + np.fft.fftfreq(n)[None, :, None] ** 2 + np.fft.rfftfreq(n)[None, None, :] ** 2
    k[0, 0, 0] = 1
    f *= k ** (-beta / 4)
    f[0, 0, 0] = 0
    v = np.fft.irfftn(f, s=(n, n, n)).astype(np.float32)
    return v / v.std()


_vols = {}


def noise3(p, scale, beta=3.0, seed=0, n=128):
    """p(m)에서의 잡음, 평균 0 표준편차 1. scale = 무늬가 반복되는 크기(m)."""
    key = (n, beta, seed)
    if key not in _vols:
        _vols[key] = _volume(n, beta, seed)
    v = _vols[key]
    q = p / scale * n
    i = np.floor(q).astype(np.int32)
    t = (q - i).astype(np.float32)
    t = t * t * (3 - 2 * t)
    i %= n
    j = (i + 1) % n
    x0, y0, z0 = i[..., 0], i[..., 1], i[..., 2]; x1, y1, z1 = j[..., 0], j[..., 1], j[..., 2]
    tx, ty, tz = t[..., 0], t[..., 1], t[..., 2]
    a = (v[x0, y0, z0] * (1 - tz) + v[x0, y0, z1] * tz) * (1 - ty) + (v[x0, y1, z0] * (1 - tz) + v[x0, y1, z1] * tz) * ty
    b = (v[x1, y0, z0] * (1 - tz) + v[x1, y0, z1] * tz) * (1 - ty) + (v[x1, y1, z0] * (1 - tz) + v[x1, y1, z1] * tz) * ty
    return a * (1 - tx) + b * tx


def lumps(p, scale, seed=0, beta=4.6):
    """매끈하게 굽이치는 잡음. 천이나 살처럼 부드러운 표면에 쓴다."""
    return noise3(p, scale, beta, seed, 64)


def noise2(h, w, beta, seed, stretch=(1, 1)):
    """이어 붙여도 이음매가 없는 2차원 잡음. stretch=(.1, 1)이면 세로로 길쭉해진다."""
    r = np.random.default_rng(seed)
    f = np.fft.rfft2(r.standard_normal((h, w)).astype(np.float32))
    k = (np.fft.fftfreq(h)[:, None] / stretch[0]) ** 2 + (np.fft.rfftfreq(w)[None, :] / stretch[1]) ** 2
    k[0, 0] = 1
    f *= k ** (-beta / 4)
    f[0, 0] = 0
    v = np.fft.irfft2(f, s=(h, w)).astype(np.float32)
    return v / v.std()


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    t = np.asarray(t, np.float32)
    if t.ndim == 2 and (a.ndim in (1, 3) and a.shape[-1] == 3 or b.ndim in (1, 3) and b.shape[-1] == 3):
        t = t[..., None]
    return a * (1 - t) + b * t


def blur(a, r):
    """주기 경계 가우시안 흐림."""
    h, w = a.shape[:2]
    g = np.exp(-2 * (math.pi * r) ** 2 * (np.fft.fftfreq(h)[:, None] ** 2 + np.fft.rfftfreq(w)[None, :] ** 2))
    if a.ndim == 2:
        return np.fft.irfft2(np.fft.rfft2(a) * g, s=(h, w)).astype(np.float32)
    return np.stack([blur(a[..., i], r) for i in range(a.shape[-1])], -1)


def scratches(size, count, seed, length=(.01, .08), angle=None):
    """가는 긁힌 자국. 0~1."""
    r = np.random.default_rng(seed)
    a = np.zeros((size, size), np.float32)
    for _ in range(count):
        n = int(size * r.uniform(*length))
        t = r.uniform(0, math.pi * 2) if angle is None else r.normal(*angle)
        bend = r.normal(0, .4) / max(n, 1)
        ang = t + bend * np.arange(n)
        x = (r.uniform(0, size) + np.cumsum(np.cos(ang))).astype(int) % size
        y = (r.uniform(0, size) + np.cumsum(np.sin(ang))).astype(int) % size
        a[y, x] = np.maximum(a[y, x], r.uniform(.25, 1) * np.sin(np.linspace(0, math.pi, n)) ** .5)
    return a


def normal_from_height(h, strength, wrap=True):
    """높이(픽셀 단위)에서 접선 공간 법선(OpenGL, Y 위)."""
    if wrap:
        dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * .5; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * .5
    else:
        dy, dx = np.gradient(h)
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(h)], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def blend_normals(a, b):
    n = np.stack([a[..., 0] + b[..., 0], a[..., 1] + b[..., 1], a[..., 2] * b[..., 2]], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


# ------------------------------------------------------------------ 저장
def to_srgb(a):
    a = np.clip(a, 0, 1)
    return np.where(a <= .0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - .055)


def save_png(path, rgb, alpha=None, srgb=False):
    """rgb는 아래쪽이 0행인 선형 값. srgb=True면 색 텍스처로 저장."""
    import OpenImageIO as oiio
    a = to_srgb(rgb) if srgb else np.clip(rgb, 0, 1)
    if a.ndim == 2:
        a = np.repeat(a[..., None], 3, -1)
    if alpha is not None:
        a = np.concatenate([a, np.clip(alpha, 0, 1)[..., None]], -1)
    dither = np.random.default_rng(0).random(a.shape[:2] + (1,), np.float32) - .5
    b = np.clip(a[::-1] * 255 + dither + .5, 0, 255).astype(np.uint8)
    b = np.ascontiguousarray(b)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    o = oiio.ImageOutput.create(path)
    spec = oiio.ImageSpec(b.shape[1], b.shape[0], b.shape[2], "uint8")
    spec.attribute("png:compressionLevel", 4)
    o.open(path, spec); o.write_image(b); o.close()


def save_set(name, color, metal, rough, ao, normal, height=None, tint=None):
    """Unity용 묶음: 색(A = 칠을 바꿀 수 있는 곳), 마스크(R 금속, G 가림, B 높이, A 매끄러움), 법선."""
    d = os.path.join(OUT, "Textures")
    save_png(os.path.join(d, f"{name}_Color.png"), color, tint, srgb=True)
    h = np.full_like(metal, .5) if height is None else height
    save_png(os.path.join(d, f"{name}_Mask.png"), np.stack([metal, ao, h], -1), 1 - rough)
    save_png(os.path.join(d, f"{name}_Normal.png"), normal * .5 + .5)


def preview_material(name, set_name=None):
    """구운 텍스처를 입힌 미리보기 재질."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    p = nt.nodes["Principled BSDF"]
    d = os.path.join(OUT, "Textures")

    def tex(suffix, data):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(os.path.join(d, f"{set_name or name}_{suffix}.png"), check_existing=False)
        t.image.alpha_mode = "CHANNEL_PACKED"
        if data:
            t.image.colorspace_settings.name = "Non-Color"
        return t
    c = tex("Color", False); k = tex("Mask", True); n = tex("Normal", True)
    nt.links.new(c.outputs[0], p.inputs["Base Color"])
    sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(k.outputs[0], sep.inputs[0])
    nt.links.new(sep.outputs[0], p.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
    nt.links.new(k.outputs[1], inv.inputs[1]); nt.links.new(inv.outputs[0], p.inputs["Roughness"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], p.inputs["Normal"])
    return m


def use_material(ob, mat):
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.material_index = 0


def clay():
    m = bpy.data.materials.new("clay"); m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (.35, .34, .33, 1); p.inputs["Roughness"].default_value = .55
    return m


def render(name, eye, target, lens=50, size=(1200, 750), samples=40, sun=(55, 0, 40), sun_power=3.2, sky=.9):
    s = bpy.context.scene
    if s.world is None:
        s.world = bpy.data.worlds.new("w")
    s.world.use_nodes = True
    bg = next(n for n in s.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (.42, .50, .62, 1); bg.inputs[1].default_value = sky
    for o in [o for o in s.objects if o.name.startswith("_pv")]:
        bpy.data.objects.remove(o)
    l = bpy.data.lights.new("_pv", "SUN"); l.energy = sun_power; l.angle = .05; l.color = (1, .86, .70)
    lo = link(bpy.data.objects.new("_pv_sun", l)); lo.rotation_euler = [math.radians(a) for a in sun]
    c = bpy.data.cameras.new("_pv"); c.lens = lens; c.clip_start = .01
    co = link(bpy.data.objects.new("_pv_cam", c)); co.location = eye
    co.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    s.camera = co
    s.render.resolution_x, s.render.resolution_y = size; s.render.resolution_percentage = 100
    s.cycles.samples = samples
    try:
        s.cycles.use_denoising = True; s.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        s.cycles.use_denoising = False
    s.view_settings.view_transform = "AgX"
    s.render.filepath = os.path.join(PREVIEW, name + ".png")
    bpy.ops.render.render(write_still=True)


def with_lod(ob, ratio):
    """멀리서 쓸 간단한 모양을 만든다. Unity가 이름(_LOD0, _LOD1)을 보고 자동으로 묶는다."""
    far = link(bpy.data.objects.new(ob.name + "_LOD1", ob.data.copy()))
    m = far.modifiers.new("d", "DECIMATE"); m.ratio = ratio
    apply_mods(far)
    ob.name += "_LOD0"
    return [ob, far]


def export(name, obs, armature=None):
    path = os.path.join(OUT, "Models", name + ".fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    everything = list(obs) + ([armature] if armature else [])
    activate(everything[0], *everything[1:])
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "ARMATURE", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=armature is None,
                             use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False,
                             bake_anim=False, use_armature_deform_only=False, path_mode="STRIP")
    print("EXPORT", path, {o.name: tris(o) for o in obs if o.type == "MESH"})
