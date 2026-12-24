"""1인칭 팔: 장갑 낀 손과 예비군 전투복 소매. 총의 원점(총열 중심선, 몸통 앞면)을 기준으로 만든다.

  blender --background --factory-startup --python arms.py                 처음부터 끝까지 만들고 굽는다
  blender --background --factory-startup --python arms.py -- part L       한 자세만 계산해 ART_CACHE 폴더에 둔다 (L, R, P, O, M을 동시에 돌린 뒤 위 명령을 쓰면 빠르다)

왼팔(ArmL)에는 손가락 모양이 셋 들어 있다: 총열 덮개를 쥔 모양(기본), 편 모양(Open), 탄창을 쥔 모양(Magazine).
탄창 모양은 손목을 기준으로 총열 덮개를 쥔 손과 같은 방향에 맞춰 두었다. 게임에서 손을 옮기고 돌리는 값은 끝날 때 찍히는 "탄창으로" 줄이며 WeaponView.cs에 적는다.

손 모양은 hand.py, 장갑은 glove.py. 총이나 휴대폰 모델이 바뀌면 다시 돌리면 손가락이 새 모양에 맞춰 잡는다."""
import sys, os, tempfile
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glove import *

FOLD = float(os.environ.get('FOLD', '12'))      # 천의 뻣뻣함: 클수록 주름이 굵다
CACHE = os.environ.get("ART_CACHE") or tempfile.mkdtemp(prefix="arms_")
GAP = .0012                                     # 살과 물건 사이에 들어가는 장갑 두께
SEAMS = ("leather", "side", "pad", "strap", "tab", "touch")


def grip(x, y, left):
    """손 방향: x = 손끝, y = 손등. 왼손은 엄지 방향을 뒤집는다."""
    R = frame(x, y).astype(float); R[:, 2] *= -1 if left else 1; return R


def model(name, off=(0, 0, 0)):
    """게임에 있는 모델을 Unity 좌표의 점과 면으로 읽는다."""
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", name + ".fbx")); V, F, n = [], [], 0
    for o in [o for o in bpy.data.objects if o not in before]:
        if o.type == "MESH": o.data.transform(o.matrix_world); v = coords(o); V.append(v + np.array(off)); F += [tuple(i + n for i in reversed(p.vertices)) for p in o.data.polygons]; n += len(v)
        bpy.data.objects.remove(o)
    return Thing(np.concatenate(V), F)


