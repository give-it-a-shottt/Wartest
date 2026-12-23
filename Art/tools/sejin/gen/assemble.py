"""assemble.py : 머리, 상체, 몸통, 바지, 군화의 거리장을 하나로 이어 맨손이 없는 한 벌(A 자세)을 만든다 → out/whole.npz
부위마다 속을 먼저 채워 단단한 덩어리로 만든다. 껍데기끼리 이으면 이음매가 갈라진다."""
import time, sys; from align import *; from skin import smooth; from skimage.measure import marching_cubes; from skimage.restoration import inpaint_biharmonic; from concurrent.futures import ProcessPoolExecutor; from headnew import rebuild, MID
h = .0018; BIG = .0108; LO = np.array([-.47, -.012, -.27]); N = np.ceil((np.array([.47, 1.83, .27]) - LO) / h).astype(int); LOi = np.round(LO / h).astype(int); ax = [(LOi[i] + np.arange(N[i])) * h for i in range(3)]
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); py = lambda y: (FLOOR - y) * PX


def place(d, lo):
    lo = np.asarray(lo) - LOi; o = np.full(N, BIG, np.float32); a = np.maximum(lo, 0); b = np.minimum(lo + d.shape, N); o[tuple(slice(i, j) for i, j in zip(a, b))] = d[tuple(slice(i - l, j - l) for i, j, l in zip(a, b, lo))]; return o


HOLES = dict(torso_m=[(620, 905, 690, 1000, True), (735, 1185, 800, 1330, True), (655, 1110, 775, 1250, "R")], bust_m=[(780, 640, 925, 770)])


def solid(name):
    """속을 채운다: 높이마다 자른 단면에서 고리 안쪽은 모두 몸이다. 고리가 끊긴 높이는 위아래에서 이어받는다."""
    src, keep = f"out/{name}_vol.npz", f"out/{name}_solid.npz"
    if os.path.exists(keep) and os.path.getmtime(keep) > max(os.path.getmtime(src), os.path.getmtime(__file__) if "--fresh" in sys.argv else 0): q = np.load(keep); return name, q["d"], q["lo"]
    q = np.load(src); d, lo = q["d"], q["lo"]; fix = HOLES.get(name, [])
    if fix:                                                                             # 겉면에 난 구멍은 속을 채우기 전에 둘레를 이어 막는다
        d = place(d, lo); lo = LOi.copy()
        for a in fix: heal(d, *a)
        j = np.nonzero((d < 0).any((0, 2)))[0]; d = d[:, max(0, j[0] - 9):j[-1] + 9]; lo[1] += max(0, j[0] - 9)
    y = ((lo[1] + np.arange(d.shape[1])) * h)[None, :, None]; z = ((lo[2] + np.arange(d.shape[2])) * h)[None, None, :]; was = d < 0; F = np.zeros(d.shape, bool)
    for j in np.nonzero(was.any((0, 2)))[0]: c = nd.binary_closing(np.pad(was[:, j], 6), iterations=5); g = nd.binary_fill_holes(c); q = nd.binary_opening(g & ~c, iterations=2); F[:, j] = (nd.binary_dilation(q, iterations=3) & g)[6:-6, 6:-6]
    roof = np.logical_or.accumulate(was[:, ::-1], 1)[:, ::-1] | name.startswith('boots'); F &= roof; m = 40; up = np.zeros(d.shape, np.int16); dn = np.zeros_like(up)                       # 위가 뚫린 칸은 몸 밖이다
    for out, js in ((up, range(d.shape[1])), (dn, range(d.shape[1] - 1, -1, -1))):
        cnt = np.full((d.shape[0], d.shape[2]), 999, np.int16)
        for j in js: cnt = np.where(F[:, j], 0, np.minimum(cnt + 1, 999)).astype(np.int16); out[:, j] = cnt
    V = (up + dn <= m) & roof & ((y < 1.43) | (y < 1.5) & (z < .02))
    for j in np.nonzero(V.any((0, 2)))[0]: V[:, j] &= nd.binary_dilation(nd.binary_erosion(V[:, j] | F[:, j], iterations=9), iterations=11)                      # 얇은 막은 만들지 않는다
    S_ = was | F | V; r = .0045 if name.startswith("head") else .008; pad = 10; P = np.pad(S_, pad); free = nd.distance_transform_edt(~P) * h; lab, n = nd.label(free > r); air = lab == lab[0, 0, 0]; air = nd.distance_transform_edt(~air) * h < r + h * 1.7; S_ = (P | ~air)[(slice(pad, -pad),) * 3]
    deep = nd.distance_transform_edt(np.pad(S_, 1, mode="edge"))[1:-1, 1:-1, 1:-1] * h; d = np.where(S_ & ((d > 0) | (deep > 2.5 * h)), -np.minimum(deep, BIG), d).astype(np.float32); np.savez(keep, d=d, lo=lo); return name, d, lo


