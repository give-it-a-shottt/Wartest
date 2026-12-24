"""논의 짚 뭉치(공룡알)를 감은 흰 비닐: 감긴 자국, 잔주름, 아래쪽 흙때. 블렌더 없이 파이썬만으로 만든다.
쓰는 법: python Art/blender/bale.py [나올 폴더]      Bale_Color.png, Bale_Normal.png"""
import os, sys
import numpy as np
from PIL import Image

N = 1024; OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Assets', 'Game', 'Art', 'Textures'); rng = np.random.default_rng(41)
fy, fx = np.meshgrid(np.fft.fftfreq(N) * N, np.fft.fftfreq(N) * N, indexing='ij'); V, U = np.meshgrid(np.arange(N) / N, np.arange(N) / N, indexing='ij')   # V는 위에서 아래로


def noise(cx, cy, seed):
    """가로 cx, 세로 cy 번쯤 출렁이는, 이어 붙는 잡음 (0을 중심으로 표준편차 1)"""
    f = np.fft.fft2(np.random.default_rng(seed).standard_normal((N, N))) * np.exp(-(fx / cx) ** 2 - (fy / cy) ** 2) * (1 - np.exp(-(fx / cx * 2.5) ** 2 - (fy / cy * 2.5) ** 2)); n = np.fft.ifft2(f).real; return n / n.std()


sway = noise(4, 2, 1) * .0030 + noise(26, 10, 2) * .0007; h = np.zeros((N, N)); edge = np.zeros((N, N))
for k, slope in enumerate((0, 0, 1, 0, 0, -1, 0, 0, 0)):                    # 겹쳐 감긴 비닐의 끝단들. 기울기가 정수라야 옆으로 이어진다
    d = (V + slope * U + sway * (1 + k * .15) + k * .113 + rng.uniform(-.03, .03)) % 1.; h += np.where(d < .5, 1 - d * 2, 0) * .55; edge = np.maximum(edge, np.exp(-(np.minimum(d, 1 - d) / .0016) ** 2) * rng.uniform(.3, .8))
crease = 1 - np.abs(noise(70, 3.2, 3)); crease = np.clip(crease, 0, 1) ** 6 * np.clip(noise(4, 4, 4) * .5 + .55, 0, 1); fold = 1 - np.abs(noise(3.5, 60, 5)); fold = np.clip(fold, 0, 1) ** 8 * np.clip(noise(3, 3, 6) * .6 + .3, 0, 1)
h = h * 2.2 + crease * 1.5 + fold * 1.8 + noise(6, 16, 7) * 1.0 + noise(3, 2, 8) * 2.0 + noise(120, 90, 9) * .10

gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 1.15, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 1.15; gy[0] = gy[1]; gy[-1] = gy[-2]; n = np.stack([-gx, gy, np.ones_like(h)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)

low = V; mud = np.clip((low - .80 + noise(7, 4, 10) * .045 + noise(40, 20, 11) * .02) / .17, 0, 1) ** 1.4; splash = np.clip(noise(260, 200, 12) - 2.75 + low * 1.0, 0, .5) * np.clip(low * 1.8 - .7, 0, 1); run = np.clip(noise(38, 2, 13) * .6 - .15, 0, 1) * np.clip(1.1 - low, .2, 1)
c = np.array([.735, .728, .690])[None, None] * (1 + noise(4, 3, 14) * .030 + noise(16, 60, 15) * .014)[..., None]; c = c * (1 - .20 * edge[..., None]) * (1 - .10 * crease[..., None] - .12 * fold[..., None])
for amount, tone in ((run * .30, (.46, .44, .37)), (np.clip(splash * 1.5, 0, .55), (.30, .235, .165)), (mud * .74, (.285, .225, .155))): c = c * (1 - amount[..., None]) + np.array(tone) * amount[..., None]
Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype('uint8')).save(os.path.join(OUT, 'Bale_Color.png'), optimize=True); Image.fromarray(((n * .5 + .5) * 255 + .5).astype('uint8')).save(os.path.join(OUT, 'Bale_Normal.png'), optimize=True); print('만들었다', OUT)
