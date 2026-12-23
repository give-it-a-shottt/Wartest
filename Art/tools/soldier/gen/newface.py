"""newface.py : 원화에서 찾은 얼굴 기준점 468개로 좌우 대칭인 얼굴 면을 세우고, 얼굴 그림도 같은 대칭으로 편다 → out/face.npz, rgba4/F_head.png"""
from fig import *; from scipy.interpolate import RBFInterpolator, PchipInterpolator, CubicSpline; from scipy.sparse import coo_matrix, identity; from scipy.sparse.linalg import splu; from scipy.spatial import cKDTree
K = 4 / 3; F4 = 3160; MIDPX = 770.; X4 = 1024 + (MIDPX - 768) * K; MID = -(MIDPX - W / 2) * PX
EYES = ([33, 7, 163, 144, 145, 153, 154, 155, 133, 173, 157, 158, 159, 160, 161, 246], [263, 249, 390, 373, 374, 380, 381, 382, 362, 398, 384, 385, 386, 387, 388, 466])
OVAL = [10, 338, 297, 332, 284, 251, 389, 356, 454, 323, 361, 288, 397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136, 172, 58, 132, 93, 234, 127, 162, 21, 54, 103, 67, 109]
SLIT = [78, 191, 80, 81, 82, 13, 312, 311, 310, 415, 308]
step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))


def topology():
    v, f = [], []
    for l in open("../faceenv_dl/canonical_face_model.obj"):
        q = l.split()
        if q and q[0] == "v": v.append([float(a) for a in q[1:4]])
        if q and q[0] == "f": f.append([int(a.split("/")[0]) - 1 for a in q[1:4]])
    v, f = np.array(v), np.array(f); d, m = cKDTree(v).query(v * [-1, 1, 1]); assert (m[m] == np.arange(len(v))).all(), d.max(); return v, f, m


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


def build():
    canon, f, mir = topology(); P = np.load("out/marks.npz")["F"]; q = P[:468].copy(); S_ = (q + (q[mir] * [-1, 1, 1] + [2 * X4, 0, 0])) / 2                       # 양쪽 평균을 낸 대칭 기준점
    y = F4 - S_[:, 1]; X = -(S_[:, 0] - 1024) / K * PX; Yv = y / K * PX; Zv = -S_[:, 2] / K * PX; row = 2372 - y / K
    off = PchipInterpolator([250, 345, 424, 443, 475, 490, 520], [.1100, .1105, .1100, .1137, .1138, .1090, .1080])(row); nose = np.exp(-(((X - MID) / .012) ** 2 + ((row - 388) * PX / .014) ** 2)); Zv = Zv + off - .0040 * nose
    V = np.stack([X, Yv, Zv], 1); n0 = len(V); M = identity(n0, format="csr"); F = f; n = n0
    for _ in range(3): A, F = loop(F, n); M = A @ M; n = A.shape[0]
    c = V.copy()
    for _ in range(6): c += .8 * (V - (M[:n0] @ c))                                      # 나눈 뒤에도 기준점을 지나가게
    v = M @ c; ring = lambda ids: V[ids]
    from matplotlib.path import Path
    eyes = []
    for ids in EYES:                                                                     # 눈알: 눈꺼풀 안쪽을 둥근 면으로
        r = ring(ids); inside = Path(r[:, :2]).contains_points(v[:, :2]); cx, cy = r[:, 0].mean(), r[:, 1].mean() + .0005; R = .0122; rim = r[:, 2].mean(); zc = rim + .0012 - R; rr = (v[:, 0] - cx) ** 2 + (v[:, 1] - cy) ** 2; s = zc + np.sqrt(np.maximum(R * R - rr, 1e-6)); k = inside & (rr < (.96 * R) ** 2); dist, _ = cKDTree(np.concatenate([r + (np.roll(r, -1, 0) - r) * t for t in np.linspace(0, 1, 9)[:-1]])[:, :2]).query(v[:, :2]); t = step(0, .0012, dist) * k; v[:, 2] += t * (np.minimum(s, rim + .0016) - .0006 - v[:, 2]); eyes.append((cx, cy, zc))
        lid = np.exp(-((dist - .0010) / .0011) ** 2) * ~inside * (v[:, 1] > cy - .001); v[:, 2] += .0009 * lid                    # 윗눈꺼풀 두께
    s = CubicSpline(np.sort(V[SLIT, 0]), V[SLIT][np.argsort(V[SLIT, 0]), 1]); inn = (v[:, 0] > V[SLIT, 0].min()) & (v[:, 0] < V[SLIT, 0].max()); dy = np.where(inn, v[:, 1] - s(np.clip(v[:, 0], V[SLIT, 0].min(), V[SLIT, 0].max())), 9); half = V[SLIT, 0].max() - MID; v[:, 2] -= .0014 * np.exp(-(dy / .0013) ** 2) * step(half, half * .8, np.abs(v[:, 0] - MID))      # 입술 사이
    vol = np.cross(v[F[:, 1]] - v[F[:, 0]], v[F[:, 2]] - v[F[:, 0]])
    if vol[:, 2].sum() < 0: F = F[:, ::-1]; vol = -vol
    nn = np.zeros_like(v); [np.add.at(nn, F[:, j], vol) for j in range(3)]; nn /= np.linalg.norm(nn, axis=1)[:, None]; o = V[OVAL]; o = np.concatenate([o + (np.roll(o, -1, 0) - o) * t for t in np.linspace(0, 1, 9)[:-1]]); e, _ = cKDTree(o).query(v)
    np.savez("out/face.npz", v=v, f=F, n=nn, edge=e, marks=V, eyes=np.array(eyes)); print("얼굴 면", len(F), "너비", np.ptp(v[:, 0]).round(3), "높이", v[:, 1].min().round(3), v[:, 1].max().round(3), "앞", v[:, 2].max().round(4)); return S_


