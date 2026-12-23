"""uv.py <텍스처 크기> : 가벼운 모양의 UV를 편다(xatlas). 머리와 손은 더 촘촘하게."""
import sys, time, numpy as np, xatlas
t = time.time(); d = dict(np.load("out/low0.npz")); size = int(sys.argv[1]); v, f = d["v"].astype(np.float32), d["f"]; y = v[f].mean(1)[:, 1]; z = v[f].mean(1)[:, 2]; top = y - 1.522 - .36 * np.clip(-z - .005, 0, .08) > -.004; at = xatlas.Atlas(); src = []
for fs, vs, k in ((f[top], v, 2.2), (f[~top], v, 1.), (d["hfR"], d["hvR"].astype(np.float32), 1.3), (d["hfL"], d["hvL"].astype(np.float32), 1.3)):
    ids, inv = np.unique(fs, return_inverse=True); at.add_mesh((vs[ids] * k).copy(), inv.reshape(-1, 3).astype(np.uint32)); src.append((ids, fs))
c = xatlas.ChartOptions(); c.max_iterations = 4; c.normal_deviation_weight = 1.2; c.max_cost = 4.; c.normal_seam_weight = 1.; p = xatlas.PackOptions(); p.resolution = size; p.padding = 5; p.bilinear = True; p.create_image = False; p.bruteForce = False; at.generate(c, p); print("판", at.atlas_count, at.width, at.height, "조각", at.chart_count, "사용", [round(at.get_utilization(i), 3) for i in range(at.atlas_count)], round(time.time() - t, 1))
uv = []
for i in range(4): m, idx, q = at[i]; assert (src[i][0][m[idx]] == src[i][1]).all(); uv.append((q * np.array([at.width, at.height]) / max(at.width, at.height))[idx])
o = np.zeros((len(f), 3, 2), np.float32); o[top], o[~top] = uv[0], uv[1]; d.update(uv=o, huvR=uv[2].astype(np.float32), huvL=uv[3].astype(np.float32)); np.savez("out/low.npz", **d); ar = lambda t: np.abs((t[:, 1, 0] - t[:, 0, 0]) * (t[:, 2, 1] - t[:, 0, 1]) - (t[:, 1, 1] - t[:, 0, 1]) * (t[:, 2, 0] - t[:, 0, 0])).sum() / 2; print({k: round(float(ar(d[k])), 3) for k in ("uv", "huvR", "huvL")}, round(time.time() - t, 1))
