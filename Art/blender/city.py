"""city.py [sedan suv van bus apc] : 신도시에 버려진 차들과 적 장갑차. 실제 차의 모양과 상표를 따라 하지 않는다.

좌표는 Unity 기준(x 오른쪽, y 위, z 앞), 단위 m. 승용차는 단면을 이어 만든 매끈한 껍데기 위에 유리, 문틈, 등을 얇게 덧댄다.
칠한 곳의 재질 이름은 CarPaint이고, 게임에서 차마다 다른 색(또는 불탄 재질)으로 바꾼다. 장갑차는 전차와 같은 방법으로 한 장에 굽는다.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import vehicles as V_
from vehicles import *
V_.CAMO["Apc"] = ((.052, .066, .040), (.052, .066, .040), (.030, .036, .024), (.094, .086, .056))
def ip(x, t): return float(np.interp(x, [a for a, _ in t], [b for _, b in t]))
def smoothed(pts, n=6):
    """(z, 값) 꺾은선을 부드럽게: 좁은 창으로 평균한 함수를 돌려준다"""
    p = sorted(pts); zs = np.linspace(p[0][0], p[-1][0], 400); v = np.interp(zs, *zip(*p)); k = 19; w = np.hanning(k + 2)[1:-1]; w /= w.sum(); v = np.convolve(np.pad(v, k // 2, "edge"), w, "valid"); return lambda z: float(np.interp(z, zs, v))


class Shell:
    """x가 좌우 대칭인 껍데기. half(z, v) = (x, y), v는 0(아래)에서 1(가운데 위)"""
    def __init__(s, half): s.half = half
    def at(s, z, v, off=0., sgn=1):
        x, y = s.half(z, v); e = 1e-3; xa, ya = s.half(z, min(v + e, 1)); xb, yb = s.half(z, max(v - e, 0)); xc, yc = s.half(z + e, v); xd, yd = s.half(z - e, v)
        n = np.cross((xc - xd, yc - yd, 2 * e), (xa - xb, ya - yb, 0)); l = np.linalg.norm(n); n = n / l if l > 1e-9 else np.array((0, 1, 0)); n = -n if n[0] * x + n[1] * (y - .7) < 0 else n; return ((x + n[0] * off) * sgn, y + n[1] * off, z + n[2] * off)
    def solid(s, zs, m, mat):
        sec = []
        for z in zs: r = [s.half(z, k / m) for k in range(m + 1)]; sec.append([U(x, y, z) for x, y in r] + [U(-x, y, z) for x, y in r[::-1][1:]])
        n = len(sec[0]); f = [(i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k) for i in range(len(sec) - 1) for k in range(n - 1)] + [(i * n + n - 1, i * n, (i + 1) * n, (i + 1) * n + n - 1) for i in range(len(sec) - 1)] + [tuple(range(n)), tuple(range((len(sec) - 1) * n, len(sec) * n))]
        o = mesh_object("shell", [p for q in sec for p in q], f, slot(mat)); fix_normals(o); box_uv(o); return o
    def patch(s, fz, v0, v1, mat, off=.004, n=10, m=5, both=True):
        """껍데기 위에 덧댄 판. fz(t) = 그 높이 v에서 앞뒤 끝 (z0, z1)"""
        out = []
        for g in ((1, -1) if both else (1,)):
            P = []
            for j in range(m + 1):
                v = v0 + (v1 - v0) * j / m; a, b = fz(v) if callable(fz) else fz; P += [U(*s.at(a + (b - a) * i / n, v, off, g)) for i in range(n + 1)]
            f = [(j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i) for j in range(m) for i in range(n)]; o = mesh_object("patch", P, f, slot(mat)); out.append((o, g))
        for o, g in out:                                                                    # 바깥을 보게 뒤집는다
            bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); fc = bm.faces[len(bm.faces) // 2]; c = fc.calc_center_median(); want = Vector((c.x, 0, max(c.z - .7, 0) + 1e-4))
            if fc.normal.dot(want) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.to_mesh(o.data); bm.free(); box_uv(o)
        return [o for o, _ in out]
    def line(s, pts, w=.009, mat="Dark", off=.004):
        """(z, v) 점들을 잇는 문틈"""
        out = []
        for g in (1, -1):
            P = []; q = [(pts[i][0] + (pts[i + 1][0] - pts[i][0]) * k / 6, pts[i][1] + (pts[i + 1][1] - pts[i][1]) * k / 6) for i in range(len(pts) - 1) for k in range(6)] + [pts[-1]]
            c = [np.array(s.at(z, v, off, g)) for z, v in q]
            for i, p in enumerate(c):
                t = c[min(i + 1, len(c) - 1)] - c[max(i - 1, 0)]; t /= np.linalg.norm(t) + 1e-9; e = np.array(s.at(q[i][0], q[i][1], off + .01, g)) - p; d = np.cross(t, e); d /= np.linalg.norm(d) + 1e-9; P += [U(*(p + d * w / 2)), U(*(p - d * w / 2))]
            o = mesh_object("line", P, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(c) - 1)], slot(mat)); bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); f = bm.faces[0]; e = Vector(U(*(np.array(s.at(q[0][0], q[0][1], .02, g)) - np.array(s.at(q[0][0], q[0][1], 0, g)))))
            if f.normal.dot(e) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
            bm.to_mesh(o.data); bm.free(); box_uv(o); out.append(o)
        return out


def car_wheel(r, w, spokes=5, steel=False):
    """x축이 굴대. +x가 바깥"""
    P = [spin([(r * .66, -w / 2), (r * .90, -w / 2), (r, -w * .36), (r, w * .36), (r * .90, w / 2), (r * .68, w / 2), (r * .66, w * .42)], "Rubber", 36)]; P.append(spin([(0, w * .18), (r * .16, w * .20), (r * .18, w * .10), (r * .60, -w * .02), (r * .63, w * .42), (r * .68, w * .46), (r * .68, w * .30), (r * .66, -w * .4), (0, -w * .4)], "Dark" if not steel else "MetalGray", 36))
    if not steel:
        for k in range(spokes): a = 360 / spokes * k; b = cube((0, 0, 0), (r * .15, .03, r * .52), "MetalAlu", .008); P.append(move(b, (r * .38 * math.sin(math.radians(a)), w * .30, r * .38 * math.cos(math.radians(a))), (0, a, 0)))
        P.append(spin([(0, w * .40), (r * .15, w * .38), (r * .17, w * .25)], "MetalAlu", 20)); P.append(spin([(r * .60, w * .44), (r * .665, w * .47), (r * .665, w * .36), (r * .60, w * .36)], "MetalAlu", 36))
    return P
def wheels(P, r, w, track, zs, dual=(), **k):
    base = join("wheel", car_wheel(r, w, **k)); smooth(base, 40)
    for z in zs:
        for s in (-1, 1):
            for dx in ((track,) if z not in dual else (track, track - w * 1.12)): o = link(bpy.data.objects.new("w", base.data.copy())); P.append(move(o, (dx * s, r, z), (float(z * 53), 0, -90 * s)))
    bpy.data.objects.remove(base)
def arches(body, r, zs, half, depth=.34):
    """바퀴 자리를 파내고 안을 어둡게 막는다"""
    cut(body, *[drum(r, (half - depth) * s if s > 0 else -half - .3, half + .3 if s > 0 else -(half - depth), .335 if r < .45 else .48, z, "Dark", 40, .001) for z in zs for s in (-1, 1)])


def car(kind):
    suv = kind == "suv"; W = .925 if suv else .92; belt = 1.08 if suv else .97; r = .36 if suv else .335; zf, zr = 1.42, -1.38
    if suv: hood = smoothed([(-2.38, 1.10), (-2.30, 1.14), (.98, 1.10), (1.9, 1.02), (2.22, .92), (2.36, .74)]); top = smoothed([(-2.38, 1.12), (-2.24, 1.18), (-1.98, 1.62), (-1.7, 1.69), (-.4, 1.73), (.30, 1.69), (.42, 1.65), (1.18, 1.12), (1.3, 1.08)]); a0, a1 = -2.26, 1.17
    else: hood = smoothed([(-2.42, .90), (-2.34, 1.02), (-1.7, 1.045), (.9, .985), (1.7, .90), (2.18, .78), (2.40, .60)]); top = smoothed([(-1.98, 1.02), (-1.86, 1.05), (-1.05, 1.40), (-.75, 1.445), (-.1, 1.465), (.22, 1.44), (.36, 1.40), (1.16, 1.0), (1.3, .97)]); a0, a1 = -1.86, 1.16
    wide = smoothed([(-2.42, .70), (-2.34, .82), (-2.1, .895), (-1.4, W), (1.3, W), (2.0, .885), (2.28, .79), (2.40, .62)]); low = smoothed([(-2.42, .36), (-2.2, .25), (-1.9, .20), (1.9, .19), (2.25, .22), (2.40, .30)])
    def lower(z, v):
        w, h, b = wide(z), hood(z), low(z); c = [(0, 0., b), (.10, .80, b), (.17, .945, b + .05), (.30, .985, b + (h - b) * .28), (.46, 1., b + (h - b) * .58), (.56, .992, b + (h - b) * .76), (.64, .965, b + (h - b) * .90), (.70, .90, h - .012), (.80, .70, h + .018), (1., 0., h + .035)]
        return w * float(np.interp(v, [q[0] for q in c], [q[1] for q in c])), float(np.interp(v, [q[0] for q in c], [q[2] for q in c]))
    def upper(z, v):
        t = top(z); b = min(hood(z) - .03, t - .012); w = wide(z) * .905; k = max(t - b, .01); full = .50; rail = w - .155 * min(k / full, 1.) - .02; c = [(0., w, b), (.12, w - .012, b + k * .10), (.42, rail + .035, b + k * .74), (.50, rail, b + k * .87), (.58, rail - .06, b + k * .945), (.72, rail * .72, b + k * .98), (1., 0., t)]
        return float(np.interp(v, [q[0] for q in c], [q[1] for q in c])), float(np.interp(v, [q[0] for q in c], [q[2] for q in c]))
    L, G = Shell(lower), Shell(upper); P = []; zs = sorted(set(np.round(np.concatenate([np.linspace(-2.42 if not suv else -2.38, -1.9, 9), np.linspace(-1.9, 1.9, 33), np.linspace(1.9, 2.40 if not suv else 2.36, 10)]), 4)))
    body = L.solid(zs, 30, "CarPaint"); arches(body, r + .055, (zf, zr), W); P.append(body); P.append(G.solid(np.linspace(a0, a1, 40), 26, "CarPaint")); P.append(cube((0, .40, 0), (1.42, .36, 4.0), "Dark", .02))
    # 유리: 검은 테두리 위에 조금 작은 유리
    def pane(z, v0, v1, n=12, m=8, rim=.018, both=True): return G.patch(lambda v: (z(v)[0] - rim, z(v)[1] + rim), max(v0 - .012, 0), min(v1 + .012, 1), "Dark", .003, n, m, both) + G.patch(z, v0, v1, "GlassDark", .006, n, m, both)
    front = (.50, 1.10) if suv else (.46, 1.10); back = (-2.17, -2.02) if suv else (-1.72, -1.10); P += pane(lambda v: front, .60, 1., 10, 10); P += pane(lambda v: back, .60, 1., 10, 10)
    b1 = -.12; P += pane(lambda v: (b1 + .05, .98 - 1.55 * v if not suv else 1.02 - 1.35 * v), .10, .40); rear = (lambda v: (-1.02 - .25 * (.40 - v), b1 - .05)) if not suv else (lambda v: (-1.10, b1 - .05)); P += pane(rear, .10, .40)
    if suv: P += pane(lambda v: (-1.86 - .15 * (.40 - v), -1.20), .10, .40)
    # 문틈과 손잡이, 옆거울
    P += L.line([(.96, .69), (.99, .45), (.93, .19)]); P += L.line([(-.12, .69), (-.12, .19)]); P += L.line([(-1.08, .69), (-1.06, .50), (-.92, .36), (-.90, .19)]); P += L.line([(.93, .185), (-.90, .185)]); P += L.line([(1.02, .735), (2.10, .735)]); P += L.line([(1.6, .33), (1.95, .30)], .004)
    if not suv: P += L.line([(-1.80, .72), (-2.30, .72)])
    for z in (.10, -.92):
        for s in (1, -1): x, y, _ = L.at(z, .60, .012, s); P.append(cube((x, y, z), (.03, .028, .17), "CarPaint", .01))
    for s in (1, -1): x, y, _ = G.at(.86, .06, .0, s); P.append(cube((x + .10 * s, y + .06, .84), (.19, .12, .10), "CarPaint", .035, segs=3)); P.append(cube((x + .10 * s, y + .06, .786), (.15, .09, .008), "GlassLamp", .004)); P.append(cube((x + .01 * s, y + .01, .85), (.06, .03, .05), "Dark", .01))
    # 앞뒤 얼굴
    e = 2.40 if not suv else 2.36; P += L.patch(lambda v: (e - .33, e - .035), .485, .645, "Dark", .003, 8, 4); P += L.patch(lambda v: (e - .30, e - .05), .50, .63, "GlassLamp", .006, 8, 4); b = 2.42 if not suv else 2.38; P += L.patch(lambda v: (-b + .012, -b + .27), .49, .65, "Dark", .003, 8, 4); P += L.patch(lambda v: (-b + .02, -b + .25), .50, .64, "GlassRed", .006, 8, 4); P.append(cube((0, (.80 if not suv else .93), -b - .004), (.86, .09, .012), "GlassRed", .004)); y = .50 if not suv else .62
    P.append(cube((0, y + .06, e - .012), (.80, .14, .05), "Dark", .02)); [P.append(cube((0, y + .02 + i * .04, e + .014), (.78, .008, .012), "MetalAlu", .002)) for i in range(3)]; P.append(cube((0, .33, e - .05), (1.05, .12, .10), "Dark", .03)); P.append(cube((0, .45 if not suv else .50, e + .025), (.52, .11, .008), "SignWhite", .003)); P.append(cube((0, .66 if not suv else .76, -b - .008), (.52, .11, .012), "SignWhite", .003)); P.append(cube((0, .42, -b - .004), (1.16, .13, .03), "Dark", .02)); P.append(text("00가 0000", .075, (0, .45 if not suv else .50, e + .031), "SignBlack", (0, 180, 0)))
    wheels(P, r, .225, W - .115, (zf, zr)); done("Suv" if suv else "Sedan", P, 38, .22)


def van():
    """1톤 트럭: 앞이 납작한 운전석과 옆판이 열리는 짐칸"""
    P = []; w = .86; cab = Shell(lambda z, v: (float(np.interp(v, [0, .1, .16, .45, .52, .80, .86, .92, 1], [0, .80, .85, .86, .855, .74, .69, .55, 0])), float(np.interp(v, [0, .1, .16, .45, .52, .80, .86, .92, 1], [.42, .42, .50, 1.05, 1.16, 1.78, 1.86, 1.90, 1.93]))))
    P.append(side([(2.42, .48), (2.46, .62), (2.44, 1.02), (2.36, 1.14), (1.98, 1.84), (1.86, 1.92), (.82, 1.92), (.74, 1.84), (.74, .48)], w, "CarPaint", .05, segs=3)); body = P[-1]; arches(body, .40, (1.72,), w, .4)
    P.append(side([(2.372, 1.17), (2.035, 1.79), (2.028, 1.785), (2.365, 1.165)], .74, "GlassDark", .002)); P.append(side([(2.366, 1.13), (2.0, 1.83), (1.99, 1.82), (2.355, 1.12)], .79, "Dark", .002))
    for s in (1, -1):
        P.append(side([(2.24, 1.14), (1.94, 1.74), (1.02, 1.74), (1.02, 1.14)], .006, "GlassDark", .003, .862 * s)); P.append(side([(2.28, 1.11), (1.955, 1.77), (.99, 1.77), (.99, 1.11)], .004, "Dark", .003, .8605 * s)); P.append(side([(2.30, 1.08), (2.30, .56), (2.294, .56), (2.294, 1.08)], .003, "Dark", .001, .861 * s)); P.append(side([(.96, 1.80), (.96, .56), (.953, .56), (.953, 1.80)], .003, "Dark", .001, .861 * s)); P.append(cube((.87 * s, .98, 1.08), (.03, .03, .16), "Dark", .008)); P.append(cube((.70 * s, .80, 2.455), (.26, .17, .05), "GlassLamp", .03)); P.append(cube((.86 * s, .80, 2.36), (.03, .14, .12), "SignYellow", .01)); P.append(pipe([(.86 * s, 1.20, 2.26), (1.0 * s, 1.24, 2.36), (1.0 * s, 1.42, 2.36)], .011, "Dark")); P.append(cube((1.02 * s, 1.44, 2.36), (.15, .24, .04), "Dark", .015))
    P.append(cube((0, .80, 2.462), (1.05, .14, .03), "Dark", .02)); P.append(cube((0, .50, 2.46), (1.66, .19, .10), "Dark", .04, segs=2)); P.append(cube((0, .50, 2.515), (.44, .11, .008), "SignWhite", .003)); P.append(text("00가 0000", .062, (0, .50, 2.521), "SignBlack", (0, 180, 0)))
    for x in (-.36, .36): P.append(cube((x, .56, -.75), (.09, .15, 4.0), "Dark", .008))
    P.append(cube((0, .80, -1.05), (1.72, .06, 3.30), "MetalSheet", .006)); P.append(cube((0, 1.02, .56), (1.70, .50, .04), "CarPaint", .01))
    for s in (1, -1):
        P.append(cube((.86 * s, 1.0, -1.05), (.035, .36, 3.28), "CarPaint", .008)); P += [cube((.882 * s, 1.0, -2.6 + i * .52), (.016, .34, .05), "CarPaint", .005) for i in range(7)]; P.append(bar((.76 * s, .84, .56), (.76 * s, 1.92, .60), .018, "Dark")); P.append(cube((.76 * s, .62, -2.66), (.22, .10, .04), "GlassRed", .012)); P.append(cube((.62 * s, .50, .30), (.34, .26, .60), "Dark", .04))
    P.append(bar((-.76, 1.90, .60), (.76, 1.90, .60), .018, "Dark")); P.append(cube((0, 1.0, -2.70), (1.74, .36, .035), "CarPaint", .008)); P.append(cube((0, .62, -2.70), (.44, .11, .01), "SignWhite", .003)); P.append(cube((0, .48, -2.66), (1.6, .10, .06), "Dark", .02))
    wheels(P, .335, .20, .74, (1.72, -1.55), (-1.55,), steel=True); done("Van", P, 38, .2)


def bus():
    P = []; w, r = 1.245, .48; zf, zr = 2.95, -2.75; f = [(5.44, .40), (5.50, .70), (5.46, 1.25), (5.28, 2.85), (5.10, 3.10), (4.9, 3.16), (-5.20, 3.16), (-5.36, 3.08), (-5.44, 2.85), (-5.48, .70), (-5.44, .38)]
    body = side(f, w, "CarPaint", .085, segs=4); arches(body, r + .08, (zf, zr), w, .5); P.append(body); P.append(cube((0, .62, 0), (2.0, .5, 9.6), "Dark", .02))
    # 옆 유리띠: 왼쪽은 창 일곱, 오른쪽은 앞문과 가운데문
    for s in (1, -1):
        x = (w + .001) * s; P.append(side([(4.86, 1.36), (4.70, 2.66), (-5.02, 2.66), (-5.02, 1.36)], .005, "Dark", .004, x)); edges = [-4.95, -3.55, -2.15, -.75, .65, 2.05, 3.45, 4.66] if s < 0 else [-4.95, -3.55, -2.15, -.95, .55, 2.05, 3.45]
        for a, b in zip(edges, edges[1:]):
            if s > 0 and a == -.95: continue
            P.append(side([(b - .05, 1.42), (b - .05, 2.60), (a + .05, 2.60), (a + .05, 1.42)], .004, "GlassDark", .003, x + .006 * s)); P.append(side([(b - .05, 2.24), (b - .05, 2.262), (a + .05, 2.262), (a + .05, 2.24)], .006, "Dark", .002, x + .008 * s))
        P.append(side([(5.30, .98), (5.30, 1.12), (-5.40, 1.12), (-5.40, .98)], .003, "SignWhite", .002, x)); P.append(cube((x, .86, 5.0), (.02, .06, .14), "SignYellow", .006))
    for z0, z1 in ((3.55, 4.62), (-.88, .48)):                                                 # 접이문
        P.append(side([(z1, .42), (z1, 2.66), (z0, 2.66), (z0, .42)], .006, "Dark", .004, w + .004)); n = 2
        for i in range(n): a = z0 + (z1 - z0) * i / n + .04; b = z0 + (z1 - z0) * (i + 1) / n - .04; P.append(side([(b, .56), (b, 2.58), (a, 2.58), (a, .56)], .005, "GlassDark", .004, w + .012)); P.append(side([(b + .03, .50), (b + .03, 2.62), (b - .01, 2.62), (b - .01, .50)], .012, "MetalAlu", .004, w + .012))
    P.append(side([(5.474, 1.22), (5.318, 2.50), (5.308, 2.50), (5.464, 1.22)], 1.12, "GlassDark", .002)); P.append(side([(5.31, 2.56), (5.275, 2.84), (5.265, 2.84), (5.30, 2.56)], 1.06, "Dark", .002)); P.append(text("52", .20, (.62, 2.70, 5.312), "SignYellow", (-7, 180, 0))); P.append(text("새빛역 - 강변공원", .13, (-.30, 2.70, 5.312), "SignYellow", (-7, 180, 0))); P.append(cube((0, 1.86, 5.402), (.03, 1.24, .02), "Dark", .004, (-6.9, 0, 0)))
    P.append(cube((0, .52, 5.47), (2.36, .26, .14), "Dark", .05, segs=2)); P.append(cube((0, .96, 5.485), (1.0, .20, .03), "Dark", .02)); P.append(cube((0, .54, 5.545), (.52, .12, .01), "SignWhite", .003))
    for s in (1, -1): P.append(cube((.92 * s, .92, 5.478), (.36, .22, .05), "GlassLamp", .04)); P.append(pipe([(1.10 * s, 2.72, 5.22), (1.26 * s, 2.70, 5.52), (1.26 * s, 2.40, 5.56)], .018, "Dark")); P.append(cube((1.26 * s, 2.22, 5.56), (.20, .40, .07), "Dark", .03)); P.append(cube((1.02 * s, 1.0, -5.475), (.16, .52, .03), "GlassRed", .015)); P.append(bar((.55 * s, 1.27, 5.49), (.06 * s if s > 0 else -.9, 1.34, 5.482), .008, "Dark"))
    P.append(cube((0, 2.12, -5.462), (1.9, .80, .02), "GlassDark", .006, (2.5, 0, 0))); P.append(cube((0, 1.10, -5.475), (1.5, .55, .02), "Dark", .006)); P += [cube((0, .90 + i * .07, -5.49), (1.42, .018, .02), "CarPaint", .004) for i in range(7)]; P.append(cube((0, .50, -5.46), (2.36, .24, .10), "Dark", .04)); P.append(cube((0, .72, -5.50), (.52, .12, .01), "SignWhite", .003))
    P.append(cube((0, 3.24, 1.2), (1.7, .20, 2.6), "SignWhite", .06, segs=3)); [P.append(cube((0, 3.35, .3 + i * .45), (1.3, .02, .30), "Dark", .006)) for i in range(5)]; P.append(cube((0, 3.18, -2.4), (.8, .07, .8), "SignWhite", .02))
    wheels(P, r, .28, w - .16, (zf, zr), (zr,), steel=True); done("Bus", P, 38, .2)


def apc():
    """바퀴 여덟 개의 장갑차와 기관포 포탑"""
    H = []; p, dk, st, gl = "paint", "dark", "steel", "glass"; W = 1.02
    H.append(side([(3.30, .62), (3.86, 1.10), (3.70, 1.26), (2.05, 1.92), (-3.45, 1.98), (-3.72, 1.86), (-3.66, 1.0), (-3.30, .60)], W, p, .02))
    H.append(layers([(1.06, [(-1.42, 3.05), (1.42, 3.05), (1.42, -3.60), (-1.42, -3.60)]), (1.30, [(-1.46, 3.0), (1.46, 3.0), (1.46, -3.64), (-1.46, -3.64)]), (1.94, [(-1.10, 1.95), (1.10, 1.95), (1.10, -3.48), (-1.10, -3.48)])], p, .02))
    H.append(layers([(1.06, [(-1.42, 3.0), (1.42, 3.0), (1.05, 3.72), (-1.05, 3.72)]), (1.24, [(-1.44, 2.98), (1.44, 2.98), (1.0, 3.72), (-1.0, 3.72)]), (1.88, [(-1.08, 1.98), (1.08, 1.98), (1.02, 2.10), (-1.02, 2.10)])], p, .015))
    for s in (-1, 1):
        zs = (2.35, 1.0, -.95, -2.30)
        for z in zs: arch = [(z + .72 * math.cos(a), .62 + .60 * math.sin(a)) for a in np.linspace(math.radians(18), math.radians(162), 12)]; H.append(side(arch + [(a * .94 + z * .06, b * .94 + .62 * .06) for a, b in arch[::-1]], (1.05, 1.50) if s > 0 else (-1.50, -1.05), p, .006)); H.append(bar((.5 * s, .60, z), (1.15 * s, .60, z), .10, dk, 12)); H.append(bar((.85 * s, .62, z + .16), (.95 * s, 1.12, z + .22), .05, dk, 10))
        H.append(side([(.30, 1.02), (.30, 1.66), (-.25, 1.66), (-.25, 1.02)], .02, p, .01, 1.36 * s)); H.append(cube((1.40 * s, 1.36, .20), (.04, .05, .14), st, .01)); H.append(cube((1.40 * s, .82, .02), (.12, .10, .62), p, .015)); H.append(cube((1.36 * s, 1.50, -1.35), (.10, .20, 1.30), p, .02, (0, 0, 28 * s)))
        for z in (-3.0, -2.1, -1.2, 1.2): H.append(drum(.055, 1.24 * s if s > 0 else -1.36, 1.36 if s > 0 else -1.24, 1.74, z, p, 14, .006)); H.append(drum(.030, 1.35 * s if s > 0 else -1.37, 1.37 if s > 0 else -1.35, 1.74, z, gl, 12, .002))
        H.append(pipe([(1.12 * s, 1.92, -3.25), (1.34 * s, 1.86, -3.0), (1.36 * s, 1.84, -2.2)], .05, st, 10)); H.append(cube((1.20 * s, 1.80, -2.9), (.16, .16, .9), dk, .03, (0, 0, 22 * s))); H.append(cube((.80 * s, 1.40, 3.32), (.26, .16, .16), p, .03, (24, 0, 0))); H.append(move(spin([(0, .02), (.055, .015), (.062, 0)], "lamp", 16), (.80 * s, 1.41, 3.42), (100, 0, 0))); H.append(cube((1.05 * s, 1.52, -3.70), (.10, .14, .04), "red", .01)); H.append(pipe([(.55 * s, .92, 3.62), (.55 * s, .96, 3.86), (.55 * s, .84, 3.90), (.55 * s, .78, 3.55)], .032, st)); H.append(cube((.46 * s, 1.80, 2.22), (.30, .13, .06), gl, .01, (24, 0, 0))); H.append(cube((.46 * s, 1.90, 2.06), (.40, .05, .40), p, .02, (6, 0, 0))); H.append(bar((-1.30 * s, 1.0, -3.66), (-1.30 * s, 1.0, -3.72), .10, dk, 16))
    H.append(side([(4.02, 1.02), (3.62, 1.52), (3.60, 1.50), (4.0, 1.0)], .90, p, .006)); [H.append(cube((x, 1.24, 3.86), (.04, .10, .16), st, .006)) for x in (-.7, 0, .7)]; H.append(cube((0, 1.99, -2.6), (1.6, .04, 1.3), p, .01)); [H.append(cube((0, 2.01, -3.15 + i * .075), (1.3, .02, .03), dk if i % 2 else p, .004, (22, 0, 0))) for i in range(14)]; H += bolts([(a * .98, 1.95, b) for a in (-1, 1) for b in (1.6, 1.0, .4, -.4, -1.2, -1.8)], .016, st); H.append(tarp((0, 2.10, -1.72), (1.5, .13), "canvas", 5)); H.append(cube((.62, 2.05, 1.25), (.52, .05, .52), p, .02)); H.append(bar((-1.0, 1.95, -3.2), (-1.06, 3.6, -3.4), .008, dk, 6)); H.append(cube((0, 1.10, -3.74), (1.5, .50, .06), p, .02)); H.append(bar((-.9, 1.02, -3.82), (.9, 1.02, -3.82), .06, "wood", 10))
    hull = join("Hull", H); T = []; y0, zc = 1.95, .30; secs = [(y0, .82, .92), (y0 + .06, .84, .94), (y0 + .30, .74, .82), (y0 + .52, .56, .62), (y0 + .56, .50, .56)]; n = 28
    T.append(layers([(h, [(math.sin(2 * math.pi * i / n) * a, zc + math.cos(2 * math.pi * i / n) * b) for i in range(n)]) for h, a, b in secs], p, .006, 1)); T.append(move(spin([(0, .06), (.24, .05), (.28, 0)], p, 24), (-.18, y0 + .55, zc - .18))); T.append(cube((.28, y0 + .62, zc + .10), (.20, .16, .24), p, .02)); T.append(cube((.28, y0 + .63, zc + .225), (.15, .10, .01), gl, .003)); [T.append(cube((x, y0 + .60, zc + .02), (.12, .08, .07), gl, .008)) for x in (-.34, -.02)]
    for s in (-1, 1):
        for i in range(3): a = math.radians(28 + i * 11); T.append(bar((s * (.76 + .02 * i), y0 + .28 + .02 * i, zc + .30 - .16 * i), (s * (.76 + .02 * i + .15 * math.sin(a)), y0 + .38 + .02 * i, zc + .30 - .16 * i + .20 * math.cos(a)), .042, dk, 12))
    T.append(cube((0, y0 + .28, zc - .92), (.95, .26, .34), p, .03)); T.append(tarp((0, y0 + .46, zc - .92), (.85, .10), "canvas", 8)); turret = join("Turret", T); y = y0 + .33
    G = [cube((0, y, zc + .78), (.34, .26, .34), p, .03), barrel([(zc + .8, .075), (zc + 1.25, .070), (zc + 1.30, .048), (zc + 1.34, .030), (3.02, .026), (3.04, .042), (3.26, .042), (3.28, .034), (3.28, .018), (3.0, .018)], y, st, 18), barrel([(zc + .8, .022), (zc + 1.5, .020), (zc + 1.5, .008)], y - .02, st, 10, .20)]; [G.append(barrel([(zc + 1.36 + i * .1, .034), (zc + 1.41 + i * .1, .034)], y, st, 12)) for i in range(7)]; gun = join("Gun", G)
    R = [spin([(.30, -.17), (.42, -.19), (.545, -.16), (.575, -.10), (.575, .10), (.545, .16), (.42, .19), (.32, .17), (.30, .12)], "rubber", 40), spin([(0, .10), (.10, .10), (.13, .05), (.24, .02), (.28, .11), (.32, .14), (.32, -.14), (0, -.14)], p, 28)]
    for k in range(26):
        for s in (-1, 1): a = 360 * (k + (.5 if s > 0 else 0)) / 26; R.append(move(cube((0, 0, 0), (.055, .15, .034), "rubber", .006, (0, 0, 26 * s)), (.578 * math.sin(math.radians(a)), .075 * s, .578 * math.cos(math.radians(a))), (0, a, 0)))
    for k in range(8): a = k * math.pi / 4; R.append(move(spin([(0, .02), (.018, .02), (.02, 0)], st, 6), (.18 * math.cos(a), .045, .18 * math.sin(a))))
    wheel = join("Wheel", R); wheel.data.transform(rotation(0, 0, -90)); return dict(name="Apc", hull=hull, turret=turret, gun=gun, wheel=wheel, pivots=dict(turret=(0, y0, zc), gun=(0, y, zc + .62), muzzle=(0, y, 3.30)), wheels=[(1.24, .585, z) for z in (2.35, 1.0, -.95, -2.30)], ends=[])


if __name__ == "__main__":
    for n in sys.argv[sys.argv.index("--") + 1:]:
        reset()
        if n == "apc": finish(apc(), int(os.environ.get("ART_SIZE", "2048"))); continue
        dict(sedan=lambda: car("sedan"), suv=lambda: car("suv"), van=van, bus=bus)[n]()
        look = dict(CarPaint=((.55, .56, .58), .25, 0), GlassDark=((.01, .013, .015), .05, 0), Rubber=((.02, .02, .02), .8, 0), Dark=((.02, .02, .021), .5, 0), MetalAlu=((.6, .6, .62), .3, 1), GlassLamp=((.5, .5, .48), .1, 0), GlassRed=((.25, .01, .01), .15, 0), SignWhite=((.6, .6, .56), .5, 0), SignYellow=((.6, .35, .03), .4, 0))
        for o in list(bpy.context.scene.objects):
            if o.name.endswith("_LOD1"): o.hide_render = True
            elif o.type == "MESH":
                for m in o.data.materials:
                    k = next((v for q, v in look.items() if m and m.name.startswith(q)), ((.3, .3, .3), .6, 0)); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*k[0], 1); b.inputs["Roughness"].default_value = k[1]; b.inputs["Metallic"].default_value = k[2]
        L = 11 if n == "bus" else 5
        for nm, eye in (("a", (L * .62, 1.7, L * .95)), ("b", (-L * .75, 2.4, -L * .85))): show(f"c_{n}_{nm}", eye, (0, .8 if n != "bus" else 1.5, 0), 38, size=(900, 560), samples=24, sun=(48, 0, 150), sky=1.)
