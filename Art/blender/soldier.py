"""적 보병. 몸을 부피로 빚고, 옷은 천 시뮬레이션으로 주름을 만들고, 장구를 그 위에 얹는다.
소속을 알 수 있는 표지, 계급장, 상표는 넣지 않는다. 총을 겨눈 자세가 기본 자세다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sdf import *

CACHE = os.path.join(PREVIEW, "cache"); os.makedirs(CACHE, exist_ok=True)
GUN = vec(.105, 1.485, .470)                       # 소총 원점(총열 중심선, 몸통 앞면)


def ik(s, w, a, b, pole):
    """어깨 s와 손목 w 사이의 팔꿈치 위치."""
    d = w - s; L = min(np.linalg.norm(d), a + b - .002); u = unit(d); x = (a * a - b * b + L * L) / (2 * L); h = math.sqrt(max(0, a * a - x * x)); n = pole - u * (pole @ u); return s + u * x + unit(n) * h


# 손 자세: arms.py의 1인칭 손과 같은 방식
RR = frame((-.10, -.24, .96), (1, .0, .10)); RW = GUN + vec(.0335, -.052, -.243)
RF = dict(index=(6, 22, 14), middle=(58, 86, 40), ring=(62, 88, 42), pinky=(66, 86, 44)); RT = ((.62, -.62, .42), (.80, -.60, .05), (.90, -.42, -.05))
LR = frame((.80, .06, .50), (.10, -1, .05)); LR[:, 2] *= -1; LW = GUN + vec(-.060, -.050, .034)
LF = dict(index=(44, 48, 26), middle=(47, 52, 28), ring=(50, 54, 30), pinky=(52, 58, 34)); LT = ((.30, -.55, .80), (.42, -.62, .66), (.62, -.55, .56))

SR, SL = vec(.182, 1.425, -.015), vec(-.172, 1.425, .075)
ER, EL = ik(SR, RW, .285, .262, vec(.75, -1, -.15)), ik(SL, LW, .290, .268, vec(-.55, -1, .05))
JOINT = dict(hips=vec(0, .94, 0), spine=vec(0, 1.07, 0), chest=vec(.002, 1.24, .010), neck=vec(.010, 1.475, .022), head=vec(.016, 1.535, .036), top=vec(.022, 1.76, .06),
             upperR=SR, foreR=ER, handR=RW, tipR=RW + RR[:, 0] * .09, upperL=SL, foreL=EL, handL=LW, tipL=LW + LR[:, 0] * .09,
             thighR=vec(.095, .915, 0), shinR=vec(.120, .500, .030), footR=vec(.126, .090, -.018), toeR=vec(.146, .035, .150),
             thighL=vec(-.095, .915, 0), shinL=vec(-.120, .500, .030), footL=vec(-.126, .090, -.018), toeL=vec(-.146, .035, .150))
CR = euler(0, 13, 0); CC = vec(.004, 0, .022)       # 가슴이 돌아간 방향과 중심
HR = euler(8, 3, 6); HC = vec(.022, 1.632, .062)     # 머리


def body(f, o=0., arms=True, legs=True, torso=True, sleeve=0.):
    """맨몸. o만큼 부풀리면 옷의 바탕이 된다."""
    if torso:
        f.ellipsoid((0, .945, -.005), vec(.168, .125, .118) + o, None, .03); f.ellipsoid((.001, 1.09, .004), vec(.148, .15, .106) + o, euler(0, 5, 0), .05)
        f.ellipsoid(CC + vec(0, 1.285, -.008), vec(.168, .185, .122) + o, CR, .05); f.capsule(SR + vec(-.015, .0, 0), SL + vec(.015, .0, 0), .064 + o, None, .04); f.capsule(CC + vec(0, 1.40, -.018), JOINT["neck"] + vec(0, .0, -.004), .092 + o, .058 + o, .04)
    if legs:
        for x, h, k, a in ((1, "thighR", "shinR", "footR"), (-1, "thighL", "shinL", "footL")):
            f.ellipsoid(vec(x * .075, .90, -.055), vec(.092, .10, .085) + o, None, .03); f.capsule(JOINT[h], JOINT[k], .086 + o, .058 + o, .03); f.capsule(JOINT[k], JOINT[a], .056 + o, .041 + o, .02); f.ellipsoid(JOINT[k] * .68 + JOINT[a] * .32 + vec(0, 0, -.022), vec(.050, .10, .050) + o, None, .02)
    if arms:
        for s, e, w in ((SR, ER, RW), (SL, EL, LW)):
            f.ellipsoid(s + (e - s) * .12, vec(.062, .066, .062) + o, None, .03); f.capsule(s, e, .054 + o + sleeve, .043 + o + sleeve, .03); f.capsule(e, w, .044 + o + sleeve, .030 + o + sleeve, .015)
    return f


def jacket_shape(f, arms=True):
    body(f, .020, arms, False, sleeve=.004); f.ellipsoid((0, .93, -.004), (.196, .20, .150), None, .05); f.ellipsoid((.002, 1.13, .006), (.176, .16, .134), euler(0, 6, 0), .05); return f


def trouser_shape(f):
    body(f, .022, False, True, False); f.ellipsoid((0, .95, -.005), (.185, .13, .138), None, .05)
    for a, b in (("shinR", "footR"), ("shinL", "footL")): f.capsule(JOINT[a] * .9 + JOINT[b] * .1, JOINT[a] * .25 + JOINT[b] * .75, .078, .074, .03)
    return f


def save(o, name): np.savez(os.path.join(CACHE, name), v=coords(o), f=np.array([list(p.vertices) for p in o.data.polygons], np.int32))
def load(name, mat):
    d = np.load(os.path.join(CACHE, name + ".npz")); o = mesh_object(name, to_blender(d["v"]), d["f"].tolist(), slot(mat)); fix_normals(o); o.data.shade_smooth(); return o


def level(o, y, reach):
    """천의 열린 끝을 한 높이로 고른다."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    for v in bm.verts:
        if v.is_boundary and abs(v.co.z - y) < reach: v.co.z = y
    bm.to_mesh(o.data); bm.free(); o.data.update()


