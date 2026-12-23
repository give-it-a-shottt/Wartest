"""colour.py : 텍스처 한 칸마다 원화 색을 비춘다. 부위마다 대각선 원화의 각도가 조금씩 달라 따로 비추고 높이로 섞는다. 머리는 headcol.py가 맡는다. → out/col.npz"""
import sys, time; from concurrent.futures import ProcessPoolExecutor; from align import *; import paint, headcol
HEADLINE = lambda y, z: np.clip(collar(y, z) / .024 + .5, 0, 1)                                                 # 머리와 옷깃의 경계
D = lambda fr, br, bl, fl: dict(FR=fr, BR=br, BL=bl, FL=fl)
PART = dict(collar=((1.44, 1.62), D(-8, 4, 0, 6), D(-18, -36, 48, 30), D(.12, .25, .25, .12), .006), torso=((.80, 1.486), D(-12, 6, 0, 10), D(-18, -24, 36, 24), D(.2, .25, .25, .2), .012), legs=((-9., .83), D(-10, 6, 2, 10), D(-12, -30, 42, 18), D(.25, .25, .25, .25), .012))


def pick(lo, hi):
    pos, nor, who = np.load("out/bk_pos.npy", mmap_mode="r"), np.load("out/bk_nor.npy", mmap_mode="r"), np.load("out/bk_who.npy"); k = np.nonzero((who == 1).ravel() & (pos[..., 1] > lo).ravel() & (pos[..., 1] < hi).ravel())[0]; p = pos.reshape(-1, 3)[k].astype(np.float32); n = nor.reshape(-1, 3)[k].astype(np.float32); n /= np.maximum(np.linalg.norm(n, axis=1), 1e-6)[:, None]; return k, p, n


def job(a):
    part, view = a; cloud = np.load("out/cloud.npy")
    if part == "head": k, p, n = pick(1.44, 9); m = HEADLINE(p[:, 1], p[:, 2]) > 0; k, p, n = k[m], p[m], n[m]; c, w = headcol.colour(p, n, cloud[cloud[:, 1] > 1.36]); return part, view, k, (c * 255).clip(0, 255).astype(np.float16), w.astype(np.float32)
    (lo, hi), turn, shift, wt, eps = PART[part]; k, p, n = pick(lo, hi); paint.TURN, paint.SHIFT = turn, shift; c, w, _ = paint.project(p, n, cloud, [view], None, eps=eps, block=np.load("out/block.npy")); return part, view, k, (c * 255).clip(0, 255).astype(np.float16), (w * wt.get(view, 1.)).astype(np.float32)


if __name__ == "__main__":
    t = time.time(); d = np.load("out/whole.npz"); _, p = scatter(d["v"].astype(np.float32), d["f"], .4); np.save("out/cloud.npy", p.astype(np.float32)); q = np.load("out/torso_fit.npz"); _, b = scatter(q["v"].astype(np.float32), q["f"], 1.); keep = np.zeros(len(b), bool)
    for s in "RL": c = np.load(f"out/cuff{s}.npz"); keep |= ((b - c["c"]) @ c["n"] > .002) & (np.linalg.norm(b - c["c"], axis=1) < .26) & (np.abs(b[:, 0]) > .29)
    np.save("out/block.npy", b[keep].astype(np.float32)); print("가리개", int(keep.sum()), len(p), round(time.time() - t, 1), flush=True); who = np.load("out/bk_who.npy"); n = who.size; num = np.zeros((n, 3), np.float32); den = np.zeros(n, np.float32); jobs = [("head", "")] + [(a, v) for a in PART for v in YAW]
    P = np.load("out/bk_pos.npy", mmap_mode="r"); y, z = P[..., 1].ravel(), P[..., 2].ravel(); ramp = dict(head=HEADLINE, collar=lambda y, z: (1 - HEADLINE(y, z)) * np.clip((y - 1.462) / .024, 0, 1), torso=lambda y, z: (1 - HEADLINE(y, z)) * np.clip((1.486 - y) / .024, 0, 1) * np.clip((y - .80) / .03, 0, 1), legs=lambda y, z: np.clip((.83 - y) / .03, 0, 1))
    with ProcessPoolExecutor(7) as ex:
        for part, view, k, c, w in ex.map(job, jobs): w = w * ramp[part](y[k], z[k]); num[k] += c.astype(np.float32) / 255 * w[:, None]; den[k] += w
    np.savez("out/col.npz", c=num / np.maximum(den, 1e-6)[:, None], w=den); b = who.ravel() == 1; print("못 칠한 칸", round(float((den[b] < .02).mean()), 3), round(time.time() - t, 1))
