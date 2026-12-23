"""땅: 높낮이, 재질 분포(풀, 포장, 젖음), 풀과 돌과 나무 배치. 좌표는 Unity 기준."""
import sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from nature import grass_mesh, rock

X0, X1, Z0, Z1 = -34., 34., -12., 124.          # 안쪽 땅 (PrototypeSceneBuilder의 GroundArea와 같은 값)
R = np.random.default_rng(17)


def n2(x, z, scale, beta=3.0, seed=0):
    return noise3(np.stack([x, np.full_like(x, seed * 3.7), z], -1).astype(np.float32), scale, beta + 1.1, 40 + seed, 128)   # 3차원 잡음의 단면은 더 거칠어서 보정한다


def band(v, a, b, soft):
    return smoothstep(a - soft, a + soft, v) * (1 - smoothstep(b - soft, b + soft, v))


def rut_paths():
    """트럭이 지나간 길: 정문에서 두 트럭까지."""
    a = [(1.5, 96), (.5, 88), (-1.5, 79), (-5, 71), (-7.4, 68.5)]
    b = [(.5, 96), (2, 88), (7, 83), (13, 81.5), (15, 81)]
    out = []
    for p in (a, b):
        p = np.array(p, np.float32); t = np.linspace(0, len(p) - 1, 160); q = np.stack([np.interp(t, np.arange(len(p)), p[:, k]) for k in (0, 1)], 1)
        k = np.ones(17) / 17; q = np.stack([np.convolve(np.pad(q[:, i], 8, "edge"), k, "valid") for i in (0, 1)], 1); out.append(q)
    return out


def ruts(x, z):
    d = np.full(x.shape, 9., np.float32)
    for q in rut_paths():
        t = np.gradient(q, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True); n = np.stack([-t[:, 1], t[:, 0]], 1)
        for s in (-.95, .95):
            w = q + n * s
            for i in range(0, len(w), 2):
                d = np.minimum(d, np.hypot(x - w[i, 0], z - w[i, 1]))
    return smoothstep(.34, .12, d)


CRATERS = [(-21, 27.5, 1.9), (-9.5, 57.5, 1.5), (27.2, 52.5, 1.7), (-28, 88, 1.3), (19, 21.5, 1.0), (6.8, 100, 1.6), (-27, 12, 1.7)]


def height(x, z):
    h = .028 * n2(x, z, 9, 3.0, 1) + .010 * n2(x, z, 2.4, 2.6, 2)
    flat = np.maximum(band(x, -4.5, 4.5, .5) * band(z, 50, 91, .5), band(x, 8.5, 13.5, .4) * band(z, -10, 50, .5))
    flat = np.maximum(flat, band(x, 13.4, 26.6, .3) * band(z, 25.2, 46.8, .3)); flat = np.maximum(flat, band(x, -12, 8, .3) * band(z, -4, 4, .4))
    h = h * (1 - flat * .85) + .015 * flat * band(x, -99, 13.6, .1)
    h -= .05 * ruts(x, z) * (1 - flat * .6)
    for cx, cz, r in CRATERS:
        d = np.hypot(x - cx, z - cz) / r; d = d * (1 + .10 * n2(x, z, 3.0, 2.0, 5))
        h += np.where(d < 1.6, -.17 * r * np.clip(1 - d ** 2, 0, 1) + .055 * r * np.exp(-((d - 1.08) / .22) ** 2), 0)
    # 사격장 뒤 둔덕
    berm = smoothstep(30.0, 31.7, z + .22 * n2(x, z, 4, 2.4, 6)) * (1 - smoothstep(33.4, 35.6, z)) * band(x, -12.3, 8.3, .5)
    h += berm * (3.7 + .22 * n2(x, z, 5, 2.5, 7))
    # 담 바깥 산과 북쪽 비탈
    out = np.maximum(np.maximum(np.abs(x) - 33.2, -11 - z), 0)
    west = smoothstep(-33, -60, x) * smoothstep(-40, 20, z)                       # 해가 드는 서쪽은 골짜기로 열어 둔다
    far = np.maximum(out, np.maximum(z - 111, 0))
    roll = .5 * n2(x, z, 260, 4.2, 8)
    hill = (15 * smoothstep(6, 110, far) + 7 * smoothstep(90, 230, far)) * (1 + roll) * (1 - .88 * west) + .8 * smoothstep(1, 12, out) * (.6 + .3 * n2(x, z, 40, 3.6, 9))
    north = np.maximum(z - 111, 0)
    hill2 = np.where(north < 12, .52 * north, 6.24 + 9 * smoothstep(12, 120, north) * (1 + roll)) + .12 * n2(x, z, 8, 3.2, 11) * smoothstep(0, 5, north)
    bank = 4.2 * smoothstep(31.4, 34.4, np.abs(x)) * band(z, 91.5, 400, 1.2)
    return h + np.maximum(np.maximum(hill, hill2), bank) + .18 * n2(x, z, 20, 3.4, 12) * smoothstep(1, 8, far)