def ring(p, a, b, lo, hi):
    """a→b 축을 따라 lo~hi 구간에 있고 축에서 가까운가."""
    d = b - a; L = np.linalg.norm(d); d = d / L; t = (p - a) @ d; r = np.linalg.norm(p - a - t[:, None] * d, axis=1); return (t > lo * L) & (t < hi * L) & (r < .085), t / L


def sim_jacket():
    c = body(Field((-.42, .60, -.30), (.42, 1.62, .66), .009)).mesh("body", "skin"); f = jacket_shape(Field((-.42, .70, -.30), (.42, 1.62, .66), .0115))
    o = f.mesh("jacket", "camo", relax=2); neck = JOINT["neck"]
    cuffs = lambda p, a, b: ring(p, ER, RW, a, b)[0] | ring(p, EL, LW, a, b)[0]
    remove_faces(o, lambda p: (p[:, 1] < .835) | ((p[:, 1] > neck[1] - .005) & (np.linalg.norm((p - neck)[:, [0, 2]], axis=1) < .11)) | cuffs(p, .93, 1.6)); level(o, .845, .03)
    p = coords(o); edge = np.zeros(len(p), bool); bm = bmesh.new(); bm.from_mesh(o.data); edge[[v.index for v in bm.verts if v.is_boundary]] = True; bm.free()
    for e, w in ((ER, RW), (EL, LW)): k = ring(p, e, w, .75, 1.2)[0] & edge; ax = unit(w - e); p[k] += ((np.linalg.norm(w - e) * .93 - (p[k] - e) @ ax)[:, None] * ax)
    set_coords(o, p)
    belt = lambda p: smoothstep(.030, .012, np.abs(p[:, 1] - 1.0))
    pin = lambda p: np.maximum.reduce([belt(p), smoothstep(neck[1] - .045, neck[1] - .02, p[:, 1]) * (np.linalg.norm((p - neck)[:, [0, 2]], axis=1) < .12), cuffs(p, .86, 1.6) * 1.])
    def move(p):
        q = p.copy(); b = belt(p)[:, None]; m = np.array((1, 0, 1), np.float32); q -= p * m * b * .10; q[:, 1] += b[:, 0] * .030
        for e, w in ((ER, RW), (EL, LW)): k = ring(p, e, w, .86, 1.6)[0]; q[k] -= unit(w - e) * .045
        return q
    drape(o, [c], pin, .035, 34, .004, 14, 6, .8, move=move); save(o, "jacket")


def sim_trousers():
    c = body(Field((-.30, .02, -.22), (.30, 1.12, .22), .008), arms=False).mesh("body", "skin"); f = trouser_shape(Field((-.30, .10, -.24), (.30, 1.12, .24), .0115))
    o = f.mesh("trousers", "camo", relax=2); remove_faces(o, lambda p: (p[:, 1] > 1.0) | (p[:, 1] < .205)); level(o, .215, .03)
    foot = lambda p: smoothstep(.255, .235, p[:, 1]); pin = lambda p: np.maximum(smoothstep(.955, .975, p[:, 1]), foot(p))
    def move(p):
        q = p.copy(); w = foot(p); c = np.where(p[:, :1] > 0, 1, -1) * JOINT["footR"][None, [0]]; q[:, 1] += w * .075; q[:, 0] += (c[:, 0] * .98 - p[:, 0]) * w * .22; q[:, 2] += (-.008 - p[:, 2]) * w * .22; return q
    drape(o, [c], pin, .060, 34, .004, 14, 5, 1., move=move); save(o, "trousers")


# ------------------------------------------------------------------ 장구
class Rig:
    """몸통 겉면을 따라 주머니와 띠를 얹는 도구."""
    def __init__(s):
        s.base = jacket_shape(Field((-.32, .72, -.36), (.32, 1.60, .36), .004), False); s.grid = s.base.grid(); s.loc = (s.grid - CC) @ CR

    def shell(s, a, b, *keep):
        g = s.base.copy(b); g.f = np.maximum(g.f, a - s.base.f)
        for k in keep: g.f = np.maximum(g.f, k)
        return g

    def empty(s): g = s.base.copy(); g.f = np.full_like(g.f, .05); return g

    def on(s, theta, y, off=0.):
        """몸통 둘레의 각도(0 = 앞, 90 = 오른쪽)와 높이에서 겉면의 위치와 방향."""
        t = math.radians(theta + 13); d = vec(math.sin(t), 0, math.cos(t)); r = np.linspace(.03, .34, 300, dtype=np.float32); p = vec(CC[0] * .6, y, .006) + r[:, None] * d; k = np.argmax(s.base.sample(p) > 0)
        n = s.base.gradient(p[k][None])[0]; n[1] *= .4; n = unit(n); return p[k] + n * off, np.stack([unit(np.cross((0, 1, 0), n)), unit(np.cross(n, np.cross((0, 1, 0), n))), n], 1)


def pouch(f, rig, theta, y, half, off=.0, flap=.4, rnd=.010, tilt=0., seed=0):
    p, R = rig.on(theta, y, half[2] + off)
    if tilt: R = R @ euler(0, 0, tilt)
    w, h, d = half; f.box(p, half, rnd, R, .003)
    if flap: f.box(p + R @ vec(0, h * (1 - flap) + .002, .0022), (w + .003, h * flap, d + .001), min(rnd, d * .8), R, .0008); f.box(p + R @ vec(0, h * (1 - 2 * flap) - .006, d + .0018), (.010, .016, .0016), .0014, R, .0008)
    return p, R


