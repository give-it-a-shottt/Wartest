"""머리, 상반신, 몸통, 바지, 군화의 거리장을 하나로 이어 맨손이 없는 병사 한 벌(A 자세)을 만든다 → out/whole.npz
부위마다 속을 먼저 채워 단단한 덩어리로 만든다. 껍데기끼리 이으면 이음매가 갈라진다."""
import time; from align import *; from skin import smooth; from skimage.measure import marching_cubes; from skimage.restoration import inpaint_biharmonic; from concurrent.futures import ProcessPoolExecutor; from headnew import rebuild, strap
h = .0018; BIG = .0108; LO = np.array([-.47, -.012, -.27]); N = np.ceil((np.array([.47, 1.83, .27]) - LO) / h).astype(int); LOi = np.round(LO / h).astype(int); ax = [(LOi[i] + np.arange(N[i])) * h for i in range(3)]
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); py = lambda y: (FLOOR - y) * PX


def place(d, lo):
    lo = np.asarray(lo) - LOi; o = np.full(N, BIG, np.float32); a = np.maximum(lo, 0); b = np.minimum(lo + d.shape, N); o[tuple(slice(i, j) for i, j in zip(a, b))] = d[tuple(slice(i - l, j - l) for i, j, l in zip(a, b, lo))]; return o


HOLES = dict(torso_fit=[(735, 630, 950, 830), (765, 1170, 840, 1310), (822, 900, 908, 1010), (738, 690, 830, 830, True)], bust_fit=[(708, 574, 836, 792, True)])


def solid(name):
    """속을 채운다: 높이마다 자른 단면에서 고리 안쪽은 모두 몸이다. 고리가 끊긴 높이는 위아래에서 이어받는다."""
    src, keep = f"out/{name}_vol.npz", f"out/{name}_solid.npz"
    if os.path.exists(keep) and os.path.getmtime(keep) > os.path.getmtime(src): q = np.load(keep); return name, q["d"], q["lo"]
    q = np.load(src); d, lo = q["d"], q["lo"]; fix = HOLES.get(name, [])
    if fix:                                                                             # 겉면에 난 구멍은 속을 채우기 전에 둘레를 이어 막는다
        d = place(d, lo); lo = LOi.copy()
        for a in fix: heal(d, *a)
        j = np.nonzero((d < 0).any((0, 2)))[0]; d = d[:, max(0, j[0] - 9):j[-1] + 9]; lo[1] += max(0, j[0] - 9)
    y = ((lo[1] + np.arange(d.shape[1])) * h)[None, :, None]; z = ((lo[2] + np.arange(d.shape[2])) * h)[None, None, :]; was = d < 0; F = np.zeros(d.shape, bool)
    for j in np.nonzero(was.any((0, 2)))[0]: c = nd.binary_closing(np.pad(was[:, j], 6), iterations=5); g = nd.binary_fill_holes(c); q = nd.binary_opening(g & ~c, iterations=2); F[:, j] = (nd.binary_dilation(q, iterations=3) & g)[6:-6, 6:-6]
    roof = np.logical_or.accumulate(was[:, ::-1], 1)[:, ::-1]; F &= roof; m = 40; up = np.zeros(d.shape, np.int16); dn = np.zeros_like(up)                       # 위가 뚫린 칸은 몸 밖이다
    for out, js in ((up, range(d.shape[1])), (dn, range(d.shape[1] - 1, -1, -1))):
        cnt = np.full((d.shape[0], d.shape[2]), 999, np.int16)
        for j in js: cnt = np.where(F[:, j], 0, np.minimum(cnt + 1, 999)).astype(np.int16); out[:, j] = cnt
    face = (y > 1.55) & (y < 1.70) & (z > .03) if name == "head_face" else np.zeros((1, 1, 1), bool); V = (up + dn <= m) & roof & ((y < 1.45) | (y < 1.5) & (z < .02))
    for j in np.nonzero(V.any((0, 2)))[0]: V[:, j] &= nd.binary_dilation(nd.binary_erosion(V[:, j] | F[:, j], iterations=9), iterations=11)                      # 얇은 막은 만들지 않는다
    S_ = was | (F & ~face) | V; r = .0045 if name == "head_face" else .008; pad = 10; P = np.pad(S_, pad); free = nd.distance_transform_edt(~P) * h; lab, n = nd.label(free > r); air = lab == lab[0, 0, 0]; air = nd.distance_transform_edt(~air) * h < r + h * 1.7; S_ = (P | ~air)[(slice(pad, -pad),) * 3]
    deep = nd.distance_transform_edt(np.pad(S_, 1, mode="edge"))[1:-1, 1:-1, 1:-1] * h; d = np.where(S_ & ((d > 0) | (deep > 2.5 * h)), -np.minimum(deep, BIG), d).astype(np.float32); np.savez(keep, d=d, lo=lo); return name, d, lo