def grass_amount(x, z):
    g = .46 + .34 * n2(x, z, 16, 3.0, 20) + .16 * n2(x, z, 3.5, 2.4, 21)
    edge = np.minimum(np.minimum(32 - np.abs(x), z + 10), 40.)
    g += .55 * smoothstep(3.4, .3, edge) + .45 * smoothstep(90.5, 95, z) - .55 * band(x, -26, 27, 3) * band(z, 51, 88, 2)
    g -= .75 * band(x, -11.5, 7.6, .8) * band(z, -4, 27, 1.5)
    g += .35 * band(x, -31, -25.4, .6) * band(z, 10, 90, 2)
    road = np.maximum(band(x, -4.6, 4.6, .12) * band(z, 50, 90.5, .2), band(x, 8.4, 13.6, .12) * band(z, -9.8, 50.2, .2))
    build = np.maximum(band(x, 13.7, 26.3, .1) * band(z, 25.7, 46.3, .1), band(x, -24.2, -9.8, .3) * band(z, 35.8, 48.2, .3))
    path = np.exp(-((x - 1.6 * np.sin(z * .21)) / 1.5) ** 2) * smoothstep(88, 92, z) * (1 - smoothstep(112, 118, z))
    cr = sum(np.exp(-(np.hypot(x - a, z - b) / (r * 1.25)) ** 4) for a, b, r in CRATERS)
    g = np.where(np.maximum(np.maximum(np.abs(x) - 33, -11 - z), z - 111) > 0, .85 + .18 * n2(x, z, 20, 3, 22), g)
    return np.clip(smoothstep(.38, .74, g) * (1 - road) * (1 - build) * (1 - .92 * path) * (1 - np.clip(cr, 0, 1)) * (1 - .9 * ruts(x, z)), 0, 1), road


def control():
    w, h = 1024, 2048
    x, z = np.meshgrid(X0 + (np.arange(w) + .5) / w * (X1 - X0), Z0 + (np.arange(h) + .5) / h * (Z1 - Z0)); x, z = x.astype(np.float32), z.astype(np.float32)
    g, road = grass_amount(x, z)
    edge = .22 * n2(x, z, 2.5, 2.2, 25)                                        # 포장 가장자리가 부서진 모양
    dx = np.minimum(4.5 - np.abs(x), np.minimum(z - 50, 90.4 - z)); dx2 = np.minimum(np.minimum(x - 8.5, 13.5 - x), np.minimum(z + 9.8, 50.2 - z))
    asphalt = smoothstep(-.03, .10, np.maximum(dx, dx2) + edge - .12)
    H_ = height(x, z); low = blur(H_ * band(z, -11, 110, 1), 26) - H_
    wet = smoothstep(.012, .040, low + .010 * n2(x, z, 5, 2.6, 26)) * (np.abs(x) < 32) * (z < 108)
    wet = np.maximum(wet, ruts(x, z) * .85)
    for a, b, r in CRATERS: wet = np.maximum(wet, smoothstep(.62 * r, .40 * r, np.hypot(x - a, z - b)))
    puddle_road = smoothstep(1.35, 1.65, n2(x, z, 7, 2.8, 27)) * asphalt; wet = np.maximum(wet, puddle_road) * (1 - g * .8)
    roof = np.maximum(band(x, 13.2, 26.8, .2) * band(z, 25.2, 46.8, .2), band(x, -12, 8, .2) * band(z, -3.4, 3.4, .2)); wet *= 1 - roof
    scorch = sum(np.exp(-(np.hypot(x - a, z - b) / (r * 1.7)) ** 3) for a, b, r in CRATERS) + .8 * np.exp(-(np.maximum(np.maximum(np.abs(x + 17) - 7, np.abs(z - 42) - 6), 0) / 2.2) ** 2)
    save_png(os.path.join(OUT, "Textures", "Ground_Control.png"), np.stack([g, asphalt, np.clip(scorch, 0, 1)], -1), wet)
    small = np.stack([g, asphalt, wet], -1)[::4, ::4]; save_png(os.path.join(PREVIEW, "control.png"), small)


