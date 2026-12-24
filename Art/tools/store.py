"""스팀 상점과 라이브러리 그림을 만든다. 바탕은 게임 안에서 찍은 Art/상점/바탕/*.jpg, 결과는 Art/상점/{한국어,영어}/*.png
쓰는 법: python Art/tools/store.py"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
BASE, OUT, FONT = os.path.join(ROOT, '상점', '바탕'), os.path.join(ROOT, '상점'), os.path.join(ROOT, 'fonts', 'BlackHanSans-Regular.ttf')
PAPER, AMBER = (242, 236, 222), (238, 178, 84)


def base(name, size, focus=(.5, .5), zoom=1.):
    """바탕에서 비율에 맞게 잘라 낸다. focus는 남길 가운데, zoom은 확대."""
    im = Image.open(os.path.join(BASE, f'art_day_{name}.jpg')).convert('RGB'); w, h = im.size; r = size[0] / size[1]
    cw, ch = (w, w / r) if w / h < r else (h * r, h); cw, ch = cw / zoom, ch / zoom
    x, y = min(max(focus[0] * w - cw / 2, 0), w - cw), min(max(focus[1] * h - ch / 2, 0), h - ch)
    return im.resize(size, Image.LANCZOS, (x, y, x + cw, y + ch))


def grade(im, shade=None):
    """대비를 올리고 어두운 곳은 푸르게, 밝은 곳은 따뜻하게. 가장자리와 글 자리는 어둡게."""
    a = np.asarray(im, np.float32) / 255; h, w = a.shape[:2]; a = np.clip(a, 0, 1) ** 1.12; a = a + (a - .5) * .32 * (1 - np.abs(a - .5) * 2)
    lum = a.mean(2, keepdims=True); a = a * (1 - (1 - lum) * np.array([.10, .04, -.06])) * (1 + lum * np.array([.10, .02, -.08]))
    y, x = np.mgrid[0:h, 0:w].astype(np.float32); d = np.hypot((x / w - .5) * 1.1, (y / h - .5) * 1.1); a *= (1 - np.clip(d - .38, 0, 1) * 1.1)[..., None]
    if shade is not None: a *= (1 - shade(x / w, y / h))[..., None]
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))


def words(lines, width):
    """[(글, 크기, 색, 자간)] 을 가운데 맞춰 한 장의 투명 그림으로. 가장 넓은 줄이 width가 된다."""
    k = 4; rows = []
    for text, size, color, gap in lines:
        f = ImageFont.truetype(FONT, size * k); w = sum(f.getlength(c) + gap * k for c in text) - gap * k; up, down = f.getbbox('가H')[1], f.getbbox('가H')[3]; row = Image.new('RGBA', (int(w) + 8, down - up + 8)); d = ImageDraw.Draw(row); x = 4
        for c in text: d.text((x, 4 - up), c, font=f, fill=color + (255,)); x += f.getlength(c) + gap * k
        rows.append(row)
    W = max(r.width for r in rows); space = int(lines[0][1] * k * .13); H = sum(r.height for r in rows) + space * (len(rows) - 1); im = Image.new('RGBA', (W, H)); y = 0
    for r in rows: im.alpha_composite(r, ((W - r.width) // 2, y)); y += r.height + space
    return im.resize((width, round(H * width / W)), Image.LANCZOS)


def put(im, logo, at):
    """글 뒤에 번진 그림자를 깔고 올린다. at은 가운데 자리 (0~1)."""
    im = im.convert('RGBA'); x, y = round(at[0] * im.width - logo.width / 2), round(at[1] * im.height - logo.height / 2); a = Image.new('L', im.size); a.paste(logo.getchannel('A'), (x, y)); r = max(2, im.width // 90)
    dark = Image.new('RGBA', im.size, (12, 10, 8, 0)); dark.putalpha(a.filter(ImageFilter.GaussianBlur(r)).point(lambda v: min(255, int(v * 1.5)))); im.alpha_composite(dark); im.alpha_composite(logo, (x, y)); return im.convert('RGB')


def left(x, y): return np.clip(.62 - x, 0, 1) * .75
def top(x, y): return np.clip(.46 - y, 0, 1) * 1.05


NAMES = {'한국어': ([('귀가', 200, PAPER, 6), ('THE WAY HOME', 46, AMBER, 7)], [('귀가', 200, PAPER, 6), ('THE WAY HOME', 46, AMBER, 7)]),
         '영어': ([('THE WAY', 100, PAPER, 5), ('HOME', 150, PAPER, 14)], [('THE WAY HOME', 100, PAPER, 6)])}
for lang, (stack, line) in NAMES.items():
    d = os.path.join(OUT, lang); os.makedirs(d, exist_ok=True); s = 1. if lang == '한국어' else 1.12
    def save(name, im): im.save(os.path.join(d, name + '.png'), optimize=True); print(lang, name, im.size)
    save('헤더_920x430', put(grade(base('wide', (920, 430), (.5, .56)), left), words(stack, int(330 * s)), (.30, .46)))
    save('작은캡슐_462x174', put(grade(base('wide', (462, 174), (.62, .60), 1.25), left), words(stack, int(190 * s) if lang == '한국어' else 200), (.33, .5)))
    save('메인캡슐_1232x706', put(grade(base('main', (1232, 706)), left), words(stack, int(440 * s)), (.31, .42)))
    save('세로캡슐_748x896', put(grade(base('tall', (748, 896)), top), words(stack, int(420 * s)), (.5, .19)))
    save('라이브러리_600x900', put(grade(base('cover', (600, 900)), top), words(stack, int(380 * s)), (.5, .17)))
    save('로고_투명', words(line if lang == '영어' else stack, 1280))
grade(base('hero', (3840, 1240))).save(os.path.join(OUT, '라이브러리히어로_3840x1240.png')); grade(base('main', (1438, 810))).save(os.path.join(OUT, '상점배경_1438x810.png'))