def wide(d):
    """멀리까지 이어지는 거리: 가까운 곳은 정밀한 값, 먼 곳은 칸 수로 잰 값"""
    s = d < 0; e = (nd.distance_transform_edt(~s) - nd.distance_transform_edt(s)).astype(np.float32) * h; return np.where(np.abs(d) < BIG * .85, d, e - np.sign(e) * h / 2)


def join(a, b, w, lo, hi):
    """높이 lo~hi에서 a를 b로 잇는다. 두 면이 몇 cm 어긋나도 비스듬히 이어진다."""
    i, j = int((lo - .05 - LO[1]) / h), int((hi + .05 - LO[1]) / h); m = slice(i, j); a[:, m] = np.clip(wide(a[:, m]) * (1 - w[:, m]) + wide(b[:, m]) * w[:, m], -BIG, BIG); a[:, j:] = b[:, j:]


MID = -(770 - W / 2) * PX          # 얼굴의 좌우 중심(원화 앞모습 770픽셀)


def neat(d):
    """투구는 매끈한 철모로 다듬고, 투구와 이마 사이에 남은 작은 틈은 메운다."""
    a = [int((v - LO[i]) / h) for i, v in ((0, -.085), (0, .085), (1, 1.640), (1, 1.715), (2, .01), (2, .125))]; b = (slice(a[0], a[1]), slice(a[2], a[3]), slice(a[4], a[5])); q = d[b]; s = np.pad(q < 0, 8); c = nd.binary_closing(s, iterations=5)[8:-8, 8:-8, 8:-8]; e = nd.binary_erosion(np.ones(q.shape, bool), iterations=6); new = c & (q > 0) & e; q = np.where(new, -.0012, q); q = np.where(nd.binary_dilation(new, iterations=2), nd.gaussian_filter(q, 1.), q); d[b] = q
    m = slice(int((1.66 - LO[1]) / h), N[1]); k = step(1.690, 1.712, ax[1][m])[None, :, None]; d[:, m] = d[:, m] * (1 - k) + nd.gaussian_filter(d[:, m], 3.4) * k; return d


def brain(d):
    """이마 뒤의 빈 공간을 채운다. 이마가 얇은 판이면 작은 틈으로 투구 속이 비친다."""
    cell = lambda i, v: int(round((v - LO[i]) / h)); x, y, z0 = slice(cell(0, -.078), cell(0, .078)), slice(cell(1, 1.58), cell(1, 1.703)), cell(2, .035); q = d[x, y, z0:]; s = q < 0; hit = np.argmax(s, 2).astype(np.float32); known = ~s[..., 0] & s.any(2)
    m = nd.generic_filter(np.where(known, hit, np.nan), np.nanmedian, size=17); good = known & (np.abs(hit - m) < 4); g = lambda v: nd.gaussian_filter(v.astype(np.float32), 2.5); near = g(np.where(good, hit, 0)) / np.maximum(g(good), 1e-3); empty = ~s[..., 0]; hole = empty & ~good & np.isfinite(m); end = np.where(hole, near + 2.5, hit + 1); i = np.arange(q.shape[2]); k = (empty & (good | hole))[..., None]; d[x, y, z0:] = np.where(k, np.minimum(q, np.clip((i - end[..., None]) * h, -BIG, BIG)), q)
    q = d[x, y, z0:]; band = nd.binary_dilation(hole, iterations=5)[..., None] & (np.abs(i - np.where(hole, near + 2.5, m + 2)[..., None]) < 5); w = nd.gaussian_filter(band.astype(np.float32), 1.5); d[x, y, z0:] = q * (1 - w) + nd.gaussian_filter(q, 1.8) * w
    b = (slice(cell(0, -.081), cell(0, .081)), slice(cell(1, 1.57), cell(1, 1.712)), slice(cell(2, .012), cell(2, .097))); q = d[b]; c = nd.binary_closing(np.pad(q < 0, 6, mode="edge"), iterations=4)[6:-6, 6:-6, 6:-6] & (q >= 0); d[b] = np.where(c, -h, q)
    a = slice(cell(1, 1.50), N[1]); q = d[:, a]; lab, n = nd.label(np.pad(q >= 0, ((1, 1), (0, 1), (1, 1)), constant_values=True)); inner = (lab != lab[0, -1, 0]) & (lab > 0); inner = inner[1:-1, :-1, 1:-1]; q = np.where(inner, -h, q); near = nd.binary_dilation(inner, iterations=2); d[:, a] = np.where(near & (q < 0), np.minimum(q, -h), q); print("이마 틈", int(hole.sum()), "채운 속", int(inner.sum()), flush=True); return d


