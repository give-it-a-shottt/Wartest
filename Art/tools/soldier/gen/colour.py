"""colour.py : 텍스처 한 칸마다 원화 색을 비춘다. 부위마다 대각선 원화의 각도가 조금씩 달라 따로 비추고 높이로 섞는다. → out/col.npz"""
import sys, time; from concurrent.futures import ProcessPoolExecutor; from align import *; import paint
MID = -(770 - W / 2) * PX; HEADLINE = lambda y, z: np.clip((y - 1.515 + .25 * z) / .024 + .5, 0, 1)          # 머리와 옷깃의 경계
PART = dict(head=((1.462, 9.), dict(FR=-8, BR=10, BL=-4), dict(FR=-48, BR=-60, BL=60), dict(FR=.06, BR=.25, BL=.25), .006), collar=((1.45, 1.60), dict(FR=-8, BR=10, BL=-4), dict(FR=-48, BR=-60, BL=60), dict(FR=.06, BR=.25, BL=.25), .006), torso=((.80, 1.486), dict(FR=-12, BR=8, BL=-8), dict(FR=-48, BR=-60, BL=60), dict(FR=.2, BR=.25, BL=.25), .012), legs=((-9., .83), dict(FR=-12, BR=8, BL=-8), dict(FR=-48, BR=-64, BL=72), dict(FR=.25, BR=.25, BL=.25), .012))
RAW = paint.picture


def symmetric(name):
    """머리의 앞모습은 newface.py가 대칭으로 편 그림을 쓴다."""
    return RAW("F_head" if name == "F" else name)


def no_strap(name):
    """턱끈은 따로 만들었으므로 그림 속 턱끈이 살갗에 묻지 않게 그 자리를 뺀다."""
    q = np.load("out/strap.npz"); _, p = scatter(q["v"], q["f"], 6); x, y, _ = to_px(p, YAW[name]); m = np.zeros((paint.H4, paint.W4), bool); i, j = (paint.F4 + (y - FLOOR) * paint.K4).astype(int), (paint.W4 / 2 + (x - W / 2) * paint.K4).astype(int); m[i, j] = True; m = nd.binary_closing(m, iterations=4); d = nd.distance_transform_edt(~m); c, a = symmetric(name); lum = c @ np.array([.3, .6, .1], np.float32); odd = (c[..., 0] < 1.42 * c[..., 1]) | (lum < .045); odd = nd.binary_dilation(nd.binary_opening(odd, iterations=1), iterations=4) & (d < 30); low = np.arange(paint.H4)[:, None] > paint.F4 + (300 - FLOOR) * paint.K4; return np.where((d < 5) | odd & low, 0., 1.).astype(np.float32)


def job(a):
    part, view = a; (lo, hi), turn, shift, wt, eps = PART[part]; pos, nor, who = np.load("out/bk_pos.npy", mmap_mode="r"), np.load("out/bk_nor.npy", mmap_mode="r"), np.load("out/bk_who.npy"); k = np.nonzero((who == 1).ravel() & (pos[..., 1] > lo).ravel() & (pos[..., 1] < hi).ravel())[0]; p = pos.reshape(-1, 3)[k].astype(np.float32); n = nor.reshape(-1, 3)[k].astype(np.float32); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-6)[:, None]
    paint.picture = symmetric if part == "head" else RAW; paint.STILL = {"F"} if part == "head" else set(); paint.ERASE = {view: no_strap(view)} if part == "head" and view in "FR" and len(view) == 1 else {}
    if part == "head": m = p[:, 0] < MID; p[m, 0] = 2 * MID - p[m, 0]; n[m, 0] *= -1                       # 얼굴과 투구는 병사의 오른쪽 반의 색을 양쪽에 똑같이 쓴다
    cloud = np.load("out/cloud.npy"); block = np.load("out/block.npy"); paint.TURN, paint.SHIFT = turn, shift; c, w, _ = paint.project(p, n, cloud, [view], None, eps=eps, block=block); return part, view, k, (c * 255).clip(0, 255).astype(np.float16), (w * wt.get(view, 1.)).astype(np.float32)
