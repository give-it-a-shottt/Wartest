"""손 위에 장갑을 입힌다: 재단선, 두께, 마디 주름.

주름은 천의 길이를 지키게 해서 얻는다. 손을 굽히면 안쪽 살은 짧아지는데 장갑 천은 짧아지지 않으므로 남는 길이가 접힌다.
모든 무늬와 재단선은 손을 편 바탕 자세의 좌표(rest)로 정하므로 자세가 달라도 같은 장갑이다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hand import *
from mathutils.kdtree import KDTree

KNUCKLES = np.array([(SPOTS[n][0][1], SPOTS[n][0][0]) for n in ("pinky", "ring", "middle", "index")], float) * .001      # (z, x)


def refine(faces, levels, *sets):
    """같은 면을 가진 여러 좌표 묶음을 매끈하게 나눈다. 점의 순서는 모두 같다."""
    out = []; quads = None
    for v in sets:
        me = bpy.data.meshes.new("r"); me.from_pydata(np.asarray(v, float).tolist(), [], faces.tolist()); o = link(bpy.data.objects.new("r", me)); m = o.modifiers.new("s", "SUBSURF"); m.levels = m.render_levels = levels; apply_mods(o)
        a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", a); out.append(a.reshape(-1, 3).astype(np.float64))
        if quads is None: q = np.empty(len(o.data.loops), np.int32); o.data.loops.foreach_get("vertex_index", q); quads = q.reshape(-1, 4)
        bpy.data.objects.remove(o)
    return quads, out


def normals_of(v, f):
    n = np.zeros_like(v); a = v[f]; k = np.cross(a[:, 2] - a[:, 0], a[:, 3] - a[:, 1])
    for i in range(4): np.add.at(n, f[:, i], k)
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def edges_of(f): e = np.concatenate([f[:, [i, (i + 1) % 4]] for i in range(4)]); return np.unique(np.sort(e, 1), axis=0)


def average(x, e, deg):
    s = np.zeros_like(x); np.add.at(s, e[:, 0], x[e[:, 1]]); np.add.at(s, e[:, 1], x[e[:, 0]]); return s / deg.reshape(-1, *[1] * (x.ndim - 1))


class Chart:
    """바탕 자세의 점마다: 어느 손가락인지, 뿌리에서 몇 mm인지, 손가락 둘레의 각도(0 = 등)."""
    def __init__(s, hand, p):
        n = len(p); s.p = p; s.who = np.zeros(n, int); s.s = np.zeros(n); s.phi = np.zeros(n); s.r = np.full(n, 9.); s.d = np.zeros((n, 3)); s.b = np.zeros((n, 3))
        for k, name in enumerate(NAMES):
            J = hand.joints[name].astype(float); at = 0.
            for i in range(3):
                a, b = J[i], J[i + 1]; L = np.linalg.norm(b - a); d = (b - a) / L; q = p - a; t = q @ d; t = np.clip(t, -9 if i == 0 else 0, L if i < 2 else 9); o = q - t[:, None] * d; r = np.linalg.norm(o, axis=1); m = r < s.r
                bk = hand.back[name].astype(float); bk = bk - d * (bk @ d); bk /= np.linalg.norm(bk); w = np.cross(d, bk); s.who[m] = k; s.s[m] = (at + t[m]) * 1000; s.phi[m] = np.degrees(np.arctan2(o[m] @ w, o[m] @ bk)); s.r[m] = r[m]; s.d[m] = d; s.b[m] = bk; at += L
        s.length = {name: np.cumsum([0] + [np.linalg.norm(hand.joints[name][i + 1] - hand.joints[name][i]) * 1000 for i in range(3)]) for name in NAMES}


def border(F, p, f):
    """칸(면)마다 F=0이 지나는 선을 찾아 이어 붙인다. 반환: 촘촘한 점과 그 점까지의 길이."""
    a = F[f] > 0; hit = f[a.any(1) & ~a.all(1)]; segs = []; cut = {}
    def point(i, j):
        k = (i, j) if i < j else (j, i)
        if k not in cut: i, j = k; t = F[i] / (F[i] - F[j]); cut[k] = (len(cut), p[i] + (p[j] - p[i]) * t)
        return cut[k][0]
    for q in hit:
        c = [point(int(q[i]), int(q[(i + 1) % 4])) for i in range(4) if (F[q[i]] > 0) != (F[q[(i + 1) % 4]] > 0)]
        for i in range(0, len(c) - 1, 2): segs.append((c[i], c[i + 1]))
    pts = np.array([v[1] for v in sorted(cut.values(), key=lambda v: v[0])]); near = {}
    for i, j in segs: near.setdefault(i, []).append(j); near.setdefault(j, []).append(i)
    left = set(near); out, arc = [], []
    while left:
        ends = [i for i in left if len(near[i]) == 1]; i = ends[0] if ends else next(iter(left)); line = [i]; left.discard(i)
        while True:
            n = [j for j in near[line[-1]] if j in left]
            if not n: break
            line.append(n[0]); left.discard(n[0])
        q = pts[line]
        if len(q) > 3 and np.linalg.norm(q[0] - q[-1]) < .004: q = np.concatenate([q, q[:1]])
        for _ in range(6): q[1:-1] = q[1:-1] * .5 + (q[:-2] + q[2:]) * .25                       # 톱니를 없앤다
        L = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
        if L[-1] < .010: continue
        t = np.arange(0, L[-1], .0003); out.append(np.stack([np.interp(t, L, q[:, k]) for k in range(3)], 1)); arc.append(t)
    return (np.concatenate(out), np.concatenate(arc)) if out else (np.zeros((0, 3)), np.zeros(0))


def seam(F, p, f, q=None, Fq=None, far=.012):
    """재단선까지의 거리(안쪽 +)와 선을 따라 잰 길이. q를 주면 더 촘촘한 점들에서 잰다."""
    pts, arc = border(F, p, f); q = p if q is None else q; sign = np.where((F if Fq is None else Fq) > 0, 1., -1.); d = np.full(len(q), far); a = np.zeros(len(q))
    if len(pts):
        t = KDTree(len(pts)); [t.insert(x, i) for i, x in enumerate(pts)]; t.balance()
        for i, x in enumerate(q):
            _, k, e = t.find(x)
            if e < far: d[i] = e; a[i] = arc[k]
    return d * sign, a


def soft_min(*a, k=.002):
    m = a[0]
    for b in a[1:]: h = np.clip(.5 + .5 * (m - b) / k, 0, 1); m = m * (1 - h) + b * h - k * h * (1 - h)
    return m


def regions(hand, p, n):
    """재단. 각 부위의 안쪽이 + 인 값. p, n = 바탕 자세의 점과 (매끈한) 방향."""
    c = Chart(hand, p); L = c.length; mm_ = p * 1000; thumb = c.who == 0; w = smoothstep(14., 34., c.s) * thumb            # 엄지는 제 등을 기준으로 재단한다
    up = np.array((0., 1, 0)) * (1 - w)[:, None] + c.b * w[:, None]; up /= np.linalg.norm(up, axis=1, keepdims=True); under = -(n * up).sum(1) * .010 - .0006
    cap = np.full(len(p), -.05)
    for k, name in enumerate(NAMES): m = c.who == k; cap[m] = (c.s[m] - (L[name][2] + (9 if k else 11))) * .001                                      # 손끝은 등까지 가죽으로 감싼다
    F = {"leather": np.maximum(under, cap) + 0}
    web = np.linalg.norm(mm_ - (71, -8, 50), axis=1); F["leather"] = np.maximum(F["leather"], (10 - web) * .001); F["side"] = under                                  # 엄지와 검지 사이는 가죽이 넘어온다
    x = np.interp(p[:, 2], KNUCKLES[:, 0], KNUCKLES[:, 1]); up2 = n[:, 1]; F["pad"] = np.minimum(soft_min(p[:, 0] - x + .013, x + .010 - p[:, 0], p[:, 2] + .0370, .0395 - p[:, 2], k=.006), (up2 - .12) * .03)
    F["strap"] = np.minimum(p[:, 0] + .030, .0075 - p[:, 0]); F["tab"] = np.minimum(soft_min(p[:, 0] + .013, .0045 - p[:, 0], p[:, 2] + .020, .012 - p[:, 2], k=.004), (up2 - .2) * .02)
    touch = np.full(len(p), -.05)
    for k, name in ((0, "thumb"), (1, "index")):
        m = c.who == k; mid = (L[name][2] + L[name][3]) / 2 + 3; touch[m] = (1 - np.sqrt(((c.s[m] - mid) / 9.5) ** 2 + ((180 - np.abs(c.phi[m])) / 58) ** 2)) * .008
    F["touch"] = touch; return F, c


THICK = dict(cloth=.0010, leather=.0013)


def fold(P, N, e, L0, high, slip, rounds=420, bend=.10, seed=3, low=-.0002, start=.0004):
    """천의 길이(L0)를 지키며 손에 붙어 있게 한다. high = 살에서 뜰 수 있는 높이."""
    n = len(P); deg = np.bincount(e.ravel(), minlength=n).astype(float); X = P + N * (np.clip(lumps(P.astype(np.float32), .034, seed), -2, 2) * start + start)[:, None] * (high > .0004)[:, None]; a, b = e.T
    for r in range(rounds):
        d = X[b] - X[a]; l = np.linalg.norm(d, axis=1); k = np.where(l > L0, .5, .42) * (l - L0) / np.maximum(l, 1e-9); c = d * k[:, None]; g = np.zeros_like(X); np.add.at(g, a, c); np.add.at(g, b, -c); X = X + g / deg[:, None] * 1.7
        X = X + (average(X, e, deg) - X) * bend * (1 if r < rounds * .8 else .5)
        u = X - P; h = (u * N).sum(1); t = u - h[:, None] * N; tl = np.linalg.norm(t, axis=1); t *= np.minimum(1, slip / np.maximum(tl, 1e-9))[:, None]; X = P + np.clip(h, low, high)[:, None] * N + t
    return X


def wear(hand, posed, thing=None, W=None, R=None, ease=.055, levels=2, rounds=520, bend=.055):
    """posed = 자세를 준 살(손 좌표, 1단계). 반환: 장갑 점(손 좌표), 면, 바탕 좌표, 부위 값들."""
    f2, (r2, p2) = refine(hand.f, 1, hand.v, posed); e = edges_of(f2); nr, np_ = normals_of(r2, f2), normals_of(p2, f2)
    F, c = regions(hand, r2, nr); mix_ = smoothstep(-.001, .001, F["leather"]); th = THICK["cloth"] + (THICK["leather"] - THICK["cloth"]) * mix_
    P = p2 + np_ * th[:, None]; S0 = r2 + nr * th[:, None]; L0 = np.linalg.norm(S0[e[:, 0]] - S0[e[:, 1]], axis=1) * (1 + ease)
    # 뜰 수 있는 높이: 물건이나 옆 손가락에 막히면 그만큼만
    skin_ = BVHTree.FromPolygons([Vector(x) for x in p2], [tuple(int(i) for i in q) for q in f2]); high = np.full(len(P), .0042)
    for i in range(len(P)):
        o, d = Vector(P[i] + np_[i] * .0006), Vector(np_[i]); h = skin_.ray_cast(o, d, .012)
        if h[0] is not None: high[i] = min(high[i], h[3] * .42)
        if thing:
            wo = Vector(world(P[i:i + 1], W, R)[0]); wd = Vector(R @ np_[i]); g, gn, _, gd = thing.t.find_nearest(wo, .008)
            if g is not None: s = (wo - g) @ gn; high[i] = min(high[i], max(s, 0) * .85)
    tight = smoothstep(-.004, .002, F["strap"]); tip = np.zeros(len(P))
    for k, name in enumerate(NAMES): m = c.who == k; tip[m] = smoothstep(c.length[name][2] + 6, c.length[name][2] + 14, c.s[m])
    high *= (1 - tight) * (1 - .85 * tip) * (1 - .75 * smoothstep(-.004, .003, F["pad"])); high = average(high, e, np.bincount(e.ravel(), minlength=len(P)).astype(float))
    X = fold(P, np_, e, L0, high, .0028, rounds, bend)
    fh, (rh, ph) = refine(f2, levels, r2, X); return fh, rh, ph, f2, r2, F


def finish(hand, f, rest, X, f2, r2, F2):
    """두께, 재단선의 골, 박음질을 얹는다. 반환: 점, 부위 값."""
    n = normals_of(X, f); nr = normals_of(rest, f); F, c = regions(hand, rest, nr); h = np.zeros(len(X)); D = {}
    for k in ("leather", "side", "pad", "strap", "tab", "touch"): D[k] = seam(F2[k], r2, f2, rest, F[k])
    d, a = D["leather"]; h += -.00055 * np.exp(-(d / .0009) ** 2) + .00030 * np.exp(-((np.abs(d) - .0021) / .0011) ** 2) * (1 + .5 * np.cos(a * 2 * math.pi / .0036))
    d, a = D["side"]; on = smoothstep(-.0005, .0025, D["leather"][0]) * smoothstep(.004, .010, D["leather"][0] + .004 * (c.s > 20)); on *= np.where(c.r < .02, 1, 0)      # 손끝 가죽끼리 만나는 선
    h += on * (-.00045 * np.exp(-(d / .0008) ** 2) + .00026 * np.exp(-((np.abs(d) - .0019) / .0010) ** 2) * (1 + .5 * np.cos(a * 2 * math.pi / .0036)))
    d, a = D["pad"]; z = rest[:, 2]; x = np.interp(z, KNUCKLES[:, 0], KNUCKLES[:, 1]); ch = np.min([np.abs(z - v) for v in (.0205, .0002, -.0195)], axis=0); dome = np.sqrt(np.clip(1 - ((rest[:, 0] - x + .0015) / .0135) ** 2, 0, 1)); ins = smoothstep(-.0002, .0007, d)
    h += ins * (.0008 + smoothstep(.0008, .0052, d) * (.0021 * dome) * smoothstep(.0002, .0034, ch)) - .0004 * np.exp(-((d - .0022) / .0008) ** 2) * ins
    d, a = D["strap"]; h += smoothstep(-.0002, .0006, d) * .0009; d, a = D["tab"]; h += smoothstep(-.0002, .0005, d) * .0011 - .0003 * np.exp(-((d - .0020) / .0007) ** 2)
    h += lumps(rest.astype(np.float32), .05, 21) * .00010
    # 가벼운 모양: 나누기 전의 점들(맨 앞에 있다)에 두께만 고르게 얹는다. 재단선 같은 잔굴곡은 텍스처가 맡는다
    k = len(r2); e = edges_of(f2); deg = np.bincount(e.ravel(), minlength=k).astype(float); q = h[:k].copy()
    for _ in range(3): q = average(q, e, deg)
    return X + n * h[:, None], D, F, c, X[:k] + n[:k] * q[:, None]
