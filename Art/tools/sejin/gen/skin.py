"""skin.py <slat 특징 .npz(격자)> : 거리장에서 겉면만 뽑는다. 바깥과 이어진 빈 곳만 바깥으로 보고, 떨어진 조각은 버린다."""
import numpy as np
from scipy import ndimage as nd
from skimage.measure import marching_cubes


def surface(d, blur=.8, close=2, keep=.01, polish=8):
    s = d[..., 0].copy(); known = d[..., 0] != 1.; R = s.shape[0] - 1; scale = np.percentile(np.abs(s[known]), 60); neg = s < 0
    solid = nd.binary_closing(np.pad(neg, 4), iterations=close)[4:-4, 4:-4, 4:-4] | neg                              # 벽의 작은 구멍을 메워 물이 새지 않게
    lab, n = nd.label(~solid); out = lab == lab[0, 0, 0]; inside = ~nd.binary_dilation(out, iterations=1) | (neg & nd.binary_dilation(out, iterations=2) & ~out); inside &= ~out
    lab, n = nd.label(inside); size = np.bincount(lab.ravel()); size[0] = 0; big = size >= size.max() * keep; inside = big[lab]
    # 부호는 채운 결과를 따르고, 겉면 가까이에서는 모델이 준 거리를 살려 매끈한 면을 얻는다
    f = np.clip(s / scale, -1, 1); f = np.where(inside, np.where(f < 0, f, -.35 if False else np.where(known, -.05, -1.)), np.where(f > 0, f, .05)); f = np.where(inside & ~nd.binary_dilation(out, iterations=3), -1., f); f = nd.gaussian_filter(f.astype(np.float32), blur)
    v, t, _, _ = marching_cubes(np.pad(f, 1, constant_values=1.), 0.); v -= 1; o = np.stack([nd.map_coordinates(nd.gaussian_filter(np.tanh(d[..., 1 + k]), .8), v.T, order=1) for k in range(3)], -1); p = v / R - .5 + o * .5 / R * .6
    return smooth(p, t, polish), t


def smooth(p, t, rounds, lam=.5, mu=-.53):
    """부피를 지키며 매끈하게(타우빈)."""
    from scipy.sparse import coo_matrix, diags
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); n = len(p); A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); A.data[:] = 1; L = diags(1 / np.maximum(np.asarray(A.sum(1)).ravel(), 1)) @ A
    for _ in range(rounds):
        for k in (lam, mu): p = p + k * (L @ p - p)
    return p


def grid(feats, coords, res=256):
    bit = np.array([[j & 1, j >> 1 & 1, j >> 2 & 1] for j in range(8)]); R = res + 1; k = ((bit[None] + coords[:, None]) * [R * R, R, 1]).sum(-1).ravel(); n = np.bincount(k, minlength=R ** 3); d = np.zeros((R ** 3, 4), np.float32); d[:, 0] = 1
    a = np.concatenate([feats[:, :8].reshape(-1, 8, 1) - 1 / res, feats[:, 8:32].reshape(-1, 8, 3)], -1).reshape(-1, 4)
    for i in range(4): d[n > 0, i] = np.bincount(k, a[:, i], minlength=R ** 3)[n > 0] / n[n > 0]
    return d.reshape(R, R, R, 4)


if __name__ == "__main__":
    import torch, sys, time; t0 = time.time(); f, c = torch.load("out/body_1_feat.pt"); d = grid(f.numpy(), c[:, 1:].long().numpy()); v, t = surface(d); np.savez_compressed("out/body_c.npz", v=v.astype(np.float32), f=t.astype(np.int32)); print(len(v), len(t), v.min(0), v.max(0), round(time.time() - t0))