def pose(h, k):
    """쥐는 자세. 반환: 자세를 준 살, 손목 자리, 손 방향, 팔꿈치 방향, 쥐는 물건."""
    B_ = h.bones; palm = np.nonzero((h.weights[:, [B_.index(b) for b in ("hand", "ringm", "pinkym")]].sum(1) > .6) & (h.normal[:, 1] < -.2) & (h.v[:, 0] > .03))[0]; loose = lambda sp: {n: (s, 20, 20, 14) for n, s in zip(NAMES[1:], sp)}
    if k in "LO":           # 왼손: 총열 덮개를 아래에서 받친다. O는 같은 자리에서 손가락을 편 모양
        t = model("Rifle"); R = grip((.80, .16, .56), (.22, -.96, .02), True); W = np.array((0, 0, .175)) - R @ np.array((.088, -.0355, .006)); arm = unit((-.50, -.60, -.62)) * .46
        p = dict(thumb=(unit((.86, -.36, .42)), 8, 12, 8), cup=(5, 9), fore=np.linalg.inv(R) @ unit(arm), **loose((6, 1, -4, -9)))
        W = seat(h, p, t, W, R, -R[:, 1], palm, GAP)
        if k == "O": p.update(thumb=(unit((.78, -.30, .58)), 4, 12, 10), index=(8, 14, 20, 12), middle=(1, 16, 24, 14), ring=(-6, 18, 26, 15), pinky=(-13, 16, 26, 14)); t = None
        else: close(h, p, t, W, R, GAP); lay_thumb(h, p, t, W, R, GAP, (-.0235, .004, .205), (-1, .25, 0))
    if k == "M":            # 탄창을 쥔 왼손: 손바닥이 탄창 왼쪽 면을 덮고 손가락이 앞 모서리를 돌아 감싼다
        t = model("Rifle"); R = grip((.05, .40, .91), (-1, .10, .05), True); W = np.array((-.040, -.198, -.112)); arm = unit((-.42, -.62, -.66)) * .46
        p = dict(thumb=(unit((.80, -.45, .38)), 0, 20, 25), cup=(5, 10), fore=np.linalg.inv(R) @ unit(arm), **loose((5, 0, -5, -9)))
        W = seat(h, p, t, W, R, -R[:, 1], palm, GAP); close(h, p, t, W, R, GAP, start=((8, 12), (20, 30), (45, 50), (65, 75))); lay_thumb(h, p, t, W, R, GAP, (-.0135, -.092, -.048), (-1, .1, -.5))
    if k == "R":            # 오른손: 권총 손잡이를 세 손가락으로 감싸고 엄지는 왼쪽으로 넘긴다. 검지는 방아쇠울 밖 몸통에 편다
        t = model("Rifle"); R = grip((-.12, .13, .98), (1, .10, .10), False); W = np.array((.045, -.099, -.244)); arm = unit((.32, -.55, -.78)) * .40
        p = dict(thumb=(unit((.80, -.45, .38)), 0, 20, 25), cup=(5, 10), fore=np.linalg.inv(R) @ unit(arm), **loose((8, 1, -3, -6))); p["index"] = (12, -3, 14, 8)
        W = seat(h, p, t, W, R, -R[:, 1], palm, GAP); close(h, p, t, W, R, GAP, NAMES[2:], start=((45, 50), (65, 75), (80, 60))); lay_thumb(h, p, t, W, R, GAP, (-.020, -.050, -.160), (-1, .3, 0))
    if k == "P":            # 휴대폰을 쥔 왼손: 화면은 -z를 보고 손바닥이 뒤를 받친다. 원점은 휴대폰 가운데
        t = model("Phone", (0, 0, .005)); R = grip((1.1, .48, .02), (.10, -.10, 1), True); W = np.array((-.088, -.068, .030)); arm = unit((-.42, -.88, .30)) * .40
        p = dict(thumb=(unit((.80, -.46, .40)), 0, 10, 12), cup=(4, 8), fore=np.linalg.inv(R) @ unit(arm), **loose((5, 0, -5, -11)))
        W = seat(h, p, t, W, R, -R[:, 1], palm, GAP); clear = lambda q: .02 * max((.0345 - q[:, 0].min()) * 1000, 0) ** 2                                   # 손가락 끝이 화면 글자를 가리지 않게
        close(h, p, t, W, R, GAP, start=((8, 12), (18, 25), (30, 45), (50, 60)), extra=clear); lay_thumb(h, p, t, W, R, GAP, (-.0405, .030, -.002), (-1, .1, -.45))
    np.savez(os.path.join(CACHE, f"pose_{k}.npz"), W=W, R=R, arm=arm)
    return h.skin(p, mush=True), W, R, arm, t


