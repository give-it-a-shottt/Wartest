"""훈련장 건물과 소품. 게임 판정(충돌체)은 장면 코드의 상자를 그대로 쓰므로 바깥 치수를 거기에 맞춘다.

좌표는 Unity 기준(x 오른쪽, y 위, z 앞)으로 적고 만들 때 Blender로 바꾼다. UV 단위는 m.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
from nature import box_uv, tube

FONT = "C:/Windows/Fonts/malgunbd.ttf"


def U(x, y, z): return Vector((-x, -z, y))


def cube(c, s, mat, bev=.008, rot=None, segs=1, name="b"):
    """가운데 c, 크기 s의 모서리를 깎은 상자. rot = (x, y, z)도, Unity 회전 순서."""
    hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
    v = [U(a * hx, b * hy, c_ * hz) for a in (-1, 1) for b in (-1, 1) for c_ in (-1, 1)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    o = mesh_object(name, v, f, slot(mat)); fix_normals(o)
    bevel(o, min(bev, min(s) * .3), segs)
    box_uv(o)
    if rot:
        o.data.transform(rotation(*rot))
    o.data.transform(Matrix.Translation(U(*c)))
    return o


def rotation(x, y, z):
    """Unity 오일러각 (z, x, y 순서로 적용)을 Blender 축으로."""
    def r(deg, axis): return Matrix.Rotation(math.radians(-deg), 4, U(*axis))
    return r(y, (0, 1, 0)) @ r(x, (1, 0, 0)) @ r(z, (0, 0, 1))


def side(pts, half, mat, bev=.01, x=0.0, segs=2):
    """옆모습 (z, y) 점들을 좌우 두께로 뽑는다."""
    h = half if isinstance(half, tuple) else (-half, half)
    h = (-h[1] * 1000, -h[0] * 1000)
    o = prism("p", [(z * 1000, y * 1000) for z, y in pts], h, slot(mat), bev * 1000, segs, -x * 1000)
    box_uv(o)
    return o


def bar(a, b, r, mat, seg=8):
    o = rod("bar", U(*a), U(*b), r * 1000, slot(mat), seg, 0); box_uv(o); return o


def pipe(pts, r, mat, seg=8):
    o = wire("pipe", [U(*p) for p in pts], r * 1000, slot(mat), seg); box_uv(o); return o


def spin(prof, mat, seg=32):
    """y축 회전체. prof = (반지름, 높이)"""
    v, f = [], []
    for r, h in prof:
        v += [U(r * math.cos(2 * math.pi * k / seg), h, r * math.sin(2 * math.pi * k / seg)) for k in range(seg + 1)]
    n = seg + 1; uv = []; L = 0
    for i in range(len(prof) - 1):
        dl = math.hypot(prof[i + 1][0] - prof[i][0], prof[i + 1][1] - prof[i][1])
        for k in range(seg):
            f.append((i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k))
            c = 2 * math.pi * max(p[0] for p in prof) / seg
            uv += [(k * c, L), ((k + 1) * c, L), ((k + 1) * c, L + dl), (k * c, L + dl)]
        L += dl
    o = mesh_object("spin", v, f, slot(mat))
    o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uv, np.float32).ravel())
    bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
    return o


def move(o, t=(0, 0, 0), rot=(0, 0, 0)):
    o.data.transform(Matrix.Translation(U(*t)) @ rotation(*rot)); return o


def text(s, size, c, mat, rot=(0, 0, 0)):
    """글자를 얇은 면으로. 글자는 -z 쪽(보는 사람 쪽)을 향한다."""
    cu = bpy.data.curves.new("t", "FONT"); cu.body = s; cu.size = size; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.resolution_u = 2
    cu.font = bpy.data.fonts.load(FONT, check_existing=True)
    t = link(bpy.data.objects.new("t", cu)); dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(t.evaluated_get(dg), depsgraph=dg); bpy.data.objects.remove(t)
    o = link(bpy.data.objects.new("t", me)); me.materials.clear(); me.materials.append(slot(mat))
    # 글자 평면(xy, +z를 봄) → Unity에서 -z를 보는 벽면
    me.transform(Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
    fix = bmesh.new(); fix.from_mesh(me)
    for f in fix.faces:
        f.normal_update()
        if f.normal.dot(U(0, 0, -1)) < 0: f.normal_flip()
    fix.to_mesh(me); fix.free()
    if not me.uv_layers: me.uv_layers.new(name="UVMap")
    else: me.uv_layers[0].name = "UVMap"
    return move(o, c, rot)


def done(name, obs, angle=42, lod=0):
    o = join(name, obs); smooth(o, angle)
    export(name, with_lod(o, lod) if lod else [o]); return o


# ------------------------------------------------------------------ 막사
def slab_wall(length, height, thick, holes, mat):
    """길이 방향이 z인 벽. holes = (z0, z1, y0, y1)"""
    o = side([(-length / 2, 0), (length / 2, 0), (length / 2, height), (-length / 2, height)], thick / 2, mat, 0)
    for z0, z1, y0, y1 in holes:
        cut(o, side([(z0, y0), (z1, y0), (z1, y1), (z0, y1)], thick, mat, 0))
    bevel(o, .010, 2); box_uv(o)
    return o


def window(w, h, r, broken):
    """알루미늄 미닫이창. 가운데 (0,0,0), 폭이 z, 바깥이 +x."""
    P = []
    for y in (-h / 2 + .025, h / 2 - .025): P.append(cube((0, y, 0), (.10, .05, w), "MetalAlu", .004))
    for z in (-w / 2 + .025, w / 2 - .025): P.append(cube((0, 0, z), (.10, h, .05), "MetalAlu", .004))
    n = 4; pw = (w - .1) / n
    for i in range(n):
        x = .018 if i % 2 else -.018; z0 = -w / 2 + .05 + i * pw
        slide = 0
        if broken and i in (1, 2) and r.random() < .35: slide = (-1 if i == 1 else 1) * pw * .8
        c = z0 + pw / 2 + slide
        for z in (c - pw / 2 + .018, c + pw / 2 - .018): P.append(cube((x, 0, z), (.028, h - .1, .036), "MetalAlu", .003))
        for y in (-h / 2 + .07, h / 2 - .07): P.append(cube((x, y, c), (.028, .04, pw), "MetalAlu", .003))
        hw, hh = pw / 2 - .036, h / 2 - .09
        k = r.random()
        if not broken or k < .22:
            v = [U(x, -hh, c - hw), U(x, -hh, c + hw), U(x, hh, c + hw), U(x, hh, c - hw)]; g = mesh_object("g", v, [(0, 1, 2, 3)], slot("Glass")); box_uv(g); P.append(g)
        elif k < .80:                                          # 깨져서 가장자리에 조각만 남은 유리
            m = 26; ang = np.linspace(0, 2 * math.pi, m, endpoint=False); hole = r.uniform(.55, .98, m) * np.where(np.arange(m) % 2, .72, 1.0); off = (r.uniform(-.1, .1), r.uniform(-.12, .1))
            V, F = [], []
            for a, q in zip(ang, hole):
                e = 1 / max(abs(math.cos(a)), abs(math.sin(a)))
                V += [U(x, math.sin(a) * e * hh, c + math.cos(a) * e * hw), U(x, (math.sin(a) * e * q * .93 + off[0] * (1 - q)) * hh, c + (math.cos(a) * e * q * .93 + off[1] * (1 - q)) * hw)]
            for i2 in range(m):
                if hole[i2] > .9 and hole[(i2 + 1) % m] > .62: continue
                a, b = 2 * i2, 2 * ((i2 + 1) % m); F.append((a, b, b + 1, a + 1))
            g = mesh_object("g", V, F, slot("Glass")); box_uv(g); P.append(g)
    return P


def barracks():
    """뼈대 하나와, 포격 전후로 달라지는 부분(창, 천장판, 형광등, 북쪽 문) 두 벌."""
    r = np.random.default_rng(5); P = []; whole, hurt = [], []
    L, W, H = 20.0, 12.0, 3.0
    wins = [(-7.36 + i * 3.68 - 1.04, -7.36 + i * 3.68 + 1.04, 1.1, 2.2) for i in range(5)]
    for s in (-1, 1):
        w = slab_wall(L - .3, H, .3, wins, "Plaster"); P.append(move(w, (6 * s, 0, 0)))
        for z0, z1, y0, y1 in wins:
            zc = (z0 + z1) / 2
            for part, broken in ((hurt, True), (whole, False)):
                for o in window(z1 - z0, y1 - y0, r, broken): part.append(move(o, (6 * s, 1.65, zc), (0, 0 if s > 0 else 180, 0)))
            P.append(cube((6 * s + .20 * s, 1.075, zc), (.16, .05, 2.28), "Concrete", .008, (0, 0, -4 * s)))
            P.append(cube((6 * s - .17 * s, 1.085, zc), (.10, .03, 2.20), "WoodPaint", .006))
        for pc, ps in (((6.17 * s, .14, 0), (.10, .28, L + .4)), ((6.165 * s, 2.93, 0), (.06, .10, L + .3))): P.append(cube(pc, ps, "Concrete", .012))
        # 처마 홈통과 선홈통
        P.append(pipe([(6.78 * s, 2.98, -10.4), (6.78 * s, 2.95, 10.4)], .055, "MetalAlu", 12))
        for z in (-9.7, 9.7):
            P.append(pipe([(6.78 * s, 2.95, z), (6.60 * s, 2.80, z), (6.24 * s, 2.62, z), (6.24 * s, .22, z), (6.40 * s, .10, z)], .042, "MetalAlu", 12))
            for y in (.7, 1.6, 2.4): P.append(cube((6.20 * s, y, z), (.10, .03, .11), "MetalAlu", .003))
    for s in (-1, 1):
        w = side([(-6.15, 0), (6.15, 0), (6.15, H), (0, 4.75), (-6.15, H)], .15, "Plaster", 0)
        cut(w, side([(-1.2, -.1), (1.2, -.1), (1.2, 2.3), (-1.2, 2.3)], .5, "Plaster", 0)); bevel(w, .010, 2); box_uv(w)
        P.append(move(w, (0, 0, 10 * s), (0, 90, 0)))
        P.append(cube((0, 2.40, 10.55 * s), (3.0, .09, .95), "Concrete", .012))                       # 문 위 차양
        P.append(cube((0, .02, 10.75 * s), (3.2, .10, 1.1), "Concrete", .015))                         # 디딤판
        for q in (-1, 1): P.append(cube((3.77 * q, .14, 10.17 * s), (4.9, .28, .10), "Concrete", .012))
        for x in (-1.2, 1.2): P.append(cube((x * .985, 1.15, 10 * s), (.06, 2.3, .34), "MetalGreen", .006))
        P.append(cube((0, 2.28, 10 * s), (2.4, .06, .34), "MetalGreen", .006))
        # 열려 있는 철문 두 짝
        for q, an, part in ((-1, 104, P if s < 0 else hurt), (1, 97, P if s < 0 else hurt)) + (((-1, 0, whole), (1, 0, whole)) if s > 0 else ()):
            D = [cube((.58, 1.12, 0), (1.14, 2.2, .045), "MetalGreen", .006)]
            for y, h in ((.62, .8), (1.62, .7)): D += [cube((.58, y, k), (.86, h, .012), "MetalGreen", .005) for k in (-.026, .026)]
            D += [cube((1.05, 1.05, k), (.03, .16, .05), "MetalAlu", .006) for k in (-.05, .05)]
            for o in D: part.append(move(o, (1.2 * q, .03, (10.10 if an else 10.0) * s), (0, (0 if q < 0 else 180) + q * s * an, 0)))
        lou = [cube((0, 3.55 + i * .07, 10.16 * s), (.62, .045, .03), "MetalAlu", .003, (30 * s, 0, 0)) for i in range(6)]
        P += lou + [cube((0, 3.73, 10.155 * s), (.70, .50, .02), "Dark", .004)]
    P.append(cube((0, 2.86, -10.18), (2.0, .34, .03), "SignGreen", .004)); P.append(text("제 2 생 활 관", .20, (0, 2.86, -10.20), "SignWhite"))
    # 지붕: 물결 슬레이트
    pitch, amp, n = .13, .024, 160
    for s in (-1, 1):
        a, b = (0, 4.93), (7.0 * s, 2.96); V, F, UV = [], [], []
        L2 = math.hypot(b[0], a[1] - b[1]); nu = 8
        for i in range(n * 4 + 1):
            z = -10.5 + 21 * i / (n * 4); h = amp * math.cos(z / pitch * 2 * math.pi)
            for j in range(nu + 1):
                t = j / nu; lap = .012 * (1 - (t * 4) % 1)
                V.append(U(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t + h + lap - .03 * math.sin(math.pi * t) * (1 + .5 * math.sin(z)), z)); UV.append((z, L2 * t))
        for i in range(n * 4):
            if 8.2 < -10.5 + 21 * i / (n * 4) < 9.1 and s > 0: rows = [j for j in range(nu) if j not in (3, 4)]          # 빠진 판
            else: rows = range(nu)
            for j in rows: q = i * (nu + 1) + j; F.append((q, q + 1, q + nu + 2, q + nu + 1))
        o = mesh_object("roof", V, F, slot("RoofGeo")); lay = o.data.uv_layers.new(name="UVMap")
        lay.data.foreach_set("uv", np.array([UV[l.vertex_index] for l in o.data.loops], np.float32).ravel())
        bm = bmesh.new(); bm.from_mesh(o.data)
        for f in bm.faces:
            if f.normal.z < 0: f.normal_flip()
        bm.to_mesh(o.data); bm.free(); P.append(o)
        P.append(cube((3.5 * s, 3.86, 0), (L2 - .1, .03, 20.8), "WoodDark", .004, (0, 0, -math.degrees(math.atan2(a[1] - b[1], 7.0)) * s)))
        for z in (-10.5, 10.5): P.append(cube((3.5 * s, 3.90, z), (L2 + .05, .20, .03), "WoodPaint", .005, (0, 0, -math.degrees(math.atan2(a[1] - b[1], 7.0)) * s)))
    P.append(pipe([(0, 4.95, -10.6), (0, 4.93, 0), (0, 4.95, 10.6)], .09, "RoofCap", 10))
    # 안쪽
    fl = cube((0, -.03, 0), (11.7, .10, 19.7), "Terrazzo", 0); P.append(fl)
    miss = {(2, 5), (3, 5), (7, 11), (1, 13), (6, 3)}
    for i in range(9):
        for j in range(15):
            (whole if (i, j) in miss else P).append(cube((-5.2 + i * 1.3, 2.935 + r.uniform(0, .004), -9.1 + j * 1.3), (1.285, .02, 1.285), "Ceiling", 0))
    hurt.append(cube((-2.5, 2.10, -2.6), (1.28, .02, 1.28), "Ceiling", 0, (38, 12, 64)))                 # 한쪽만 매달린 천장판
    hurt.append(cube((-1.2, .06, -2.9), (1.0, .02, 1.2), "Ceiling", 0, (4, 33, 2)))
    for i in range(10): P.append(cube((-5.85 + i * 1.3, 2.925, 0), (.03, .02, 19.6), "WoodPaint", 0))
    for j in range(16): P.append(cube((0, 2.924, -9.75 + j * 1.3), (11.6, .02, .03), "WoodPaint", 0))
    for x, z, tilt in ((-2, -7, 0), (2, -7, 0), (-2, -2, 0), (2, -2, 21), (2, 3, 0), (-2, 3, 0), (-2, 7, 0), (2, 7, 0)):
        for part, tube_, lean in ((hurt, "Tube", tilt), (whole, "TubeLit", 0)):
            for o in (cube((0, 0, 0), (.30, .05, 1.26), "MetalWhite", .008), cube((-.07, -.045, 0), (.032, .032, 1.18), tube_, .012, segs=2), cube((.07, -.045, 0), (.032, .032, 1.18), tube_, .012, segs=2)):
                part.append(move(o, (x, 2.885 - lean * .011, z), (lean, 0, 0)))
    # 비상 조명등: 북쪽 문 위
    P += [cube((0, 2.60, 9.79), (.34, .16, .09), "MetalWhite", .01), cube((.13, 2.555, 9.74), (.014, .014, .006), "LedGreen", 0)]
    for x in (-.09, .09): P.append(move(spin([(0, .03), (.052, .028), (.060, 0), (.060, -.02), (0, -.02)], "GlassLamp", 16), (x, 2.61, 9.735), (-90, 0, 0)))
    for x in (-5.8, 5.8):
        P.append(cube((x, .10, 0), (.03, .14, 19.4), "WoodDark", .004)); P.append(pipe([(x * 1.0, 2.55, -9.7), (x, 2.55, 9.7)], .014, "MetalWhite", 6))
    P.append(cube((2.6, 1.55, 9.82), (1.6, .95, .03), "WoodPaint", .006)); P.append(cube((2.6, 1.55, 9.80), (1.5, .85, .02), "SignGreen", .003))
    for i in range(7): P.append(cube((2.05 + (i % 4) * .37 + r.normal(0, .02), 1.75 - (i // 4) * .40, 9.785 - .002 * i), (.21, .297, .002), "Paper", 0, (0, 0, r.normal(0, 3))))
    done("Barracks", P); done("BarracksWhole", whole); done("BarracksHurt", hurt)


def bed():
    P = []
    for x in (-.93, .93):
        for z in (-.42, .42): P.append(bar((x, 0, z), (x, .62 if x < 0 else .80, z), .019, "MetalGray", 10))
        P.append(bar((x, .60 if x < 0 else .78, -.42), (x, .60 if x < 0 else .78, .42), .017, "MetalGray", 10)); P.append(bar((x, .34, -.42), (x, .34, .42), .014, "MetalGray", 8))
        for z in (-.2, 0, .2): P.append(bar((x, .34, z), (x, .60 if x < 0 else .78, z), .008, "MetalGray", 6))
    for z in (-.42, .42): P.append(cube((0, .30, z), (1.86, .05, .03), "MetalGray", .004))
    m = cushion((1.84, .13, .84), 10, .004); P.append(move(m, (0, .395, 0))); m.data.materials.clear(); m.data.materials.append(slot("Mattress"))
    for i in range(4):
        b = cushion((.62 - i * .012, .055, .78 - i * .01), 20 + i, .0045); b.data.materials.clear(); b.data.materials.append(slot("Blanket")); P.append(move(b, (-.55 + .004 * i, .485 + i * .052, .0), (0, (i % 2) * 1.6 - .8, 0)))
    b = cushion((.36, .11, .60), 31, .009); b.data.materials.clear(); b.data.materials.append(slot("Mattress")); P.append(move(b, (.66, .50, .02), (0, 4, 0)))
    done("Bed", P, 60, .15)


def cushion(s, seed, soft=.006):
    """눌린 천 덩어리."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=5, use_grid_fill=True)
    me = bpy.data.meshes.new("c"); bm.to_mesh(me); bm.free(); o = link(bpy.data.objects.new("c", me)); me.materials.append(slot("Mattress"))
    p = np.array([v.co for v in me.vertices], np.float32) * 2; e = 5
    k = (np.abs(p) ** e).sum(1) ** (1 / e); p = p / k[:, None] * np.array([[s[0] / 2, s[2] / 2, s[1] / 2]], np.float32)
    p[:, 2] += noise3(p, .55, 3.0, seed, 64) * soft + noise3(p, .30, 3.2, seed + 1, 64) * soft * .5
    me.vertices.foreach_set("co", p.ravel()); m = o.modifiers.new("s", "SUBSURF"); m.levels = 1; apply_mods(o); box_uv(o); return o


