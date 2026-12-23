"""dress.py : 텍스처 완성. 원화가 못 본 곳을 둘레의 색으로 채우고, 손 살갗을 칠하고, 재질(거칠기)과 천결을 더한다 → art/Textures/Sejin_*.png"""
import time, os; from fig import *; from scipy.spatial import cKDTree; t0 = time.time(); say = lambda *a: print(*a, round(time.time() - t0, 1), flush=True)
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); OUT = os.path.join(S, "art", "Textures"); rng = np.random.default_rng(3); LUM = np.array([.3, .6, .1], np.float32)
C = np.load("out/col.npz"); col, w = C["c"].astype(np.float32), C["w"]; who = np.load("out/bk_who.npy"); n = who.shape[0]; pos, nor, tan, dat = (np.load(f"out/bk_{k}.npy").astype(np.float32).reshape(-1, 3) for k in ("pos", "nor", "tan", "dat")); wh = who.ravel(); body = np.nonzero(wh == 1)[0]; good = body[w[body] > .12]; poor = body[w[body] < .10]; head = lambda i: collar(pos[i, 1], pos[i, 2]) > 0
key = lambda i: np.concatenate([pos[i], nor[i] * .018, head(i)[:, None] * .06], 1); src = rng.choice(good, min(len(good), 700000), replace=False); d, j = cKDTree(key(src)).query(key(poor), k=14, workers=-1); k = 1 / (d + .003) ** 2; k /= k.sum(1, keepdims=True); fill = np.einsum("vk,vkc->vc", k.astype(np.float32), col[src][j]); say("채운 칸", len(poor), "칠한 칸", len(good))              # 살과 옷은 서로 섞지 않는다
grain = nd.gaussian_filter(rng.standard_normal((n, n)).astype(np.float32), 1.1); grain /= grain.std(); mottle = nd.gaussian_filter(rng.standard_normal((n // 8, n // 8)).astype(np.float32), 2.5); mottle = np.kron(mottle / mottle.std(), np.ones((8, 8), np.float32)); g = (1 + (.07 * grain + .05 * mottle).ravel()[poor] * np.where(head(poor), .5, 1)); t = step(.015, .10, w[poor])[:, None]; col[poor] = col[poor] * t + fill * g[:, None] * (1 - t)
x, y, z = pos.T; red = col[:, 0] / np.maximum(col[:, 1], 1e-3); lum = col @ LUM
# 손: 얼굴 색을 바탕으로 마디는 붉게, 손톱은 밝게
face = body[(y[body] > 1.60) & (y[body] < 1.64) & (np.abs(x[body] + .005) < .055) & (z[body] > .05) & (w[body] > .3) & (red[body] > 1.3)]; skin = np.median(col[face], 0) if len(face) > 50 else np.array([.42, .24, .16]); say("살색", skin.round(3)); hand = np.nonzero(wh > 1)[0]; ao, curve = dat[:, 0], dat[:, 1]; ridge = step(.515, .60, curve[hand])[:, None]; crease = step(.485, .43, curve[hand])[:, None]; nail = np.zeros((len(hand), 1), np.float32)
for i, s_ in enumerate("RL"):                                                              # 손톱: 손을 만들 때의 자리와 방향으로, 손톱 바로 위의 칸만 고른다
    H = np.load(f"out/hand{s_}.npz"); m = wh[hand] == i + 2; q = pos[hand[m]]; k = np.zeros(len(q), np.float32)
    for c, F, r in zip(H["nc"], H["nf"], H["nr"]): u = (q - c) @ F; k = np.maximum(k, step(r * .70, r * .58, np.abs(u[:, 0])) * step(r * .92, r * .78, np.abs(u[:, 2])) * step(-.0022, -.0010, u[:, 1]) * (u[:, 1] < .003))
    nail[m, 0] = k
c = skin * np.array([.70, .69, .66]) * (1 + .04 * grain.ravel()[hand] + .05 * mottle.ravel()[hand])[:, None]; c = c * (1 - ridge * (1 - np.array([1.02, .84, .78]))); c = c * (1 - crease * .38 * np.array([.8, 1, 1])); c = c * (1 - nail) + nail * skin * np.array([1.12, 1.08, 1.08]); col[hand] = c
# 재질: 살, 머리카락, 군화, 눈
up = np.zeros(n * n, bool); up[body] = head(body); red = col[:, 0] / np.maximum(col[:, 1], 1e-3); lum = col @ LUM; sk = up & (red > 1.28) & (lum > .045); sk = nd.binary_closing(sk.reshape(n, n), iterations=3).ravel() & up; sk |= (wh == 1) & ~up & (y > 1.445) & (np.abs(x + .005) < .072) & (z > -.01) & (red > 1.42) & (lum > .05); hairy = up & ~sk & (y > 1.56); boot = (wh == 1) & (y < .235) & (red < 1.32) & (lum < .06); rou = np.full(n * n, .90, np.float32); m_ = mottle.ravel(); rou[sk | (wh > 1)] = .56; rou[hairy] = .68; rou[boot] = .52 + .05 * m_[boot]
E = np.load("out/face.npz")["eyes"]; eye = np.zeros(n * n, bool)
for cx, cy, _ in E: eye |= up & (z > .06) & (np.hypot((x - cx) / .0125, (y - cy) / .0050) < 1)
rou[eye] = .30; lip = up & (z > .07) & (np.hypot((x + .0052) / .026, (y - 1.6035) / .012) < 1) & (red > 1.75); rou[lip] = .47; say("살", int(sk.sum()), "머리카락", int(hairy.sum()), "군화", int(boot.sum()), "눈", int(eye.sum()), "입술", int(lip.sum()))
# 그림에 남은 가는 결(직조, 박음질, 머릿결)을 요철로도 살린다. 조각 밖은 이웃 값으로 먼저 채운다
def grow(a, has, rounds=9):
    a = a.copy(); q = has.astype(np.float32)
    for i in range(rounds):
        k = 1 << (i // 2); s = np.zeros_like(a); c = np.zeros_like(q)
        for ax, m in ((0, k), (0, -k), (1, k), (1, -k)): s += np.roll(a * q[..., None], m, ax); c += np.roll(q, m, ax)
        f = (q == 0) & (c > 0); a[f] = s[f] / c[f][:, None]; q[f] = 1
    return a
has = who > 0; im = lambda a: grow(a.reshape(n, n, -1) if a.ndim > 1 else a.reshape(n, n, 1), has); COL = im(np.clip(col, 0, 1)); L = np.log(np.maximum(COL @ LUM, .006)); hi = nd.gaussian_filter(L, .8) - nd.gaussian_filter(L, 5.); amp = im((np.where(eye, 0, np.where(sk | (wh > 1), .13, np.where(hairy, .5, np.where(boot, .5, 1.1)))) * np.where(wh == 1, step(.02, .2, w), 1)).astype(np.float32))[..., 0]; hi = np.clip(hi, -.5, .5) * amp * 2.2; dy, dx = np.gradient(hi); N = im(tan)
N = np.stack([N[..., 0] - dx, N[..., 1] - dy, np.maximum(N[..., 2], .2)], -1); N /= np.linalg.norm(N, axis=-1, keepdims=True); N[~grow(has[..., None].astype(np.float32), has)[..., 0].astype(bool)] = (0, 0, 1); say("결")
AO = im(ao)[..., 0]; COL = COL * (.72 + .28 * step(.15, .9, AO))[..., None]; srgb = lambda a: np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055)
def save(name, a, alpha=None):
    a = np.clip(a, 0, 1); a = a if alpha is None else np.concatenate([a, np.clip(alpha, 0, 1)[..., None]], -1); q = np.clip(a[::-1] * 255 + rng.random((n, n, 1), np.float32), 0, 255).astype(np.uint8); os.makedirs(OUT, exist_ok=True); Image.fromarray(q).save(os.path.join(OUT, f"Sejin_{name}.png"), compress_level=4)
from concurrent.futures import ThreadPoolExecutor
with ThreadPoolExecutor(3) as ex: [q.result() for q in (ex.submit(save, "Color", srgb(COL)), ex.submit(save, "Mask", np.stack([np.zeros((n, n), np.float32), AO * .85 + .15, np.full((n, n), .5, np.float32)], -1), 1 - im(rou)[..., 0]), ex.submit(save, "Normal", N * .5 + .5))]
say("저장", n)
