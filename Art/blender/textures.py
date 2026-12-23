"""이어 붙일 수 있는 표면 텍스처. 높이를 실제 m 단위로 만들고 거기서 법선과 가림을 계산한다.

blender --background --python textures.py -- [이름 ...]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

N = 2048
C = lambda *v: np.array(v, np.float32)
fbm = lambda beta, seed, n=N, st=(1, 1): noise2(n, n, beta, seed, st)


def grid(n=N):
    y, x = np.mgrid[0:n, 0:n].astype(np.float32) / n
    return x, y


def cells(nx, ny, seed, n=N, warp=0, jitter=.9):
    """주기적인 보로노이. 반환: 가장 가까운 거리, 경계까지 거리, 칸 번호 난수(3개). 거리 단위 = 칸."""
    r = np.random.default_rng(seed)
    px, py = [(.5 + (r.random((ny, nx)) - .5) * jitter).astype(np.float32) for _ in range(2)]
    val = r.random((ny, nx, 3)).astype(np.float32)
    x, y = grid(n)
    if warp:
        x = x + warp * fbm(3.2, seed + 71, n) / nx; y = y + warp * fbm(3.2, seed + 72, n) / ny
    x, y = x * nx, y * ny
    ix, iy = np.floor(x).astype(int), np.floor(y).astype(int)
    d1 = np.full((n, n), 9., np.float32); d2 = d1.copy()
    bx = np.zeros((n, n), np.int32); by = bx.copy()
    for oy in (-1, 0, 1):
        for ox in (-1, 0, 1):
            jx, jy = (ix + ox) % nx, (iy + oy) % ny
            d = np.hypot(ix + ox + px[jy, jx] - x, iy + oy + py[jy, jx] - y)
            near = d < d1
            d2 = np.where(near, d1, np.minimum(d2, d)); d1 = np.where(near, d, d1)
            bx = np.where(near, jx, bx); by = np.where(near, jy, by)
    return d1, d2 - d1, val[by, bx]


def pebbles(count, size, amount, seed, n=N):
    """바닥에 박힌 돌. 높이(칸 단위 0~1), 돌 마스크, 난수."""
    d, _, v = cells(count, count, seed, n, warp=.12)
    r = size * (.45 + .75 * v[..., 0])
    on = v[..., 1] < amount
    h = np.sqrt(np.clip(1 - (d / r) ** 2, 0, 1)) * r * on
    return h, (h > 0).astype(np.float32), v


def cracks(count, seed, steps=(200, 900), n=N, turn=.10, branch=.35):
    r = np.random.default_rng(seed)
    a = np.zeros((n, n), np.float32)
    todo = [(r.uniform(0, n), r.uniform(0, n), r.uniform(0, 6.28), int(r.uniform(*steps)), 1.0) for _ in range(count)]
    while todo:
        x, y, t, m, w = todo.pop()
        if m < 20:
            continue
        ang = t + np.cumsum(r.normal(0, turn, m)) * .6 + r.normal(0, .35, m)
        xs = x + np.cumsum(np.cos(ang)); ys = y + np.cumsum(np.sin(ang))
        ww = w * np.linspace(1, .25, m) * (.7 + .3 * np.sin(np.arange(m) * .05 + t))
        for ox, oy in ((0, 0), (1, 0), (0, 1)):
            i, j = (ys + oy).astype(int) % n, (xs + ox).astype(int) % n
            a[i, j] = np.maximum(a[i, j], ww)
        if r.random() < branch * 2:
            k = r.integers(m // 4, m - 1)
            todo.append((xs[k], ys[k], ang[k] + r.choice([-1, 1]) * r.uniform(.5, 1.2), int(m * r.uniform(.2, .6)), w * .7))
    return a


def streaks(mask, length, seed):
    """아래로 흘러내린 자국 (0행이 바닥이므로 행 번호가 줄어드는 쪽)."""
    n = mask.shape[0]
    k = np.exp(-np.arange(n) / (length * n)).astype(np.float32)
    f = np.fft.rfft(mask, axis=0) * np.conj(np.fft.rfft(k, n=n))[:, None]
    s = np.fft.irfft(f, n=n, axis=0).astype(np.float32)
    s = s / (np.percentile(s, 99.5) + 1e-6)
    return np.clip((s - .10) * 1.1 * (1 + .30 * noise2(n, n, 1.5, seed, (.05, 1))), 0, 1)


def finish(name, tile, col, rough, h, metal=None, tint=None, ao_k=1.0, detail=1.0):
    """h: m 단위 높이, tile: 한 장이 덮는 크기(m)."""
    n = h.shape[0]
    hp = h * n / tile
    normal = normal_from_height(hp, detail)
    ao = np.ones_like(h)
    for r in (2, 6, 18, 50):
        ao *= 1 - np.clip((blur(hp, r) - hp) / (r * 2.2), 0, .6) * ao_k * .8
    lo, hi = np.percentile(h, (1, 99))
    save_set(name, np.clip(col, 0, 1), np.zeros_like(h) if metal is None else metal, np.clip(rough, .05, 1), ao, normal, np.clip((h - lo) / (hi - lo + 1e-9), 0, 1), tint)
    print("TEX", name, "mean", np.round(col.mean((0, 1)), 3))


def concrete():
    T = 3.0
    big, mid, fine, grain = fbm(3.4, 1), fbm(2.4, 2), fbm(1.2, 3), fbm(.3, 4)
    d, _, v = cells(110, 110, 5)
    holes = smoothstep(.16, .08, d / (.4 + v[..., 0])) * (v[..., 1] < .16)
    cr = blur(cracks(5, 6), .7)
    st = streaks((fbm(1.5, 7) > 2.3).astype(np.float32), .16, 8)
    h = .0016 * big + .0007 * mid + .00022 * fine + .00012 * grain - .004 * holes - .006 * np.clip(cr, 0, 1)
    col = C(.300, .288, .265) * (1 + .13 * big + .09 * mid + .05 * fine + .05 * grain)[..., None]
    col = mix(col, col * C(.60, .58, .54), np.clip(st * .6 + smoothstep(.6, 2.2, fbm(3.0, 9)) * .55, 0, 1))
    col = mix(col, C(.42, .41, .39), smoothstep(1.2, 2.6, fbm(2.8, 10)) * .5)
    col *= (1 - .65 * np.clip(cr * 1.4, 0, 1) - .45 * holes)[..., None]
    finish("Concrete", T, col, .80 - .05 * mid + .03 * grain, h)


def block():
    T = 1.6
    x, y = grid()
    row = np.floor(y * 8)
    wob = .0012 * fbm(3, 20); wob2 = .0012 * fbm(3, 21)
    u = (x + wob) * 4 + (row % 2) * .5; w = (y + wob2) * 8
    fx, fy = u % 1, w % 1
    edge = np.minimum(np.minimum(fx, 1 - fx) * .4, np.minimum(fy, 1 - fy) * .2)   # m
    edge += .0014 * fbm(1.6, 22)
    face = smoothstep(.0035, .0095, edge)
    r = np.random.default_rng(23)
    tone = r.normal(0, 1, (8, 4))[row.astype(int) % 8, np.floor(u).astype(int) % 4]
    big, mid, grain = fbm(3.3, 24), fbm(2.0, 25), fbm(.5, 26)
    d, _, v = cells(230, 230, 27)
    pores = smoothstep(.42, .18, d) * (v[..., 1] < .5) * face
    chip = smoothstep(1.9, 2.5, fbm(2.2, 28) + .9 * smoothstep(.03, .004, edge)) * face
    h = face * (.0045 + .0006 * tone) + .0005 * mid + .0004 * grain - .0024 * pores - .006 * chip + .0009 * big
    col = C(.270, .262, .244) * (1 + .10 * tone + .11 * big + .07 * mid + .09 * grain)[..., None]
    col = mix(C(.335, .325, .300) * (1 + .1 * mid + .06 * grain)[..., None], col, face)
    # 오래된 흰 칠이 군데군데 남아 있다
    paint = smoothstep(-.35, .15, fbm(2.3, 29) + .5 * face - .5 * pores * 2 - .2) * (1 - chip) * .92
    col = mix(col, C(.52, .505, .455) * (1 + .05 * big + .05 * mid + .03 * grain)[..., None], paint)
    moss = smoothstep(.9, 2.2, fbm(2.6, 30) + .5 * (1 - face)) * .55
    col = mix(col, C(.105, .115, .070), moss)
    st = streaks((fbm(1.3, 31) > 2.2).astype(np.float32), .22, 32)
    col = mix(col, col * C(.52, .49, .43), st * .6)
    col *= (1 - .35 * pores)[..., None]
    finish("Block", T, col, .88 - .08 * paint + .03 * grain, h, tint=paint)


def plaster():
    T = 3.2
    big, mid, fine, grain = fbm(3.4, 40), fbm(2.5, 41), fbm(1.4, 42), fbm(.4, 43)
    cr = np.clip(blur(cracks(9, 44, (300, 1300), turn=.07), .6) * 1.3, 0, 1)
    fall = smoothstep(2.05, 2.12, fbm(2.7, 45) + .16 * fine + .5 * blur(cr, 14))       # 회가 떨어진 곳
    peel = smoothstep(1.25, 1.33, fbm(2.5, 46) + .20 * fine) * (1 - fall)               # 칠만 벗겨진 곳
    d, _, v = cells(150, 150, 47)
    pit = smoothstep(.25, .1, d) * (v[..., 1] < .12)
    paint = (1 - fall) * (1 - peel)
    h = .0012 * big + .00055 * mid + .00013 * fine + .00006 * grain - .0075 * fall - .0006 * peel - .0025 * cr - .0012 * pit + fall * (.0011 * fbm(1.3, 48))
    under = C(.40, .385, .345) * (1 + .08 * mid + .05 * grain)[..., None]
    raw = C(.255, .245, .225) * (1 + .15 * mid + .12 * fine + .1 * grain)[..., None]
    col = C(.60, .565, .455) * (1 + .035 * big + .035 * mid + .015 * grain)[..., None]
    col = mix(mix(col, under, peel), raw, fall)
    st = streaks(((fbm(1.4, 49) > 2.25) | (fall > .5) & (fbm(1, 50) > 1.6)).astype(np.float32), .30, 51)
    col = mix(col, col * C(.56, .50, .40), np.clip(st * .75, 0, 1))
    col = mix(col, col * C(.70, .66, .58), smoothstep(.2, 2.2, fbm(3.0, 52)) * .7)
    col *= (1 - .6 * cr - .3 * pit)[..., None]
    finish("Plaster", T, col, .70 + .15 * fall + .10 * peel - .03 * mid + .02 * grain, h, tint=paint)


def asphalt():
    T = 4.0
    big, mid, grain = fbm(3.2, 60), fbm(2.0, 61), fbm(.2, 62)
    d, _, v = cells(420, 420, 63, warp=.1)
    stone = np.sqrt(np.clip(1 - (d / .62) ** 2, 0, 1))
    _, e, _ = cells(13, 13, 64, warp=.55)
    zone = smoothstep(.35, 1.5, fbm(3.2, 65))
    al = smoothstep(.055, .012, e + .02 * mid) * zone
    cr = np.clip(blur(cracks(7, 66, (600, 2400), turn=.05), .9) * 1.6, 0, 1)
    c = np.maximum(al, cr)
    h = .0022 * stone + .0035 * big + .0012 * mid - .011 * c + .0003 * grain
    col = C(.078, .077, .075) * (1 + .20 * big + .10 * mid + .10 * grain)[..., None]
    col = mix(col, (C(.17, .165, .155) * (.55 + .9 * v[..., :1])), stone * .55 * smoothstep(-1.2, 1.2, big + mid))
    dust = np.clip(smoothstep(-.2, 2.2, fbm(2.8, 67) - .5 * stone) * .55 + blur(c, 5) * .5, 0, .8)
    col = mix(col, C(.200, .172, .130) * (1 + .1 * grain)[..., None], dust * .7)
    col *= (1 - .72 * c)[..., None]
    finish("Asphalt", T, col, .86 - .10 * stone * (1 - dust) + .02 * mid, h)


def dirt():
    T = 4.0
    big, mid, fine, grain = fbm(3.2, 80), fbm(2.4, 81), fbm(1.7, 82), fbm(.4, 83)
    h = .016 * big + .006 * mid + .0022 * fine + .0006 * grain
    col = C(.165, .125, .084) * (1 + .16 * big + .13 * mid + .10 * fine + .10 * grain)[..., None]
    col = mix(col, C(.235, .195, .140), smoothstep(.3, 1.8, fbm(2.6, 84)) * .6)
    rough = .93 + .02 * grain
    for cnt, sz, am, sd in ((46, .36, .22, 85), (100, .42, .34, 86), (230, .46, .42, 87)):
        p, m, v = pebbles(cnt, sz, am, sd)
        p *= T / cnt
        sink = .35 * T / cnt * .3
        top = np.maximum(h, blur(h, 12) + p - sink)
        m = smoothstep(.0002, .0014, top - h)
        tone = (.55 + .8 * v[..., 2:3]) * (1 + .08 * grain + .06 * mid)[..., None]
        col = mix(col, mix(C(.235, .215, .185), C(.30, .285, .265), v[..., :1]) * tone, m * .85)
        rough = mix(rough, .78, m); h = top
    r = np.random.default_rng(88)
    blades(col, h, 2600, (.02, .07), r, T, C(.30, .235, .135), .4)
    finish("Dirt", T, col, rough, h, ao_k=1.2)


def blades(col, h, count, length, r, T, tone, spread, n=N, lean=.6, width=2, lift=.004):
    """풀잎을 한 가닥씩 그린다. 나중 것이 위에 온다."""
    m = 72
    t = np.linspace(0, 1, m)
    L = r.uniform(*length, count) * n / T
    a = r.uniform(0, 6.28, count); bend = r.normal(0, lean, count)
    x0, y0 = r.uniform(0, n, count), r.uniform(0, n, count)
    ang = a[:, None] + bend[:, None] * t[None]
    xs = x0[:, None] + np.cumsum(np.cos(ang), 1) * (L / m)[:, None]
    ys = y0[:, None] + np.cumsum(np.sin(ang), 1) * (L / m)[:, None]
    shade = (r.uniform(1 - spread, 1 + spread, count)[:, None] * (.55 + .6 * t[None]))
    hue = r.random(count)[:, None, None]
    c = (tone * (1 - hue) + tone * C(.80, .88, .72) * hue) * shade[..., None]
    z = lift * r.uniform(.3, 1, count)[:, None] * (.3 + 1.0 * np.sin(t * math.pi)[None] ** .7)
    base = h[(y0.astype(int) % n), (x0.astype(int) % n)][:, None]
    order = np.arange(count)
    for k in range(0, count, 4000):
        s = order[k:k + 4000]
        for o in range(width):
            i = (ys[s] + (o if width > 1 else 0) * np.cos(ang[s])).astype(int) % n; j = (xs[s] - o * np.sin(ang[s])).astype(int) % n
            col[i, j] = c[s] * (1 - .28 * o)
            h[i, j] = np.maximum(h[i, j] * .5 + base[s] * .5, base[s]) + z[s]


def grass():
    T = 2.5
    big, mid, grain = fbm(3.2, 100), fbm(2.4, 101), fbm(.5, 102)
    h = .012 * big + .006 * mid + .0008 * grain
    col = C(.105, .082, .055) * (1 + .15 * big + .15 * mid + .12 * grain)[..., None]
    r = np.random.default_rng(103)
    blades(col, h, 9000, (.06, .16), r, T, C(.135, .115, .070), .4, lift=.006)
    blades(col, h, 11000, (.05, .15), r, T, C(.235, .190, .105), .38, lift=.010)
    blades(col, h, 6500, (.05, .13), r, T, C(.345, .285, .165), .35, lift=.014)
    blades(col, h, 2600, (.04, .10), r, T, C(.150, .165, .070), .35, lift=.014)
    finish("Grass", T, col, np.full((N, N), .88, np.float32) + .03 * mid, h, ao_k=1.3, detail=.8)


def wood():
    T = 1.2; planks = 8
    x, y = grid()
    r = np.random.default_rng(120)
    p = np.floor(x * planks).astype(int); fx = x * planks - p
    shift = r.random(planks); off = shift[p]; tone = r.normal(0, 1, planks)[p]; warm = r.random(planks)[p]
    n1 = noise2(N, N, 2.6, 121, (.10, 1)); n2 = noise2(N, N, 1.6, 122, (.035, 1)); n3 = noise2(N, N, .8, 123, (.02, 1))
    rings = np.sin((fx * 9 + n1 * 1.6 + off * 40) * 2 * math.pi * .55)
    grain = .5 * rings + .6 * n2 + .45 * n3
    edge = np.minimum(fx, 1 - fx) * T / planks
    joint = np.abs(((y + off * 7) % 1) - .5) * T
    gap = 1 - smoothstep(.0012, .0042, np.minimum(edge + .0006 * fbm(2, 124), joint))
    split = np.clip(smoothstep(2.1, 2.7, n2 + .4 * n1), 0, 1)
    h = .0010 * n1 + .00045 * grain - .009 * gap - .003 * split + .0012 * tone
    col = mix(C(.255, .180, .112), C(.215, .185, .150), warm) * (1 + .14 * tone + .13 * grain + .08 * fbm(3, 125))[..., None]
    col = mix(col, C(.095, .066, .042), np.clip(smoothstep(.2, 1.8, grain) * .45 + split * .7, 0, 1))
    col = mix(col, C(.25, .235, .21), smoothstep(.2, 2, fbm(2.8, 126)) * .45)
    nail = np.zeros((N, N), np.float32)
    for k in range(planks):
        end = (.5 - shift[k] * 7) % 1
        for cx in (.25, .75):
            for cy in (-.03, .03):
                q = np.hypot((x - (k + cx) / planks) * T, (((y - end - cy / T + .5) % 1) - .5) * T)
                nail = np.maximum(nail, smoothstep(.0045, .0032, q))
    col = mix(col, C(.075, .055, .045), nail); col = mix(col, col * C(.55, .45, .38), streaks(nail, .05, 127) * .6)
    col *= (1 - .85 * gap)[..., None]
    finish("Wood", T, col, .80 + .04 * grain - .2 * nail, h - .0012 * nail)


def metal():
    T = 2.0
    big, mid, fine, grain = fbm(3.3, 140), fbm(2.4, 141), fbm(1.5, 142), fbm(.3, 143)
    chips = smoothstep(1.75, 1.95, fbm(2.0, 144) + .35 * fine)
    chips = np.maximum(chips, np.clip(scratches(N, 420, 145, (.01, .09)) * 1.6 - .5, 0, 1))
    rusty = np.clip(blur(chips, 5) * 1.2 + smoothstep(1.3, 2.6, fbm(2.8, 146)) * .7, 0, 1) * smoothstep(-.9, .6, mid)
    st = streaks((chips * (fbm(1.6, 147) > .8)), .10, 148) * .7
    paint = 1 - np.maximum(chips, smoothstep(.55, .85, rusty))
    rust = mix(C(.155, .062, .026), C(.300, .135, .052), smoothstep(-1, 1.5, fine + .5 * grain)) * (1 + .12 * grain)[..., None]
    col = C(.50, .50, .50) * (1 + .06 * big + .05 * mid + .02 * grain)[..., None]
    col = mix(col, rust, 1 - paint)
    col = mix(col, C(.20, .092, .040), st * .55 * paint)
    col = mix(col, C(.27, .235, .185), smoothstep(.4, 2.4, fbm(2.7, 149)) * .5)
    bare = np.clip(chips - .6 * smoothstep(-.4, .8, fine + mid), 0, 1)
    col = mix(col, C(.33, .32, .31), bare)
    h = .0010 * big + .00012 * mid + .00005 * grain - .0005 * (1 - paint) + .0004 * rusty * np.abs(fine)
    finish("Metal", T, col, mix(.50 + .06 * mid + .05 * big, .86, np.maximum(1 - paint, st * .6)) - .4 * bare, h, metal=np.clip(bare * .9, 0, 1), tint=np.clip(paint - st * .5, 0, 1))


def burlap():
    T = .5
    x, y = grid()
    k = 176
    wx, wy = .0026 * fbm(3.0, 160), .0026 * fbm(3.0, 161)
    u, w = (x + wx) * k, (y + wy) * k
    iu, iw = np.floor(u).astype(int), np.floor(w).astype(int)
    r = np.random.default_rng(162)
    tu, tw = r.uniform(.6, 1.15, k)[iu % k], r.uniform(.6, 1.15, k)[iw % k]
    cu, cw = np.abs((u % 1) - .5) * 2, np.abs((w % 1) - .5) * 2
    over = ((iu + iw) % 2) * 2 - 1
    a = np.sqrt(np.clip(1 - (cu / tu) ** 2, 0, 1)) * (.62 + .38 * over * np.cos(math.pi * ((w % 1) - .5)))
    b = np.sqrt(np.clip(1 - (cw / tw) ** 2, 0, 1)) * (.62 - .38 * over * np.cos(math.pi * ((u % 1) - .5)))
    t = np.maximum(a, b)
    big, mid, grain = fbm(3.2, 163), fbm(2.0, 164), fbm(.2, 165)
    h = .0011 * t + .0016 * big + .0004 * mid
    shade = np.where(a > b, r.normal(0, 1, k)[iu % k], r.normal(0, 1, k)[iw % k])
    col = C(.325, .262, .165) * (.42 + .72 * t)[..., None] * (1 + .10 * shade + .08 * mid + .07 * grain)[..., None]
    col = mix(col, C(.150, .118, .080), smoothstep(-.3, 2.2, fbm(2.8, 166)) * .65)
    finish("Burlap", T, col, np.full((N, N), .93, np.float32), h)


def canvas():
    T = .8
    x, y = grid()
    k = 330
    wx, wy = .0015 * fbm(3.0, 180), .0015 * fbm(3.0, 181)
    a, b = np.cos((x + wx) * k * 2 * math.pi), np.cos((y + wy) * k * 2 * math.pi)
    t = .5 + .25 * (a * b) + .12 * a + .12 * b
    big, mid, grain = fbm(3.3, 182), fbm(2.2, 183), fbm(.3, 184)
    h = .0003 * t + .0045 * big + .0009 * mid
    col = C(.50, .50, .50) * (.80 + .3 * t)[..., None] * (1 + .08 * big + .07 * mid + .05 * grain)[..., None]
    fade = smoothstep(-.2, 2.2, fbm(2.7, 185))
    col = mix(col, col * C(1.35, 1.28, 1.12), fade * .6)
    dirt_ = smoothstep(.6, 2.2, fbm(2.5, 186)) * .6
    col = mix(col, C(.19, .155, .11), dirt_)
    finish("Canvas", T, col, .87 + .04 * mid, h, tint=1 - dirt_)


def bark():
    T = 1.0
    _, e, v = cells(9, 4, 200, warp=.32)
    _, e2, v2 = cells(24, 11, 201, warp=.4)
    mid, fine, grain = noise2(N, N, 2.2, 202, (.4, 1)), noise2(N, N, 1.4, 203, (.35, 1)), fbm(.4, 204)
    plate = smoothstep(.02, .30, e + .05 * mid); sub = smoothstep(.0, .22, e2 + .06 * fine)
    h = .017 * plate + .005 * sub * plate + .0035 * v2[..., 0] * plate + .0018 * fine + .0005 * grain
    col = mix(C(.050, .036, .028), C(.180, .125, .092), plate * (.4 + .6 * sub)) * (1 + .16 * fine + .10 * mid + .08 * grain + .25 * (v2[..., 1] - .5))[..., None]
    col = mix(col, C(.225, .195, .165), smoothstep(.5, 2.0, fine + mid) * plate * .45)
    finish("Bark", T, col, .90 + .02 * grain, h)


def roof():
    T = 2.08; waves = 16
    x, y = grid()
    s = np.cos(x * waves * 2 * math.pi)
    lap = (y * 2) % 1
    big, mid, fine, grain = fbm(3.2, 220), fbm(2.3, 221), fbm(1.3, 222), fbm(.4, 223)
    h = .024 * s + .010 * (1 - lap) + .0010 * mid + .0004 * fine
    col = C(.225, .222, .212) * (1 + .12 * big + .12 * mid + .08 * fine + .06 * grain)[..., None]
    valley = smoothstep(.2, -1, s)
    col = mix(col, C(.075, .072, .060), np.clip(valley * .55 + smoothstep(.3, 2, fbm(2.6, 224)) * .5, 0, .85))
    lich = smoothstep(1.4, 1.9, fbm(1.9, 225) + .3 * fine)
    col = mix(col, C(.300, .300, .235), lich * .6)
    col = mix(col, C(.040, .038, .034), smoothstep(.985, .998, lap) * .9)
    finish("Roof", T, col, .88 + .03 * grain, h)


def plank_floor():
    """막사 바닥: 인조석 물갈기."""
    T = 2.0
    big, mid, grain = fbm(3.2, 240), fbm(2.2, 241), fbm(.3, 242)
    col = C(.235, .225, .205) * (1 + .08 * big + .05 * mid)[..., None]
    for cnt, am, sd in ((130, .45, 243), (240, .55, 244)):
        d, e, v = cells(cnt, cnt, sd, warp=.3)
        chip = smoothstep(.02, .09, e) * (v[..., 0] < am) * smoothstep(.62, .5, d)
        c = np.stack([.09 + .42 * v[..., 1], .085 + .40 * v[..., 1], .08 + .35 * v[..., 1]], -1)
        col = mix(col, c, chip * .85)
    x, y = grid()
    line = np.minimum(np.minimum(x, 1 - x), np.minimum(y, 1 - y)) * T
    brass = smoothstep(.0035, .0022, line)
    wear = smoothstep(-.4, 1.8, fbm(2.7, 245) + .3 * mid)
    dust = smoothstep(.1, 2.0, fbm(2.4, 246))
    sc = scratches(N, 260, 247, (.02, .14))
    col = mix(col, C(.20, .17, .13), dust * .6); col = mix(col, C(.16, .13, .08), brass * .8)
    h = .0010 * big + .00005 * grain - .0003 * sc - .0004 * brass
    finish("Terrazzo", T, col, .36 + .22 * wear + .30 * dust + .12 * sc + .03 * grain, h)


ALL = dict(concrete=concrete, block=block, plaster=plaster, asphalt=asphalt, dirt=dirt, grass=grass, wood=wood, metal=metal,
           burlap=burlap, canvas=canvas, bark=bark, roof=roof, terrazzo=plank_floor)


def sheet(names):
    """만든 텍스처를 한 장에 모아 본다."""
    reset()
    obs = []
    for i, n in enumerate(names):
        x, y = (i % 5) * 1.1, -(i // 5) * 1.1
        b = 40
        v = [(x + a / b, 0, y + c / b) for c in range(b + 1) for a in range(b + 1)]
        v = [(p[0] + 0, 0, p[2]) for p in v]
        f = [(r * (b + 1) + c, r * (b + 1) + c + 1, (r + 1) * (b + 1) + c + 1, (r + 1) * (b + 1) + c) for r in range(b) for c in range(b)]
        o = mesh_object(n, v, f, preview_material(n))
        uv = o.data.uv_layers.new(name="UVMap")
        co = np.array([o.data.vertices[l.vertex_index].co for l in o.data.loops])
        uv.data.foreach_set("uv", np.stack([co[:, 0] - x, co[:, 2] - y], -1).ravel().astype(np.float32))
    render("textures", (2.7, -7.0, -1.15), (2.7, 0, -1.15), 44, (1800, 1100), 24, sun=(62, 0, -38), sun_power=3.5, sky=.7)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if args and args[0] == "sheet":
        sheet([n[0].upper() + n[1:] for n in ALL])
    else:
        for n in args or ALL:
            ALL[n]()
