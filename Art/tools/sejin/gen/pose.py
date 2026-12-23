"""원화의 팔 벌린 자세(A)를 게임의 총 겨눈 자세로 옮긴다. 관절 이름은 기존 뼈대와 같다."""
import numpy as np
from fig import PX, W, FLOOR
def vec(*a): return np.array(a, np.float64)
def unit(a): return np.asarray(a) / np.linalg.norm(a)
def spin(axis, t):
    a = unit(axis); K = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + np.sin(t) * K + (1 - np.cos(t)) * K @ K
def between(a, b):
    a, b = unit(a), unit(b); c = np.cross(a, b); s = np.linalg.norm(c); return np.eye(3) if s < 1e-9 else spin(c / s, np.arctan2(s, a @ b))
def stretch(d, k): d = unit(d); return np.eye(3) + (k - 1) * np.outer(d, d)
PARENT = dict(Hips=None, Spine="Hips", Chest="Spine", Neck="Chest", Head="Neck", **{f"{b}{s}": p + (s if p != "Chest" and p != "Hips" else "") for s in "RL" for b, p in (("UpperArm", "Chest"), ("Forearm", "UpperArm"), ("Hand", "Forearm"), ("Thigh", "Hips"), ("Shin", "Thigh"), ("Foot", "Shin"))})
ENDS = dict(Hips=("hips", "spine"), Spine=("spine", "chest"), Chest=("chest", "neck"), Neck=("neck", "head"), Head=("head", "top"), **{f"{b}{s}": (a + s, c + s) for s in "RL" for b, a, c in (("UpperArm", "upper", "fore"), ("Forearm", "fore", "hand"), ("Hand", "hand", "tip"), ("Thigh", "thigh", "shin"), ("Shin", "shin", "foot"), ("Foot", "foot", "toe"))})
def transforms(A, B, turn):
    """뼈마다 A 자세의 점을 B 자세로 옮기는 (3x3, 이동). turn[뼈] = 축을 맞춘 뒤 더하는 회전 또는 통째로 쓸 회전."""
    out = {}
    for n, (h, t) in ENDS.items():
        a, b = A[t] - A[h], B[t] - B[h]; k = np.linalg.norm(b) / np.linalg.norm(a)
        if n in turn and turn[n].shape == (3, 3): R = turn[n]; M = R
        else: M = between(a, b) @ stretch(a, k)
        out[n] = (M, B[h] - M @ A[h])
    return out
def dqs(p, w, T, names):
    """이중 사원수로 섞는다: 비틀린 관절이 사탕 껍질처럼 오그라들지 않는다. 늘임(3x3의 비강체 부분)은 따로 선형으로 섞는다."""
    Q, D, U = [], [], []
    for n in names:
        M, t = T[n]; u, s, vt = np.linalg.svd(M); R = u @ np.diag([1, 1, np.sign(np.linalg.det(u @ vt))]) @ vt; U.append(R.T @ M)
        # M p + t = R (S p) + t
        q = quat(R); Q.append(q); D.append(.5 * qmul(np.array([0, *t]), q))
    Q, D, U = np.array(Q), np.array(D), np.array(U); Q0 = Q[0]; s = np.sign(Q @ Q0); s[s == 0] = 1; Q *= s[:, None]; D *= s[:, None]
    big = np.argmax(w, 1); sg = np.sign(Q[big] @ Q.T); sg[sg == 0] = 1; ws = w * sg; q = ws @ Q; d = ws @ D; L = np.linalg.norm(q, axis=1, keepdims=True); q /= L; d /= L
    sp = np.einsum("vb,bij,vj->vi", w, U, p); r = rot(q, sp); t = 2 * qmul(d, q * [1, -1, -1, -1])[:, 1:]; return r + t
def quat(R):
    k = np.array([[R[0, 0] - R[1, 1] - R[2, 2], 0, 0, 0], [R[0, 1] + R[1, 0], R[1, 1] - R[0, 0] - R[2, 2], 0, 0], [R[0, 2] + R[2, 0], R[1, 2] + R[2, 1], R[2, 2] - R[0, 0] - R[1, 1], 0], [R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1], np.trace(R)]]) / 3
    w, v = np.linalg.eigh(k); q = v[[3, 0, 1, 2], np.argmax(w)]; return q * (np.sign(q[0]) or 1)
def qmul(a, b):
    a, b = np.broadcast_arrays(a, b); w1, x1, y1, z1 = np.moveaxis(a, -1, 0); w2, x2, y2, z2 = np.moveaxis(b, -1, 0); return np.stack([w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2, w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2, w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2, w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2], -1)
def rot(q, p): u = q[:, 1:]; t = 2 * np.cross(u, p); return p + q[:, :1] * t + np.cross(u, t)
if __name__ == "__main__":
    # 검산: 뼈 하나에만 붙은 점은 행렬로 옮긴 결과와 같아야 한다
    r = np.random.default_rng(0); names = ["a", "b"]; R = spin(r.random(3), 1.1); T = dict(a=(R @ stretch(r.random(3), 1.2), r.random(3)), b=(spin(r.random(3), 2.8), r.random(3))); p = r.random((5, 3))
    for i, n in enumerate(names): w = np.zeros((5, 2)); w[:, i] = 1; print(n, np.abs(dqs(p, w, T, names) - (p @ T[n][0].T + T[n][1])).max())
