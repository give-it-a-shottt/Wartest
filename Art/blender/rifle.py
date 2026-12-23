"""주인공의 구형 소총. 실제 5.56mm 구형 제식 소총의 치수(전장 약 1m)를 따르되 상표와 각인은 넣지 않는다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

SIGHT = 66.0   # 총열 중심에서 조준선까지 높이(mm)


def triangle_section(u, scale, n=8):
    """모서리가 둥근 삼각 총열 덮개 단면."""
    corners = [(-26, -24, 11), (26, -24, 11), (9, 23, 10), (-9, 23, 10)]
    pts = []
    c = np.array([[a, b] for a, b, _ in corners], float)
    for i, (px, py, r) in enumerate(corners):
        p = c[i]; a = c[i - 1] - p; b = c[(i + 1) % 4] - p
        a /= np.linalg.norm(a); b /= np.linalg.norm(b)
        half = math.acos(np.clip(a @ b, -1, 1)) / 2
        d = r / math.tan(half)
        center = p + (a + b) / np.linalg.norm(a + b) * (r / math.sin(half))
        s = p + a * d - center; e = p + b * d - center
        t0 = math.atan2(s[1], s[0]); t1 = math.atan2(e[1], e[0])
        dt = (t1 - t0 + math.pi) % (2 * math.pi) - math.pi
        for k in range(n):
            t = t0 + dt * k / (n - 1)
            pts.append((center[0] + r * math.cos(t), center[1] + r * math.sin(t)))
    return [(x * scale * .001, -u * .001, y * scale * .001) for x, y in pts]


def build_body():
    al, st, pl, bright, rub = (slot(n) for n in ("aluminum", "steel", "polymer", "bright", "rubber"))
    P = []
    # --- 윗몸통
    upper = prism("upper", [(0, -13), (0, 13), (-6, 17), (-186, 17), (-192, 12), (-192, -13)], 13.2, al, 3.2, 3)
    cut(upper, box("t", (-98, -36), (-7, 12), (-20, -8.5), al, 0))
    P.append(upper)
    tube = lathe("tube", [(-191, 14), (-189, 16.6), (-4, 16.6), (-2, 15.5), (0, 15.5)], al, 40)
    cut(tube, box("t", (-98, -36), (-7.5, 10), (-24, -8.2), al, 0))
    P.append(tube)
    P.append(lathe("bolt", [(-97, 11.6), (-37, 11.6)], bright, 32))
    P.append(box("bolt_cut", (-92, -72), (5, 9), (-12.6, -9), bright, .4))
    # 손잡이와 가늠자
    handle = prism("handle", [(-8, 14), (-33, 56), (-41, 64), (-148, 64), (-152, 66), (-184, 66), (-187, 58), (-184, 14)], 8.2, al, 1.6, 3)
    cut(handle, prism("t", [(-50, 19), (-62, 46), (-70, 51), (-142, 51), (-152, 44), (-156, 32), (-156, 19)], 20, al, 2.5, 3))
    cut(handle, box("t", (-190, -20), (57.5, 80), (-4.6, 4.6), al, 0))
    bevel(handle, .0005, 1, 50)
    P.append(handle)
    for s in (-1, 1):
        P.append(prism("wing", [(-150, 60), (-154, 72), (-160, 77), (-176, 77), (-183, 71), (-185, 60)], 1.5, al, .6, 2, x=s * 7.6))
    # 구멍 가늠자: 게임에서 표적이 잘 보이도록 실제보다 구멍이 크고 테가 얇다
    seg = 28
    ring = []
    for r, u in ((5.6, -168.4), (5.6, -166), (3.9, -166), (3.9, -168.4)):
        ring.append([(r * math.cos(2 * math.pi * k / seg) * .001, -u * .001, (SIGHT + r * math.sin(2 * math.pi * k / seg)) * .001) for k in range(seg)])
    ring.append(ring[0])
    P.append(loft("aperture", ring, st, caps=False))
    P.append(box("aperture_leg", (-168.4, -166), (54, 61), (-2.6, 2.6), st, .4))
    P.append(lathe("drum", [(-171, 5.4), (-170.4, 6), (-163.6, 6), (-163, 5.4)], st, 20, 67, 0))
    P[-1].data.transform(Matrix.Translation((-.0115, 0, 0)) @ Matrix.Translation((0, .167, .067)) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Translation((0, -.167, -.067)))
    # 장전 손잡이, 노리쇠 전진기
    P.append(box("charge", (-197, -150), (17, 22.5), (-6.4, 6.4), al, .8))
    P.append(prism("charge_t", [(-196, 16.4), (-196, 23), (-204, 23), (-206, 20), (-205, 16.4)], 17.5, al, 1.2, 3))
    P.append(prism("charge_latch", [(-190, 17), (-190, 22), (-203, 22), (-203, 17)], (12, 19.5), st, .8))
    P.append(rod("assist", (-.010, .140, .003), (-.0245, .168, .004), 7.2, al, 24, .8))
    P.append(rod("assist_btn", (-.0235, .166, .004), (-.0275, .174, .0043), 6.0, st, 24, 1.0))
    # 탄피 배출구 덮개 (열린 상태)
    P.append(rod("door_pin", (-.0152, .034, -.0085), (-.0152, .1, -.0085), 1.3, st, 10, .2))
    door = prism("door", [(-96, -.8), (-38, -.8), (-38, .8), (-96, .8)], (0, 19), st, .5)
    door.data.transform(Matrix.Translation((-.0158, 0, -.0095)) @ Matrix.Rotation(math.radians(62), 4, "Y"))
    P.append(door)

    # --- 아랫몸통
    lower = prism("lower", [(-4, -13), (-4, -34), (-9, -38), (-80, -38), (-84, -40), (-142, -41), (-172, -40), (-196, -28), (-203, -12), (-203, 10), (-194, 10), (-193, -13)], 11.4, al, 1.6, 3)
    P.append(lower)
    well = prism("magwell", [(-5, -14), (-6, -60), (-10, -64), (-74, -60), (-79, -52), (-79, -14)], 13.8, al, 2.2, 3)
    cut(well, box("t", (-73.5, -11.5), (-80, -20), 11.4, al, 0))
    bevel(well, .0006, 1, 60)
    P.append(well)
    P.append(prism("well_rib", [(-8, -20), (-8, -55), (-11, -55), (-11, -20)], 14.6, al, .5))
    guard = [(-79, -58), (-84, -66.5), (-130, -66.5), (-139, -58), (-143, -44)]
    inner = [(-141, -42), (-136, -57), (-129, -63.5), (-85.5, -63.5), (-80, -54)]
    P.append(prism("guard", guard + inner, 5.2, al, .9, 2))
    P.append(prism("trigger", [(-107, -38), (-108, -48), (-105.5, -56), (-103, -60.5), (-105.5, -61), (-110, -56), (-113, -48), (-116, -38)], 3.1, st, .9, 3))
    # 핀, 조정간, 멈치
    for (u, w, r) in ((-12, -21, 4.2), (-188, -19, 4.2), (-112, -27, 2.6), (-128, -23, 2.6)):
        P.append(rod("pin", (-.0127, -u * .001, w * .001), (.0127, -u * .001, w * .001), r, st, 20, .5))
    P.append(rod("selector", (.0112, .143, -.026), (.0140, .143, -.026), 6.6, st, 24, .6))
    P.append(prism("selector_arm", [(-139, -23.6), (-139, -28.4), (-160, -28), (-163, -26), (-160, -24)], (11.6, 15.4), st, .9, 3))
    P.append(prism("bolt_catch", [(-76, -6), (-84, -6), (-85, -30), (-82, -33), (-77, -31)], (11.2, 15.2), st, 1.0, 3))
    P.append(rod("mag_button", (-.0112, .066, -.030), (-.0152, .066, -.030), 4.6, st, 20, .7))
    P.append(prism("fence", [(-55, -20), (-55, -38), (-58, -38), (-58, -23), (-79, -23), (-79, -20)], (-14.6, -11), al, .7))
    # 권총 손잡이
    grip = loft("grip", [[((9.5 + 4.6 * (1 - abs(2 * t - 1) ** 2.2)) * math.cos(a) * .001 * (1.0 + .10 * t),
                           -(-157 - 26 * t + (16.5 + 2.5 * t) * math.sin(a) + 2.0 * math.sin(t * 9)) * .001,
                           (-37 - 94 * t + (-4.5) * math.sin(a)) * .001) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)]
                         for t in np.linspace(0, 1, 15)], pl)
    P.append(bevel(grip, .002, 3, 50))
    P.append(prism("grip_tang", [(-150, -34), (-176, -32), (-190, -40), (-187, -47), (-176, -44), (-150, -44)], 8.5, pl, 3, 3))

    # --- 개머리판
    def stock(u):
        t = (-u - 203) / 263
        top = 17 - 1.5 * t
        bottom = -27 - 84 * smoothstep(.02, 1.0, np.float32(t)) ** 1.05
        w = 15.5 + 4.0 * math.sin(min(1, t * 1.3) * math.pi / 2)
        return top, float(bottom), w
    secs = []
    for u in np.linspace(-203, -466, 22):
        top, bot, w = stock(u)
        cy, hh = (top + bot) / 2, (top - bot) / 2
        secs.append([(w * np.sign(math.cos(a)) * abs(math.cos(a)) ** .62 * .001, -u * .001, (cy + hh * np.sign(math.sin(a)) * abs(math.sin(a)) ** .72) * .001)
                     for a in np.linspace(0, 2 * math.pi, 36, endpoint=False)])
    P.append(bevel(loft("stock", secs, pl), .0015, 2, 55))
    top, bot, w = stock(-466)
    P.append(prism("butt", [(-464, top + 1), (-464, bot - 1), (-472, bot - 1), (-473.5, (top + bot) / 2), (-472, top + 1)], w * .93, rub, 3.2, 3))
    for i in range(9):
        z = bot + 12 + i * (top - bot - 20) / 8
        P.append(box("butt_rib", (-474.6, -472), (z - 2, z + 2), w * .72, rub, .6))
    P.append(wire("swivel", [(x * .001, .412, z * .001) for x, z in ((-13, -98), (-14, -112), (14, -112), (13, -98))], 1.7, st))

    # --- 총열 덮개
    guard_secs = [triangle_section(u, sc) for u, sc in ((16, .93), (20, 1.0), (60, 1.0), (150, .95), (296, .84), (301, .78))]
    hg = loft("handguard", guard_secs, pl)
    tools = []
    for i in range(11):
        u = 42 + i * 23
        sc = 1.0 - .16 * (u - 60) / 236 if u > 60 else 1.0
        for s in (-1, 1):
            tools.append(prism("t", [(u - 6, 17 * sc), (u + 6, 17 * sc), (u + 6, 21.5 * sc), (u - 6, 21.5 * sc)], (min(s * 5, s * 30), max(s * 5, s * 30)), pl, 0))
        tools.append(box("t", (u - 6, u + 6), (-40, -21 * sc), (-13, -7), pl, 0)); tools.append(box("t", (u - 6, u + 6), (-40, -21 * sc), (7, 13), pl, 0))
    cut(hg, join("tools", tools))
    P.append(bevel(hg, .0006, 1, 45))
    P.append(lathe("liner", [(18, 15), (298, 13)], bright, 24))
    P.append(lathe("delta", [(0, 17), (1, 22), (3, 27.5), (6, 29), (9, 29), (10, 27.6), (12, 27.6), (13, 28.6), (16, 28), (18, 25)], al, 48))
    P.append(lathe("cap", [(299, 21), (300, 23.5), (304, 23.5), (306, 20), (306, 9)], st, 40))

    # --- 총열과 가늠쇠
    P.append(lathe("barrel", [(-2, 12), (20, 12), (22, 9.2), (300, 9), (306, 9.4), (352, 9.4), (354, 7.7), (486, 7.6), (488, 9), (492, 9)], st, 32))
    for a, b in ((311, 322), (341, 353)):
        P.append(lathe("collar", [(a, 11.4), (a + 1, 12.6), (b - 1, 12.6), (b, 11.4)], st, 32))
    fsb = prism("fsb", [(311, 6), (353, 6), (352, 14), (341, 40), (340, 54), (320, 54), (318, 40), (311, 14)], 6.6, st, 1.4, 3)
    cut(fsb, prism("t", [(320, 14), (343, 14), (334, 37), (325, 37)], 20, st, 1.5, 3))
    P.append(bevel(fsb, .0005, 1, 60))
    for s in (-1, 1):
        ear = prism("ear", [(318, 50), (342, 50), (341, 63), (336, 73), (331, 76), (326, 74), (320, 64)], 1.25, st, .5, 2)
        ear.data.transform(Matrix.Translation((s * .0068, 0, .050)) @ Matrix.Rotation(math.radians(s * 9), 4, "Y") @ Matrix.Translation((0, 0, -.050)))
        P.append(ear)
    P.append(rod("post", (0, -.330, .052), (0, -.330, SIGHT * .001), 1.15, st, 12, .15))
    P.append(rod("post_base", (0, -.330, .050), (0, -.330, .0555), 3.2, st, 14, .3))
    P.append(box("lug", (352, 372), (-17, -9), 4.6, st, 1.0))
    P.append(rod("swivel_pin", (-.006, -.318, -.017), (.006, -.318, -.017), 2.2, st, 12))
    P.append(wire("swivel2", [(x * .001, -.318, z * .001) for x, z in ((-7, -17), (-15, -20), (-15, -31), (15, -31), (15, -20), (7, -17))], 1.6, st))
    P.append(box("fsb_low", (312, 324), (-20, -8), 5, st, 1.2))
    # 소염기
    hider = lathe("hider", [(489, 8.6), (490, 11), (496, 11.2), (498, 10.2), (501, 11.2), (531, 11.2), (534, 9.6), (534, 4.6), (505, 4.6)], st, 36)
    slots = []
    for k in range(6):
        t = box("t", (504, 527), (4, 16), 1.7, st, 0)
        t.data.transform(Matrix.Rotation(math.radians(60 * k + 30), 4, "Y"))
        slots.append(t)
    cut(hider, join("tools", slots))
    P.append(bevel(hider, .0004, 1, 45))
    return join("Rifle", P)


def cartridge(u, v, st, br, x=0.0):
    c = lathe("case", [(u, 4.7), (u + 1.2, 4.7), (u + 1.6, 4.1), (u + 2.6, 4.8), (u + 36, 4.5), (u + 40, 3.2), (u + 45, 3.2)], br, 20, v, x)
    b = lathe("bullet", [(u + 44, 2.85), (u + 50, 2.7), (u + 55, 1.6), (u + 57, .5)], slot("copper"), 20, v, x)
    return [c, b]


def build_magazine():
    st = slot("mag_metal")
    # 뒤쪽 선과 앞쪽 선: 아래로 갈수록 앞으로 휜다
    back = [(-72, -22), (-72, -100), (-69.5, -128), (-64, -156), (-55.5, -184), (-49, -201)]
    front = [(-12.5, -22), (-12.5, -96), (-10, -123), (-4.5, -150), (4, -177), (10.5, -193)]
    P = [prism("mag", front + back[::-1], 10.9, st, 1.5, 3)]
    def rail(t0, t1, half, a, b):
        l = [(f[0] * t0 + k[0] * (1 - t0), f[1] * t0 + k[1] * (1 - t0)) for f, k in zip(front, back)]
        r = [(f[0] * t1 + k[0] * (1 - t1), f[1] * t1 + k[1] * (1 - t1)) for f, k in zip(front, back)]
        cl = lambda q: [(u, min(w, -72 if a else -22)) for u, w in q]
        return prism("rail", cl(l)[(1 if a else 0):] + cl(r)[(1 if a else 0):][::-1], half, st, .7, 2)
    P += [rail(.14, .30, 11.9, True, 0), rail(.42, .58, 11.9, True, 0), rail(.70, .86, 11.9, True, 0)]
    P.append(prism("floor", [(12.5, -192), (11, -197), (-49.5, -206), (-51, -200)], 12.4, st, .9, 3))
    for s in (-1, 1):
        P.append(prism("lip", [(-71, -24), (-71, -17), (-30, -17), (-24, -24)], (min(s * 6.5, s * 10.4), max(s * 6.5, s * 10.4)), st, .8, 2))
    br = slot("brass")
    P += cartridge(-70, -18.5, st, br, 1.2) + cartridge(-70, -26, st, br, -3)
    return join("Magazine", P)


def compose(name, ob, size, seed=0):
    pos = bake(ob, size, "position"); ids = np.rint(bake(ob, size, "id")[..., 0] * 64).astype(int)
    edge = bake(ob, size, "edge", samples=6, radius=.0011)
    ao = bake(ob, size // 2, "ao", samples=24, distance=.05)[..., 0].repeat(2, 0).repeat(2, 1)
    convex = np.clip((1 - edge[..., 0]) * 5.5, 0, 1) * smoothstep(.49, .53, edge[..., 1])
    big = noise3(pos, .11, 3.2, 1); mid = noise3(pos, .035, 2.6, 2); fine = noise3(pos, .009, 2.0, 3); grain = noise3(pos, .0045, .6, 4)
    scr = scratches(size, size // 3, 5 + seed, (.004, .03)); deep = scratches(size, size // 28, 9 + seed, (.01, .06))
    convex *= smoothstep(.45, .85, ao)   # 틈 안쪽은 닳지 않는다
    cavity = 1 - smoothstep(.35, .95, ao)

    col = np.zeros(pos.shape, np.float32); met = np.zeros(ids.shape, np.float32); rou = np.full(ids.shape, .5, np.float32); hgt = np.zeros(ids.shape, np.float32)

    def paint(slot_name, base, bare, m, r, bare_r, wear, grain_h, tint=(1, 1, 1)):
        k = ids == slot_id(slot_name)
        if not k.any():
            return
        amount = smoothstep(.42, .85, convex * wear * (1 + .55 * mid + .3 * fine) + .06 * big * wear)
        amount = np.maximum(amount, np.clip(scr * .35 + deep * .8, 0, 1) * wear * smoothstep(-.3, 1.2, big + .4 * mid))
        c = np.asarray(base, np.float32)[None, None] * (1 + .10 * big + .05 * mid + .035 * grain)[..., None]
        c = mix(c, np.asarray(bare, np.float32) * (1 + .08 * fine[..., None]), amount)
        rr = r + .055 * big + .03 * mid + .02 * grain
        # 손이 닿아 반질반질해진 면
        rr -= .10 * smoothstep(.3, 1.6, big + .3 * mid) * wear
        rr = mix(rr, bare_r, amount)
        col[k], rou[k], hgt[k] = c[k], rr[k], (grain * grain_h - amount * .5 - deep * .7)[k]
        met[k] = (m + (1 - m) * amount * (1 if bare[0] > .2 else 0))[k]

    paint("aluminum", (.040, .042, .046), (.38, .38, .39), .75, .47, .30, 1.0, .10)
    paint("steel", (.026, .026, .028), (.30, .295, .29), .85, .50, .32, .85, .14)
    paint("bright", (.36, .355, .35), (.50, .50, .50), 1.0, .30, .22, .7, .05)
    paint("mag_metal", (.055, .057, .058), (.40, .40, .40), .8, .50, .33, 1.15, .10)
    paint("polymer", (.017, .0165, .016), (.075, .073, .07), .0, .47, .56, .8, .30)
    paint("rubber", (.020, .019, .018), (.06, .058, .055), .0, .72, .8, .6, .35)
    paint("brass", (.62, .42, .17), (.74, .55, .27), 1.0, .30, .24, .4, .03)
    paint("copper", (.60, .27, .15), (.70, .40, .27), 1.0, .30, .24, .4, .03)

    # 틈에 낀 먼지와 기름때
    dust = np.clip(cavity * (.75 + .35 * mid) + .10 * smoothstep(.6, 2, big), 0, 1) * .62
    col[:] = mix(col, np.array((.115, .098, .072)) * (1 + .15 * fine[..., None]), dust * .55)
    rou[:] = mix(rou, .82, dust * .8); met *= 1 - dust * .7
    normal = normal_from_height(hgt, .55, wrap=False)
    save_set(name, col, np.clip(met, 0, 1), np.clip(rou, .12, .95), .35 + .65 * ao, normal)


if __name__ == "__main__":
    size = int(os.environ.get("ART_SIZE", "4096"))
    reset()
    body = smooth(build_body(), 38); mag = smooth(build_magazine(), 38)
    print("TRIS", tris(body), tris(mag))
    if "--clay" in sys.argv:
        for o in (body, mag):
            use_material(o, clay())
        render("rifle_clay_L", (.75, -.05, .12), (0, -.03, -.02), 38, sun=(50, 0, 120))
        render("rifle_clay_R", (-.75, -.05, .16), (0, -.03, -.02), 38, sun=(50, 0, -120))
        render("rifle_clay_near", (-.26, .42, .20), (0, .06, 0), 40, sun=(50, 0, -120))
        sys.exit()
    # 몸통과 탄창이 한 장의 텍스처를 나눠 쓴다
    n_body = len(body.data.polygons)
    joined = join("Joined", [body, mag])
    unwrap(joined, 62, .0015)
    compose("Rifle", joined, size)
    m = preview_material("Rifle")
    use_material(joined, m)
    # 다시 둘로 나눈다
    bm = bmesh.new(); bm.from_mesh(joined.data); bm.faces.ensure_lookup_table()
    parts = []
    for nm, keep in (("Rifle", lambda i: i < n_body), ("Magazine", lambda i: i >= n_body)):
        b = bm.copy(); b.faces.ensure_lookup_table()
        bmesh.ops.delete(b, geom=[f for f in b.faces if not keep(f.index)], context="FACES")
        me = bpy.data.meshes.new(nm); b.to_mesh(me); b.free(); me.materials.append(m)
        parts.append(link(bpy.data.objects.new(nm, me)))
    bm.free(); bpy.data.objects.remove(joined)
    for o in parts:
        smooth(o, 38)
    render("rifle_L", (.75, -.05, .12), (0, -.03, -.02), 38, sun=(50, 0, 120))
    render("rifle_near", (-.24, .36, .17), (0, .06, 0), 40, sun=(50, 0, -120))
    render("rifle_view", (0.0, .30, .0665), (0, -1, .0665), 26, sun=(40, 0, -30))
    export("Rifle", parts)