def locker():
    P = [cube((0, .95, 0), (.50, 1.86, .90), "MetalGray", .006), cube((0, .03, 0), (.46, .06, .86), "Dark", .004)]
    for z in (-.224, .224):
        P.append(cube((-.253, .97, z), (.016, 1.76, .436), "MetalGray", .004)); P.append(cube((-.268, .98, z + (.17 if z < 0 else -.17)), (.018, .11, .022), "MetalAlu", .004))
        for i in range(5):
            P.append(cube((-.262, 1.56 + i * .035, z), (.012, .012, .20), "Dark", .002)); P.append(cube((-.262, .22 + i * .035, z), (.012, .012, .20), "Dark", .002))
        P.append(cube((-.262, 1.40, z), (.003, .05, .12), "Paper", 0))
    done("Locker", P)


# ------------------------------------------------------------------ 불탄 막사
def heap(w, d, h, seed, mat, res=.16, spiky=.10):
    nx, nz = int(w / res), int(d / res); V, F = [], []
    gx, gz = np.meshgrid(np.linspace(-1, 1, nx + 1), np.linspace(-1, 1, nz + 1))
    p = np.stack([gx * w / 2, np.zeros_like(gx), gz * d / 2], -1).astype(np.float32)
    env = np.clip(1 - np.maximum(np.abs(gx), np.abs(gz)) ** 3, 0, 1) ** .7
    q = noise3(p, 5.0, 2.6, seed, 64); y = env * h * (.72 + .22 * q) + spiky * env * np.abs(noise3(p, 1.1, 1.8, seed + 1, 64)); y = np.maximum(y, -.02)
    V = [U(*v) for v in np.stack([p[..., 0], y, p[..., 2]], -1).reshape(-1, 3)]
    F = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)]
    o = mesh_object("heap", V, F, slot(mat)); bm = bmesh.new(); bm.from_mesh(o.data)
    for f in bm.faces:
        if f.normal.z < 0: f.normal_flip()
    bm.to_mesh(o.data); bm.free(); box_uv(o); return o, (lambda x, z: float(np.interp(x, np.linspace(-w / 2, w / 2, nx + 1), y[int(np.clip((z / d + .5) * nz, 0, nz))])))