def sleeve(name, wrist, elbow, seed):
    """소매: 천을 길게 만든 뒤 팔 길이로 밀어 접어 실제 주름을 얻는다."""
    ax = unit(elbow - wrist); L = np.linalg.norm(elbow - wrist); arm_a, arm_b = wrist + ax * .012, wrist + ax * L
    body = Field(np.minimum(arm_a, arm_b) - .09, np.maximum(arm_a, arm_b) + .09, .004).capsule(arm_a - ax * .05, arm_b + ax * .06, .029, .049).mesh("arm", "skin")
    n, m = 56, int(L * 165); side = unit(np.cross(ax, (0, 1, 0))); up = np.cross(side, ax); v, fc = [], []
    for i in range(m + 1):
        t = i / m; r = .0385 + .0235 * smoothstep(.02, .65, np.float32(t)) + (.0015 * math.sin(t * 40) if t > .1 else 0)
        c = arm_a + ax * (t * (L - .012))
        for k in range(n): a = 2 * math.pi * k / n; v.append(c + (side * math.cos(a) + up * math.sin(a)) * r)
    fc = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(m) for k in range(n)]
    o = mesh_object(name, to_blender(np.array(v)), fc, slot("camo")); fix_normals(o); uv = o.data.uv_layers.new(name="UVMap").data
    for q in o.data.polygons:                                                       # 천을 길이 방향으로 한 줄 잘라 펼친 모양
        ks = [o.data.loops[l].vertex_index % n for l in q.loop_indices]; wrap = max(ks) == n - 1 and min(ks) == 0
        for l, k in zip(q.loop_indices, ks): uv[l].uv = ((n if wrap and k == 0 else k) / n * .30, (o.data.loops[l].vertex_index // n) / m * L)
    j = lumps(coords(o), .20, seed)[:, None] * normals(o) * .0022; set_coords(o, coords(o) + j)
    along = lambda p: (p - arm_a) @ ax / (L - .012)
    pin = lambda p: np.maximum(smoothstep(.055, .03, along(p)), smoothstep(.95, .99, along(p)))
    drape(o, [body], pin, .0, 40, .003, 12, FOLD, .8, move=lambda p: p - ax * ((L * .20) * np.clip(along(p), 0, 1) ** 1.0)[:, None])
    bpy.data.objects.remove(body)
    # 접힌 만큼 줄어든 길이를 되돌린다: 팔 전체를 따라 늘려 화면 밖까지 닿게 한다
    low = link(bpy.data.objects.new(name + "_low", o.data.copy())); count = len(low.data.vertices); subdivide(o, 2)
    p = coords(o); q = normals(o); set_coords(o, p + q * (lumps(p, .07, seed + 3) * .00045)[:, None]); set_coords(low, coords(o)[:count])      # 나눈 모양의 앞쪽 점들이 원래 점이다
    # 소매 끝단: 두꺼운 띠와 단추 덮개
    cuff = Field(arm_a - .08, arm_a + .08, .0016); cuff.capsule(arm_a - ax * .002, arm_a + ax * .034, .0415, .0425, 0); cuff.capsule(arm_a - ax * .05, arm_a + ax * .003, .0365, .0365, .003, cut=True)
    cuff.half(arm_a - ax * .004, -ax); cuff.half(arm_a + ax * .032, ax)
    cuff.box(arm_a + ax * .015 + side * .040, (.020, .010, .004), .003, np.stack([up, ax, side], 1), .002)
    cuff.displace(lambda r: lumps(r, .11, seed + 5) * .0010)
    return [o, cuff.mesh(name + "_cuff", "camo", relax=1)], low


def gloved(k, h):
    """장갑 낀 손 하나. 꼭짓점마다 바탕 자세의 자리와 재단선까지의 거리를 적어 둔다 (텍스처를 그릴 때 쓴다)."""
    v, W, R, arm, t = pose(h, k); fh, rh, xh, f2, r2, F2 = wear(h, v, t, W, R); X, D, F, c, X2 = finish(h, fh, rh, xh, f2, r2, F2)
    def build(name, x, f, data):
        keep = (rh[f][:, :, 0] > -.040).all(1); f = f[keep]; used = np.unique(f); new = np.full(len(rh), -1); new[used] = np.arange(len(used)); f = new[f]
        if np.linalg.det(R) > 0: f = f[:, ::-1]                                    # Unity에서 Blender로 갈 때 한 번 뒤집힌다
        o = mesh_object(name, to_blender(world(x[used], W, R)), f, slot("glove")); o.data.shade_smooth()
        for n, a in data.items():
            a = np.asarray(a, np.float32)[used]
            for i, col in enumerate(a.T if a.ndim == 2 else [a]): o.data.attributes.new(f"{n}{i}" if a.ndim == 2 else n, "FLOAT", "POINT").data.foreach_set("value", col)
        return o
    finger = (c.s > 20) & (c.r < .02); weave = np.where(finger[:, None], np.stack([c.s * .001, np.radians(c.phi) * .0092], 1), rh[:, [0, 2]])
    data = {"rest": rh, "weave": weave, **{s + "_d": D[s][0] for s in SEAMS}, **{s + "_a": D[s][1] for s in SEAMS}}
    return build("Glove" + k, X, fh, data), build(f"Glove{k}_low", X2, f2, {"rest": rh, "side_d": D["side"][0]}), W, arm


def shape(k):
    """다른 손가락 모양 하나: 가벼운 장갑의 점 자리만 구해 둔다. 점의 순서는 어느 자세나 같다."""
    h = Hand().bind(); v, W, R, arm, t = pose(h, k); fh, rh, xh, f2, r2, F2 = wear(h, v, t, W, R); X2 = finish(h, fh, rh, xh, f2, r2, F2)[4]; used = np.unique(f2[(r2[f2][:, :, 0] > -.040).all(1)])
    np.savez(os.path.join(CACHE, f"shape_{k}.npz"), v=world(X2[used], W, R), W=W, R=R, arm=arm); print("SHAPE", k, len(used), "점")


def quaternion(Q):
    """Unity 회전 (x, y, z, w)."""
    q = Matrix(Q.tolist()).to_quaternion(); return (q.x, q.y, q.z, q.w)


def fingers(lows):
    """왼팔의 가벼운 모양들에 편 모양과 탄창 모양을 셰이프 키로 넣는다. 소매는 손목을 축으로 팔 방향만 돌린다."""
    z = np.load(os.path.join(CACHE, "pose_L.npz")); W, R, arm = z["W"], z["R"], z["arm"]
    for k, name in (("O", "Open"), ("M", "Magazine")):
        z = np.load(os.path.join(CACHE, f"shape_{k}.npz")); Q = z["R"] @ R.T; back = lambda p: (p - z["W"]) @ Q + W; swing = turn(arm, Q.T @ z["arm"])      # (p - W) @ Q 는 Q를 거꾸로 돌린 것
        for o in lows:
            if not o.data.shape_keys: o.shape_key_add(name="Basis")
            p = coords(o); q = back(z["v"]) if "Glove" in o.name else (p - W) @ swing.T + W; assert len(p) == len(q), (o.name, len(p), len(q))
            o.shape_key_add(name=name).data.foreach_set("co", to_blender(q).astype(np.float32).ravel())
            print(f"  {name:8s} {o.name:18s} 옮긴 거리(mm) 평균 {np.linalg.norm(q - p, axis=1).mean() * 1000:.1f} 최대 {np.linalg.norm(q - p, axis=1).max() * 1000:.1f}")
        print("탄창으로" if k == "M" else "펴기", "손목", np.round(W, 4), "→", np.round(z["W"], 4), "회전", np.round(quaternion(Q), 4), "팔 꺾임", round(math.degrees(math.acos(np.clip(unit(arm) @ unit(Q.T @ z["arm"]), -1, 1))), 1))


def attr(o, n): a = np.empty(len(o.data.vertices), np.float32); o.data.attributes[n].data.foreach_get("value", a); return a


def flatten(o):
    """실제 장갑처럼 손등과 손바닥 두 장으로 갈라 펼친다. 주름지고 굽은 모양이 아니라 손을 편 모양에서 펼치므로 조각이 둘뿐이다."""
    flat = link(bpy.data.objects.new("flat", o.data.copy())); set_coords(flat, np.stack([attr(o, f"rest{i}") for i in range(3)], 1)); me = flat.data; side = attr(o, "side_d")
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); mark = np.array([np.mean([side[v.index] for v in f.verts]) > 0 for f in bm.faces]); seen = np.zeros(len(mark), bool)
    for f in bm.faces:                                                               # 작은 섬은 둘레 조각에 붙인다
        if seen[f.index]: continue
        group, stack = [], [f]; seen[f.index] = True
        while stack:
            g = stack.pop(); group.append(g.index)
            for e in g.edges:
                for x in e.link_faces:
                    if not seen[x.index] and mark[x.index] == mark[f.index]: seen[x.index] = True; stack.append(x)
        if len(group) < 400: mark[group] = ~mark[group]
    for e in bm.edges: e.seam = bool(len(e.link_faces) == 2 and mark[e.link_faces[0].index] != mark[e.link_faces[1].index])
    bm.to_mesh(me); bm.free()
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    activate(flat); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=.002); bpy.ops.object.mode_set(mode="OBJECT")
    a = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", a); u = o.data.uv_layers.new(name="UVMap") if not o.data.uv_layers else o.data.uv_layers[0]; u.data.foreach_set("uv", a); bpy.data.objects.remove(flat); return o