def axis(a, b, step, far, grow=1.16):
    v = list(np.arange(a, b + 1e-4, step)); s, lo, hi = step, a, b
    left, right = [], []
    while lo > a - far: s *= grow; s = min(s, 9); lo -= s; left.append(lo)
    s = step
    while hi < b + far: s *= grow; s = min(s, 9); hi += s; right.append(hi)
    return np.array(left[::-1] + v + right, np.float32)


def ground():
    xs, zs = axis(X0, X1, .5, 190), axis(Z0, Z1, .5, 190)
    gx, gz = np.meshgrid(xs, zs); y = height(gx, gz); n, m = len(xs), len(zs)
    V = np.stack([-gx, -gz, y], -1).reshape(-1, 3)
    inside = (gx[:-1, :-1] >= X0 - .01) & (gx[1:, 1:] <= X1 + .01) & (gz[:-1, :-1] >= Z0 - .01) & (gz[1:, 1:] <= Z1 + .01)
    j, i = np.mgrid[0:m - 1, 0:n - 1]; q = np.stack([j * n + i, (j + 1) * n + i, (j + 1) * n + i + 1, j * n + i + 1], -1)
    for name, sel in (("GroundInner", inside), ("GroundOuter", ~inside)):
        f = q[sel]; used, inv = np.unique(f, return_inverse=True); f = inv.reshape(f.shape); v = V[used]
        o = mesh_object(name, v, f.tolist(), slot("Ground"))
        if o.data.polygons[0].normal.z < 0: o.data.flip_normals()
        uv = np.stack([(-v[:, 0] - X0) / (X1 - X0), (-v[:, 1] - Z0) / (Z1 - Z0)], 1).astype(np.float32); idx = np.array([l.vertex_index for l in o.data.loops])
        o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", uv[idx].ravel()); o.data.shade_smooth()
        # 두 땅이 만나는 곳의 법선을 맞춘다
        e = .4; X, Z = -v[:, 0], -v[:, 1]
        nx = (height(X + e, Z) - height(X - e, Z)) / (2 * e); nz = (height(X, Z + e) - height(X, Z - e)) / (2 * e)
        N_ = np.stack([nx, nz, np.ones_like(nx)], 1); N_ /= np.linalg.norm(N_, axis=1, keepdims=True); o.data.normals_split_custom_set_from_vertices(N_.tolist())
        export(name, [o])


def at(x, z):
    return float(height(np.array([x], np.float32), np.array([z], np.float32))[0])


