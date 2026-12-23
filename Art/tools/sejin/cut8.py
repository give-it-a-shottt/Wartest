"""cut8.py <시트.png> <4배 확대본.png> <출력 폴더> : 8방향 그림을 한 명씩 투명 배경으로 자른다. 발바닥 높이와 크기를 똑같이 맞춘다."""
import sys, numpy as np
from PIL import Image
from rembg import new_session, remove
from scipy import ndimage as nd
Image.MAX_IMAGE_PIXELS = None
src, big4, out = sys.argv[1:4]; im = Image.open(src).convert('RGB'); K = im.width / 2576; UP = Image.open(big4).convert('RGB'); UY = int(.20 * im.height) * 4
views = {'F': (30, 415), 'FL': (425, 755), 'R': (780, 942), 'BR': (978, 1292), 'B': (1308, 1672), 'BL': (1680, 1972), 'L': (2005, 2175), 'FR': (2205, 2540)}; top, bottom = 335, 1172
W, H, FEET = 2048, 3240, 3160; TALL = float(sys.argv[4]) if len(sys.argv) > 4 else 2927            # 머리 끝에서 발바닥까지의 픽셀 수
session = new_session('isnet-general-use')
def matte(box):
    full = im.crop([int(v * K) for v in box]); best = np.zeros((full.height, full.width)); weight = np.zeros_like(best)
    for lo, hi, mid in [(0, 1, None), (.6, 1, .82), (0, .3, None)]:                                # 전신, 군화 가까이, 머리 가까이
        y0, y1 = int(full.height * lo), int(full.height * hi); part = full.crop((0, y0, full.width, y1)); side = max(part.size) + 40; page = Image.new('RGB', (side, side), (146, 140, 134)); at = ((side - part.width) // 2, (side - part.height) // 2); page.paste(part, at)
        m = np.asarray(remove(page.resize((side * 2, side * 2), Image.LANCZOS), session=session, only_mask=True).resize((side, side), Image.LANCZOS)).astype(float) / 255; m = m[at[1]:at[1] + part.height, at[0]:at[0] + part.width]; y = np.arange(part.height) + y0; ramp = np.ones(part.height)
        if mid: ramp = 30 * np.clip((y - full.height * mid) / (full.height * .03), 0, 1)
        elif hi < 1: ramp = 30 * np.clip((full.height * .16 - y) / (full.height * .03), 0, 1)
        best[y0:y1] += m * ramp[:, None]; weight[y0:y1] += ramp[:, None]
    return full, best / weight
got = {}
for name, (a, b) in views.items():
    crop, m = matte((a, top, b, bottom)); q = np.asarray(crop, float); skin = nd.gaussian_filter(q[..., 0] - q[..., 2], 1.2) > 26; skin[int(crop.height * .20):] = False; lab, n = nd.label(skin); big = [i for i in range(1, n + 1) if (lab == i).sum() > 150]; m = np.maximum(m, np.isin(lab, big) * 1.)          # 뒷목 살은 배경색과 달라서 색으로 찾는다
    fg = m > .5; yy = np.arange(crop.height)[:, None] / crop.height; mid = int(np.nonzero(fg[:int(crop.height * .10)])[1].mean()); neck = (yy > .07) & (yy < .20) & (np.abs(np.arange(crop.width)[None] - mid) < 34); toe = yy > .95
    paper = np.array([np.median(np.concatenate([q[y][:6], q[y][-6:]]), 0) for y in range(crop.height)])[:, None]; differs = nd.binary_opening(np.abs(nd.gaussian_filter(q, (.7, .7, 0)) - paper).max(2) > 20, iterations=1)          # 배경 종이와 다른 색만 사람이다
    m = np.maximum(m, (nd.binary_closing(np.pad(fg, 30), np.ones((25, 1)))[30:-30, 30:-30] & neck & differs) * 1.); m = np.maximum(m, (nd.binary_closing(np.pad(fg, 30), np.ones((1, 19)))[30:-30, 30:-30] & toe) * 1.)          # 깃 안쪽 그늘과, 구두코에 겹친 무늬 때문에 생긴 틈을 메운다
    fg = m > .5; lab, n = nd.label(fg); area = nd.sum(fg, lab, range(1, n + 1)); fg = np.isin(lab, 1 + np.nonzero(area > area.max() * .04)[0]); solid = nd.binary_closing(fg, iterations=2); m = np.where(nd.binary_erosion(solid, iterations=2), 1., m); fg |= solid; m = m * nd.binary_dilation(fg, iterations=2); got[name] = (crop, m, fg, a); ys, xs = np.nonzero(fg); print(name, '높이', ys.max() - ys.min(), '폭', xs.max() - xs.min(), 'y', ys.min(), ys.max(), flush=True)
tall = np.median([np.ptp(np.nonzero(g[2])[0]) for g in got.values()]); s = TALL / tall; print('배율', round(s, 4), '키', tall)
for name, (crop, m, fg, a) in got.items():
    k = TALL / np.ptp(np.nonzero(fg)[0]) if '--each' in sys.argv else s; size = (round(crop.width * k), round(crop.height * k)); al = Image.fromarray((np.clip((nd.gaussian_filter(m, .7) - .5) * 2.2 + .4, 0, 1) * 255).astype(np.uint8)).resize(size, Image.BICUBIC); x0, y0 = int(a * K), int(top * K)
    hi = UP.crop((x0 * 4, y0 * 4 - UY, (x0 + crop.width) * 4, y0 * 4 - UY + crop.height * 4)).resize(size, Image.LANCZOS); hi = np.asarray(hi); core = np.asarray(Image.fromarray(nd.binary_erosion(fg, iterations=1)).resize(size, Image.BILINEAR)) > 0; core = nd.binary_erosion(core, iterations=3); idx = nd.distance_transform_edt(~core, return_distances=False, return_indices=True); big = Image.fromarray(hi[idx[0], idx[1]]); ys, xs = np.nonzero(fg)
    page = Image.new('RGBA', (W, H), (0, 0, 0, 0)); big.putalpha(al); page.paste(big, (W // 2 - round((xs.min() + xs.max()) / 2 * k), FEET - round(ys.max() * k))); page.save(f'{out}/{name}.png')