def part(k):
    """팔 하나: 장갑, 소매, 끝단, 그리고 서로 가리는 어두움. 반환: 정밀한 모양들, 가벼운 모양들."""
    h = Hand().bind(); g, gl, W, arm = gloved(k, h); (s, c), sl = sleeve("Sleeve" + k, W.astype(np.float32), (W + arm).astype(np.float32), dict(L=9, R=4, P=14)[k])
    gl.hide_render = sl.hide_render = True; shade_ao([g, s, c], .05, 24); gl.hide_render = sl.hide_render = False      # 가벼운 모양은 거의 같은 자리에 있어서, 두면 얼룩진 그늘을 드리운다
    flatten(gl); cl = lighten(c, 1100, f"Sleeve{k}_cuff_low"); activate(cl)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=.003, area_weight=.4, correct_aspect=True, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT")
    return [g, s, c], [gl, sl, cl]


def stash(k, obs): bpy.data.libraries.write(os.path.join(CACHE, f"arm_{k}.blend"), {o for g in obs for o in g}, fake_user=True)
def fetch(k):
    path = os.path.join(CACHE, f"arm_{k}.blend")
    if not os.path.exists(path): return part(k)
    names = ["Glove" + k, "Sleeve" + k, f"Sleeve{k}_cuff"]
    with bpy.data.libraries.load(path, link=False) as (a, b): b.objects = names + [n + "_low" for n in names]
    obs = list(b.objects); old = {m for o in obs for m in o.data.materials}
    for o in obs: link(o); o.data.materials.clear()
    for m in old: bpy.data.materials.remove(m)
    for o in obs: o.data.materials.append(slot("glove" if "Glove" in o.name else "camo"))
    return obs[:3], obs[3:]


