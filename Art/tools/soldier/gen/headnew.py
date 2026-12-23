"""AI가 만든 머리에서 투구만 남기고, 얼굴은 newface.py의 면으로, 귀와 턱끈은 새로 만들어 바꾼다. 좌우 대칭."""
from newface import *
zpx = lambda x: (np.asarray(x, float) - 768) * PX; ypx = lambda y: (FLOOR - np.asarray(y, float)) * PX          # 옆모습(병사의 오른쪽) 픽셀 → z, y
RIM = PchipInterpolator(zpx([640, 690, 740, 780, 810, 840, 860, 880, 900, 920, 945, 985]), ypx([389, 372, 363, 360.5, 354, 343, 331, 318.5, 310, 304, 300, 312]))      # 투구 아래 테두리의 높이
STRAP = np.array([(818, 335), (822, 350), (828, 370), (836, 393), (845, 420), (853, 442), (861, 463), (867, 481)]); WIDE = .0155; THICK = .0022


def ellipsoid(p, c, r, R=np.eye(3)): q = (p - c) @ R / r; k = np.linalg.norm(q, axis=-1); return k * (k - 1) / np.maximum(np.linalg.norm(q / r, axis=-1), 1e-6)


def smin(a, b, k): t = np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - t) + a * t - k * t * (1 - t)


def ear(p):
    """귀: 바깥 테(귓바퀴)와 움푹한 속, 귓불. p는 병사의 오른쪽(+x) 좌표"""
    top, low = np.array([zpx(768), ypx(341)]), np.array([zpx(791), ypx(403)]); up = (top - low) / np.linalg.norm(top - low); fw = np.array([up[1], -up[0]]); c2 = (top + low) / 2; L = np.linalg.norm(top - low) / 2
    a = np.array([0, up[1], up[0]]); b = np.array([.42, fw[1] * .91, fw[0] * .91]); b = -b; b /= np.linalg.norm(b); a -= b * (a @ b); a /= np.linalg.norm(a); n = np.cross(a, b); n = n * np.sign(n[0]); R = np.stack([b, a, n], 1); c = np.array([MID + .0835, c2[1], c2[0] - .002]); q = (p - c) @ R          # b: 뒤쪽(바깥으로 벌어짐), a: 위쪽, n: 바깥쪽
    d = ellipsoid(q, np.array([.000, .003, 0]), np.array([.0175, L * .92, .0055])); d = smin(d, ellipsoid(q, np.array([-.008, -L * .78, -.0005]), np.array([.0085, .0100, .0045])), .006)
    t = np.linspace(-.35 * np.pi, 1.02 * np.pi, 26); pts = np.stack([.0158 * np.sin(t) * np.where(t > 0, 1, .9), .003 + L * .88 * np.cos(np.pi - t) * -1, np.full(t.size, .0028)], 1); pts[:, 0] = .0155 * np.sin(np.clip(t, 0, np.pi)) - .010 * np.clip(-t, 0, 2); pts[:, 1] = .003 + L * .88 * np.cos(t); pts[:, 2] = .0030 - .0020 * np.clip(-t, 0, 2)
    rim = np.full(p.shape[:-1], 9.)
    for u, w in zip(pts, pts[1:]): e = w - u; s = np.clip(((q - u) @ e) / (e @ e), 0, 1); rim = np.minimum(rim, np.linalg.norm(q - u - s[..., None] * e, axis=-1) - .0026)
    d = smin(d, rim, .0025); cut = ellipsoid(q, np.array([-.0015, .002, .0065]), np.array([.0100, .0175, .0085])); d = -smin(-d, cut, .003); trag = ellipsoid(q, np.array([-.0125, -.001, .0015]), np.array([.0045, .0070, .0042])); return smin(d, trag, .003)


def mouth(K_, X, Y, Z, f):
    """입술 뒤에 남은 빈 입안을 살로 메운다: 얼굴 면에서 1.2mm 뒤부터는 속이 꽉 찬 덩어리다. 안 메우면 빈 곳이 입술 선으로 새어 나와 틈이 보인다."""
    from scipy.interpolate import LinearNDInterpolator
    v = f["v"]; y0 = f["marks"][[13, 14], 1].mean(); k = (np.abs(v[:, 0] - MID) < .046) & (np.abs(v[:, 1] - y0) < .032); x, y = X[:, 0, 0], Y[0, :, 0]; i, j = np.abs(x - MID) < .037, np.abs(y - y0) < .021; front = LinearNDInterpolator(v[k, :2], v[k, 2])(*np.meshgrid(x[i], y[j], indexing="ij")); at = np.ix_(i, j, np.arange(Z.shape[2])); z = Z[0, 0]; block = np.where(z > .045, z - front[..., None] + .0012, 9.); old = K_[at]; new = np.where(np.isfinite(block), np.minimum(old, np.maximum(block, -.010)), old).astype(np.float32); K_[at] = new; print("메운 입안 칸", int(((old > 0) & (new <= 0)).sum())); return K_