def gear():
    r = Rig(); y, lx, ly, lz = r.grid[..., 1], r.loc[..., 0], r.loc[..., 1], r.loc[..., 2]; out = []
    band = lambda v, c, w: np.abs(v - c) - w; ang = np.degrees(np.arctan2(lx, lz))
    # 띠: 허리띠, 어깨끈, 비스듬한 가방끈
    s = r.shell(-.012, .0065, band(y, 1.0, .0235)).add(r.shell(-.006, .0075, np.minimum(band(lx, .088, .019), band(lx, -.088, .019)), 1.10 - y))
    d = (lx * .62 + (ly - 1.18) * .78); s.add(r.shell(-.004, .0115, band(d, .0, .0155), .98 - y))
    s.displace(lambda p: lumps(p, .06, 3) * .0007); out.append(s.mesh("straps", "strap", relax=1))
    m = Field((-.2, .9, -.2), (.2, 1.5, .3), .0022); p, R = r.on(-4, 1.0, .010); m.box(p, (.026, .026, .0045), .004, R); m.box(p, (.019, .018, .008), .002, R, cut=True); m.box(p, (.0025, .024, .0042), .0015, R)
    for t in (24, -34): q, R = r.on(t, 1.262, .0115); m.box(q, (.0225, .015, .0035), .003, R); m.box(q, (.017, .0045, .008), .001, R, cut=True)
    out.append(m.mesh("buckles", "metal", relax=0))
    # 탄창 조끼와 주머니
    v = r.shell(-.006, .0095, band(y, 1.150, .092), np.abs(ang) - 84); v.f = np.maximum(v.f, .0)*0 + v.f
    for t in (-37, 1, 39): pouch(v, r, t, 1.142, (.0415, .088, .0235), .007, .32, .011, 0)
    for t in (-74, 76): pouch(v, r, t, 1.140, (.030, .062, .022), .006, .38, .012)
    pouch(v, r, 118, .955, (.052, .070, .030), .002, .30, .026); pouch(v, r, 158, .955, (.045, .048, .024), .002, .42, .012); pouch(v, r, -150, .960, (.052, .052, .026), .002, .42, .012)
    pouch(v, r, -104, .900, (.078, .098, .036), .004, .36, .018, 4)
    v.displace(lambda p: lumps(p, .13, 6) * .0017 + lumps(p, .05, 7) * .0004); out.append(v.mesh("vest", "vest", relax=1))
    # 배낭과 말아 묶은 모포
    b = Field((-.34, .92, -.52), (.34, 1.66, .0), .005); p, R = r.on(180, 1.235, .080); p = p + vec(0, .0, -.004)
    b.box(p, (.142, .178, .074), .045, R); b.box(p + R @ vec(0, .100, .010), (.148, .080, .079), .040, R, .004); b.box(p + R @ vec(0, -.070, .070), (.100, .078, .030), .022, R, .006); b.box(p + R @ vec(0, -.020, .078), (.103, .030, .028), .016, R, .002)
    for x in (-.155, .155): b.box(p + R @ vec(x, -.055, -.005), (.026, .085, .045), .020, R, .006)
    b.displace(lambda q: lumps(q, .22, 8) * .0070 + lumps(q, .09, 9) * .0016); out.append(b.mesh("pack", "vest", relax=1))
    t = Field((-.34, 1.30, -.52), (.34, 1.66, .0), .0045); a, c = p + R @ vec(-.185, .232, .004), p + R @ vec(.185, .232, .004); t.capsule(a, c, .058, .058, 0); t.half(c - R[:, 0] * .030, R[:, 0]); t.half(a + R[:, 0] * .030, -R[:, 0])
    def rolled(q):
        w = (q - a) @ R[:, 0]; e = q - a - w[:, None] * R[:, 0]; rad = np.linalg.norm(e, axis=1); th = np.arctan2(e @ R[:, 1], e @ R[:, 2]); end = (w < .034) | (w > .336); h = lumps(q, .16, 12) * .0024 + lumps(q, .06, 13) * .0005
        h -= .010 * np.maximum(np.exp(-((w - .105) / .012) ** 2), np.exp(-((w - .265) / .012) ** 2)); return h + np.where(end, .0032 * np.sin((rad / .012 + th / (2 * math.pi)) * 2 * math.pi), 0)
    t.displace(rolled); out.append(t.mesh("roll", "roll", relax=1))
    w = Field((-.34, .92, -.54), (.34, 1.66, .0), .0035)
    for x in (-.080, .080):
        c = p + R @ vec(x, .232, .004); w.capsule(c - R[:, 0] * .010, c + R[:, 0] * .010, .0535, None, 0); w.half(vec(0, 0, 0), (0, -1, 0), False) if False else None
    bag = b.copy(.0035); g = w.grid(); u = (g - p) @ R; strips = np.minimum(np.abs(u[..., 0] - .080), np.abs(u[..., 0] + .080)) - .010; w.f = np.minimum(w.f, np.maximum(np.maximum(bag.sample(g), strips), -u[..., 2])); out.append(w.mesh("packstraps", "strap", relax=1))
    return out


# ------------------------------------------------------------------ 머리
def H(*p): return HC + HR @ vec(*p)


