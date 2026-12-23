"""newface.py : 큰 얼굴 그림의 기준점 468개로 좌우 대칭인 얼굴 면을 세우고, 얼굴 그림도 같은 대칭으로 편다 → out/face.npz, out/headpic.npz
큰 그림은 전신 앞모습의 자리와 크기에 맞춘다. 앞뒤 깊이는 옆모습 두 장의 윤곽에서 읽는다."""
import os, sys; from fig import *; from scipy.interpolate import RBFInterpolator, CubicSpline; from scipy.sparse import coo_matrix, identity; from scipy.spatial import cKDTree
K = 4 / 3; F4 = 3160; FACE = os.environ.get("FACE", os.path.join(S, "..", "..", "원화", "오세진", "얼굴_정면.png"))
EYES = ([33, 7, 163, 144, 145, 153, 154, 155, 133, 173, 157, 158, 159, 160, 161, 246], [263, 249, 390, 373, 374, 380, 381, 382, 362, 398, 384, 385, 386, 387, 388, 466])
OVAL = [10, 338, 297, 332, 284, 251, 389, 356, 454, 323, 361, 288, 397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136, 172, 58, 132, 93, 234, 127, 162, 21, 54, 103, 67, 109]
SLIT = [78, 191, 80, 81, 82, 13, 312, 311, 310, 415, 308]
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


def topology():
    v, f = [], []
    for l in open("../../soldier/faceenv_dl/canonical_face_model.obj"):
        q = l.split()
        if q and q[0] == "v": v.append([float(a) for a in q[1:4]])
        if q and q[0] == "f": f.append([int(a.split("/")[0]) - 1 for a in q[1:4]])
    v, f = np.array(v), np.array(f); d, m = cKDTree(v).query(v * [-1, 1, 1]); assert (m[m] == np.arange(len(v))).all(), d.max(); return v, f, m


CANON, TRI, MIR = topology(); _M = np.load("out/marks.npz"); BIG, SMALL = _M["BIG"][:468], _M["F"][:468]


def similar(a, b):
    """a → b 닮음 변환 (배율, 회전, 이동)"""
    ma, mb = a.mean(0), b.mean(0); u, s, vt = np.linalg.svd((b - mb).T @ (a - ma)); R = u @ np.diag([1, np.sign(np.linalg.det(u @ vt))]) @ vt; k = (s * [1, np.sign(np.linalg.det(u @ vt))]).sum() / ((a - ma) ** 2).sum(); return k, R, mb - k * R @ ma


SC, RO, TR = similar(BIG[:, :2], SMALL[:, :2]); MARK = np.c_[(BIG[:, :2] @ RO.T) * SC + TR, BIG[:, 2] * SC]                # 큰 그림의 기준점을 전신 그림 자리로
X4 = float(((MARK[:, 0] + MARK[MIR, 0]) / 2).mean()); MIDPX = 768 + (X4 - 1024) / K; MID = -(MIDPX - W / 2) * PX; SYM = (MARK + (MARK[MIR] * [-1, 1, 1] + [2 * X4, 0, 0])) / 2      # 양쪽 평균을 낸 대칭 기준점


def loop(f, n):
    """Loop 나누기 한 번: (새 점 = M @ 옛 점, 새 면)"""
    e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1); u, inv, cnt = np.unique(e, axis=0, return_inverse=True, return_counts=True); inv = inv.ravel(); m = len(u); opp = np.concatenate([f[:, 2], f[:, 0], f[:, 1]]); edge = cnt == 1
    r, c, w = [], [], []; add = lambda a, b, k: (r.append(a), c.append(b), w.append(np.broadcast_to(k, a.shape).astype(float))); i = np.arange(m)
    for j in (0, 1): add(n + i, u[:, j], np.where(edge, .5, .375))
    k = ~edge[inv]; add(n + inv[k], opp[k], .125)
    val = np.bincount(u.ravel(), minlength=n); b = np.zeros(n, bool); b[u[edge].ravel()] = True; beta = np.where(val == 3, 3 / 16, 3 / (8 * np.maximum(val, 1))); beta[b] = 0
    add(np.arange(n), np.arange(n), np.where(b, .75, 1 - val * beta))
    for x, y in ((0, 1), (1, 0)): q = ~b[u[:, x]]; add(u[q, x], u[q, y], beta[u[q, x]]); q = edge; add(u[q, x], u[q, y], .125)
    M = coo_matrix((np.concatenate(w), (np.concatenate(r), np.concatenate(c))), (n + m, n)).tocsr(); a, b_, c_ = (n + inv.reshape(3, -1)); return M, np.concatenate([np.stack(t, 1) for t in ((f[:, 0], a, c_), (f[:, 1], b_, a), (f[:, 2], c_, b_), (a, b_, c_))])


