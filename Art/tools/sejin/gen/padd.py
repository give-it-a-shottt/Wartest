"""padd.py : 세부가 입혀진 바지를 원화 자리에 놓고 윤곽을 한 번 더 맞춘다 → out/pants_fit.npz"""
import time; from conform import *
t = time.time(); u, f = load("pants_2"); q = np.load("out/pants_2_fit.npz"); u = u / float(q["s"]) + q["c"]; f = f if True else f; rows = (int(H * .535) + 40, int(H * .895) - 6); _, p = scatter(u, f, .1)
print("맞추기 전", {n: tuple(np.round(fit_view(p, n, rows, span=(0,), k=4), 3)) for n in "FBRL"}); u = conform(u, f, rows, 3, per=.25, soft=14); np.savez_compressed("out/pants_fit.npz", v=u.astype(np.float32), f=f); _, p = scatter(u, f, .1); print("대각선", {n: tuple(np.round(fit_view(p, n, rows, span=range(-14, 15, 2), k=6), 3)) for n in ("FR", "BR", "BL", "FL")}); print(round(time.time() - t), "초")
