"""place.py <부위>: 부위별로 확대해 만든 모양을 전신 좌표에 놓고 원화 윤곽에 맞춘다."""
import sys, time; from conform import *
ROWS = dict(body=(0, 1.), head=(.055, .245), torso=(.055, .553), legs=(.577, 1.), lower=(.40, 1.), pants=(.577, .885), boots=(.845, 1.), bust=(.055, .335))
def place(part, tag="1", rounds=4, soft=14):
    u, f = load(f"{part}_{tag}"); a = alpha("F"); y = np.nonzero(a.any(1))[0]; top, bot = max(y[0], int(H * ROWS[part][0])), min(y[-1] + 1, int(H * ROWS[part][1])); hi = (bot - top) * PX; lo_, up_ = np.percentile(u[:, 1], [.02, 99.98]); s = hi / (up_ - lo_); u = u * s; u[:, 1] += (FLOOR - bot) * PX - lo_ * s; rows = (top - 12, bot - 4 if part != "legs" else H)
    _, p = scatter(u, f, .1); sh = {n: fit_view(p, n, rows, span=(0,), k=4) for n in "FBRL"}; print({k: (round(float(v[0]), 3), v[2]) for k, v in sh.items()}); sh = {k: v[2] for k, v in sh.items()}; u[:, 0] += (-sh["F"] + sh["B"]) / 2 * PX; u[:, 2] += (sh["R"] - sh["L"]) / 2 * PX
    u = conform(u, f, rows, rounds, per=.25, soft=soft); np.savez_compressed(f"out/{part}_fit.npz", v=u.astype(np.float32), f=f); _, p = scatter(u, f, .1); turn = {n: fit_view(p, n, rows, span=range(-14, 15, 2), k=6) for n in ("FR", "BR", "BL")}; print("대각선", {k: (round(float(v[0]), 3), v[1], v[2]) for k, v in turn.items()}); return u, f, turn
if __name__ == "__main__": t = time.time(); place(sys.argv[1]); print(round(time.time() - t), "초")