def chunk(r, s, mat):
    """깨진 콘크리트나 블록 조각."""
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector((v.co.x * s[0], v.co.y * s[2], v.co.z * s[1])) * r.uniform(.72, 1.1)
    for _ in range(3):
        n = Vector(r.normal(0, 1, 3)).normalized(); d = max(v.co.dot(n) for v in bm.verts) * r.uniform(.55, .85)
        g = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=n * d, plane_no=n, clear_outer=True)
        bmesh.ops.holes_fill(bm, edges=bm.edges, sides=0)
    me = bpy.data.meshes.new("k"); bm.to_mesh(me); bm.free(); o = link(bpy.data.objects.new("k", me)); me.materials.append(slot(mat)); fix_normals(o); box_uv(o); return o


def jagged(r, a, b, y0, amp, step=.32):
    pts, x = [], a
    y = y0
    while x < b:
        pts.append((x, y)); x += step * r.uniform(.5, 1.6); y = np.clip(y + r.normal(0, amp), .7, 2.95)
        if r.random() < .6: pts.append((pts[-1][0] + .015, float(y)))
    return pts


def ruin():
    r = np.random.default_rng(9); P = []
    W, D = 14.0, 12.0
    def broken(length, holes, start):
        top = jagged(r, -length / 2, length / 2, start, .26)
        o = side([(-length / 2, 0), (length / 2, 0), (length / 2, float(top[-1][1]))] + [(float(a), float(b)) for a, b in top[::-1]], .15, "PlasterBurnt", 0)
        for z in holes: cut(o, side([(z - 1.0, 1.1), (z + 1.0, 1.1), (z + 1.0, 2.2), (z - 1.0, 2.2)], .5, "PlasterBurnt", 0))
        bevel(o, .010, 1); box_uv(o); return o
    for s in (-1, 1): P.append(move(broken(D, (-3.6, 0, 3.6), 2.5), (6.85 * s, 0, 0)))
    for s in (-1, 1): P.append(move(broken(W - .6, (-4.8, -1.4, 1.9, 5.0), 2.3 if s < 0 else 2.7), (0, 0, 5.85 * s), (0, 90, 0)))
    h, at = heap(13.2, 11.2, 2.0, 3, "RubbleBurnt", .17, .16); P.append(h)
    for i in range(170):
        x, z = r.uniform(-6.3, 6.3), r.uniform(-5.3, 5.3); k = chunk(r, (r.uniform(.12, .55), r.uniform(.08, .22), r.uniform(.12, .40)), ("PlasterBurnt", "Concrete", "Block")[r.integers(0, 3)])
        P.append(move(k, (x, at(x, z) + .02, z), tuple(r.uniform(-40, 40, 3))))
    for i in range(16):                                             # 무너진 지붕 뼈대
        x, z = r.uniform(-4.5, 4.5), r.uniform(-4, 4); L = r.uniform(2.4, 5.5); an = r.uniform(0, 180); el = r.uniform(-34, 34)
        P.append(cube((x, at(x, z) + .35 + abs(el) * .012, z), (.09, .16, L), "WoodBurnt", .01, (el, an, r.uniform(-20, 20))))
    for i in range(26):
        x, z = r.uniform(-5.5, 5.5), r.uniform(-4.8, 4.8)
        o = cube((0, 0, 0), (r.uniform(.6, 1.0), .012, r.uniform(.8, 1.8)), "RoofBurnt", 0); P.append(move(o, (x, at(x, z) + .14, z), (r.uniform(-35, 35), r.uniform(0, 180), r.uniform(-30, 30))))
    for i in range(9):
        x, z = r.uniform(-5, 5), r.uniform(-4, 4); p0 = Vector((x, at(x, z), z)); pts = [p0]
        d = Vector((r.normal(0, .5), 1, r.normal(0, .5)))
        for _ in range(7): d = (d + Vector(r.normal(0, .32, 3))).normalized(); pts.append(pts[-1] + d * .22)
        P.append(pipe([tuple(p) for p in pts], .007, "MetalRust", 6))
    for i in range(80):                                             # 바깥으로 쏟아진 잔해
        a = r.uniform(0, 4); s = r.normal(.55, .5)
        x, z = ((-7 - abs(s), r.uniform(-6, 6)), (7 + abs(s), r.uniform(-6, 6)), (r.uniform(-7, 7), -6 - abs(s)), (r.uniform(-7, 7), 6 + abs(s)))[int(a)]
        q = r.uniform(.05, .26); P.append(move(chunk(r, (q * 1.4, q * .8, q), ("PlasterBurnt", "Concrete", "Block")[r.integers(0, 3)]), (x, q * .22, z), tuple(r.uniform(-30, 30, 3))))
    done("BarracksRuin", P, 35, .30)


