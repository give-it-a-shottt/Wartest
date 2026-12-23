"""모양을 네 방향 원화의 윤곽에 맞춰 부드럽게 당긴다."""
from align import *
from paint import contour_warp
VIEW4 = dict(F=(0, -1), B=(0, 1), R=(2, 1), L=(2, -1))          # 화면 가로축이 몸의 어느 축인가, 부호
def conform(u, f, rows=(0, H), rounds=3, shift=None, per=.35, soft=14, gain=.9, only="FBRL"):
    _, w = scatter(np.zeros((3, 3)), np.array([[0, 1, 2]])); u = u.copy(); shift = shift or {}
    for r in range(rounds):
        _, p = scatter(u, f, per, seed=r); num = np.zeros_like(u); den = np.zeros(3); res = []
        for n in only:
            ax, sg = VIEW4[n]; assert abs(eye(YAW[n])[0][ax] - sg) < 1e-6; dx0 = shift.get(n, 0); k = 2; z = depth(p, YAW[n], (dx0, 0), k) > -5; z = nd.binary_closing(z, iterations=2); a = alpha(n)[::k, ::k][:H // k, :W // k].copy(); y = np.arange(z.shape[0]) * k; bad = (y < rows[0]) | (y >= rows[1]); z[bad] = 0; a[bad] = 0; res.append(round(float(iou(z, a)), 3))
            q, kk = contour_warp(z, a, reach=30, soft=soft / k, k=2); x, yy, _ = to_px(u, YAW[n]); dy, dx = (nd.map_coordinates(q[i], [yy / k / kk, (x + dx0) / k / kk], order=1, mode="nearest") * k for i in (0, 1)); inrow = np.clip((yy - rows[0]) / 20, 0, 1) * np.clip((rows[1] - yy) / 20, 0, 1)
            num[:, ax] += sg * dx * PX * inrow; den[ax] += 1; num[:, 1] -= dy * PX * inrow; den[1] += 1
        u += num / np.maximum(den, 1) * gain; print("맞춤", r, res, flush=True)
    return u
if __name__ == "__main__":
    import sys, time; t0 = time.time(); u, f = load(sys.argv[1]); s = TALL / (u[:, 1].max() - u[:, 1].min()); u = u * s; u[:, 1] -= u[:, 1].min(); _, p = scatter(u, f, .12); sh = {}
    for n in "FBRL": b = fit_view(p, n, span=(0,), k=4); sh[n] = b[2]
    print(sh); mid = {0: (-sh["F"] + sh["B"]) / 2, 2: (sh["R"] - sh["L"]) / 2}; u[:, 0] += mid[0] * PX; u[:, 2] += mid[2] * PX; print(mid); u = conform(u, f); print(round(time.time() - t0), "초"); np.savez("out/fit.npz", v=u, f=f)
    _, p = scatter(u, f, .12)
    for n in ("FR", "BR", "BL"): print(n, fit_view(p, n, span=range(-14, 15, 2), k=8))
