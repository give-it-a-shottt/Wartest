"""색을 입힌 모습을 여러 각도에서 찍는다. look(점, 색, 법선, 각도들, 파일)"""
from fig import *
def shot(p, c, n, yaw, k=2, box=(0, 0, W, H), light=True):
    x, y, d = to_px(p, yaw); w, h = int((box[2] - box[0]) / k), int((box[3] - box[1]) / k); xi, yi = ((x - box[0]) / k).astype(int), ((y - box[1]) / k).astype(int); ok = (xi >= 0) & (xi < w) & (yi >= 0) & (yi < h); xi, yi, d, cc, nn = xi[ok], yi[ok], d[ok], c[ok], n[ok]; o = np.argsort(d, kind="stable"); im = np.full((h, w, 3), .18, np.float32)
    if light: e = eye(yaw); L = e[2] * .75 - e[0] * .45 + e[1] * .5; cc = cc * (np.clip(nn @ (L / np.linalg.norm(L)), 0, 1) * .75 + .45)[:, None]
    im[yi[o], xi[o]] = cc[o]; return (np.clip(im, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)
def sheet(p, c, n, yaws, path, **k): Image.fromarray(np.concatenate([shot(p, c, n, y, **k) for y in yaws], 1)).save(path)