def wide(d):
    """멀리까지 이어지는 거리: 가까운 곳은 정밀한 값, 먼 곳은 칸 수로 잰 값"""
    s = d < 0; e = (nd.distance_transform_edt(~s) - nd.distance_transform_edt(s)).astype(np.float32) * h; return np.where(np.abs(d) < BIG * .85, d, e - np.sign(e) * h / 2)


def join(a, b, w, lo, hi):
    """높이 lo~hi에서 a를 b로 잇는다. 두 면이 몇 cm 어긋나도 비스듬히 이어진다."""
    i, j = int((lo - .05 - LO[1]) / h), int((hi + .05 - LO[1]) / h); m = slice(i, j); a[:, m] = np.clip(wide(a[:, m]) * (1 - w[:, m]) + wide(b[:, m]) * w[:, m], -BIG, BIG); a[:, j:] = b[:, j:]


def heal(d, x0, y0, x1, y1, side=False):
    """그림의 네모 안쪽을 둘레에서 이어지는 매끈한 면으로 바꾼다. side: False 뒷면, True 앞면, "R" 오른쪽 옆면(팔보다 안쪽만 본다)."""
    A = ax
    if side == "R": e = int((.245 - LO[0]) / h); m0 = int((0 - LO[0]) / h); d = d[m0:e].transpose(2, 1, 0)[:, :, ::-1]; A = [ax[2], ax[1], ax[0][m0:e][::-1]]                  # 가로가 z, 깊이가 x
    elif side: d = d[:, :, ::-1]; x0, x1 = W - x1, W - x0
    xa, xb = sorted(((x0 - W / 2) * PX, (x1 - W / 2) * PX)); m = [np.nonzero((A[0] > xa - .05) & (A[0] < xb + .05))[0], np.nonzero((A[1] > py(y1) - .05) & (A[1] < py(y0) + .05))[0]]; sl = (slice(m[0][0], m[0][-1] + 1), slice(m[1][0], m[1][-1] + 1)); s = d[sl]; back = np.argmax(s < 0, 2).astype(np.float64); gx, gy = np.meshgrid(A[0][sl[0]], A[1][sl[1]], indexing="ij"); hole = (gx > xa) & (gx < xb) & (gy > py(y1)) & (gy < py(y0)); back = nd.gaussian_filter(nd.median_filter(back, 5), 1.2)
    q = 4; unk = hole | nd.binary_dilation(np.abs(back - np.median(back[~hole])) > 24, iterations=6); f = inpaint_biharmonic(np.where(unk, 0, back)[::q, ::q] / 300, unk[::q, ::q]) * 300; f = nd.zoom(f, [a / b for a, b in zip(back.shape, f.shape)], order=1); w = np.clip(nd.gaussian_filter(hole.astype(float), 5) * 1.6, 0, 1); i = np.arange(d.shape[2]); new = np.clip((f[..., None] - i) * h, -BIG, BIG); k = w[..., None] * ((i - f[..., None]) * h < .02); d[sl] = (s * (1 - k) + new * k).astype(np.float32); print("매끈하게", (x0, y0, x1, y1), side, "깊이", back[hole].min().round(1), back[hole].max().round(1), "→", f[hole].min().round(1), f[hole].max().round(1), flush=True)