def twin(d):
    """머리를 좌우 대칭으로 만든다. 병사의 오른쪽 반을 쓰고, 3.5픽셀 비껴난 콧날은 중심선으로 옮긴 뒤 거울처럼 옮긴다."""
    j0 = int((1.40 - LO[1]) / h); p = W / 2 - (MID + np.abs(ax[0] - MID)) / PX; y = ax[1][j0:]; amp = 3.5 * step(1.500, 1.535, y) * step(1.690, 1.660, y); src = p[:, None] - amp[None] * np.exp(-((p[:, None] - 770) / 26) ** 2); i = (-(src - W / 2) * PX - LO[0]) / h; a = np.clip(np.floor(i).astype(int), 0, N[0] - 2); t = (i - a)[..., None].astype(np.float32); k = np.arange(len(y))[None]; q = d[:, j0:]; out = q[a, k] * (1 - t) + q[a + 1, k] * t
    c = int(round((MID - LO[0]) / h)); m = slice(c - 14, c + 15); g = np.exp(-(np.arange(-14, 15) / 4.) ** 2)[:, None, None]; out[m] = out[m] * (1 - g) + nd.gaussian_filter1d(out, 1.6, axis=0)[m] * g; r = d.copy(); r[:, j0:] = out; return r


def heal(d, x0, y0, x1, y1, front=False):
    """그림의 네모 안쪽을 둘레에서 이어지는 매끈한 면으로 바꾼다 (뒷면, front=True면 앞면)."""
    if front: d = d[:, :, ::-1]; x0, x1 = W - x1, W - x0
    xa, xb = sorted(((x0 - W / 2) * PX, (x1 - W / 2) * PX)); m = [np.nonzero((ax[0] > xa - .05) & (ax[0] < xb + .05))[0], np.nonzero((ax[1] > py(y1) - .05) & (ax[1] < py(y0) + .05))[0]]; sl = (slice(m[0][0], m[0][-1] + 1), slice(m[1][0], m[1][-1] + 1)); s = d[sl]; back = np.argmax(s < 0, 2).astype(np.float64); gx, gy = np.meshgrid(ax[0][sl[0]], ax[1][sl[1]], indexing="ij"); hole = (gx > xa) & (gx < xb) & (gy > py(y1)) & (gy < py(y0)); back = nd.gaussian_filter(nd.median_filter(back, 5), 1.2)
    q = 4; unk = hole | nd.binary_dilation(np.abs(back - np.median(back[~hole])) > 24, iterations=6); f = inpaint_biharmonic(np.where(unk, 0, back)[::q, ::q] / 300, unk[::q, ::q]) * 300; f = nd.zoom(f, [a / b for a, b in zip(back.shape, f.shape)], order=1); w = np.clip(nd.gaussian_filter(hole.astype(float), 5) * 1.6, 0, 1); i = np.arange(d.shape[2]); new = np.clip((f[..., None] - i) * h, -BIG, BIG); k = w[..., None] * ((i - f[..., None]) * h < .02); d[sl] = (s * (1 - k) + new * k).astype(np.float32); print("매끈하게", (x0, y0, x1, y1), "깊이", back[hole].min().round(1), back[hole].max().round(1), "→", f[hole].min().round(1), f[hole].max().round(1), flush=True)