def head():
    f = Field(HC - .17, HC + .17, .0016); e = lambda c, r, k=.02, rot=None, cut=False: f.ellipsoid(H(*c), r, HR if rot is None else HR @ rot, k, cut)
    e((0, .035, -.012), (.0745, .083, .093)); e((0, -.028, .026), (.0585, .080, .058), .03); e((0, -.076, .034), (.047, .034, .047), .025); e((0, -.097, .064), (.019, .015, .015), .02); f.capsule(H(0, -.05, -.02), H(-.006, -.20, -.045), .056, .060, .02)
    f.capsule(H(-.034, .0245, .0745), H(.034, .0245, .0745), .0112, None, .014)
    for x in (-1, 1):
        e((x * .046, -.022, .055), (.020, .014, .019), .016); e((x * .0318, .004, .094), (.0195, .0115, .0125), .011, cut=True)
        e((x * .0318, .0030, .0735), (.0150, .0138, .0135), .006)                                  # 눈꺼풀
        f.ellipsoid(H(x * .0318, .0014, .0920), vec(.0142, .0043, .0132), HR @ euler(0, x * 8, x * -6), .0010, True)      # 눈 틈
        f.capsule(H(x * .019, .0145, .0850), H(x * .046, .0125, .0765), .0038, .0032, .010)            # 눈두덩
        e((x * .0112, -.034, .0925), (.0070, .0062, .0095), .006); e((x * .0065, -.0395, .0975), (.0028, .0026, .005), .002, cut=True)
        e((x * .0775, -.003, -.006), (.0075, .031, .0185), .006, euler(-8, x * 16, x * 6)); e((x * .0835, .000, -.002), (.005, .020, .0105), .003, euler(-8, x * 16, x * 6), True)
    f.capsule(H(0, .012, .0835), H(0, -.030, .1035), .0084, .0092, .018); e((0, -.032, .1045), (.0088, .0080, .0080), .006)
    e((0, -.0545, .087), (.022, .0050, .0085), .005); e((0, -.0635, .086), (.018, .0055, .0080), .005); f.capsule(H(-.022, -.059, .088), H(.022, -.059, .088), .0011, None, .002, True)
    f.displace(lambda q: lumps(q, .05, 21) * .00035); out = [f.mesh("face", "skin", relax=1)]
    y = Field(HC - .12, HC + .12, .0012)
    for x in (-1, 1): y.ellipsoid(H(x * .0318, .0028, .0733), vec(.0121, .0121, .0121), None, 0)
    out.append(y.mesh("eyes", "eye", relax=0))
    # 얼굴 아래를 감싼 목도리
    s = Field(HC - vec(.17, .26, .19), HC + .17, .0032); g = s.grid(); u = (g - HC) @ HR; s.f = f.sample(np.clip(g, f.lo, f.lo + f.v * (np.array(f.n) - 1))) - .0065
    s.f = np.maximum(s.f, u[..., 1] - (-.0165 - .10 * np.maximum(0, .06 - u[..., 2]) - .12 * np.abs(u[..., 0]) * (u[..., 2] > .03)))
    n = JOINT["neck"]; around = Field(s.lo, s.lo + s.v * (np.array(s.n) - 1), s.v); around.n = s.n; around.f = np.full(s.n, .05, np.float32)
    for k, (yy, rr, rt, z) in enumerate(((-.030, .076, .030, .012), (.004, .072, .029, .022), (.034, .066, .024, .034))):
        for a in range(0, 360, 12):
            t, t2 = math.radians(a), math.radians(a + 12); q = lambda t: n + vec(math.sin(t) * rr * 1.04, yy + .012 * math.sin(t * 2 + k * 2.1) - .010 * math.cos(t), z + math.cos(t) * rr * 1.10); around.capsule(q(t), q(t2), rt * (.88 + .14 * math.sin(t * 3 + k)), None, .004)
    s.add(around, .012)
    def folds(q):
        u = (q - HC) @ HR; th = np.arctan2(u[:, 0], u[:, 2] + .02); r2 = np.stack([th * .035, u[:, 1] + .018 * np.sin(th * 1.5) + .010 * lumps(q, .12, 31), np.zeros(len(q))], -1).astype(np.float32); w = smoothstep(-.03, -.07, u[:, 1]); return lumps(r2 * vec(1, 2.1, 1), .10, 32) * (.0009 + .0034 * w) + lumps(q, .05, 33) * .0004
    s.displace(folds); out.append(s.mesh("scarf", "scarf", relax=2))
    # 철모와 위장포
    h = Field(HC - vec(.17, .06, .18), HC + vec(.17, .20, .18), .0028); c = (0, .040, -.010); h.ellipsoid(H(*c), vec(.1170, .1140, .1390), HR, 0); g = h.grid(); u = (g - HC) @ HR
    rim = .022 + .020 * smoothstep(-.02, .10, u[..., 2]) - .012 * smoothstep(.02, -.10, u[..., 2]); flare = np.exp(-np.maximum(0, u[..., 1] - rim) / .016) * .0085; h.f -= flare; inner = Field(h.lo, h.lo + h.v * (np.array(h.n) - 1), h.v); inner.n = h.n; inner.f = np.full(h.n, .05, np.float32); inner.ellipsoid(H(*c), vec(.1060, .1030, .1280), HR, 0)
    def cover(q):
        u = (q - HC) @ HR; th = np.arctan2(u[:, 0], u[:, 2]); low = smoothstep(.085, .035, u[:, 1]); return lumps(q, .11, 41) * .0010 + low * lumps(np.stack([th * .16, u[:, 1] * .35, 0 * th], -1).astype(np.float32), .09, 42) * .0010 - .0030 * np.exp(-((u[:, 1] - .058 - .010 * np.sin(th * 2)) / .0065) ** 2) * (np.linalg.norm(u[:, [0, 2]], axis=1) > .08)
    h.displace(cover); h.f = np.maximum(np.maximum(h.f, rim - u[..., 1]), -(inner.f - flare)); out.append(h.mesh("helmet", "cover", relax=1))
    b = Field(HC - .17, HC + .17, .0026)                                         # 턱끈과 철모 둘레 띠
    for x in (-1, 1):
        pts = [(.104, .030, .018), (.0815, -.020, .026), (.066, -.066, .040), (.030, -.101, .062), (.0, -.108, .072)]
        for a, c_ in zip(pts, pts[1:]): b.capsule(H(x * a[0], a[1], a[2]), H(x * c_[0], c_[1], c_[2]), .0072, None, .001, flat=(HR @ unit((x * 1., -.25, .35)), .42))
    out.append(b.mesh("chinstrap", "strap", relax=1)); return out


