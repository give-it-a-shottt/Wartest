"""rooms.py [rooms] [paver] : 창문 너머로 보이는 방 24칸(Rooms)과 보도블록(Paver).

Rooms 2048 x 2048, 4칸 x 6줄. 한 칸은 창 3.2 x 2.13 m. 밝기는 '창 자리에 놓인 흰 종이가 1'이라서 그대로 반사율로 쓸 수 있다.
0 흰 커튼 1 베이지 커튼 2 반쯤 연 커튼 3 롤 블라인드 / 4 가로 블라인드 5 거실 6 차려 둔 밥상 7 아이 방 / 8 빨래 건조대 9 쌓아 둔 상자 10 책장 11 빈방
12 양쪽 커튼과 어두운 방 13 창가의 화분 14 테이프를 붙인 창 15 신문지를 붙인 창 / 16 깨진 창 17 깨진 창과 커튼 18 불탄 방 19 불탄 커튼 / 20 편의점 진열대 21 찻집 의자 22 학원 책상 23 어두운 가게
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *
W, H, D = 3.2, 2.133, 4.2; rng = np.random.default_rng(5)
_m = {}
def M(c, r=.8, g=None):
    k = (tuple(c), r, g)
    if k not in _m:
        m = bpy.data.materials.new("m"); m.use_nodes = True; p = m.node_tree.nodes["Principled BSDF"]; p.inputs["Base Color"].default_value = (*c, 1); p.inputs["Roughness"].default_value = r
        if g: p.inputs["Transmission Weight"].default_value = 0
        _m[k] = m
    return _m[k]
def B(x, y, z, sx, sy, sz, c, r=.8, turn=0, bev=.01):
    """x 가운데(오른쪽 +), y 아랫면 높이, z 창에서 안으로 들어간 거리"""
    v = [Vector((sx / 2 * a, sz / 2 * b, sy * c_)) for c_ in (0, 1) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))]; o = mesh_object("b", v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], M(c, r)); o.rotation_euler[2] = math.radians(turn); o.location = (x, z, y)
    if bev: d = o.modifiers.new("b", "BEVEL"); d.width = min(bev, min(sx, sy, sz) * .3); d.segments = 2
    return o
def sheet(x0, x1, y0, y1, z, folds, amp, c, r=.9, seed=0, ragged=0.):
    n, m = int((x1 - x0) * 90) + 2, 24; q = np.random.default_rng(seed); ph = q.uniform(0, 6.28, 4); V = []
    for j in range(m):
        t = j / (m - 1)
        for i in range(n):
            s = i / (n - 1); f = math.sin(s * folds * 6.283 + ph[0] + .5 * math.sin(s * 9 + ph[1])) + .35 * math.sin(s * folds * 13.1 + ph[2]); low = y0 + ragged * abs(math.sin(s * 17 + ph[3]) * math.sin(s * 41)) if ragged else y0
            V.append((x0 + (x1 - x0) * s, z + amp * f * (.45 + .55 * (1 - t)), y1 + (low - y1) * (1 - t)))
    o = mesh_object("s", V, [(j * n + i, j * n + i + 1, (j + 1) * n + i + 1, (j + 1) * n + i) for j in range(m - 1) for i in range(n - 1)], M(c, r)); d = o.modifiers.new("s", "SOLIDIFY"); d.thickness = .004; return o
def cyl(x, y, z, r, h, c, r2=None, rough=.6):
    bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=r, radius2=r if r2 is None else r2, depth=h, location=(x, z, y + h / 2)); o = bpy.context.object; o.data.materials.append(M(c, rough)); return o
def shell(wall=(.62, .60, .55), floor=(.30, .20, .12), ceil=(.75, .74, .71), depth=D):
    x, y0, y1 = 1.9, -.45, 2.15
    for a in (((-x, 0, y0), (x, 0, y0), (x, depth, y0), (-x, depth, y0), floor), ((-x, 0, y1), (-x, depth, y1), (x, depth, y1), (x, 0, y1), ceil), ((-x, depth, y0), (x, depth, y0), (x, depth, y1), (-x, depth, y1), wall), ((-x, 0, y0), (-x, depth, y0), (-x, depth, y1), (-x, 0, y1), wall), ((x, 0, y0), (x, 0, y1), (x, depth, y1), (x, depth, y0), wall)): mesh_object("w", a[:4], [(0, 1, 2, 3)], M(a[4]))
    B(0, y0, depth - .02, .9, 2.05, .05, (.42, .30, .19) if wall[0] > .2 else (.02, .018, .017))                                      # 안쪽 문
def curtains(c, gap, seed, z=.10, ragged=0.): w = W / 2 + .1; sheet(-w, -gap, -.3, 2.12, z, 5 * (w - gap), .035, c, seed=seed, ragged=ragged); sheet(gap, w, -.3, 2.12, z, 5 * (w - gap), .035, c, seed=seed + 1, ragged=ragged)
def living(tv=True):
    f = -.45; B(-.55, f, 3.1, 1.9, .42, .85, (.16, .17, .19), .9, 0, .06); B(-.55, f + .40, 3.45, 1.9, .42, .2, (.17, .18, .20), .9, 0, .06); B(-1.45, f, 3.1, .18, .62, .85, (.15, .16, .18), .9, 0, .05); B(.1, f + .42, 3.1, .42, .36, .14, (.55, .32, .16), .9, 12, .05); B(-.4, f, 1.9, 1.1, .36, .55, (.34, .22, .13), .5); B(-.55, f, 2.3, 2.3, .015, 1.6, (.40, .36, .30), .95)
    B(-.6, 1.05, D - .04, 1.0, .62, .03, (.12, .11, .10)); B(-.6, 1.09, D - .06, .92, .54, .03, (.55, .52, .46)); cyl(1.3, f, 3.3, .17, .36, (.75, .74, .70)); [B(1.3 + rng.normal(0, .14), f + .4 + rng.uniform(0, .6), 3.3 + rng.normal(0, .14), .10, .30, .02, (.08, .20, .07), .6, rng.uniform(0, 180), 0) for _ in range(26)]
    if tv: B(1.78, .15, 2.4, .05, .62, 1.05, (.012, .012, .014), .15); B(1.70, f, 2.4, .35, .45, 1.6, (.55, .52, .47), .5)
def table():
    f = -.45; B(0, f + .68, 2.0, 1.5, .05, .85, (.42, .28, .17), .4, 0, .015); [B(a, f, 2.0 + b, .06, .68, .06, (.36, .24, .14)) for a in (-.68, .68) for b in (-.36, .36)]
    for x, z, t in ((-.45, 1.32, 0), (.45, 1.32, 0), (-.45, 2.72, 180), (.45, 2.72, 160)): B(x, f + .42, z, .40, .04, .40, (.34, .22, .13)); q = .19 if t == 0 else -.19; B(x, f + .46, z - q, .40, .46, .035, (.34, .22, .13)); [B(x + a, f, z + b, .035, .42, .035, (.30, .20, .12), bev=0) for a in (-.17, .17) for b in (-.17, .17)]
    top = f + .73
    for x, z in ((-.45, 1.75), (.45, 1.75), (-.45, 2.28), (.45, 2.28)): cyl(x, top, z, .045, .055, (.86, .85, .82), .07); cyl(x, top + .045, z, .062, .02, (.92, .91, .88), .05); cyl(x + .15, top, z, .05, .045, (.80, .80, .78), .065); cyl(x + .15, top + .034, z, .058, .006, (.30, .12, .04)); B(x + .27, top, z, .012, .006, .22, (.6, .6, .6), .3, bev=0)
    for x, z, c in ((0, 2.0, (.55, .10, .04)), (-.18, 2.12, (.16, .30, .08)), (.2, 1.9, (.60, .42, .12)), (0, 1.75, (.35, .20, .10)), (.02, 2.3, (.62, .56, .40))): cyl(x, top, z, .075, .025, (.88, .87, .84), .09); cyl(x, top + .02, z, .07, .018, c, .03)
    cyl(0, 1.38, 2.0, .24, .20, (.80, .74, .60), .08); B(0, 1.56, 2.0, .012, .6, .012, (.1, .1, .1), bev=0); B(-1.55, f, 3.4, .7, 1.75, .7, (.70, .71, .72), .35); B(.9, f, 3.85, 1.7, .9, .6, (.62, .60, .56), .5); B(.9, .95, 3.95, 1.7, .7, .36, (.62, .60, .56), .5)
def kid():
    f = -.45; B(-1.1, f, 3.0, 1.1, .45, 2.0, (.60, .42, .24)); B(-1.1, f + .45, 3.0, 1.05, .16, 1.95, (.22, .38, .60), .95, 0, .05); B(-1.1, f + .55, 3.75, .6, .14, .36, (.80, .78, .72), .95, 0, .05); B(1.1, f + .68, 3.4, 1.2, .04, .6, (.65, .52, .36)); [B(1.1 + a, f, 3.4, .04, .68, .55, (.65, .52, .36)) for a in (-.58, .58)]
    for i in range(9): B(.62 + i * .11, f + .72, 3.45, .06 + .02 * (i % 3), .22 + .05 * (i % 4), .18, [(.6, .1, .08), (.1, .3, .55), (.75, .6, .15), (.15, .42, .2)][i % 4], bev=0)
    for i in range(7): bpy.ops.mesh.primitive_uv_sphere_add(radius=.09 + .03 * (i % 3), location=(-1.35 + i * .13, 2.2 + .15 * (i % 2), f + .70)); bpy.context.object.data.materials.append(M([(.65, .42, .22), (.8, .75, .7), (.8, .45, .5)][i % 3], .95))
    B(-.1, .9, D - .04, .9, .6, .01, (.62, .72, .80)); B(-.1, 1.05, D - .05, .4, .3, .01, (.85, .70, .20))
def rack():
    f = -.45; [B(a, .75, .8, .025, .025, .75, (.75, .76, .78), .3, bev=0) for a in (-1.2, 1.2)]; [B(0, .76, .5 + k * .15, 2.4, .012, .012, (.75, .76, .78), .3, bev=0) for k in range(5)]
    cs = [(.80, .79, .76), (.20, .26, .40), (.62, .18, .16), (.72, .70, .62), (.12, .12, .14), (.45, .55, .62), (.78, .66, .40), (.30, .42, .32)]
    for k in range(3):
        x = -1.15
        while x < 1.0: w = rng.uniform(.2, .5); sheet(x, x + w, .76 - rng.uniform(.35, .85), .775, .5 + k * .3, 2, .012, cs[rng.integers(8)], seed=int(rng.integers(99))); x += w + .05
def boxes():
    for _ in range(16): s = rng.uniform(.35, .6); B(rng.uniform(-1.5, 1.5), -.45 + int(rng.integers(0, 3)) * .42, rng.uniform(1.4, 3.6), s, .42, s * .8, (.42, .29, .17), .9, rng.uniform(-9, 9))
    B(.3, -.45, 1.0, .6, .5, .45, (.44, .31, .18), .9, 14); B(-.7, -.45, 1.1, .55, .4, .5, (.40, .28, .16), .9, -8)
def books(z=3.6):
    for k in range(6):
        B(0, -.45 + k * .42, z, 3.0, .03, .3, (.40, .28, .17)); x = -1.45
        while x < 1.4: w = rng.uniform(.02, .06); h = rng.uniform(.22, .36); B(x, -.42 + k * .42, z - .02, w, h, .2, tuple(rng.uniform(.06, .6, 3)), .7, bev=0); x += w + (.004 if rng.random() < .93 else .3)
def store():
    cs = [(.75, .12, .08), (.85, .65, .12), (.12, .38, .65), (.8, .78, .72), (.15, .5, .22), (.85, .42, .1)]
    for z, x0, x1 in ((2.2, -1.5, .5), (3.7, -1.7, 1.7)):
        for k in range(5):
            y = -.35 + k * .36; B((x0 + x1) / 2, y, z, x1 - x0, .025, .45, (.72, .72, .70), .4, bev=0); x = x0 + .05
            while x < x1 - .1:
                w = rng.uniform(.06, .14); c = cs[rng.integers(6)]; n = int(rng.integers(1, 5))
                for _ in range(n):
                    if x < x1 - .1 and rng.random() < .55: B(x, y + .02, z - .15, w * .92, rng.uniform(.12, .28), .12, c, .45, bev=0)
                    x += w
    B(1.2, -.45, 1.6, .8, .95, .5, (.55, .55, .55), .5); B(1.2, .5, 1.6, .35, .3, .05, (.02, .02, .02), .2)
def cafe():
    for x, z in ((-.9, 1.5), (.8, 1.9), (-.3, 3.1)):
        cyl(x, .25, z, .36, .03, (.40, .27, .16)); cyl(x, -.45, z, .03, .7, (.05, .05, .05)); cyl(x, -.45, z, .22, .02, (.05, .05, .05)); [(cyl(x + a, 0, z + .1, .19, .04, (.12, .11, .10)), B(x + a * 1.25, .02, z + .1, .03, .42, .34, (.12, .11, .10)), [cyl(x + a + p, -.45, z + .1 + q, .012, .45, (.05, .05, .05)) for p in (-.13, .13) for q in (-.13, .13)]) for a in (-.6, .6)]; cyl(x + .1, .28, z, .04, .09, (.85, .84, .80))
    B(.9, -.45, 3.8, 1.6, 1.05, .5, (.24, .16, .10)); [B(-1.2, .55 + k * .4, D - .12, 1.1, .03, .2, (.30, .20, .12)) for k in range(3)]; [cyl(-1.6 + i * .14, .58 + (i % 3) * .4, D - .12, .04, .13, (.7, .68, .62)) for i in range(7)]
def academy():
    for z in (1.6, 2.6, 3.5):
        for x in (-1.2, 0, 1.2): B(x, .22, z, .9, .03, .45, (.62, .52, .38), .5); [B(x + a, -.45, z, .03, .67, .4, (.5, .5, .5), bev=0) for a in (-.42, .42)]; B(x, .02, z + .4, .4, .03, .36, (.2, .3, .45)); B(x, .2, z + .57, .4, .3, .03, (.2, .3, .45))
    B(0, .55, D - .04, 2.6, 1.1, .03, (.03, .10, .07)); [B(x, 2.10, 2.2, .3, .04, 1.2, (.8, .8, .78)) for x in (-1, 1)]
SCENES = {0: lambda: curtains((.80, .79, .76), .0, 1), 1: lambda: curtains((.52, .42, .30), .0, 3), 2: lambda: (living(), curtains((.36, .37, .40), .62, 5)), 3: lambda: (living(False), B(0, .62, .06, W, 1.6, .01, (.66, .62, .54), .9, bev=0)), 4: lambda: [B(0, -.05 + k * .045, .07, W, .004, .042, (.72, .71, .68), .5, bev=0).rotation_euler.__setitem__(0, .75) for k in range(50)], 5: living, 6: table, 7: kid, 8: rack, 9: boxes, 10: books, 11: lambda: None,
 12: lambda: curtains((.44, .40, .36), 1.05, 7), 13: lambda: (living(), B(0, -.10, .35, 2.7, .03, .3, (.5, .4, .3)), [(cyl(-1.15 + i * .38, -.07, .35, .09, .16, [(.45, .20, .10), (.75, .74, .70)][i % 2], .11), [B(-1.15 + i * .38 + rng.normal(0, .07), .08 + rng.uniform(0, .34), .35 + rng.normal(0, .06), .05, .16, .008, (.07, .22, .06), .6, rng.uniform(0, 180), 0) for _ in range(18)]) for i in range(7)]), 14: living, 15: lambda: None, 16: boxes, 17: lambda: (living(), curtains((.62, .58, .50), .35, 9, .12, .7)), 18: lambda: None, 19: lambda: curtains((.05, .045, .04), .75, 11, .12, 1.1), 20: store, 21: cafe, 22: academy, 23: lambda: (books(3.9), B(.6, -.45, 2.4, 1.4, .95, .5, (.2, .18, .16)))}
def shot(i, px):
    reset(); _m.clear(); dark = i in (18, 19); shell((.05, .045, .04), (.03, .028, .026), (.03, .028, .026)) if dark else shell(*[((.62, .60, .55), (.30, .20, .12)), ((.70, .68, .64), (.36, .27, .18)), ((.55, .58, .58), (.22, .20, .18)), ((.66, .60, .50), (.28, .17, .10))][i % 4]); SCENES[i]()
    s = bpy.context.scene; s.world = bpy.data.worlds.new("w"); s.world.use_nodes = True; bg = next(n for n in s.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (1, 1, 1, 1); bg.inputs[1].default_value = 1
    # 창이 난 바깥벽: 방에는 창으로만 빛이 든다
    a, b = W / 2, 3.; [mesh_object("o", v, [(0, 1, 2, 3)], M((.1, .1, .1))) for v in ([(-b, 0, -b), (-a, 0, -b), (-a, 0, b), (-b, 0, b)], [(a, 0, -b), (b, 0, -b), (b, 0, b), (a, 0, b)], [(-a, 0, -b), (a, 0, -b), (a, 0, 0), (-a, 0, 0)], [(-a, 0, H), (a, 0, H), (a, 0, b), (-a, 0, b)])]
    c = bpy.data.cameras.new("c"); far = 7.; c.sensor_width = 36; c.lens = 36 * far / W; o = link(bpy.data.objects.new("c", c)); o.location = (0, -far, H / 2); o.rotation_euler = (math.pi / 2, 0, 0); s.camera = o; s.render.resolution_x, s.render.resolution_y = px, round(px / 1.5); s.cycles.samples = 48; s.cycles.max_bounces = 5; s.cycles.use_denoising = True; s.cycles.denoiser = "OPENIMAGEDENOISE"; s.view_settings.view_transform = "Raw"; s.render.image_settings.file_format = "OPEN_EXR"
    p = os.path.join(PREVIEW, "room.exr"); s.render.filepath = p; bpy.ops.render.render(write_still=True); im = bpy.data.images.load(p, check_existing=False); return read(im)[..., :3].copy()
def shards(h, w, seed, clean=.0):
    """남아 있는 유리 조각: 가장자리에서 안쪽으로 뾰족하게"""
    q = np.random.default_rng(seed); y, x = np.mgrid[0:h, 0:w].astype(np.float32); u, v = x / w * 1.5, y / h; cx, cy = q.uniform(.55, .95), q.uniform(.40, .62); n = 26; ks = np.sort(q.uniform(0, 2 * math.pi, n)); rs = np.where(np.arange(n) % 2, q.uniform(.38, 1.0, n), q.uniform(.10, .30, n)); px, py = cx + rs * np.cos(ks), cy + rs * np.sin(ks); inside = np.zeros((h, w), bool); near = np.full((h, w), 9., np.float32)
    for i in range(n):
        x0, y0, x1, y1 = px[i], py[i], px[i - 1], py[i - 1]; inside ^= ((y0 > v) != (y1 > v)) & (u < (x1 - x0) * (v - y0) / (y1 - y0 + 1e-9) + x0); dx, dy = x1 - x0, y1 - y0; t = np.clip(((u - x0) * dx + (v - y0) * dy) / (dx * dx + dy * dy), 0, 1); near = np.minimum(near, np.hypot(u - x0 - t * dx, v - y0 - t * dy))
    return (~inside).astype(np.float32), np.exp(-near * 150)
def rooms(px=512):
    N = 2048; h = N // 6; out = np.zeros((N, N, 3), np.float32); gloss = np.ones((N, N), np.float32)
    for i in range(24):
        a = shot(i, px); a = np.stack([np.interp(np.linspace(0, a.shape[0] - 1, h), np.arange(a.shape[0]), a[:, x, c]) for c in range(3) for x in range(px)], 1).reshape(h, 3, px).transpose(0, 2, 1); g = np.ones((h, px), np.float32); yy, xx = np.mgrid[0:h, 0:px].astype(np.float32); u, v = xx / px, yy / h
        if i == 14:                                                                    # 폭발에 대비해 붙인 X자 테이프
            for c0 in (.25, .75): t = np.minimum(np.abs((u - c0) * 1.5 - (v - .5) * .72), np.abs((u - c0) * 1.5 + (v - .5) * .72)); k = smoothstep(.030, .026, t) * (np.abs(u - c0) < .235); a = mix(a, np.array((.52, .42, .26)), k * .92); g = np.minimum(g, 1 - k * .8)
        if i == 15: n1 = noise2(h, px, 2.2, 7); cell = np.floor(u * 7) + np.floor(v * 4 + .3 * np.floor(u * 7)) * 9; line = (np.sin(v * h * .9) > .1) * (np.sin(u * 120) > -.8); a = (np.array((.56, .53, .46)) * (1 - .10 * np.sin(cell * 7.7))[..., None] * (1 - .38 * line)[..., None]) * (1 + .05 * n1)[..., None]; g *= .35
        if i in (16, 17, 18, 19): keep, rim = shards(h, px, 20 + i); a = mix(a * (.8 if i < 18 else .6), a * .72 + (.035 if i < 18 else .008), keep); a = a + (rim * keep * (.20 if i < 18 else .07))[..., None]; g = keep
        r, c = i // 4, i % 4; y0 = N - (r + 1) * h; out[y0:y0 + h, c * px:(c + 1) * px] = a; gloss[y0:y0 + h, c * px:(c + 1) * px] = g; print("room", i, round(float(a.mean()), 3))
    save_png(os.path.join(OUT, "Textures", "Rooms_Color.png"), out, None, srgb=True); save_png(os.path.join(OUT, "Textures", "Rooms_Mask.png"), np.stack([np.zeros((N, N)), np.ones((N, N)), np.zeros((N, N))], -1), gloss * .94 + .03)
def paver(N=1024):
    """맞물려 깐 보도블록 1.6 x 1.6 m: 20 x 10 cm를 반 장씩 어긋나게. 두 줄마다 붉은 줄"""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N * 1.6; row = np.floor(y / .1); xs = x + (row % 2) * .1; col = np.floor(xs / .2); fx, fy = xs % .2, y % .1; e = np.minimum(np.minimum(fx, .2 - fx), np.minimum(fy, .1 - fy)); id_ = (col % 8) * 17 + row * 31; r1, r2 = (np.sin(id_ * 12.9898) * 43758.5) % 1, (np.sin(id_ * 78.233) * 12543.1) % 1
    n1, n2, n3 = noise2(N, N, 2.6, 1), noise2(N, N, 1.4, 2), noise2(N, N, 3.4, 3); flat = smoothstep(.0015, .006, e); h = flat * (1 + .22 * (r1 - .5)) + .05 * n2 * flat; red = (np.floor(row / 2) % 4 == 0); base = np.where(red[..., None], np.array((.30, .135, .095)), np.array((.34, .33, .31))) * (.84 + .30 * r2)[..., None]
    c = base * (1 + .08 * n1 + .07 * n2)[..., None]; joint = np.array((.12, .10, .075)) * (1 + .2 * n1)[..., None]; c = mix(joint, c, flat); stain = smoothstep(.7, 2.0, n3 + .4 * n1) * .45; c = mix(c, c * .45, stain); moss = smoothstep(.9, 2.2, -n3 + .3 * n1) * (1 - flat); c = mix(c, np.array((.09, .12, .045)), moss * .7)
    save_set("Paver", c, np.zeros((N, N)), np.clip(.80 + .06 * n2 - .14 * stain, 0, 1), .45 + .55 * flat, normal_from_height(blur(h, .8) * 2.6, 1.), np.clip(h * .5, 0, 1), np.zeros((N, N)))
if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if not a or "paver" in a: paver()
    if not a or "rooms" in a: rooms()