def rubble():
    for i, (w, d, h) in enumerate(((2.2, 1.6, .42), (3.2, 2.4, .30))):
        r = np.random.default_rng(60 + i); o, at = heap(w, d, h, 60 + i, "Rubble", .10, .05); P = [o]
        for k in range(70):
            x, z = r.normal(0, w * .28), r.normal(0, d * .28); q = r.uniform(.05, .30)
            y = at(x, z) if abs(x) < w / 2 and abs(z) < d / 2 else 0
            P.append(move(chunk(r, (q * 1.35, q * .7, q * .8), ("Block", "Concrete")[r.integers(0, 2)]), (x, y + q * .15, z), tuple(r.uniform(-45, 45, 3))))
        done(f"Rubble{'AB'[i]}", P, 35)


# ------------------------------------------------------------------ 소품
def sandbags():
    for name, width in (("SandbagA", 3.0), ("SandbagB", 3.0)):
        r = np.random.default_rng(len(name) + ord(name[-1])); V, F, UV = [], [], []
        nu, nv = 16, 10; rows, n = 5, 5; w = width / n
        for row in range(rows):
            for i in range(n + (1 if row % 2 else 0)):
                for dz in (-1, 1):
                    L = w * 1.06; x = -width / 2 + w * (i + (.5 if row % 2 == 0 else 0))
                    if row % 2 and i in (0, n): L *= .58; x += (.14 if i == 0 else -.14)
                    hx, hy, hz = L / 2, .150, .185 - row * .006; yaw = r.normal(0, 4); tilt = r.normal(0, 2.5); seed = int(r.integers(0, 1 << 20))
                    c = np.array([x + r.normal(0, .012), .125 + row * .235 + r.normal(0, .005), dz * (.165 - row * .008) + r.normal(0, .012)])
                    a = np.linspace(-1, 1, nu + 1); b = np.linspace(0, 2 * math.pi, nv + 1)
                    A, B = np.meshgrid(a, b, indexing="ij")
                    fat = np.clip(1 - np.abs(A) ** 3.2, 0, 1) ** .42
                    cy, cz = np.sin(B), np.cos(B); e = .72
                    py = np.sign(cy) * np.abs(cy) ** e * hy * fat; pz = np.sign(cz) * np.abs(cz) ** e * hz * (.22 + .78 * fat)
                    px = A * hx * (1 + .035 * np.cos(B * 2))
                    q = np.stack([px, py, pz], -1).astype(np.float32); o = np.array([seed % 97, seed % 53, seed % 31], np.float32)
                    bump = noise3(q + o, .55, 3.0, 5, 64) * .012 + noise3(q + o, .16, 2.4, 6, 64) * .0042 * fat
                    q *= (1 + bump / .15)[..., None]; q[..., 1] -= .022 * (A * 1.0) ** 2 * (1 if row else .3)
                    q[..., 1] = np.where(q[..., 1] < -.118, -.118 + (q[..., 1] + .118) * .25, q[..., 1])
                    m = np.array(rotation(tilt, yaw, r.normal(0, 3)))[:3, :3]
                    base = len(V); pts = [Vector(m @ np.array(U(*p))) + U(*c) for p in q.reshape(-1, 3)]; V += pts
                    for u in range(nu):
                        for v in range(nv):
                            i0 = base + u * (nv + 1) + v; F.append((i0, i0 + 1, i0 + nv + 2, i0 + nv + 1))
                            UV += [((u + du) * L / nu + seed % 7 * .13, (v + dv) * .85 / nv + seed % 11 * .07) for du, dv in ((0, 0), (0, 1), (1, 1), (1, 0))]
        o = mesh_object(name, V, F, slot("Burlap")); o.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(UV, np.float32).ravel())
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
        o.data.shade_smooth(); export(name, with_lod(o, .16))


def drum():
    prof = [(0, .02), (.28, .02), (.285, 0), (.298, 0), (.298, .03), (.29, .04), (.29, .38), (.297, .395), (.302, .41), (.297, .425), (.29, .44), (.29, .80), (.297, .815), (.302, .83), (.297, .845), (.29, .86), (.29, 1.20), (.298, 1.21), (.298, 1.24), (.286, 1.24), (.283, 1.222), (0, 1.226)]
    P = [spin([(a * 1.12, b) for a, b in prof], "MetalDrum", 40)]
    P.append(move(spin([(0, .022), (.030, .022), (.036, .015), (.036, 0)], "MetalGray", 16), (.2, 1.224, 0))); P.append(move(spin([(0, .016), (.016, .016), (.02, .01), (.02, 0)], "MetalGray", 12), (-.2, 1.224, .05)))
    done("Drum", P, 35)


def crate():
    P = []; r = np.random.default_rng(3); n = 6; w = 1 / n
    for face in range(6):
        for i in range(n):
            o = cube((0, 0, 0), (w - .006, .955, .022), "Wood", .003); o.data.uv_layers[0].data.foreach_set("uv", (np.array([l.uv for l in o.data.uv_layers[0].data], np.float32) + np.array([(face * 3 + i) * w, face * .37])).astype(np.float32).ravel())
            move(o, (-.5 + w * (i + .5), 0, -.468 + r.uniform(-.002, .002)), (0, 0, r.normal(0, .25)))
            P.append(move(o, (0, .5, 0), ((0, 0, 0), (0, 90, 0), (0, 180, 0), (0, 270, 0), (90, 0, 0), (-90, 0, 0))[face]))
        F = [cube((0, y, -.489), (1.0, .10, .022), "Wood", .003) for y in (-.45, .45)] + [cube((x, 0, -.489), (.10, .80, .022), "Wood", .003) for x in (-.45, .45)]
        if face < 4: F.append(cube((0, 0, -.488), (.10, 1.12, .020), "Wood", .003, (0, 0, 45)))
        P += [move(o, (0, .5, 0), ((0, 0, 0), (0, 90, 0), (0, 180, 0), (0, 270, 0), (90, 0, 0), (-90, 0, 0))[face]) for o in F]
    done("Crate", P, lod=.15)


