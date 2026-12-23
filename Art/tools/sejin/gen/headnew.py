"""headnew.py : 머리를 좌우 대칭으로 만들고, 얼굴은 newface.py의 면으로 바꾼다. 앞머리가 이마를 덮은 자리는 큰 얼굴 그림의 짧은 머리에 맞춰 다시 빚는다."""
from newface import *; from skimage.restoration import inpaint_biharmonic
HALF = -1                                                                                # 거울로 옮길 쪽: +1이면 그의 오른쪽 반(+x), -1이면 왼쪽 반. 왼쪽 귀가 더 온전하다
LIFT = .0066                                                                             # 앞머리의 두께(m)
row2y = lambda r: (FLOOR - np.asarray(r, float)) * PX


class Ball:
    """가운데 C에서 잰 거리 그림. 표면을 (좌우 각도 T, 위아래 각도 F)로 펴서 고친 뒤 다시 덩어리에 넣는다. yaw=180이면 뒤쪽을 본다."""
    ST = .8

    def __init__(self, K_, o, h, C, yaw=0, tl=100, fl=(-16, 84)):
        self.C, self.o, self.h, self.yaw, self.tl, self.fl = np.array(C), o, h, yaw, tl, fl; self.T, self.F = np.meshgrid(np.arange(-tl, tl + .1, self.ST), np.arange(fl[0], fl[1] + .1, self.ST), indexing="ij"); t, p = np.radians(self.T + yaw), np.radians(self.F); self.D = np.stack([np.sin(t) * np.cos(p), np.sin(p), np.cos(t) * np.cos(p)], -1)
        r = np.arange(.165, .045, -.0009); val = np.stack([nd.map_coordinates(K_, ((self.C + self.D * q - o) / h).reshape(-1, 3).T, order=1, mode="nearest").reshape(self.T.shape) for q in r], -1); hit = np.argmax(val < 0, -1); near = np.take_along_axis(val, np.maximum(hit - 1, 0)[..., None], -1)[..., 0]; at = np.take_along_axis(val, hit[..., None], -1)[..., 0]; self.R = r[hit] + .0009 * np.clip(-at / np.maximum(near - at, 1e-6), 0, 1)

    def fill(self, known):
        un = ~np.isfinite(known); return nd.gaussian_filter(inpaint_biharmonic(np.where(un, 0, known) / .2, un) * .2, 1.2)

    def put(self, K_, X, Y, Z, R, w):
        q = np.stack([X - self.C[0], Y - self.C[1], Z - self.C[2]], -1); rr = np.linalg.norm(q, axis=-1); tt = (np.degrees(np.arctan2(q[..., 0], q[..., 2])) - self.yaw + 180) % 360 - 180; pp = np.degrees(np.arcsin(np.clip(q[..., 1] / np.maximum(rr, 1e-6), -1, 1))); sel = (np.abs(tt) < self.tl - 2) & (pp > self.fl[0] + 2) & (pp < self.fl[1] - 2) & (rr > .04) & (rr < .16); co = np.stack([(tt[sel] + self.tl) / self.ST, (pp[sel] - self.fl[0]) / self.ST])
        g0, g1 = np.gradient(R, np.radians(self.ST)); tilt = 1 / np.sqrt(1 + (g0 / np.maximum(R * np.cos(np.radians(self.F)), 1e-3)) ** 2 + (g1 / R) ** 2); new = (rr[sel] - nd.map_coordinates(R, co, order=1)) * nd.map_coordinates(tilt, co, order=1); k = nd.map_coordinates(w, co, order=1); K_[sel] = K_[sel] * (1 - k) + np.clip(new, -.03, .03) * k


def mouth(K_, X, Y, Z, f):
    """입술 뒤에 남은 빈 입안을 살로 메운다: 얼굴 면에서 1.2mm 뒤부터는 속이 꽉 찬 덩어리다. 안 메우면 빈 곳이 입술 선으로 새어 나와 틈이 보인다."""
    from scipy.interpolate import LinearNDInterpolator
    v = f["v"]; y0 = f["marks"][[13, 14], 1].mean(); k = (np.abs(v[:, 0] - MID) < .046) & (np.abs(v[:, 1] - y0) < .032); x, y = X[:, 0, 0], Y[0, :, 0]; i, j = np.abs(x - MID) < .037, np.abs(y - y0) < .021; front = LinearNDInterpolator(v[k, :2], v[k, 2])(*np.meshgrid(x[i], y[j], indexing="ij")); at = np.ix_(i, j, np.arange(Z.shape[2])); z = Z[0, 0]; block = np.where(z > .045, z - front[..., None] + .0012, 9.); old = K_[at]; new = np.where(np.isfinite(block), np.minimum(old, np.maximum(block, -.010)), old).astype(np.float32); K_[at] = new; print("메운 입안 칸", int(((old > 0) & (new <= 0)).sum())); return K_