def soften(d, x0, y0, x1, y1, z0, z1, sigma):
    """상자 안의 잔 요철을 뭉갠다. 가장자리로 갈수록 덜 뭉갠다."""
    lo = (-(x1 - W / 2) * PX, py(y1), z0); hi = (-(x0 - W / 2) * PX, py(y0), z1); s = tuple(slice(max(0, int((a - LO[i]) / h)), min(N[i], int((b - LO[i]) / h))) for i, (a, b) in enumerate(zip(lo, hi))); q = d[s]; k = np.ones(q.shape, np.float32)
    for i in range(3): n = q.shape[i]; t = np.minimum(np.arange(n), np.arange(n)[::-1]) / 14.; t = np.clip(t, 0, 1); k *= (t * t * (3 - 2 * t)).reshape([-1 if j == i else 1 for j in range(3)])
    d[s] = q * (1 - k) + nd.gaussian_filter(q, sigma) * k


def cuffs(d, X, Y, Z):
    for s in (1, -1):                                                                   # 손을 자르고 소매 속을 비운다
        c = np.array([-(334 - W / 2) * PX * s, py(1240), .036]); t1 = np.array([-.073 * s, -.013, 0]); t2 = np.array([0, .026, .0705]); n = np.cross(t1, t2); n /= np.linalg.norm(n); n *= -np.sign(n[1]); np.savez(f"out/cuff{'R' if s > 0 else 'L'}.npz", c=c, n=n)
        b = tuple(slice(max(0, int((c[i] - .30 - LO[i]) / h)), min(N[i], int((c[i] + .30 - LO[i]) / h))) for i in range(3)); x, y, z = X[b[0]], Y[:, b[1]], Z[..., b[2]]; g = d[b]; c, n = c.astype(np.float32), n.astype(np.float32); e = (x - c[0]) * n[0] + (y - c[1]) * n[1] + (z - c[2]) * n[2]; r = np.sqrt((x - c[0]) ** 2 + (y - c[1]) ** 2 + (z - c[2]) ** 2); near = (r < .27) & (x * s > .27)
        g = np.where(near & (e > -.02), np.maximum(g, np.clip(e, -BIG, BIG)), g); g = np.where(near & (e > -.05) & (r < .09), np.maximum(g, np.minimum(-(g + .0042), np.clip(e + .045, -BIG, BIG))), g); d[b] = g