def ammo_crate():
    P = [cube((0, .22, 0), (.78, .40, .46), "WoodGreen", .006), cube((0, .455, 0), (.80, .07, .48), "WoodGreen", .006)]
    for x in (-.30, .30):
        P.append(cube((x, .23, 0), (.07, .46, .485), "WoodGreen", .005)); P.append(cube((x, .495, 0), (.07, .02, .485), "WoodGreen", .004))
        for z in (-.246,): P.append(cube((x * .55, .40, z), (.045, .10, .012), "MetalGray", .003)); P.append(cube((x * .55, .385, z - .010), (.03, .035, .02), "MetalGray", .004))
    for s in (-1, 1):
        P.append(cube((.40 * s, .28, 0), (.025, .05, .36), "WoodGreen", .005)); P.append(pipe([(.415 * s, .27, -.12), (.44 * s, .22, -.08), (.45 * s, .195, 0), (.44 * s, .22, .08), (.415 * s, .27, .12)], .010, "Rope", 8))
    P.append(text("5.56mm 보통탄", .062, (0, .24, -.2345), "SignYellow")); P.append(text("840발", .05, (0, .155, -.2345), "SignYellow"))
    done("AmmoCrate", P)


def coil():
    """담 위에 얹는 윤형 철조망 4 m."""
    n, k = 13, 20; pts = []
    r = np.random.default_rng(4)
    for i in range(n * k + 1):
        t = i / k; a = 2 * math.pi * t; R_ = .23 + .012 * math.sin(t * 2.3)
        pts.append((-2 + 4 * t / n + .035 * math.sin(a * .5), .24 + R_ * math.sin(a), R_ * math.cos(a)))
    P = [pipe(pts, .0028, "MetalRust", 4)]
    for i in range(0, len(pts) - 1, 3):
        a, b = Vector(pts[i]), Vector(pts[i + 1]); d = (b - a).normalized(); s = d.orthogonal().normalized(); q = 6.28 * r.random(); s = s * math.cos(q) + d.cross(s) * math.sin(q)
        P.append(mesh_object("barb", [U(*(a - s * .022)), U(*(a + s * .022 + d * .004)), U(*(a + d * .008))], [(0, 1, 2)], slot("MetalRust"))); box_uv(P[-1])
    for y in (.06, .30): P.append(pipe([(-2, y, 0), (0, y - .015, 0), (2, y, 0)], .0022, "MetalRust", 4))
    for x in (-2, 0): P.append(cube((x, .20, 0), (.035, .42, .035), "MetalRust", .004))
    done("Coil", P)


def shed():
    """사대 지붕과 기둥, 사격대. 원점 (-2, 0, 0) 기준."""
    P = []; r = np.random.default_rng(8)
    for x in (-9.5, -2.0, 5.5):
        P.append(cube((x, 1.52, 3.2), (.12, 3.04, .12), "MetalGreen", .006)); P.append(cube((x, .02, 3.2), (.30, .04, .30), "Concrete", .006)); P.append(cube((x, 1.62, -3.2), (.12, 3.25, .12), "MetalGreen", .006))
        P.append(cube((x, 3.12, 0), (.08, .16, 6.9), "MetalGreen", .006, (1.9, 0, 0))); P.append(bar((x, 2.45, 3.2), (x, 3.05, 2.5), .025, "MetalGreen"))
    for z in (-3.1, -1.6, -.1, 1.4, 2.9): P.append(cube((0, 3.24 - z * .033, z), (20, .06, .05), "MetalGray", .004))
    n = 20 * 10; V, F, UV = [], [], []
    for i in range(n + 1):
        x = -10 + 20 * i / n; k = i % 4; h = .022 if k in (0, 1) else 0
        for z in (-3.55, 3.55): V.append(U(x, 3.285 - z * .033 + h, z)); UV.append((x, z))
    F = [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n)]
    o = mesh_object("sheet", V, F, slot("MetalSheet")); lay = o.data.uv_layers.new(name="UVMap"); lay.data.foreach_set("uv", np.array([UV[l.vertex_index] for l in o.data.loops], np.float32).ravel()); P.append(o)
    # 사격대: 콘크리트 받침 위 나무판
    cx = -1.25
    P.append(cube((cx, .44, 3), (15.4, .88, .52), "Concrete", .02, segs=2))
    for i in range(5): P.append(cube((cx - 6.2 + i * 3.1, .945, 3), (3.09, .06, .70), "Wood", .006))
    done("RangeShed", P); P = []                    # 번호판은 얇아 빛을 굽지 않고 따로 둔다
    for i in range(6):
        x = cx - 6.4 + i * 2.55; P.append(cube((x, .55, 2.735), (.36, .26, .012), "SignWhite", .003)); P.append(text(str(6 - i), .20, (x, .55, 2.727), "SignBlack"))
    done("RangeNumbers", P)


def target():
    P = [cube((0, .95, 0), (.50, .80, .018), "TargetPaper", .003), cube((0, 1.48, 0), (.24, .30, .018), "TargetPaper", .02)]
    for x in (-.16, .16): P.append(cube((x, .62, .022), (.04, 1.24, .025), "Wood", .003))
    P.append(cube((0, .72, .022), (.46, .05, .02), "Wood", .003))
    ring = lambda q, m, z: mesh_object("o", [U(q * math.cos(a) * .82, 1.02 + q * math.sin(a), z) for a in np.linspace(0, 2 * math.pi, 40, endpoint=False)], [tuple(range(40))], slot(m))
    for q, m, z in ((.20, "SignBlack", -.0100), (.192, "TargetPaper", -.0104), (.13, "SignBlack", -.0108), (.122, "TargetPaper", -.0112), (.06, "SignBlack", -.0116)):
        o = ring(q, m, z); box_uv(o); bm = bmesh.new(); bm.from_mesh(o.data)
        for f in bm.faces:
            if f.normal.dot(U(0, 0, -1)) < 0: f.normal_flip()
        bm.to_mesh(o.data); bm.free(); P.append(o)
    done("Target", P)