def picture(S_):
    """기준점이 대칭 자리에 오게 앞모습을 옮긴 뒤, 병사의 오른쪽 반을 거울처럼 옮긴다. 넓은 밝기는 양쪽 평균을 쓴다."""
    P = np.load("out/marks.npz")["F"][:468, :2]; im = np.asarray(Image.open("../rgba4/F.png").convert("RGBA"), np.float32); y0, y1 = 1500 * 0 + int(F4 + (100 - 2372) * K), int(F4 + (600 - 2372) * K); far = np.array([(x, y) for x in (700, 860, 1190, 1350) for y in np.linspace(y0, y1, 9)] + [(x, y) for x in np.linspace(700, 1350, 9) for y in (y0, y0 + 90, F4 + (262 - 2372) * K, F4 + (520 - 2372) * K, y1)]); a = np.concatenate([S_[:, :2], far]); b = np.concatenate([P - S_[:, :2], np.zeros_like(far)]); a, i = np.unique(a.round(2), axis=0, return_index=True); g = RBFInterpolator(a, b[i], kernel="thin_plate_spline", smoothing=1.)
    x0, x1 = 680, 1370; gx, gy = np.meshgrid(np.arange(x0, x1, 6), np.arange(y0, y1, 6)); d = g(np.stack([gx.ravel(), gy.ravel()], 1).astype(float)).reshape(gx.shape + (2,)); H_, W_ = y1 - y0, x1 - x0; yy, xx = np.mgrid[0:H_, 0:W_].astype(np.float32); dx, dy = (nd.map_coordinates(d[..., j], [yy / 6, xx / 6], order=1, mode="nearest") for j in (0, 1)); out = im.copy(); w = np.stack([nd.map_coordinates(im[..., j], [yy + y0 + dy, xx + x0 + dx], order=3, mode="nearest") for j in range(4)], -1).clip(0, 255); out[y0:y1, x0:x1] = w
    lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4); srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
    r = out[y0:y1]; al = r[..., 3] / 255; c = lin(r[..., :3] / 255); xs = np.arange(c.shape[1]); t = 2 * X4 - xs; flip = lambda q: np.stack([nd.map_coordinates(q[..., j], np.meshgrid(np.arange(q.shape[0]), t.clip(0, q.shape[1] - 1), indexing="ij"), order=1) for j in range(q.shape[2])], -1); fc, fa = flip(c), flip(al[..., None])[..., 0]; low = lambda v, m: nd.gaussian_filter(v * m, 26) / np.maximum(nd.gaussian_filter(m, 26), 1e-3); L = np.array([.3, .6, .1])
    k = xs < X4; soft = step(X4 - 5, X4 + 5, xs)[None, :, None]; half = c * (1 - soft) + fc * soft; ha = al * (1 - soft[..., 0]) + fa * soft[..., 0]; one, two = low(half @ L, ha), (low(c @ L, al) + low(fc @ L, fa)) / 2; half *= np.clip(two / np.maximum(one, 1e-4), .75, 1.6)[..., None]; out[y0:y1, :, :3] = srgb(half.clip(0, 1)) * 255; out[y0:y1, :, 3] = ha * 255
    Image.fromarray(out.clip(0, 255).astype(np.uint8)).save("../rgba4/F_head.png"); b = Image.new("RGBA", (W_, H_), (150, 155, 160, 255)); b.alpha_composite(Image.fromarray(out[y0:y1, x0:x1].clip(0, 255).astype(np.uint8))); b.convert("RGB").save("../pv/symface.png")


if __name__ == "__main__": import time; t = time.time(); picture(build()); print(round(time.time() - t, 1), "초")
