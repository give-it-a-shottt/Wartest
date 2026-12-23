"""해 질 녘 하늘 전경(HDR). 대기 산란을 계산하고, 구름을 광선 추적하고, 먼 산과 포연을 겹친다.

가로 방향은 Unity Skybox/Panoramic 규칙을 따른다. 해의 방향은 장면의 빛과 같아야 한다.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

W, H = 4096, 2048
SUN_PITCH, SUN_YAW = 11.0, 104.0          # Unity 빛의 회전값 (PrototypeSceneBuilder와 같은 값)
a, b = math.radians(SUN_PITCH), math.radians(SUN_YAW)
SUN = -np.array([math.sin(b) * math.cos(a), -math.sin(a), math.cos(b) * math.cos(a)], np.float32)   # 해가 있는 쪽

RE, RA = 6360e3, 6420e3
BR = np.array([5.8e-6, 13.5e-6, 33.1e-6], np.float32); BM = 9e-6      # 먼지가 조금 있는 저녁
BO = np.array([.65e-6, 1.88e-6, .085e-6], np.float32)


def exit_distance(h, mu, r=RA):
    R = RE + h
    return -R * mu + np.sqrt(np.maximum(R * R * (mu * mu - 1) + r * r, 0))


def depth(h, mu, n=10):
    """높이 h에서 천정각 mu 방향으로 대기 끝까지의 광학 깊이 (레일리, 미, 오존)."""
    L = exit_distance(h, mu); s = [0, 0, 0]
    for i in range(n):
        t = L * ((i + .5) / n) ** 2; dt = L * (((i + 1) / n) ** 2 - (i / n) ** 2)
        R = np.sqrt((RE + h) ** 2 + t * t + 2 * (RE + h) * t * mu); y = np.maximum(R - RE, 0)
        s[0] = s[0] + np.exp(-y / 8000) * dt; s[1] = s[1] + np.exp(-y / 1200) * dt; s[2] = s[2] + np.maximum(0, 1 - np.abs(y - 25000) / 15000) * dt
    return s


def trans(d):
    return np.exp(-(d[0][..., None] * BR + d[1][..., None] * BM * 1.1 + d[2][..., None] * BO))


def atmosphere(mu, nu, steps=40):
    """시선 천정각 mu, 해와 이루는 각의 코사인 nu에서의 하늘 밝기 (해의 밝기 = 1)."""
    mu = np.maximum(mu, .0025); L = exit_distance(30., mu)
    pr = 3 / (16 * math.pi) * (1 + nu ** 2); g = .78
    pm = 3 / (8 * math.pi) * (1 - g * g) * (1 + nu ** 2) / ((2 + g * g) * (1 + g * g - 2 * g * nu) ** 1.5)
    dr = dm = do = np.zeros_like(mu); out = np.zeros(mu.shape + (3,), np.float32)
    for i in range(steps):
        t = L * ((i + .5) / steps) ** 2.2; dt = L * (((i + 1) / steps) ** 2.2 - (i / steps) ** 2.2)
        R = np.sqrt((RE + 30) ** 2 + t * t + 2 * (RE + 30) * t * mu); y = np.maximum(R - RE, 0)
        a_, b_, c_ = np.exp(-y / 8000) * dt, np.exp(-y / 1200) * dt, np.maximum(0, 1 - np.abs(y - 25000) / 15000) * dt
        dr = dr + a_; dm = dm + b_; do = do + c_
        d = depth(y, np.full_like(y, SUN[1]))
        T = trans([dr + d[0], dm + d[1], do + d[2]])
        # 여러 번 산란된 빛은 방향이 고른 약한 빛으로 근사한다
        out += T * (a_[..., None] * BR * (pr[..., None] + .030) + b_[..., None] * BM * (pm[..., None] + .018))
    return out


def directions(w, h):
    u, v = (np.arange(w) + .5) / w, (np.arange(h) + .5) / h
    lon = (.5 - u) * 2 * math.pi; lat = (1 - v) * math.pi          # v=1이 천정
    s = np.sin(lat)[:, None]
    return np.stack([s * np.cos(lon)[None], np.repeat(np.cos(lat)[:, None], w, 1), s * np.sin(lon)[None]], -1).astype(np.float32)


def resize(img, w, h):
    y = np.clip((np.arange(h) + .5) * img.shape[0] / h - .5, 0, img.shape[0] - 1); x = (np.arange(w) + .5) * img.shape[1] / w - .5
    y0 = np.floor(y).astype(int); y1 = np.minimum(y0 + 1, img.shape[0] - 1); ty = (y - y0)[:, None, None]
    x0 = np.floor(x).astype(int); tx = (x - x0)[None, :, None]; x1 = (x0 + 1) % img.shape[1]; x0 %= img.shape[1]
    img = img.reshape(img.shape[0], img.shape[1], -1)
    return ((img[y0][:, x0] * (1 - tx) + img[y0][:, x1] * tx) * (1 - ty) + (img[y1][:, x0] * (1 - tx) + img[y1][:, x1] * tx) * ty).astype(np.float32)


def density(p, base, top):
    y = (p[..., 1] - base) / (top - base)
    q = p * C1
    cover = noise3(q, 9000., 3.4, 1, 64) * .75 + noise3(q, 3600., 3.0, 2, 64) * .5
    shape = cover + .34 * noise3(q, 1500., 2.6, 3, 64) + .10 * noise3(q, 420., 2.2, 4, 64)
    prof = smoothstep(0, .12, y) * smoothstep(1, .45, y)
    return np.clip((shape + .12) * .8, 0, 1.4) * prof


C1 = np.array([1, 1.6, 1], np.float32)


def clouds(d, sky_color, sun_color, base=1500., top=2500., steps=30):
    """수평선 위로 난 광선만 받는다. 반환: 색, 투과율."""
    y = np.maximum(d[..., 1:2], .012)
    t0, t1 = base / y, top / y
    dt = (t1 - t0) / steps
    T = np.ones(d.shape[:-1], np.float32); out = np.zeros_like(d)
    nu = d @ SUN
    g = lambda k: (1 - k * k) / (4 * math.pi * (1 + k * k - 2 * k * nu) ** 1.5)
    phase = .75 * g(.62) + .35 * g(-.15) + .05
    jitter = np.random.default_rng(5).random(d.shape[:-1])[..., None].astype(np.float32)
    ext = .0042
    for i in range(steps):
        p = d * (t0 + (i + jitter) * dt)
        r = density(p, base, top)
        on = r > .002
        if not on.any():
            continue
        q = p[on]; od = np.zeros(len(q), np.float32)
        for s, w in ((90, 150), (330, 330), (900, 800)):
            od += density(q + SUN * s, base, top) * w
        lit = np.exp(-od * ext * .9) * .75 + np.exp(-od * ext * .22) * .25
        powder = 1 - np.exp(-r[on] * 3.5)
        hgt = np.clip((q[:, 1] - base) / (top - base), 0, 1)
        src = sun_color * (lit * phase[on] * (.45 + .55 * powder))[:, None] * 13 + sky_color * (.26 + .60 * hgt)[:, None]
        a_ = 1 - np.exp(-r[on] * ext * np.minimum(dt[on][:, 0], 420))
        out[on] += (T[on] * a_)[:, None] * src
        T[on] *= 1 - a_
    return out, T


def ridge(lon, seed, base, amp):
    """산 능선의 높이각(라디안)."""
    r = np.random.default_rng(seed); h = np.zeros_like(lon)
    for k in range(2, 420):
        h += r.normal() * k ** -1.35 * np.cos(k * lon + r.uniform(0, 6.28))
    return base + amp * (h / h.std() * .5 + .3)


def main():
    lo = directions(W // 8, H // 8)
    nu = np.clip(lo @ SUN, -1, 1)
    base = atmosphere(np.abs(lo[..., 1]), nu)
    sky = resize(base, W, H)
    sun_t = trans([np.array([x]) for x in [float(v) for v in depth(np.array(30.), np.array(SUN[1]), 40)]])[0]
    print("SUN color", np.round(sun_t / sun_t.max(), 3), "trans", np.round(sun_t, 3))
    d = directions(W, H)
    up = d[..., 1] > .012
    first = int(np.argmax(up.any(1)))
    # 구름은 절반 크기로 계산해 늘린다
    hw, hh = W // 2, H // 2
    dl = directions(hw, hh)[hh // 2:]
    zen = base[int(base.shape[0] * .80)].mean(0)
    parts = [clouds(dl[i:i + 64], zen * .85, sun_t * .055) for i in range(0, dl.shape[0], 64)]
    cc = np.concatenate([p[0] for p in parts]); ct = np.concatenate([p[1] for p in parts])[..., None]
    pad = np.zeros((hh // 2, hw, 4), np.float32); pad[..., 3] = 1
    cl = resize(np.concatenate([pad, np.concatenate([cc, ct], -1)]), W, H)
    e = d[..., 1:2]
    fade = np.exp(-.055 / np.maximum(e, .004))              # 먼 구름은 안개에 묻힌다
    lit = sky * cl[..., 3:4] + cl[..., :3]
    sky = np.where(e > 0, sky * (1 - fade) + lit * fade, sky)
    # 해
    ang = np.arccos(np.clip(d @ SUN, -1, 1))
    sky += (smoothstep(.0062, .0046, ang) * cl[..., 3] ** 2)[..., None] * sun_t * 6
    # 능선: 멀수록 하늘빛에 섞인다
    lon = np.arctan2(d[H // 2, :, 2], d[H // 2, :, 0]); el = np.arcsin(np.clip(d[:, :1, 1], -1, 1))
    haze = resize(base, W, H)[int(H * .512)][None]
    haze = haze.mean(-1, keepdims=True) * np.array([1.0, .84, .70], np.float32) * .55 + haze * np.array([1.0, .86, .80], np.float32) * .45   # 초록빛이 도는 것을 막는다
    for seed, b0, am, mixin, dark in ((1, .105, .034, .74, .10), (2, .078, .030, .55, .085), (3, .052, .024, .34, .07), (4, .026, .018, .16, .055)):
        r = ridge(lon, seed, b0, am)
        trees = np.random.default_rng(seed + 9).normal(0, 1, W).astype(np.float32)
        trees = np.convolve(np.r_[trees[-4:], trees, trees[:4]], np.ones(5) / 5, "same")[4:-4] * .0016
        m = smoothstep(-.0009, .0009, (r + trees)[None] - el)
        tex = 1 + .16 * noise2(H, W, 2.2, seed + 30)
        body = C3 * dark * zen.mean() * 9 * tex[..., None]
        sky = mix(sky, haze * mixin * .9 + body * (1 - mixin), m)
    # 먼 불빛과 포연 기둥
    r = np.random.default_rng(77)
    for k in range(5):
        x0 = r.uniform(-2.6, 2.6); w = r.uniform(.020, .045); lean = r.uniform(.3, .8)
        dx = (lon[None] - x0 - lean * np.maximum(el, 0) ** 1.2 * 1.3 + math.pi) % (2 * math.pi) - math.pi
        spread = w * (.45 + 7 * np.maximum(el, 0)); top = r.uniform(.30, .75)
        n = noise2(H, W, 2.9, 90 + k)
        smoke = np.exp(-(dx / spread) ** 2 * (1 + .25 * n)) * smoothstep(top, top * .25, el + .02 * n) * smoothstep(.02, .07, el) * np.clip(.72 + .22 * n, 0, 1)
        sky = mix(sky, haze.mean() * np.array([.20, .185, .18], np.float32), np.clip(smoke * 1.15, 0, .93))
        glow = np.exp(-(dx / .035) ** 2 - ((el - .045) / .022) ** 2)
        sky += glow[..., None] * np.array([1, .33, .08], np.float32) * zen.mean() * 1.6
    # 땅 쪽 절반은 어두운 흙빛 (반사와 간접광용)
    ground = np.array([.16, .135, .10], np.float32) * (zen.mean() * 1.3 + sun_t * .012)
    sky = mix(sky, ground, smoothstep(.0, -.03, el) * np.ones((1, W), np.float32))
    up_mean = (sky * np.maximum(d[..., 1:2], 0) * np.cos(el)[..., None]).sum((0, 1)) / (np.maximum(d[..., 1:2], 0) * np.cos(el)[..., None]).sum()
    k = .42 / up_mean.mean()
    sky *= k
    print("SKY scale", k, "irradiance color", np.round(up_mean * k, 3), "max", sky.max())
    for nm, lo_, hi_ in (("top", .5, 1), ("mid", .0, .35), ("low", -1, -.05)):
        s = (d[..., 1] > lo_) & (d[..., 1] <= hi_)
        print("AMBIENT", nm, np.round(np.clip(sky[s], 0, 8).mean(0), 3))
    import OpenImageIO as oiio
    path = os.path.join(OUT, "Textures", "DuskSky.exr"); os.makedirs(os.path.dirname(path), exist_ok=True)
    img = np.ascontiguousarray(np.minimum(sky, 60)[::-1].astype(np.float16))
    o = oiio.ImageOutput.create(path); spec = oiio.ImageSpec(W, H, 3, "half"); spec.attribute("compression", "zip")
    o.open(path, spec); o.write_image(img); o.close()
    t = np.clip(sky * .8, 0, None); t = t * (2.51 * t + .03) / (t * (2.43 * t + .59) + .14)
    small = resize(t, 1600, 800)[380:]
    save_png(os.path.join(PREVIEW, "sky.png"), small, srgb=True)


C3 = np.array([.75, .85, 1.0], np.float32)

if __name__ == "__main__":
    main()