def rebuild(d, ax, h, BIG):
    """d: 투구와 머리의 거리장(전체 칸). 목 아래는 그대로 둔다."""
    s = [slice(int(np.searchsorted(a, lo)), int(np.searchsorted(a, hi))) for a, lo, hi in zip(ax, (MID - .135, 1.470, -.125), (MID + .135, 1.735, .180))]; q = d[tuple(s)].copy(); X, Y, Z = np.meshgrid(*[a[i].astype(np.float32) for a, i in zip(ax, s)], indexing="ij"); x = np.abs(X - MID); rim = RIM(np.clip(Z, zpx(640), zpx(985))).astype(np.float32); W_ = q.shape
    egg = (x / .0905) ** 2 + ((Z - .028) / np.where(Z > .028, .099, .100)) ** 2; helmet = (Y > rim - .005) & (egg > 1.); top = Y > 1.700; H_ = np.where(helmet | top, q, BIG)
    E = lambda m: nd.distance_transform_edt(m) * h; body = np.pad((q < 0) & ~(helmet & ~top), ((0, 0), (12, 0), (0, 0)), mode="edge"); body = np.pad(body, ((0, 0), (0, 12), (0, 0)), mode="edge"); r = .013; core = E(~(E(body) > r)) < r; core = E(~core) - E(core)                                       # 얇게 튀어나온 귀와 끈을 깎아 낸다
    core = nd.gaussian_filter(core[:, 12:-12].astype(np.float32), (3.2, 3.2, 3.2)); hold = step(1.505, 1.486, Y - .10 * np.clip(.02 - Z, 0, .06)); core += .0065 * step(.040, .062, x) * step(-.050, -.030, Z) * step(.052, .030, Z) * step(1.565, 1.600, Y); K_ = core * (1 - hold) + np.where(helmet, BIG, q) * hold
    # 얼굴: 얼굴 면에서 잰 거리. 둘레에서는 머리와 부드럽게 섞는다
    f = np.load("out/face.npz"); v, n, edge = f["v"], f["n"], f["edge"]; near = (Z > .0) & (Y < 1.705) & (Y > 1.505) & (np.abs(np.where(np.abs(K_) < .05, K_, 9)) < .05); P = np.stack([X[near], Y[near], Z[near]], 1); dist, i = cKDTree(v).query(P, k=4, workers=-1); w = 1 / (dist + 2e-4) ** 2; w /= w.sum(1, keepdims=True); sd = (np.einsum("ij,ijk,ijk->i", w, P[:, None] - v[i], n[i])).astype(np.float32); e = (w * edge[i]).sum(1); out = np.sqrt(np.maximum(dist[:, 0] ** 2 - sd ** 2, 0)); sd = np.where(np.abs(sd) > .014, np.sign(sd) * .014, sd)
    k = step(.002, .017, e - .8 * out); full = K_[near] * (1 - k) + sd * k; full = np.where((dist[:, 0] > .030) & (Y[near] < rim[near]) & (e > .012), np.where(sd > 0, np.maximum(full, .006), full), full); K_[near] = full; K_ = mouth(K_, X, Y, Z, f)
    P = np.stack([X, Y, Z], -1); side = x > .055; pe = P[side].astype(np.float64); pe[:, 0] = MID + x[side]; a = np.full(W_, 9., np.float32); a[side] = ear(pe); np.savez('out/headonly.npz', d=np.clip(K_, -.03, .03).astype(np.float32), o=np.array([X[0, 0, 0], Y[0, 0, 0], Z[0, 0, 0]]), h=h); K_ = smin(K_, a, .003); H_ = np.where(Y < 1.7, np.maximum(H_, np.where(Y < rim + .010, .0090, .0055) - np.maximum(K_, -.02)), H_)
    new = np.minimum(np.clip(K_, -BIG, BIG), H_); new = np.where(Y > 1.715, q, new); new = (new + new[::-1]) / 2 if abs(ax[0][s[0]][0] + ax[0][s[0]][-1] - 2 * MID) < h * .6 else new; d = d.copy(); d[tuple(s)] = new.astype(np.float32); return d


