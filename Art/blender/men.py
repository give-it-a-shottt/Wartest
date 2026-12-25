"""로우폴리 사람. blender -b --factory-startup -P men.py -- <지금 모델 폴더> <낼 폴더> 이름 이름 ...
지금 모델의 뼈대와 이름을 그대로 두고 겉모양만 각진 조각으로 새로 짠다. 색은 작은 색판(이름_Color.png) 하나에서 면마다 한 칸씩 고른다.
몸 좌표: x 오른쪽, y 앞, z 위 (m). 블렌더에서는 (-x, -y, z)."""
import bpy, bmesh, math, random, sys, os, zlib, struct, json
from mathutils import Vector as V, Matrix, Euler, noise
SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]; WHO = sys.argv[sys.argv.index("--") + 3:]
HEAD = V((.018, .045, 1.483)); GROW = 1.06        # 눈 1654.7mm, 입 1576.3mm: FaceShapes와 같은 값
ARMY = ["565c49", "646a50", "474c3d", "726d55", "5d634c"]; FOE = ["73654d", "665a46", "7f6e53", "594f3d", "6c5f47"]
VEST, STRAP, BOOT, DARK, WHITE = "474e38", "30362a", "2b2723", "1c1b1d", "ece8e0"
SKIN = ["cf9f79", "c28e69", "b1795a", "d8ae8d", "a3704e", "bd8560"]
def rgb(h): return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
def hx(c): return "".join("%02x" % max(0, min(255, round(x * 255))) for x in c)
def shade(h, k): return hx(tuple(min(1, x * k) for x in rgb(h)))
def mix(a, b, t=.5): return hx(tuple(x + (y - x) * t for x, y in zip(rgb(a), rgb(b))))