def boots():
    out = []
    for x, a, n in ((1, "footR", "R"), (-1, "footL", "L")):
        A = JOINT[a]; R = euler(0, x * 9, 0); W = lambda *p: vec(A[0], 0, A[2] + .0) + R @ vec(*p); f = Field((A[0] - .10, -.01, -.14), (A[0] + .10, .34, .24), .0032)
        f.capsule(A + vec(0, .005, 0), A + vec(-x * .004, .245, .020), .048, .057, 0); f.ellipsoid(W(0, .055, -.018), (.041, .058, .052), R, .02); f.ellipsoid(W(0, .062, .045), (.042, .050, .075), R, .03); f.ellipsoid(W(x * .006, .044, .125), (.047, .037, .062), R, .03)
        f.half(vec(0, .012, 0), (0, -1, 0)); f.half(vec(0, .325, 0), (0, 1, 0)); f.ellipsoid(A + vec(-x * .003, .25, .020), (.048, .07, .048), None, .004, True)
        f.displace(lambda q: lumps(q, .07, 51) * .0016 - .0022 * np.exp(-((q[:, 1] - .125) / .006) ** 2) - .0016 * np.exp(-((q[:, 1] - .150 - .1 * (q[:, 2] - A[2])) / .005) ** 2) + lumps(q, .025, 52) * .0005)
        for i in range(8):
            t = i / 7; y = .098 + .150 * t; z = .068 - .020 * t - .020 * smoothstep(0, .35, np.float32(t)); c = W(0, y, z)
            f.capsule(c + vec(-.020, 0, -.004), c + vec(.020, .006 if i % 2 else -.006, -.004), .0024, None, .0008)
        o = f.mesh("boot" + n, "boot", relax=1)
        s = Field((A[0] - .10, -.01, -.14), (A[0] + .10, .05, .24), .003); s.capsule(W(x * .004, .014, .118), W(0, .014, .02), .0495, .042, 0); s.capsule(W(0, .014, .02), W(0, .014, -.030), .040, .041, .01); s.half(vec(0, .026, 0), (0, 1, 0)); s.half(vec(0, .001, 0), (0, -1, 0)); s.box(W(0, 0, .030), (.09, .0065, .014), .002, R, cut=True)
        for z in np.arange(-.06, .17, .014): s.box(W(0, 0, z), (.09, .004, .0028), .001, R, cut=True)
        out += [o, s.mesh("sole" + n, "sole", relax=0)]
    return out


def gloves():
    out = []
    for n, w, R, fx, th, el in (("R", RW, RR, RF, RT, ER), ("L", LW, LR, LF, LT, EL)):
        f = Field(np.minimum(w, w + R[:, 0] * .14) - .10, np.maximum(w, w + R[:, 0] * .14) + .10, .0018); back = unit(el - w); J = hand(f, w, R, fx, th, back=back); f.capsule(w + back * .075, w + back * .004, .036, .029, .006, flat=(R[:, 1], .88)); seam = stitch(R, J)
        f.displace(lambda q: lumps(q, .09, 61) * .0006 + lumps(q, .035, 62) * .0004 + seam(q)); f.half(w + back * .072, back); out.append(f.mesh("glove" + n, "glove", relax=1))
    return out


def garments(rig=None):
    """시뮬레이션한 옷을 불러와 매끈하게 나누고, 장구에 눌린 자리를 만든다."""
    j, t = load("jacket", "camo"), load("trousers", "camo"); subdivide(j, 2); subdivide(t, 2)
    base = jacket_shape(Field((-.32, .72, -.36), (.32, 1.60, .36), .006), False); p = coords(j); q = (p - CC) @ CR; ang = np.degrees(np.arctan2(q[:, 0], q[:, 2])); d = base.sample(p); inside = np.abs(p[:, 0]) < .24
    near = lambda v, w, s=.022: smoothstep(w + s, w, np.abs(v)); y = p[:, 1]
    press = np.maximum.reduce([near(y - 1.0, .022), near(y - 1.15, .09) * (np.abs(ang) < 95), np.maximum(near(q[:, 0] - .088, .018), near(q[:, 0] + .088, .018)) * (y > 1.08) * (np.abs(q[:, 0]) < .13), near(q[:, 0] * .62 + (y - 1.18) * .78, .015) * (y > .95), near(y - 1.24, .19) * (np.abs(ang) > 140)])
    lim = .000 + .055 * (1 - press) ** 1.5; over = np.maximum(0, d - lim) * inside; p = p - base.gradient(p) * over[:, None]; set_coords(j, p)
    for e, w in ((ER, RW), (EL, LW)):                                             # 소매 끝은 단추로 조인다
        p = coords(j); ax = unit(w - e); L = np.linalg.norm(w - e); s = (p - e) @ ax; o = p - e - s[:, None] * ax; r = np.linalg.norm(o, axis=1); k = (s > L * .55) & (s < L * 1.3) & (r < .10)
        lim = .0395 + .030 * smoothstep(.022, .085, s[k].max() - s); p[k] = (e + s[:, None] * ax + o * np.minimum(1, lim / np.maximum(r, 1e-5))[:, None])[k]; set_coords(j, p)
    b = body(Field((-.34, .70, -.28), (.34, 1.12, .28), .006), arms=False); p = coords(j); low = smoothstep(.985, .955, p[:, 1]); d = b.sample(p); flare = .036 + .010 * smoothstep(.95, .84, p[:, 1]) + .007 * np.sin(np.arctan2(p[:, 0], p[:, 2]) * 7 + 2 * lumps(p, .3, 5)) * smoothstep(.95, .84, p[:, 1])
    set_coords(j, p + b.gradient(p) * (np.maximum(0, flare - d) * low * (np.abs(p[:, 0]) < .27) * (np.abs(p[:, 2]) < .24))[:, None])
    p = coords(t); hi = smoothstep(.80, .86, p[:, 1]); d = b.sample(p); set_coords(t, p - b.gradient(p) * (np.maximum(0, d - .016) * hi)[:, None])
    for o, s in ((j, 71), (t, 73)): c = coords(o); set_coords(o, c + normals(o) * (lumps(c, .075, s) * .0007 + lumps(c, .03, s + 1) * .0003)[:, None])
    return [j, t]


