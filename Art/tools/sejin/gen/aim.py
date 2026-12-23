"""가벼운 모양에 뼈 무게를 주고, 원화의 팔 벌린 자세에서 게임의 총 겨눈 자세로 옮긴다 → out/posed.npz"""
import time; from pose import *; from scipy.spatial import cKDTree; from scipy.sparse import coo_matrix, diags
t0 = time.time(); step = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
A = dict(np.load("out/joints_A.npz")); J = dict(np.load("../pv/cache/joints.npz")); J = {k: J[k].astype(float) for k in J}
for s in "RL": A["foot" + s][1] = J["foot" + s][1]
NAMES = list(ENDS); I = {n: i for i, n in enumerate(NAMES)}; L = dict(np.load("out/low.npz")); W = np.load("out/weights.npz", allow_pickle=True)
def euler(x, y, z):
    x, y, z = np.radians([x, y, z]); cx, sx, cy, sy, cz, sz = np.cos(x), np.sin(x), np.cos(y), np.sin(y), np.cos(z), np.sin(z); return np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]) @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
def graph(n, f): e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); M = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); M.data[:] = 1; return diags(1 / np.maximum(np.asarray(M.sum(1)).ravel(), 1)) @ M
def weights(p, f=None):
    d, i = cKDTree(W["p"]).query(p, k=6, workers=-1); k = 1 / (d + .002) ** 2; k /= k.sum(1, keepdims=True); q = np.einsum("vk,vkb->vb", k, W["w"][i]); w = np.zeros((len(p), len(NAMES))); [w.__setitem__((slice(None), I[n]), q[:, j]) for j, n in enumerate(W["names"])]; w /= np.maximum(w.sum(1, keepdims=True), 1e-9)
    if f is not None:
        M = graph(len(p), f)
        for _ in range(6): w = .5 * w + .5 * (M @ w)
    x, y, z = p.T; arm = w[:, [I[a + s] for a in ("UpperArm", "Forearm") for s in "RL"]].sum(1); body = arm < .25
    def force(sel, k, **to):                                                           # 고른 곳의 무게를 정해 준 뼈로 옮긴다 (k = 정도)
        g = np.zeros_like(w); [g.__setitem__((slice(None), I[n]), v) for n, v in to.items()]; m = (sel * k)[:, None]; w[:] = w * (1 - m) + g * m
    s = step(1.075, 1.17, y); force(body & (y > .93) & (y < 1.12), step(.93, .955, y) * step(1.12, 1.08, y), Hips=1 - s, Spine=s)          # 허리띠와 주머니는 골반을 따른다
    r = step(-.06, .06, x); k = step(.955, .85, y) * .5; force(body & (y > .838) & (y <= .955), 1., Hips=1 - k, ThighR=k * r, ThighL=k * (1 - r))      # 상의 자락
    near = np.hypot(x, z) < .19; up = step(1.525, 1.585, y + .5 * np.clip(z - .045, 0, .06)); neck = near & (y + .42 * z > 1.47); g = np.zeros_like(w); g[:, I["Head"]] = up; g[:, I["Neck"]] = (1 - up) * .75; g[:, I["Chest"]] = (1 - up) * .25; k = (neck * step(1.47, 1.505, y + .42 * z))[:, None]; w[:] = w * (1 - k) + g * k          # 목은 가슴에서 머리로 서서히 넘어간다
    force(y < .20, step(.20, .14, y), **{"FootR": x > 0, "FootL": x <= 0}); return w / w.sum(1, keepdims=True)
if __name__ == "__main__":
    T = transforms(A, J, dict(Chest=euler(0, 13, 0), Head=euler(8, 3, 6), FootR=np.eye(3), FootL=np.eye(3), Hips=np.eye(3))); p, f = L["v"].astype(float), L["f"]; w = weights(p, f); q = dqs(p, w, T, NAMES)
    # 접힌 곳을 고르게: 뭉갠 모양 + 원래 요철(뼈를 따라 돌린 것)
    M = graph(len(p), f); sa, sb = p, q
    for _ in range(14): sa = .5 * sa + .5 * (M @ sa); sb = .5 * sb + .5 * (M @ sb)
    R = {n: (lambda u: u[0] @ np.diag([1, 1, np.sign(np.linalg.det(u[0] @ u[2]))]) @ u[2])(np.linalg.svd(T[n][0])) for n in NAMES}; dirs = p - sa; big = np.einsum("vb,bij->vij", w, np.array([R[n] for n in NAMES])); u, _, vt = np.linalg.svd(big); rot3 = u @ vt; m = sb + np.einsum("vij,vj->vi", rot3, dirs); single = w.max(1); k = step(.98, .80, single)[:, None]; k = np.maximum(k, M @ k); q = q * (1 - k) + m * k
    out = dict(v=q, f=f, uv=L["uv"], w=w); print("몸", q.min(0).round(3), q.max(0).round(3), "발바닥", q[w[:, I["FootR"]] > .5].min(0).round(3))
    for s in "RL":
        h = L["hv" + s].astype(float); b = J["fore" + s] - J["hand" + s]; b /= np.linalg.norm(b); k = step(.055, .005, (h - J["hand" + s]) @ b); wh = np.zeros((len(h), len(NAMES))); wh[:, I["Hand" + s]] = k; wh[:, I["Forearm" + s]] = 1 - k; out["hv" + s], out["hf" + s], out["huv" + s], out["hw" + s] = h, L["hf" + s], L["huv" + s], wh
    np.savez("out/posed.npz", names=NAMES, **out); print(round(time.time() - t0, 1), "초")