class Body:
    def __init__(s, seed=0): s.v = []; s.w = []; s.f = []; s.c = []; s.seed = seed
    def add(s, vs, fs, col, w):
        n = len(s.v); vs = [V(x) for x in vs]; s.v += vs; s.w += (w if isinstance(w, list) else [w] * len(vs))
        for f in fs:
            c = col
            if isinstance(col, list): m = sum((vs[i] for i in f), V()) / len(f); t = noise.noise(m * 8.5 + V((s.seed * 3.7, 0, 0))) * .5 + .5; t = t * .8 + .1 + noise.noise(m * 23 + V((0, s.seed, 5))) * .16; c = col[max(0, min(len(col) - 1, int((t - .25) / .5 * len(col))))]
            s.f.append([n + i for i in f]); s.c.append(c)
    def loft(s, rings, col, w, cap=(True, True)):
        k = len(rings[0]); vs = [p for r in rings for p in r]; ws = [x for i, r in enumerate(rings) for x in [w[i] if isinstance(w, list) else w] * k]; fs = []
        for a in range(len(rings) - 1):
            for i in range(k):
                j = (i + 1) % k; q = [a * k + i, a * k + j, (a + 1) * k + j, (a + 1) * k + i]
                if isinstance(col, list): fs += [[q[0], q[1], q[2]], [q[0], q[2], q[3]]] if (i + a) % 2 else [[q[0], q[1], q[3]], [q[1], q[2], q[3]]]
                else: fs.append(q)
        if cap[0]: fs.append(list(range(k))[::-1])
        if cap[1]: fs.append([len(vs) - k + i for i in range(k)])
        s.add(vs, fs, col, ws)
    def tube(s, pts, radii, col, w, k=7, ref=V((0, 0, 1)), cap=(True, True), turn=.5):
        pts = [V(p) for p in pts]; rings = []; x = None
        for i, p in enumerate(pts):
            d = ((pts[i] - pts[i - 1]).normalized() if i else V()) + ((pts[i + 1] - pts[i]).normalized() if i < len(pts) - 1 else V()); d.normalize()
            if x is None: x = d.cross(ref); x = x if x.length > .1 else d.cross(V((1, 0, 0)))
            x = (x - d * x.dot(d)).normalized(); y = x.cross(d); r = radii[i]; a, b = r if isinstance(r, tuple) else (r, r)
            rings.append([p + x * math.cos(t) * a + y * math.sin(t) * b for t in [2 * math.pi * (j + turn) / k for j in range(k)]])
        s.loft(rings, col, w, cap)
    def box(s, c, size, col, w, rot=None, taper=1.):
        c = V(c); h = V(size) / 2; R = (rot if isinstance(rot, Matrix) else Euler([math.radians(x) for x in rot]).to_matrix()) if rot is not None else Matrix.Identity(3)
        vs = [c + R @ V((x * h.x * (taper if z > 0 else 1), y * h.y * (taper if z > 0 else 1), z * h.z)) for z in (-1, 1) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        s.add(vs, [[3, 2, 1, 0], [4, 5, 6, 7], [0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7]], col, w)
def oval(z, rx, yf, yb, cx=0, cy=0, k=8, sq=.78):
    out = []
    for i in range(k): t = 2 * math.pi * (i + .5) / k; c, n = math.cos(t), math.sin(t); c = math.copysign(abs(c) ** sq, c); n = math.copysign(abs(n) ** sq, n); out.append(V((cx + c * rx, cy + n * (yf if n > 0 else yb), z)))
    return out
def W(*a): return {a[i]: a[i + 1] for i in range(0, len(a), 2)}

def person(J, hands, L=0, wide=1., skin=0, hair="short", hairc="1f1b19", hat=None, brow=1., nose=1., jaw=1., eyes=None, beard=None, glasses=False, top=ARMY, legs=None, vest=False, pack=False, radio=False, medic=False, female=False, apron=None, smile=0., scarf=None, belly=0., rolled=False, belt=True, pads=False, patch=None, scar=False, goggles=False, mask=None, helmc=None, tie=None, seed=0, slim=1.):
    eyes = eyes or (1.14 if female else 1.); s = Body(seed); civ = legs is not None; legs = legs or top; sk = SKIN[skin]; sk2 = shade(sk, .86); w = wide * (.93 if female else 1); far = L >= 3; speck = L >= 4; k = 5 if speck else 6 if far else 8; hem = shade(top, .8) if isinstance(top, str) else top
    # ---- 다리: 허벅지, 무릎, 정강이, 장화
    for a, n in ((1, "R"), (-1, "L")):
        A, K, F = J["Thigh" + n], J["Shin" + n], J["Foot" + n]; T, S_, B = "Thigh" + n, "Shin" + n, "Foot" + n; side = V((a * .006, 0, 0)); lw = .5 + .5 * w; kk = 5 if far else 7
        pts = [A + V((0, 0, .03)), A.lerp(K, .22) + side, A.lerp(K, .62) + side, K + V((0, .006, .015)), K.lerp(F, .30) + V((0, -.012, 0)), K.lerp(F, .72)]; rr = [(.090 * w, .100), (.094 * w, .098), (.074 * lw, .078), (.062 * lw, .066), (.064 * lw, .068), (.060, .064)]
        ws = [W("Hips", .6, T, .4), W(T, 1), W(T, 1), W(T, .5, S_, .5), W(S_, 1), W(S_, 1)]
        if speck: pts, rr, ws = pts[::2] + pts[-1:], rr[::2] + rr[-1:], ws[::2] + ws[-1:]
        s.tube(pts, [(x * slim, y * slim) for x, y in rr], legs, ws, k=kk, ref=V((0, 1, 0)), cap=(False, True))
        if civ: s.tube([K.lerp(F, .68), F + V((0, 0, -.005))], [(.052, .058), (.046, .054)], legs, W(S_, 1), k=kk, ref=V((0, 1, 0)))
        else: s.tube([K.lerp(F, .66), F + V((0, 0, .02)), F + V((0, -.005, -.02))], [(.050, .054), (.045, .052), (.044, .056)], BOOT, [W(S_, 1), W(S_, .5, B, .5), W(B, 1)], k=kk, ref=V((0, 1, 0)))
        d = V((a * .085, 1, 0)).normalized(); R = Matrix((V((d.y, -d.x, 0)), d, V((0, 0, 1)))).transposed(); foot = lambda y, x, z0, z1: [V((F.x, F.y, 0)) + R @ V(p) + V((0, 0, 0)) for p in ((-x, y, z0), (x, y, z0), (x * .8, y, z1), (-x * .8, y, z1))]
        shoe = BOOT if not civ else "4a3c34"; s.loft([foot(-.075, .036, 0, .055), foot(-.055, .042, 0, .085), foot(.055, .045, 0, .085), foot(.115, .050, 0, .058), foot(.190, .036, .004, .036)] if not far else [foot(-.075, .040, 0, .08), foot(.05, .045, 0, .08), foot(.19, .036, 0, .035)], shoe, W(B, 1))
        if pads and not far: s.box(K + V((0, .062, .005)), (.105, .030, .125), STRAP, W(T, .5, S_, .5), taper=.8)
        if not civ and not far: s.box(A.lerp(K, .52) + V((a * (.088 * lw), .0, 0)), (.022, .110, .130), top, W(T, 1), rot=(0, a * 3, 0), taper=.94)
    # ---- 엉덩이와 몸통. 웃옷 자락이 바지를 조금 덮는다
    H, SP, CH = W("Hips", 1), W("Spine", 1), W("Chest", 1); b = belly
    if not speck: s.loft([oval(.80, .085 * w, .075, .085, k=k), oval(.86, .158 * w, .105, .120, k=k), oval(.95, .160 * w, .108, .118, k=k)], legs, H, cap=(True, False))
    chest = .186 if not female else .168; bust = .128 if not female else .140; waist = .150 if not female else .132
    rows = [(.865, .172, .124 + b * .5, .130, 0, H), (.965, .162, .116 + b, .118, 0, H), (1.06, waist + .004 + b * .3, .112 + b, .108, .002, W("Hips", .5, "Spine", .5)), (1.16, waist + .012 + b * .2, .116 + b * .7, .108, .004, SP), (1.26, chest - .014, bust - .004, .114, .010, W("Spine", .5, "Chest", .5)), (1.355, chest, bust, .122, .014, CH), (1.430, chest - .002, .102, .116, .014, CH), (1.482, .122, .072, .092, .014, CH), (1.505, .070, .056, .068, .020, W("Chest", .5, "Neck", .5))]
    if speck: rows = [rows[0], rows[2], rows[5], rows[7]]
    elif far: rows = [rows[0], rows[2], rows[4], rows[5], rows[6], rows[8]]
    if civ and not speck: rows[0] = (.90,) + rows[0][1:]
    s.loft([oval(z, x * w, f, bk, cx=.004 if z > 1.2 else 0, cy=y, k=k) for z, x, f, bk, y, _ in rows], top, [r[5] for r in rows])
    if belt and not civ and not far: s.loft([oval(z, .170 * w, .128 + b * .8, .128, k=k) for z in (.948, .992)], STRAP, H); s.box((0, .128 + b * .8, .970), (.050, .012, .036), "6b6a5c", H)
    if apron: s.loft([oval(z, x * w, f + b, .02, k=k) for z, x, f in ((.72, .165, .136), (.95, .166, .136), (1.12, .150, .140), (1.32, .112, .164))], apron, [H, H, W("Hips", .4, "Spine", .6), CH]); [s.box((a * .062, .125, 1.40), (.022, .030, .20), apron, CH, rot=(16, 0, 0)) for a in (-1, 1)]
    if not civ and not far and not vest:
        for a in (-1, 1): s.box((a * .088 * w, .124, 1.335), (.095, .020, .090), top, CH, rot=(-4, 0, -a * 12)); s.box((a * .088 * w, .131, 1.372), (.100, .018, .026), hem if isinstance(hem, str) else shade(top[2], .95), CH, rot=(-4, 0, -a * 12))
        s.loft([[V((.004 + x, y + d, z)) for x, d in ((-.009, -.012), (.009, -.012), (.009, .005), (-.009, .005))] for z, y in ((1.00, .119 + b * .9), (1.06, .114 + b), (1.16, .120 + b * .7), (1.26, bust + .006), (1.355, bust + .014), (1.42, .119))], shade(top[0], .84), [W("Hips", .8, "Spine", .2), W("Hips", .5, "Spine", .5), SP, W("Spine", .5, "Chest", .5), CH, CH])
    if patch and not far: s.box((-.090 * w, .137, 1.402), (.070, .010, .018), patch, CH, rot=(-6, 0, 12))
    if vest and not speck:
        s.loft([oval(z, x * w, f + b * .5, bk, cx=.004, cy=y, k=k) for z, x, f, bk, y in ((1.02, .176, .140, .136, .002), (1.17, .180, .146, .138, .004), (1.32, .176, .152, .142, .012), (1.405, .130, .132, .136, .014))], VEST, [W("Hips", .4, "Spine", .6), SP, CH, CH])
        for i in (-1, 0, 1): s.box((i * .082 * w + .004, .160 + b * .5, 1.115), (.070, .048, .125), STRAP if i else shade(STRAP, 1.18), SP, taper=.92)
        if not far: s.box((.004, .163 + b * .3, 1.265), (.190 * w, .020, .050), shade(VEST, .84), CH); [s.box((a * .158 * w, .06, 1.10), (.050, .11, .12), shade(VEST, 1.12), SP, taper=.9) for a in (-1, 1)]
        for a in (-1, 1): s.loft([[V((a * (.085 * w + dx) + .004, y, z)) for dx, z in ((-.022, zz - .010), (.022, zz - .010), (.022, zz + .010), (-.022, zz + .010))] for y, zz in ((.135, 1.390), (.085, 1.462), (-.02, 1.497), (-.105, 1.450), (-.125, 1.38))], STRAP, CH)
    if (pack or radio or medic) and not speck:
        c = shade(VEST, .92); s.loft([[V((x * a, y, z)) for x, y in ((-.15, -.118), (.15, -.118), (.135, d), (-.135, d))] for z, a, d in ((1.06, .92, -.25), (1.12, 1., -.29), (1.36, .98, -.28), (1.44, .82, -.22))], c, CH); s.box((0, -.305, 1.17), (.20, .060, .16), shade(c, .82), CH, taper=.9)
        if not far:
            for a in (-1, 1): s.box((a * .165, -.20, 1.19), (.050, .11, .17), shade(c, .84), CH, taper=.88)
        if not vest: [s.box((a * .092 * w, .118, 1.36), (.036, .022, .17), STRAP, CH, rot=(-8, 0, 0)) for a in (-1, 1)]
        if radio: s.box((.07, -.21, 1.50), (.13, .09, .14), "2c302c", CH); s.box((.07, -.21, 1.575), (.09, .05, .02), DARK, CH); s.tube([(.115, -.21, 1.56), (.12, -.23, 2.02)], [.006, .003], DARK, CH, k=4)
        if medic: s.box((0, -.340, 1.18), (.105, .012, .034), "5da06c", CH); s.box((0, -.340, 1.18), (.034, .012, .105), "5da06c", CH)
        if not radio and not medic and not far: s.tube([(-.155, -.20, 1.475), (.155, -.20, 1.475)], [.050, .050], shade(c, 1.12), CH, k=6, ref=V((0, 0, 1)))
    # ---- 팔: 어깨에서 손목까지 이어진 소매
    for a, n in ((1, "R"), (-1, "L")):
        A, E, Hd = J["UpperArm" + n], J["Forearm" + n], J["Hand" + n]; U, F, Hn = "UpperArm" + n, "Forearm" + n, "Hand" + n; q = .5 + .5 * w; inn = V((-a * .088, .004, .010)); d = (E - A).normalized(); e = (Hd - E).normalized()
        pts = [A + inn, A + V((-a * .010, 0, .002)), A.lerp(E, .30) + V((a * .008, 0, 0)), A.lerp(E, .72), E, E.lerp(Hd, .28), E.lerp(Hd, .66), E.lerp(Hd, .97)]; rr = [.040, .062 * q, .066 * q, .058 * q, .053 * q, .056 * q, .046, .040]; ws = [CH, W("Chest", .45, U, .55), W(U, 1), W(U, 1), W(U, .5, F, .5), W(F, 1), W(F, 1), W(F, 1)]
        if female: rr = [r * .9 for r in rr]
        if rolled: cut = 5
        else: cut = 8
        if far: keep = [1, 2, 4, 7] if not speck else [1, 4, 7]; pts, rr, ws = [[x[i] for i in keep] for x in (pts, rr, ws)]; cut = 8
        s.tube(pts[:cut] if cut < 8 else pts, (rr[:cut] if cut < 8 else rr), top, ws[:cut] if cut < 8 else ws, k=4 if speck else 5 if far else 7, ref=V((0, 0, 1)), cap=(False, True))
        if rolled and not far: s.tube([E.lerp(Hd, .02), E.lerp(Hd, .16)], [.060 * q, .057 * q], shade(top[2] if isinstance(top, list) else top, 1.1), [W(U, .5, F, .5), W(F, 1)], k=7); s.tube([E.lerp(Hd, .05), E.lerp(Hd, .35), E.lerp(Hd, 1.02)], [.043 * q, .044 * q, .029], sk, W(F, 1), k=7)
        elif not far: s.tube([E.lerp(Hd, .90), E.lerp(Hd, 1.0)], [.0425, .041], shade(top[2] if isinstance(top, list) else top, .9), W(F, 1), k=7)
        # 손: 지금 모델의 손을 각지게 줄인 것. 총을 쥔 손가락 모양이 그대로 남는다
        hv, hf = hands[(n, 0 if L < 2 else 1 if L == 2 else 2)]; s.add(hv, hf, sk, W(Hn, 1))
    # ---- 목과 머리 (좌우가 똑같다). 머리는 따로 짜서 자리에 놓는다
    N, HB = W("Neck", 1), W("Head", 1); nk = J["Neck"]; s.tube([(.012, .012, 1.465), (.016, .024, 1.565)], [(.053 * (.86 if female else 1), .056), (.049 * (.86 if female else 1), .054)], sk2, [W("Chest", .3, "Neck", .7), W("Neck", .5, "Head", .5)], k=6 if far else 8, ref=V((0, 1, 0)))
    if not civ and not far: s.loft([oval(1.478, .088, .070, .088, cx=.010, cy=.018), oval(1.530, .070, .058, .070, cx=.014, cy=.022)], top, [W("Chest", .8, "Neck", .2), W("Chest", .3, "Neck", .7)], cap=(False, False))
    if tie: s.box((.006, .118, 1.33), (.038, .012, .24), tie, CH, taper=.7)
    if scarf and not speck: s.loft([oval(1.455, .098, .092, .098, cx=.010, cy=.018), oval(1.500, .092, .086, .090, cx=.012, cy=.020), oval(1.545, .072, .064, .070, cx=.014, cy=.026)], scarf, [CH, W("Chest", .5, "Neck", .5), N])
    h = Body(seed); jw = jaw * (.88 if female else 1); hk = 6 if far else 10; hd = HB; HC = hairc
    prof = [(.045, .034 * jw, .080, .030), (.064, .057 * jw, .089, .058), (.105, .071 * (.5 + .5 * jw), .090, .082), (.150, .0765, .088, .094), (.190, .077, .089, .098), (.235, .072, .082, .094), (.268, .050, .055, .068)]
    if speck: prof = [prof[0], prof[2], prof[5], prof[6]]
    h.loft([oval(z, x, f, bk, k=hk) for z, x, f, bk in prof], sk, hd)
    if not far:
        h.add([(-.0135 * nose, .087, .117), (.0135 * nose, .087, .117), (0, .087 + .029 * nose, .121), (0, .087, .174)], [[0, 1, 2], [0, 2, 3], [2, 1, 3]], sk2, hd)
        for a in (-1, 1):
            h.box((a * .031, .0855, .162), (.027, .012, .0125 * eyes), WHITE, hd); h.box((a * .0305, .0918, .162), (.0125, .003, .0122 * eyes), "2a1d16", hd)
            h.box((a * .031, .0885, .1705), (.032, .013, .0045), sk2 if not female else shade(HC, 1.3), hd); h.box((a * .032, .0915, .183), (.037, .010, .0068 * brow), HC, hd, rot=(0, a * (5 - smile * 7), 0)); h.box((a * .080, -.006, .150), (.014, .032, .052), sk2, hd, taper=1.2)
            if a > 0 and scar: h.box((.052, .0865, .128), (.0045, .008, .044), mix(sk, "a8483c", .45), hd, rot=(0, 18, 0))
        lip = mix(shade(sk, .62), "a04c44", .35 if female else .12); h.box((0, .0875, .0885), (.041 * (1 + .18 * smile), .012, .0075), lip, hd)
        for a in (-1, 1):
            if smile > .2: h.box((a * .0235, .0865, .0935), (.010, .011, .006), lip, hd, rot=(0, -a * 32, 0))
    if beard:
        bc = mix(sk, HC, .42) if beard == "stubble" else HC; h.loft([oval(z, x * 1.045, f + .005, bk * .55, k=hk) for z, x, f, bk in (prof[:2] if not speck else prof[:1])] + [oval(.080, .0645 * jw, .0935, .05, k=hk)], bc, hd, cap=(True, False))
        if beard in ("full", "mustache") and not far: h.box((0, .0925, .1015), (.054, .011, .010), HC, hd)
    if glasses and not far:
        for a in (-1, 1): h.box((a * .032, .102, .160), (.040, .004, .031), "a9b7bd", hd); h.box((a * .032, .1005, .177), (.044, .006, .004), DARK, hd); h.box((a * .076, .05, .166), (.004, .10, .005), DARK, hd)
        h.box((0, .101, .166), (.020, .004, .004), DARK, hd)
    if mask and not far: h.loft([oval(z, x * 1.06, f + .010, bk * .8, k=hk) for z, x, f, bk in prof[:2]] + [oval(.130, .078, .108, .080, k=hk)], mask, hd, cap=(True, False))
    cap = lambda lo, fr, g, c, t=.292: h.loft([oval(lo, .081 * g, fr, .104 * g, k=hk), oval(.232, .080 * g, .090 * g, .103 * g, k=hk), oval(.268, .062 * g, .070 * g, .082 * g, k=hk), oval(t, .030 * g, .030 * g, .040 * g, k=hk)], c, hd)
    if hat not in ("helmet", "beanie") and hair != "bald":
        def shell(front, side, back, g, t, rise=0., temple=0.):
            """머리에 붙은 머리카락: 이마에서 높고 귀 앞에서 내려오고 목덜미까지 간다"""
            kk = 6 if far else 10 if hat else 12; line = []; g = .985 if hat else g; t = .262 if hat else t
            for q in oval(0, .0795 * g, .0905 * g, .102 * g, k=kk): a = math.atan2(q.x, q.y); f = max(0, math.cos(a)); line.append(V((q.x, q.y, back + (side - back) * min(1, max(0, 1 + math.cos(a) * 1.4)) if f <= 0 else side + (front - side) * (min(1, f * 1.55) ** 2) - temple * (.35 < f < .8))))
            up = lambda z, x, y, b, lift: [V((q.x, q.y, z + lift * max(0, q.y) / .09)) for q in oval(0, x * g, y * g, b * g, k=kk)]
            h.loft([line, up(.232, .080, .089, .103, rise * .5), up(.262, .068, .080, .088, rise), up(t, .036, .044, .050, rise)], HC, hd)
        if female: shell(.216, .125, .060, 1.045, .296, .004)
        elif hair == "crop": shell(.222, .140, .100, 1.02, .290, .012, .006)
        else: shell(.226, .138, .100, 1.02, .288, .004, .008)
        if hair == "crop" and not far: [h.box((x, .070 - abs(x) * .3, .268 + (.004 if i % 2 else 0)), (.036, .046, .030), HC, hd, rot=(-16, 0, x * 260), taper=.72) for i, x in enumerate((-.048, -.016, .016, .048))]
        if hair == "side": h.box((.012, .070, .258), (.140, .066, .036), HC, hd, rot=(-12, 9, 0), taper=.86)
        if hair == "spike" and not far: [h.box((x, y, .286), (.034, .050, .034), HC, hd, rot=(-22, 0, x * 300), taper=.35) for y in (.055, .012) for x in (-.045, -.015, .015, .045)]
        if hair == "perm": [h.box((math.cos(t) * .078, math.sin(t) * .078 - .012, .225 + .026 * (i % 2)), (.056, .056, .056), HC, hd, rot=(20 * i, 30 * i, 15 * i)) for i, t in enumerate([j * math.pi / 5 for j in range(10)])]; h.box((0, 0, .290), (.12, .12, .05), HC, hd, taper=.7)
        if hair == "bun": h.box((0, -.125, .215), (.068, .062, .062), HC, hd, rot=(20, 10, 45))
        if hair == "pony": h.box((0, -.118, .205), (.040, .040, .040), "5b2f2a", hd); h.tube([(0, -.130, .205), (0, -.165, .15), (0, -.155, .04)], [.024, .030, .010], HC, hd, k=5, ref=V((0, 1, 0)))
        if hair == "bob": h.loft([oval(z, x, y, .110, k=hk) for z, x, y in ((.065, .094, 0), (.15, .095, .004), (.22, .089, .010))], HC, hd)
        if female and hair != "perm" and not far:
            for a in (-1, 1): h.box((a * .040, .080, .218), (.074, .022, .040), HC, hd, rot=(-6, a * 16, -a * 16), taper=.9); h.box((a * .0785, .034, .150), (.012, .034, .110), HC, hd, rot=(0, -a * 4, 0), taper=1.1)
    hc = helmc or top
    if hat == "helmet":
        h.loft([oval(z, x, f, bk, k=hk) for z, x, f, bk in ((.176, .110, .116, .128), (.216, .109, .115, .127), (.272, .092, .096, .106), (.314, .046, .046, .056))], hc, hd)
        if not far:
            h.loft([oval(.172, .116, .122, .134, k=10), oval(.182, .114, .120, .132, k=10)], shade(hc[2] if isinstance(hc, list) else hc, .85), hd); [h.box((a * .0785, .022, .112), (.006, .013, .130), STRAP, hd, rot=(-14, 0, 0)) for a in (-1, 1)]; h.box((0, .050, .044), (.096, .052, .010), STRAP, hd)
            if goggles: h.loft([oval(z, .114, .122, .128, k=10) for z in (.214, .232)], STRAP, hd); h.box((0, .118, .232), (.130, .032, .046), DARK, hd, rot=(-14, 0, 0), taper=.92); h.box((0, .134, .234), (.112, .008, .032), "6f8a93", hd, rot=(-14, 0, 0))
    if hat == "cap": cap(.212, .092, 1.07, hc, .300); h.box((0, .132, .214), (.135, .100, .010), shade(hc[2] if isinstance(hc, list) else hc, .92), hd, rot=(-10, 0, 0))
    if hat == "boonie": cap(.212, .092, 1.07, hc, .300); h.loft([oval(.203, .150, .160, .165, k=hk), oval(.216, .085, .095, .108, k=hk)], hc, hd)
    if hat == "beanie": cap(.194, .094, 1.09, "3f4652", .306); h.loft([oval(z, .092, .098, .114, k=hk) for z in (.190, .222)], "4f5866", hd)
    if hat == "ushanka": cap(.205, .100, 1.14, hc, .312); h.box((0, .104, .232), (.140, .028, .060), "5e4d37", hd); [h.box((a * .094, -.01, .165), (.024, .088, .105), "5e4d37", hd) for a in (-1, 1)]
    if hat == "officer": h.loft([oval(z, x, f, bk, k=hk) for z, x, f, bk in ((.206, .086, .096, .108), (.236, .088, .098, .110))], "7d2f2a", hd); h.loft([oval(z, x, f, bk, k=hk) for z, x, f, bk in ((.236, .090, .100, .112), (.276, .116, .128, .132), (.300, .090, .098, .104))], hc, hd); h.box((0, .126, .214), (.130, .070, .008), DARK, hd, rot=(-24, 0, 0)); h.box((0, .108, .252), (.026, .010, .026), "c9a23f", hd)
    n = len(s.v); s.v += [HEAD + q * GROW for q in h.v]; s.w += h.w; s.f += [[n + i for i in f] for f in h.f]; s.c += h.c
    return s

PEOPLE = {
    # 아군
    "Sejin": dict(hair="crop", skin=0, patch="8f8259", seed=1),
    "ManOh": dict(hat="helmet", skin=1, wide=.95, vest=True, pack=True, jaw=.92, eyes=1.15, smile=.4, seed=2),
    "ManOhHome": dict(hair="spike", skin=1, wide=.95, jaw=.92, eyes=1.15, smile=.5, seed=2),      # 밥상 앞에서 철모와 조끼를 벗은 세진
    "ManDoyun": dict(hat="helmet", skin=2, wide=1.08, vest=True, radio=True, jaw=1.15, brow=1.5, beard="stubble", goggles=True, seed=3),
    "ManHaram": dict(hair="pony", female=True, skin=3, vest=True, medic=True, smile=.3, seed=4),
    "ManGeonu": dict(hair="spike", skin=1, wide=1.20, jaw=1.2, nose=1.25, vest=True, rolled=True, brow=1.3, pads=True, seed=5),
    "ManJiho": dict(hat="boonie", skin=0, wide=.90, jaw=.85, glasses=True, scarf="70704e", seed=6),
    "ManTaesik": dict(hat="cap", skin=4, wide=1.12, jaw=1.15, brow=1.6, beard="full", hairc="3a3633", pack=True, belly=.022, seed=7),
    "ManAlly": dict(hat="helmet", skin=5, vest=True, seed=8),
    "ManAllyB": dict(hat="cap", skin=2, wide=1.14, jaw=1.2, nose=1.3, belly=.030, smile=.5, seed=9),
    "ManAllyC": dict(hat="helmet", skin=3, wide=.90, jaw=.86, glasses=True, pack=True, seed=10),
    "ManAllyD": dict(hat="beanie", skin=1, beard="stubble", vest=True, scarf="4d5866", seed=11),
    "ManAllyE": dict(hair="bun", female=True, skin=0, vest=True, pack=True, pads=True, seed=12),
    "ManAllyF": dict(hat="boonie", skin=4, wide=1.06, beard="full", hairc="6d6863", rolled=True, brow=1.4, seed=13),
    # 적군
    "Soldier": dict(hat="helmet", top=FOE, skin=2, vest=True, jaw=.96, seed=21),
    "ManFoeA": dict(hat="helmet", top=FOE, skin=1, vest=True, pack=True, wide=1.05, jaw=1.12, beard="stubble", seed=22),
    "ManFoeB": dict(hat="helmet", top=FOE, skin=4, wide=1.18, jaw=1.2, vest=True, mask="4a4538", goggles=True, pads=True, seed=23),
    "ManFoeC": dict(hat="ushanka", top=FOE, skin=5, jaw=1.05, brow=1.3, pack=True, seed=24),
    "ManFoeD": dict(hat="officer", top=FOE, skin=2, jaw=1.08, brow=1.5, beard="mustache", scar=True, patch="9c3a32", seed=25),
    "ManFoeE": dict(hair="short", top=FOE, skin=3, wide=.86, jaw=.82, eyes=1.25, brow=.7, seed=26),
    "ManFoeF": dict(hair="short", top=FOE, skin=1, wide=1.02, rolled=True, vest=True, nose=1.25, scar=True, seed=27),
    "ManFoeG": dict(hat="boonie", top=FOE, skin=5, wide=.94, scarf="8a7a58", glasses=True, seed=28),
    "ManFoeH": dict(hat="helmet", top=FOE, skin=3, wide=1.0, radio=True, eyes=1.1, jaw=.9, seed=29),
    "ManFoeI": dict(hair="bun", female=True, top=FOE, skin=1, vest=True, seed=30),
    "ManFoeJ": dict(hat="cap", top=FOE, skin=0, wide=.9, jaw=.86, eyes=1.2, brow=.8, pads=True, vest=True, seed=31),
    # 가족
    "ManMom": dict(hair="perm", hairc="2e2624", female=True, skin=3, wide=1.10, top="a86a7c", legs="4d4854", apron="dccca6", smile=.6, belly=.012, seed=41),
}
BASE = {n: n if n in "Sejin Soldier ManOh ManDoyun ManHaram ManGeonu ManJiho ManTaesik ManAlly ManFoeA ManFoeB ManFoeC ManFoeD ManFoeE ManMom".split() else "ManFoeA" if "Foe" in n else "ManAlly" for n in PEOPLE}

def png(path, w, h, rows): raw = b"".join(b"\0" + bytes(r) for r in rows); ch = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d)); n = len(rows[0]) // w; open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + ch(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[n], 0, 0, 0)) + ch(b"IDAT", zlib.compress(raw, 9)) + ch(b"IEND", b""))
class Palette:
    """16×16칸의 색판. 먼 병사의 총과 철모가 쓰는 자리(CrowdBaker의 값)는 미리 채운다"""
    def __init__(s, cloth):
        s.cell = {}; s.at = {}
        for c, r in ((7, 13), (13, 9), (4, 7)): s.cell[(c, r)] = "26282a"
        for c in range(0, 5):
            for r in range(0, 4): s.cell[(c, r)] = cloth
    def uv(s, h):
        if h not in s.at: k = next((c, r) for r in range(4, 16) for c in range(16) if (c, r) not in s.cell); s.cell[k] = h; s.at[h] = k
        c, r = s.at[h]; return ((c + .5) / 16, (r + .5) / 16)
    def save(s, path): full = [[[int(x * 255 + .5) for x in rgb(s.cell.get((c, r), "808080"))] for c in range(16)] for r in range(16)]; png(path, 128, 128, [[x for px in range(128) for x in full[15 - py // 8][px // 8]] for py in range(128)])

def only(o): bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
def load(n): bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f"{SRC}/{n}.fbx"); rig = next(o for o in bpy.data.objects if o.type == "ARMATURE"); return rig, sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name)
Q = lambda p: V((-p.x, -p.y, p.z))
def grab(o):
    """손만 떼어 각지게 줄인다: 가까이, 보통, 멀리"""
    out = {}
    for n in "RL":
        g = o.vertex_groups["Hand" + n].index; bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); lay = bm.verts.layers.deform.active; bmesh.ops.delete(bm, geom=[v for v in bm.verts if v[lay].get(g, 0) < .5], context="VERTS")
        me = bpy.data.meshes.new("손"); bm.to_mesh(me); bm.free()
        for i, want in enumerate((340, 130, 26)):
            t = bpy.data.objects.new("손", me.copy()); bpy.context.scene.collection.objects.link(t); only(t)
            for _ in range(5):
                t.data.calc_loop_triangles(); have = len(t.data.loop_triangles)
                if have <= want * 1.05: break
                d = t.modifiers.new("d", "DECIMATE"); d.ratio = want / have; bpy.ops.object.modifier_apply(modifier="d")
            out[(n, i)] = ([Q(v.co) for v in t.data.vertices], [list(p.vertices) for p in t.data.polygons]); bpy.data.objects.remove(t)
    return out
def mesh(s, obj, data, slots, pal, rig):
    me = bpy.data.meshes.new("새 " + data); vs = [V((-p.x, -p.y, p.z)) for p in s.v]; fs = list(s.f); cols = list(s.c); extra = len(slots) - 1; n = len(vs)
    for i in range(extra): vs += [V((0, 0, 1.2)), V((.001, 0, 1.2)), V((0, .001, 1.2))]; fs.append([n + 3 * i, n + 3 * i + 1, n + 3 * i + 2]); cols.append(DARK)      # 쓰지 않는 재질 칸은 몸속의 점 하나로 채워 번호를 지킨다
    me.from_pydata([v[:] for v in vs], [], fs); [me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m)) for m in slots]
    for i in range(extra): me.polygons[len(fs) - extra + i].material_index = i + 1
    uv = me.uv_layers.new(name="UVMap").data
    for p in me.polygons:
        u = pal.uv(cols[p.index])
        for l in p.loop_indices: uv[l].uv = u
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(me); bm.free(); me.shade_flat()
    o = bpy.data.objects.new("새 " + obj, me); bpy.context.scene.collection.objects.link(o); groups = {}
    for i, w in enumerate(s.w + [{"Chest": 1}] * (3 * extra)):
        for b, x in w.items(): groups.setdefault(b, {}).setdefault(x, []).append(i)
    for b in rig.data.bones: g = o.vertex_groups.new(name=b.name); [g.add(ix, x, "REPLACE") for x, ix in groups.get(b.name, {}).items()]
    o.parent = rig; o.modifiers.new("rig", "ARMATURE").object = rig; return o