def spread_out(lows, margin=.0025):
    """조각들을 같은 배율로 맞춰 한 장에 담는다."""
    activate(lows[0], *lows[1:]); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.uv.pack_islands(rotate=True, margin=margin, shape_method="CONCAVE"); bpy.ops.object.mode_set(mode="OBJECT")


def carry(low, high, size, fields):
    """꼭짓점에 적어 둔 값들을 텍스처로 옮긴다. fields = (이름, 배율, 더할 값) 목록."""
    s = bpy.context.scene; s.cycles.samples = 1; s.cycles.use_denoising = False; b = s.render.bake; b.margin = 0; b.use_selected_to_active = True; b.cage_extrusion = .004; b.max_ray_distance = .0096; out = {}
    for i in range(0, len(fields), 3):
        part_ = fields[i:i + 3]
        def build(nt, sock):
            c = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(c.outputs[0], sock)
            for j, (n, k, add) in enumerate(part_):
                a = nt.nodes.new("ShaderNodeAttribute"); a.attribute_name = n; m = nt.nodes.new("ShaderNodeMath"); m.operation = "MULTIPLY_ADD"; m.inputs[1].default_value = k; m.inputs[2].default_value = add; nt.links.new(a.outputs["Fac"], m.inputs[0]); nt.links.new(m.outputs[0], c.inputs[j])
        for m in {*low.data.materials, *high.data.materials}: _emit_(m, build)
        im = bpy.data.images.new("t", size, size, alpha=False, float_buffer=True); im.colorspace_settings.name = "Non-Color"
        for m in low.data.materials: t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; m.node_tree.nodes.active = t; t.select = True
        activate(low, high); bpy.context.view_layer.objects.active = low; bpy.ops.object.bake(type="EMIT"); a = read(im); bpy.data.images.remove(im)
        for j, (n, k, add) in enumerate(part_): out[n] = (a[..., j] - add) / k
    return out


def _emit_(m, build):
    import kit
    kit._emit(m, build)