def parts(): return garments() + gear() + head() + boots() + gloves()


# ------------------------------------------------------------------ 가벼운 모양, 텍스처
COUNT = dict(jacket=7600, trousers=4600, straps=2200, buckles=420, vest=4200, pack=1900, roll=520, packstraps=500, face=2600, eyes=420, scarf=1700, helmet=1100, chinstrap=320, bootR=1000, bootL=1000, soleR=260, soleL=260, gloveR=1700, gloveL=1700)
DENSE = dict(face=1.9, eyes=2.4, scarf=1.2, helmet=1.15, gloveR=1.15, gloveL=1.15, pack=.8, roll=.7, packstraps=.7, soleR=.6, soleL=.6)


def blotches(p):
    """가지 모양 얼룩 위장. 특정 군의 실제 무늬를 베끼지 않는다."""
    q = p * vec(1, 1.45, 1); q = q + np.stack([noise3(q, .16, 3.4, 81 + k) for k in range(3)], -1) * .010
    a, b, c = lumps(q, .42, 84), lumps(q, .36, 85), lumps(q, .30, 86); col = np.broadcast_to(vec(.112, .104, .062), p.shape).copy()
    col[a > .15] = (.046, .058, .030); col[(b > .55)] = (.068, .043, .026); col[(np.abs(c) < .16) & (a - b < .8)] = (.017, .017, .014); return col