if __name__ == "__main__":
    t0 = time.time(); X, Y, Z = ax[0][:, None, None].astype(np.float32), ax[1][None, :, None].astype(np.float32), ax[2][None, None, :].astype(np.float32); say = lambda s: print(s, round(time.time() - t0, 1), flush=True)
    with ProcessPoolExecutor(3) as ex: P = {n: (d, lo) for n, d, lo in ex.map(solid, ("fit", "torso_fit", "bust_fit", "head_face", "boots_fit"))}
    get = lambda n: place(*P.pop(n)); say("속 채움"); d = get("torso_fit"); join(d, get("bust_fit"), np.broadcast_to(step(1.305, 1.415, Y), (1, N[1], 1)), 1.305, 1.415); m = slice(int((1.32 - LO[1]) / h), int((1.44 - LO[1]) / h)); k = np.broadcast_to(np.exp(-((ax[1][m] - 1.383) / .022) ** 2)[None, :, None], d[:, m].shape); d[:, m] = d[:, m] * (1 - k) + nd.gaussian_filter(d[:, m], 2.6) * k; join(d, rebuild(twin(brain(neat(get("head_face")))), ax, h, BIG), np.broadcast_to(step(-.018, .018, Y - 1.515 + .25 * Z), (1, N[1], N[2])), 1.46, 1.57); say("윗몸")
    w = step(.222, .250, Y); legs = get("fit") * w + get("boots_fit") * (1 - w); top = int(round(.755 / h)) - LOi[1]                   # 다리는 상의 자락 속으로 이어 올린다
    for j in np.nonzero(np.arange(N[1]) > top)[0]: y = ax[1][j]; g = np.clip((y - .755) / .13, 0, 1); legs[:, j] = np.maximum(legs[:, top] + .006 * step(0, .4, g), (y - .885)) if y < .90 else BIG
    d = np.minimum(d, legs); del legs; say("다리")
    for s in (1, -1):                                                                   # 손을 자르고 소매 속을 비운다
        c = np.array([-(283 - W / 2) * PX * s, py(1201), .064]); t1 = np.array([-.073 * s, -.016, 0]); t2 = np.array([0, .033, .0754]); n = np.cross(t1, t2); n /= np.linalg.norm(n); n *= -np.sign(n[1]); np.savez(f"out/cuff{'R' if s > 0 else 'L'}.npz", c=c, n=n)
        b = tuple(slice(max(0, int((c[i] - .30 - LO[i]) / h)), min(N[i], int((c[i] + .30 - LO[i]) / h))) for i in range(3)); x, y, z = X[b[0]], Y[:, b[1]], Z[..., b[2]]; g = d[b]; c, n = c.astype(np.float32), n.astype(np.float32); e = (x - c[0]) * n[0] + (y - c[1]) * n[1] + (z - c[2]) * n[2]; r = np.sqrt((x - c[0]) ** 2 + (y - c[1]) ** 2 + (z - c[2]) ** 2); near = (r < .27) & (x * s > .27)
        g = np.where(near & (e > -.02), np.maximum(g, np.clip(e, -BIG, BIG)), g); g = np.where(near & (e > -.05) & (r < .09), np.maximum(g, np.minimum(-(g + .0042), np.clip(e + .045, -BIG, BIG))), g); d[b] = g
    lab, n = nd.label(d < 0); size = np.bincount(lab.ravel()); size[0] = 0; d[(lab > 0) & (lab != size.argmax())] = BIG; say(f"조각 {n}")
    v, f, _, _ = marching_cubes(d, 0.); v = v * h + LOi * h; v = smooth(v, f, 3); t = v[f]; vol = np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])).sum(); f = f if vol > 0 else f[:, ::-1]; strap(); np.savez("out/whole.npz", v=v.astype(np.float32), f=f.astype(np.int32)); say(f"한 벌 {len(v)} {len(f)} 부피 {abs(vol) / 6:.4f} {v.min(0)} {v.max(0)}")