def profile(rows):
    """옆모습 두 장에서 읽은 얼굴 앞선의 깊이(m)"""
    a, b = alpha("R"), alpha("L"); out = []
    for y in rows: r, l = np.nonzero(a[y])[0], np.nonzero(b[y])[0]; out.append(((r[-1] - 768) * PX, (768 - l[0]) * PX))
    return np.array(out)


def build(show=False):
    y = F4 - SYM[:, 1]; X = -(SYM[:, 0] - 1024) / K * PX; Yv = y / K * PX; Zv = -SYM[:, 2] / K * PX; row = 2372 - y / K; V = np.stack([X, Yv, Zv], 1); n0 = len(V)
    M = identity(n0, format="csr"); F = TRI; n = n0
    for _ in range(3): A, F = loop(F, n); M = A @ M; n = A.shape[0]
    def fine(V):
        c = V.copy()
        for _ in range(6): c += .8 * (V - (M[:n0] @ c))                                  # 나눈 뒤에도 기준점을 지나가게
        return M @ c
    v = fine(V); rows = np.arange(int(row.min()) + 6, int(row.max()) - 1); side = profile(rows); want = side.mean(1); vr = FLOOR - v[:, 1] / PX; have = np.array([v[np.abs(vr - r) < 2.5, 2].max() for r in rows]); gap = want - have
    skin = (rows > 294) & (rows < row.max() - 9); tilt = np.polyfit(rows[skin], gap[skin], 1); g = nd.gaussian_filter1d(gap[skin] - np.polyval(tilt, rows[skin]), 9, mode="nearest"); off = np.polyval(tilt, row) + np.interp(row, rows[skin], g); g = g + np.polyval(tilt, rows[skin]); print("기울기 도", np.degrees(np.arctan(tilt[0] / PX)).round(1), "10행마다 차이", (gap[skin][::12] * 1000).round(1).tolist());          # 앞머리가 가린 이마 위쪽은 같은 기울기로 이어 간다
    print("옆모습과의 차이 mm: 두 옆모습 사이", (np.abs(side[skin, 0] - side[skin, 1]).mean() * 1000).round(1), " 맞춘 뒤", (np.abs(gap[skin] - g).mean() * 1000).round(2), "최대", (np.abs(gap[skin] - g).max() * 1000).round(1), "이동", (g[[0, len(g) // 2, -1]] * 1000).round(1)); V[:, 2] += off; v = fine(V); ring = lambda ids: V[ids]
    from matplotlib.path import Path
    eyes = []
    for ids in EYES:                                                                     # 눈알: 눈꺼풀 안쪽을 둥근 면으로
        r = ring(ids); inside = Path(r[:, :2]).contains_points(v[:, :2]); cx, cy = r[:, 0].mean(), r[:, 1].mean() + .0005; R = .0122; rim = r[:, 2].mean(); zc = rim + .0012 - R; rr = (v[:, 0] - cx) ** 2 + (v[:, 1] - cy) ** 2; s = zc + np.sqrt(np.maximum(R * R - rr, 1e-6)); k = inside & (rr < (.96 * R) ** 2); dist, _ = cKDTree(np.concatenate([r + (np.roll(r, -1, 0) - r) * t for t in np.linspace(0, 1, 9)[:-1]])[:, :2]).query(v[:, :2]); t = step(0, .0012, dist) * k; v[:, 2] += t * (np.minimum(s, rim + .0016) - .0006 - v[:, 2]); eyes.append((cx, cy, zc))
        lid = np.exp(-((dist - .0010) / .0011) ** 2) * ~inside * (v[:, 1] > cy - .001); v[:, 2] += .0009 * lid                    # 윗눈꺼풀 두께
    s = CubicSpline(np.sort(V[SLIT, 0]), V[SLIT][np.argsort(V[SLIT, 0]), 1]); inn = (v[:, 0] > V[SLIT, 0].min()) & (v[:, 0] < V[SLIT, 0].max()); dy = np.where(inn, v[:, 1] - s(np.clip(v[:, 0], V[SLIT, 0].min(), V[SLIT, 0].max())), 9); half = V[SLIT, 0].max() - MID; v[:, 2] -= .0014 * np.exp(-(dy / .0013) ** 2) * step(half, half * .8, np.abs(v[:, 0] - MID))      # 입술 사이
    vol = np.cross(v[F[:, 1]] - v[F[:, 0]], v[F[:, 2]] - v[F[:, 0]])
    if vol[:, 2].sum() < 0: F = F[:, ::-1]; vol = -vol
    nn = np.zeros_like(v); [np.add.at(nn, F[:, j], vol) for j in range(3)]; nn /= np.linalg.norm(nn, axis=1)[:, None]; o = V[OVAL]; o = np.concatenate([o + (np.roll(o, -1, 0) - o) * t for t in np.linspace(0, 1, 9)[:-1]]); e, _ = cKDTree(o).query(v)
    np.savez("out/face.npz", v=v, f=F, n=nn, edge=e, marks=V, eyes=np.array(eyes)); print("얼굴 면", len(F), "너비", np.ptp(v[:, 0]).round(3), "높이", v[:, 1].min().round(3), v[:, 1].max().round(3), "앞", v[:, 2].max().round(4), "중심 픽셀", round(MIDPX, 1), "배율", round(SC, 4)); return v, F


Q = 2.4; BOX = (690, 170, 1380, 980)          # 얼굴 그림: 전신 그림(2048x3240)의 이 네모를 Q배로 편다


def picture():
    """기준점이 대칭 자리에 오게 큰 그림을 옮긴 뒤, 한쪽 반을 거울처럼 옮긴다. 넓은 밝기는 양쪽 평균을 쓴다."""
    im = np.asarray(Image.open(FACE).convert("RGB"), np.float32); x0, y0, x1, y1 = BOX; back = lambda p: ((p - TR) @ RO) / SC
    far = np.array([(x, y) for x in (x0, x1) for y in np.linspace(y0, y1, 9)] + [(x, y) for x in np.linspace(x0, x1, 9) for y in (y0, y0 + 80, y1 - 160, y1)]); a = np.concatenate([SYM[:, :2], far]); b = np.concatenate([BIG[:, :2] - back(SYM[:, :2]), np.zeros_like(far)]); a, i = np.unique(a.round(2), axis=0, return_index=True); g = RBFInterpolator(a, b[i], kernel="thin_plate_spline", smoothing=1.)
    H_, W_ = int((y1 - y0) * Q), int((x1 - x0) * Q); gx, gy = np.meshgrid(np.arange(0, W_ + 12, 12), np.arange(0, H_ + 12, 12)); p = np.stack([gx.ravel() / Q + x0, gy.ravel() / Q + y0], 1); src = (back(p) + g(p)).reshape(gx.shape + (2,)); yy, xx = np.mgrid[0:H_, 0:W_].astype(np.float32); sx, sy = (nd.map_coordinates(src[..., j], [yy / 12, xx / 12], order=1) for j in (0, 1)); c = np.stack([nd.map_coordinates(im[..., j], [sy, sx], order=3, mode="nearest") for j in range(3)], -1).clip(0, 255) / 255
    lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4); srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055); c = lin(c); mid = (X4 - x0) * Q; t = 2 * mid - np.arange(W_); flip = lambda q: np.stack([nd.map_coordinates(q[..., j], np.meshgrid(np.arange(H_), t.clip(0, W_ - 1), indexing="ij"), order=1) for j in range(3)], -1); fc = flip(c); L = np.array([.3, .6, .1])
    grey = np.abs(c - np.median(c[:40, :40], (0, 1))).max(-1); low = lambda v: nd.gaussian_filter(v, 26 * Q); one, two = low(c @ L), low((c @ L + fc @ L) / 2); soft = step(mid - 5 * Q, mid + 5 * Q, np.arange(W_))[None, :, None]; half = c * (1 - soft) + fc * soft; hl = one[..., None] * (1 - soft) + nd.map_coordinates(one, np.meshgrid(np.arange(H_), t.clip(0, W_ - 1), indexing="ij"), order=1)[..., None] * soft; half *= np.clip(two[..., None] / np.maximum(hl, 1e-4), .7, 1.5)
    np.savez("out/headpic.npz", c=half.astype(np.float16), box=np.array(BOX), q=Q); Image.fromarray((srgb(half.clip(0, 1)) * 255).astype(np.uint8)).save("../pv/symface.png"); print("얼굴 그림", half.shape)


if __name__ == "__main__": import time; t = time.time(); build(); picture(); print(round(time.time() - t, 1), "초")
