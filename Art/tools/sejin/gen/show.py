"""show.py <npz ...> <png>: 앞, 오른쪽, 뒤, 왼쪽에서 본 모습을 찍는다(깊이 버퍼에 점을 뿌리는 간단한 방식)."""
import sys, numpy as np
from PIL import Image
def view(v, f, yaw, H=900, W=600, zoom=1., center=None):
    a = np.radians(yaw); R = np.array([[np.cos(a), np.sin(a), 0], [-np.sin(a), np.cos(a), 0], [0, 0, 1]]); p = (v - (0 if center is None else center)) @ R.T; t = p[f]; n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); ar = np.linalg.norm(n, axis=1); n = n / np.maximum(ar, 1e-12)[:, None]; px = H * zoom * .96
    k = np.clip(np.ceil(ar / 2 * px * px * 3).astype(int), 1, 400); i = np.repeat(np.arange(len(f)), k); r = np.random.default_rng(0).random((len(i), 2)); s = np.sqrt(r[:, :1]); q = t[i, 0] * (1 - s) + t[i, 1] * s * (1 - r[:, 1:]) + t[i, 2] * s * r[:, 1:]
    x = (q[:, 0] * px + W / 2).astype(int); y = (H / 2 - q[:, 2] * px).astype(int); d = q[:, 1]; ok = (x >= 0) & (x < W) & (y >= 0) & (y < H); x, y, d, i = x[ok], y[ok], d[ok], i[ok]; o = np.argsort(-d); im = np.full((H, W, 3), 40, np.uint8); m = n[i]; m = np.where(m[:, 1:2] > 0, -m, m); L = np.array([-.45, -.7, .55]); L = L / np.linalg.norm(L); c = (np.clip(m @ L, 0, 1) * 190 + 40)[:, None] * [1, .98, .94]; im[y[o], x[o]] = c[o]; return im
if __name__ == "__main__":
    rows = []
    for n in sys.argv[1:-1]:
        d = np.load(n); rows.append(np.concatenate([view(d["v"], d["f"], y) for y in (0, 45, 90, 180, 270)], 1))
    Image.fromarray(np.concatenate(rows)).save(sys.argv[-1])
