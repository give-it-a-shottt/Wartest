"""사람 손: CC0 손 모양(hand_base.npz)에 뼈대를 넣고, 손가락을 물건에 닿을 때까지 오므린다.

손 좌표: x 손끝, y 손등, z 엄지. 원점은 손목. 단위 m. 오른손이 기준이고 왼손은 z를 뒤집는다.
바탕 모양: Blender Studio "Human Base Meshes" 1.4.1의 Hand - Realistic (CC0)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sdf import *
from mathutils.bvhtree import BVHTree

NAMES = ("thumb", "index", "middle", "ring", "pinky")
# 마디 자리 (x, z) mm: 뿌리, 첫째, 둘째 마디, 끝
SPOTS = dict(thumb=((17, 22), (52, 57), (80, 73.5), (112, 88)), index=((97, 31), (139, 44.5), (163, 51), (189, 53)), middle=((102, 10), (149, 14), (178, 17), (204, 18.5)),
             ring=((98, -10), (142, -13.5), (170, -13.5), (193, -12)), pinky=((89, -29), (121, -41.5), (141, -47.5), (166, -51)))
WRIST = vec(-.002, -.001, 0)


def rot(axis, deg):
    a = unit(axis); t = math.radians(deg); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]], np.float64)
    return np.eye(3) + math.sin(t) * K + (1 - math.cos(t)) * K @ K


def turn(a, b):
    """a 방향을 b 방향으로 옮기는 가장 짧은 회전."""
    a, b = unit(a).astype(float), unit(b).astype(float); c = np.cross(a, b); s = np.linalg.norm(c)
    return np.eye(3) if s < 1e-8 else rot(c / s, math.degrees(math.atan2(s, a @ b)))


def about(p, R): M = np.eye(4); M[:3, :3] = R; M[:3, 3] = np.asarray(p) - R @ np.asarray(p); return M
def move(d): M = np.eye(4); M[:3, 3] = d; return M


class Hand:
    def __init__(s, path=None):
        z = np.load(path or os.path.join(os.path.dirname(os.path.abspath(__file__)), "hand_base.npz")); s.v = z["v"].astype(np.float64); s.f = z["f"]
        s.normal = s._normals(s.v); s.joints = {}; s.back = {}; s.side = {}
        a = s.v[s.f]; k = np.cross(a[:, 2] - a[:, 0], a[:, 3] - a[:, 1])
        if (k * (a.mean(1) - s.v.mean(0))).sum() < 0: s.f = s.f[:, ::-1]; s.normal = -s.normal
        s.back["thumb"] = vec(-.42, .39, .82)                                         # 엄지손톱이 보는 방향. 나머지 손가락은 손등과 같은 쪽
        for n in NAMES:
            pts = [np.array((x, 0, z)) * .001 for x, z in SPOTS[n]]; out = []
            for i, p in enumerate(pts):
                d = unit(pts[min(i + 1, 3)] - pts[min(i, 2)]); w = np.cross(d, (0, 1, 0)); q = s.v - p; m = (np.abs(q @ d) < .004) & (np.abs(q @ w) < .012) & (np.linalg.norm(q[:, [0, 2]], axis=1) < .014)
                y = s.v[m, 1] if m.any() else np.zeros(1); lo, hi = y.min(), y.max(); p = p.copy(); p[1] = hi - .0115 if (i == 0 and n != "thumb") else (lo + hi) / 2; out.append(p)
            if n == "thumb": out[0][1] = -.010
            out[3] = out[3] - unit(out[3] - out[2]) * .004
            s.joints[n] = np.array(out); d = unit(out[3] - out[1]); b = s.back.get(n, vec(0, 1, 0)); b = unit(b - d * (b @ d)); s.back[n] = b; s.side[n] = unit(np.cross(b, d))       # 이 축으로 +도 돌리면 오므려진다
            if (rot(s.side[n], 30) @ d) @ b > 0: s.side[n] = -s.side[n]
        s.bones = ["fore", "hand", "ringm", "pinkym"] + [f"{n}{i}" for n in NAMES for i in range(3)]; s.weights = None
        s.nb = s._neighbours()

    def _normals(s, v):
        n = np.zeros_like(v); a = v[s.f]; k = np.cross(a[:, 2] - a[:, 0], a[:, 3] - a[:, 1])
        for i in range(4): np.add.at(n, s.f[:, i], k)
        return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)

    def _neighbours(s):
        e = np.concatenate([s.f[:, [i, (i + 1) % 4]] for i in range(4)]); e = np.unique(np.sort(e, 1), axis=0); return np.concatenate([e, e[:, ::-1]])

    def smooth(s, v, rounds=12, k=.55):
        n = len(v); a, b = s.nb.T; deg = np.bincount(a, minlength=n)[:, None]
        for _ in range(rounds): t = np.zeros_like(v); np.add.at(t, a, v[b]); v = v + (t / deg - v) * k
        return v

    # ------------------------------------------------------------ 피부 무게 (Blender의 열 번짐)
    def bind(s):
        P = lambda p: Vector((p[0], p[1], -p[2])); me = bpy.data.meshes.new("skin"); me.from_pydata([P(p) for p in s.v], [], [tuple(int(i) for i in f[::-1]) for f in s.f]); o = link(bpy.data.objects.new("skin", me))
        arm = bpy.data.armatures.new("rig"); r = link(bpy.data.objects.new("rig", arm)); activate(r); bpy.ops.object.mode_set(mode="EDIT")
        def bone(n, a, b): e = arm.edit_bones.new(n); e.head, e.tail = P(a), P(b)
        J = s.joints; bone("fore", (-.075, -.002, 0), WRIST); bone("hand", WRIST, J["middle"][0] - vec(.004, 0, 0)); bone("ringm", (.030, .002, -.008), J["ring"][0] - vec(.004, 0, 0)); bone("pinkym", (.028, .001, -.018), J["pinky"][0] - vec(.004, 0, 0))
        bone("indexm", (.030, .002, .012), J["index"][0] - vec(.004, 0, 0))
        for n in NAMES:
            for i in range(3): bone(f"{n}{i}", J[n][i], J[n][i + 1])
        bpy.ops.object.mode_set(mode="OBJECT"); activate(o, r); bpy.context.view_layer.objects.active = r; bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        W = np.zeros((len(s.v), len(s.bones))); names = [g.name for g in o.vertex_groups]
        for v in me.vertices:
            for g in v.groups: n = names[g.group]; W[v.index, s.bones.index("hand" if n == "indexm" else n)] += g.weight
        t = W.sum(1); assert (t > 0).all(), f"무게가 없는 점 {(t <= 0).sum()}"; s.weights = W / t[:, None]
        for x in (o, r): bpy.data.objects.remove(x)
        return s

    # ------------------------------------------------------------ 자세
    def rest(s, n):
        """바탕 자세의 굽힘과 벌림(도)."""
        J = s.joints[n]; d = [unit(J[i + 1] - J[i]) for i in range(3)]; ax = s.side[n]; ang = lambda a, b: math.degrees(math.atan2(np.cross(a, b) @ ax, a @ b))
        flat = unit(np.array((d[0][0], 0, d[0][2]))); return [ang(flat, d[0]), ang(d[0], d[1]), ang(d[1], d[2])], math.degrees(math.atan2(d[0][2], d[0][0]))

    def matrices(s, pose):
        """pose: 손가락 이름 → (벌림, 첫째, 둘째, 셋째 굽힘). thumb → (방향, 비틀기, 둘째, 셋째 굽힘). cup → (약지, 새끼 손바닥뼈), fore → 팔 방향(손 좌표)."""
        M = {"hand": np.eye(4)}; cr, cp = pose.get("cup", (0, 0)); M["ringm"] = about((.030, .002, -.008), rot((0, 0, 1), -cr)); M["pinkym"] = about((.028, .001, -.018), rot((0, .25, 1), -cp))
        fore = pose.get("fore"); M["fore"] = about(WRIST, turn((-1, 0, 0), fore)) if fore is not None else np.eye(4)
        for n in NAMES:
            J = s.joints[n]; ax = s.side[n]; (r0, r1, r2), sp = s.rest(n); a = pose[n]
            if n == "thumb":
                d = unit(J[1] - J[0]); R = rot(a[0], a[1]) @ turn(d, a[0]); m = about(J[0], R)
            else: m = about(J[0], rot((0, 1, 0), -(a[0] - sp)) @ rot(ax, a[1] - r0)); m = M[{"ring": "ringm", "pinky": "pinkym"}.get(n, "hand")] @ m
            M[n + "0"] = m; m = m @ about(J[1], rot(ax, a[2] - r1)); M[n + "1"] = m; M[n + "2"] = m @ about(J[2], rot(ax, a[3] - r2))
        return np.stack([M[b] for b in s.bones])

    def skin(s, pose, ids=None, mush=False):
        """자세를 준 꼭짓점. 부피가 줄지 않게 두 방식(선형, 이중 사원수)을 섞는다."""
        M = s.matrices(pose); W = s.weights if ids is None else s.weights[ids]; v = s.v if ids is None else s.v[ids]; h = np.concatenate([v, np.ones((len(v), 1))], 1)
        out = np.einsum("vb,bij,vj->vi", W, M[:, :3], h)
        return s.mush(out) if mush else out

    def frames(s, v):
        n = s._normals(v); a, b = s.nb.T; first = np.full(len(v), -1); first[a[::-1]] = b[::-1]; t = v[first] - v; t -= n * (t * n).sum(1, keepdims=True); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-12); return np.stack([t, n, np.cross(t, n)], 2)

    def mush(s, v, rounds=14):
        """접힌 마디가 찌그러지지 않게, 바탕 모양의 살집을 자세를 준 모양에 되돌려 얹는다."""
        if not hasattr(s, "delta"): q = s.smooth(s.v, rounds); s.delta = np.einsum("vji,vj->vi", s.frames(q), s.v - q)
        q = s.smooth(v, rounds); return q + np.einsum("vij,vj->vi", s.frames(q), s.delta)

    def where(s, bone): return np.nonzero(s.weights[:, s.bones.index(bone)] > .5)[0]


class Thing:
    """쥐는 물건. 점에서 겉면까지의 거리(안쪽이면 음수)를 잰다. 좌표는 Unity."""
    def __init__(s, v, f): s.t = BVHTree.FromPolygons([Vector(p) for p in np.asarray(v, float)], [tuple(int(i) for i in q) for q in f])

    def gap(s, p):
        out = np.empty(len(p))
        for i, q in enumerate(p):
            c, n, _, d = s.t.find_nearest(Vector(q)); out[i] = d if (Vector(q) - c) @ n > 0 else -d
        return out


def world(p, W, R): return W + p @ np.asarray(R, float).T


def search(cost, x, step, floor=.12, rounds=60):
    """변수를 하나씩 움직여 보며 가장 나은 값을 찾는다."""
    x = np.array(x, float); step = np.array(step, float); first = step.copy(); best = cost(x)
    for _ in range(rounds):
        moved = False
        for i in range(len(x)):
            for s in (step[i], -step[i]):
                y = x.copy(); y[i] += s; c = cost(y)
                if c < best - 1e-9: x, best, moved = y, c, True; break
        if not moved:
            step /= 2
            if (step < first * floor).all(): break
    return x, best


def seat(hand, pose, thing, W, R, d, ids, gap):
    """손바닥이 물건에 닿을 때까지 d 방향으로 손을 옮긴다."""
    d = unit(d).astype(float); p = hand.skin(pose, ids); lo, hi = -.04, .04
    for _ in range(16):
        m = (lo + hi) / 2; (lo, hi) = (m, hi) if thing.gap(world(p, W + d * m, R)).min() > gap else (lo, m)
    return W + d * lo


def touch(g, gap): return max(g - gap, 0) ** 2 + 30 * max(gap - g, 0) ** 2


def close(hand, pose, thing, W, R, gap, names=NAMES[1:], reach=(.25, .6, 1.), start=((20, 30), (45, 45), (65, 70)), spread=True, extra=None):
    """손가락 하나하나를, 세 마디가 모두 물건에 닿으면서 사람 손으로 가능한 굽힘을 찾아 오므린다."""
    for n in names:
        ids = [hand.where(f"{n}{i}") for i in range(3)]; every = np.concatenate(ids); cut = np.cumsum([len(i) for i in ids])[:-1]; sp = pose[n][0]
        def cost(x):
            q = pose.copy(); q[n] = (x[3], x[0], x[1], x[2]); g = [k.min() * 1000 for k in np.split(thing.gap(world(hand.skin(q, every), W, R)), cut)]
            c = sum(w * touch(k, gap * 1000) for w, k in zip(reach, g)) + .004 * (x[2] - (.58 * x[1] + 4)) ** 2 + .0004 * (x[0] - .7 * x[1]) ** 2 + .05 * (x[3] - sp) ** 2
            for v, lo, hi in ((x[0], -8, 90), (x[1], 2, 105), (x[2], 0, 66)): c += .5 * max(lo - v, 0, v - hi) ** 2
            return c + (extra(world(hand.skin(q, ids[2]), W, R)) if extra else 0)
        found = [search(cost, (a, b, .58 * b + 4, sp), (10, 10, 6, 2 if spread else 0)) for a, b in start]; x, c = min(found, key=lambda r: r[1]); pose[n] = (x[3], x[0], x[1], x[2])
        q = thing.gap(world(hand.skin(pose, every), W, R)); print(f"  {n:7s} 벌림 {x[3]:5.1f} 굽힘 {x[0]:5.1f} {x[1]:5.1f} {x[2]:5.1f}  틈(mm) {[round(float(k.min() * 1000), 1) for k in np.split(q, cut)]}")
    return pose


def lay_thumb(hand, pose, thing, W, R, gap, target, look, weight=1.):
    """엄지 끝마디 바닥을 target(세계 좌표)에 대고, 손톱이 look 방향을 보게 한다."""
    n = "thumb"; ids = [hand.where(f"{n}{i}") for i in range(3)]; every = np.concatenate(ids[1:]); k1 = len(ids[1]); J = hand.joints[n]; b = hand.back[n].astype(float); tip = ids[2]
    pad = tip[(hand.normal[tip] @ b < -.55)]; nail = b; target = np.asarray(target, float); look = unit(look).astype(float); base = unit((.72, -.42, .55)).astype(float); u = unit(np.cross(base, (0, 1, 0))).astype(float); w = np.cross(u, base)
    def unpack(x): return (unit(rot(w, x[0]) @ rot(u, x[1]) @ base).astype(float), x[2], x[3], x[4])
    def cost(x):
        q = pose.copy(); q[n] = unpack(x); g = thing.gap(world(hand.skin(q, every), W, R)) * 1000; c = weight * (((world(hand.skin(q, pad), W, R).mean(0) - target) * 1000) ** 2).sum() * .05
        M = hand.matrices(q)[hand.bones.index("thumb2")][:3, :3]; c += 25 * (1 - (R @ M @ nail) @ look) + touch(g[k1:].min(), gap * 1000) + .3 * 30 * max(gap * 1000 - g[:k1].min(), 0) ** 2
        c += .002 * (x[2] / 1.) ** 2 + .002 * (x[3] - 16) ** 2 + .002 * (x[4] - 14) ** 2 + .001 * (x[0] ** 2 + x[1] ** 2)
        for v, lo, hi in ((x[0], -48, 48), (x[1], -45, 45), (x[2], -28, 28), (x[3], -5, 55), (x[4], -8, 70)): c += .5 * max(lo - v, 0, v - hi) ** 2
        return c
    found = [search(cost, s, (8, 8, 6, 8, 8)) for s in ((0, 0, 0, 15, 15), (20, 0, 0, 25, 20), (-20, 0, 0, 10, 10), (0, 20, 0, 15, 15), (0, -20, 0, 15, 15))]; x, c = min(found, key=lambda r: r[1]); pose[n] = unpack(x)
    p = world(hand.skin(pose, pad), W, R).mean(0); print(f"  thumb   {np.round(x, 1)}  목표에서 {np.linalg.norm(p - target) * 1000:.1f} mm  틈 {thing.gap(world(hand.skin(pose, every), W, R)).min() * 1000:.1f}"); return pose