def truck():
    P = []; G = "MetalGreen"
    for x in (-.40, .40): P.append(cube((x, .86, .1), (.09, .20, 7.0), "Dark", .006))
    for z in (-2.9, -1.6, .2, 1.6, 3.2): P.append(cube((0, .86, z), (.8, .12, .09), "Dark", .006))
    P.append(side([(3.86, .98), (3.90, 1.60), (3.82, 1.68), (2.55, 1.80), (2.55, .98)], .62, G, .04, segs=3))                 # 보닛
    P.append(side([(2.60, .95), (2.60, 1.78), (2.42, 1.84), (2.18, 2.50), (2.05, 2.56), (1.16, 2.56), (1.08, 2.48), (1.08, .95)], 1.06, G, .045, segs=3))
    for s in (-1, 1):
        P.append(side([(2.32, 1.86), (2.10, 2.42), (1.30, 2.42), (1.30, 1.86)], .012, "GlassDark", .004, 1.058 * s)); P.append(side([(2.44, 1.02), (2.44, 1.80), (1.22, 1.80), (1.22, 1.02)], .012, G, .008, 1.066 * s))
        P.append(cube((1.085 * s, 1.62, 1.38), (.03, .03, .13), "Dark", .006)); P.append(bar((1.09 * s, 1.95, 2.40), (1.34 * s, 2.05, 2.52), .010, "Dark")); P.append(cube((1.36 * s, 2.08, 2.52), (.16, .26, .03), "Dark", .010))
        # 앞바퀴 덮개
        arch = [(2.6 + .66 * math.cos(a), .50 + .66 * math.sin(a)) for a in np.linspace(math.radians(8), math.radians(172), 15)]
        P.append(side(arch + [(z * .93 + 2.6 * .07, y * .93 + .5 * .07) for z, y in arch[::-1]], (.60, 1.12) if s > 0 else (-1.12, -.60), G, .012)); P.append(cube((.86 * s, 1.155, 2.62), (.50, .03, .72), G, .012))
        P.append(cube((.90 * s, .55, 1.55), (.40, .04, .50), "Dark", .008)); P.append(cube((.80 * s, .72, .60), (.36, .42, 1.0), G if s > 0 else "Dark", .05, segs=3))
        lamp = spin([(0, .05), (.075, .045), (.085, .02), (.095, 0), (.095, -.08), (0, -.08)], "Dark", 20); P.append(move(lamp, (.80 * s, 1.30, 3.30), (90, 0, 0))); g = spin([(0, .062), (.05, .058), (.078, .046)], "GlassLamp", 20); P.append(move(g, (.80 * s, 1.30, 3.30), (90, 0, 0)))
        P.append(cube((.72 * s, 1.18, 3.20), (.30, .20, .10), G, .02)); P.append(cube((.98 * s, .98, 3.28), (.12, .08, .05), "SignYellow", .012))
    P.append(side([(2.415, 1.90), (2.20, 2.44), (2.19, 2.44), (2.405, 1.90)], .92, "GlassDark", .002)); P.append(cube((0, 2.17, 2.315), (.05, .60, .05), G, .008, (-21.7, 0, 0)))
    for i in range(9): P.append(cube((-.44 + i * .11, 1.30, 3.905), (.030, .52, .03), G, .006))
    P.append(cube((0, 1.30, 3.88), (1.02, .60, .02), "Dark", .004)); P.append(cube((0, .84, 4.02), (2.24, .24, .11), G, .02, segs=2))
    for x in (-.5, .5): P.append(pipe([(x, .84, 4.07), (x, .80, 4.16), (x, .72, 4.16), (x, .70, 4.07)], .018, "Dark"))
    P.append(cube((0, .86, 4.080), (.52, .13, .008), "SignWhite", .003)); P.append(text("27 육 0451", .085, (0, .86, 4.086), "SignBlack", (0, 180, 0)))
    # 적재함
    P.append(cube((0, 1.10, -1.15), (2.34, .10, 4.40), G, .010)); 
    for s in (-1, 1):
        P.append(cube((1.16 * s, 1.42, -1.15), (.045, .56, 4.40), G, .008))
        for i in range(6): P.append(cube((1.195 * s, 1.40, -3.2 + i * .82), (.04, .60, .07), G, .008))
        P.append(cube((1.19 * s, 1.68, -1.15), (.05, .06, 4.44), G, .008)); P.append(cube((1.19 * s, 1.16, -1.15), (.05, .06, 4.44), G, .008))
        P.append(cube((1.0 * s, .62, -2.98), (.42, .46, .015), "Rubber", .003)); P.append(cube((.92 * s, 1.0, -3.42), (.18, .10, .05), "GlassRed", .012))
    P.append(cube((0, 1.42, -3.35), (2.30, .56, .045), G, .008)); P.append(cube((0, 1.42, 1.05), (2.30, .56, .045), G, .008))
    # 천막: 활대 사이가 처진 천
    nz, na = 56, 26; V, F, UV = [], [], []
    for i in range(nz + 1):
        z = 1.08 - 4.46 * i / nz; bow = abs(math.sin(math.pi * i / nz * 5)); 
        for k in range(na + 1):
            t = k / na * 2 - 1; a = abs(t)
            if a > .52: x, y = 1.20, 1.50 + (1 - a) / .48 * 1.02
            else: q = a / .52; ang = q * math.pi / 2; x, y = 1.20 * math.sin(ang) ** .62, 2.52 + .42 * math.cos(ang) ** .75
            x = math.copysign(x, t); sag = bow * (.050 if a < .5 else .030)
            V.append((x * (1 - sag * .8), y - sag * (1.1 if a < .5 else 0), z)); UV.append((z, t * 2.6))
    v = np.array(V, np.float32); nz_ = noise3(v, 1.6, 3.2, 12, 64) * .016 + noise3(v * np.array([1, .45, 1], np.float32), .5, 2.8, 13, 64) * .006
    c = v - np.array([0, 2.0, 0]) * [0, 1, 0]; c[:, 2] = 0; c /= np.linalg.norm(c, axis=1, keepdims=True); v += c * nz_[:, None]
    F = [(i * (na + 1) + k, i * (na + 1) + k + 1, (i + 1) * (na + 1) + k + 1, (i + 1) * (na + 1) + k) for i in range(nz) for k in range(na)]
    o = mesh_object("tilt", [U(*p) for p in v], F, slot("Canvas")); lay = o.data.uv_layers.new(name="UVMap"); lay.data.foreach_set("uv", np.array([UV[l.vertex_index] for l in o.data.loops], np.float32).ravel())
    bm = bmesh.new(); bm.from_mesh(o.data)
    for f in bm.faces:
        cc = f.calc_center_median(); 
        if f.normal.dot(cc - Vector((0, cc.y, 2.0))) < 0: f.normal_flip()
    bm.to_mesh(o.data); bm.free(); P.append(o)
    for z, dark in ((1.06, False), (-3.33, True)):                 # 앞뒤 막음
        m = [v[(0 if z > 0 else nz) * (na + 1) + k] for k in range(na + 1)]; q = mesh_object("end", [U(p[0] * .985, p[1] - .01, z) for p in m], [tuple(range(na + 1))], slot("Dark" if dark else "Canvas")); box_uv(q); P.append(q)
        bm = bmesh.new(); bm.from_mesh(q.data)
        for f in bm.faces:
            if f.normal.dot(U(0, 0, z)) < 0: f.normal_flip()
        bm.to_mesh(q.data); bm.free()
    fl = cube((.62, 2.05, -3.40), (1.05, 1.15, .03), "Canvas", .012, (4, 0, 2)); P.append(fl)
    # 바퀴
    def wheel():
        """y축 회전체로 만든 바퀴. 놓을 때 눕힌다."""
        t = [(.26, -.10), (.30, -.135), (.40, -.15), (.462, -.135), (.478, -.10), (.478, .10), (.462, .135), (.40, .15), (.30, .135), (.26, .10)]
        W = [spin(t, "Rubber", 44)]
        for k in range(22):
            for s in (-1, 1):
                a = 360 * (k + (.5 if s > 0 else 0)) / 22; q = math.radians(a)
                b = cube((0, 0, 0), (.055, .115, .030), "Rubber", .006, (0, 0, 24 * s))
                W.append(move(b, (.482 * math.sin(q), .062 * s, .482 * math.cos(q)), (0, a, 0)))
        W.append(spin([(0, .02), (.09, .02), (.10, 0), (.17, -.03), (.22, .02), (.255, .09), (.268, .10), (.268, -.10), (.20, -.10), (0, -.10)], "MetalGreen", 32))
        for k in range(8):
            a = k * math.pi / 4; W.append(move(spin([(0, .022), (.012, .022), (.015, 0)], "Dark", 8), (.135 * math.cos(a), -.004, .135 * math.sin(a))))
        return W
    base = join("wheel", wheel()); smooth(base, 40)
    for z in (2.6, -.9, -2.3):
        for s in (-1, 1):
            for dx in ((1.0,) if z > 0 else (1.02, .70)):
                o = link(bpy.data.objects.new("w", base.data.copy())); P.append(move(o, (dx * s, .485, z), (float(z * 40), 0, -90 * s)))
        P.append(bar((-.95, .485, z), (.95, .485, z), .06, "Dark", 12)); P.append(cube((0, .485, z), (.30, .28, .26), "Dark", .06, segs=3))
    bpy.data.objects.remove(base)
    done("Truck", P, lod=.16)