def digital_camo(p):
    """화강암 디지털 무늬를 흉내 낸 네모 점 위장. 실제 점 크기는 5 mm."""
    q = np.floor(p / .0052) * .0052
    a, b, c = (noise3(q, s, 3.6, 70 + i, 64) for i, s in enumerate((.42, .30, .20)))
    col = np.broadcast_to(np.array((.118, .124, .098), np.float32), p.shape).copy()                 # 바탕: 회녹색
    for m, k in ((a + .3 * c > .30, (.066, .078, .048)), (b + .3 * c > .55, (.092, .070, .048)), (a - b * .5 < -.95, (.200, .190, .152)), (c * .8 + b * .5 < -1.05, (.026, .027, .024))): col[m] = k
    return col


def blend(a, b, t): return a + (np.asarray(b, np.float32) - a) * np.asarray(t, np.float32)[..., None]


def paint_glove(q, ao, curve):
    """장갑의 색, 거칠기, 잔요철(m). q = 바탕 자세의 자리와 재단선까지의 거리."""
    rest = np.stack([q["rest0"], q["rest1"], q["rest2"]], -1).astype(np.float32); ridge = smoothstep(.512, .575, curve); crease = smoothstep(.492, .435, curve)
    big, mid, fine, grain = lumps(rest, .16, 1), noise3(rest, .050, 3.2, 2), noise3(rest, .016, 2.2, 3), noise3(rest, .0052, 1.0, 4); inside = lambda n, w=.0002: smoothstep(-w, w, q[n + "_d"])
    # 손등 천: 엇갈려 짠 올
    u, v = q["weave0"] * 1000, q["weave1"] * 1000; row = np.floor(v / .95); fu = (u / 1.25 + .5 * (row % 2)) % 1 - .5; fv = (v / .95) % 1 - .5; knot = np.sqrt(np.clip(1 - 3.4 * fu * fu - 3.4 * fv * fv, 0, 1))
    col = np.array((.047, .051, .040), np.float32) * (1 + .10 * mid + .08 * fine + .06 * grain)[:, None] * (.62 + .50 * knot)[:, None]; rou = .88 - .05 * knot; h = .00013 * knot + .00002 * grain
    col = blend(col, (.105, .100, .080), ridge * .40)
    # 손바닥과 손끝 가죽: 잔주름과 닳아 반들거리는 자리
    vein = np.clip(1 - np.abs(noise3(rest, .021, 2.4, 41)) / .20, 0, 1) ** 2; vein2 = np.clip(1 - np.abs(noise3(rest, .009, 2.0, 43)) / .22, 0, 1) ** 2; t = inside("leather")
    c = np.array((.132, .092, .056), np.float32) * (1 + .13 * mid + .11 * fine + .06 * grain)[:, None]; c = blend(c, (.215, .160, .106), ridge * .45); c = blend(c, (.050, .035, .022), np.clip(crease * .55 + vein * .20 + vein2 * .12, 0, .8)); worn = np.clip(smoothstep(.1, 1.7, mid + .5 * big), 0, 1); c = blend(c, (.080, .058, .039), worn * .42)
    col = col + (c - col) * t[:, None]; rou = rou + ((.66 + .06 * fine - .14 * worn - .10 * ridge) - rou) * t; h = h + ((.000028 * fine + .000020 * grain - .000060 * vein - .000040 * vein2) - h) * t
    # 손등 보호대와 조임띠
    t = inside("pad"); c = np.array((.030, .032, .029), np.float32) * (1 + .10 * mid + .06 * fine)[:, None]; c = blend(c, (.088, .086, .074), ridge * .50); col += (c - col) * t[:, None]; rou += ((.60 + .05 * fine - .10 * ridge) - rou) * t; h += (.000022 * fine + .000018 * grain - h) * t
    t = inside("strap"); web = np.abs(((q["rest0"] * 1000 / 1.7) % 1) - .5) * 2; c = np.array((.036, .038, .031), np.float32) * ((1 + .10 * mid) * (.72 + .40 * web))[:, None]; col += (c - col) * t[:, None]; rou += (.86 - rou) * t; h += (.00016 * web - h) * t
    t = inside("tab"); c = np.array((.066, .062, .045), np.float32) * (1 + .12 * mid + .08 * fine)[:, None]; col += (c - col) * t[:, None]; rou += (.70 - rou) * t; h += (.00002 * fine - h) * t
    # 엄지와 검지 끝: 휴대폰 화면을 누르는 천
    t = inside("touch", .0005) * .75; dot = np.sqrt(np.clip(1 - 5 * (((u / 1.5) % 1 - .5) ** 2 + ((v / 1.5) % 1 - .5) ** 2), 0, 1)); c = np.array((.074, .062, .050), np.float32) * (.75 + .4 * dot)[:, None]; col += (c - col) * t[:, None]; rou += (.80 - rou) * t; h += (.00008 * dot - h) * t
    # 박음질: 재단선 안쪽으로 난 실 한 줄
    on_tip = smoothstep(.003, .008, q["leather_d"]) * (np.abs(q["side_d"]) < .004)
    for n, at, mask in (("leather", .0014, 1.), ("side", .0013, on_tip), ("side", -.0013, on_tip), ("pad", .0016, 1.), ("tab", .0013, 1.)):
        d = np.abs(q[n + "_d"] - at); a = (q[n + "_a"] / .0033) % 1; w = smoothstep(.00046, .00026, d) * smoothstep(.0, .07, a) * smoothstep(.72, .65, a) * mask; hole = smoothstep(.00055, .00025, d) * smoothstep(.62, .74, a) * smoothstep(1.0, .9, a) * mask
        col = blend(col, np.array((.250, .205, .130)), w * .85); col = blend(col, (.018, .015, .012), hole * .7); rou += (.75 - rou) * w; h += .00022 * w - .00012 * hole
    dust = np.clip(smoothstep(.6, 2.3, mid + .4 * fine + .3 * big), 0, 1) * .22; col = blend(col, (.150, .120, .084), dust)
    gap = np.exp(-(q["leather_d"] / .0007) ** 2) * .5; col *= (1 - gap)[:, None]; return col, rou, h


