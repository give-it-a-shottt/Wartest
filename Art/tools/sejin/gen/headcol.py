"""headcol.py : 머리의 색. 앞은 대칭으로 편 큰 얼굴 그림, 옆과 뒤는 전신 그림에서 가져온다.
얼굴과 귀는 한쪽 반(그의 왼쪽)의 색을 양쪽에 똑같이 쓰고, 뒷머리만 제 쪽 그림을 쓴다."""
from align import *; import paint; from newface import MID, K, F4, step
TURN, SHIFT = dict(FR=-14, BR=10, BL=-8, FL=14), dict(FR=-6, BR=-36, BL=54, FL=24); LUM = np.array([.3, .6, .1], np.float32); RAW = paint.picture


def fringe(name):
    """배경이 머리카락 가장자리에 묻은 밝은 회색 자국을 뺀다."""
    c, a = RAW(name); lum = c @ LUM; row = FLOOR + (np.arange(paint.H4) - paint.F4) / paint.K4; high = (row < 330)[:, None]; odd = high & (a > .1) & (lum > .055) & (c[..., 0] < 1.22 * c[..., 1]); edge = nd.distance_transform_edt(a > .5) < 26; return np.where(nd.binary_dilation(odd & edge, iterations=5) & edge, 0., 1.).astype(np.float32)


