"""family.py : 미션 6의 어머니(ManMom)와 붉은 벽돌(Brick), 파마머리(Hair) 그림.
몸은 다듬어 둔 세진의 모델에서 시작하고, 얼굴은 부드럽게 고치고, 군복 자리에는 뜨개 카디건과 꽃무늬 바지를 칠한다. 머리와 앞치마는 새로 빚는다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from people import *
import people

people.FACES["Mom"] = (looks(jaw=-4.6, chin=-3.0, chinw=-2.6, cheek=1.0, fat=2.2, nosew=-1.9, nose=-1.7, bridge=-2.2, brow=-3.0, lip=1.0), (-.020, -5.0), (.99, .95, .92), -.95, 0, 0, .55)


def part(t):
    """머리카락이 시작되는 높이(m). t는 얼굴 앞에서 돌아간 각도."""
    return 1.7040 - .0050 * np.cos(np.radians(t * 4)) - .0520 * smoothstep(34, 66, t) - .0480 * smoothstep(66, 88, t) - .0300 * smoothstep(100, 140, t) + .0040 * np.sin(np.radians(t * 11))


def hair(man, head):
    """짧은 파마머리: 머리통보다 2~3cm 부풀고, 귀를 반쯤 덮고, 목덜미에서 끝난다."""
    zc = head.zc; tab = np.nan_to_num(head.r); R = man.R.astype(np.float32); G = lambda q: man.game(np.asarray(q, np.float32)[None])[0].astype(np.float32); C = G((0, 1.69, zc)); f = Field(C - .19, C + .19, .0026)
    f.ellipsoid(G((0, 1.694, zc - .008)), (.0985, .0885, .1110), R, 0); f.ellipsoid(G((0, 1.655, zc - .030)), (.0980, .0820, .0850), R, .02); q = man.face(f.grid().reshape(-1, 3)).reshape(*f.n, 3); t = np.degrees(np.arctan2(np.abs(q[..., 0]), q[..., 2] - zc)); y = q[..., 1]
    curl = lambda p: lumps(p, .032, 61) * .0030 + lumps(p, .017, 62) * .0008 + lumps(p, .09, 63) * .0030; f.displace(curl)
    # 얼굴이 드러나는 자리: 이마 위에서 갈라져 관자놀이를 지나 귀 앞으로 내려온다
    line = part(t); f.f = np.maximum(f.f, (line - y) * .8)
    i, j, rad = head.table(q.reshape(-1, 3)); skull = (rad - bilinear(np.where(tab > 0, tab, .09), i, j)).reshape(f.n); f.f = np.maximum(f.f, np.where(y < 1.772, -.0040 - skull, -1))      # 머리통 안쪽은 비운다
    o = tidy(f.mesh("hair", "hair", relax=3), .05); return o


def apron(r):
    """가슴까지 오는 앞치마와 목끈, 허리끈."""
    y, lx, lz = r.grid[..., 1], r.loc[..., 0], r.loc[..., 2]; hip = np.degrees(np.arctan2(r.grid[..., 0], r.grid[..., 2])); ang = mix(np.degrees(np.arctan2(lx, lz)), hip, smoothstep(1.12, .98, y)); half = np.where(y > 1.06, 27 + 9 * smoothstep(1.30, 1.06, y), 62)
    a = r.shell(-.006, .0135, y - 1.315, .735 - y, (np.abs(ang) - half) * .0022); a.displace(lambda p: lumps(p * vec(1, .35, 1), .07, 71) * .0014 * smoothstep(1.05, .80, p[..., 1]) + lumps(p, .11, 72) * .0012)
    for y0, x, z, h in ((.965, -.075, 0, .058), (.965, .075, 0, .058)): p, R = r.on(x * 220 - 11, y0, .0155); a.box(p, (.060, h, .0035), .003, R, .0015)
    band = r.shell(-.002, .0150, np.abs(y - 1.055) - .017); a.add(band, .002); k = straps_over(r, .070, 1.27, .011, .0060); k.f = np.maximum(k.f, .01 - lz); a.add(k, .002); return tidy(a.mesh("apron", "apron", relax=1), .02)


def slim(man):
    """목을 가늘게, 어깨를 조금 좁게."""
    n = JOINT["neck"]
    for o in man.lod:
        p = coords(o); w = man.weights(o); k = np.clip(w["Neck"] * 1.2 + .35 * smoothstep(1.47, 1.53, p[:, 1]) * (w["Chest"] > .4), 0, 1) * smoothstep(1.62, 1.56, p[:, 1]); a = n + vec(0, 0, .012); p[:, 0] += (a[0] - p[:, 0]) * .17 * k; p[:, 2] += (a[2] - p[:, 2]) * .15 * k; set_coords(o, p)


def knitwear(man):
    """군복의 주머니와 깃과 빳빳한 주름을 다려서 헐렁한 뜨개옷으로 만든다. 손과 얼굴은 건드리지 않는다."""
    for o, rounds in zip(man.lod, (70, 26, 8)):
        p = coords(o).astype(np.float64); w = man.weights(o); hands = np.min([np.linalg.norm(p - JOINT[k], axis=-1) for k in ("handR", "handL")], 0); keep = smoothstep(.93, .97, p[:, 1]) * smoothstep(1.575, 1.545, p[:, 1]) * smoothstep(.10, .15, hands) * (w["Head"] < .25)
        e = np.array([x.vertices[:] for x in o.data.edges]); n = np.bincount(e.ravel(), minlength=len(p)); keep = keep * (n > 0)
        for i in range(rounds):
            for k in (.55, -.565):
                m = np.stack([np.bincount(e[:, 0], p[e[:, 1], a], len(p)) + np.bincount(e[:, 1], p[e[:, 0], a], len(p)) for a in range(3)], 1) / np.maximum(n, 1)[:, None]; p += (m - p) * (k * keep)[:, None]
        set_coords(o, p.astype(np.float32))


def metres(o, centre):
    """둘레를 따라 편 실제 크기 UV."""
    p = coords(o); d = p - centre; a = np.arctan2(d[:, 0], d[:, 2]); m = o.data; n = m.uv_layers.new(name="UVMap") if not m.uv_layers else m.uv_layers[0]; n.name = "UVMap"; r = float(np.median(np.hypot(d[:, 0], d[:, 2])))
    for f in m.polygons:
        b = [a[v] for v in f.vertices]; w = [x + 2 * math.pi if x < 0 and max(b) - min(b) > math.pi else x for x in b]
        for l, x, v in zip(f.loop_indices, w, f.vertices): n.data[l].uv = (x * r, p[v, 1])


def age(c, man, head, pos):
    """쉰여섯의 얼굴: 숱 많은 눈썹을 지우고 가늘게 다시 그리고, 눈가와 입가와 이마에 잔주름을 넣는다. 좌우가 똑같다."""
    q = man.face(pos.reshape(-1, 3)).reshape(pos.shape); on = (np.hypot(q[..., 0], q[..., 2] - head.zc) < .16) & (q[..., 1] > 1.53) & (q[..., 2] - head.zc > -.02); k = np.nonzero(on); x, y, z = np.abs(q[k][:, 0]) * 1000, q[k][:, 1] * 1000, q[k][:, 2] - head.zc; v = c[k].copy(); flesh = np.median(v[(np.abs(y - 1700) < 6) & (x < 30)], 0); n = noise3(np.stack([x, y, z * 1000], 1) / 1000, .012, 2., 404)
    b = smoothstep(1662, 1667, y - (x - 30) * .06) * smoothstep(1688, 1683, y) * smoothstep(4, 9, x) * smoothstep(58, 52, x) * smoothstep(.01, .03, z); v = mix(v, flesh * (1 + .05 * n)[:, None], b * .97)
    arc = 1671.5 + 3.2 * np.sin(np.clip((x - 13) / 36, 0, 1) * math.pi * .78) - .0030 * np.maximum(x - 34, 0) ** 2; line = np.exp(-(np.abs(y - arc) / (2.9 - .045 * np.maximum(x - 20, 0))) ** 3) * smoothstep(12, 17, x) * smoothstep(49, 43, x) * smoothstep(.01, .03, z); v = mix(v, v * vec(.10, .075, .07), np.clip(line * (.86 + .16 * n), 0, 1))
    def crease(pts, wide, deep):
        d = np.full(len(x), 99.); p = np.stack([x, y], 1)
        for a, e in zip(np.array(pts, float)[:-1], np.array(pts, float)[1:]): t = np.clip(((p - a) @ (e - a)) / ((e - a) @ (e - a)), 0, 1); d = np.minimum(d, np.linalg.norm(p - a - t[:, None] * (e - a), axis=1))
        return np.exp(-(d / wide) ** 2) * deep
    w = crease([(17, 1606), (23, 1598), (28, 1586), (30, 1576)], 2.0, .42) + crease([(17, 1606), (23, 1598), (28, 1586), (30, 1576)], 6., .16) + crease([(25, 1569), (27, 1560), (26, 1554)], 1.8, .24) + crease([(16, 1636), (26, 1632), (37, 1634), (43, 1638)], 1.7, .30) + crease([(20, 1630), (30, 1626), (40, 1629)], 3.2, .16)
    for dy, up in ((3, 5), (-1, 0), (-5, -5)): w = w + crease([(48, 1648 + dy), (55, 1649 + dy + up * .6), (61, 1650 + dy + up)], .9, .26)
    for h, a in ((1690, .16), (1698, .14)): w = w + crease([(0, h), (18, h + 1.2), (36, h - .8), (46, h - 4)], 1.1, a)
    w = np.clip(w * 1.55 * smoothstep(-.01, .02, z) * (1 + .15 * n), 0, .8); v = mix(v, v * vec(.50, .38, .34), w); blush = np.exp(-(((x - 42) / 13) ** 2 + ((y - 1614) / 11) ** 2)); v = mix(v, v * vec(1.05, .90, .88), blush * .6)
    lips = np.exp(-(((x / 23) ** 2 + ((y - 1575) / 8.0) ** 2)) ** 3) * smoothstep(.04, .06, z); v = mix(v, v * vec(1.05, .74, .74), lips * .8)
    spot = noise3(np.stack([x + 200 * (q[k][:, 0] > 9), y, z * 1000], 1) / 1000, .0052, 2.2, 411); v = mix(v, v * vec(.80, .70, .62), smoothstep(1.7, 2.5, spot) * smoothstep(24, 40, x) * smoothstep(1650, 1630, y) * smoothstep(1580, 1600, y) * .55)
    t = np.degrees(np.arctan2(np.abs(q[k][:, 0]), z)); gap = part(t) * 1000 - y; roots = noise3(np.stack([x * 6, y * .7, z * 6000], 1) / 1000, .012, 1.3, 412); v = mix(v, np.array((.060, .042, .034)), smoothstep(9, -1, gap + 2.6 * roots) * .92); out = c.copy(); out[k] = v; return np.clip(out, 0, 1)


def dress(name, man, head, pos, base):
    """군복을 집에서 입는 옷으로 바꿔 칠한다."""
    c = age(paint_face(name, man, head, pos, base), man, head, pos); lum = base.mean(-1); s = lum.copy()
    for r in (2, 5, 11, 23): s = (s + np.roll(s, r, 0) + np.roll(s, -r, 0) + np.roll(s, r, 1) + np.roll(s, -r, 1)) / 5
    fold = np.clip(lum / np.maximum(s, .01), .5, 1.5) ** .32; soft_ = base.copy()
    for r in (1, 2, 4, 8): soft_ = (soft_ + np.roll(soft_, r, 0) + np.roll(soft_, -r, 0) + np.roll(soft_, r, 1) + np.roll(soft_, -r, 1)) / 5
    y = pos[..., 1]; q = man.face(pos.reshape(-1, 3)).reshape(pos.shape); warmth = soft_[..., 0] / np.maximum(soft_[..., 2], .004); near = np.min([np.linalg.norm(pos - JOINT[k], axis=-1) for k in ("handR", "handL", "tipR", "tipL") if k in JOINT], 0)
    up = (np.hypot(q[..., 0], q[..., 2] - head.zc) < .16) & (q[..., 1] > 1.525) & ((warmth > 1.68) & (soft_[..., 0] > np.where(q[..., 2] - head.zc < .035, .21, .10)) | (q[..., 1] > 1.585) & (q[..., 2] - head.zc > .035) | (q[..., 1] > 1.635)); keep = up | (near < .125) & (warmth > 1.55) & (soft_[..., 0] > .15)
    p = pos.reshape(-1, 3); n1 = lumps(p, .16, 81).reshape(y.shape); n2 = noise3(p, .012, 1.4, 82).reshape(y.shape); rib = .5 + .5 * np.sin(y * 2 * math.pi / .0062) * np.sin((pos[..., 0] + pos[..., 2]) * 2 * math.pi / .0085)
    knit = np.array((.255, .098, .108)) * (fold * (.80 + .24 * rib) * (1 + .06 * n1 + .05 * n2))[..., None]; cell = np.floor(p / .036); h = (np.sin(cell @ np.array((12.9898, 78.233, 37.719))) * 43758.5) % 1; g = np.linalg.norm(p - (cell + .5) * .036 - .009 * np.stack([np.sin(h * 40), np.cos(h * 55), np.sin(h * 71)], -1), axis=-1); flower = (smoothstep(.0135, .0095, g) * (h > .45)).reshape(y.shape); heart = (smoothstep(.0050, .0030, g) * (h > .45)).reshape(y.shape); tint = np.where((h > .72)[:, None], np.array((.42, .16, .17)), np.array((.50, .42, .34))).reshape(*y.shape, 3)
    pants = mix(np.broadcast_to(np.array((.030, .034, .062)), base.shape), tint, flower * .85); pants = mix(pants, np.broadcast_to(np.array((.48, .36, .08)), base.shape), heart) * (fold * (1 + .06 * n2))[..., None]; shoes = np.array((.26, .24, .22)) * (fold * (1 + .05 * n2))[..., None]
    dress.cloth = ~keep; dress.rib = np.where(y > .905, .5 + .5 * np.sin(np.arctan2(pos[..., 0] - .0, pos[..., 2]) * 2 * math.pi * 15) * (.75 + .25 * np.sin(y * 2 * math.pi / .010)), .5 + .12 * n2).astype(np.float32)
    cloth = np.where((y > .905)[..., None], knit, np.where((y > .125)[..., None], pants, shoes)); return np.clip(np.where(keep[..., None], c, cloth), 0, 1).astype(np.float32)


def mom(size=2048):
    reset(); M = Man("Sejin"); H = Head(M); k = link(bpy.data.objects.new("t", M.lod[0].data.copy())); use_material(k, slot("skin")); b = bake(k, 4096, "position"); bpy.data.objects.remove(k); c = linear(os.path.join(ART, "Textures", "Sejin_Color.png")); pos = np.stack([-b[..., 0], b[..., 2], -b[..., 1]], -1)
    col = dress("Mom", M, H, pos, c); col = col.reshape(size, 4096 // size, size, 4096 // size, 3).mean((1, 3)); save_png(os.path.join(OUT, "Textures", "ManMom_Color.png"), col, None, srgb=True)
    small = lambda a: a.reshape(size, 4096 // size, size, 4096 // size, -1).mean((1, 3)); raw = to_srgb(linear(os.path.join(ART, "Textures", "Sejin_Normal.png"))[..., :3]); old = small(raw) * 2 - 1; on = small(dress.cloth.astype(np.float32)); new = normal_from_height(small(dress.rib)[..., 0] * .9, 1., wrap=False); n = old * vec(.30, .30, 1) + new * vec(1, 1, 0); n = mix(old, n, on); n /= np.linalg.norm(n, axis=-1, keepdims=True); save_png(os.path.join(OUT, "Textures", "ManMom_Normal.png"), n * .5 + .5); print("PAINTED")
    slim(M); knitwear(M); warp(M, H, np.zeros_like(H.r), people.FACES["Mom"][0], people.FACES["Mom"][1]); H = Head(M); hi = dict(hair=hair(M, H), apron=apron(Suit(M))); low = {}; people.RIGID["hair"] = "Head"; people.LOOSE["apron"] = ("Chest", "Spine", "Hips"); mats = {n: bpy.data.materials.new(m) for n, m in (("hair", "Hair"), ("apron", "Apron"))}
    for n, o in hi.items():
        x = lighten(o, dict(hair=15000, apron=3400)[n], n + "_low"); x.data.shade_smooth(); metres(x, M.game(np.array((0, 1.69, H.zc))) if n == "hair" else vec(0, 1, .0)); cling(x, M); use_material(x, mats[n]); low[n] = x; bpy.data.objects.remove(o); print(n, len(x.data.polygons))
    body = bpy.data.materials.new("ManMom"); out = []
    for k in range(3):
        b = link(bpy.data.objects.new("b", M.lod[k].data.copy())); [b.vertex_groups.new(name=g.name) for g in M.lod[k].vertex_groups]; use_material(b, body); b.data.uv_layers[0].name = "UVMap"; extra = []
        for n, l in low.items():
            x = link(bpy.data.objects.new("g", l.data.copy())); [x.vertex_groups.new(name=g.name) for g in l.vertex_groups]; use_material(x, mats[n])
            if k: d = x.modifiers.new("d", "DECIMATE"); d.ratio = (1, .30, .07)[k]; apply_mods(x)
            extra.append(x)
        o = join(f"ManMom_LOD{k}", [b] + extra); o.name = f"ManMom_LOD{k}"; o.data.shade_smooth(); out.append(o)
    for l in [*low.values(), *M.lod]: l.hide_render = True
    rig = skeleton()
    for o in out: o.parent = rig; a = o.modifiers.new("rig", "ARMATURE"); a.object = rig
    export("ManMom", out, rig); o = out[0]
    for x in out[1:]: x.hide_render = True
    for m, f in (("ManMom", "ManMom_Color.png"), ("Hair", "Hair_Color.png"), ("Apron", None)):
        nt = bpy.data.materials[m]; nt.use_nodes = True; t = nt.node_tree; t.nodes.clear(); a, p = t.nodes.new("ShaderNodeOutputMaterial"), t.nodes.new("ShaderNodeBsdfPrincipled"); p.inputs["Roughness"].default_value = .68; t.links.new(p.outputs[0], a.inputs[0])
        if f:
            i = t.nodes.new("ShaderNodeTexImage"); i.image = bpy.data.images.load(os.path.join(OUT, "Textures", f)); t.links.new(i.outputs[0], p.inputs["Base Color"])
            if m == "Hair": u, v = t.nodes.new("ShaderNodeUVMap"), t.nodes.new("ShaderNodeVectorMath"); u.uv_map = "UVMap"; i.extension = "REPEAT"; uvs = np.array([d.uv[:] for d in o.data.uv_layers["UVMap"].data]); print("UV", [x.name for x in o.data.uv_layers], uvs.min(0), uvs.max(0)); v.operation = "SCALE"; v.inputs[3].default_value = 1 / .16; t.links.new(u.outputs[0], v.inputs[0]); t.links.new(v.outputs[0], i.inputs[0])
        else: p.inputs["Base Color"].default_value = (.42, .40, .33, 1)
    render("p_Mom_f", B((-1.05, 1.35, 3.1)), B((0, .92, .05)), 58, (420, 760), 20, sun=(48, 0, 165)); render("p_Mom_b", B((1.5, 1.6, -2.7)), B((0, .95, -.05)), 58, (420, 760), 20, sun=(48, 0, 20)); render("p_Mom_h", B((-.30, 1.67, .98)), B((.01, 1.635, .03)), 78, (620, 760), 32, sun=(48, 0, 165)); render("p_Mom_s", B((-1.0, 1.66, .10)), B((.0, 1.635, .02)), 78, (620, 760), 32, sun=(48, 0, 120))


def brick(N=1024):
    """붉은 벽돌 1.2 x 1.2 m: 20 x 6.67 cm를 반 장씩 어긋나게 쌓고 회색 줄눈을 넣는다."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N * 1.2; row = np.floor(y / (1.2 / 18)); xs = x + (row % 2) * .1; col = np.floor(xs / .2) % 6; fx, fy = xs % .2, y % (1.2 / 18); n1, n2, n3 = noise2(N, N, 2.4, 41), noise2(N, N, 1.2, 42), noise2(N, N, 3.4, 43)
    e = np.minimum(np.minimum(fx, .2 - fx), np.minimum(fy, 1.2 / 18 - fy)) + .0008 * n1; flat = smoothstep(.0045, .0080, e); id_ = col * 17 + row * 31; r1, r2, r3 = ((np.sin(id_ * k) * m) % 1 for k, m in ((12.9898, 43758.5), (78.233, 12543.1), (39.425, 24634.6)))
    base = mix(np.broadcast_to(np.array((.245, .088, .058)), (N, N, 3)), np.broadcast_to(np.array((.150, .052, .040)), (N, N, 3)), smoothstep(.55, .95, r1)); base = mix(base, np.broadcast_to(np.array((.315, .145, .092)), (N, N, 3)), smoothstep(.80, .92, r3) * .8) * (.82 + .34 * r2)[..., None]
    c = base * (1 + .10 * n1 + .11 * n2)[..., None]; joint = np.array((.27, .26, .24)) * (1 + .12 * n1 + .08 * n2)[..., None]; c = mix(joint, c, flat); salt = smoothstep(1.0, 2.2, n3 + .5 * n1) * .35; c = mix(c, np.broadcast_to(np.array((.46, .43, .39)), c.shape), salt * flat); pit = smoothstep(1.7, 2.6, n2) * flat; c = c * (1 - .35 * pit)[..., None]
    h = flat * (1 + .16 * (r1 - .5)) + (.05 * n2 + .05 * n1) * flat - .25 * pit; save_set("Brick", np.clip(c, 0, 1), np.zeros((N, N)), np.clip(.84 + .05 * n2 - .05 * flat, 0, 1), .55 + .45 * flat, normal_from_height(blur(h, .8) * 2.4, 1.), np.clip(h * .5, 0, 1), np.zeros((N, N)))


