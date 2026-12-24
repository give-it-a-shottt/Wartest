"""인물 여럿: 이미 다듬어 둔 두 사람(Sejin, Soldier)의 몸에서 얼굴이 다른 사람과 장구를 만든다.
원래 모델과 Art/캐릭터의 .blend는 읽기만 한다. 얼굴은 늘 좌우가 똑같이 바뀐다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soldier import *
from mathutils.bvhtree import BVHTree
import kit

HOME = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); ART = os.environ.get("ART_BASE", os.path.join(HOME, "Assets", "Game", "Art"))
def mix(a, b, t):
    """점 목록에서도 쓰는 섞기."""
    t = np.asarray(t); return a * (1 - (t[..., None] if np.ndim(a) > t.ndim else t)) + b * (t[..., None] if np.ndim(a) > t.ndim else t)


TITLE = dict(Sejin="오세진", Soldier="적병사")


# ------------------------------------------------------------------ 몸 읽기
def rigid(a, b):
    """a를 b로 옮기는 회전과 이동 (b = a @ R.T + t)."""
    ca, cb = a.mean(0), b.mean(0); u, _, vt = np.linalg.svd((a - ca).T @ (b - cb)); d = np.diag([1, 1, np.sign(np.linalg.det(vt.T @ u.T))]); R = vt.T @ d @ u.T; return R, cb - R @ ca


class Man:
    """몸 하나: 거리별 모양 셋, 뼈 자리, 얼굴 좌표(x = 0이 대칭면, y 위, z 앞)."""
    def __init__(s, model):
        s.model = model; old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(ART, "Models", model + ".fbx")); new = [o for o in bpy.data.objects if o not in old]
        s.lod = sorted([o for o in new if o.type == "MESH"], key=lambda o: o.name)
        for o in s.lod: o.parent = None; o.modifiers.clear(); o.name = f"{model}_{o.name[-1]}"
        for o in new:
            if o.type != "MESH": bpy.data.objects.remove(o)
        with bpy.data.libraries.load(os.path.join(HOME, "Art", "캐릭터", TITLE[model] + ".blend"), link=False) as (a, b): b.objects = [TITLE[model], "Armature"]
        ob, arm = b.objects; n = len(ob.data.vertices); a0 = np.empty(n * 3, np.float32); ob.data.attributes["a0"].data.foreach_get("vector", a0); a0 = a0.reshape(-1, 3); a0 = np.stack([-a0[:, 0], a0[:, 2], -a0[:, 1]], 1)
        aim = coords(s.lod[0]); w = s.weights(s.lod[0]); k = w["Head"] > .95; s.R, s.t = rigid(a0[k], aim[k]); err = np.abs(a0[k] @ s.R.T + s.t - aim[k]).max(); print(model, "머리 점", k.sum(), "맞춤 오차", round(float(err) * 1000, 2), "mm")
        back = {h: n for n, h, *_ in BONES}; tips = {t: n for n, h, t, *_ in BONES}
        for b_ in arm.data.bones:
            u = lambda v: vec(-v[0], v[2], -v[1]); row = next(x for x in BONES if x[0] == b_.name); JOINT[row[1]] = u(b_.head_local)
            if row[2] not in back: JOINT[row[2]] = u(b_.tail_local)
        bpy.data.objects.remove(ob); bpy.data.objects.remove(arm)

    @staticmethod
    def weights(o):
        n = len(o.data.vertices); names = [g.name for g in o.vertex_groups]; w = {x: np.zeros(n, np.float32) for x in names}
        for v in o.data.vertices:
            for g in v.groups: w[names[g.group]][v.index] = g.weight
        return w

    def face(s, p): return (np.asarray(p) - s.t) @ s.R                                         # 게임 자세 → 얼굴 좌표
    def game(s, q): return np.asarray(q) @ s.R.T + s.t


# ------------------------------------------------------------------ 얼굴
TH, YY = np.radians(np.arange(0, 181, 2.)), np.arange(1.50, 1.80, .002)


class Head:
    """얼굴 겉면을 둘레 각도와 높이의 표로 읽는다. 표를 고치면 모든 거리의 모양이 함께 바뀐다."""
    def __init__(s, man):
        s.man = man; o = man.lod[0]; q = man.face(coords(o)); w = man.weights(o); keep = (w["Head"] + w["Neck"]) > .6; f = [list(p.vertices) for p in o.data.polygons]; f = [x for x in f if all(keep[i] for i in x)]
        s.tree = BVHTree.FromPolygons(q.tolist(), f); s.zc = float(np.median(q[(w["Head"] > .95) & (np.abs(q[:, 0]) > .04)][:, 2])); s.r = np.full((len(TH), len(YY)), np.nan, np.float32)
        for i, t in enumerate(TH):
            for j, y in enumerate(YY):
                r = []
                for x in (1, -1):
                    d = Vector((x * math.sin(t), 0, math.cos(t))); h = s.tree.ray_cast(Vector((0, y, s.zc)) + d * .30, -d, .30)
                    if h[0] is not None: r.append(.30 - h[3])
                if r: s.r[i, j] = np.mean(r)

    def table(s, q):
        q = np.asarray(q); t = np.arctan2(np.abs(q[:, 0]), q[:, 2] - s.zc); return np.degrees(t) / 2, (q[:, 1] - YY[0]) / .002, np.hypot(q[:, 0], q[:, 2] - s.zc)


def bilinear(a, i, j):
    i, j = np.clip(i, 0, a.shape[0] - 1.001), np.clip(j, 0, a.shape[1] - 1.001); i0, j0 = i.astype(int), j.astype(int); u, v = i - i0, j - j0
    return (a[i0, j0] * (1 - u) + a[i0 + 1, j0] * u) * (1 - v) + (a[i0, j0 + 1] * (1 - u) + a[i0 + 1, j0 + 1] * u) * v


def soft(a, si, sj):
    """표를 매끈하게 한다. 빈 칸은 빼고 섞고, 얼굴 한가운데와 뒤통수 가운데에서는 거울처럼 이어진다."""
    ok = np.isfinite(a).astype(np.float32); b = np.where(ok > 0, a, 0)
    def run(x, s, ax):
        n = int(s * 3) + 1; k = np.exp(-.5 * (np.arange(-n, n + 1) / s) ** 2); k /= k.sum(); p = np.pad(x, [(n, n) if i == ax else (0, 0) for i in (0, 1)], mode="reflect" if ax == 0 else "edge"); return np.apply_along_axis(lambda v: np.convolve(v, k, "valid"), ax, p)
    return run(run(b, si, 0), sj, 1) / np.maximum(run(run(ok, si, 0), sj, 1), 1e-3)


def bump(t, y, st, sy):
    """둘레 각도 t(도), 높이 y(mm)를 가운데로 하는 둥근 언덕."""
    return np.exp(-.5 * (((np.degrees(TH) - t) / st)[:, None] ** 2 + ((YY * 1000 - y) / sy)[None] ** 2))


def gate(x, a, b, c, d): return smoothstep(a, b, x) * smoothstep(d, c, x)


def fair(head):
    """관자놀이에서 턱까지의 옆선을 한 줄로 고르게 잇는다: 눈 옆의 꺼진 곳을 채우고, 입 옆까지 내려온 볼을 거두어 광대 자리로 올리고, 머리카락이 시작되는 턱을 눕힌다."""
    t, y = np.degrees(TH)[:, None], YY[None] * 1000; r = head.r; s = soft(r, 3.2, 8.); side = gate(t, 24, 40, 74, 84) * gate(y, 1545, 1566, 1700, 1722)
    ledge = gate(t, 40, 60, 150, 168) * gate(y, 1628, 1652, 1706, 1726) * (1 - gate(t, 78, 88, 112, 122) * smoothstep(1662, 1650, y)); d = (s - r) * np.maximum(side * .75, ledge * .75) * 1000
    d = np.where(np.isfinite(d), d, 0); d = np.clip(d, -7, 7) - 5.2 * bump(36, 1594, 15, 15) + 1.4 * bump(52, 1642, 11, 11) - 2.6 * bump(40, 1673, 12, 9) - 1.2 * bump(62, 1600, 10, 14)
    return soft(d, 1.0, 2.0) * gate(y, 1540, 1556, 1735, 1755) / 1000


def warp(man, head, table, moves=(), scale=(0, 0)):
    """표(둘레 각도, 높이 → 바깥으로 민 거리)와 부위별 옮김을 모든 거리의 모양에 똑같이 준다. moves: (각도, 높이 mm, 퍼짐 mm, 옆, 위, 앞 mm)."""
    for o in man.lod:
        p = coords(o); w = man.weights(o); q = man.face(p).astype(np.float32); on = np.clip((w["Head"] + w["Neck"] - .5) * 2, 0, 1); i, j, rad = head.table(q); ref = bilinear(np.where(np.isfinite(head.r), head.r, 9), i, j); close = smoothstep(.016, .007, np.abs(rad - ref))
        e = np.stack([q[:, 0], 0 * rad, q[:, 2] - head.zc], 1) / np.maximum(rad, 1e-4)[:, None]; d = e * (bilinear(table, i, j) * close)[:, None]; sx = np.tanh(q[:, 0] / .004)
        for t, y, s, dx, dy, dz in moves:
            a = math.radians(t); r = float(bilinear(np.nan_to_num(head.r), np.array([t / 2]), np.array([(y / 1000 - YY[0]) / .002]))[0]); c = vec(math.sin(a) * r, y / 1000, math.cos(a) * r + head.zc); g = np.exp(-.5 * ((np.abs(q[:, 0]) - c[0]) ** 2 + (q[:, 1] - c[1]) ** 2 + (q[:, 2] - c[2]) ** 2) / (s / 1000) ** 2)
            d += np.stack([sx * dx, 0 * sx + dy, 0 * sx + dz], 1) * g[:, None] / 1000
        wide, long = scale; up = smoothstep(1.545, 1.60, q[:, 1]); d[:, 0] += q[:, 0] * wide * up; d[:, 1] -= long / 1000 * smoothstep(1.640, 1.560, q[:, 1]) * smoothstep(-.02, .02, q[:, 2] - head.zc)
        set_coords(o, man.game(q + d) * on[:, None] + p * (1 - on[:, None])); o.data.shade_smooth()


# ------------------------------------------------------------------ 사람마다 다른 얼굴
# 높이(mm): 세진 눈썹 1672, 눈 1648, 코끝 1607, 입 1575, 턱 1550 / 적 병사 눈썹 1664, 눈 1642, 코끝 1604, 입 1573, 턱 1542
def looks(jaw=0, chin=0, chinw=0, cheek=0, fat=0, nosew=0, nose=0, bridge=0, brow=0, lip=0, base="Sejin"):
    jaw, chin, chinw, cheek, fat, nosew, nose, bridge, brow, lip = (1.5 * v for v in (jaw, chin, chinw, cheek, fat, nosew, nose, bridge, brow, lip)); b, e, n, m, c = (1672, 1648, 1607, 1575, 1550) if base == "Sejin" else (1664, 1642, 1604, 1573, 1542)
    return [(58, m + 2, 16, jaw, 0, 0), (6, c + 2, 13, 0, -chin * .5, chin), (24, c + 4, 11, chinw, 0, 0), (46, e - 22, 13, cheek * .8, 0, cheek * .5), (40, m + 16, 15, fat * .8, 0, fat * .6), (12, n, 7, nosew, 0, 0), (0, n + 2, 9, 0, -nose * .5, nose), (0, e + 1, 9, 0, 0, bridge), (20, b, 11, 0, 0, brow), (8, m, 9, 0, 0, lip)]


# ------------------------------------------------------------------ 장구: 몸의 겉면을 부피로 바꾼 뒤 그 위에 얹는다
class Suit(Rig):
    """몸통의 겉면. soldier.py의 Rig와 같은 도구(shell, on, pouch)를 이 사람의 옷 위에서 쓴다."""
    def __init__(s, man, v=.0065):
        o = man.lod[0]; p = coords(o); w = man.weights(o); arm = sum(w[n] for n in w if "arm" in n or n.startswith(("Hand", "Upper"))); low = sum(w[n] for n in w if n.startswith(("Shin", "Foot"))); keep = (arm < .55) & (low < .5) & (w["Head"] < .3)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep[v.index]], context="VERTS"); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
        bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0); bmesh.ops.triangulate(bm, faces=bm.faces); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.verts.ensure_lookup_table(); bm.verts.index_update()
        pts = np.array([v.co[:] for v in bm.verts], np.float32); pts = np.stack([-pts[:, 0], pts[:, 2], -pts[:, 1]], -1); tree = BVHTree.FromPolygons(pts.tolist(), [[v.index for v in f.verts] for f in bm.faces]); bm.free(); c = Field((-.32, .72, -.36), (.32, 1.60, .36), v); g = c.grid().reshape(-1, 3)
        far = np.full(len(g), .06, np.float32); sign = np.ones(len(g), np.float32)
        for i in np.nonzero((np.abs(g[:, 0]) < .30) & (np.abs(g[:, 2]) < .29))[0]:
            a, n, _, d = tree.find_nearest(g[i].tolist(), .06)
            if a is not None: far[i] = d; sign[i] = 1 if (g[i] - vec(*a)) @ vec(*n) > 0 else -1
        far = far.reshape(c.n); sign = sign.reshape(c.n); wall = far < v * .62; thick = far < .0135; out = np.zeros(c.n, bool); out[0] = out[-1] = True; out[:, :, 0] = out[:, :, -1] = True; out[:, -1] = True; out &= ~thick
        again = 0
        for _ in range(404):                                                        # 바깥에서 물을 채우듯 번져 가며 안과 밖을 가른다. 주름진 옷에서도 뒤집히지 않는다
            m = out.copy()
            for ax in range(3):
                a_ = np.moveaxis(m, ax, 0); b_ = np.moveaxis(out, ax, 0); a_[1:] |= b_[:-1]; a_[:-1] |= b_[1:]
            if not again: m &= ~thick
            m &= ~wall; same = (m == out).all(); out = m
            if again or same: again += 1                                            # 옷깃 틈으로 새지 않게 두꺼운 벽으로 먼저 채우고, 세 칸만 더 다가간다
            if again > 3: break
        c.f = np.where(wall, far * sign, np.where(out, far, -far)).astype(np.float32)
        if (c.f < 0).sum() * v ** 3 < .030: c.f = s.round(g.reshape(*c.n, 3), wall, far, v)      # 옷이 크게 열려 있어 물이 다 샜다
        print("몸 부피", round(float((c.f < 0).sum() * v ** 3 * 1000), 1), "L")
        b = c.f.copy()                                                              # 주름을 고르게 펴서 장구가 울퉁불퉁하지 않게 한다
        for _ in range(7):
            for ax in range(3): b = (np.roll(b, 1, ax) + b * 2 + np.roll(b, -1, ax)) * .25
        c.f = np.minimum(b - .002, c.f + .004); s.base = Field((-.32, .72, -.36), (.32, 1.60, .36), .004); s.base.f = c.sample(np.minimum(s.base.grid(), c.lo + c.v * (np.array(c.n) - 1.01))).astype(np.float32); s.grid = s.base.grid(); s.loc = (s.grid - CC) @ CR; s.coarse = c

    @staticmethod
    def round(g, wall, far, v):
        """높이마다 몸통 축에서 가장 먼 겉면까지를 안으로 본다. 옷이 열려 있어도 된다."""
        th, r = np.arctan2(g[..., 0], g[..., 2] + .005), np.hypot(g[..., 0], g[..., 2] + .005); n = 90; b = ((th + math.pi) / (2 * math.pi) * n).astype(int) % n; ny = g.shape[1]; R = np.zeros((ny, n), np.float32); iy = np.broadcast_to(np.arange(ny)[None, :, None], r.shape); np.maximum.at(R, (iy[wall], b[wall]), r[wall]); R[R == 0] = np.nan
        for j in range(ny):
            ok = np.isfinite(R[j])
            if ok.sum() > 12: k = np.nonzero(ok)[0]; R[j] = np.interp(np.arange(n), np.concatenate([k - n, k, k + n]), np.tile(R[j][k], 3))
        R = np.nan_to_num(R); pad = np.pad(R, ((2, 2), (0, 0)), mode="edge"); st = [np.roll(pad[2 + dy:2 + dy + ny], dx, 1) for dy in (-2, -1, 0, 1, 2) for dx in (-2, -1, 0, 1, 2)]; R = np.median(np.stack(st), 0); f = r - R[iy, b]; print("둘레로 채운 부피"); return np.where(f < 0, -np.minimum(far, np.abs(f) + .003), np.minimum(far, np.maximum(f, 0) + .003)).astype(np.float32)

    def on(s, theta, y, off=0., lean=.4):
        t = math.radians(theta + 13); d = vec(math.sin(t), 0, math.cos(t)); r = np.linspace(.34, .03, 400, dtype=np.float32); p = vec(CC[0] * .6, y, .006) + r[:, None] * d; k = np.argmax(s.base.sample(p) < 0)
        n = s.base.gradient(p[k][None], .02)[0]; n[1] *= lean; n = unit(n); return p[k] + n * off, np.stack([unit(np.cross((0, 1, 0), n)), unit(np.cross(n, np.cross((0, 1, 0), n))), n], 1)


def shaped(lo, hi, v, fn):
    f = Field(lo, hi, v); fn(f); return f


def webbing(p, along, across, pitch=.038, wide=.0125, thick=.0013):
    """조끼 겉면을 가로지르는 띠 줄. across 방향으로 pitch마다 한 줄, along 방향으로 박음질."""
    u = np.abs((across / pitch) % 1 - .5) * pitch; stitch = np.exp(-((((along / .0375) % 1) - .5) / .06) ** 2); return smoothstep(wide + .001, wide - .001, u) * thick * (1 - .7 * stitch)


def tidy(o, least=.03):
    """떨어져 나온 부스러기를 지운다: 가장 큰 덩어리의 least배보다 작은 조각."""
    bm = bmesh.new(); bm.from_mesh(o.data); left = set(bm.verts); groups = []
    while left:
        todo = [left.pop()]; g = []
        while todo:
            v = todo.pop(); g.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w in left: left.discard(w); todo.append(w)
        groups.append(g)
    top = max(map(len, groups)); bmesh.ops.delete(bm, geom=[v for g in groups if len(g) < top * least for v in g], context="VERTS"); bm.to_mesh(o.data); bm.free(); o.data.shade_smooth(); return o


def bag(f, p, R, half, rnd=.02, flap=.36, strap=(0,), k=.0):
    """뚜껑과 조임끈이 있는 가방."""
    w, h, d = half; f.box(p, half, rnd, R, k); f.box(p + R @ vec(0, h * (1 - flap) + .003, .003), (w + .004, h * flap, d + .002), min(rnd, d * .85), R, .001)
    for x in strap: f.box(p + R @ vec(x, h * (1 - 2 * flap) + .01, d + .003), (.0105, h * .42, .0022), .002, R, .0008); f.box(p + R @ vec(x, h * (1 - 2 * flap) - .012, d + .006), (.0145, .011, .0035), .003, R, .0008)


def straps_over(r, x=.088, y0=1.10, wide=.019, thick=.0075, extra=0.):
    ly, lx = r.grid[..., 1], r.loc[..., 0]; return r.shell(-.006, thick + extra, np.minimum(np.abs(lx - x) - wide, np.abs(lx + x) - wide), y0 - ly, ly - 1.505)


def ally_gear(r):
    """아군 장구: 방탄조끼, 탄창 주머니, 허리띠, 배낭, 구급 배낭, 무전기, 로켓 배낭, 기관총 탄띠."""
    out = {}; y, lx, lz = r.grid[..., 1], r.loc[..., 0], r.loc[..., 2]; ang = np.degrees(np.arctan2(lx, lz)); front, back = lz > .0, lz <= .0
    # 앞판과 뒤판: 목 쪽은 어깨끈 폭으로 좁아진다
    neck = lambda top: np.abs(lx) - (.150 - .012 * smoothstep(1.30, 1.40, y)); plate = np.where(front, np.maximum(neck(0), y - 1.385), np.maximum(neck(0), y - 1.405)); plate = np.maximum(plate, 1.085 - y)
    v = r.shell(-.010, .0245, plate, np.where(np.abs(ang) > 90, 98 - np.abs(ang), np.abs(ang) - 78) * .002); side = r.shell(-.008, .0125, np.abs(y - 1.150) - .062, np.minimum(np.abs(np.abs(ang) - 90) - 45, 60) * .002); v.add(side, .004); v.add(straps_over(r, .114, 1.30, .025, .0140), .004)
    v.displace(lambda p: lumps(p, .11, 6) * .0009)
    for t in (-25, 1, 27): pouch(v, r, t, 1.150, (.0385, .082, .0195), .020, .0, .010); p, R = r.on(t, 1.150, .0195 + .020); v.box(p + R @ vec(0, .070, .0035), (.0125, .052, .0215), .003, R, .001); v.box(p + R @ vec(0, -.02, .0205), (.040, .006, .0012), .001, R)
    p, R = r.on(1, 1.300, .034); v.box(p, (.078, .038, .012), .008, R, .002); v.box(p + R @ vec(0, .030, .003), (.080, .012, .012), .006, R, .001)                                                # 위쪽 납작한 주머니
    for t, w, h in ((-62, .034, .060), (64, .036, .052)): pouch(v, r, t, 1.158, (w, h, .024), .008, .34, .010)
    p, R = r.on(178, 1.385, .030); v.box(p, (.040, .010, .010), .008, R, .002); v.box(p, (.026, .012, .0055), .003, R, .001, cut=True); out["vest"] = v.mesh("vest", "vest", relax=1)
    # 허리띠와 주머니
    b = r.shell(-.010, .0095, np.abs(y - .990) - .0265)
    for t, h, w in ((118, .058, .044), (-118, .062, .050), (156, .050, .046), (-156, .050, .046)): pouch(b, r, t, .960, (w, h, .029), .004, .34, .014)
    pouch(b, r, -84, .930, (.030, .074, .024), .006, .30, .012, 3); m, R = r.on(-3, .990, .010); b.box(m, (.030, .022, .0060), .005, R, .001); b.displace(lambda p: lumps(p, .07, 9) * .0008); out["belt"] = b.mesh("belt", "strap", relax=1)
    # 배낭 (작전 배낭, 구급 배낭, 무전기 배낭, 로켓 배낭)
    def pack(name, half, yc, off, mat, extra=None, straps=(-.055, .055), lump=.0045):
        f = Field((-.36, .84, -.58), (.36, 1.86, .06), .0046); p, R = r.on(180, yc, half[2] + off, .15); bag(f, p, R, half, .035, .26, straps); w, h, d = half
        f.box(p + R @ vec(0, -h * .38, d + .012), (w * .74, h * .42, .024), .016, R, .003); f.box(p + R @ vec(0, -h * .38 + h * .24, d + .020), (w * .76, h * .16, .020), .012, R, .001)
        for x in (-1, 1): f.box(p + R @ vec(x * (w + .014), -h * .30, 0), (.020, h * .46, d * .62), .014, R, .003); f.box(p + R @ vec(x * (w + .004), h * .28, 0), (.004, .012, d * .95), .002, R)
        if extra: extra(f, p, R)
        s = straps_over(r, .114, 1.14, .022, .0250); s2 = Field(f.lo, f.lo + f.v * (np.array(f.n) - 1), f.v); s2.n = f.n; g = s2.grid(); inside = np.all((g > s.lo + .001) & (g < s.lo + s.v * (np.array(s.n) - 1.01)), axis=-1); s2.f = np.full(f.n, .05, np.float32); s2.f[inside] = s.sample(g[inside]); f.add(s2, .003)
        f.displace(lambda q: lumps(q, .20, 8) * lump + lumps(q, .08, 9) * .0013); out[name] = f.mesh(name, mat, relax=1); return p, R
    pack("pack", (.140, .185, .070), 1.245, .030, "pack")
    P, Q = pack("med", (.150, .200, .078), 1.240, .030, "pack", straps=(-.105, .105)); out["badge"] = shaped((-.30, 1.0, -.60), (.30, 1.50, -.05), .003, lambda f: f.box(P + Q @ vec(0, .035, .0865), (.050, .050, .0030), .004, Q)).mesh("badge", "badge", relax=0)
    P, Q = pack("comm", (.112, .165, .058), 1.225, .030, "pack", straps=(0,))
    c = Field(P - vec(.22, .20, .22), P + vec(.22, .62, .22), .0030); top = P + Q @ vec(0, .172, .004); c.box(top + Q @ vec(0, .030, 0), (.094, .040, .046), .010, Q); c.box(top + Q @ vec(0, .068, 0), (.080, .006, .036), .004, Q)
    for x in (-.055, -.020, .020): c.capsule(top + Q @ vec(x, .072, .010), top + Q @ vec(x, .092, .010), .0095, None, .001)
    a = top + Q @ vec(.060, .070, -.004); c.capsule(a, a + vec(0, .050, 0), .0105, .0080, .001); c.capsule(a + vec(0, .05, 0), a + vec(.010, .37, -.02), .0042, .0034, .001); out["radio"] = c.mesh("radio", "black", relax=1)
    def tubes(f, p, R): f.box(p + R @ vec(0, .150, .0), (.118, .05, .060), .03, R, .01, cut=True)
    P, Q = pack("tubes", (.125, .150, .062), 1.215, .030, "pack", straps=(0,)); t = Field(P - vec(.24, .16, .24), P + vec(.24, .48, .24), .0032)
    for x, hi in ((-.062, .36), (.062, .33)): e = P + Q @ vec(x, -.05, .004); h = P + Q @ vec(x, hi, .004); t.capsule(e, h - Q[:, 1] * .13, .0400, .0400, 0); t.capsule(h - Q[:, 1] * .14, h - Q[:, 1] * .05, .0375, .0300, .002); t.capsule(h - Q[:, 1] * .05, h, .030, .0060, .004)
    out["rockets"] = t.mesh("rockets", "shell", relax=1)
    # 기관총 탄띠: 어깨에서 허리로 비스듬히 두른다
    lyy = r.loc[..., 1]; d = lx * .66 + (lyy - 1.21) * .75; band = r.shell(-.002, .0400, np.abs(d) - .0290, 1.03 - y); core = r.shell(-.050, .0265, np.abs(d) - .06); band.f = np.maximum(band.f, -core.f - .001)
    def rounds(p):
        q = (p - CC) @ CR; s = -q[:, 0] * .75 + (q[:, 1] - 1.21) * .66 + np.where(q[:, 2] > 0, 0, .5) + q[:, 2] * .35; e = q[:, 0] * .66 + (q[:, 1] - 1.21) * .75; return (np.abs(np.cos(s * math.pi / .0125)) - .5) * .0062 - .004 * smoothstep(.012, .030, e) + .0015 * np.exp(-((e + .012) / .003) ** 2)
    f = Field((-.32, .98, -.36), (.32, 1.56, .36), .0026); g = f.grid(); f.f = band.sample(np.minimum(g, band.lo + band.v * (np.array(band.n) - 1.01))).astype(np.float32); f.displace(rounds); out["rounds"] = f.mesh("rounds", "brass", relax=0)
    b = Field((-.34, .84, -.30), (.34, 1.10, .34), .0032); [bag(b, *r.on(t, .945, .040), (.056, .068, .036), .010, .30) for t in (62, -66)]; b.displace(lambda p: lumps(p, .07, 14) * .0009); out["boxes"] = b.mesh("boxes", "vest", relax=1)
    for o in out.values(): tidy(o, .012 if o.name in ('rockets', 'boxes') else .03)
    return out


def enemy_gear(r):
    """적 장구: 가슴 탄창띠, 배낭과 말아 묶은 모포, 둥근 탄통, 로켓 가방, 지도 가방."""
    out = {}; y, lx, ly, lz = r.grid[..., 1], r.loc[..., 0], r.loc[..., 1], r.loc[..., 2]; ang = np.degrees(np.arctan2(lx, lz))
    s = straps_over(r, .080, 1.14, .017, .0085); s.add(r.shell(-.006, .0080, np.abs(y - 1.165) - .014)); s.displace(lambda p: lumps(p, .06, 3) * .0007); v = r.shell(-.008, .0115, np.abs(y - 1.160) - .088, np.abs(ang) - 74); v.add(s, .002)
    for t in (-42, -14, 14, 42): p, R = r.on(t, 1.150, .031); v.box(p, (.0385, .096, .0225), .012, R, .003, taper=-.05); v.box(p + R @ vec(0, .066, .004), (.0405, .036, .0225), .010, R, .001); v.box(p + R @ vec(0, .026, .0265), (.0065, .030, .0020), .0015, R); v.capsule(p + R @ vec(0, .006, .026), p + R @ vec(0, .006, .030), .0075, None, .001)
    v.displace(lambda p: lumps(p, .12, 6) * .0016 + lumps(p, .045, 7) * .0005); out["rig"] = v.mesh("rig", "canvas", relax=1)
    def pack(name, half, yc, roll):
        f = Field((-.36, .84, -.60), (.36, 1.70, .06), .0046); p, R = r.on(180, yc, half[2] + .012, .15); w, h, d = half; bag(f, p, R, half, .050, .30, (-.060, .060)); f.box(p + R @ vec(0, -h * .30, d + .014), (w * .70, h * .44, .028), .022, R, .006)
        for x in (-1, 1): f.box(p + R @ vec(x * (w + .010), -h * .26, .0), (.024, h * .46, d * .60), .018, R, .006)
        s_ = straps_over(r, .086, 1.12, .021, .0130); s2 = Field(f.lo, f.lo + f.v * (np.array(f.n) - 1), f.v); s2.n = f.n; g = s2.grid(); inside = np.all((g > s_.lo + .001) & (g < s_.lo + s_.v * (np.array(s_.n) - 1.01)), axis=-1); s2.f = np.full(f.n, .05, np.float32); s2.f[inside] = s_.sample(g[inside]); f.add(s2, .003)
        f.displace(lambda q: lumps(q, .22, 8) * .0070 + lumps(q, .09, 9) * .0016); out[name] = f.mesh(name, "canvas", relax=1)
        if roll:
            a, c = p + R @ vec(-w - .045, h + .050, .002), p + R @ vec(w + .045, h + .050, .002); L = np.linalg.norm(c - a); t = Field(np.minimum(a, c) - .09, np.maximum(a, c) + .09, .0042); t.capsule(a, c, .058, .058, 0); t.half(c - R[:, 0] * .034, R[:, 0]); t.half(a + R[:, 0] * .034, -R[:, 0])
            def rolled(q):
                u = (q - a) @ R[:, 0]; e = q - a - u[:, None] * R[:, 0]; rad = np.linalg.norm(e, axis=1); th = np.arctan2(e @ R[:, 1], e @ R[:, 2]); end = (u < .038) | (u > L - .038); h_ = lumps(q, .16, 12) * .0024 + lumps(q, .06, 13) * .0005 - .009 * np.maximum(np.exp(-((u - L * .3) / .011) ** 2), np.exp(-((u - L * .7) / .011) ** 2)); return h_ + np.where(end, .0032 * np.sin((rad / .012 + th / (2 * math.pi)) * 2 * math.pi), 0)
            t.displace(rolled); out["roll"] = t.mesh("roll", "roll", relax=1)
        return p, R
    pack("ruck", (.146, .165, .076), 1.200, True)
    P, Q = pack("cone", (.108, .175, .052), 1.215, False); t = Field(P - vec(.24, .20, .24), P + vec(.24, .52, .24), .0032)
    for x, hi in ((-.070, .34), (0, .38), (.070, .35)):                              # 로켓 앞머리 셋: 볼록한 원뿔과 가는 추진통
        h = P + Q @ vec(x, hi, .0); u = Q[:, 1]; t.capsule(h - u * .30, h - u * .15, .0200, .0205, 0); t.capsule(h - u * .165, h - u * .115, .0205, .0420, .003); t.capsule(h - u * .115, h - u * .100, .0420, .0420, .002); t.capsule(h - u * .100, h - u * .012, .0420, .0090, .002); t.capsule(h - u * .015, h, .0075, .0050, .001)
    out["cones"] = t.mesh("cones", "shell", relax=1)
    b = Field((-.36, .82, -.34), (.36, 1.12, .36), .0032)
    for t_ in (56, -58, 104): p, R = r.on(t_, .965, .036); b.capsule(p - R[:, 2] * .010, p + R[:, 2] * .022, .064, None, .0, flat=(R[:, 2], .30)); b.box(p + R @ vec(0, .052, .004), (.034, .018, .030), .006, R, .003); b.box(p + R @ vec(0, .012, .030), (.008, .046, .0022), .002, R, .001)
    b.displace(lambda p: lumps(p, .06, 14) * .0010); out["drums"] = b.mesh("drums", "canvas", relax=1)
    b = Field((-.36, .78, -.34), (.36, 1.62, .36), .0040); p, R = r.on(-112, .930, .034); bag(b, p, R, (.105, .080, .020), .010, .40, (0,)); d = lx * -.60 + (ly - 1.20) * .80; s_ = r.shell(-.004, .0100, np.abs(d) - .013, .97 - y); g = b.grid(); inside = np.all((g > s_.lo + .001) & (g < s_.lo + s_.v * (np.array(s_.n) - 1.01)), axis=-1); s2 = b.copy(); s2.f = np.full(b.n, .05, np.float32); s2.f[inside] = s_.sample(g[inside]); b.add(s2, .002); out["map"] = b.mesh("map", "leather", relax=1)
    for o in out.values(): tidy(o, .012)
    return out


def ally_head(man, head):
    """머리 장구. 얼굴 좌표로 빚은 뒤 게임 자세로 옮긴다."""
    out = {}; zc = head.zc; tab = np.nan_to_num(head.r)
    def at(t, y, off=0.): r = float(bilinear(tab, np.array([abs(t) / 2]), np.array([(y / 1000 - YY[0]) / .002]))[0]) + off; a = math.radians(t); return vec(math.sin(a) * r, y / 1000, math.cos(a) * r + zc)
    G = lambda q: man.game(np.asarray(q, np.float32)[None])[0].astype(np.float32); R = man.R.astype(np.float32); C = G((0, 1.66, zc))
    def field(v, size=.17, up=0.): return Field(C - size, C + size + vec(0, up, 0), v)
    def local(f): return man.face(f.grid().reshape(-1, 3)).reshape(*f.n, 3)
    # 방탄모: 앞은 눈썹 위, 옆은 귀 윗부분, 뒤는 목덜미까지. 천을 씌우고 고무 띠를 두른다
    c, rad = vec(0, 1.686, zc - .004), vec(.1115, .1210, .1330); h = field(.0028); h.ellipsoid(G(c), rad, R, 0); q = local(h); t = np.degrees(np.arctan2(np.abs(q[..., 0]), q[..., 2] - zc)); y = q[..., 1]
    rim = 1.6930 - .0460 * smoothstep(48, 72, t) + .0060 * smoothstep(78, 92, t) * smoothstep(118, 100, t) - .0280 * smoothstep(108, 145, t); flare = np.exp(-np.maximum(0, y - rim) / .012) * .0055; h.f -= flare
    inner = field(.0028); inner.ellipsoid(G(c), rad - .0100, R, 0)
    def cover(p):
        u = man.face(p); th = np.arctan2(u[:, 0], u[:, 2] - zc); low = smoothstep(1.735, 1.690, u[:, 1]); band = np.exp(-((u[:, 1] - 1.7120 - .004 * np.cos(th)) / .0085) ** 6); return lumps(p, .10, 41) * .0011 + low * lumps(np.stack([th * .16, u[:, 1] * .3, 0 * th], -1).astype(np.float32), .08, 42) * .0011 + band * .0014
    h.displace(cover); h.f = np.maximum(np.maximum(h.f, rim - y), -(inner.f - flare)); h.box(G((0, 1.7060, c[2] + .1310)), (.019, .017, .0050), .003, R, .002); h.box(G((0, 1.7060, c[2] + .1370)), (.011, .010, .0040), .002, R, .001)
    out["helmet"] = tidy(h.mesh("helmet", "camo", relax=1)); s = field(.0024)
    for x in (-1, 1):
        for path in ([(78, 1652, .006), (66, 1610, .0045), (48, 1572, .0045), (22, 1553, .006), (0, 1549, .007)], [(118, 1630, .008), (92, 1592, .006), (62, 1566, .0045), (40, 1560, .0050)]):
            for a, b in zip(path, path[1:]):
                n = unit(R @ vec(x * math.sin(math.radians(a[0])), 0, math.cos(math.radians(a[0])))); s.capsule(G(at(x * a[0], a[1], a[2])), G(at(x * b[0], b[1], b[2])), .0078, None, .001, flat=(n, .34))
    s.ellipsoid(G(at(0, 1551, .004)), (.021, .010, .012), R, .004); out["chinstrap"] = s.mesh("chinstrap", "strap", relax=1)
    # 고글: 방탄모 앞에 올려 쓴다
    g = field(.0024); k = unit(vec(0, .42, 1)); F = R @ frame((1, 0, 0), np.cross(k, (1, 0, 0))); o = G(c + vec(0, .047, .1190))
    for x in (-.034, .034): g.box(o + F @ vec(x, 0, -.002 - abs(x) * .16), (.040, .026, .0150), .012, F @ euler(0, x * 420, 0), .010)
    for x in (-.034, .034): g.box(o + F @ vec(x * 1.03, 0, .016 - abs(x) * .16), (.031, .0185, .0080), .008, F @ euler(0, x * 420, 0), .001, cut=True)
    ring = field(.0024); ring.f = np.maximum(np.abs(h.copy().f) * 0 + 1, 1); u = local(g); e = np.linalg.norm((u - c) / (rad + .0045), axis=-1); shell = (np.abs(e - 1) - .030) * .11; tilt = np.abs(u[..., 1] - (1.7330 + (u[..., 2] - zc) * .10)) - .0110; g.f = np.minimum(g.f, np.maximum(np.maximum(shell, tilt), u[..., 2] - (zc + .098))); out["goggles"] = tidy(g.mesh("goggles", "black", relax=1))
    # 헤드셋: 귀마개와 입 앞의 마이크
    d = field(.0022)
    for x in (-1, 1): p = at(x * 96, 1644, .0); d.ellipsoid(G(p + vec(x * .010, 0, 0)), (.017, .034, .027), R, 0); d.box(G(p + vec(x * .024, .002, 0)), (.006, .024, .018), .005, R, .002)
    a = [at(-88, 1628, .018), at(-66, 1596, .012), at(-40, 1578, .014), at(-14, 1573, .015)]; [d.capsule(G(p), G(q_), .0022, None, .001) for p, q_ in zip(a, a[1:])]; d.ellipsoid(G(a[-1]), (.0085, .0055, .0055), R, .001); out["headset"] = d.mesh("headset", "black", relax=1)
    # 정글모: 납작한 머리통과 구겨진 챙
    b = Field(C - .23, C + .23, .0031); b.ellipsoid(G((0, 1.700, zc)), (.1000, .088, .1200), R, 0); b.put(C - .2, C + .2, lambda p: np.linalg.norm(np.maximum(np.abs(np.stack([np.hypot(man.face(p.reshape(-1, 3))[:, 0] / .92, man.face(p.reshape(-1, 3))[:, 2] - zc), man.face(p.reshape(-1, 3))[:, 1] - 1.7220], -1)) - (.098, .057), 0), axis=-1).reshape(p.shape[:-1]) - .010, .012)
    u = local(b); th = np.arctan2(u[..., 0], u[..., 2] - zc); rr = np.hypot(u[..., 0] / .93, u[..., 2] - zc); wave = 1.6965 - .0200 * smoothstep(.10, .175, rr) * (1 - .8 * np.cos(th) ** 2) - .006 * smoothstep(.10, .17, rr) + .0045 * np.sin(th * 3 + .8) * smoothstep(.11, .17, rr); brim = np.maximum(np.abs(u[..., 1] - wave) - .0036, rr - .170 - .004 * np.sin(th * 2 + 1)); k = np.clip(.5 + .5 * (b.f - brim) / .006, 0, 1); b.f = b.f * (1 - k) + brim * k - .006 * k * (1 - k); hollow = Field(b.lo, b.lo + b.v * (np.array(b.n) - 1), b.v); hollow.n = b.n; hollow.f = np.full(b.n, .05, np.float32); hollow.ellipsoid(G((0, 1.690, zc)), (.0930, .092, .1130), R, 0); b.f = np.maximum(np.maximum(b.f, -hollow.f), 1.668 - u[..., 1])
    b.displace(lambda p: lumps(p, .07, 45) * .0013 + .0022 * np.exp(-((man.face(p)[:, 1] - 1.7120) / .0100) ** 6) * (np.hypot(man.face(p)[:, 0], man.face(p)[:, 2] - zc) < .125)); out["hat"] = tidy(b.mesh("hat", "camo", relax=1))
    # 안경: 얇은 테
    f = field(.0011, .13)
    for x in (-1, 1):
        m = vec(x * .0325, 1.6455, at(x * 20, 1646)[2] + .0125); pts = [m + vec(math.copysign(abs(math.cos(a)) ** .6, math.cos(a)) * .0235, math.copysign(abs(math.sin(a)) ** .7, math.sin(a)) * .0165, -abs(math.cos(a) * x + 1) * .0028 * (1 if math.cos(a) * x > 0 else 0)) for a in np.linspace(0, 2 * math.pi, 25)]; [f.capsule(G(p), G(q_), .0014, None, 0) for p, q_ in zip(pts, pts[1:])]
        side = m + vec(x * .0245, .006, -.006); f.capsule(G(side), G(at(x * 84, 1658, .004)), .0016, None, 0)
    f.capsule(G(vec(-.010, 1.6500, at(0, 1650)[2] + .0060)), G(vec(.010, 1.6500, at(0, 1650)[2] + .0060)), .0014, None, 0); [f.capsule(G(vec(x * .010, 1.650, at(0, 1650)[2] + .006)), G(vec(x * .0115, 1.6490, at(x * 20, 1646)[2] + .0125)), .0013, None, 0) for x in (-1, 1)]; out["glasses"] = f.mesh("glasses", "black", relax=0)
    # 목도리
    n = JOINT["neck"]; w = Field(n - vec(.17, .13, .17), n + vec(.17, .13, .19), .0036)
    for k, (yy, rr, rt, z) in enumerate(((-.018, .088, .028, .010), (.012, .080, .027, .018), (.036, .073, .022, .026))):
        for a in range(0, 360, 12): qf = lambda t: n + vec(math.sin(t) * rr * 1.06, yy + .012 * math.sin(t * 2 + k * 2.1) - .016 * math.cos(t), z + math.cos(t) * rr * 1.10); t0 = math.radians(a); w.capsule(qf(t0), qf(t0 + math.radians(12)), rt * (.88 + .14 * math.sin(t0 * 3 + k)), None, .004)
    w.displace(lambda q: lumps((q - n) * vec(1, 2.4, 1), .09, 32) * .0032 + lumps(q, .04, 33) * .0006); out["scarf"] = w.mesh("scarf", "scarf", relax=2)
    return out


def knee_pads(man):
    o = man.lod[0]; tree = BVHTree.FromPolygons(coords(o).tolist(), [list(p.vertices) for p in o.data.polygons]); f = Field((-.26, .36, -.12), (.26, .66, .20), .0036)
    for x, k, h, a in ((1, "shinR", "thighR", "footR"), (-1, "shinL", "thighL", "footL")):
        c = JOINT[k]; hit = tree.ray_cast(Vector((float(c[0]), float(c[1]), .4)), Vector((0, 0, -1)), .6)[0]; z = hit[2] if hit else c[2] + .06; m = vec(c[0], c[1] - .005, z); f.box(m + vec(0, 0, -.004), (.050, .072, .0120), .011, euler(0, x * 6, 0), .003, taper=.08); f.ellipsoid(m + vec(0, .008, .004), (.040, .042, .020), None, .010); f.box(m + vec(0, -.046, .004), (.036, .010, .010), .006, None, .004)
        for dy in (.040, -.045):
            pts = []
            for t in range(0, 361, 20):
                d = vec(math.sin(math.radians(t)), 0, math.cos(math.radians(t))); s = vec(c[0], c[1] + dy, c[2] - .012); g = tree.ray_cast(Vector((s + d * .13).tolist()), Vector((-d).tolist()), .13); pts.append((vec(*g[0]) if g[0] else s + d * .062) + d * .001)
            for p, q in zip(pts, pts[1:]): f.capsule(p, q, .0125, None, .001, flat=(unit((p + q) / 2 - vec(c[0], c[1] + dy, c[2] - .012)), .24))
    f.displace(lambda p: lumps(p, .06, 71) * .0006); return dict(knees=tidy(f.mesh("knees", "pad", relax=1), .01))


def enemy_cover(man, head):
    """철모에 씌운 그물과 풀잎 조각."""
    o = man.lod[0]; q = man.face(coords(o)); i, j, rad = head.table(q); high = (q[:, 1] > 1.655) & (rad > .5 * np.nan_to_num(head.r)[i.astype(int).clip(0, 89), j.astype(int).clip(0, len(YY) - 2)]); faces = [x for x in (list(p.vertices) for p in o.data.polygons) if all(high[k] for k in x)]
    C = man.game(np.array([[0, 1.72, head.zc]]))[0].astype(np.float32); f = Field(C - vec(.17, .09, .19), C + vec(.17, .11, .19), .0038); tree = BVHTree.FromPolygons(coords(o).tolist(), faces); g = f.grid().reshape(-1, 3); d = np.full(len(g), .05, np.float32); r0 = np.linalg.norm((man.face(g) - vec(0, 1.70, head.zc)) / vec(.125, .105, .15), axis=1)
    for k in np.nonzero((r0 > .6) & (r0 < 1.35))[0]:
        a = tree.find_nearest(g[k].tolist(), .03)
        if a[0] is not None: d[k] = a[3]
    u = man.face(g); th = np.arctan2(u[:, 0], u[:, 2] - head.zc); d = d - .0120; d = np.maximum(d, 1.6880 - .030 * smoothstep(60, 140, np.degrees(np.abs(th))) - u[:, 1]); f.f = d.reshape(f.n).astype(np.float32); rng = np.random.default_rng(5)
    f.displace(lambda p: lumps(p, .05, 81) * .0016 + .0020 * np.exp(-((man.face(p)[:, 1] - 1.712) / .006) ** 4))
    for _ in range(46):
        t, y = rng.uniform(-180, 180), rng.uniform(1.700, 1.765); a = math.radians(t); s = vec(math.sin(a), 0, math.cos(a)); h = tree.ray_cast(Vector(man.game((vec(0, y, head.zc) + s * .3)[None])[0].tolist()), Vector((-(man.R @ s)).tolist()), .3)
        if h[0] is None: continue
        p = vec(*h[0]); n = vec(*h[1]); e = unit(np.cross(n, rng.normal(size=3))); f.capsule(p + n * .004, p + n * rng.uniform(.010, .018) + e * rng.uniform(.018, .034), .0048, .0022, .001, flat=(n, .45))
    return dict(cover=tidy(f.mesh("cover", "net", relax=1), .05))


# ------------------------------------------------------------------ 가벼운 모양, 뼈 무게
LOW = dict(vest=3300, belt=1300, pack=1250, med=1350, badge=44, comm=900, radio=520, tubes=900, rockets=520, rounds=1700, boxes=460, helmet=1500, chinstrap=420, goggles=620, headset=460, hat=1000, glasses=620, scarf=1300, knees=760, rig=2300, ruck=1250, roll=420, cone=900, cones=620, drums=800, map=620, cover=1300)
RIGID = dict(helmet="Head", chinstrap="Head", goggles="Head", headset="Head", hat="Head", glasses="Head", cover="Head", pack="Chest", med="Chest", badge="Chest", comm="Chest", radio="Chest", tubes="Chest", rockets="Chest", ruck="Chest", roll="Chest", cone="Chest", cones="Chest")
LOOSE = dict(vest=("Chest", "Spine", "Hips"), rig=("Chest", "Spine", "Hips"), rounds=("Chest", "Spine", "Hips"), belt=("Hips", "Spine"), boxes=("Hips",), drums=("Hips",), map=("Hips", "Spine", "Chest"), scarf=("Neck", "Chest", "Head"), knees=("ThighR", "ShinR", "ThighL", "ShinL"))
DENSER = dict(helmet=1.25, hat=1.2, glasses=1.3, goggles=1.25, headset=1.2, scarf=1.1, vest=1.12, rig=1.05, chinstrap=1.2, badge=1.2, pack=.92, med=.92, comm=.85, tubes=.85, ruck=.88, roll=.85, cone=.85, radio=1.1, cover=1.1, knees=.95)


def cling(o, man):
    """장구의 뼈 무게: 딱딱한 것은 뼈 하나에, 천은 가장 가까운 옷의 무게를 고르게 퍼뜨려 옷과 함께 움직이게 한다."""
    if o.name.split("_")[0] in RIGID: o.vertex_groups.new(name=RIGID[o.name.split("_")[0]]).add(list(range(len(o.data.vertices))), 1., "REPLACE"); return
    names = LOOSE[o.name.split("_")[0]]; body_ = man.lod[0]; w = man.weights(body_); W = np.stack([w[n] for n in names], 1); good = W.sum(1) > .5; q = coords(body_); idx = np.nonzero(good)[0]; from mathutils.kdtree import KDTree; t = KDTree(len(idx))
    for k in idx: t.insert(q[k].tolist(), int(k))
    t.balance(); p = coords(o); m = np.stack([W[t.find(x.tolist())[1]] for x in p]); m /= m.sum(1, keepdims=True); e = np.array([list(x.vertices) for x in o.data.edges])
    for _ in range(10):
        s = m.copy(); c = np.ones(len(p), np.float32); np.add.at(s, e[:, 0], m[e[:, 1]]); np.add.at(s, e[:, 1], m[e[:, 0]]); np.add.at(c, e.ravel(), 1); m = s / c[:, None]
    for i, n in enumerate(names):
        g = o.vertex_groups.new(name=n)
        for lv in range(1, 51):
            ids = np.nonzero(np.round(m[:, i] * 50) == lv)[0]
            if len(ids): g.add(ids.tolist(), lv / 50, "REPLACE")


# ------------------------------------------------------------------ 장구 텍스처
def digital(p, pal, cell=.0052, seed=300):
    """잘게 네모진 얼룩. 특정 군의 실제 무늬를 베끼지 않고, 이미 있는 군복 그림의 색만 따른다."""
    q = (np.floor(p / cell) + .5) * cell; a, b, c = lumps(q * vec(1, 1.5, 1), .22, seed), lumps(q * vec(1, 1.5, 1), .17, seed + 1), noise3(q, .06, 2.6, seed + 2); col = np.broadcast_to(vec(*pal[0]), p.shape).copy(); col[a + .35 * c > .35] = pal[1]; col[b + .35 * c > .75] = pal[2]; col[(np.abs(a - b) < .22) & (c > -.2)] = pal[3]; return col


def cloth_colors():
    """세진의 군복 그림에서 자주 나오는 색 넷(선형 값)."""
    im = bpy.data.images.load(os.path.join(ART, "Textures", "Sejin_Color.png"), check_existing=True); im.colorspace_settings.name = "Non-Color"; w, h = im.size; px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)[::16, ::16, :3].reshape(-1, 3); lin = np.where(px <= .04045, px / 12.92, ((px + .055) / 1.055) ** 2.4); k = (px[:, 0] - px[:, 2] < .12) & (px.max(1) < .72) & (px.max(1) > .10); lin = lin[k]
    c = lin[np.argsort(lin.sum(1))[(np.array([.12, .4, .65, .92]) * len(lin)).astype(int)]].copy()
    for _ in range(12): d = ((lin[:, None] - c[None]) ** 2).sum(-1).argmin(1); c = np.stack([lin[d == i].mean(0) if (d == i).any() else c[i] for i in range(4)])
    n = np.bincount(d, minlength=4); bpy.data.images.remove(im); print("군복 색", c.round(3).tolist(), n.tolist()); return c[np.argsort(-n)]


def paint_gear(pos, ids, dat, nor, has, pal):
    k = np.nonzero(has); p = pos[k]; i = ids[k]; ao, curve = dat[k][:, 0], dat[k][:, 1]; is_ = lambda n: i == slot_id(n); ridge, crease = smoothstep(.515, .60, curve), smoothstep(.485, .42, curve); big, mid, fine, grain = lumps(p, .55, 1), noise3(p, .16, 3.6, 2), noise3(p, .035, 2.8, 3), noise3(p, .009, 1.2, 4)
    col = np.full(p.shape, .1, np.float32); rou = np.full(len(p), .86, np.float32); met = np.zeros(len(p), np.float32); h = grain * .16 + fine * .20; q = (p - CC) @ CR; flat = lambda *c: np.broadcast_to(vec(*c), p.shape); weave = np.sin(p[:, 0] * 2900) * np.sin(p[:, 1] * 2900) + np.sin(p[:, 2] * 2900) * np.sin(p[:, 1] * 2900); h = h + weave * .10
    def cloth(m, c, fade=1.35, deep=.55, r0=.88): c = c * (1 + .07 * fine + .08 * grain + .06 * mid)[:, None]; c = mix(c, c * fade + .006, ridge * .6); c = mix(c, c * deep, crease * .75); col[m] = c[m]; rou[m] = (r0 + .03 * fine)[m]
    camo = digital(p, pal); ang = np.degrees(np.arctan2(q[:, 0], q[:, 2])); cloth(is_("camo"), camo); cloth(is_("pack"), digital(p + 5, pal, seed=320) * .95, 1.3)
    along = np.where(np.abs(np.abs(ang) - 90) < 32, q[:, 2], q[:, 0]); y = p[:, 1]; plate = (np.abs(q[:, 0]) < .142) & (y > 1.10) & (y < 1.35) | (np.abs(np.abs(ang) - 90) < 48) & (y > 1.095) & (y < 1.205); row = np.abs((y / .038) % 1 - .5) * .038; band = smoothstep(.0135, .0118, row) * plate; stitch = band * np.exp(-((((along / .0375) % 1) - .5) / .035) ** 2); v = is_("vest"); cloth(v, flat(.082, .084, .056) * (1 + .16 * band - .30 * stitch)[:, None], 1.45); h = h + np.where(v, band * 1.5 - stitch * 1.6, 0)
    web = np.sin((p[:, 0] + p[:, 1] + p[:, 2]) * 2 * math.pi / .0034); cloth(is_("strap"), flat(.064, .064, .043) * (1 + .12 * web)[:, None], 1.45); cloth(is_("canvas"), flat(.150, .128, .072) * (1 + .05 * weave)[:, None], 1.35, .5); cloth(is_("roll"), flat(.100, .092, .066), 1.3); cloth(is_("scarf"), flat(.165, .140, .098) * (1 + .13 * np.sign(np.sin(y * 2 * math.pi / .012)) * np.sign(np.sin(p[:, 0] * 2 * math.pi / .012)))[:, None], 1.25)
    net = np.minimum(np.abs(((p[:, 0] + y) / .013) % 1 - .5), np.abs(((p[:, 0] - y + p[:, 2]) / .013) % 1 - .5)); knot = smoothstep(.11, .05, net); leaf = np.where((noise3(p, .03, 2., 55) > .3)[:, None], flat(.060, .082, .030), flat(.105, .098, .048)); cloth(is_("net"), mix(leaf, flat(.040, .038, .026), knot * .8), 1.3); h = h + np.where(is_("net"), knot * 1.3, 0)
    m = is_("black") | is_("pad"); c = mix(flat(.020, .021, .021), flat(.11, .11, .105), ridge * .45); col[m] = (c * (1 + .1 * mid)[:, None])[m]; rou[m] = (.50 + .07 * fine + .05 * mid)[m]; m = is_("pad"); col[m] = (mix(flat(.055, .058, .042), flat(.16, .155, .13), ridge * .5) * (1 + .1 * mid)[:, None])[m]; rou[m] = .72
    m = is_("brass"); e = q[:, 0] * .66 + (q[:, 1] - 1.21) * .75; s_ = -q[:, 0] * .75 + (q[:, 1] - 1.21) * .66 + np.where(q[:, 2] > 0, 0, .5) + q[:, 2] * .35; c = np.where((e > .012)[:, None], flat(.42, .19, .085), flat(.50, .33, .12)); link = np.abs(e + .004) < .0055; c = np.where(link[:, None], flat(.05, .05, .05), c); gap = np.abs(np.cos(s_ * math.pi / .0125)); col[m] = (c * (1 + .1 * fine)[:, None] * mix(np.full(len(p), .35), np.ones(len(p)), smoothstep(.15, .55, gap))[:, None])[m]; met[m] = np.where(link, .4, .85)[m]; rou[m] = (.36 + .06 * fine)[m]
    m = is_("shell"); c = mix(flat(.072, .082, .042), flat(.22, .22, .19), ridge * .55); col[m] = (c * (1 + .08 * mid)[:, None])[m]; rou[m] = (.52 + .05 * fine)[m]; m = is_("leather"); cloth(m, flat(.105, .058, .030), 1.7, .5, .58)
    m = is_("badge"); u = p[m]; o = (u.max(0) + u.min(0)) / 2; a = (u - o); lx = a @ CR[:, 0]; ly = a[:, 1]; cross = ((np.abs(lx) < .0105) & (np.abs(ly) < .032)) | ((np.abs(ly) < .0105) & (np.abs(lx) < .032)); edge = np.maximum(np.abs(lx), np.abs(ly)) > .046; col[m] = np.where(cross[:, None], vec(.62, .62, .58), np.where(edge[:, None], vec(.05, .10, .05), vec(.035, .20, .085))); rou[m] = .8
    dust = np.clip(smoothstep(.2, 2.3, mid + .5 * big) * .34 + .10 * smoothstep(1.15, .5, y), 0, .6); mud = flat(.125, .098, .066) * (1 + .12 * fine)[:, None]; m = ~is_("badge"); col[m] = mix(col, mud, dust)[m]; rou[m] = mix(rou, np.full_like(rou, .93), dust)[m]; met *= 1 - dust; col *= (.48 + .52 * smoothstep(.12, .92, ao))[:, None]
    def back(a, w=1): z = np.zeros(has.shape + (w,), np.float32); z[k] = a if w > 1 else a[:, None]; return grow(z, has) if w > 1 else grow(z, has)[..., 0]
    hh = back(h); nf = blend_normals(nor, normal_from_height(hh, .55, wrap=False)); save_set("Gear", back(col, 3), back(met), back(rou), back(ao) * .85 + .15, grow(nf, has), back(np.clip(.5 + h * .1, 0, 1)))


# ------------------------------------------------------------------ 사람 목록
BASICS = ["vest", "belt", "helmet", "chinstrap"]
FACES = dict(                                                                       # 모양, (너비, 길이), 살빛, 눈썹 굵기, 수염, 위장 크림, 그늘
    Oh=(looks(jaw=-1.4, chin=-1.8, chinw=.4, cheek=-.5, fat=2.2, nosew=.6, nose=-1.2, bridge=-.8, brow=-.6, lip=1.1), (.022, -2.2), (1.05, 1.02, 1.0), -.20, .10, 0, 0),      # 오세진: 둥글고 앳된 얼굴
    Doyun=(looks(jaw=1.6, chin=1.6, cheek=.6, fat=-1.5, nose=1.2, bridge=1.2, brow=1.0), (-.012, 2.5), (.94, .92, .90), .55, .22, 0, .25), Haram=(looks(jaw=-2.2, chin=-.8, chinw=-1.4, fat=.6, nosew=-.8, nose=-.6, lip=.6), (-.030, .5), (1.07, 1.05, 1.04), -.15, 0, 0, 0), Geonu=(looks(jaw=3.2, chinw=2.2, cheek=.8, fat=2.0, nosew=1.7, lip=.8, brow=.8), (.045, -1.0), (.88, .84, .80), .75, .50, 0, .1),
    Jiho=(looks(jaw=-1.0, chin=1.0, cheek=1.2, fat=-2.4, nose=.8, bridge=.6, chinw=-.8), (-.028, 2.0), (.92, .89, .85), .15, .12, 1, .3), Taesik=(looks(jaw=2.0, chin=.8, chinw=1.0, fat=.5, nosew=.8, nose=.8, brow=1.4, bridge=.4), (.018, 1.5), (.84, .80, .76), .50, .85, 0, .45), Ally=(looks(jaw=.8, chin=-.4, nosew=.9, cheek=-.6, fat=.6), (.006, -1.2), (.97, .95, .93), .10, .10, 2, .05),
    FoeA=(looks(jaw=-1.6, chin=.8, fat=-1.6, nose=.8, base="Soldier"), (-.022, 1.0), (.95, .92, .90), .1, .15, 0, .3), FoeB=(looks(jaw=1.8, chinw=1.2, nosew=1.2, fat=1.2, brow=.6, base="Soldier"), (.022, -.8), (.86, .82, .78), .4, .5, 0, .15), FoeC=(looks(jaw=-.6, chin=-.8, cheek=.6, nosew=-.6, lip=.5, base="Soldier"), (-.010, .5), (1.03, 1.0, .98), 0, 0, 2, .1), FoeD=(looks(jaw=.8, chin=1.4, fat=-1.2, bridge=1.0, nose=1.0, base="Soldier"), (-.006, 1.8), (.90, .87, .85), .5, .35, 0, .5),
    FoeE=(looks(jaw=-2.0, chin=-1.7, chinw=.2, cheek=-.5, fat=1.6, nosew=.2, nose=-1.1, bridge=-.8, brow=-.7, lip=1.0, base="Soldier"), (-.016, -2.2), (1.07, 1.04, 1.02), -.15, 0, 0, .12))      # 벙커의 어린 병사: 열여덟쯤
MEN = dict(Oh=("Sejin", BASICS + ["pack"]), Ally=("Sejin", BASICS + ["pack", "goggles", "knees"]), Doyun=("Sejin", BASICS + ["comm", "radio", "headset", "knees"]), Haram=("Sejin", BASICS + ["med", "badge", "glasses"]), Geonu=("Sejin", BASICS + ["rounds", "boxes", "knees"]), Jiho=("Sejin", ["vest", "belt", "hat", "scarf"]), Taesik=("Sejin", BASICS + ["tubes", "rockets", "goggles", "scarf"]),
           FoeA=("Soldier", ["rig", "ruck", "roll"]), FoeB=("Soldier", ["drums", "ruck", "cover"]), FoeC=("Soldier", ["rig", "cone", "cones"]), FoeD=("Soldier", ["map", "cover"]), FoeE=("Soldier", ["map"]))


def paint_face(name, man, head, pos, base):
    """얼굴 자리의 색만 바꾼다. 거리를 얼굴 좌표로 재므로 좌우가 똑같다."""
    _, _, tone, brows, beard, cream, shade = FACES[name]; q = man.face(pos.reshape(-1, 3)).reshape(pos.shape).astype(np.float32); lum = base.mean(-1); smooth = base.copy()
    for r in (1, 2, 4, 8): smooth = (smooth + np.roll(smooth, r, 0) + np.roll(smooth, -r, 0) + np.roll(smooth, r, 1) + np.roll(smooth, -r, 1)) / 5
    skin = smoothstep(1.12, 1.45, smooth[..., 0] / np.maximum(smooth[..., 2], .004)) * smoothstep(.035, .075, smooth[..., 0]); y = q[..., 1] * 1000; on = (y > 1500) & (y < 1800) & (np.hypot(q[..., 0], q[..., 2] - head.zc) < .16); k = np.nonzero(on); x, y, z = np.abs(q[k][:, 0]) * 1000, y[k], q[k][:, 2] - head.zc; c = base[k].copy(); sk = skin[k]; sej = man.model == "Sejin"
    E, N, M_ = (1648, 1607, 1575) if sej else (1642, 1604, 1573); m = np.stack([x / 1000, y / 1000, z], 1); n1, n2 = noise3(m, .05, 3., 401), noise3(m * vec(1, .35, 1), .0045, 1.0, 402); front = smoothstep(.0, .03, z); c = mix(c, c * vec(*tone), sk)
    b0 = E + 24 if sej else E + 22; near = (np.abs(y - b0) < 13) & (x > 8) & (x < 54) & (z > .02); dark = np.clip(1 - lum[k] / np.median(lum[k][(sk > .5) & (z > .03)]), 0, 1) * near; bins = np.arange(8, 56, 2.); mid = np.array([np.average(y[near & (np.abs(x - t) < 2)], weights=dark[near & (np.abs(x - t) < 2)] ** 2 + 1e-4) if (near & (np.abs(x - t) < 2)).any() else np.nan for t in bins]); mid = np.interp(bins, bins[np.isfinite(mid)], mid[np.isfinite(mid)])
    arc = np.interp(x, bins, mid); hair = np.exp(-((y - arc - .4) / 3.1) ** 2) * smoothstep(9, 15, x) * smoothstep(50, 42, x) * front * np.clip(.75 + .5 * n2, 0, 1); c = mix(c, c * .16, np.clip(hair * brows, 0, .9)) if brows > 0 else mix(c, c * 1.5 + .02, np.clip(hair * -brows, 0, 1) * sk)
    lip = np.exp(-((x / 24) ** 2 + ((y - M_) / 7.5) ** 2) ** 2); chin = smoothstep(1602, 1586, y) * smoothstep(1520, 1546, y) * smoothstep(-.015, .02, z) * (1 - lip); tash = np.exp(-((y - (N + M_) / 2 + 2) / 6.5) ** 2) * smoothstep(30, 20, x) * front; stub = np.clip(np.maximum(chin * .8, tash) * (.72 + .42 * n2 + .12 * n1), 0, 1); c = mix(c, c * vec(.42, .45, .50), np.clip(stub * beard, 0, .85))
    under = np.exp(-(((x - 31) / 13) ** 2 + ((y - E + 13) / 6) ** 2)) + .6 * np.exp(-(((x - (22 + (N - y) * .55)) / 3.2) ** 2)) * smoothstep(M_ + 2, M_ + 12, y) * smoothstep(N + 8, N - 2, y) * front; c = mix(c, c * vec(.66, .58, .57), np.clip(under * shade, 0, .8) * sk)
    if cream:                                                                       # 위장 크림: 1 굵은 줄무늬, 2 광대와 이마에 문지른 자국
        wave = noise3(m, .11, 5.2, 411); t = (y - 1600) * .9 + x * (.55 if cream == 1 else -.35) + 9 * wave; band = smoothstep(-.05, .62, np.sin(t / (8.5 if cream == 1 else 13))); g = band * (1 if cream == 1 else np.exp(-(((x - 40) / 16) ** 2 + ((y - E + 24) / 13) ** 2)) + .8 * np.exp(-((y - 1700) / 13) ** 2) * (x < 48) * sej + .5 * np.exp(-((y - 1550) / 9) ** 2)); lid = np.exp(-(((x - 31) / 14) ** 2 + ((y - E) / 6.5) ** 2) ** 2); g = np.clip(g * (.86 + .07 * n2) * (1 - lid) * (1 - .8 * lip) * np.maximum(sk, front * smoothstep(1690, 1670, y)), 0, .86); tint = np.where((np.sin(t / (8.5 if cream == 1 else 13) * .5) > 0)[:, None], vec(.030, .040, .018), vec(.022, .021, .018)); c = mix(c, tint, g)
    dirt = np.clip(smoothstep(.5, 2.2, n1 + .3 * n2) * .30, 0, 1) * sk; c = mix(c, c * vec(.62, .56, .50), dirt); out = base.copy(); fade = smoothstep(1505, 1530, y)[:, None]; out[k] = base[k] * (1 - fade) + c * fade; return np.clip(out, 0, 1)


def linear(path):
    im = bpy.data.images.load(path, check_existing=False); im.colorspace_settings.name = "Non-Color"; w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im); a = a.reshape(h, w, 4)[..., :3]; return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4).astype(np.float32)


def build(size, only=None, faces=True):
    reset(); men, highs, owner, lows = {}, {}, {}, {}; keep = os.path.join(CACHE, f"gear_{size}"); again = os.environ.get("PEOPLE_AGAIN") and os.path.exists(keep + ".blend")
    for m, f in (("Sejin", lambda M, H: {**ally_gear(Suit(M)), **ally_head(M, H), **knee_pads(M)}), ("Soldier", lambda M, H: {**enemy_gear(Suit(M)), **enemy_cover(M, H)})):
        M = Man(m); H = Head(M); men[m] = (M, H, [coords(o) for o in M.lod])
        if not again: g = f(M, H); highs.update(g); owner.update({k: M for k in g})
    if again:                                                                       # 모양은 그대로 두고 색과 얼굴만 다시 만들 때
        with bpy.data.libraries.load(keep + ".blend", link=False) as (a, b): b.objects = list(a.objects)
        for o in b.objects: link(o); lows[o.name.split("_")[0]] = o
        z = np.load(keep + ".npz"); kit._ids.update({str(n): int(i) for n, i in zip(z["slot"], z["number"])}); nor, dat, has, pos, ids = (z[k] for k in ("nor", "dat", "has", "pos", "ids"))
    else:
        everyone = [o for o in bpy.data.objects if o.type == "MESH"]
        for n, o in highs.items():                                                  # 가림은 몸과 그 장구 하나만 두고 잰다
            for x in everyone: x.hide_render = x not in (o, owner[n].lod[0])
            shade_ao([o], .07, 12)
        for x in everyone: x.hide_render = False
        print("AO"); lows = {n: lighten(o, LOW[n], n + "_low") for n, o in highs.items()}
        for n, l in lows.items(): l.data.transform(Matrix.Scale(DENSER.get(n, 1), 4))
        pack(list(lows.values()), 66, .0016)
        for n, l in lows.items(): l.data.transform(Matrix.Scale(1 / DENSER.get(n, 1), 4)); cling(l, owner[n])
        nor, dat, has = transfer([(lows[n], highs[n]) for n in lows], size, .006); print("BAKED")
        for o in highs.values(): bpy.data.objects.remove(o)
        temp = join("all", [link(bpy.data.objects.new("t", l.data.copy())) for l in lows.values()]); pos = bake(temp, size, "position"); ids = np.rint(bake(temp, size, "id")[..., 0] * 64).astype(int); bpy.data.objects.remove(temp); pos = np.stack([-pos[..., 0], pos[..., 2], -pos[..., 1]], -1)
        os.makedirs(CACHE, exist_ok=True); np.savez(keep + ".npz", nor=nor, dat=dat, has=has, pos=pos, ids=ids, slot=list(kit._ids), number=list(kit._ids.values())); bpy.data.libraries.write(keep + ".blend", set(lows.values()))
    paint_gear(pos, ids, dat, nor, has, cloth_colors()); del nor, dat, pos, ids; print("PAINTED")
    gm = preview_material("Gear"); where = {}
    for name, (base, gear) in MEN.items():
        if only and name not in only: continue
        M, H, rest = men[base]
        for o, p in zip(M.lod, rest): set_coords(o, p)
        if faces:
            if base not in where:
                k = link(bpy.data.objects.new("t", M.lod[0].data.copy())); use_material(k, slot("skin")); s2 = 4096 if base == "Sejin" else 2048; b = bake(k, s2, "position"); bpy.data.objects.remove(k); c = linear(os.path.join(ART, "Textures", base + "_Color.png")); c = c if c.shape[0] == s2 else c.reshape(s2, c.shape[0] // s2, s2, -1, 3).mean((1, 3)); where[base] = (np.stack([-b[..., 0], b[..., 2], -b[..., 1]], -1), c)
            save_png(os.path.join(OUT, "Textures", f"Man{name}_Color.png"), paint_face(name, M, H, *where[base]), None, srgb=True)
        warp(M, H, np.zeros_like(H.r), FACES[name][0], FACES[name][1])
        bodym = bpy.data.materials.new("Man" + name); parts_ = [link(bpy.data.objects.new("b", M.lod[k].data.copy())) for k in range(3)]; out = []
        for k, b in enumerate(parts_):
            for g in M.lod[k].vertex_groups: b.vertex_groups.new(name=g.name)
            use_material(b, bodym); extra = []
            for n in gear:
                if k == 2 and n in ("glasses", "chinstrap", "headset", "badge", "goggles"): continue
                x = link(bpy.data.objects.new("g", lows[n].data.copy())); [x.vertex_groups.new(name=g.name) for g in lows[n].vertex_groups]; use_material(x, gm)
                if k: d = x.modifiers.new("d", "DECIMATE"); d.ratio = (1, .36, .09)[k]; apply_mods(x)
                extra.append(x)
            o = join(f"Man{name}_LOD{k}", [b] + extra); o.name = f"Man{name}_LOD{k}"; o.data.shade_smooth(); out.append(o)
        rig = skeleton()
        for o in out: o.parent = rig; a = o.modifiers.new("rig", "ARMATURE"); a.object = rig
        export("Man" + name, out, rig)
        for o in out: o.hide_render = True
        out[0].name = "SHOW_" + name; bpy.data.objects.remove(rig)
        for o in out[1:]: bpy.data.objects.remove(o)
    for m in men.values():
        for o in m[0].lod: o.hide_render = True
    for l in lows.values(): l.hide_render = True
    return men


def portraits(names):
    """사람마다 앞, 옆, 얼굴을 찍는다."""
    for n in names:
        o = bpy.data.objects["SHOW_" + n]; o.hide_render = False; base = MEN[n][0]
        for s in o.material_slots:
            if s.material.name.startswith("Man"):
                nt = s.material; nt.use_nodes = True; t = nt.node_tree; t.nodes.clear(); d = os.path.join(OUT, "Textures"); f = os.path.join(d, f"Man{n}_Color.png"); a, b, m = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeBsdfPrincipled"), t.nodes.new("ShaderNodeTexImage"); m.image = bpy.data.images.load(f if os.path.exists(f) else os.path.join(ART, "Textures", base + "_Color.png")); t.links.new(m.outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = .62; t.links.new(b.outputs[0], a.inputs[0])
        render(f"p_{n}_f", B((-1.05, 1.35, 3.1)), B((0, .92, .05)), 58, (420, 760), 20, sun=(48, 0, 165)); render(f"p_{n}_b", B((1.5, 1.6, -2.7)), B((0, .95, -.05)), 58, (420, 760), 20, sun=(48, 0, 20)); render(f"p_{n}_h", B((-.30, 1.67, .98)), B((.01, 1.635, .03)), 78, (620, 760), 32, sun=(48, 0, 165)); o.hide_render = True


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; only = a[1].split(",") if len(a) > 1 else None; build(int(a[0]) if a else 4096, only); portraits(only or list(MEN))
