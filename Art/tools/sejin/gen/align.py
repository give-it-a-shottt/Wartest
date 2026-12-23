"""생성된 모양을 원화 크기와 자리에 맞춘다."""
from fig import *
def load(name, folder="out"):
    d = np.load(os.path.join(S, "gen", folder, name + ".npz")); v = d["v"].astype(np.float64); f = d["f"]; u = np.stack([-v[:, 0], v[:, 2], -v[:, 1]], 1); t = u[f]; vol = np.einsum("ij,ij->i", t[:, 0], np.cross(t[:, 1], t[:, 2])).sum(); return u, (f if vol > 0 else f[:, ::-1])        # 바깥을 향한 면: (b-a)x(c-a)가 바깥
def outline(p, yaw, k=4, shift=(0, 0)): z = depth(p, yaw, shift, k) > -5; return nd.binary_closing(z, iterations=1)
def target(name, k=4, rows=(0, H)): a = alpha(name)[::k, ::k][:H // k, :W // k].copy(); y = np.arange(a.shape[0]) * k; a[(y < rows[0]) | (y >= rows[1])] = 0; return a
def fit_view(p, name, rows=(0, H), span=(-16, -8, 0, 8, 16), k=6):
    """이 원화를 실제로 본 각도와 좌우 어긋남을 찾는다."""
    a = target(name, k, rows); best = (-1,)
    for d in span:
        z = outline(p, YAW[name] + d, k); y = np.arange(z.shape[0]) * k; z[(y < rows[0]) | (y >= rows[1])] = 0
        for s in range(-10, 11, 1): v = iou(np.roll(z, s, 1), a); best = max(best, (v, d, s * k))
    return best
if __name__ == "__main__":
    import sys, time; t0 = time.time(); u, f = load(sys.argv[1]); s = TALL / (u[:, 1].max() - u[:, 1].min()); u = u * s; u[:, 1] -= u[:, 1].min(); _, p = scatter(u, f, .12); print("키", u[:, 1].max(), "점", len(p))
    for n in YAW: b = fit_view(p, n); print(n, "겹침 %.3f" % b[0], "각도 보정", b[1], "좌우", b[2], round(time.time() - t0), flush=True)
