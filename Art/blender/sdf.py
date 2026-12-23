"""부피(거리장)로 몸과 천을 빚는 도구. 좌표는 Unity 기준(x 오른쪽, y 위, z 앞), 단위 m."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
import openvdb as vdb


def vec(*a): return np.array(a, np.float32)
def unit(a): a = np.asarray(a, np.float32); return a / np.linalg.norm(a)


def frame(x, y):
    """x축과 대략의 y축으로 회전 행렬(열 = 축)을 만든다."""
    x = unit(x); y = np.asarray(y, np.float32); y = unit(y - x * (x @ y)); return np.stack([x, y, np.cross(x, y)], 1)


def euler(rx=0, ry=0, rz=0):
    """Unity 순서(z, x, y)의 회전 행렬."""
    a, b, c = (math.radians(v) for v in (rx, ry, rz))
    X = np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]]); Y = np.array([[math.cos(b), 0, math.sin(b)], [0, 1, 0], [-math.sin(b), 0, math.cos(b)]])
    Z = np.array([[math.cos(c), -math.sin(c), 0], [math.sin(c), math.cos(c), 0], [0, 0, 1]])
    return (Y @ X @ Z).astype(np.float32)


class Field:
    def __init__(s, lo, hi, voxel):
        s.lo = np.array(lo, np.float32); s.v = voxel; s.n = np.ceil((np.array(hi) - s.lo) / voxel).astype(int) + 1
        s.f = np.full(s.n, .05, np.float32)

    def region(s, lo, hi):
        a = np.clip(np.floor((np.asarray(lo) - s.lo) / s.v).astype(int), 0, s.n); b = np.clip(np.ceil((np.asarray(hi) - s.lo) / s.v).astype(int) + 1, 0, s.n)
        sl = tuple(slice(i, j) for i, j in zip(a, b))
        g = np.meshgrid(*[s.lo[k] + s.v * np.arange(a[k], b[k], dtype=np.float32) for k in range(3)], indexing="ij")
        return sl, np.stack(g, -1)

    def put(s, lo, hi, fn, k=0., cut=False, pad=.03):
        sl, p = s.region(np.asarray(lo) - pad - k, np.asarray(hi) + pad + k)
        if p.size == 0: return s
        d = fn(p).astype(np.float32); a = s.f[sl]
        if cut:
            h = np.clip(.5 - .5 * (a + d) / k, 0, 1) if k else None
            s.f[sl] = (a * (1 - h) - d * h + k * h * (1 - h)) if k else np.maximum(a, -d)
        else:
            h = np.clip(.5 + .5 * (a - d) / k, 0, 1) if k else None
            s.f[sl] = (a * (1 - h) + d * h - k * h * (1 - h)) if k else np.minimum(a, d)
        return s

    def capsule(s, a, b, ra, rb=None, k=.01, cut=False, flat=None):
        """양 끝 반지름이 다른 알약. flat=(축, 배율)이면 그 방향으로 눌린다."""
        a, b = np.asarray(a, np.float32), np.asarray(b, np.float32); rb = ra if rb is None else rb; r = max(ra, rb) * (max(1, flat[1]) if flat else 1)
        def fn(p):
            q = p - a; ab = b - a; t = np.clip((q @ ab) / max(ab @ ab, 1e-9), 0, 1); d = q - t[..., None] * ab
            if flat:
                n = unit(flat[0]); c = d @ n; d = d + (c / flat[1] - c)[..., None] * n
            return np.linalg.norm(d, axis=-1) - (ra + (rb - ra) * t)
        return s.put(np.minimum(a, b) - r, np.maximum(a, b) + r, fn, k, cut)

    def ellipsoid(s, c, r, rot=None, k=.02, cut=False):
        c, r = np.asarray(c, np.float32), np.asarray(r, np.float32); R = np.eye(3, dtype=np.float32) if rot is None else rot; m = r.max()
        def fn(p):
            q = (p - c) @ R; a = np.linalg.norm(q / r, axis=-1); b = np.linalg.norm(q / (r * r), axis=-1); return a * (a - 1) / np.maximum(b, 1e-6)
        return s.put(c - m, c + m, fn, k, cut)

    def box(s, c, half, rnd=.005, rot=None, k=.0, cut=False, taper=0):
        c, h = np.asarray(c, np.float32), np.asarray(half, np.float32); R = np.eye(3, dtype=np.float32) if rot is None else rot; m = np.linalg.norm(h)
        def fn(p):
            q = (p - c) @ R
            if taper: q = q / (1 + taper * q[..., 1:2] / h[1] * np.array([1, 0, 1], np.float32))
            q = np.abs(q) - (h - rnd); return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(-1), 0) - rnd
        return s.put(c - m, c + m, fn, k, cut)

    def half(s, c, n, cut=True):
        """평면 바깥(n 방향)을 잘라 낸다."""
        n = unit(n); _, p = s.region(s.lo, s.lo + s.v * s.n); p = p[:s.n[0], :s.n[1], :s.n[2]]; s.f = np.maximum(s.f, ((p - np.asarray(c, np.float32)) @ n)); return s

    def displace(s, fn):
        _, p = s.region(s.lo, s.lo + s.v * (s.n - 1)); near = np.abs(s.f) < .045; q = p[near]; s.f[near] -= fn(q).astype(np.float32); return s

    def copy(s, offset=0.):
        g = object.__new__(Field); g.lo, g.v, g.n, g.f = s.lo, s.v, s.n, s.f - offset; return g

    def grid(s): return s.region(s.lo, s.lo + s.v * (s.n - 1))[1]

    def keep(s, fn, k=0.):
        """fn(p) <= 0 인 곳만 남긴다."""
        d = fn(s.grid()).astype(np.float32)
        if k: h = np.clip(.5 + .5 * (s.f - d) / k, 0, 1); s.f = s.f * h + d * (1 - h) + k * h * (1 - h)
        else: s.f = np.maximum(s.f, d)
        return s

    def add(s, other, k=0.):
        h = np.clip(.5 + .5 * (s.f - other.f) / k, 0, 1) if k else (s.f > other.f); s.f = s.f * (1 - h) + other.f * h - (k * h * (1 - h) if k else 0); return s

    def sample(s, p):
        q = np.clip((np.asarray(p, np.float32) - s.lo) / s.v, 0, np.array(s.n) - 1.001); i = q.astype(int); t = q - i; r = 0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    r = r + s.f[i[..., 0] + a, i[..., 1] + b, i[..., 2] + c] * (t[..., 0] if a else 1 - t[..., 0]) * (t[..., 1] if b else 1 - t[..., 1]) * (t[..., 2] if c else 1 - t[..., 2])
        return r

    def gradient(s, p, e=None):
        e = e or s.v; g = np.stack([s.sample(p + e * np.eye(3, dtype=np.float32)[k]) - s.sample(p - e * np.eye(3, dtype=np.float32)[k]) for k in range(3)], -1); return g / np.maximum(np.linalg.norm(g, axis=-1, keepdims=True), 1e-6)

    def points(s, iso=0.):
        g = vdb.FloatGrid(.05); g.copyFromArray(np.clip(s.f, -.05, .05)); v, t, q = g.convertToPolygons(isovalue=iso, adaptivity=0.); return v.astype(np.float32) * s.v + s.lo, t, q

    def mesh(s, name, mat, iso=0., relax=1):
        v, t, q = s.points(iso)
        faces = [tuple(int(i) for i in f) for f in q] + [tuple(int(i) for i in f) for f in t]
        o = mesh_object(name, to_blender(v), faces, slot(mat)); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for _ in range(relax): bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.to_mesh(o.data); bm.free(); o.data.shade_smooth(); return o


def to_blender(v): v = np.asarray(v); return np.stack([-v[:, 0], -v[:, 2], v[:, 1]], -1)
def B(p): return Vector((-p[0], -p[2], p[1]))


def coords(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("co", a); a = a.reshape(-1, 3); return np.stack([-a[:, 0], a[:, 2], -a[:, 1]], -1)


def set_coords(o, v): o.data.vertices.foreach_set("co", to_blender(v).astype(np.float32).ravel()); o.data.update()


def normals(o):
    a = np.empty(len(o.data.vertices) * 3, np.float32); o.data.vertices.foreach_get("normal", a); a = a.reshape(-1, 3); return np.stack([-a[:, 0], a[:, 2], -a[:, 1]], -1)


def remove_faces(o, test):
    """꼭짓점 좌표(Unity)로 고른 면을 지운다. 천의 열린 끝을 만들 때 쓴다."""
    v = coords(o); bad = test(v); bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if any(bad[x.index] for x in f.verts)], context="FACES")
    bmesh.ops.delete(bm, geom=[x for x in bm.verts if not x.link_faces], context="VERTS"); bm.to_mesh(o.data); bm.free(); return o


def subdivide(o, n=1):
    m = o.modifiers.new("s", "SUBSURF"); m.levels = m.render_levels = n; m.boundary_smooth = "PRESERVE_CORNERS"; return apply_mods(o)


def drape(cloth, bodies, pin, grow, frames=45, thick=.004, stiff=8., bend=.35, gravity=1., pin_goal=1., self_hit=True, move=None, damping=6.):
    """천을 실제로 드리워 주름을 만든다. grow만큼 천이 남아돌아 접힌다. pin(v)=0~1 고정 정도."""
    s = bpy.context.scene; s.frame_start, s.frame_end = 1, frames; s.gravity = (0, 0, -9.81 * gravity)
    for b in bodies:
        b.modifiers.new("hit", "COLLISION"); b.collision.thickness_outer = thick; b.collision.cloth_friction = 12
    g = cloth.vertex_groups.new(name="pin"); w = np.clip(pin(coords(cloth)), 0, 1)
    for lv in range(1, 21):
        ids = np.nonzero(np.round(w * 20) == lv)[0]
        if len(ids): g.add(ids.tolist(), lv / 20, "REPLACE")
    if move:                                                     # 고정된 끝을 움직여 천을 접는다
        cloth.shape_key_add(name="Basis"); k = cloth.shape_key_add(name="m"); v = move(coords(cloth)); k.data.foreach_set("co", to_blender(v).astype(np.float32).ravel())
        k.value = 0; k.keyframe_insert("value", frame=1); k.value = 1; k.keyframe_insert("value", frame=int(frames * .6))
    m = cloth.modifiers.new("cloth", "CLOTH"); c = m.settings; c.quality = 6; c.mass = .25; c.air_damping = 1
    c.tension_stiffness = c.compression_stiffness = stiff; c.shear_stiffness = stiff * .5; c.bending_stiffness = bend; c.tension_damping = c.compression_damping = damping; c.shear_damping = damping; c.bending_damping = .5
    c.shrink_min = -grow; c.vertex_group_mass = "pin"; c.pin_stiffness = pin_goal
    k = m.collision_settings; k.collision_quality = 3; k.distance_min = thick * .6; k.use_self_collision = self_hit; k.self_distance_min = .003; k.self_friction = 5
    for f in range(1, frames + 1): s.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(cloth.evaluated_get(dg), depsgraph=dg); cloth.modifiers.clear()
    if cloth.data.shape_keys: cloth.shape_key_clear()
    cloth.data = me; cloth.vertex_groups.clear(); s.frame_set(1)
    for b in bodies: b.modifiers.clear()
    me.shade_smooth(); return cloth


# ------------------------------------------------------------------ 손
FINGERS = dict(index=((.092, .029), (.044, .026, .022), .0106), middle=((.095, .009), (.049, .030, .023), .0110), ring=((.090, -.011), (.045, .028, .023), .0106), pinky=((.081, -.030), (.035, .021, .020), .0094))


def hand(f, wrist, R, flex, thumb, side=1, glove=.0016, spread=(4, 0, -3, -8), back=None):
    """f에 손을 더한다. R의 열 = 손끝 방향, 손등 방향, 엄지 방향. flex[손가락] = 세 마디 굽힘(도).
    thumb = 엄지 세 마디의 방향(손 좌표계). 반환: 관절 위치(판정, 봉제선 위치에 쓴다)."""
    W = lambda *p: wrist + R @ np.array(p, np.float32)
    f.box(W(.050, .000, .000), (.047 + glove, .0135 + glove, .040 + glove), .0125, R, .006)
    f.ellipsoid(W(.030, -.007, .024), (.034, .017, .020), R, .012)                    # 엄지 두덩
    f.ellipsoid(W(.036, -.006, -.026), (.036, .015, .016), R, .012)
    f.capsule(W(.0, 0, 0) + (R @ vec(-.045, 0, 0) if back is None else np.asarray(back) * .045), W(.012, 0, 0), .026 + glove, .027 + glove, .014, flat=(R[:, 1], .80))
    J = {}
    for (n, ((mx, mz), L, r)), sp in zip(FINGERS.items(), spread):
        a = 0.; p = W(mx, .002, mz); pts = [p]; s_ = math.radians(sp)
        for i, (l, fl) in enumerate(zip(L, flex[n])):
            a += math.radians(fl); d = R @ np.array([math.cos(a) * math.cos(s_), -math.sin(a), math.cos(a) * math.sin(s_)], np.float32)
            q = p + d * l; r0 = (r + glove) * (1 - .07 * i); f.capsule(p, q, r0, r0 * .93, .0035 if i else .010); p = q; pts.append(p)
        f.ellipsoid(W(mx - .002, .0085, mz), (.012, .0075, .0095), R, .006); J[n] = pts
    p = W(.020, -.006, .028); pts = [p]
    for i, (d, l, r) in enumerate(zip(thumb, (.044, .035, .028), (.0148, .0118, .0106))):
        q = p + R @ unit(d) * l; f.capsule(p, q, r + glove, (r + glove) * .90, .012 if i == 0 else .004); p = q; pts.append(p)
    J["thumb"] = pts; return J


def stitch(R, J, side=.0007, crease=.0010):
    """장갑의 봉제선(손가락 옆면)과 마디 주름의 높이. J = hand()가 준 관절 위치."""
    segs = []
    for n, pts in J.items():
        for i in range(len(pts) - 1):
            a, b = np.asarray(pts[i], np.float32), np.asarray(pts[i + 1], np.float32); d = unit(b - a); w = unit(np.cross(d, R[:, 2] if n != "thumb" else R[:, 1]))
            segs.append((a, b, d, w, i, len(pts) - 2))
    def fn(q):
        h = np.zeros(len(q), np.float32); best = np.full(len(q), 9., np.float32)
        for a, b, d, w, i, last in segs:
            L = np.linalg.norm(b - a); t = (q - a) @ d; o = q - a - np.clip(t, 0, L)[:, None] * d; r = np.linalg.norm(o, axis=1); m = (r < best) & (r < .019) & (t > -.006); u = o @ w
            v = -side * np.exp(-(u / .0011) ** 2) + side * .7 * np.exp(-((np.abs(u) - .0026) / .0012) ** 2)
            v *= smoothstep(0, .006, r)
            for at, k in ((0., 1.), (L, 1. if i < last else 0.)):                    # 마디: 안쪽은 깊게 접히고 바깥은 얕게 당겨진다
                z = t - at; deep = np.where(u * 1. > 0, .55, 1.)
                v = v - k * crease * deep * (np.exp(-((z + .0022) / .0011) ** 2) + .8 * np.exp(-((z - .0016) / .0010) ** 2) + .5 * np.exp(-((z - .0052) / .0011) ** 2))
            h[m] = v[m]; best[m] = r[m]
        return h
    return fn