if __name__ == "__main__":
    t0 = time.time(); X, Y, Z = ax[0][:, None, None].astype(np.float32), ax[1][None, :, None].astype(np.float32), ax[2][None, None, :].astype(np.float32); say = lambda s: print(s, round(time.time() - t0, 1), flush=True); parts = [n for n in ("pants_fit", "torso_m", "bust_m", "head_fit", "boots_fit") if os.path.exists(f"out/{n}_vol.npz")]
    with ProcessPoolExecutor(3) as ex: P = {n: (d, lo) for n, d, lo in ex.map(solid, parts)}
    get = lambda n: place(*P.pop(n)); say("속 채움"); d = get("torso_m"); d[:, :int((.812 - LO[1]) / h)] = BIG
    soften(d, 530, 640, 1012, 960, .015, .20, 5.); soften(d, 540, 600, 1000, 1330, -.25, -.01, 3.2)                                    # 앞가슴의 어긋난 덮개 자국과 등판의 잔 흠을 뭉갠다
    row = FLOOR - Y / PX; px = W / 2 - X / PX; mask = step(-.005, .03, Z) * np.maximum(step(536, 556, px) * step(728, 708, px), step(832, 852, px) * step(1016, 1000, px)); mid = 772 + 55 * mask; half = 26 - 22 * mask; w = step(mid + half, mid - half, row).astype(np.float32); join(d, get("bust_m"), w, py(835), py(742)); [soften(d, *a) for a in ((524, 690, 574, 860, -.02, .13, 2.2), (980, 690, 1030, 860, -.02, .13, 2.2), (730, 930, 806, 1335, .05, .20, 1.8))]; say("윗몸"); del w, mask, mid, half
    if "head_fit" in P: join(d, rebuild(get("head_fit"), ax, h, BIG), np.broadcast_to(step(-.014, .014, collar(Y, Z)), (1, N[1], N[2])), 1.44, 1.60); say("머리")
    at = lambda y: int(round((y - LO[1]) / h)); hem = py(1348); d[:, at(hem) - 9:at(py(1294))] = d[:, at(py(1294))][:, None]; m = slice(at(py(1345)), at(py(1235))); t = np.minimum(step(py(1345), py(1318), ax[1][m]), step(py(1235), py(1262), ax[1][m]))[None, :, None]; d[:, m] = d[:, m] * (1 - t) + nd.gaussian_filter1d(d[:, m], 7, axis=1, mode='nearest') * t; d = np.maximum(d, np.clip(hem - Y, -BIG, BIG)).astype(np.float32)                 # 옷자락: 너덜너덜한 끝을 위쪽 단면으로 곧게 내린다
    if "pants_fit" in P:
        legs = get("pants_fit"); legs = np.where(np.abs(X) > .262, BIG, legs); m = slice(at(.20), at(.88)); q = nd.gaussian_filter(legs[:, m], 2.4); t = step(.20, .24, ax[1][m])[None, :, None]; legs[:, m] = legs[:, m] * (1 - t) + q * t          # 층층이 진 자국을 편다
        z_ = ax[2][None, None, :]; row_ = FLOOR - Y / PX
        for s in (1, -1):                                                                # 허벅지 주머니: 뚜껑과 주머니를 바깥으로 도드라지게
            pocket = np.zeros((N[1], N[2]), np.float32)
            for poly, thick in ((((660, 1500), (850, 1524), (856, 1690), (640, 1670)), .0035), (((654, 1406), (870, 1436), (850, 1524), (644, 1496)), .0065)):
                from PIL import ImageDraw; im = Image.new("L", (W, H)); ImageDraw.Draw(im).polygon(poly, fill=255); a = nd.map_coordinates(np.asarray(im, np.float32) / 255, np.meshgrid(FLOOR - ax[1] / PX, 768 + ax[2] / PX, indexing="ij"), order=1); pocket = np.maximum(pocket, nd.gaussian_filter(a, .7) * thick)
            j = slice(at(.52), at(.80)); g = step(.085, .125, s * X); legs[:, j] -= (pocket[None] * g)[:, j]
        shoe = get("boots_fit"); s_ = shoe < 0; keep = nd.binary_opening(np.pad(s_, 4, mode="edge"), iterations=3)[4:-4, 4:-4, 4:-4]; shoe = np.where(s_ & ~keep, .004, shoe); j = slice(0, at(.24)); sole = shoe[:, at(.004):at(.050)].min(1); m = slice(0, at(.042)); t = step(.042, .026, ax[1][m])[None, :, None]; shoe[:, m] = shoe[:, m] * (1 - t) + np.minimum(shoe[:, m], sole[:, None]) * t; shoe[:, j] = nd.gaussian_filter(shoe[:, j], 2.); w = np.broadcast_to(step(.172, .196, Y), (1, N[1], 1)); legs = legs * w + shoe * (1 - w); j = slice(at(.15), at(.225)); q = legs[:, j]; s_ = q < 0; more = nd.binary_closing(np.pad(s_, ((9, 9), (0, 0), (9, 9))), iterations=5)[9:-9, :, 9:-9] & ~s_; q = np.where(more, -.002, q); t = np.minimum(step(.15, .165, ax[1][j]), step(.225, .21, ax[1][j]))[None, :, None]; legs[:, j] = legs[:, j] * (1 - t) + nd.gaussian_filter(q, 2.2) * t
        d = np.minimum(d, np.maximum(legs, np.clip(Y - hem - .012, -BIG, BIG))).astype(np.float32); d[:, :at(.001)] = BIG; del legs, shoe; say("다리")
    cuffs(d, X, Y, Z); lab, n = nd.label(d < 0); size = np.bincount(lab.ravel()); size[0] = 0; d[(lab > 0) & (lab != size.argmax())] = BIG; air, m = nd.label(d >= 0); hollow = (air > 0) & (air != air[0, -1, 0]); d[hollow] = -np.maximum(d[hollow], h); say(f"조각 {n} 속 빈 곳 {m - 1} ({int(hollow.sum())}칸)")
    v, f, _, _ = marching_cubes(d, 0.); v = v * h + LOi * h; v = smooth(v, f, 3); t = v[f]; vol = np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])).sum(); f = f if vol > 0 else f[:, ::-1]; np.savez("out/whole.npz", v=v.astype(np.float32), f=f.astype(np.int32)); say(f"한 벌 {len(v)} {len(f)} 부피 {abs(vol) / 6:.4f} {v.min(0)} {v.max(0)}")