def guardpost():
    P = []; w = 2.4
    for x, z, s in ((-1.14, 0, (.12, 2.6, 2.4)), (1.14, 0, (.12, 2.6, 2.4)), (0, 1.14, (2.16, 2.6, .12)), (0, -1.14, (2.16, 2.6, .12))):
        o = cube((x, 1.3, z), s, "Plaster", 0)
        if x: cut(o, cube((x, 1.62, 0), (.6, .95, 1.5), "Plaster", 0))
        elif z < 0: cut(o, cube((-.35, 1.05, z), (.82, 2.12, .6), "Plaster", 0)); cut(o, cube((.62, 1.62, z), (.62, .95, .6), "Plaster", 0))
        else: cut(o, cube((0, 1.62, z), (1.5, .95, .6), "Plaster", 0))
        bevel(o, .008, 1); box_uv(o); P.append(o)
    for x in (-1.14, 1.14):
        for z in (-.75, 0, .75): P.append(cube((x, 1.62, z), (.05, .95, .04), "MetalAlu", .003))
        for y in (1.16, 2.08): P.append(cube((x, y, 0), (.06, .04, 1.5), "MetalAlu", .003))
    for x in (-.75, 0, .75): P.append(cube((x, 1.62, 1.14), (.04, .95, .05), "MetalAlu", .003))
    P.append(cube((0, 2.70, 0), (3.0, .14, 3.0), "Concrete", .02, segs=2)); P.append(cube((0, 2.79, 0), (2.9, .02, 2.9), "RoofCap", .004)); P.append(cube((0, .06, 0), (2.6, .12, 2.6), "Concrete", .015)); P.append(cube((.3, .95, .85), (1.5, .04, .5), "WoodPaint", .006))
    P.append(cube((.15, 2.42, -1.215), (1.3, .26, .02), "SignWhite", .003)); P.append(text("위 병 소", .18, (.15, 2.42, -1.227), "SignBlack"))
    done("Guardpost", P)


def gate():
    """정문 철문 한 짝 (3.6 m)."""
    P = [bar((0, y, .0), (3.6, y, 0), .028, "MetalGreen", 10) for y in (.15, 1.15, 2.1)] + [bar((x, .15, 0), (x, 2.1, 0), .028, "MetalGreen", 10) for x in (.03, 3.57)]
    for i in range(23): P.append(bar((.18 + i * .147, .15, 0), (.18 + i * .147, 2.28, 0), .010, "MetalGreen", 6))
    P.append(cube((1.8, 1.30, -.04), (1.3, .62, .015), "SignWhite", .004)); P.append(text("정 지", .26, (1.8, 1.40, -.050), "SignRed")); P.append(text("출입증 확인", .11, (1.8, 1.13, -.050), "SignBlack"))
    done("Gate", P)


def pole():
    P = [move(spin([(.165, 0), (.105, 9.0), (0, 9.02)], "Concrete", 18), (0, 0, 0))]
    P.append(cube((0, 8.35, 0), (1.9, .09, .09), "MetalGray", .008)); P.append(cube((0, 7.55, 0), (1.3, .08, .08), "MetalGray", .008))
    for x in (-.85, -.35, .35, .85): P.append(move(spin([(0, .16), (.028, .15), (.05, .11), (.03, .09), (.05, .05), (.03, .03), (.02, 0)], "MetalWhite", 12), (x, 8.39, 0)))
    P.append(move(spin([(0, .72), (.20, .70), (.23, .64), (.23, .06), (.20, 0), (0, 0)], "MetalGray", 20), (.42, 6.35, 0))); P.append(cube((.2, 6.7, 0), (.3, .06, .10), "MetalGray", .006))
    P.append(pipe([(0, 6.0, 0), (-.7, 6.35, 0), (-1.3, 6.42, 0)], .024, "MetalGray", 8)); P.append(side([(-.10, 0), (.10, 0), (.06, .10), (-.06, .10)], (-.28, .28), "MetalGray", .01)); move(P[-1], (-1.5, 6.37, 0), (0, 90, 0)); 
    for i in range(10): P.append(cube(((-1) ** i * .17, 2.2 + i * .42, 0), (.18, .018, .018), "MetalGray", .003))
    done("Pole", P)


def smallthings():
    # 붕대 상자, 보조 배터리, 휴대폰
    P = [cube((0, 0, 0), (.24, .12, .16), "OliveCloth", .012, segs=3), cube((0, .062, 0), (.20, .004, .13), "OliveCloth", .002), cube((0, .066, 0), (.075, .003, .024), "SignRed", 0), cube((0, .066, 0), (.024, .003, .075), "SignRed", 0), cube((0, .01, -.082), (.10, .03, .006), "Dark", .003)]
    done("Bandage", P)
    P = [cube((0, 0, 0), (.075, .024, .15), "PhoneBody", .008, segs=4)] + [cube((-.02 + i * .009, .0125, .058), (.004, .001, .004), "LedGreen", 0) for i in range(4)] + [cube((.012, 0, -.0755), (.014, .006, .002), "Dark", .001)]
    P.append(pipe([(.012, 0, -.076), (.014, -.002, -.10), (.05, -.010, -.13), (.10, -.011, -.10), (.11, -.011, -.02)], .0022, "Dark", 6)); done("PowerBank", P)
    P = [cube((0, 0, 0), (.0745, .158, .0085), "PhoneBody", .0040, segs=4), cube((0, 0, -.0043), (.0705, .1535, .0006), "PhoneGlass", .0002)]
    P += [cube((.0376, .03, 0), (.001, .02, .003), "PhoneBody", .0004), cube((-.0376, .035, 0), (.001, .035, .003), "PhoneBody", .0004)]
    done("Phone", P)


def radio():
    """등에 메는 무전기. 상표와 모델명은 넣지 않는다. 앞면이 -z."""
    P = [cube((0, .165, 0), (.27, .33, .10), "MetalGreen", .010, segs=3), cube((0, .335, 0), (.25, .012, .085), "MetalGreen", .004), cube((0, .235, -.052), (.235, .165, .008), "Dark", .003)]
    P += [cube((-.045, .275, -.057), (.11, .040, .004), "GlassDark", .001)] + [cube((-.085 + .026 * i, .275, -.0592), (.014, .024, .0006), "LedGreen", 0) for i in range(4)]
    for x, y, q in ((.075, .272, .019), (.075, .205, .015), (.030, .205, .012), (-.012, .205, .012)):
        P.append(move(spin([(0, .024), (q * .82, .023), (q * .95, .018), (q, 0), (0, 0)], "Dark", 18), (x, y, -.056), (-90, 0, 0))); P.append(cube((x, y + q * .55, -.0805), (.0022, q * .6, .001), "SignWhite", 0))
    for i in range(6): P.append(cube((-.072, .185 + i * .009, -.0572), (.062, .003, .002), "MetalGray", 0))
    P += [cube((0, .075, -.051), (.22, .095, .006), "MetalGreen", .004)] + [cube((x, .125, -.056), (.026, .035, .010), "MetalGray", .003) for x in (-.09, .09)] + [cube((.02, .075, -.0545), (.085, .034, .001), "SignYellow", 0)]
    P.append(text("통신반 2", .019, (.02, .075, -.0556), "SignBlack"))
    P += [bar((-.105, .335, .01), (-.105, .375, .01), .011, "Dark", 14), bar((-.105, .375, .01), (-.112, .98, .02), .0032, "Dark", 8)]
    # 송수화기와 꼬인 줄: 앞에 내려놓았다
    P += [cube((.13, .021, -.205), (.050, .036, .20), "Dark", .012, (0, 24, 0), 3), cube((.098, .018, -.280), (.058, .036, .055), "Dark", .014, (0, 24, 0), 3), cube((.163, .018, -.130), (.058, .036, .055), "Dark", .014, (0, 24, 0), 3)]
    a, b = np.array((.105, .115, -.056)), np.array((.175, .022, -.115)); pts = []
    for i in range(161):
        t = i / 160; c = a + (b - a) * t + np.array((.055 * math.sin(math.pi * t), -.055 * math.sin(math.pi * t), -.03 * math.sin(math.pi * t))); w = 2 * math.pi * t * 20; pts.append((c[0] + .008 * math.cos(w), max(.010, c[1] + .008 * math.sin(w)), c[2] + .003 * math.sin(w)))
    P.append(pipe(pts, .0022, "Dark", 5)); done("Radio", P, 50)