def compose(pos, ids, dat, nor, has, size):
    ao, curve = dat[..., 0], dat[..., 1]; ridge, crease = smoothstep(.515, .60, curve), smoothstep(.485, .42, curve); big, mid, fine, grain = lumps(pos, .55, 1), noise3(pos, .16, 3.6, 2), noise3(pos, .035, 2.8, 3), noise3(pos, .009, 1.2, 4)
    col = np.full(pos.shape, .1, np.float32); rou = np.full(ids.shape, .85, np.float32); met = np.zeros(ids.shape, np.float32); is_ = lambda n: ids == slot_id(n); h = grain * .22 + fine * .26; u = (pos - HC) @ HR
    def cloth(k, c, fade=1.3, deep=.6, r0=.90):
        c = c * (1 + .06 * fine + .07 * grain + .05 * mid)[..., None]; c = mix(c, c * fade + .008, ridge * .6); c = mix(c, c * deep, crease * .7); col[k] = c[k]; rou[k] = (r0 + .03 * fine)[k]
    flat = lambda *c: np.broadcast_to(vec(*c), pos.shape)
    camo = blotches(pos); cloth(is_("camo"), camo); cloth(is_("cover"), blotches(pos * 1.25 + 3) * .92); cloth(is_("vest"), flat(.070, .064, .038), 1.5); cloth(is_("roll"), flat(.082, .078, .060), 1.3); cloth(is_("scarf"), flat(.112, .098, .076) * (1 + .10 * np.sign(np.sin(pos[..., 1:2] * 2 * math.pi / .011))), 1.3); cloth(is_("glove"), flat(.040, .040, .031), 1.6, .6, .82)
    web = np.sin((pos[..., 0] + pos[..., 1] + pos[..., 2]) * 2 * math.pi / .0032); cloth(is_("strap"), flat(.056, .052, .032) * (1 + .10 * web)[..., None], 1.5)
    k = is_("boot"); c = mix(flat(.020, .018, .016), flat(.075, .062, .050), ridge * .55); col[k] = (c * (1 + .1 * mid)[..., None])[k]; rou[k] = (.52 + .07 * fine + .06 * mid)[k]; k = is_("sole"); col[k] = (.018, .018, .017); rou[k] = .9
    k = is_("metal"); c = mix(flat(.040, .040, .036), flat(.32, .31, .29), ridge * .8); col[k] = c[k]; met[k] = (.5 + .45 * ridge)[k]; rou[k] = .45
    # 먼지와 진흙: 무릎, 팔꿈치, 발목 쪽이 심하다
    y = pos[..., 1]; low = smoothstep(.62, .05, y); knee = np.maximum.reduce([np.exp(-(np.linalg.norm(pos - J_ - vec(0, 0, .05), axis=-1) / .10) ** 2) for J_ in (JOINT["shinR"], JOINT["shinL"], ER, EL)]); dust = np.clip(smoothstep(.1, 2.2, mid + .5 * big + 1.5 * low + 1.2 * knee) * (.35 + .4 * low + .25 * knee) + .15 * low, 0, .85)
    skin, eye = is_("skin"), is_("eye"); body_ = ~(skin | eye); mud = flat(.108, .082, .054) * (1 + .12 * fine)[..., None]; m = mix(col, mud, dust); col[body_] = m[body_]; rou[body_] = mix(rou, np.full_like(rou, .93), dust)[body_]; met[body_] *= (1 - dust)[body_]
    # 살갗: 뺨, 코, 귀는 붉고 눈 아래는 어둡다. 눈썹
    c = flat(.345, .195, .128) * (1 + .05 * mid + .06 * fine + .04 * grain)[..., None]; x, v, z = np.abs(u[..., 0]), u[..., 1], u[..., 2]; g = lambda cx, cy, s: np.exp(-(((x - cx) ** 2 + (v - cy) ** 2) / s ** 2))
    c = mix(c, c * vec(1.10, .70, .66), np.clip(.55 * g(.040, -.025, .022) + .7 * g(0, -.030, .014) + .6 * smoothstep(.068, .078, x), 0, 1)); c = mix(c, c * vec(.72, .60, .60), np.clip(.8 * g(.032, -.008, .011) + .5 * g(.030, .010, .009), 0, 1))
    arc = .0205 + .0035 * np.sin((x - .012) / .042 * math.pi) - .05 * np.maximum(0, x - .040); brow = np.exp(-((v - arc) / .0036) ** 2) * smoothstep(.010, .017, x) * smoothstep(.056, .044, x) * (z > .03); hair = np.clip(brow * (1.05 + .55 * noise3(pos * vec(.5, 2, .5), .006, 1.0, 9)), 0, 1); c = mix(c, flat(.012, .010, .009), hair * .92)
    e = np.sqrt(((x - .0318) / .0142) ** 2 + ((v - .0014) / .0046) ** 2); lash = np.exp(-((e - 1.06) / .16) ** 2) * (z > .04) * np.where(v > .0014, 1, .45); c = mix(c, flat(.020, .013, .011), lash * .85); c = mix(c, flat(.10, .075, .052), np.clip(smoothstep(.4, 2., mid + .4 * fine) * .5, 0, 1)); hairline = smoothstep(.040, .055, v) + smoothstep(.0, -.05, z) * smoothstep(-.03, -.01, v) * (x < .073); c = mix(c, flat(.014, .013, .012), np.clip(hairline, 0, 1) * .9); col[skin] = c[skin]; rou[skin] = (.56 + .06 * fine - .10 * g(0, -.02, .016))[skin]
    d = np.sqrt((x - .0312) ** 2 + (v - .0024) ** 2); c = mix(flat(.42, .37, .33), flat(.060, .030, .016) * (1 + .5 * np.sin(np.arctan2(v - .0024, x - .0312) * 23) * smoothstep(.002, .005, d))[..., None], smoothstep(.0062, .0056, d)); c = mix(c, flat(.004, .004, .004), np.maximum(smoothstep(.0028, .0023, d), np.exp(-((d - .0060) / .0006) ** 2) * .7)); c = mix(c, c * .35, smoothstep(.0014, .0052, np.abs(v - .0014))); col[eye] = c[eye]; rou[eye] = .12
    col *= (.50 + .50 * smoothstep(.12, .92, ao))[..., None]; amp = np.where(skin | eye, .25, 1.); nf = blend_normals(nor, normal_from_height(h * amp, .45, wrap=False)); nf[eye] = nor[eye]; fill = lambda a: grow(a if a.ndim == 3 else a[..., None], has)
    save_set("Soldier", fill(col), fill(met)[..., 0], fill(rou)[..., 0], fill(ao)[..., 0] * .85 + .15, fill(nf))


# ------------------------------------------------------------------ 뼈대
BONES = [("Hips", "hips", "spine", None, .13), ("Spine", "spine", "chest", "Hips", .13), ("Chest", "chest", "neck", "Spine", .14), ("Neck", "neck", "head", "Chest", .06), ("Head", "head", "top", "Neck", .09)]
for q in "RL": BONES += [("UpperArm" + q, "upper" + q, "fore" + q, "Chest", .055), ("Forearm" + q, "fore" + q, "hand" + q, "UpperArm" + q, .042), ("Hand" + q, "hand" + q, "tip" + q, "Forearm" + q, .03), ("Thigh" + q, "thigh" + q, "shin" + q, "Hips", .08), ("Shin" + q, "shin" + q, "foot" + q, "Thigh" + q, .05), ("Foot" + q, "foot" + q, "toe" + q, "Shin" + q, .04)]
ARM, LEG = ["UpperArmR", "ForearmR", "UpperArmL", "ForearmL"], ["ThighR", "ShinR", "ThighL", "ShinL"]
FOLLOW = dict(jacket=["Hips", "Spine", "Chest", "Neck"] + ARM, trousers=["Hips"] + LEG, vest=["Hips", "Spine", "Chest"], straps=["Hips", "Spine", "Chest"], buckles=["Hips", "Spine", "Chest"], pack=["Chest"], roll=["Chest"], packstraps=["Chest"], face=["Head", "Neck"], eyes=["Head"], helmet=["Head"], chinstrap=["Head"], scarf=["Head", "Neck", "Chest"],
              bootR=["FootR", "ShinR"], bootL=["FootL", "ShinL"], soleR=["FootR"], soleL=["FootL"], gloveR=["HandR", "ForearmR"], gloveL=["HandL", "ForearmL"])


