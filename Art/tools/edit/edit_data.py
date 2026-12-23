"""python edit_data.py <gen 폴더> <대칭면 x> <나올 파일> : 블렌더에서 고칠 모양에 필요한 값을 계산한다.
고치는 자세는 원화의 팔 벌린 자세(좌우 대칭)다. 점마다 '고친 만큼'을 게임의 총 든 자세로 돌리는 3x3 값을 함께 적어서, 고친 뒤 그대로 게임 모델이 되게 한다."""
import sys, os, numpy as np
gen, plane, out = os.path.abspath(sys.argv[1]), float(sys.argv[2]), os.path.abspath(sys.argv[3]); os.chdir(gen); sys.path.insert(0, gen)
from aim import *
P = np.load("out/posed.npz", allow_pickle=True); assert [str(n) for n in P["names"]] == NAMES
T = transforms(A, J, dict(Chest=euler(0, 13, 0), Head=euler(8, 3, 6), FootR=np.eye(3), FootL=np.eye(3), Hips=np.eye(3)))
def turns(w):
    """dqs()와 같은 방법으로 섞은 회전과 늘임: 점이 d만큼 움직이면 게임 자세에서는 K @ d만큼 움직인다."""
    Q, U = [], []
    for n in NAMES: u, _, vt = np.linalg.svd(T[n][0]); R = u @ np.diag([1, 1, np.sign(np.linalg.det(u @ vt))]) @ vt; U.append(R.T @ T[n][0]); Q.append(quat(R))
    Q, U = np.array(Q), np.array(U); s = np.sign(Q @ Q[0]); s[s == 0] = 1; Q *= s[:, None]; sg = np.sign(Q[np.argmax(w, 1)] @ Q.T); sg[sg == 0] = 1; q = (w * sg) @ Q; q /= np.linalg.norm(q, axis=1, keepdims=True); S = np.einsum("vb,bij->vij", w, U)
    return np.stack([rot(q, S[:, :, i]) for i in range(3)], -1)
a0, w = L["v"].astype(float), P["w"]; K = turns(w); d = np.random.default_rng(0).normal(0, .01, a0.shape); print("고친 만큼을 옮기는 값의 오차", np.abs(dqs(a0 + d, w, T, NAMES) - dqs(a0, w, T, NAMES) - np.einsum("vij,vj->vi", K, d)).max(), "자세가 같은지", np.abs(dqs(a0, w, T, NAMES) - P["v"])[w.max(1) > .985].max())
v0, v1, k, f, uv, ww, n = [a0], [P["v"]], [K], [L["f"]], [L["uv"]], [w], len(a0)
for s in "RL":                                                                         # 손은 게임 자세로만 있으므로 아래팔을 따라 거꾸로 옮긴다: 손목의 이음이 그대로 맞는다
    u, _, vt = np.linalg.svd(T["Forearm" + s][0]); R = u @ np.diag([1, 1, np.sign(np.linalg.det(u @ vt))]) @ vt; h = P["hv" + s]; v0.append((h - J["hand" + s]) @ R + A["hand" + s]); v1.append(h); k.append(np.broadcast_to(R, (len(h), 3, 3))); f.append(L["hf" + s] + n); uv.append(L["huv" + s]); ww.append(P["hw" + s]); n += len(h)
v0, v1, k = np.concatenate(v0), np.concatenate(v1), np.concatenate(k); C = np.array([[-1, 0, 0], [0, 0, -1], [0, 1, 0]], float); k = C @ k @ C.T
head = v0[:len(a0)][w[:, NAMES.index("Head")] > .9]; mid = lambda p: (p.min(0) + p.max(0)) / 2; o = np.array([-plane, 0, 0]); face = C @ mid(head) - o; face[0] = 0; middle = C @ mid(v0) - o; middle[0] = 0; lip = float(np.load("out/face.npz")["marks"][[13, 14], 1].mean())
np.savez(out, a0=(v0 @ C.T - o).astype(np.float32), aim=(v1 @ C.T).astype(np.float32), jx=k[:, :, 0].astype(np.float32), jy=k[:, :, 1].astype(np.float32), jz=k[:, :, 2].astype(np.float32), f=np.concatenate(f), uv=np.concatenate(uv), origin=o, face=face, middle=middle, lip=lip, **{"n" + s: len(x) for s, x in zip("BRL", (a0, P["hvR"], P["hvL"]))})
print("점", len(v0), "대칭면", plane, "얼굴 가운데", face.round(3), "몸 가운데", middle.round(3), "입술 높이", round(lip, 4))