def backpack():
    """침대 옆에 세워 둔 전투 배낭. 앞면이 -z, 바닥이 0."""
    P = []; r = np.random.default_rng(12)
    def bag(s, c, seed, rot=(0, 0, 0), mat="OliveCloth"):
        o = cushion(s, seed, .010); o.data.materials.clear(); o.data.materials.append(slot(mat))
        m = o.modifiers.new("s", "SUBSURF"); m.levels = 1; apply_mods(o); me = o.data             # 당겨지고 눌린 천 주름
        v = np.array([q.co for q in me.vertices], np.float32); n = np.array([q.normal for q in me.vertices], np.float32); q = v + seed
        fold = 1 - np.abs(lumps(q * np.array([1, 1, .4], np.float32), .42, seed))
        v += n * (np.clip(fold, 0, 1) ** 3 * .010 - .004)[:, None]; me.vertices.foreach_set("co", v.ravel()); me.update(); P.append(move(o, c, rot))
    bag((.40, .52, .24), (0, .265, 0), 41); bag((.42, .16, .27), (0, .535, -.005), 42, (6, 0, 0)); bag((.26, .24, .11), (0, .20, -.155), 43); bag((.12, .26, .15), (-.235, .21, -.01), 44); bag((.12, .26, .15), (.235, .21, -.01), 45)
    bag((.50, .15, .15), (0, .69, .0), 46, (0, 3, 0), "Blanket")
    for x in (-.11, .11):
        P.append(side([(-.128, .615), (-.150, .53), (-.136, .44), (-.128, .36), (-.120, .36), (-.128, .44), (-.140, .53), (-.120, .615)], .013, "Dark", .002, x)); P.append(cube((x, .455, -.142), (.036, .026, .012), "MetalGray", .004, (-6, 0, 0)))
        P.append(pipe([(x, .60, -.05), (x, .655, -.078), (x, .71, -.080), (x, .762, -.045), (x, .772, .0), (x, .758, .05), (x, .70, .081), (x, .62, .06)], .0075, "Dark", 6))
        P.append(pipe([(x, .52, .11), (x * 1.1, .50, .19), (x * 1.25, .32, .20), (x * 1.1, .10, .12)], .017, "OliveCloth", 8))
    P.append(pipe([(-.05, .60, .10), (-.03, .66, .13), (.03, .66, .13), (.05, .60, .10)], .010, "Dark", 6))
    o = join("Backpack", P); m = o.modifiers.new("d", "DECIMATE"); m.ratio = .30; apply_mods(o); done("Backpack", [o], 60, .2)


ALL = dict(radio=radio, backpack=backpack, barracks=barracks, bed=bed, locker=locker, ruin=ruin, rubble=rubble, sandbags=sandbags, drum=drum, crate=crate, ammo=ammo_crate, coil=coil,
           shed=shed, target=target, truck=truck, guardpost=guardpost, gate=gate, pole=pole, small=smallthings)

PV = dict(Plaster="Plaster", PlasterBurnt="Plaster", Concrete="Concrete", Block="Block", Rubble="Dirt", RubbleBurnt="Dirt", RoofGeo="Concrete", Roof="Roof", RoofCap="Concrete", RoofBurnt="Metal", Wood="Wood", WoodGreen="Wood", WoodDark="Wood", WoodBurnt="Wood",
          MetalGreen="Metal", MetalGray="Metal", MetalDrum="Metal", MetalSheet="Metal", MetalRust="Metal", OliveCloth="Canvas", MetalWhite="Metal", MetalAlu="Metal", Canvas="Canvas", Burlap="Burlap", Terrazzo="Terrazzo", Ceiling="Plaster", WoodPaint="Plaster", Mattress="Canvas", Blanket="Canvas")
TILE = dict(Plaster=3.2, Concrete=3, Block=1.6, Dirt=4, Roof=2.08, Wood=1.2, Metal=2, Canvas=.8, Burlap=.5, Terrazzo=2)
TINT = dict(OliveCloth=(.38, .42, .27), MetalGreen=(.20, .24, .14), MetalDrum=(.42, .22, .12), MetalGray=(.55, .57, .55), Canvas=(.42, .43, .28), Blanket=(.30, .33, .22), WoodGreen=(.55, .65, .40), WoodBurnt=(.12, .11, .10), PlasterBurnt=(.38, .34, .30), RubbleBurnt=(.45, .4, .36), MetalRust=(.45, .28, .18), Mattress=(.9, .88, .8), WoodDark=(.35, .28, .22), RoofBurnt=(.35, .3, .28))


def preview():
    """모델을 한 자리에 놓고 찍는다. 재질은 게임 재질을 흉내 낸 것이다."""
    for m in list(bpy.data.materials):
        if "id" not in m: continue
        k = PV.get(m.name)
        m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); o = nt.nodes.new("ShaderNodeOutputMaterial"); p = nt.nodes.new("ShaderNodeBsdfPrincipled"); nt.links.new(p.outputs[0], o.inputs[0])
        if not k:
            c = dict(Glass=(.5, .55, .55), GlassDark=(.02, .025, .03), Rubber=(.02, .02, .02), Dark=(.03, .03, .03), SignWhite=(.7, .7, .66), SignRed=(.5, .03, .02), SignGreen=(.05, .14, .07), SignBlack=(.02, .02, .02), SignYellow=(.65, .45, .05), Paper=(.6, .58, .5), TargetPaper=(.55, .5, .38), Tube=(.7, .7, .68)).get(m.name, (.2, .2, .2))
            p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Roughness"].default_value = .15 if "Glass" in m.name else .6
            if m.name == "Glass": p.inputs["Alpha"].default_value = .35
            continue
        uv = nt.nodes.new("ShaderNodeUVMap"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (1 / TILE[k],) * 3; nt.links.new(uv.outputs[0], mp.inputs[0])
        def tex(s, data):
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(OUT, "Textures", f"{k}_{s}.png"), check_existing=True); t.image.alpha_mode = "CHANNEL_PACKED"
            if data: t.image.colorspace_settings.name = "Non-Color"
            nt.links.new(mp.outputs[0], t.inputs[0]); return t
        c = tex("Color", 0); mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"; mx.inputs[0].default_value = 1; nt.links.new(c.outputs[0], mx.inputs[6]); mx.inputs[7].default_value = (*TINT.get(m.name, (1, 1, 1)), 1); nt.links.new(mx.outputs[2], p.inputs["Base Color"])
        a = tex("Mask", 1); iv = nt.nodes.new("ShaderNodeMath"); iv.operation = "SUBTRACT"; iv.inputs[0].default_value = 1; nt.links.new(a.outputs[1], iv.inputs[1]); nt.links.new(iv.outputs[0], p.inputs["Roughness"])
        n = tex("Normal", 1); nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(n.outputs[0], nm.inputs[1]); nt.links.new(nm.outputs[0], p.inputs["Normal"])


def show(name, eye, target_, lens=35, **k):
    g = mesh_object("_floor", [(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [(0, 1, 2, 3)], slot("Rubble")); box_uv(g); preview()
    render(name, U(*eye), U(*target_), lens, **k)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    pv = "--show" in a; a = [n for n in a if n != "--show"]
    for n in a or ALL:
        reset(); ALL[n]()
        if pv:
            d = max(max(o.dimensions) for o in bpy.context.scene.objects); h = max(o.dimensions.z for o in bpy.context.scene.objects)
            show("w_" + n, (d * .95, h * .75 + .1, (-1 if n != "truck" else 1) * d * 1.05), (0, h * .42, 0), 40, size=(1100, 720), samples=20, sun=(58, 0, 160 if n != "truck" else 20), sky=.6)