def weigh(o, part_name):
    """가장 가까운 뼈를 고른 뒤 이웃과 섞어 관절이 부드럽게 접히게 한다."""
    p = coords(o); names = FOLLOW[part_name]; info = {b[0]: b for b in BONES}; d = []
    for n in names:
        a, b = JOINT[info[n][1]], JOINT[info[n][2]]; v = b - a; t = np.clip((p - a) @ v / (v @ v), 0, 1); d.append(np.linalg.norm(p - a - t[:, None] * v, axis=1) - info[n][4])
    w = np.eye(len(names), dtype=np.float32)[np.argmin(np.stack(d), 0)]; e = np.array([list(x.vertices) for x in o.data.edges])
    for _ in range(9 if part_name in ("jacket", "trousers") else 5):
        s = w.copy(); c = np.ones(len(p), np.float32); np.add.at(s, e[:, 0], w[e[:, 1]]); np.add.at(s, e[:, 1], w[e[:, 0]]); np.add.at(c, e.ravel(), 1); w = s / c[:, None]
    if part_name == "jacket":                                                      # 상의 밑단은 허벅지를 조금 따라간다
        k = smoothstep(.97, .84, p[:, 1]) * .45 * (np.abs(p[:, 0]) < .27); right = smoothstep(-.07, .07, p[:, 0]); w = np.concatenate([w * (1 - k)[:, None], (k * right)[:, None], (k * (1 - right))[:, None]], 1); names = names + ["ThighR", "ThighL"]
    for i, n in enumerate(names):
        g = o.vertex_groups.new(name=n)
        for lv in range(1, 51):
            ids = np.nonzero(np.round(w[:, i] * 50) == lv)[0]
            if len(ids): g.add(ids.tolist(), lv / 50, "REPLACE")


def skeleton():
    a = bpy.data.armatures.new("Armature"); o = link(bpy.data.objects.new("Armature", a)); activate(o); bpy.ops.object.mode_set(mode="EDIT")
    for n, h, t, parent, _ in BONES:
        b = a.edit_bones.new(n); b.head, b.tail = B(JOINT[h]), B(JOINT[t])
        if parent: b.parent = a.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT"); return o


def main(size):
    reset(); highs = parts(); print("HIGH", {o.name: len(o.data.vertices) for o in highs}); shade_ao(highs, .10, 10); print("AO")
    lows = [lighten(o, COUNT[o.name], o.name + "_low") for o in highs]
    for l, o in zip(lows, highs): l.data.transform(Matrix.Scale(DENSE.get(o.name, 1), 4))
    pack(lows, 66, .002)
    for l, o in zip(lows, highs): l.data.transform(Matrix.Scale(1 / DENSE.get(o.name, 1), 4)); weigh(l, o.name)
    nor, dat, has = transfer(list(zip(lows, highs)), size, .007); print("BAKED")
    for o in highs: bpy.data.objects.remove(o)
    whole = join("Soldier", lows); pos = bake(whole, size, "position"); ids = np.rint(bake(whole, size, "id")[..., 0] * 64).astype(int); pos = np.stack([-pos[..., 0], pos[..., 2], -pos[..., 1]], -1); compose(pos, ids, dat, nor, has, size)
    m = preview_material("Soldier"); use_material(whole, m); a, b = with_lod(whole, .33); c = link(bpy.data.objects.new("Soldier_LOD2", a.data.copy())); d = c.modifiers.new("d", "DECIMATE"); d.ratio = .085; apply_mods(c); rig = skeleton()
    for o in (b, c):
        if not o.vertex_groups:
            for g in a.vertex_groups: o.vertex_groups.new(name=g.name)
    for o in (a, b, c): o.parent = rig; k = o.modifiers.new("rig", "ARMATURE"); k.object = rig
    export("Soldier", [a, b, c], rig); np.savez(os.path.join(CACHE, "joints"), **JOINT)
    if os.environ.get("ART_NOSHOW"): return
    b.hide_render = c.hide_render = True; before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", "EnemyRifle.fbx")); g = preview_material("EnemyRifle")
    for o in set(bpy.data.objects) - before:
        if o.type != "MESH": continue
        use_material(o, g); o.hide_render = "LOD1" in o.name; o.matrix_world = Matrix.Translation(B(GUN)) @ o.matrix_world
    render("s_front", B((.9, 1.35, 2.9)), B((0, .9, .1)), 50, (700, 1100), 40, sun=(50, 0, 160)); render("s_face", B((-.42, 1.62, 1.25)), B((.03, 1.52, .15)), 70, (1100, 1100), 48, sun=(45, 0, 200)); render("s_back", B((1.8, 1.5, -2.4)), B((0, .95, 0)), 50, (700, 1100), 40, sun=(50, 0, 60))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if not a: main(int(os.environ.get("ART_SIZE", "2048")))
    else: reset()
    if a and a[0] == "sim": (sim_jacket if a[1] == "jacket" else sim_trousers)()
    if a and a[0] == "clay":
        what = a[1] if len(a) > 1 else "all"; obs = dict(all=parts, cloth=garments, gear=gear, head=head, boots=boots, gloves=gloves)[what](); m = clay(); dark = clay(); dark.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.03, .03, .03, 1)
        for o in obs: use_material(o, dark if o.name == 'eyes' else m)
        views = dict(front=((.5, 1.3, 3.0), (0, .9, .1), 50, (700, 1100)), side=((-2.6, 1.3, 1.6), (0, .9, .1), 50, (700, 1100)), back=((1.6, 1.5, -2.6), (0, .95, .0), 50, (700, 1100)), face=((-.18, 1.66, .75), (.02, 1.62, .05), 85, (800, 800)))
        for v in (a[2].split(",") if len(a) > 2 else ("front", "side", "back", "face")): e, t, l, s = views[v]; render("s_" + v, B(e), B(t), l, s, 24, sun=(50, 0, 150))