if __name__ == "__main__":
    t = time.time(); d = np.load("out/whole.npz"); _, p = scatter(d["v"].astype(np.float32), d["f"], .4); np.save("out/cloud.npy", p.astype(np.float32)); q = np.load("out/torso_fit.npz"); u, f = q["v"], q["f"]; _, b = scatter(u.astype(np.float32), f, 1.); keep = np.zeros(len(b), bool)
    for s in "RL": c = np.load(f"out/cuff{s}.npz"); keep |= ((b - c["c"]) @ c["n"] > .002) & (np.linalg.norm(b - c["c"], axis=1) < .26) & (np.abs(b[:, 0]) > .29)
    np.save("out/block.npy", b[keep].astype(np.float32)); print("가리개", int(keep.sum()), len(p), round(time.time() - t, 1), flush=True); who = np.load("out/bk_who.npy"); n = who.size; num = np.zeros((n, 3), np.float32); den = np.zeros(n, np.float32); jobs = [(a, v) for a in PART for v in ("F", "B", "R", "L", "FR", "BR", "BL") if not (a == "head" and v in ("L", "BL"))]
    y = np.load("out/bk_pos.npy", mmap_mode="r")[..., 1].ravel(); zz = np.load("out/bk_pos.npy", mmap_mode="r")[..., 2].ravel(); ramp = dict(head=lambda y, z: HEADLINE(y, z), collar=lambda y, z: (1 - HEADLINE(y, z)) * np.clip((y - 1.462) / .024, 0, 1), torso=lambda y, z: np.clip((1.486 - y) / .024, 0, 1) * np.clip((y - .80) / .03, 0, 1), legs=lambda y, z: np.clip((.83 - y) / .03, 0, 1)); per = {}
    with ProcessPoolExecutor(6) as ex:
        front = None; z = np.load("out/bk_pos.npy", mmap_mode="r")[..., 2].ravel()
        for part, view, k, c, w in ex.map(job, jobs):
            w = w * ramp[part](y[k], zz[k])
            if part == "head":                                                          # 얼굴은 앞모습을 주로 쓰고, 옆모습은 밝기를 앞모습에 맞춘 뒤 옆면에만
                face = (y[k] > 1.52) & (y[k] < 1.70); c = c.astype(np.float32); sk = c[:, 0] > 1.35 * c[:, 1]
                if view in ("FR", "BR"): w = w * np.where((y[k] > 1.70) | (view == "BR") & (z[k] < -.02), 1, 0)
                if view == "F": front = (np.zeros((n, 3), np.float32), np.zeros(n, np.float32)); front[0][k], front[1][k] = c, w
                else:
                    if view in "RL":
                        both = face & sk & (front[1][k] > .08) & (w > .08) & (z[k] > .03); gain = np.clip(np.median(front[0][k][both], 0) / np.median(c[both], 0), .6, 1.7) if both.sum() > 200 else 1.; print(view, "얼굴 밝기 맞춤", np.round(gain, 2), int(both.sum())); c = np.where(sk[:, None], c * gain, c)
                    w = w * np.where(face, 1 - .93 * np.clip((z[k] - .035) / .035, 0, 1) * np.clip(front[1][k] / .02, 0, 1), 1)
            num[k] += c.astype(np.float32) / 255 * w[:, None]; den[k] += w; per.setdefault(view, np.zeros(n, np.float16))[k] += w.astype(np.float16)
    np.savez("out/col.npz", c=num / np.maximum(den, 1e-6)[:, None], w=den, **{"w_" + v: a for v, a in per.items()}); b = who.ravel() == 1; print("못 칠한 칸", round(float((den[b] < .02).mean()), 3), round(time.time() - t, 1))
