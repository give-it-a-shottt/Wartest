"""전차 두 종류와 곡사포. 실제 차량의 상표, 부대 표시, 국기는 넣지 않는다.

좌표는 Unity 기준(x 오른쪽, y 위, z 앞), 단위 m. 차체, 포탑, 포신, 바퀴, 무한궤도를 따로 내보내 게임에서 움직인다.
칠과 흙먼지는 한 장의 텍스처에 굽는다. 궤도만 되풀이되는 무늬를 따로 쓴다.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from world import *


def polygon(pts, y0, y1, mat, bev=.012, top=1.0, shift=0.0, segs=2):
    """위에서 본 외곽선 (x, z)을 y0에서 y1까지 세운다. top은 윗면의 축소 비율."""
    a = [U(x, y0, z) for x, z in pts]; b = [U(x * top, y1, z * top + shift) for x, z in pts]; n = len(pts)
    f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    o = mesh_object("poly", a + b, f, slot(mat)); fix_normals(o); bevel(o, bev, segs); return o


def layers(sections, mat, bev=.012, segs=2):
    """높이마다 다른 외곽선: [(y, [(x, z)...]), ...]"""
    o = loft("layers", [[U(x, y, z) for x, z in pts] for y, pts in sections], slot(mat)); bevel(o, bev, segs, 25); return o


def drum(r, x0, x1, y, z, mat, seg=28, bev=.012):
    """x축 원통"""
    prof = [(0, x0), (r - bev, x0), (r, x0 + bev), (r, x1 - bev), (r - bev, x1), (0, x1)]
    v, f = [], []; m = len(prof)
    for rr, x in prof: v += [U(x, y + rr * math.cos(2 * math.pi * k / seg), z + rr * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
    for i in range(m - 1):
        for k in range(seg): f.append((i * seg + k, i * seg + (k + 1) % seg, (i + 1) * seg + (k + 1) % seg, (i + 1) * seg + k))
    o = mesh_object("drum", v, f, slot(mat)); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free(); return o


def barrel(prof, y, mat, seg=28, x=0.0):
    """z축 회전체. prof = [(z, 반지름)] m"""
    return lathe("barrel", [(z * 1000, r * 1000) for z, r in prof], slot(mat), seg, y * 1000, -x * 1000)


def bolts(points, r, mat, axis=(0, 1, 0), h=.012):
    out = []
    for p in points:
        a = Vector(p); b = a + Vector(axis) * h; out.append(rod("bolt", U(*a), U(*b), r * 1000, slot(mat), 6, 0))
    return out


def tarp(c, size, mat, seed):
    """둘둘 만 천막과 짐"""
    n, m = 22, 14; V = []; L, r = size
    for i in range(n + 1):
        t = i / n; x = (t - .5) * L; k = 1 - .10 * abs(math.sin(math.pi * t * 4)) ** 6
        for j in range(m):
            a = 2 * math.pi * j / m; q = r * k * (1 + .05 * math.sin(a * 3 + seed + t * 5)); V.append(U(c[0] + x, c[1] + q * math.cos(a) * .85, c[2] + q * math.sin(a)))
    F = [(i * m + j, i * m + (j + 1) % m, (i + 1) * m + (j + 1) % m, (i + 1) * m + j) for i in range(n) for j in range(m)] + [tuple(range(m)), tuple(range(n * m, (n + 1) * m))]
    o = mesh_object("tarp", V, F, slot(mat)); fix_normals(o); return o


def track_loop(rollers, thick, x0, x1, step=.055):
    """바퀴들을 감싸는 고리. rollers = [(z, y, 반지름)] 시계 방향. UV의 u는 너비, v는 길이(m)."""
    hull = []
    for z, y, r in rollers:
        for k in range(40): a = 2 * math.pi * k / 40; hull.append((z + r * math.cos(a), y + r * math.sin(a)))
    return hull


def track(path, thick, x0, x1, pitch):
    """path = 안쪽 고리의 점들 (z, y), 닫힌 고리. 판마다 무늬가 이어지도록 v = 길이 / pitch"""
    P = np.array(path); Q = np.vstack([P, P[:1]]); seg = np.linalg.norm(np.diff(Q, axis=0), axis=1); L = seg.sum(); count = round(L / pitch); n = count * 2
    s = np.concatenate([[0], np.cumsum(seg)]); t = np.linspace(0, L, n, endpoint=False); z = np.interp(t, s, Q[:, 0]); y = np.interp(t, s, Q[:, 1]); d = np.stack([np.roll(z, -1) - np.roll(z, 1), np.roll(y, -1) - np.roll(y, 1)], 1); d /= np.linalg.norm(d, axis=1, keepdims=True); out = np.stack([-d[:, 1], d[:, 0]], 1)
    c = P.mean(0);
    if np.mean((z - c[0]) * out[:, 0] + (y - c[1]) * out[:, 1]) < 0: out = -out
    V, F, UV = [], [], []; prof = [(x0, 0, 0), (x0, thick, .06), (x1, thick, .94), (x1, 0, 1), (x0, 0, 1.0)]
    for i in range(n):
        for x, o, _ in prof[:4]: V.append(U(x, y[i] + out[i, 1] * o, z[i] + out[i, 0] * o))
    faces = [(0, 1, 0., .05), (1, 2, .05, .95), (2, 3, .95, 1.), (3, 0, .95, .05)]
    for i in range(n):
        j = (i + 1) % n
        for a, b, ua, ub in faces:
            F.append((i * 4 + a, i * 4 + b, j * 4 + b, j * 4 + a)); va, vb = i / 2 / 4, (i + 1) / 2 / 4; UV += [(ua, va), (ub, va), (ub, vb), (ua, vb)]
    me = bpy.data.meshes.new("Track"); me.from_pydata([tuple(v) for v in V], [], F); ob = link(bpy.data.objects.new("Track", me)); me.materials.append(slot("track")); me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(UV, np.float32).ravel())
    bm = bmesh.new(); bm.from_mesh(me)
    for f in bm.faces:
        q = f.calc_center_median(); mid = Vector((q.x, -c[0], c[1])); side_ = Vector((-(x0 + x1) / 2, q.y, q.z)); i = f.index % 4
        want = {0: U(math.copysign(1, x0 - x1), 0, 0), 2: U(math.copysign(1, x1 - x0), 0, 0)}.get(i)
        if want is None: want = (q - mid) * (1 if i == 1 else -1); want.x = 0
        if f.normal.dot(want) < 0: f.normal_flip()
    bm.to_mesh(me); bm.free(); smooth(ob, 35, False); print("TRACK", round(L, 2), "m", count, "판"); return ob


def hull_path(rollers, sag=None):
    """바퀴 원들의 볼록 껍질: 궤도가 지나는 길"""
    pts = []
    for z, y, r in rollers:
        for k in range(48): a = 2 * math.pi * k / 48; pts.append((round(z + r * math.cos(a), 5), round(y + r * math.sin(a), 5)))
    pts = sorted(set(pts))
    def half(ps):
        h = []
        for p in ps:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (p[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (p[0] - h[-2][0]) <= 0: h.pop()
            h.append(p)
        return h
    lo, up = half(pts), half(pts[::-1]); ring = lo[:-1] + up[:-1]
    if sag:                 # 위쪽은 바퀴 위에 늘어진다
        fine = []
        for i in range(len(ring)):
            a, b = np.array(ring[i]), np.array(ring[(i + 1) % len(ring)]); m = max(1, int(np.linalg.norm(b - a) / .08))
            for k in range(m): fine.append(tuple(a + (b - a) * k / m))
        out = []
        for z, y in fine:
            if y > sag[0]:
                t = min((abs(z - q) for q in sag[1])); y -= sag[2] * min(1, t / .45) ** 1.5
            out.append((z, y))
        ring = out
    return ring


def road_wheel(r, wide, gap, holes, mat="paint"):
    """x축 바퀴. 가운데가 원점, 바깥쪽은 +x. 두 겹 사이로 궤도의 이가 지난다."""
    W = []
    for s in (-1, 1):
        a, b = (gap / 2, wide / 2) if s > 0 else (-wide / 2, -gap / 2); W.append(drum(r, a, b, 0, 0, "rubber", 36, .014)); W.append(drum(r * .84, a - .008 if s < 0 else a, b + .008 if s > 0 else b, 0, 0, mat, 32, .012))
    W.append(drum(r * .26, wide / 2 - .02, wide / 2 + .065, 0, 0, mat, 18, .02)); W.append(drum(r * .13, wide / 2 + .06, wide / 2 + .085, 0, 0, "steel", 10, .01))
    dish = []
    for k in range(holes):
        a = 2 * math.pi * k / holes; q = drum(r * .10, wide / 2 - .05, wide / 2 + .012, r * .55 * math.cos(a), r * .55 * math.sin(a), "dark", 12, .004); dish.append(q)
    for k in range(10):
        a = 2 * math.pi * (k + .5) / 10; dish.append(drum(.014, wide / 2 + .008, wide / 2 + .028, r * .36 * math.cos(a), r * .36 * math.sin(a), "steel", 6, .003))
    return join("Wheel", W + dish)


def sprocket(r, wide, teeth):
    W = [drum(r * .92, -wide / 2, -wide / 2 + .06, 0, 0, "steel", 26, .01), drum(r * .92, wide / 2 - .06, wide / 2, 0, 0, "steel", 26, .01), drum(r * .60, -wide / 2, wide / 2 + .05, 0, 0, "paint", 24, .015)]
    for k in range(teeth):
        a = 360 * k / teeth
        for s in (-1, 1): W.append(move(cube((0, r * .95, 0), (.05, r * .16, r * .16), "steel", .01), (s * (wide / 2 - .03), 0, 0), (a, 0, 0)))
    return join("Sprocket", W)


# ------------------------------------------------------------------ 아군 전차: 각진 포탑, 옆 치마, 바퀴 여섯 쌍
def ally():
    H = []; p, dk, st, rb, gl = "paint", "dark", "steel", "rubber", "glass"
    H.append(side([(-3.45, .56), (-3.62, .98), (3.62, 1.02), (3.40, .84), (2.72, .48), (-3.20, .46)], 1.12, p, .02))
    H.append(side([(-3.74, 1.06), (-3.78, 1.52), (-3.70, 1.60), (.98, 1.60), (2.30, 1.47), (3.72, 1.14), (3.76, 1.04), (3.66, .98), (-3.62, .98)], 1.76, p, .022))
    H.append(side([(3.30, 1.10), (3.60, 1.18), (3.82, 1.10), (3.80, .92), (3.50, .86)], 1.10, p, .02))
    for s in (-1, 1):
        # 옆 치마 일곱 장과 고무 자락, 앞뒤 흙받이
        for i in range(7): z = 2.98 - i * 1.0; H.append(cube((1.80 * s, 1.06, z), (.05, .56, .972), p, .012)); H.append(cube((1.795 * s, .70, z), (.022, .22, .95), rb, .006)); H += bolts([(1.825 * s, 1.27, z - .40), (1.825 * s, 1.27, z + .40), (1.825 * s, .88, z - .40), (1.825 * s, .88, z + .40)], .017, st, (s, 0, 0))
        H.append(side([(3.72, 1.10), (4.02, .98), (4.10, .78), (4.07, .78), (3.98, .95), (3.70, 1.05)], (1.12, 1.80) if s > 0 else (-1.80, -1.12), p, .008)); H.append(side([(-3.70, 1.10), (-3.95, 1.02), (-4.02, .62), (-3.99, .62), (-3.91, .99), (-3.70, 1.05)], (1.12, 1.80) if s > 0 else (-1.80, -1.12), rb, .006))
        # 전조등과 보호대, 견인 고리, 미등
        H.append(cube((1.22 * s, 1.30, 3.42), (.30, .17, .16), p, .02)); H.append(cube((1.15 * s, 1.31, 3.505), (.11, .10, .02), gl, .01)); H.append(cube((1.31 * s, 1.31, 3.505), (.08, .08, .02), "lamp", .01)); H.append(pipe([(1.02 * s, 1.18, 3.55), (1.02 * s, 1.44, 3.50), (1.42 * s, 1.44, 3.50), (1.42 * s, 1.18, 3.55)], .014, p))
        H.append(pipe([(.72 * s, .98, 3.72), (.72 * s, .94, 3.90), (.72 * s, .84, 3.90), (.72 * s, .80, 3.70)], .030, st)); H.append(pipe([(.80 * s, .90, -3.55), (.80 * s, .86, -3.74), (.80 * s, .76, -3.74), (.80 * s, .72, -3.55)], .030, st))
        H.append(cube((1.42 * s, 1.36, -3.80), (.34, .13, .06), p, .012)); H.append(cube((1.36 * s, 1.36, -3.835), (.10, .08, .02), "red", .01)); H.append(cube((1.50 * s, 1.36, -3.835), (.10, .08, .02), dk, .01))
        # 견인줄, 삽과 지렛대
        H.append(pipe([(1.58 * s, 1.62, 2.0), (1.60 * s, 1.63, 1.0), (1.60 * s, 1.63, -.6), (1.52 * s, 1.63, -1.3)], .017, st, 6))
    H.append(bar((-1.45, 1.635, .9), (-1.45, 1.635, -.7), .018, "wood")); H.append(cube((-1.45, 1.635, 1.08), (.20, .02, .34), st, .006)); H.append(bar((1.42, 1.635, -.2), (1.42, 1.635, -1.8), .014, st))
    # 조종수 뚜껑, 잠망경
    H.append(move(spin([(0, .06), (.27, .055), (.31, .03), (.32, 0)], p, 28), (-.52, 1.555, 1.72), (6, 0, 0)))
    for x in (-.74, -.52, -.30): H.append(cube((x, 1.62, 2.08), (.16, .10, .10), p, .012)); H.append(cube((x, 1.63, 2.135), (.12, .05, .01), gl, .004))
    # 기관실: 넓은 환기판과 살
    for x, w in ((-.95, 1.10), (.95, 1.10)):
        H.append(cube((x, 1.605, -2.55), (w, .035, 1.7), dk, .006))
        for i in range(17): H.append(cube((x, 1.625, -3.32 + i * .096), (w - .05, .03, .035), p, .005, (28, 0, 0)))
        H.append(cube((x, 1.62, -1.68), (w + .05, .03, .05), p, .006)); H.append(cube((x, 1.62, -3.42), (w + .05, .03, .05), p, .006))
    H.append(cube((0, 1.615, -2.5), (.70, .03, 1.9), p, .01)); H += bolts([(a * .30, 1.63, b) for a in (-1, 1) for b in (-3.3, -2.8, -2.3, -1.8)], .02, st)
    H.append(cube((0, 1.30, -3.79), (1.9, .34, .05), dk, .01));
    for i in range(8): H.append(cube((0, 1.17 + i * .04, -3.82), (1.86, .012, .05), p, .004, (-30, 0, 0)))
    H.append(cube((1.05, .98, -3.70), (.42, .30, .24), p, .03)); H.append(cube((-1.05, .98, -3.70), (.42, .30, .24), p, .03))
    hull = join("Hull", H)

    # ---- 포탑: 돌아가는 가운데가 원점(0, 1.62, .10)
    T = []; y0 = 1.64
    base = [(-.62, 1.62), (.62, 1.62), (1.30, .74), (1.48, -.30), (1.46, -1.30), (1.18, -2.45), (-1.18, -2.45), (-1.46, -1.30), (-1.48, -.30), (-1.30, .74)]
    def ring(k, dz, front): return [(x * k, z * k + dz + (front if z > 1 else 0)) for x, z in base]
    T.append(layers([(y0 + .02, ring(.90, 0, -.18)), (y0 + .13, ring(.99, 0, 0)), (y0 + .30, ring(1.0, 0, .04)), (y0 + .70, ring(.93, -.05, -.30)), (y0 + .76, ring(.86, -.07, -.42))], p, .018))
    T.append(drum(.02, 0, .01, y0, 0, dk)); T[-1].data.transform(Matrix.Scale(.01, 4))
    for s in (-1, 1):
        # 덧댄 앞 장갑판, 옆 상자, 연막탄 발사기, 고리
        T.append(polygon([(s * .60, 1.98), (s * 1.26, 1.12), (s * 1.34, .90), (s * .98, .98), (s * .52, 1.50)], y0 + .06, y0 + .66, p, .014, .97, -.06)); T.append(cube((1.50 * s, y0 + .40, -1.05), (.16, .40, 1.10), p, .02, (0, 0, 3 * s))); T.append(cube((1.42 * s, y0 + .40, -1.95), (.16, .38, .60), p, .02, (0, 10 * -s, 3 * s)))
        for a in range(2):
            for b in range(3): q = (1.36 * s, y0 + .40 + a * .13, .34 - b * .15); d = Vector((.80 * s, .42, .55)).normalized(); T.append(bar(q, tuple(Vector(q) + d * .20), .043, p, 12)); T.append(bar(tuple(Vector(q) + d * .195), tuple(Vector(q) + d * .205), .035, dk, 12))
        T.append(pipe([(1.05 * s, y0 + .74, .55), (1.05 * s, y0 + .81, .52), (1.05 * s, y0 + .81, .44), (1.05 * s, y0 + .73, .40)], .014, st, 6)); T.append(bar((1.06 * s, y0 + .72, -2.10), (1.10 * s, y0 + 3.1, -2.30), .007, dk, 6)); T.append(spin([(0, .10), (.03, .10), (.045, 0)], dk, 12)); move(T[-1], (1.06 * s, y0 + .70, -2.10))
    # 뒤쪽 짐칸: 쇠살과 말아 둔 천막
    for y in (.16, .36, .56): T.append(pipe([(-1.30, y0 + y, -2.32), (-1.24, y0 + y, -2.96), (1.24, y0 + y, -2.96), (1.30, y0 + y, -2.32)], .014, p, 6))
    for x in (-1.2, -.6, 0, .6, 1.2): T.append(bar((x, y0 + .12, -2.95), (x, y0 + .58, -2.95), .012, p, 6)); T.append(bar((x, y0 + .14, -2.42), (x, y0 + .14, -2.96), .012, p, 6))
    T.append(tarp((-.35, y0 + .32, -2.70), (1.55, .17), "canvas", 1)); T.append(cube((.85, y0 + .32, -2.70), (.60, .34, .36), "box", .02)); T.append(tarp((.10, y0 + .62, -2.70), (1.9, .11), "canvas", 4))
    # 전차장 뚜껑과 잠망경, 포수 조준경, 열상 조준경, 지붕 기관총
    T.append(move(spin([(0, .16), (.30, .15), (.36, .11), (.37, 0)], p, 32), (.52, y0 + .74, -.55)))
    for k in range(6): a = math.radians(-75 + k * 30); T.append(cube((.52 + .36 * math.sin(a), y0 + .82, -.55 + .36 * math.cos(a)), (.13, .11, .09), p, .012, (0, math.degrees(a), 0))); T.append(cube((.52 + .41 * math.sin(a), y0 + .83, -.55 + .41 * math.cos(a)), (.10, .06, .01), gl, .003, (0, math.degrees(a), 0)))
    T.append(move(spin([(0, .07), (.27, .06), (.32, .02), (.32, 0)], p, 28), (-.56, y0 + .74, -.62))); T.append(cube((.50, y0 + .90, .36), (.40, .30, .42), p, .03)); T.append(cube((.50, y0 + .91, .575), (.30, .18, .012), gl, .006)); T.append(cube((.50, y0 + 1.06, .40), (.44, .03, .50), p, .01))
    T.append(move(spin([(0, .40), (.10, .39), (.13, .35), (.14, .10), (.17, .04), (.17, 0)], p, 24), (.05, y0 + .74, -.30))); T.append(cube((.05, y0 + 1.02, -.165), (.16, .14, .02), gl, .006))
    T.append(bar((-.56, y0 + .78, -.28), (-.56, y0 + 1.02, -.28), .035, st, 10)); T.append(cube((-.56, y0 + 1.07, -.40), (.10, .14, .52), st, .012)); T.append(bar((-.56, y0 + 1.09, -.14), (-.56, y0 + 1.09, .72), .022, st, 12)); T.append(bar((-.56, y0 + 1.09, -.10), (-.56, y0 + 1.09, .26), .035, st, 12)); T.append(cube((-.76, y0 + 1.02, -.36), (.22, .18, .28), "box", .012)); T.append(cube((.0, y0 + .79, -1.55), (.9, .06, .62), p, .014)); T.append(move(spin([(0, .05), (.20, .045), (.23, 0)], p, 20), (.72, y0 + .74, -1.55)))
    turret = join("Turret", T)

    # ---- 포신: 받침이 원점(0, 1.98, 1.40)
    G = [polygon([(-.30, 1.28), (.30, 1.28), (.26, 2.02), (-.26, 2.02)], 1.76, 2.18, p, .03), barrel([(1.8, .20), (2.12, .20), (2.18, .13)], 1.98, p, 28)]
    z = 2.10
    for i, (L, r) in enumerate(((.95, .098), (.95, .096))): G.append(barrel([(z, r - .01), (z + .02, r), (z + L - .03, r), (z + L - .01, r - .01)], 1.98, p, 28)); z += L
    G.append(barrel([(z - .02, .09), (z + .02, .135), (z + .10, .142), (z + .62, .142), (z + .70, .135), (z + .74, .09)], 1.98, p, 32)); z += .72
    for L, r in ((.95, .092), (.95, .090)): G.append(barrel([(z, r - .01), (z + .02, r), (z + L - .03, r), (z + L - .01, r - .01)], 1.98, p, 28)); z += L
    G.append(barrel([(z - .03, .07), (z, .088), (z + .20, .088), (z + .21, .084), (z + .21, .061), (z - .5, .061)], 1.98, st, 28)); G.append(cube((0, 1.98 + .10, z + .10), (.07, .05, .12), p, .01)); G.append(barrel([(1.9, .04), (2.10, .04), (2.10, .02)], 2.02, dk, 12, .19))
    gun = join("Gun", G)

    # ---- 바퀴와 궤도
    wheel = road_wheel(.33, .56, .12, 0); spr = sprocket(.33, .56, 11); wheels = [(z_, .42) for z_ in (2.35, 1.42, .49, -.44, -1.37, -2.30)]; rollers = [(z_, .42, .335) for z_, _ in wheels] + [(3.18, .74, .30), (-3.12, .76, .31)]
    tr = track(hull_path(rollers, (.80, (2.0, .5, -1.0, -2.4), .035)), .055, 1.14, 1.74, .15)
    return dict(name="TankA", hull=hull, turret=turret, gun=gun, wheel=wheel, sprocket=spr, track=tr, pivots=dict(turret=(0, 1.62, .10), gun=(0, 1.98, 1.40), muzzle=(0, 1.98, z + .21)), wheels=[(1.44, .42, z_) for z_, _ in wheels], ends=[(1.44, .74, 3.18, "wheel"), (1.44, .76, -3.12, "sprocket")])


# ------------------------------------------------------------------ 적 전차: 둥근 포탑, 큰 바퀴 다섯 쌍, 뒤에 연료통
def foe():
    H = []; p, dk, st, rb, gl = "paint", "dark", "steel", "rubber", "glass"
    H.append(side([(-3.10, .55), (-3.25, 1.02), (3.05, 1.02), (3.18, .92), (2.62, .47), (-2.95, .46)], 1.02, p, .02)); H.append(side([(-3.22, .98), (-3.22, 1.32), (-3.05, 1.42), (1.92, 1.42), (3.14, .98), (3.18, .92), (3.05, .86)], 1.04, p, .022))
    for s in (-1, 1):
        r = (1.02, 1.66) if s > 0 else (-1.66, -1.02)
        H.append(side([(3.02, 1.10), (3.46, .98), (3.62, .72), (3.60, .71), (3.44, .95), (3.0, 1.07), (-3.0, 1.07), (-3.36, 1.0), (-3.46, .74), (-3.48, .74), (-3.38, 1.02), (-3.0, 1.10)], r, p, .006)); H.append(side([(3.05, 1.02), (3.40, .93), (3.38, .90), (3.05, .95)], (1.60, 1.66) if s > 0 else (-1.66, -1.60), p, .006))
        # 흙받이 위의 상자와 연료통
        for z, L, h in ((1.55, .95, .22), (.45, 1.05, .20), (-.75, 1.15, .22), (-2.0, 1.05, .20)): H.append(cube((1.36 * s, 1.10 + h / 2, z), (.52, h, L), p, .03)); H.append(cube((1.36 * s, 1.11 + h, z), (.46, .015, L - .1), p, .006)); H.append(cube((1.625 * s, 1.10 + h * .55, z - L * .25), (.03, .09, .05), st, .006)); H.append(cube((1.625 * s, 1.10 + h * .55, z + L * .25), (.03, .09, .05), st, .006))
        H.append(pipe([(.62 * s, .98, 2.95), (.62 * s, 1.02, 3.14), (.62 * s, .92, 3.20), (.62 * s, .86, 3.05)], .032, st)); H.append(pipe([(.62 * s, .78, -3.18), (.62 * s, .74, -3.36), (.62 * s, .64, -3.36), (.62 * s, .60, -3.14)], .032, st))
        # 얇은 고무 치마
        H.append(cube((1.665 * s, .90, .75), (.018, .34, 3.4), rb, .005)); H.append(cube((1.665 * s, .92, -2.0), (.018, .28, 1.9), rb, .005)); H.append(cube((1.40 * s, 1.18, -3.34), (.10, .08, .05), "red", .01))
        # 뒤에 매단 연료통
        H.append(drum(.27, .10 * s if s > 0 else -1.02, 1.02 if s > 0 else -.10, 1.44, -3.52, p, 26, .025))
        for x in (.28, .56, .84): H.append(drum(.278, x * s - .02, x * s + .02, 1.44, -3.52, st, 26, .004))
        H.append(bar((.56 * s, 1.18, -3.18), (.56 * s, 1.20, -3.62), .025, st)); H.append(pipe([(.30 * s, 1.05, 3.02), (.34 * s, 1.30, 2.70)], .016, st, 6))
    # 앞의 흙막이판, 전조등, 예비 궤도판, 통나무
    H.append(cube((0, 1.27, 2.42), (1.9, .16, .025), p, .008, (-62, 0, 0)))
    for x, m in ((-.62, "lamp"), (.62, gl)): H.append(move(spin([(0, .05), (.07, .045), (.085, 0), (.075, -.10), (0, -.11)], p, 20), (x, 1.36, 2.36), (90, 0, 0))); H.append(move(spin([(0, .062), (.05, .058), (.068, .048)], m, 18), (x, 1.36, 2.36), (90, 0, 0))); H.append(pipe([(x - .13, 1.24, 2.40), (x - .13, 1.46, 2.42), (x + .13, 1.46, 2.42), (x + .13, 1.24, 2.40)], .010, st, 6))
    for x in (-.40, -.13, .14, .41): H.append(cube((x, .84, 3.02), (.22, .05, .36), "trackmetal", .012, (36, 0, 0))); H.append(cube((x, .87, 3.05), (.07, .06, .10), "trackmetal", .012, (36, 0, 0)))
    H.append(bar((-.95, .98, -3.32), (.95, .98, -3.32), .11, "wood", 14)); H.append(move(spin([(0, .05), (.26, .045), (.30, .02), (.30, 0)], p, 26), (-.42, 1.42, 1.42)))
    for x in (-.55, -.29): H.append(cube((x, 1.47, 1.78), (.15, .09, .09), p, .01)); H.append(cube((x, 1.48, 1.83), (.11, .045, .01), gl, .003))
    # 기관실 덮개
    H.append(cube((0, 1.425, -2.25), (1.9, .03, 1.5), p, .008))
    for i in range(13): H.append(cube((.0, 1.45, -2.86 + i * .062), (1.5, .022, .026), dk if i % 2 else p, .004, (24, 0, 0)))
    H += bolts([(a * .88, 1.44, b) for a in (-1, 1) for b in (-2.9, -2.45, -2.0, -1.6)], .018, st); H.append(cube((1.70, 1.28, -1.2), (.10, .16, .55), dk, .02))
    H.append(pipe([(-1.0, 1.44, -1.4), (-.98, 1.45, -.2), (-1.0, 1.45, .8)], .016, st, 6))
    hull = join("Hull", H)

    # ---- 포탑: 가운데 (0, 1.42, .18)
    T = []; y0, zc = 1.42, .18; n = 40; secs = []
    for h, k in ((0, .97), (.05, 1.0), (.18, 1.01), (.32, .97), (.46, .88), (.58, .73), (.66, .52), (.70, .28), (.715, .02)):
        row = []
        for i in range(n):
            a = 2 * math.pi * i / n; c, s_ = math.cos(a), math.sin(a); rx, rz = 1.16, (1.30 if c > 0 else 1.24); flat = 1 - .10 * max(0, c) ** 6; row.append((s_ * rx * k, zc + c * rz * k * flat))
        secs.append((y0 + .01 + h, row))
    T.append(layers(secs, p, .004, 1)); T.append(drum(1.0, -.001, 0, 0, 0, dk, 8)); T[-1].data.transform(Matrix.Scale(.01, 4)); T[-1].data.transform(Matrix.Translation(U(0, y0 + .1, zc)))
    # 앞쪽 반응 장갑 벽돌
    for row_, (h, k, w) in enumerate(((.17, 1.05, .27), (.42, .97, .25))):
        for i in range(9):
            a = math.radians(-78 + i * 19.5)
            if abs(a) < math.radians(13): continue
            T.append(cube((math.sin(a) * 1.20 * k, y0 + h, zc + math.cos(a) * 1.33 * k), (w, .22, .10), p, .014, (-14 - 16 * row_, math.degrees(a), 0))); q = Vector((math.sin(a) * 1.255 * k, y0 + h, zc + math.cos(a) * 1.385 * k)); T += bolts([tuple(q + Vector((math.cos(a) * w * .36 * e, 0, -math.sin(a) * w * .36 * e))) for e in (-1, 1)], .014, st, (math.sin(a), .2, math.cos(a)), .02)
    # 손잡이 쇠막대, 뚜껑, 잠망경, 탐조등, 대공 기관총
    for s in (-1, 1): T.append(pipe([(1.14 * s, y0 + .36, .10), (1.24 * s, y0 + .40, .05), (1.20 * s, y0 + .42, -.50), (1.0 * s, y0 + .42, -.95), (.90 * s, y0 + .38, -.92)], .015, st, 6))
    T.append(move(spin([(0, .15), (.24, .14), (.31, .09), (.33, 0)], p, 28), (-.42, y0 + .56, -.10))); T.append(move(spin([(0, .12), (.26, .11), (.30, 0)], p, 28), (.44, y0 + .55, -.18)))
    for x, z in ((-.42, .22), (-.68, .02), (.44, .14)): T.append(cube((x, y0 + .69, z), (.15, .10, .08), p, .01)); T.append(cube((x, y0 + .70, z + .045), (.11, .05, .008), gl, .003))
    T.append(bar((-.42, y0 + .70, .28), (-.42, y0 + .80, .42), .03, p)); T.append(move(spin([(0, .05), (.10, .045), (.12, 0), (.10, -.12), (0, -.13)], p, 20), (-.42, y0 + .84, .46), (90, 0, 0))); T.append(move(spin([(0, .056), (.09, .052)], gl, 18), (-.42, y0 + .84, .465), (90, 0, 0)))
    T.append(bar((.44, y0 + .66, .16), (.44, y0 + .92, .16), .032, st, 10)); T.append(cube((.44, y0 + .97, .02), (.11, .15, .50), st, .012)); T.append(bar((.44, y0 + .99, .26), (.44, y0 + .99, 1.18), .021, st, 12)); T.append(barrel([(1.14, .032), (1.26, .032), (1.26, .018)], y0 + .99, st, 12, .44)); T.append(cube((.62, y0 + .93, .05), (.20, .17, .26), "box", .012))
    T.append(bar((.55, y0 + .62, -.70), (.62, y0 + 2.9, -.86), .007, dk, 6)); T.append(tarp((0, y0 + .34, -1.20), (1.35, .14), "canvas", 2)); T.append(drum(.115, -1.02, -.62, y0 + .30, -1.02, p, 16)); T.append(drum(.115, .62, 1.02, y0 + .30, -1.02, p, 16))
    for x in (-.52, .52): T.append(bar((x, y0 + .20, -1.10), (x, y0 + .52, -1.24), .012, st, 6))
    turret = join("Turret", T)

    # ---- 포신: 받침 (0, 1.72, 1.28)
    G = [layers([(1.54, [(-.22, 1.16), (.22, 1.16), (.19, 1.58), (-.19, 1.58)]), (1.90, [(-.22, 1.10), (.22, 1.10), (.17, 1.52), (-.17, 1.52)])], p, .03)]; y = 1.72
    G.append(barrel([(1.4, .16), (1.64, .155), (1.70, .11), (1.74, .092), (3.9, .082), (3.92, .098), (3.96, .132), (4.04, .138), (4.46, .138), (4.54, .130), (4.58, .092), (4.60, .080), (5.62, .074), (5.64, .080), (5.72, .080), (5.72, .056), (5.2, .056)], y, p, 28)); G.append(barrel([(1.5, .035), (1.66, .035), (1.66, .02)], 1.74, dk, 12, -.17)); G.append(barrel([(1.55, .10), (1.62, .115), (1.76, .115), (1.77, .10)], 1.80, p, 20, .34)); G.append(bar((.18, 1.76, 1.5), (.34, 1.80, 1.62), .03, p)); G.append(barrel([(1.765, .098), (1.775, .09)], 1.80, gl, 20, .34))
    gun = join("Gun", G)
    wheel = road_wheel(.40, .52, .10, 5); spr = sprocket(.29, .52, 13); zs = (2.18, 1.30, .38, -.62, -1.62); rollers = [(z, .46, .405) for z in zs] + [(2.92, .70, .24), (-2.56, .70, .27)]
    tr = track(hull_path(rollers, (.80, zs, .05)), .05, 1.06, 1.60, .14)
    return dict(name="TankB", hull=hull, turret=turret, gun=gun, wheel=wheel, sprocket=spr, track=tr, pivots=dict(turret=(0, 1.42, .18), gun=(0, 1.72, 1.28), muzzle=(0, 1.72, 5.72)), wheels=[(1.33, .46, z) for z in zs], ends=[(1.33, .70, 2.92, "wheel"), (1.33, .70, -2.56, "sprocket")])


# ------------------------------------------------------------------ 곡사포: 두 갈래 다리, 방패, 긴 포신
def howitzer():
    p, dk, st, rb = "paint", "dark", "steel", "rubber"; H = []
    H.append(cube((0, .72, 0), (1.5, .26, .52), p, .03)); H.append(move(spin([(0, .22), (.42, .22), (.50, .16), (.52, 0)], p, 28), (0, .84, 0)))
    for s in (-1, 1):
        H.append(cube((.98 * s, .60, 0), (.36, .16, .22), p, .02)); W = [drum(.55, -.15, .15, 0, 0, rb, 40, .05), drum(.32, -.155, .158, 0, 0, p, 28, .02), drum(.12, .12, .20, 0, 0, st, 14, .02)]
        for k in range(8): a = k * math.pi / 4; W.append(drum(.022, .15, .175, .20 * math.cos(a), .20 * math.sin(a), st, 6, .004))
        w = join("w", W); H.append(move(w, (1.24 * s, .55, 0), (0, 0 if s > 0 else 180, 0)))
        # 벌린 다리와 발톱
        a, b = Vector((.36 * s, .62, -.2)), Vector((1.75 * s, .22, -5.4)); d = (b - a).normalized(); yaw = math.degrees(math.atan2(d.x, d.z)); pitch = -math.degrees(math.asin(d.y)); H.append(cube(tuple((a + b) / 2), (.20, .24, (b - a).length), p, .02, (pitch, yaw, 0))); H.append(cube(tuple(b + Vector((0, -.08, -.1))), (.62, .52, .05), p, .012, (-24, yaw, 0))); H.append(cube(tuple(a.lerp(b, .55) + Vector((0, .16, 0))), (.10, .06, 1.6), "wood", .012, (pitch, yaw, 0))); H.append(pipe([tuple(a.lerp(b, .9) + Vector((.12, .05, 0))), tuple(a.lerp(b, .9) + Vector((.24, .18, 0))), tuple(a.lerp(b, .96) + Vector((.12, .05, 0)))], .016, st, 6))
        # 방패
        H.append(polygon([(s * .30, .02), (s * 1.02, -.14), (s * 1.02, -.17), (s * .30, -.01)], .78, 1.86, p, .006, 1.0, -.16)); H += bolts([(s * x, y_, .035 - (x - .3) * .22 - (y_ - .78) * .15) for x in (.36, .66, .96) for y_ in (.86, 1.30, 1.74)], .016, st, (0, 0, 1))
        H.append(cube((.34 * s, 1.18, -.30), (.09, .62, .80), p, .03)); H.append(drum(.16, .38 * s if s > 0 else -.46, .46 if s > 0 else -.38, 1.20, -.62, st, 18, .01))
    H.append(cube((.56, 1.32, -.55), (.14, .20, .16), dk, .02)); H.append(pipe([(-.52, 1.12, -.70), (-.62, 1.12, -.70), (-.62, 1.26, -.70)], .014, st, 6))
    hull = join("Hull", H); y = 1.42
    G = [cube((0, y, -.55), (.46, .44, .62), st, .03), barrel([(-.3, .19), (.55, .19), (.60, .15), (.62, .135), (2.2, .115), (4.6, .100), (4.62, .125), (4.70, .13), (4.78, .10), (4.84, .13), (4.96, .13), (5.04, .10), (5.10, .13), (5.20, .13), (5.24, .10), (5.24, .078), (4.5, .078)], y, p, 28)]
    for dx, dy in ((-.13, .23), (.13, .23), (0, -.24)): G.append(barrel([(-.42, .06), (-.40, .072), (1.55, .072), (1.58, .05)], y + dy, p if dy > 0 else st, 18, dx))
    for z in (.1, .85, 1.45): G.append(cube((0, y, z), (.42, .60, .08), p, .02))
    G.append(cube((0, y - .30, -.10), (.34, .14, 1.9), p, .02)); G.append(bar((.26, y + .06, -.75), (.42, y + .18, -.86), .018, st)); gun = join("Gun", G)
    # 한 대로 합쳐서 굽기 위해 없는 부품은 비운다
    return dict(name="Howitzer", hull=hull, gun=gun, pivots=dict(gun=(0, 1.42, .0), muzzle=(0, 1.42, 5.24)), wheels=[], ends=[])


# ------------------------------------------------------------------ 칠과 때
CAMO = {"TankA": ((.060, .068, .034), (.092, .060, .034), (.018, .018, .017), (.150, .130, .085)), "TankB": ((.047, .062, .036),) * 4, "Howitzer": ((.058, .066, .036), (.085, .058, .034), (.020, .020, .018), (.058, .066, .036))}


def compose(name, ob, size):
    P = bake(ob, size, "position"); ids = np.rint(bake(ob, size, "id")[..., 0] * 64).astype(int); ao = bake(ob, size // 2, "ao", 24, distance=.45)[..., 0].repeat(2, 0).repeat(2, 1); N = bake(ob, size // 2, "objnormal")[..., :3].repeat(2, 0).repeat(2, 1) * 2 - 1
    e = bake(ob, size, "edge", 8, radius=.007); edge = np.clip((1 - e[..., 0]) * 5, 0, 1) * smoothstep(.49, .53, e[..., 1])
    big, mid, fine, grain = noise3(P, 1.9, 3.4, 11), noise3(P, .55, 3.0, 12), noise3(P, .12, 2.6, 13), noise3(P, .035, 1.4, 14); y = P[..., 2]; up = N[..., 2]
    # 줄줄 흐른 물때: 세로로 긴 잡음
    streak = noise3(P * np.array((1, 1, .10), np.float32), .16, 2.4, 15) * (1 - np.abs(up))
    a, b, c, d = (np.array(k, np.float32) for k in CAMO[name]); warp = P + .20 * np.stack([noise3(P, 1.1, 4.8, 16), noise3(P, 1.1, 4.8, 17), noise3(P, 1.1, 4.8, 18)], -1)
    m1 = smoothstep(.42, .47, noise3(warp, 3.1, 5.0, 21)); m2 = smoothstep(.95, 1.0, noise3(warp, 2.5, 4.8, 22)); m3 = smoothstep(1.12, 1.17, noise3(warp, 2.2, 4.6, 23)); paint = mix(mix(mix(a, b, m1), c, m2), d, m3)
    col = paint * (1 + .10 * mid + .07 * fine + .03 * grain)[..., None]; col = mix(col, col * 1.28 + .010, smoothstep(-.2, 1.0, up) * .55); met = np.zeros_like(y); rou = .62 + .05 * mid + .04 * fine; h = .10 * grain
    # 모서리의 벗겨진 칠과 긁힌 자국, 녹
    chip = smoothstep(.40, .75, edge * (1 + .55 * fine + .45 * mid)) * smoothstep(.3, .7, ao); chip = np.maximum(chip, smoothstep(2.05, 2.35, fine * .8 + mid * .5 + edge) * .8); steel = np.array((.10, .092, .084), np.float32) * (1 + .2 * grain)[..., None]; rust = np.array((.105, .046, .022), np.float32) * (1 + .3 * fine)[..., None]
    col = mix(col, steel, chip * .85); met = chip * .65; rou = mix(rou, .45, chip); h -= chip * .35; run = smoothstep(.9, 2.2, streak + .4 * mid) * .5; col = mix(col, rust, run * .55); col = mix(col, col * .55, smoothstep(.5, 1.9, -streak + .3 * mid) * .35)
    def part_(n, base, r, m=0.0, v=.12):
        k = ids == slot_id(n)
        if k.any(): q = np.array(base, np.float32) * (1 + v * mid + v * .6 * fine)[..., None]; col[k] = q[k]; rou[k] = (r + .05 * fine + .03 * grain)[k]; met[k] = m; h[k] = (.15 * grain)[k]
    for n in ("dark", "steel", "rubber", "glass", "lamp", "red", "wood", "canvas", "box", "trackmetal", "paint", "track"): slot(n)
    part_("dark", (.012, .012, .012), .78); part_("steel", (.060, .057, .054), .46, .75); part_("rubber", (.018, .0175, .017), .86); part_("glass", (.010, .020, .024), .10); part_("lamp", (.42, .40, .34), .18, .3); part_("red", (.22, .012, .010), .25); part_("trackmetal", (.075, .062, .052), .55, .7)
    k = ids == slot_id("wood"); g = noise3(P * np.array((6, 6, .8), np.float32), .12, 3, 31); q = mix(np.array((.16, .098, .052)), np.array((.075, .044, .024)), smoothstep(-.6, 1.2, g)); col[k] = q[k]; rou[k] = .8; met[k] = 0
    k = ids == slot_id("canvas"); q = np.array((.105, .098, .062), np.float32) * (1 + .18 * mid + .12 * fine)[..., None]; col[k] = q[k]; rou[k] = .92; met[k] = 0; h[k] = (.5 * fine)[k]; k = ids == slot_id("box"); q = np.array((.048, .056, .030), np.float32) * (1 + .15 * mid)[..., None]; col[k] = q[k]; rou[k] = .7; met[k] = 0
    # 아래로 갈수록 두꺼운 흙먼지, 틈의 흙, 윗면의 먼지
    mud = np.array((.135, .098, .062), np.float32) * (1 + .16 * mid + .12 * fine)[..., None]; low = smoothstep(1.25, .35, y + .16 * mid + .06 * fine); dirt = np.clip(low * .90 + smoothstep(.80, .30, ao) * .50 + smoothstep(.55, .95, up) * smoothstep(-.4, 1.6, mid + .4 * fine) * .24, 0, 1); splat = smoothstep(1.2, 1.7, fine + .4 * mid) * smoothstep(1.9, .6, y) * .8; dirt = np.maximum(dirt, splat)
    col = mix(col, mud, dirt * .72); rou = mix(rou, .93, dirt * .85); met = met * (1 - dirt * .85); h += dirt * .35 * (.5 + .5 * fine)
    save_set(name, col, np.clip(met, 0, 1), np.clip(rou, .08, .97), .30 + .70 * ao, normal_from_height(blur(h, .7), .8, wrap=False))


def track_texture(size=512):
    """궤도판 네 장이 되풀이되는 무늬. u = 너비, v = 길이"""
    v, u = np.mgrid[0:size, 0:size].astype(np.float32) / size; k = (v * 4) % 1; h = np.zeros((size, size), np.float32)
    plate = smoothstep(.04, .10, k) * smoothstep(.96, .90, k); h += plate * .5
    for a, b in ((.08, .30), (.34, .47), (.53, .66), (.70, .92)): pad = smoothstep(a, a + .015, u) * smoothstep(b, b - .015, u) * smoothstep(.22, .28, k) * smoothstep(.80, .74, k); h += pad * .5
    horn = smoothstep(.485, .492, u) * smoothstep(.515, .508, u) * smoothstep(.3, .36, k) * smoothstep(.7, .64, k); h += horn * .3; pin = smoothstep(.06, 0, np.abs(k - .0)) + smoothstep(.94, 1, k); n1, n2 = noise2(size, size, 2.6, 3), noise2(size, size, 1.6, 4); q = blur(h, 1.2)
    top = smoothstep(.75, 1.0, q); rub = top; col = mix(np.array((.060, .050, .042), np.float32) * (1 + .2 * n1)[..., None], np.array((.052, .047, .043)) * (1 + .1 * n2)[..., None], rub * .8); mud = smoothstep(.55, .15, q) * .8 + smoothstep(1.1, 2.0, n1) * .4; mud = np.clip(mud, 0, 1); col = mix(col, np.array((.088, .066, .044)) * (1 + .15 * n1)[..., None], mud * .85)
    save_set("Track", col, np.clip(rub * .3 * (1 - mud), 0, 1), np.clip(mix(np.full_like(k, .78), .58, rub) + .2 * mud, 0, 1), .35 + .65 * smoothstep(.0, .7, q), normal_from_height(q * 7 + .3 * n2, 1.0))


def assemble(m, size):
    """부품들을 한 장에 굽고 따로 나눠 내보낸다. 부품의 원점은 돌아가는 축에 둔다."""
    keys = [k for k in ("hull", "turret", "gun", "wheel", "sprocket") if k in m]; counts, marks = [], []
    for k in keys:
        smooth(m[k], 36)
        if k in ("wheel", "sprocket"): m[k].data.transform(Matrix.Translation(U(9 if k == "wheel" else 11, .45, 0)))      # 굽는 동안 멀리 둔다
        counts.append(len(m[k].data.polygons)); marks.append(k)
    tr = m.get("track"); whole = join("Whole", [m[k] for k in keys]); print("TRIS", m["name"], dict(zip(marks, counts)), tris(whole)); unwrap(whole, 60, .0012); compose(m["name"], whole, size); mat = preview_material(m["name"]); use_material(whole, mat); start = 0; parts = {}
    for k, n in zip(marks, counts):
        bm = bmesh.new(); bm.from_mesh(whole.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if not start <= f.index < start + n], context="FACES"); me = bpy.data.meshes.new(k); bm.to_mesh(me); bm.free(); me.materials.append(mat); o = link(bpy.data.objects.new(k.capitalize(), me)); start += n
        at = {"turret": m["pivots"].get("turret"), "gun": m["pivots"].get("gun"), "wheel": (9, .45, 0), "sprocket": (11, .45, 0)}.get(k)
        smooth(o, 36)
        if at: o.data.transform(Matrix.Translation(-U(*at))); o.location = U(*at) if k in ("turret", "gun") else (0, 0, 0)
        parts[k] = o
    bpy.data.objects.remove(whole); return parts, tr, mat


def finish(m, size):
    parts, tr, mat = assemble(m, size); name = m["name"]; out = []
    if tr is not None:
        track_texture(); tm = preview_material("Track"); use_material(tr, tm); tr.name = "TrackR"; left = link(bpy.data.objects.new("TrackL", tr.data.copy())); left.data.transform(Matrix.Scale(-1, 4, (1, 0, 0))); left.data.flip_normals(); out += [tr, left]
    # 멀리서 보는 모양: 바퀴와 궤도까지 한 덩어리로 줄인다
    shown = []
    for s in (-1, 1):
        for x, y, z in m["wheels"]: o = link(bpy.data.objects.new("wv", parts["wheel"].data.copy())); o.data.transform(Matrix.Translation(U(x * s, y, z)) @ (Matrix.Rotation(math.pi, 4, "Z") if s < 0 else Matrix())); shown.append(o)
        for x, y, z, kind in m["ends"]: o = link(bpy.data.objects.new("wv", parts[kind].data.copy())); o.data.transform(Matrix.Translation(U(x * s, y, z)) @ (Matrix.Rotation(math.pi, 4, "Z") if s < 0 else Matrix()) @ Matrix.Scale(.72 if kind == "wheel" else 1, 4)); shown.append(o)
    names = {}
    for k in ("hull", "turret", "gun"):
        if k not in parts: continue
        o = parts[k]; far = link(bpy.data.objects.new(o.name + "_Far", o.data.copy())); far.location = o.location
        if k == "hull" and shown: ex = [link(bpy.data.objects.new("x", w.data.copy())) for w in shown]; far = join(o.name + "_Far", [far] + ex)
        d = far.modifiers.new("d", "DECIMATE"); d.ratio = {"hull": .13, "turret": .16, "gun": .30}[k]; apply_mods(far); names[k] = far; out += [o, far]; far.hide_render = True
    for k in ("wheel", "sprocket"):
        if k in parts: out.append(parts[k]); parts[k].hide_render = True
    for n, at in m["pivots"].items(): em = link(bpy.data.objects.new("At_" + n, None)); em.location = U(*at); out.append(em)
    for i, (x, y, z) in enumerate(m["wheels"]): em = link(bpy.data.objects.new(f"At_wheel{i}", None)); em.location = U(x, y, z); out.append(em)
    for i, (x, y, z, kind) in enumerate(m["ends"]): em = link(bpy.data.objects.new(f"At_{kind}End", None)); em.location = U(x, y, z); out.append(em)
    export(name, out)
    L = 8.2
    for nm, eye in (("a", (L * .75, 3.4, L * .95)), ("b", (-L * .95, 2.2, -L * .62)), ("c", (L * 1.05, 1.5, .6))): show(f"v_{name}_{nm}", eye, (0, 1.05, .5), 40, size=(1200, 700), samples=24, sun=(52, 0, 150), sky=.7)


def show(name, eye, target_, lens=35, **k): render(name, tuple(U(*eye)), tuple(U(*target_)), lens, **k)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; size = int(os.environ.get("ART_SIZE", "2048"))
    for n in a:
        reset(); m = {"ally": ally, "foe": foe, "howitzer": howitzer}[n]()
        if os.environ.get("CLAY"):
            c = clay()
            for k in ("hull", "turret", "gun", "track"):
                if k in m: smooth(m[k], 36); use_material(m[k], c)
            for s in (-1, 1):
                for x, y, z in m["wheels"]: o = link(bpy.data.objects.new("wv", m["wheel"].data.copy())); use_material(o, c); o.data.transform(Matrix.Translation(U(x * s, y, z)) @ (Matrix.Rotation(math.pi, 4, "Z") if s < 0 else Matrix()))
            for k in ("wheel", "sprocket"):
                if k in m: m[k].hide_render = True
            print("TRIS", {k: tris(m[k]) for k in ("hull", "turret", "gun", "wheel", "sprocket", "track") if k in m}); L = 8.2
            for nm, eye in (("a", (L * .75, 3.4, L * .95)), ("b", (-L * .95, 2.6, -L * .62))): show(f"clay_{n}_{nm}", eye, (0, 1.05, .5), 40, size=(1000, 600), samples=16, sun=(52, 0, 150), sky=.7)
        else: finish(m, size)