def rebuild(d, ax, h, BIG):
    s = [slice(int(np.searchsorted(a, lo)), int(np.searchsorted(a, hi))) for a, lo, hi in zip(ax, (MID - .135, 1.430, -.170), (MID + .135, 1.829, .185))]; q = d[tuple(s)]; x = ax[0][s[0]]; src = (MID + HALF * np.abs(x - MID) - x[0]) / h; i = np.clip(np.floor(src).astype(int), 0, len(x) - 2); t = np.clip(src - i, 0, 1)[:, None, None].astype(np.float32); K_ = q[i] * (1 - t) + q[i + 1] * t
    c = int(round((MID - x[0]) / h)); m = slice(c - 12, c + 13); g = np.exp(-(np.arange(-12, 13) / 4.) ** 2)[:, None, None].astype(np.float32); K_[m] = K_[m] * (1 - g) + nd.gaussian_filter1d(K_, 1.8, axis=0)[m] * g                 # 거울선에 남는 골을 편다
    X, Y, Z = np.meshgrid(*[a[i_].astype(np.float32) for a, i_ in zip(ax, s)], indexing="ij"); np.savez("out/headtwin.npz", d=K_, o=np.array([X[0, 0, 0], Y[0, 0, 0], Z[0, 0, 0]]), h=h)
    f = np.load("out/face.npz"); v, n, edge = f["v"], f["n"], f["edge"]
    # 살갗은 매끈하게: 턱과 목의 잔 요철을 뭉갠다. 귀와 머리카락은 그대로 둔다
    skin = step(1.625, 1.600, Y) * step(-.030, -.005, Z) * step(.080, .070, np.abs(X - MID)); K_ = K_ * (1 - skin) + nd.gaussian_filter(K_, 3.2) * skin; nape = step(1.500, 1.520, Y) * step(1.585, 1.560, Y) * step(-.03, -.05, Z) * step(.060, .040, np.abs(X - MID)); K_ = (K_ * (1 - nape) + nd.gaussian_filter(K_, 4.5) * nape).astype(np.float32)
    o = np.array([X[0, 0, 0], Y[0, 0, 0], Z[0, 0, 0]])
    # 뒷목: 옷깃에 눌린 듯 튀어나온 네모난 자국을 둘레의 면으로 덮는다
    n_ = Ball(K_, o, h, (MID, 1.590, .035), 180, 50, (-24, 24)); hole = (np.abs(n_.T) < 18) & (n_.F > -10) & (n_.F < 11); n_.put(K_, X, Y, Z, n_.fill(np.where(hole, np.nan, n_.R)), np.clip(nd.gaussian_filter(hole.astype(float), 2.) * 1.6 - .1, 0, 1))
    # 앞머리: 이마 위 띠를 비우고, 아래의 얼굴 면과 둘레의 머리통을 매끈하게 이은 다음, 그림의 머리카락 자리에 짧은 머리의 두께를 얹는다
    B = Ball(K_, o, h, (MID, 1.660, .005)); T, F, RK = B.T, B.F, B.R; u = v[edge > .005] - B.C; ru = np.linalg.norm(u, axis=1); ti, pi_ = np.degrees(np.arctan2(u[:, 0], u[:, 2])), np.degrees(np.arcsin(u[:, 1] / ru)); ok = (pi_ > -15) & (np.abs(ti) < 99); acc, cnt = np.zeros(T.shape), np.zeros(T.shape); ij = (np.round((ti[ok] + 100) / .8).astype(int), np.round((pi_[ok] + 16) / .8).astype(int)); np.add.at(acc, ij, ru[ok]); np.add.at(cnt, ij, 1); cg = nd.gaussian_filter(cnt, 1.); RF = np.where(cg > .05, nd.gaussian_filter(acc, 1.) / np.maximum(cg, 1e-9), np.nan)
    pic = np.load("out/headpic.npz"); x0, y0, _, _ = pic["box"]; q_ = float(pic["q"]); page = lambda row: int((row * K + F4 - 2372 * K - y0) * q_); lum = nd.gaussian_filter(pic["c"].astype(np.float32) @ np.array([.3, .6, .1], np.float32), 4); lab, _ = nd.label(lum < .075); top = lab[page(195):page(225), lum.shape[1] // 2]; hairpic = nd.binary_closing(lab == np.bincount(top[top > 0]).argmax(), iterations=12); hairpic = nd.gaussian_filter(hairpic.astype(np.float32), 8)
    def hair(P): px = (1024 - P[..., 0] / PX * K - x0) * q_; py = (F4 - P[..., 1] / PX * K - y0) * q_; return nd.map_coordinates(hairpic, [np.clip(py, 0, len(hairpic) - 1), np.clip(px, 0, hairpic.shape[1] - 1)], order=1)
    thick = LIFT * step(68, 40, np.abs(T)); lift = lambda R: thick * nd.gaussian_filter(np.maximum(step(44, 50, F), hair(B.C + B.D * R[..., None])), .8); hole = (np.abs(T) < 72) & (F > 5) & (F < 54 - .12 * np.maximum(np.abs(T) - 30, 0)); skull = B.fill(np.where(np.isfinite(RF), RF, np.where(hole, np.nan, RK - thick * step(44, 50, F)))); R = skull + lift(skull); w = np.clip(nd.gaussian_filter(hole.astype(float), 2.) * 1.6 - .3, 0, 1); gap = np.where(w > .6, RK - R, 0); print("앞머리를 깎은 깊이 mm", (gap.max() * 1000).round(1), "덧붙인 깊이", (gap.min() * 1000).round(1)); B.put(K_, X, Y, Z, R, w)
    # 얼굴: 얼굴 면에서 잰 거리. 둘레에서는 머리와 부드럽게 섞는다
    near = (Z > .0) & (Y < 1.735) & (Y > 1.500) & (np.abs(K_) < .05); P = np.stack([X[near], Y[near], Z[near]], 1); dist, i = cKDTree(v).query(P, k=4, workers=-1); w = 1 / (dist + 2e-4) ** 2; w /= w.sum(1, keepdims=True); sd = (np.einsum("ij,ijk,ijk->i", w, P[:, None] - v[i], n[i])).astype(np.float32); e = (w * edge[i]).sum(1); out = np.sqrt(np.maximum(dist[:, 0] ** 2 - sd ** 2, 0)); sd = np.where(np.abs(sd) > .014, np.sign(sd) * .014, sd)
    gx, gy = ((P[:, a] - v[:, a].min()) / .002 for a in (0, 1)); size = tuple(np.ceil(np.ptp(v[:, :2], axis=0) / .002).astype(int) + 2); zf = np.full(size, -9.); c = (v[f["f"]].mean(1) + 0); [np.maximum.at(zf, (np.round((q[:, 0] - v[:, 0].min()) / .002).astype(int), np.round((q[:, 1] - v[:, 1].min()) / .002).astype(int)), q[:, 2]) for q in (v, c)]; zf = nd.grey_closing(zf, 3); a, b = np.round(gx).astype(int), np.round(gy).astype(int); on = (a >= 0) & (b >= 0) & (a < size[0]) & (b < size[1]); t_ = np.full(len(P), -9.); t_[on] = zf[a[on], b[on]] - P[on, 2]
    deep = (dist[:, 0] > .005) & (e > .008) & (t_ > .005) & ((t_ < .035) | (K_[near] < -.005)); sd = np.where(deep, -np.minimum(dist[:, 0], .014), sd).astype(np.float32)                                                  # 얼굴 면 뒤쪽은 항상 살 속이다
    k = step(.002, .017, e - .8 * out); full = K_[near] * (1 - k) + sd * k; full = np.where((dist[:, 0] > .030) & (e > .012), np.where(sd > 0, np.maximum(full, .006), full), full); K_[near] = full; K_ = mouth(K_, X, Y, Z, f)
    air, m = nd.label(K_ >= 0); big = np.bincount(air.ravel())[1:].argmax() + 1; hollow = (air > 0) & (air != big); print("머리 속 빈 곳", m - 1, int(hollow.sum())); K_[hollow] = -np.maximum(K_[hollow], h)          # 얼굴 면 뒤에 생긴 빈 주머니를 메운다
    d = d.copy(); d[tuple(s)] = np.clip(K_, -BIG, BIG).astype(np.float32); return d