def compose(name, low_area, pos, ids, nor, dat, has, glove, size):
    """부위별 색, 거칠기, 때."""
    ao, curve = dat[..., 0], dat[..., 1]; col = np.full(pos.shape, .1, np.float32); rou = np.full(ids.shape, .85, np.float32); high = np.zeros(ids.shape, np.float32); px = math.sqrt(low_area / max(1, has.sum()))      # 텍셀 하나의 실제 크기(m)
    k = has & (ids == slot_id("camo")); p = pos[k]; big, mid, fine, grain = lumps(p, .30, 1), noise3(p, .09, 3.6, 2), noise3(p, .022, 2.8, 3), noise3(p, .006, 1.2, 4); ridge = smoothstep(.515, .58, curve[k]); crease = smoothstep(.49, .43, curve[k])
    c = digital_camo(p) * (1 + .05 * fine + .06 * grain)[:, None]; c = blend(c, c * 1.35 + .012, ridge * .55); c = blend(c, c * .62, crease * .6)                                                                # 접힌 모서리는 바래고 골은 어둡다
    col[k] = blend(c, (.150, .118, .080), np.clip(smoothstep(.2, 2.0, mid + .5 * big) * .45, 0, 1)); rou[k] = .88 + .03 * fine; high[k] = (grain * .11 + fine * .15) * px
    k = has & (ids == slot_id("glove")); col[k], rou[k], high[k] = paint_glove({n: a[k] for n, a in glove.items()}, ao[k], curve[k])
    col *= (.50 + .50 * smoothstep(.12, .9, ao))[..., None]; high = grow(high[..., None], has)[..., 0]; nf = blend_normals(nor, normal_from_height(high / px, 1., wrap=False)); fill = lambda a: grow(a if a.ndim == 3 else a[..., None], has)
    save_set(name, fill(col), np.zeros((size, size), np.float32), fill(rou)[..., 0], fill(ao)[..., 0] * .8 + .2, fill(nf))