def out(path, obs):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in obs]; bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "ARMATURE"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, use_armature_deform_only=False, path_mode="STRIP")

hands = {}
for side, n in (("our", "Sejin"), ("foe", "Soldier")): rig, ms = load(n); hands[side] = grab(ms[0])
json.dump([[list(p) for p in hands["our"][("L", 0)][0]]], open(OUT + "/handL.json", "w"))
for n in WHO or PEOPLE:
    k = PEOPLE[n]; foe = "Foe" in n or n == "Soldier"; rig, ms = load(BASE[n]); J = {b.name: Q(rig.matrix_world @ b.head_local) for b in rig.data.bones}; cloth = k.get("top", ARMY); pal = Palette(cloth[0] if isinstance(cloth, list) else cloth); made = []; names = [(o.name, o.data.name, [m.name for m in o.data.materials]) for o in ms]
    for o in ms: bpy.data.objects.remove(o)
    [bpy.data.meshes.remove(m) for m in list(bpy.data.meshes)]
    if BASE[n] != n: names = [(a.replace(BASE[n], n), b.replace(BASE[n], n), [n] + m[1:]) for a, b, m in names]
    for a, b, slots in names: made.append((mesh(person(J, hands["foe" if foe else "our"], L=0 if a[-1] in "01" else 2, **k), a, b, slots, pal, rig), a, b))
    for o, a, b in made: o.data.name = b; o.name = a
    tri = [len(o.data.polygons) for o, _, _ in made]; out(f"{OUT}/{n}.fbx", [o for o, _, _ in made] + [rig]); [bpy.data.objects.remove(o) for o, _, _ in made]
    if n not in ("ManMom", "ManFoeE", "ManOhHome"):
        far = []
        for i in range(2 if not n.startswith("Man") else 1): o = mesh(person(J, hands["foe" if foe else "our"], L=3 + i, **k), "f", "f", [n, "Gear"] if n.startswith("Man") else [n], pal, rig); o.name = o.data.name = f"{n}Far_{i}"; far.append(o)
        tri += [len(o.data.polygons) for o in far]; out(f"{OUT}/{n}Far.fbx", far + [rig])
    pal.save(f"{OUT}/{n}_Color.png"); print("MAN", n, tri, "색", len(pal.at), [o[0] for o in names])
