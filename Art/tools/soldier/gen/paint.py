"""원화를 모양 위에 비춰 색을 입힌다. paint(위치, 법선, 있음) → 색. 위치와 법선은 텍스처 한 칸마다의 값(A 자세, Unity 좌표)."""
import numpy as np
from PIL import Image
from scipy import ndimage as nd
from fig import *
STILL = set()       # 윤곽 맞추기를 하지 않을 원화
K4 = 4 / 3; W4, H4, F4 = 2048, 3240, 3160


def picture(name):
    a = np.asarray(Image.open(os.path.join(S, "rgba4", name + ".png")), np.float32) / 255; c = a[..., :3]; c = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4); return c.astype(np.float32), a[..., 3]


def hands_off(c, a):
    """그림 속 맨손을 뺀다: 손은 따로 만들었으므로 손의 색이 옷에 묻지 않게."""
    row = FLOOR + (np.arange(c.shape[0]) - F4) / K4; band = ((row > 1165) & (row < 1480))[:, None]; lum = c @ np.array([.3, .6, .1], np.float32); m = band & (c[..., 0] > 1.45 * c[..., 1]) & (lum > .05); m = nd.binary_opening(m, iterations=2); m = nd.binary_dilation(nd.binary_closing(m, iterations=8), iterations=14) & band; return np.where(m, 0, a)


def bilinear(a, x, y):
    if a.ndim == 2: return nd.map_coordinates(a, [y, x], order=1, mode="nearest")
    return np.stack([nd.map_coordinates(a[..., k], [y, x], order=1, mode="nearest") for k in range(a.shape[-1])], -1)


def contour_warp(mask3d, mask2d, reach=40, soft=14, k=4):
    """모양의 그림자(mask3d)를 원화의 윤곽(mask2d)에 맞추는 부드러운 이동량(원화 1.5K 픽셀 기준). 안쪽은 가장자리 값을 매끈하게 퍼뜨린다."""
    a, b = (nd.zoom(m[::1].astype(np.float32), 1 / k, order=1) > .5 for m in (mask3d, mask2d)); sd = lambda m: nd.distance_transform_edt(m) - nd.distance_transform_edt(~m)
    da, db = nd.gaussian_filter(sd(a), 1.), nd.gaussian_filter(sd(b), 1.); g = np.stack(np.gradient(db), 0); g /= np.maximum(np.linalg.norm(g, axis=0), 1e-3); edge = np.abs(sd(a)) <= 1.; h, w = a.shape; yy, xx = np.mgrid[:h, :w].astype(np.float32); u = np.zeros((2, h, w), np.float32); v = np.zeros_like(u)
    # 가장자리 점을 원화 윤곽까지 거리장을 따라 옮긴다
    p = np.stack([yy, xx]).copy()
    for _ in range(6): d = nd.map_coordinates(db, p, order=1, mode="nearest"); q = np.stack([nd.map_coordinates(g[i], p, order=1, mode="nearest") for i in (0, 1)]); p -= q * d * .8
    u = p - np.stack([yy, xx]); ok = edge & (np.linalg.norm(u, axis=0) < reach / k); num = np.zeros_like(u); den = np.zeros((h, w), np.float32)
    for s, wt in ((soft / k, 1.), (soft * 3 / k, .02), (soft * 9 / k, .0004)): den += wt * nd.gaussian_filter(ok.astype(np.float32), s) * s; num += wt * np.stack([nd.gaussian_filter(np.where(ok, u[i], 0), s) for i in (0, 1)]) * s
    return num / np.maximum(den, 1e-9) * k, k


ERASE = {}      # 원화에서 쓰지 않을 곳 (0이면 뺀다)
SHIFT = {}; TURN = {}          # 원화마다 실제로 본 각도와 좌우 어긋남(1.5K 픽셀)


def project(pos, nor, cloud, views, weights=None, sharp=4., warp=True, eps=.012, block=None):
    """보이는 원화들의 색을 정면으로 본 정도에 따라 섞는다. 반환: 색, 무게 합, 원화별 무게"""
    n = len(pos); col = np.zeros((n, 3), np.float32); tot = np.zeros(n, np.float32); per = {}
    for name in views:
        yaw = YAW[name] + TURN.get(name, 0); sx = SHIFT.get(name, 0); z = depth(cloud, yaw, (sx, 0), 2); z = np.maximum(z, nd.grey_closing(z, 3)); x, y, d = to_px(pos, yaw); x = x + sx; facing = nor @ eye(yaw)[2]; zi = nd.minimum_filter(z, 3); xi, yi = (np.clip((q / 2).astype(int), 0, m - 1) for q, m in ((x, W // 2), (y, H // 2))); vis = np.clip(1 - (zi[yi, xi] - d - eps) / .008, 0, 1) * (np.clip(1 - (z[yi, xi] - d - eps * 2) / .008, 0, 1))
        if block is not None: q = depth(block, yaw, (sx, 0), 2); q = nd.maximum_filter(nd.grey_closing(q, 5), 11); vis = vis * (q[yi, xi] < d + eps)
        pic, al = picture(name); al0 = al; al = hands_off(pic, al) * ERASE.get(name, 1.); solid = nd.zoom((z if block is None else np.maximum(z, nd.grey_closing(depth(block, yaw, (sx, 0), 2), 5))) > -5, 2, order=0)
        if warp and name not in STILL: u, k = contour_warp(solid, nd.zoom(al0, .75, order=1)[:H, :W] > .5); dy, dx = (nd.map_coordinates(u[i], [y / k, x / k], order=1, mode="nearest") for i in (0, 1)); x, y = x + dx, y + dy
        X, Y = W4 / 2 + (x - W / 2) * K4, F4 + (y - FLOOR) * K4; a = bilinear(nd.minimum_filter(al, 5), X, Y); w = np.clip((facing - .12) / .88, 0, 1) ** sharp * vis * a * (weights or {}).get(name, 1.); col += bilinear(pic, X, Y) * w[:, None]; tot += w; per[name] = w
        print(name, "보이는 칸", round(float((w > .02).mean()), 3), flush=True)
    return col / np.maximum(tot, 1e-6)[:, None], tot, per
