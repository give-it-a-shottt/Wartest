"""1인칭 팔: 장갑 낀 손과 예비군 전투복 소매. 총의 원점(총열 중심선, 몸통 앞면)을 기준으로 만든다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sdf import *

V = .0011
FOLD = float(os.environ.get('FOLD', '12'))      # 천의 뻣뻣함: 클수록 주름이 굵다
# 오른손: 권총 손잡이. 손잡이 축에 직각으로 감싼다
RX = unit((-.10, -.24, .96)); RR = frame(RX, (1, .0, .10))
RW = vec(.0335, -.052, -.243)
RF = dict(index=(8, 26, 16), middle=(58, 86, 40), ring=(62, 88, 42), pinky=(66, 86, 44))
RT = ((.62, -.62, .42), (.80, -.60, .05), (.90, -.42, -.05))
# 왼손: 총열 덮개를 아래에서 받친다
LX = unit((.86, .06, .36)); LR = frame(LX, (.10, -1, .05)); LR[:, 2] *= -1
LW = vec(-.060, -.0475, .118)
LF = dict(index=(44, 48, 26), middle=(47, 52, 28), ring=(50, 54, 30), pinky=(52, 58, 34))
LT = ((.30, -.55, .80), (.42, -.62, .66), (.62, -.55, .56))
RE_, LE_ = RW + unit((.32, -.50, -.80)) * .40, LW + unit((-.50, -.60, -.62)) * .46          # 팔꿈치


def glove(name, wrist, R, flex, thumb, elbow):
    lo = np.minimum(wrist, wrist + R[:, 0] * .14) - .085; hi = np.maximum(wrist, wrist + R[:, 0] * .14) + .085
    back = unit(elbow - wrist); f = Field(lo, hi, V); J = hand(f, wrist, R, flex, thumb, back=back)
    W = lambda *p: wrist + R @ np.array(p, np.float32)
    # 손목은 팔 방향을 따라 소매 안으로 들어간다. 조임띠와 손등 보호대
    f.capsule(wrist + back * .040, wrist + back * .004, .0285, .0290, .008, flat=(R[:, 1], .84))
    M = frame(-back, R[:, 1]); f.box(wrist + back * .012 + M[:, 1] * .001, (.0100, .0262, .0318), .012, M, .002); f.box(wrist + back * .012 + M[:, 1] * .0255, (.0085, .0036, .020), .002, M)
    f.box(W(.066, .0165, .000), (.020, .0050, .033), .0045, R, .003)
    for z in (-.024, -.008, .008, .024): f.box(W(.070, .0208, z), (.015, .0030, .0062), .0028, R, .0012)
    seam = stitch(R, J); edge = lambda q: .0010 * np.exp(-((np.abs((q - W(.045, 0, 0)) @ R[:, 1] + .004)) / .0011) ** 2) * (np.abs((q - W(.045, 0, 0)) @ R[:, 0]) < .042)      # 손등과 손바닥 천을 잇는 선
    f.displace(lambda q: lumps(q, .10, 11) * .00045 + lumps(q, .036, 12) * .00026 + seam(q) - edge(q)); f.half(wrist + back * .040, back); o = f.mesh(name, "glove", relax=1)
    # 손바닥 쪽은 가죽: 손과 손가락의 안쪽 절반
    c = coords(o); u = (c - wrist) @ R; h = -(u[:, 1] + .003) / .003; best = np.full(len(c), 9., np.float32)
    for k, pts in J.items():
        for a, b in zip(pts, pts[1:]):
            a, b = np.asarray(a, np.float32), np.asarray(b, np.float32); d = unit(b - a); t = np.clip((c - a) @ d, 0, np.linalg.norm(b - a)); q = c - a - t[:, None] * d; r = np.linalg.norm(q, axis=1); m = (r < best) & (r < .0165) & (u[:, 0] > (.095 if k != "thumb" else .03)); best[m] = r[m]
            ax = -unit(np.cross(R[:, 2], d)) if k != "thumb" else unit(R @ vec(.2, -.75, -.6)); h[m] = (q[m] @ unit(ax - d * (ax @ d)) - .0015) / .0012
    part(o, np.clip(h, 0, 1) * smoothstep(.008, .011, u[:, 0])); return o, J


def sleeve(name, wrist, elbow, seed):
    """소매: 천을 길게 만든 뒤 팔 길이로 밀어 접어 실제 주름을 얻는다."""
    ax = unit(elbow - wrist); L = np.linalg.norm(elbow - wrist); arm_a, arm_b = wrist + ax * .012, wrist + ax * L
    body = Field(np.minimum(arm_a, arm_b) - .09, np.maximum(arm_a, arm_b) + .09, .004).capsule(arm_a - ax * .05, arm_b + ax * .06, .029, .049).mesh("arm", "skin")
    n, m = 56, int(L * 165); side = unit(np.cross(ax, (0, 1, 0))); up = np.cross(side, ax); v, fc = [], []
    for i in range(m + 1):
        t = i / m; r = .0385 + .0235 * smoothstep(.02, .65, np.float32(t)) + (.0015 * math.sin(t * 40) if t > .1 else 0)
        c = arm_a + ax * (t * (L - .012))
        for k in range(n): a = 2 * math.pi * k / n; v.append(c + (side * math.cos(a) + up * math.sin(a)) * r)
    fc = [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(m) for k in range(n)]
    o = mesh_object(name, to_blender(np.array(v)), fc, slot("camo")); fix_normals(o)
    j = lumps(coords(o), .20, seed)[:, None] * normals(o) * .0022; set_coords(o, coords(o) + j)
    along = lambda p: (p - arm_a) @ ax / (L - .012)
    pin = lambda p: np.maximum(smoothstep(.055, .03, along(p)), smoothstep(.95, .99, along(p)))
    drape(o, [body], pin, .0, 40, .003, 12, FOLD, .8, move=lambda p: p - ax * ((L * .20) * np.clip(along(p), 0, 1) ** 1.0)[:, None])
    bpy.data.objects.remove(body)
    # 접힌 만큼 줄어든 길이를 되돌린다: 팔 전체를 따라 늘려 화면 밖까지 닿게 한다
    subdivide(o, 2)
    p = coords(o); q = normals(o); set_coords(o, p + q * (lumps(p, .07, seed + 3) * .00045)[:, None])
    # 소매 끝단: 두꺼운 띠와 단추 덮개
    cuff = Field(arm_a - .08, arm_a + .08, .0016); cuff.capsule(arm_a - ax * .002, arm_a + ax * .034, .0415, .0425, 0); cuff.capsule(arm_a - ax * .05, arm_a + ax * .003, .0365, .0365, .003, cut=True)
    cuff.half(arm_a - ax * .004, -ax); cuff.half(arm_a + ax * .032, ax)
    cuff.box(arm_a + ax * .015 + side * .040, (.020, .010, .004), .003, np.stack([up, ax, side], 1), .002)
    cuff.displace(lambda r: lumps(r, .11, seed + 5) * .0010)
    return [o, cuff.mesh(name + "_cuff", "camo", relax=1)]


# 휴대폰을 쥔 왼손: 화면은 -z를 보고 손바닥이 뒤를 받친다. 원점은 휴대폰 가운데
PX = unit((.84, .54, .06)); PR = frame(PX, (0, .0, 1)); PR[:, 2] *= -1
PW = vec(-.050, -.066, .0265)
PF = dict(index=(26, 52, 40), middle=(30, 58, 42), ring=(34, 60, 44), pinky=(38, 62, 46))
PT = ((.22, -.46, .86), (.60, -.42, .68), (.82, -.20, .54))
PE = PW + unit((-.42, -.88, .30)) * .40


def digital_camo(p):
    """화강암 디지털 무늬를 흉내 낸 네모 점 위장. 실제 점 크기는 5 mm."""
    q = np.floor(p / .0052) * .0052
    a, b, c = (noise3(q, s, 3.6, 70 + i, 64) for i, s in enumerate((.42, .30, .20)))
    col = np.broadcast_to(np.array((.118, .124, .098), np.float32), p.shape).copy()                 # 바탕: 회녹색
    for m, k in ((a + .3 * c > .30, (.066, .078, .048)), (b + .3 * c > .55, (.092, .070, .048)), (a - b * .5 < -.95, (.200, .190, .152)), (c * .8 + b * .5 < -1.05, (.026, .027, .024))): col[m] = k
    return col


def compose(name, low, pos, ids, nor, dat, has, size):
    """부위별 색, 거칠기, 때."""
    ao, curve = dat[..., 0], dat[..., 1]; ridge = smoothstep(.515, .58, curve); crease = smoothstep(.49, .43, curve)
    big, mid, fine = lumps(pos, .30, 1), noise3(pos, .09, 3.6, 2), noise3(pos, .022, 2.8, 3); grain = noise3(pos, .006, 1.2, 4)
    col = np.full(pos.shape, .1, np.float32); rou = np.full(ids.shape, .85, np.float32); nf = nor.copy()
    k = ids == slot_id("camo")
    if k.any():
        c = digital_camo(pos) * (1 + .05 * fine + .06 * grain)[..., None]
        c = mix(c, c * 1.35 + .012, ridge * .55); c = mix(c, c * .62, crease * .6)                     # 접힌 모서리는 바래고 골은 어둡다
        c = mix(c, np.array((.150, .118, .080)), np.clip(smoothstep(.2, 2.0, mid + .5 * big) * .45, 0, 1)); col[k] = c[k]; rou[k] = (.88 + .03 * fine)[k]
    leather = part_of(dat); glove_ = ids == slot_id("glove"); k = glove_ & (leather < .5)
    if k.any():
        c = np.array((.030, .031, .027), np.float32) * (1 + .10 * mid + .10 * fine + .08 * grain)[..., None]
        c = mix(c, np.array((.085, .080, .066)), ridge * .5); c = mix(c, np.array((.135, .108, .076)), np.clip(smoothstep(.5, 2.2, mid + .3 * fine) * .4 + crease * .25, 0, 1)); col[k] = c[k]
        rou[k] = (.66 + .06 * fine + .05 * mid - .14 * ridge)[k]
    k = glove_ & (leather >= .5)
    if k.any():
        c = np.array((.092, .066, .042), np.float32) * (1 + .12 * mid + .14 * fine + .10 * grain)[..., None]
        c = mix(c, np.array((.150, .112, .076)), ridge * .5); c = mix(c, np.array((.030, .024, .018)), np.clip(smoothstep(-.2, 1.8, mid + .4 * big) * .55 + crease * .5, 0, 1)); col[k] = c[k]
        rou[k] = (.58 + .07 * fine + .06 * mid - .12 * ridge)[k]
    col *= (.55 + .45 * smoothstep(.15, .9, ao))[..., None]
    h = grain * .22 + fine * .30; d = normal_from_height(h, .5, wrap=False); nf = blend_normals(nf, d)
    fill = lambda a: grow(a if a.ndim == 3 else a[..., None], has)
    save_set(name, fill(col), np.zeros((size, size), np.float32), fill(rou)[..., 0], fill(ao)[..., 0] * .8 + .2, fill(nf))


def build():
    gr, _ = glove("GloveR", RW, RR, RF, RT, RE_); gl, _ = glove("GloveL", LW, LR, LF, LT, LE_)
    return [gr] + sleeve("SleeveR", RW, RE_, 4), [gl] + sleeve("SleeveL", LW, LE_, 9)


def main(size):
    reset(); r, l = build(); g, _ = glove("GloveP", PW, PR, PF, PT, PE); off = B((3, 0, 0))
    p = [g] + sleeve("SleeveP", PW, PE, 14)
    for o in p: o.data.transform(Matrix.Translation(off))                          # 굽는 동안 겹치지 않게 떼어 둔다
    highs = r + l + p; shade_ao(highs, .05, 12); print("AO")
    lows = [lighten(o, 7000 if "Glove" in o.name else (900 if "cuff" in o.name else 4200), o.name + "_low") for o in highs]
    pack(lows); nor, dat, has = transfer(list(zip(lows, highs)), size, .004); print("BAKED")
    for o in highs: bpy.data.objects.remove(o)
    n = [len(o.data.polygons) for o in lows]; whole = join("All", [link(bpy.data.objects.new("t", o.data.copy())) for o in lows])
    pos = bake(whole, size, "position"); ids = np.rint(bake(whole, size, "id")[..., 0] * 64).astype(int); bpy.data.objects.remove(whole)
    pos = np.stack([-pos[..., 0], pos[..., 2], -pos[..., 1]], -1); compose("Arms", None, pos, ids, nor, dat, has, size)
    for o in lows[6:]: o.data.transform(Matrix.Translation(-off))
    m = preview_material("Arms"); out = [join("ArmR", lows[:3]), join("ArmL", lows[3:6]), join("ArmPhone", lows[6:])]
    for o in out: use_material(o, m)
    export("Arms", out)
    if os.environ.get("ART_NOSHOW"): return
    # 확인용 그림
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", "Rifle.fbx")); gun = [o for o in bpy.data.objects if o not in before]
    rm = preview_material("Rifle")
    for o in gun:
        if o.type == "MESH": use_material(o, rm)
    out[2].hide_render = True
    render("arms_hip", B((-.10, .16, -.42)), B((.02, -.02, .15)), 24, (1200, 800), 32, sun=(50, 0, 140)); render("arms_L", B((-.36, .10, -.02)), B((-.02, -.04, .10)), 40, (900, 600), 32, sun=(50, 0, 120))
    for o in gun + out[:2]: o.hide_render = True
    out[2].hide_render = False; import world; bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "Models", "Phone.fbx"))
    render("arms_phone", B((0, .02, -.34)), B((0, -.05, 0)), 35, (900, 600), 32, sun=(50, 0, 160))


if __name__ == "__main__": main(int(os.environ.get("ART_SIZE", "2048")))