def strap(count=30):
    """턱끈: 옆모습의 끈 자리를 지나는 비스듬한 평면으로 머리를 잘라, 그 둘레를 팽팽하게 감는 띠. 머리 겉면보다 늘 바깥에 있다."""
    q = np.load("out/headonly.npz"); d, o, h = q["d"], q["o"], float(q["h"]); K_ = lambda p: nd.map_coordinates(d, ((p - o) / h).T, order=1, mode="nearest"); grad = lambda p: (lambda g: g / np.maximum(np.linalg.norm(g, axis=1), 1e-9)[:, None])(np.stack([K_(p + e) - K_(p - e) for e in np.eye(3) * .003], 1))
    a, b = np.array([MID, ypx(335), zpx(818)]), np.array([MID, ypx(487), zpx(869)]); down = (b - a) / np.linalg.norm(b - a); out = np.array([1., 0, 0]); c = a + down * (1.605 - a[1]) / down[1]; ph = np.radians(np.linspace(0, 128, 200)); r = np.arange(0, .12, .0004); rays = np.cos(ph)[:, None] * down + np.sin(ph)[:, None] * out
    k = np.array([r[np.argmax(K_(c + v * r[:, None]) > .0006)] for v in rays]); p = (rays * k[:, None])[:, [0]] * [1, 0]; p[:, 1] = (rays @ down) * k                                                    # 평면 안의 (바깥, 아래) 좌표
    from scipy.spatial import ConvexHull; full = np.concatenate([p, p * [-1, 1]]); hull = full[ConvexHull(full).vertices]; hull = hull[np.argsort(np.arctan2(hull[:, 0], hull[:, 1]))]; hull = np.concatenate([hull[-1:], hull, hull[:1]]); ang = np.arctan2(hull[:, 0], hull[:, 1]); ang[0] -= 2 * np.pi; ang[-1] += 2 * np.pi      # 팽팽하게: 오목한 곳은 건너뛴다
    def at(t): j = np.clip(np.searchsorted(ang, t) - 1, 0, len(hull) - 2); u, w = hull[j], hull[j + 1] - hull[j]; e = np.stack([np.sin(t), np.cos(t)], 1); s = (u[:, 0] * w[:, 1] - u[:, 1] * w[:, 0]) / (e[:, 0] * w[:, 1] - e[:, 1] * w[:, 0]); return e * s[:, None]
    m = at(np.linspace(0, np.radians(126), 400)); m = nd.gaussian_filter1d(np.concatenate([m[:0:-1] * [-1, 1], m]), 9, axis=0)[399:]; L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(m, axis=0), axis=1))]; g = np.linspace(0, L[-1], count + 1); m = np.stack([np.interp(g, L, m[:, j]) for j in (0, 1)], 1); C = c + m[:, :1] * out + m[:, 1:] * down; keep = C[:, 1] < 1.662; C, g = C[keep], g[keep]
    T = np.gradient(C, axis=0); T[0] = [1, 0, 0]; T /= np.linalg.norm(T, axis=1)[:, None]; pn = np.cross(out, down); N_ = np.cross(T, pn); N_ *= np.sign((N_ * (C - c)).sum(1))[:, None]; tilt = grad(C + N_ * .001); B_ = np.cross(N_ + .6 * (tilt - N_), T); B_ -= T * (B_ * T).sum(1)[:, None]; B_ = nd.gaussian_filter1d(B_, 1.5, axis=0, mode="nearest"); B_[0] = [0, B_[0][1], B_[0][2]]; B_ /= np.linalg.norm(B_, axis=1)[:, None]; B_ *= np.sign((B_ @ np.array([0, 0, 1.])).sum()); N_ = np.cross(T, B_); N_ *= np.sign((N_ * (C - c)).sum(1))[:, None]
    lift = np.zeros(len(C))
    for w in np.linspace(-.5, .5, 7): lift = np.maximum(lift, .0006 - K_(C + B_ * w * WIDE))
    C = C + N_ * nd.gaussian_filter1d(nd.maximum_filter1d(lift, 3), 1, mode="nearest")[:, None]; sec = [(-.5, 0), (-.5, .72), (-.44, 1), (.44, 1), (.5, .72), (.5, 0)]; R = np.stack([C + B_ * a * WIDE + N_ * b * THICK for a, b in sec], 1)
    mir = (R * [-1, 1, 1] + [2 * MID, 0, 0])[:0:-1]; R = np.concatenate([mir, R]); s = np.concatenate([-g[:0:-1], g]); n, k = R.shape[:2]; v = R.reshape(-1, 3); f = [];
    for i in range(n - 1):
        for j in range(k): a_, b_ = i * k + j, i * k + (j + 1) % k; f += [(a_, b_, b_ + k), (a_, b_ + k, a_ + k)]
    for i, w in ((0, 1), (n - 1, -1)): f += [(i * k, i * k + j + 1, i * k + j)[::w] for j in range(1, k - 1)]
    f = np.array(f); t = v[f]; vol = np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])).sum(); f = f if vol > 0 else f[:, ::-1]; C2 = np.concatenate([(C * [-1, 1, 1] + [2 * MID, 0, 0])[:0:-1], C]); B2 = np.concatenate([(B_ * [-1, 1, 1])[:0:-1], B_]); np.savez("out/strap.npz", v=v, f=f, c=C2, b=B2, s=s); print("턱끈", len(f), "길이", round(float(np.ptp(s)), 3), "들린 높이 mm", (lift.max() * 1000).round(1)); return v, f