def scatter():
    trees = []
    def add(x, z, kinds, lo, hi):
        if any((x - t["x"]) ** 2 + (z - t["z"]) ** 2 < 3.0 for t in trees): return
        trees.append(dict(model=kinds[R.integers(0, len(kinds))], x=round(float(x), 2), y=round(at(x, z), 3), z=round(float(z), 2), yaw=round(float(R.uniform(0, 360)), 1), scale=round(float(R.uniform(lo, hi)), 2)))
    P, O = ("PineA", "PineB", "PineC"), ("OakA", "OakB", "PineB")
    for _ in range(60):                                                   # 북쪽 산길 안쪽
        x, z = R.uniform(-30, 30), R.uniform(94, 121)
        if abs(x - 1.6 * math.sin(z * .21)) > 3.4 and not (z < 98 and x < -23): add(x, z, P + O, .75, 1.15)
    for _ in range(420):                                                  # 담 바깥 숲
        s = R.random(); d = 3 + 75 * R.random() ** 1.4
        if s < .30:
            x, z = -33 - d, R.uniform(-30, 125)
            if 25 < z < 105 and R.random() < .72: continue                 # 해가 드는 틈
        elif s < .72: x, z = 33 + d, R.uniform(-30, 125)
        elif s < .84: x, z = R.uniform(-60, 60), -11 - d
        else: x, z = R.uniform(-60, 60), 121 + d * .9
        add(x, z, P + O if R.random() < .5 else P, .85, 1.35)
    with open(os.path.join(OUT, "Models", "scatter.json"), "w") as f: json.dump(dict(trees=trees), f)
    print("TREES", len(trees))
    # 풀과 돌은 12 m 칸마다 한 덩어리로 합친다
    n = 26000
    x, z = R.uniform(-33.4, 33.4, n).astype(np.float32), R.uniform(-11, 123, n).astype(np.float32)
    g, _ = grass_amount(x, z); keep = R.random(n) < g ** 1.5 * np.where(z > 90, .75, .62); x, z = x[keep], z[keep]; y = height(x, z)
    kinds = [grass_mesh(f"g{i}", 50 + i, 3, .42) for i in range(4)]
    chunks = {}
    for i in range(len(x)):
        chunks.setdefault((int((x[i] + 36) // 12), int((z[i] + 12) // 12)), []).append(i)
    data = []
    for k in kinds:
        me = k.data; co = np.array([v.co for v in me.vertices], np.float32); nm = np.array([c.vector for c in me.corner_normals], np.float32)
        data.append((co, [tuple(p.vertices) for p in me.polygons], np.array([l.uv for l in me.uv_layers[0].data], np.float32), nm))
    obs = []; total = 0
    for (cx, cz), ids in sorted(chunks.items()):
        V, F, UV, N_ = [], [], [], []; b = 0
        for i in ids:
            co, f, uv, nm = data[R.integers(0, 4)]; a = R.uniform(0, 6.28); s = R.uniform(.45, 1.15); c_, s_ = math.cos(a), math.sin(a); m = np.array([[c_, -s_, 0], [s_, c_, 0], [0, 0, 1]], np.float32)
            V.append(co @ m.T * s + np.array([-x[i], -z[i], y[i] - .01], np.float32)); F += [tuple(q + b for q in p) for p in f]; UV.append(uv); N_.append(nm @ m.T); b += len(co)
        o = mesh_object(f"GrassField_{cx}_{cz}", np.concatenate(V), F, slot("GrassCard")); o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.concatenate(UV).ravel())
        o.data.shade_smooth(); o.data.normals_split_custom_set(np.concatenate(N_).tolist()); obs.append(o); total += len(ids)
    print("GRASS", total, "chunks", len(obs))
    export("GrassField", obs)
    # 돌
    base = []
    for i in range(4):
        k = rock(f"s{i}", 30 + i, (.5, .42, .30)); m = k.modifiers.new("d", "DECIMATE"); m.ratio = .20; apply_mods(k); base.append((np.array([v.co for v in k.data.vertices], np.float32), [tuple(p.vertices) for p in k.data.polygons]))
    n = 2600; x, z = R.uniform(-32, 32, n).astype(np.float32), R.uniform(-9.5, 112, n).astype(np.float32); g, road = grass_amount(x, z)
    near = np.minimum(32 - np.abs(x), 5) / 5; ok = (R.random(n) < .30 + .5 * (1 - near)) & (road < .2); ok &= ~((np.abs(x - 20) < 6.4) & (np.abs(z - 36) < 10.5)); x, z = x[ok], z[ok]; y = height(x, z)
    V, F, b = [], [], 0
    for i in range(len(x)):
        co, f = base[R.integers(0, 4)]; s = .05 + .22 * R.random() ** 4; m = np.array(Matrix.Rotation(R.uniform(0, 6.28), 3, "Z") @ Matrix.Rotation(R.uniform(-.5, .5), 3, "X"), np.float32)
        V.append(co @ m.T * s + np.array([-x[i], -z[i], y[i] + s * .08], np.float32)); F += [tuple(q + b for q in p) for p in f]; b += len(co)
    from nature import box_uv
    o = mesh_object("Stones", np.concatenate(V), F, slot("Rock")); box_uv(o); smooth(o, 50, False); print("STONES", len(x)); export("Stones", [o])
    # 전봇대 사이 전선
    poles = [(30.6, z) for z in (-4., 22., 48., 74.)] ; P_ = []
    for (xa, za), (xb, zb) in zip(poles[:-1], poles[1:]):
        for dx, hh in ((-.85, 8.55), (-.35, 8.55), (.35, 8.55), (.85, 8.55), (-.5, 7.6), (.5, 7.6)):
            pts = [(-(xa + dx), -(za + (zb - za) * t), hh - 2.2 * t * (1 - t)) for t in np.linspace(0, 1, 14)]; P_.append(wire("w", pts, 7, slot("Dark"), 4))
    export("Wires", [join("Wires", P_)])


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    reset()
    for n in a: globals()[n]()