def strands(N=512):
    """파마머리 16 x 16 cm: 물결치는 가닥, 드문드문 센 머리."""
    y, x = np.mgrid[0:N, 0:N].astype(np.float32) / N; w1, w2 = (blur(noise2(N, N, b, i), 9) for b, i in ((3.6, 51), (3.4, 52))); u = x * 30 + 1.1 * w1 + 1.1 * np.sin(2 * math.pi * (y * 5 + .35 * w2)); v = x * 104 + 3.6 * w1 + 3.4 * np.sin(2 * math.pi * (y * 5 + .35 * w2)); a, b = .5 + .5 * np.sin(2 * math.pi * u), .5 + .5 * np.sin(2 * math.pi * v)
    k = np.floor(v); g = (np.sin(k * 12.9898) * 43758.5) % 1; h = a * .65 + b * .35; c = np.array((.044, .032, .027)) * (.66 + .62 * h)[..., None]; grey = (g > .74) * smoothstep(.35, .8, b); c = mix(c, np.broadcast_to(np.array((.125, .118, .112)), c.shape) * (.7 + .4 * h)[..., None], grey * .5); save_set("Hair", c, np.zeros((N, N)), .62 - .10 * h, .35 + .65 * h, normal_from_height(blur(h, .7) * 1.6, 1.), h, np.zeros((N, N)))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if not a or "brick" in a: brick()
    if not a or "hair" in a: strands()
    if not a or "mom" in a: mom()
