"""cut_views.py <sheet.png> <out folder> <preview.png>
Cut the turnaround sheet into single figures on white: same scale, feet on the same line."""
import sys
import numpy as np
from PIL import Image, ImageFilter
from rembg import new_session, remove
from scipy import ndimage as nd

src, out, preview = sys.argv[1:4]
im = Image.open(src).convert('RGB')
K = im.width / 2576
views = {'F': (18, 392), 'FR': (410, 735), 'R': (745, 915), 'BR': (950, 1270), 'B': (1278, 1650), 'BL': (1655, 1975), 'L': (2005, 2192)}
top, bottom = 388, 1118
S, W, H = 4, 2048, 3240
Image.MAX_IMAGE_PIXELS = None
UP = np.asarray(Image.open(sys.argv[4]).convert('RGB')); UY = int(.26 * im.height) * 4
session = new_session('isnet-general-use')


def matte(box):
    """The network sees 1024 px: the body comes from the whole figure, the dark boots from a close-up."""
    a, t, b, d = box
    full = im.crop([int(v * K) for v in box])
    best = np.zeros((full.height, full.width), float)
    weight = np.zeros_like(best)
    for lo, hi in [(0, 1), (.6, 1)]:
        y0, y1 = int(full.height * lo), int(full.height * hi)
        part = full.crop((0, y0, full.width, y1))
        side = max(part.size) + 40
        page = Image.new('RGB', (side, side), (146, 140, 134))
        at = ((side - part.width) // 2, (side - part.height) // 2)
        page.paste(part, at)
        m = np.asarray(remove(page.resize((side * 2, side * 2), Image.LANCZOS), session=session, only_mask=True).resize((side, side), Image.LANCZOS)).astype(float) / 255
        m = m[at[1]:at[1] + part.height, at[0]:at[0] + part.width]
        ramp = np.ones(part.height)
        if lo > 0:       # the close-up is only for the boots
            ramp = 30 * np.clip((np.arange(part.height) + y0 - full.height * .82) / (full.height * .03), 0, 1)
        best[y0:y1] += m * ramp[:, None]
        weight[y0:y1] += ramp[:, None]
    return full, best / weight


pages = []
for name, (a, b) in views.items():
    crop, m = matte((a, top, b, bottom))
    fg = m > .5
    parts, n = nd.label(fg)
    area = nd.sum(fg, parts, range(1, n + 1))
    fg = np.isin(parts, 1 + np.nonzero(area > area.max() * .04)[0])
    solid = nd.binary_closing(fg, iterations=2)
    m = np.where(nd.binary_erosion(solid, iterations=2), 1.0, m)     # nothing half-transparent inside
    fg |= solid
    m = m * nd.binary_dilation(fg, iterations=2)
    rgb = np.asarray(crop)
    size = (crop.width * S, crop.height * S)
    alpha = Image.fromarray((np.clip((nd.gaussian_filter(m, .7) - .5) * 2.2 + .4, 0, 1) * 255).astype(np.uint8)).resize(size, Image.BICUBIC)
    x0, y0 = int(a * K), int(top * K); hi = UP[y0 * 4 - UY:y0 * 4 - UY + size[1], x0 * 4:x0 * 4 + size[0]]
    core = np.asarray(Image.fromarray(nd.binary_erosion(fg, iterations=1)).resize(size, Image.BILINEAR)) > 0     # 가장자리 색을 바깥으로 번지게 해 배경색이 묻지 않게
    core = nd.binary_erosion(core, iterations=3); idx = nd.distance_transform_edt(~core, return_distances=False, return_indices=True); big = Image.fromarray(hi[idx[0], idx[1]])
    ys, xs = np.nonzero(fg)
    page = Image.new('RGBA', (W, H), (0, 0, 0, 0))
    big.putalpha(alpha); page.paste(big, (W // 2 - int((xs.min() + xs.max()) / 2 * S), H - 80 - int(ys.max() * S)))
    page.save(f'{out}/{name}.png')
    pages.append(page)
    print(name, 'height', (ys.max() - ys.min()) * S, 'width', (xs.max() - xs.min()) * S)

