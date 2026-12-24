"""불길, 연기, 총구 화염 그림. 2차원 유체를 실제로 계산해 움직이는 그림 64장(8 x 8)으로 뽑는다."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *

N = 256
FY, FX = np.meshgrid(np.fft.fftfreq(N), np.fft.rfftfreq(N), indexing="ij"); K2 = np.maximum(FX ** 2 + FY ** 2, 1e-12)
YY, XX = np.meshgrid(np.arange(N, dtype=np.float32), np.arange(N, dtype=np.float32), indexing="ij")          # y는 위쪽
noise_ring = np.clip(noise2(512, 512, 1.7, 74)[:N, :N], -1.6, 1.6)          # 불덩이가 고르게 둥글지 않게


def sample(a, y, x):
    x = np.clip(x, 0, N - 1.001); y = np.clip(y, 0, N - 1.001); i, j = y.astype(np.int32), x.astype(np.int32); t, s = y - i, x - j
    if a.ndim == 3: t, s = t[..., None], s[..., None]
    return (a[i, j] * (1 - s) + a[i, j + 1] * s) * (1 - t) + (a[i + 1, j] * (1 - s) + a[i + 1, j + 1] * s) * t


def advect(a, u, v, dt):
    """맥코맥 이류: 가는 소용돌이가 뭉개지지 않는다. 결과는 주변 값의 범위를 넘지 않게 자른다."""
    y, x = np.clip(YY - v * dt, 0, N - 1.001), np.clip(XX - u * dt, 0, N - 1.001); f = sample(a, y, x); g = f + .5 * (a - sample(f, YY + v * dt, XX + u * dt))
    i, j = y.astype(np.int32), x.astype(np.int32); q = np.stack([a[i, j], a[i, j + 1], a[i + 1, j], a[i + 1, j + 1]]); return np.clip(g, q.min(0), q.max(0))


def limit(u, v, top):
    m = np.maximum(1, np.sqrt(u * u + v * v) / top); return u / m, v / m


def project(u, v):
    U, V = np.fft.rfft2(u), np.fft.rfft2(v); d = (FX * U + FY * V) / K2; return np.fft.irfft2(U - FX * d, (N, N)).astype(np.float32), np.fft.irfft2(V - FY * d, (N, N)).astype(np.float32)


def confine(u, v, eps):
    w = np.gradient(v, axis=1) - np.gradient(u, axis=0); gy, gx = np.gradient(np.abs(w)); l = np.sqrt(gx * gx + gy * gy) + 1e-4; return eps * gy / l * w, -eps * gx / l * w


def fire():
    u = np.zeros((N, N), np.float32); v = np.zeros_like(u); T = np.zeros_like(u); frames = []; wide = np.exp(-((XX - N / 2) / 62) ** 4); bed = np.exp(-((YY - 14) / 8) ** 2) * wide; n = [noise2(512, 512, 2.6, 40 + i) for i in range(3)]; warm = 60
    for s in range((warm + 80) * 3):
        o = int(s * 1.1) % 512; src = np.roll(n[0], (o, s // 3 % 512), (0, 1))[:N, :N]; side = np.roll(n[1], (-o, -s // 3 % 512), (0, 1))[:N, :N]
        T = np.maximum(T, bed * np.clip(.80 + .50 * src, 0, 1.2)); v += T * .085; fx, fy = confine(u, v, .10); u += fx + side * bed * .12; v += fy
        u += -(XX - N / 2) * .00035 * T; edge = np.minimum(1, np.minimum(XX, N - 1 - XX) / 26); u *= .990 * edge; v *= .990 - .03 * smoothstep(130, 240, YY); u, v = project(u, v); u, v = limit(u, v, 5.5)
        T = advect(T, u, v, 1.); u, v = advect(u, u, v, 1.), advect(v, u, v, 1.); T = np.maximum(0, T - .0046 - .0070 * smoothstep(30, 210, YY) - .0012 * np.abs(src)) * (.6 + .4 * edge)
        if s % 3 == 2 and s // 3 >= warm: frames.append(T.copy())
    loop = [frames[i] if i >= 16 else np.maximum(frames[i] * smoothstep(0, 1, np.float32(i / 16)) , frames[64 + i] * smoothstep(1, 0, np.float32(i / 16))) for i in range(64)]; out = []
    for T in loop:
        t = np.clip(blur(T, 1), 0, 1.1); a = smoothstep(.05, .50, t); rgb = np.stack([smoothstep(.02, .40, t), smoothstep(.14, .85, t) ** 1.25 * .85, smoothstep(.50, 1.15, t) ** 2.0 * .7], -1) * (.30 + .9 * t)[..., None]; top = smoothstep(N - 3, N - 50, YY); out.append(np.concatenate([np.clip(rgb * top[..., None], 0, 1), (a * top)[..., None]], -1))
    return out


def smoke():
    r = np.sqrt((XX - N / 2) ** 2 + (YY - N / 2) ** 2); n, m = noise2(N, N, 3.2, 60), noise2(N, N, 2.8, 61); D = (smoothstep(50, 20, r + 9 * n) * np.clip(1 + .30 * m, .4, 1.5)).astype(np.float32); a = noise2(N, N, 3.6, 62); gy, gx = np.gradient(a); k = 1.3 / (np.abs(gy).mean() + 1e-6); u, v = gy * k, -gx * k; heat = D.copy(); out = []
    for s in range(64 * 3):
        fx, fy = confine(u, v, .07); u += fx; v += fy + heat * .030; u, v = project(u * .992, v * .992); u, v = limit(u, v, 4.)
        g = np.exp(-(r / 95) ** 2) * .55 * math.exp(-s / 70); uu, vv = u + (XX - N / 2) / 60 * g, v + (YY - N / 2) / 60 * g; w = D / max(float(D.sum()), 1e-3); uu, vv = uu - float((uu * w).sum()), vv - float((vv * w).sum())
        D, heat, u, v = advect(D, uu, vv, 1.), advect(heat, uu, vv, 1.) * .985, advect(u, uu, vv, 1.), advect(v, uu, vv, 1.); D = np.maximum(0, D * (.93 + .07 * smoothstep(N * .5 - 4, N * .5 - 40, r)))
        if s % 3 == 2:
            d = np.maximum(blur(D, 1), 0); light = np.zeros_like(d); L = (-.45, .89)
            for i in range(1, 26): light += np.roll(d, (int(round(-L[1] * i * 2.2)), int(round(-L[0] * i * 2.2))), (0, 1)) * math.exp(-i / 14)
            gy, gx = np.gradient(np.maximum(blur(np.sqrt(d), 2), 0)); shade = np.clip(.15 + .75 * np.exp(-light * .16) + 2.6 * (-gx * L[0] - gy * L[1]), 0, 1); al = (1 - np.exp(-d * 2.6)) * smoothstep(N * .5 - 2, N * .5 - 30, r); out.append(np.stack([shade] * 3 + [np.clip(al, 0, 1)], -1))
    return out


def blast():
    """포탄이 터지는 불덩이: 한순간에 부풀고, 식으면서 검은 연기로 바뀐다"""
    r = np.sqrt((XX - N / 2) ** 2 + (YY - N / 2) ** 2); n, m = noise2(N, N, 2.8, 70), noise2(N, N, 2.4, 71); D = (smoothstep(26, 12, r + 6 * n) * np.clip(1 + .35 * m, .4, 1.6)).astype(np.float32); T = D * np.clip(1.15 + .35 * n, .5, 1.6); a = noise2(N, N, 3.0, 72); gy, gx = np.gradient(a); k = 1.5 / (np.abs(gy).mean() + 1e-6); u, v = gy * k, -gx * k; out = []
    for s in range(64 * 3):
        fx, fy = confine(u, v, .10); u += fx; v += fy + T * .035; u, v = project(u * .985, v * .985); u, v = limit(u, v, 5.); h = 1.36 / 9 * math.exp(-s / 9) + .0009; rough = 1 + .20 * noise_ring; uu, vv = u + (XX - N / 2) * h * rough, v + (YY - N / 2) * h * rough; w = D / max(float(D.sum()), 1e-3); cx, cy = float((XX * w).sum()) - N / 2, float((YY * w).sum()) - N / 2; uu, vv = uu - float((uu * w).sum()) - cx * .08, vv - float((vv * w).sum()) - cy * .08
        D, T, u, v = advect(D, uu, vv, 1.), advect(T, uu, vv, 1.) * (.984 if s < 20 else .972), advect(u, uu, vv, 1.), advect(v, uu, vv, 1.); D = np.maximum(0, D * (.93 + .07 * smoothstep(N * .5 - 4, N * .5 - 34, r)))
        if s % 3 == 2:
            i = s // 3; d = np.maximum(blur(D, 1), 0); t = np.maximum(blur(T, 1), 0); light = np.zeros_like(d); L = (-.45, .89)
            for j in range(1, 20): light += np.roll(d, (int(round(-L[1] * j * 2.6)), int(round(-L[0] * j * 2.6))), (0, 1)) * math.exp(-j / 12)
            shade = np.clip(.25 + .75 * np.exp(-light * .16), 0, 1); hot = smoothstep(.10, .95, t); soot = np.stack([.040 * shade, .036 * shade, .032 * shade], -1); glow = np.stack([hot ** .95, .53 * hot ** 1.15, .16 * hot ** 1.9], -1)  # 식어도 핏빛이 아니라 주황으로
            al = (1 - np.exp(-d * 3.4)) * smoothstep(N * .5 - 2, N * .5 - 26, r) * smoothstep(64, 34, np.float32(i)); out.append(np.concatenate([np.clip(soot + glow, 0, 1), np.clip(al, 0, 1)[..., None]], -1))
    return out


def flash():
    out = []; y, x = np.meshgrid(np.linspace(-1, 1, N), np.linspace(-1, 1, N), indexing="ij"); r = np.sqrt(x * x + y * y) + 1e-5; th = np.arctan2(y, x)
    for i in range(4):
        rng = np.random.default_rng(20 + i); n = noise2(N, N, 3.6, 90 + i); w = noise2(N, N, 3.2, 95 + i); k = 5 if i % 2 else 6; f = np.exp(-(r / .17) ** 2) * 1.6
        for j in range(k):
            a = 2 * math.pi * (j + rng.uniform(-.18, .18)) / k + i * .4; l = rng.uniform(.45, .85); d = np.cos(th - a) * r; s = np.sin(th - a) * r + w * .022 * r; width = .035 + .11 * np.clip(d / l, 0, 1) * (1 - np.clip(d / l, 0, 1)) * 2; f += np.where(d > 0, np.exp(-(s / width) ** 2) * smoothstep(l, 0, d + .06 * n) * 1.1, 0)
        f = np.clip(f * (1 + .30 * n), 0, 2) * smoothstep(1, .75, r); out.append(np.stack([np.clip(f * 1.5, 0, 1), np.clip(f * .95, 0, 1) ** 1.4, np.clip(f * .6, 0, 1) ** 2.2, np.clip(f * 1.4, 0, 1)], -1))
    return out


def sheet(name, frames, cols):
    rows = len(frames) // cols; a = np.zeros((rows * N, cols * N, 4), np.float32)
    for i, f in enumerate(frames): r = rows - 1 - i // cols; c = i % cols; a[r * N:(r + 1) * N, c * N:(c + 1) * N] = f
    save_png(os.path.join(OUT, "Textures", name + ".png"), a[..., :3], a[..., 3], srgb=False); g = (.20, .22, .26); rgb = a[..., :3] * a[..., 3:] + np.array(g) * (1 - a[..., 3:]); save_png(os.path.join(PREVIEW, name + ".png"), rgb.astype(np.float32)[::2, ::2], srgb=False)


if __name__ == "__main__":
    for k in sys.argv[sys.argv.index("--") + 1:] or ["fire", "smoke", "flash", "blast"]: sheet(dict(fire="Fx_Fire", smoke="Fx_Smoke", flash="Fx_Flash", blast="Fx_Blast")[k], dict(fire=fire, smoke=smoke, flash=flash, blast=blast)[k](), 2 if k == "flash" else 8)