def front(p, n, cloud, eps=.012):
    """큰 얼굴 그림을 앞에서 비춘다. 기준점으로 만든 얼굴 면이라 자리를 더 맞출 필요가 없다."""
    pic = np.load("out/headpic.npz"); c = pic["c"].astype(np.float32); q = float(pic["q"]); x0, y0 = pic["box"][:2]; bg = np.median(c[:40, :40], (0, 1)); far = np.abs(c / bg - 1).max(-1) > .22; far = nd.binary_fill_holes(nd.binary_opening(far, iterations=3)); inside = nd.distance_transform_edt(far); a = step(5, 14, inside)
    z = depth(cloud, 0, (0, 0), 2); z = np.maximum(z, nd.grey_closing(z, 3)); zi = nd.minimum_filter(z, 3); x, y, d = to_px(p, 0); xi, yi = (np.clip((v / 2).astype(int), 0, m - 1) for v, m in ((x, W // 2), (y, H // 2))); vis = np.clip(1 - (zi[yi, xi] - d - eps) / .006, 0, 1); X, Y = (1024 - p[:, 0] / PX * K - x0) * q, (F4 - p[:, 1] / PX * K - y0) * q
    ok = (X > 2) & (X < c.shape[1] - 3) & (Y > 2) & (Y < (980 - y0 - 60) * q); return paint.bilinear(c, X, Y), np.clip((n[:, 2] - .16) / .84, 0, 1) ** 2.2 * vis * ok * paint.bilinear(a.astype(np.float32), X, Y)


def views(p, n, cloud, names, eps=.006):
    paint.picture, paint.STILL, paint.TURN, paint.SHIFT = RAW, set(), TURN, SHIFT; out = {}
    for v in names: paint.ERASE = {v: fringe(v)}; c, w, _ = paint.project(p, n, cloud, [v], None, eps=eps); out[v] = c, w
    paint.ERASE = {}; return out


def strands(p):
    """가마에서 퍼져 나가는 짧은 머리의 결: 결을 따라서는 길게, 가로질러서는 잘게 변하는 잡음 (-1~1)"""
    d = p - np.array([MID, 1.660, .005], np.float32); d /= np.linalg.norm(d, axis=1)[:, None]; a = np.array([.10, .80, -.59]); a /= np.linalg.norm(a); u = np.cross(a, [0, 0, 1.]); u /= np.linalg.norm(u); v = np.cross(a, u); th = np.arccos(np.clip(d @ a, -1, 1)); ph = np.arctan2(d @ v, d @ u); r = np.random.default_rng(7); out = 0
    for k, m, amp in ((560, 7, .5), (240, 5, .35), (90, 4, .25)): g = r.standard_normal((k, 4 * m)).astype(np.float32); g = np.concatenate([g, g[:1]], 0); out = out + amp * nd.map_coordinates(g, [(ph + np.pi) / (2 * np.pi) * k, np.clip(th * m + .3 * np.sin(ph * 9), 0, 4 * m - 1)], order=1)
    return np.clip(out, -1.6, 1.6).astype(np.float32)


def colour(p, n, cloud):
    p, n = p.astype(np.float32), n.astype(np.float32); m = p.copy(); mn = n.copy(); right = m[:, 0] > MID; m[right, 0] = 2 * MID - m[right, 0]; mn[right, 0] *= -1; back = step(-.020, -.050, p[:, 2]) * step(1.55, 1.60, p[:, 1])             # 뒷머리는 제 쪽 그림
    cf, wf = front(m, mn, cloud); A = views(m, mn, cloud, ("L", "FL", "BL", "B", "F")); D = views(p, n, cloud, ("R", "BR", "B", "BL", "L")); y, z = p[:, 1], p[:, 2]; skin = lambda c: (c[:, 0] > 1.32 * c[:, 1]) & (c @ LUM > .05); chin = step(1.545, 1.575, y + .35 * (z - .06))         # 턱 아래는 옷깃이 맞는 전신 그림
    num, den = cf * (wf * chin)[:, None], wf * chin; got = {}
    for v, (c, w) in A.items():
        both = skin(c) & skin(cf) & (wf > .10) & (w > .10) & (y > 1.56) & (y < 1.70); gain = np.clip(np.median(cf[both], 0) / np.median(c[both], 0), .6, 1.6) if both.sum() > 200 else np.ones(3); got[v] = gain; print(v, "살색 맞춤", np.round(gain, 2), int(both.sum())); s = step(1.15, 1.45, c[:, 0] / np.maximum(c[:, 1], 1e-3)) * step(.03, .08, c @ LUM); c = c * (1 + (gain - 1) * s[:, None])
        k = dict(L=.8, FL=.10, BL=.35, B=1., F=1.)[v]; w = w * k * (1 - .97 * chin * np.clip(wf / .06, 0, 1)) * (1 - chin if v == "F" else 1) * (1 - back); num += c * w[:, None]; den += w
    for v, (c, w) in D.items(): w = w * dict(R=.8, L=.8, BR=.6, BL=.6, B=1.)[v] * back; num += c * w[:, None]; den += w
    col = num / np.maximum(den, 1e-6)[:, None]; hairy = (col @ LUM < .10) & (col[:, 0] < 1.5 * col[:, 1]) & (den > .15) & (y > 1.72); base = np.median(col[hairy], 0) if hairy.sum() > 99 else np.array([.016, .015, .015]); top = step(1.742, 1.755, y); t = top * (1 - step(.03, .16, den)); s = strands(p)          # 정수리는 그림이 못 본 자리라 머릿결을 그려 넣는다
    print("머리카락 색", base.round(4), "정수리에 그린 칸", int((t > .5).sum())); col = col * (1 - t[:, None]) + base * np.exp(.42 * s)[:, None] * t[:, None]; return col, np.maximum(den, top * .5)


if __name__ == "__main__":
    import time; from look import shot; t = time.time(); d = np.load("out/headonly.npz"); v, f = d["v"], d["f"]; nn = np.zeros_like(v); q = v[f]; k_ = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); [np.add.at(nn, f[:, j], k_) for j in range(3)]; nn /= np.maximum(np.linalg.norm(nn, axis=1), 1e-15)[:, None]; i, pt = scatter(v, f, 9); nr = nn[f[i]].mean(1); col, w = colour(pt, nr, pt); col = np.where(w[:, None] > .01, col, (1, 0, 1)); np.savez("out/headcol.npz", p=pt.astype(np.float32), n=nr.astype(np.float32), c=col.astype(np.float32), w=w)
    im = [shot(pt, col, nr, y, .5, (610, 160, 940, 520), light=False) for y in (0, 40, 75, 90, 180, 320)]; Image.fromarray(np.concatenate(im, 1)).resize((1980, 360)).save("../pv/headcol.png"); print("머리 색", round(time.time() - t, 1), "못 칠한 곳", round(float((w < .01).mean()), 3))