def area(obs):
    return sum(p.area for o in obs for p in o.data.polygons)


def main(size):
    import time; T = time.time(); say = lambda s: print(f"{s} {time.time() - T:.0f}s", flush=True)
    reset()
    for k in "OM":
        if not os.path.exists(os.path.join(CACHE, f"shape_{k}.npz")): shape(k)
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    parts = {k: fetch(k) for k in "RLP"}; off = B((3, 0, 0)); say("모양")
    for o in parts["P"][0] + parts["P"][1]: o.data.transform(Matrix.Translation(off))      # 굽는 동안 겹치지 않게 떼어 둔다
    highs = [o for k in "RLP" for o in parts[k][0]]; lows = [o for k in "RLP" for o in parts[k][1]]
    spread_out(lows); say("펴기"); nor, dat, has = transfer(list(zip(lows, highs)), size, .004); say("굽기")
    copy = lambda obs, n: join(n, [link(bpy.data.objects.new("t", o.data.copy())) for o in obs]); gl, gh = copy([o for o in lows if "Glove" in o.name], "gl"), copy([o for o in highs if "Glove" in o.name], "gh")
    glove = carry(gl, gh, size, [(f"rest{i}", 2., .5) for i in range(3)] + [("weave0", 2., .5), ("weave1", 2., .5)] + [(s + "_d", 30., .5) for s in SEAMS] + [(s + "_a", 1., 0.) for s in SEAMS if s not in ("strap", "touch")]); say("재단선")
    for o in (gl, gh, *highs): bpy.data.objects.remove(o)
    whole = copy(lows, "All"); a = area(lows); pos = bake(whole, size, "position"); ids = np.rint(bake(whole, size, "id")[..., 0] * 64).astype(int); bpy.data.objects.remove(whole)
    pos = np.stack([-pos[..., 0], pos[..., 2], -pos[..., 1]], -1); compose("Arms", a, pos, ids, nor, dat, has, glove, size); say("칠하기")
    for o in lows[6:]: o.data.transform(Matrix.Translation(-off))
    fingers(lows[3:6]); m = preview_material("Arms"); out = [join("ArmR", lows[:3]), join("ArmL", lows[3:6]), join("ArmPhone", lows[6:])]
    for o in out: use_material(o, m)
    for o in out:
        for n in [a.name for a in o.data.attributes if a.data_type == "FLOAT" and a.domain == "POINT"]: o.data.attributes.remove(o.data.attributes[n])
        for n in [a.name for a in o.data.color_attributes]: o.data.color_attributes.remove(o.data.color_attributes[n])
    export("Arms", out); say("내보내기")
    if os.environ.get("ART_NOSHOW"): return
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", "Rifle.fbx")); gun = [o for o in bpy.data.objects if o not in before]; rm = preview_material("Rifle")
    for o in gun:
        if o.type == "MESH": use_material(o, rm)
    out[2].hide_render = True
    render("arms_hip", B((-.112, .150, -.325)), B((-.02, -.01, .17)), 60, (1200, 900), 32, sun=(50, 0, 140)); render("arms_L", B((-.36, .12, .06)), B((-.02, -.03, .16)), 60, (1200, 900), 32, sun=(50, 0, 120))
    for o in gun + out[:2]: o.hide_render = True
    out[2].hide_render = False; import world as W_; before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", "Phone.fbx"))
    for o in bpy.data.objects:
        if o not in before: o.location += B((0, 0, .005))
    render("arms_phone", B((.03, .012, -.195)), B((0, -.012, 0)), 30, (1200, 900), 32, sun=(50, 0, 160)); render("arms_thumb", B((-.14, .05, -.20)), B((-.045, .005, 0)), 60, (1200, 900), 32, sun=(50, 0, 160)); say("그림")


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if a[:1] == ["part"] and a[1] in "OM": reset(); shape(a[1])
    elif a[:1] == ["part"]: reset(); obs = part(a[1]); stash(a[1], obs); print("PART", a[1], [[tris(o) for o in g] for g in obs])
    else: main(int(os.environ.get("ART_SIZE", "2048")))
