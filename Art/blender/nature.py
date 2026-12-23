"""나무, 풀, 돌. 잔가지와 풀잎은 실제로 만들어 정면에서 찍은 뒤 카드 텍스처로 쓴다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

R = np.random.default_rng(41)


def tube(points, radii, seg, mat, uv_scale=1.0):
    """휘어진 가지. UV: 가로 = 둘레(m), 세로 = 길이(m)."""
    P = [Vector(p) for p in points]
    v, uv_len, acc = [], [], 0
    prev = None
    for i, p in enumerate(P):
        d = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        a = (prev - d * prev.dot(d)).normalized() if prev else d.orthogonal().normalized()
        prev = a; b = d.cross(a)
        if i:
            acc += (p - P[i - 1]).length
        uv_len.append(acc)
        for k in range(seg + 1):
            t = 2 * math.pi * k / seg
            v.append(p + (a * math.cos(t) + b * math.sin(t)) * radii[i])
    f, uv = [], []
    n = seg + 1
    around = max(.25, round(2 * math.pi * radii[0] * 2) / 2)
    for i in range(len(P) - 1):
        for k in range(seg):
            f.append((i * n + k, i * n + k + 1, (i + 1) * n + k + 1, (i + 1) * n + k))
            for j, kk in ((i, k), (i, k + 1), (i + 1, k + 1), (i + 1, k)):
                uv.append((kk / seg * around * uv_scale, uv_len[j] * uv_scale))
    ob = mesh_object("tube", v, f, mat)
    ob.data.uv_layers.new(name="UVMap").data.foreach_set("uv", np.array(uv, np.float32).ravel())
    ob.data.shade_smooth()
    return ob


# ------------------------------------------------------------------ 카드 텍스처
def emission(name, color, vary=.0):
    m = bpy.data.materials.new(name)

    def build(nt, sock):
        r = nt.nodes.new("ShaderNodeVertexColor"); r.layer_name = "c"
        nt.links.new(r.outputs[0], sock)
    _emit_simple(m, build)
    return m


def _emit_simple(m, build):
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    o = nt.nodes.new("ShaderNodeOutputMaterial"); e = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(e.outputs[0], o.inputs[0]); build(nt, e.inputs[0])


class Blades:
    """가는 잎을 많이 모아 한 번에 메시로 만든다."""
    def __init__(s): s.v, s.f, s.c = [], [], []

    def add(s, pts, widths, normal, color, tip=None):
        i0 = len(s.v); n = len(pts)
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized(); side = d.cross(normal).normalized() * widths[i] * .5
            t = i / (n - 1); c = [color[k] * (1 - t) + (tip or color)[k] * t for k in range(3)]
            s.v += [p - side, p + side]; s.c += [c, c]
        s.f += [(i0 + 2 * i, i0 + 2 * i + 1, i0 + 2 * i + 3, i0 + 2 * i + 2) for i in range(n - 1)]

    def build(s, name, mat):
        ob = mesh_object(name, s.v, s.f, mat)
        at = ob.data.color_attributes.new("c", "FLOAT_COLOR", "POINT")
        at.data.foreach_set("color", np.c_[np.array(s.c, np.float32), np.ones(len(s.c))].astype(np.float32).ravel())
        return ob


def shoot(name, w, h, px, mats):
    """정면(-Y에서)에서 찍어 색, 투명도, 법선을 얻는다. 그림은 x -w/2~w/2, z 0~h."""
    s = bpy.context.scene
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = max(w, h)
    co = link(bpy.data.objects.new("c", cam)); co.location = (0, -5, h / 2); co.rotation_euler = (math.pi / 2, 0, 0)
    s.camera = co; s.render.film_transparent = True
    s.render.resolution_x = int(px * w / max(w, h)); s.render.resolution_y = int(px * h / max(w, h)); s.render.resolution_percentage = 100
    s.cycles.samples = 24; s.cycles.use_denoising = False
    s.view_settings.view_transform = "Raw"; s.render.image_settings.file_format = "OPEN_EXR"; s.render.image_settings.color_depth = "16"; s.render.image_settings.color_mode = "RGBA"
    out = []
    for k in ("color", "normal"):
        if k == "normal":
            for m in mats:
                def build(nt, sock):
                    g = nt.nodes.new("ShaderNodeNewGeometry"); v = nt.nodes.new("ShaderNodeVectorMath"); v.operation = "MULTIPLY_ADD"
                    v.inputs[1].default_value = v.inputs[2].default_value = (.5, .5, .5)
                    nt.links.new(g.outputs["Normal"], v.inputs[0]); nt.links.new(v.outputs[0], sock)
                _emit_simple(m, build)
        p = os.path.join(PREVIEW, f"_{name}_{k}.exr"); s.render.filepath = p
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(p); im.colorspace_settings.name = "Non-Color"
        a = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(im.size[1], im.size[0], 4)
        bpy.data.images.remove(im); os.remove(p); out.append(a)
    s.render.film_transparent = False; s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_depth = "8"
    for o in list(s.objects):
        bpy.data.objects.remove(o)
    c, n = out
    al = c[..., 3]; safe = np.maximum(al, 1e-3)[..., None]
    col = c[..., :3] / safe; nn = n[..., :3] / safe * 2 - 1
    nt = np.stack([nn[..., 0], nn[..., 2], -nn[..., 1]], -1)            # 카메라 기준 접선 공간
    nt[..., 2] = np.abs(nt[..., 2]) + .35
    nt /= np.linalg.norm(nt, axis=-1, keepdims=True) + 1e-6
    return col, al, nt


def spread_color(col, al, rounds=5):
    """투명한 곳에 이웃 색을 번지게 해 테두리가 검게 뜨지 않게 한다."""
    w = (al > .3).astype(np.float32); base = col * w[..., None]
    out, have = base.copy(), w.copy()
    for r in (2, 5, 14, 40, 120)[:rounds]:
        b, k = blur(base, r), blur(w, r)
        fill = b / np.maximum(k, 1e-4)[..., None]
        m = np.clip(1 - have, 0, 1) * (k > 1e-3)
        out = out * (1 - m[..., None]) + fill * m[..., None]; have = np.maximum(have, m)
    return np.where((w > 0)[..., None], col, out)


def pine_twig(seed):
    r = np.random.default_rng(seed); b = Blades(); m = emission("n", None)
    def twig(p, d, L, depth):
        pts = [p + d * L * t + Vector((0, 0, -.05 * L * t * t)) for t in np.linspace(0, 1, 7)]
        for face in (Vector((0, -1, 0)),):
            b.add(pts, list(np.linspace(.010, .004, 7) * (1 if depth == 0 else .7)), face, (.110, .072, .045), (.13, .085, .045))
        for i in range(int(L * 760)):
            t = r.uniform(.22, 1.0) ** .8; q = p + d * L * t + Vector((0, 0, -.05 * L * t * t))
            a = r.uniform(0, 6.28); side = d.orthogonal().normalized(); side = (side * math.cos(a) + d.cross(side) * math.sin(a))
            nd = (d * r.uniform(.5, 1.1) + side * r.uniform(.5, 1.0)).normalized(); l = r.uniform(.06, .10)
            e = [q + nd * l * s_ + Vector((0, 0, -.010 * s_ * s_)) for s_ in (0, .5, 1)]
            g = r.uniform(.6, 1.25); dead = r.random() < .07
            c = (.21 * g, .135 * g, .06 * g) if dead else (.040 * g, .068 * g, .024 * g)
            face = Vector((r.normal(0, .5), -1, r.normal(0, .5))).normalized()
            b.add(e, [.0022, .0020, .0008], face, tuple(x * .55 for x in c), c)
        if depth < 1:
            for t in (.18, .30, .42, .54, .66, .78):
                for sg in (-1, 1):
                    q = p + d * L * t; an = sg * r.uniform(.55, .95)
                    nd = Vector((d.x * math.cos(an) - d.z * math.sin(an), r.normal(0, .25), d.x * math.sin(an) + d.z * math.cos(an))).normalized()
                    twig(q, nd, L * (1 - t * .62) * r.uniform(.42, .60), depth + 1)
    twig(Vector((0, 0, .01)), Vector((r.normal(0, .06), 0, 1)).normalized(), .82, 0)
    b.build("twig", m)
    return shoot("pine", 1, 1, 1024, [m])


def oak_twig(seed):
    r = np.random.default_rng(seed); b = Blades(); m = emission("n", None)
    def leaf(q, d, L, face):
        g = r.uniform(.6, 1.25); u = r.random()
        c = (.215 * g, .115 * g, .040 * g) if u < .55 else ((.155 * g, .125 * g, .042 * g) if u < .85 else (.095 * g, .100 * g, .035 * g))
        ts = np.linspace(0, 1, 13); lob = .5 + .16 * np.sin(ts * 21)
        pts = [q + d * L * t + face * (-.18 * L * math.sin(t * 3.1)) for t in ts]
        b.add(pts, list(np.maximum(.004, L * 1.05 * lob * np.sin(np.clip(ts * .93 + .06, 0, 1) * math.pi) ** .7 * (.55 + .45 * ts))), face, tuple(x * .7 for x in c), c)
        b.add([p + face * .001 for p in pts[:-2]], [.0022] * 11, face, tuple(x * 1.35 for x in c))
    def twig(p, d, L, depth):
        n = 8; pts = [p]; dd = d
        for i in range(n):
            dd = (dd + Vector((r.normal(0, .12), r.normal(0, .08), r.normal(0, .12)))).normalized(); pts.append(pts[-1] + dd * L / n)
        b.add(pts, list(np.linspace(.013, .004, n + 1) * (1 if depth == 0 else .55)), Vector((0, -1, 0)), (.085, .066, .050))
        for i in range(int(L * (24 if depth == 0 else 46))):
            k = r.integers(2, n + 1); a = r.uniform(0, 6.28)
            nd = (dd * .6 + Vector((math.cos(a), r.normal(0, .5), math.sin(a)))).normalized()
            leaf(pts[k], nd, r.uniform(.07, .125), Vector((r.normal(0, .55), -1, r.normal(0, .55))).normalized())
        if depth < 1:
            for k in (2, 3, 4, 5, 6, 7):
                sg = 1 if k % 2 else -1; an = sg * r.uniform(.6, 1.1)
                twig(pts[k], Vector((d.x * math.cos(an) - d.z * math.sin(an), r.normal(0, .2), d.x * math.sin(an) + d.z * math.cos(an))).normalized(), L * r.uniform(.36, .55), depth + 1)
    twig(Vector((0, 0, .01)), Vector((r.normal(0, .06), 0, 1)).normalized(), .80, 0)
    b.build("twig", m)
    return shoot("oak", 1, 1, 1024, [m])


def grass_clump(seed, kind):
    r = np.random.default_rng(seed); b = Blades(); m = emission("n", None)
    dry = [(.300, .235, .130), (.235, .185, .100), (.360, .300, .175), (.150, .155, .065)]
    count, hi = ((230, .92), (150, .80), (70, .97))[kind]
    for i in range(count):
        x = r.normal(0, .17 if kind == 0 else .22); L = hi * r.uniform(.45, 1.0) * (1 - abs(x) * .7); lean = x * r.uniform(.4, 1.7) + r.normal(0, .16); y = r.normal(0, .05)
        ts = np.linspace(0, 1, 11)
        pts = [Vector((x * (1 - .15) + lean * t ** 2 * L, y + r.normal(0, .001), L * (t - .20 * abs(lean) * t ** 3))) for t in ts]
        g = r.uniform(.55, 1.2); c = dry[r.choice(4, p=[.38, .27, .22, .13])]; c = tuple(v * g for v in c)
        w = r.uniform(.006, .013) if kind < 2 else r.uniform(.003, .006)
        b.add(pts, list(w * np.sqrt(np.clip(1 - ts ** 2.2, .01, 1))), Vector((r.normal(0, .5), -1, r.normal(0, .3))).normalized(), tuple(v * .42 for v in c), c)
        if kind == 2 or (kind == 0 and r.random() < .10):                    # 강아지풀 이삭
            q, d = pts[-1], (pts[-1] - pts[-3]).normalized()
            for k in range(50 if kind == 2 else 26):
                t = r.uniform(-.06, .05); a = r.uniform(0, 6.28); s_ = Vector((math.cos(a), 0, math.sin(a)))
                e = q + d * t
                b.add([e, e + (d * .7 + s_).normalized() * r.uniform(.010, .022)], [.0022, .0008], Vector((0, -1, 0)), (.33 * g, .27 * g, .17 * g))
    b.build("grass", m)
    return shoot("grass", 1, 1, 1024, [m])


def atlas(name, shots, cols):
    rows = (len(shots) + cols - 1) // cols
    def pack(i, ch):
        blank = np.zeros_like(shots[0][i])
        g = [shots[k][i] if k < len(shots) else blank for k in range(rows * cols)]
        return np.concatenate([np.concatenate(g[r * cols:(r + 1) * cols], 1) for r in range(rows)], 0)
    shots = [(spread_color(c, a), a, n) for c, a, n in shots]
    d = os.path.join(OUT, "Textures")
    save_png(os.path.join(d, name + "_Color.png"), pack(0, 3), pack(1, 1), srgb=True)
    nr = pack(2, 3); nr[np.linalg.norm(nr, axis=-1) < .1] = (0, 0, 1)
    save_png(os.path.join(d, name + "_Normal.png"), nr * .5 + .5)


# ------------------------------------------------------------------ 나무 모양
def card(p, d, up, size, cell, cols, center, bend=.10):
    """가지 끝에 붙는 잎 카드. 법선은 나무 가운데에서 바깥으로 향해 덩어리처럼 빛을 받는다."""
    d = d.normalized(); side = d.cross(up).normalized(); n = side.cross(d)
    v, uv, nm = [], [], []
    cu, cv = cell % cols, cell // cols
    for j in range(4):
        for i in range(3):
            t = j / 3; s = i / 2 - .5
            v.append(p + d * size * t + side * size * s + n * size * (bend * (1 - 4 * s * s) - bend * 1.6 * t * t))
            uv.append(((cu + i / 2 * .98 + .01) / cols, (cv + t * .98 + .01) / cols))
            nm.append(((v[-1] - center).normalized() * .75 + n * .25 + Vector((0, 0, .25))).normalized())
    f = [(j * 3 + i, j * 3 + i + 1, j * 3 + i + 4, j * 3 + i + 3) for j in range(3) for i in range(2)]
    return v, f, uv, nm


def cards_object(name, cards, mat):
    V, F, UV, N_ = [], [], [], []
    for v, f, uv, nm in cards:
        o = len(V); V += v; F += [tuple(i + o for i in q) for q in f]; UV += uv; N_ += nm
    ob = mesh_object(name, V, F, mat)
    lay = ob.data.uv_layers.new(name="UVMap")
    idx = [l.vertex_index for l in ob.data.loops]
    lay.data.foreach_set("uv", np.array([UV[i] for i in idx], np.float32).ravel())
    ob.data.shade_smooth()
    ob.data.normals_split_custom_set([tuple(N_[i]) for i in idx])
    return ob


def tree(name, seed, kind):
    r = np.random.default_rng(seed); bark, leaf = slot("Bark"), slot("Leaf")
    pine = kind == "pine"
    H_ = r.uniform(7.5, 9.5) if pine else r.uniform(6.5, 8.0)
    n = 12; p = Vector((0, 0, -.15)); trunk = [p.copy()]; lean = Vector((r.normal(0, .10), r.normal(0, .10), 1))
    for i in range(n):
        lean = (lean + Vector((r.normal(0, .13), r.normal(0, .13), .12))).normalized(); p = p + lean * H_ / n; trunk.append(p.copy())
    rad = [(.17 if pine else .14) * (1 - .88 * (i / n) ** 1.1) + (.05 if i == 0 else 0) for i in range(n + 1)]
    wood_, cards = [tube(trunk, rad, 12, bark)], []
    center = Vector((trunk[-1].x * .7, trunk[-1].y * .7, H_ * (.74 if pine else .66)))
    def at(t):
        f = t * n; i = min(int(f), n - 1); return trunk[i].lerp(trunk[i + 1], f - i), rad[i] * (1 - (f - i)) + rad[i + 1] * (f - i)
    count = 24 if pine else 26
    for k in range(count):
        t = (.42 if pine else .30) + (.56 if pine else .68) * (k + r.uniform(0, .8)) / count
        q, rr = at(min(t, .985)); az = k * 2.399 + r.normal(0, .3)
        L = (2.5 * (1 - (t - .42) * 1.25) if pine else 2.4 * (1.05 - (t - .3) * .9)) * r.uniform(.7, 1.15)
        el = (r.uniform(-.05, .35) if pine else r.uniform(.35, .85)) + (t - .5) * .9
        d = Vector((math.cos(az) * math.cos(el), math.sin(az) * math.cos(el), math.sin(el)))
        m = 6; pts = [q - d * rr * .5]; dd = d
        for i in range(m):
            dd = (dd + Vector((r.normal(0, .10), r.normal(0, .10), r.normal(.03 if pine else .06, .08)))).normalized(); pts.append(pts[-1] + dd * L / m)
        wood_.append(tube(pts, list(np.linspace(rr * .42 + .008, .009, m + 1)), 6, bark))
        for i in range(2, m + 1):
            for s in range(3 if pine else 3):
                a = r.uniform(0, 6.28); o = Vector((math.cos(a), math.sin(a), r.normal(.25, .35)))
                cd = (dd * r.uniform(.4, 1.1) + o * r.uniform(.5, 1.0) + Vector((0, 0, .15 if pine else 0))).normalized()
                up = Vector((r.normal(0, .5), r.normal(0, .5), 1)).normalized()
                if abs(cd.dot(up)) > .93:
                    up = cd.orthogonal()
                cards.append(card(pts[i], cd, up, r.uniform(.75, 1.15) * (1 if pine else .95), (0 if pine else 2) + r.integers(0, 2), 2, center))
    w = join(name + "_wood", wood_)
    near = cards_object(name + "_leaf", cards, leaf)
    r2 = np.random.default_rng(seed + 1)
    keep = [c for c in cards if r2.random() < .42]
    big = []
    for v, f, uv, nm in keep:
        c = sum(v, Vector()) / len(v); big.append(([c + (x - c) * 1.5 for x in v], f, uv, nm))
    far = cards_object(name + "_far", big, leaf)
    return w, near, far


def rock(name, seed, size):
    r = np.random.default_rng(seed)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1)
    planes = [(Vector(r.normal(0, 1, 3)).normalized(), r.uniform(.55, .85)) for _ in range(16)]
    pts = np.array([v.co for v in bm.verts], np.float32); nz = noise3(pts, 2.2, 3.0, seed, 64) * .05 + noise3(pts, .7, 2.2, seed + 1, 64) * .018
    for v, z in zip(bm.verts, nz):
        c = v.co.copy()
        for n_, d_ in planes:
            over = c.dot(n_) - d_
            if over > 0:
                c -= n_ * over * .92
        v.co = Vector((c.x * size[0], c.y * size[1], c.z * size[2])) * (1 + float(z))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); me.materials.append(slot("Rock"))
    m = ob.modifiers.new("d", "DECIMATE"); m.ratio = .22; apply_mods(ob)
    box_uv(ob); smooth(ob, 48)
    return ob


def box_uv(ob):
    """면이 향한 쪽에서 비춘 UV. 단위는 m라서 재질의 실제 크기가 그대로 유지된다."""
    me = ob.data
    lay = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    co = np.array([v.co for v in me.vertices], np.float32); uv = np.zeros((len(me.loops), 2), np.float32)
    for p in me.polygons:
        a = [abs(c) for c in p.normal]
        for li in p.loop_indices:
            x, y, z = co[me.loops[li].vertex_index]
            uv[li] = (y, z) if a[0] >= a[1] and a[0] >= a[2] else ((x, z) if a[1] >= a[2] else (x, y))
    lay.data.foreach_set("uv", uv.ravel())


def grass_mesh(name, seed, blades_, size):
    """풀 한 포기: 카드 세 장을 엇갈려 세운다. 법선은 위쪽."""
    r = np.random.default_rng(seed); cards = []
    for k in range(blades_):
        a = math.pi * k / blades_ + r.normal(0, .2); s = Vector((math.cos(a), math.sin(a), 0)); n_ = Vector((-s.y, s.x, 0))
        o = Vector((r.normal(0, .05), r.normal(0, .05), -.02)); h = size * r.uniform(.85, 1.1); v, uv, nm = [], [], []; cell = int(r.integers(0, 2))
        for j in range(3):
            for i in range(2):
                t = j / 2; v.append(o + s * (i - .5) * size * 1.15 + Vector((0, 0, h * t)) + n_ * .10 * size * t * t)
                uv.append(((cell % 2 + .01 + .98 * i) / 2, (cell // 2 + .005 + .99 * t) / 2)); nm.append(Vector((s.x * (i - .5) * .5, s.y * (i - .5) * .5, 1)).normalized())
        cards.append((v, [(j * 2, j * 2 + 1, j * 2 + 3, j * 2 + 2) for j in range(2)], uv, nm))
    return cards_object(name, cards, slot("GrassCard"))


def main(part):
    reset()
    if part == "leaf":
        atlas("Leaf", [pine_twig(1), pine_twig(2), oak_twig(3), oak_twig(4)], 2)
    elif part == "grasscard":
        atlas("GrassCard", [grass_clump(5, 0), grass_clump(6, 1), grass_clump(7, 2), grass_clump(8, 0)], 2)
    elif part == "models":
        for nm, sd, k in (("PineA", 11, "pine"), ("PineB", 14, "pine"), ("PineC", 19, "pine"), ("OakA", 21, "oak"), ("OakB", 27, "oak")):
            export(nm, tree(nm, sd, k))
        rocks = [rock("RockA", 1, (.42, .34, .26)), rock("RockB", 2, (.26, .22, .15)), rock("RockC", 3, (.12, .10, .07))]
        for o in rocks:
            export(o.name, [o])
        for i in range(3):
            export(f"Grass{i}", [grass_mesh(f"Grass{i}", 50 + i, 3, .42)])
    elif part == "preview":
        def leafmat(n):
            m = bpy.data.materials.new(n); m.use_nodes = True; nt = m.node_tree; p = nt.nodes["Principled BSDF"]
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(OUT, "Textures", n + "_Color.png")); t.image.alpha_mode = "CHANNEL_PACKED"
            nt.links.new(t.outputs[0], p.inputs["Base Color"]); g = nt.nodes.new("ShaderNodeMath"); g.operation = "GREATER_THAN"; g.inputs[1].default_value = .4
            nt.links.new(t.outputs[1], g.inputs[0]); nt.links.new(g.outputs[0], p.inputs["Alpha"]); p.inputs["Roughness"].default_value = .8
            return m
        lm, gm, bk, rk = leafmat("Leaf"), leafmat("GrassCard"), preview_material("Bark"), preview_material("Concrete")
        x = -7
        for nm, sd, k in (("PineA", 11, "pine"), ("PineB", 14, "pine"), ("OakA", 21, "oak")):
            w, a, b = tree(nm, sd, k); use_material(w, bk); use_material(a, lm); bpy.data.objects.remove(b)
            w.location.x = a.location.x = x; x += 5
        r = np.random.default_rng(1)
        ms = []
        for i in range(3):
            g = grass_mesh("g", 50 + i, 3, .42); use_material(g, gm); ms.append(g)
        for i in range(500):
            o = link(bpy.data.objects.new("g", ms[i % 3].data)); o.location = (r.uniform(-9, 6), r.uniform(-7.5, 1), 0); o.rotation_euler.z = r.uniform(0, 6.28); o.scale = [r.uniform(.6, 1.2)] * 3
        for i, (s, z) in enumerate((((.42, .34, .26), .1), ((.26, .22, .15), .05), ((.12, .10, .07), .02))):
            k = rock("r", i + 1, s); use_material(k, rk); k.location = (-1 + i * .8, -7.2, z)
        fl = mesh_object("f", [(-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0)], [(0, 1, 2, 3)], preview_material("Dirt"))
        lay = fl.data.uv_layers.new(name="UVMap"); lay.data.foreach_set("uv", np.array([(-7, -7), (7, -7), (7, 7), (-7, 7)], np.float32).ravel())
        render("nature", (0, -13, 1.6), (-1.5, 0, 3.6), 26, (1500, 1000), 32, sun=(66, 0, -60), sun_power=4, sky=.7)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--") + 1])
