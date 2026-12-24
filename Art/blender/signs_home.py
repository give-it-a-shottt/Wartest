"""signs_home.py <글꼴 폴더> <출력 폴더> : 우리 동네의 글씨와 그림 한 장(HomeSigns 2048 x 1024). 상호와 이름은 모두 지어낸 것이다. Pillow와 numpy가 필요하다.

칸(왼쪽 위에서): 시장 아치 2048x256 / 빌라 이름 1024x128, 상인회 현수막 1024x128 / 201호 256x256, 대피소 안내 384x256, 문에 붙인 쪽지 512x256, 사람 찾는 전단 448x256, 달력 448x256
/ 굴다리 벽화 1024x384 / 차양 줄무늬 세 줄 1024x128씩"""
import sys, os, math, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
F, OUT = sys.argv[1], sys.argv[2]; rng = np.random.default_rng(23); K = 2; N, M = 2048, 1024
FILES = dict(han="BlackHanSans-Regular.ttf", do="DoHyeon-Regular.ttf", jua="Jua-Regular.ttf", pen="NanumPenScript-Regular.ttf", noto="NotoSansKR_wght.ttf")
def font(n, s, w=700):
    f = ImageFont.truetype(os.path.join(F, FILES[n]), int(s))
    if n == "noto": f.set_variation_by_axes([w])
    return f
sheet = np.zeros((M, N, 3), np.float32)
def noise(h, w, r): a = rng.normal(0, 1, (h, w)); a = np.asarray(Image.fromarray(((a - a.min()) / np.ptp(a) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32); return (a - a.mean()) / (a.std() + 1e-6)
def put(im, x, y, w, h, dirt=.5, edge=True):
    a = np.asarray(im.convert("RGB").resize((w, h), Image.LANCZOS), np.float32) / 255; t = np.linspace(0, 1, h)[:, None]; streak = np.convolve(noise(1, w, 1.4)[0], np.ones(9) / 9, "same"); a = a * (1 - dirt * (.30 * np.clip(streak, 0, 1)[None] * (1 - t) ** .7 + .25 * np.clip(noise(h, w, 9) * .3, 0, 1)))[..., None]; a = a + (np.array((.55, .52, .47)) - a) * (.12 * dirt * t)[..., None]
    if edge: e = np.minimum(np.minimum(np.arange(w)[None], np.arange(w)[None, ::-1]), np.minimum(np.arange(h)[:, None], np.arange(h)[::-1, None])); a *= (.7 + .3 * np.clip(e / 4., 0, 1))[..., None]
    sheet[y:y + h, x:x + w] = a
def card(w, h, bg): im = Image.new("RGB", (w * K, h * K), bg); return im, ImageDraw.Draw(im)
def text(d, x, y, t, n, s, c, a="mm", w=700): d.text((x * K, y * K), t, font=font(n, s * K, w), fill=c, anchor=a)

im, d = card(2048, 256, (24, 92, 70)); d.rectangle((10 * K, 10 * K, 2038 * K, 246 * K), outline=(240, 226, 180), width=6 * K); text(d, 1024, 118, "새터시장", "han", 190, (250, 240, 206)); text(d, 330, 128, "어서 오세요", "jua", 74, (246, 200, 70)); text(d, 1718, 128, "없는 것 빼고 다 있음", "jua", 56, (246, 200, 70)); put(im, 0, 0, 2048, 256, .8)
im, d = card(1024, 128, (108, 104, 98)); [text(d, 512 + k, 66 + k, "행 운 빌 라", "noto", 84, c, w=800) for k, c in ((3, (60, 57, 53)), (0, (206, 198, 180)))]; put(im, 0, 256, 1024, 128, .6)
im, d = card(1024, 128, (240, 236, 224)); text(d, 512, 48, "전쟁이 끝나면 꼭 다시 문 엽니다", "do", 62, (170, 30, 26)); text(d, 512, 102, "새터시장 상인 일동", "noto", 26, (50, 50, 50)); put(im, 1024, 256, 1024, 128, .5)
im, d = card(256, 256, (62, 66, 64)); d.rounded_rectangle((28 * K, 62 * K, 228 * K, 194 * K), 12 * K, fill=(214, 206, 184), outline=(120, 112, 96), width=4 * K); text(d, 128, 126, "201", "noto", 92, (48, 46, 42), w=800); put(im, 0, 384, 256, 256, .4, False)
im, d = card(384, 256, (232, 236, 230)); d.rectangle((0, 0, 384 * K, 62 * K), fill=(26, 112, 72)); text(d, 192, 31, "주민 대피소", "noto", 40, (255, 255, 255), w=800); text(d, 192, 112, "새터초등학교 체육관", "noto", 32, (30, 32, 34)); text(d, 192, 160, "물 · 담요 · 약 있습니다", "noto", 25, (60, 62, 64), w=500); text(d, 192, 212, "셋째 날부터 자리가 없습니다", "pen", 38, (180, 30, 30)); put(im, 256, 384, 384, 256, .5)
im, d = card(512, 256, (238, 226, 176)); [d.line((20 * K, y * K, 492 * K, y * K), fill=(206, 190, 136), width=K) for y in range(64, 250, 46)]
for i, t in enumerate(["현우야.", "열쇠는 늘 두던 데 있다.", "두드려도 된다. 안 잔다.", "밥부터 먹자.            엄마"]): text(d, 30, 40 + i * 47, t, "pen", 50, (36, 40, 70), "lm")
put(im, 640, 384, 512, 256, .15); im, d = card(448, 256, (244, 243, 238)); text(d, 224, 34, "사람을 찾습니다", "han", 44, (176, 24, 20)); d.rectangle((26 * K, 66 * K, 150 * K, 222 * K), fill=(150, 152, 156)); d.ellipse((62 * K, 88 * K, 114 * K, 152 * K), fill=(96, 98, 102)); d.pieslice((40 * K, 158 * K, 136 * K, 286 * K), 180, 360, fill=(96, 98, 102)); d.rectangle((26 * K, 222 * K, 150 * K, 256 * K), fill=(244, 243, 238))
for i, t in enumerate(["첫날 저녁 강변에서", "헤어졌습니다.", "빨간 가방, 일곱 살.", "보신 분은 시장 약국으로"]): text(d, 170, 92 + i * 38, t, "noto", 24, (30, 32, 34), "lm", 500)
put(im, 1152, 384, 448, 256, .5); im, d = card(448, 256, (248, 247, 242)); text(d, 224, 30, "10월", "han", 44, (30, 80, 60))
for i in range(31): x, y = 40 + (i + 3) % 7 * 61, 76 + (i + 3) // 7 * 38; text(d, x, y, str(i + 1), "noto", 24, (190, 40, 36) if (i + 3) % 7 == 0 else (50, 52, 54), w=500); (d.ellipse(((x - 19) * K, (y - 18) * K, (x + 19) * K, (y + 18) * K), outline=(200, 30, 30), width=3 * K) if i == 17 else None)
text(d, 104, 76, "현우 오는 날 →", "pen", 29, (200, 30, 30)); put(im, 1600, 384, 448, 256, .1)
# 굴다리 벽화: 아이들이 그린 강과 동네
im, d = card(1024, 384, (150, 190, 206)); d.ellipse((60 * K, 30 * K, 170 * K, 140 * K), fill=(246, 206, 84)); [d.line((115 * K, 85 * K, (115 + math.cos(a) * 96) * K, (85 + math.sin(a) * 96) * K), fill=(246, 206, 84), width=5 * K) for a in np.arange(0, 6.3, .52)]
d.polygon([(0, 384 * K), (0, 230 * K), (220 * K, 170 * K), (420 * K, 236 * K), (640 * K, 160 * K), (860 * K, 226 * K), (1024 * K, 186 * K), (1024 * K, 384 * K)], fill=(96, 150, 92)); d.rectangle((0, 300 * K, 1024 * K, 384 * K), fill=(70, 128, 176)); [d.arc(((x) * K, (316 + (x // 40 % 3) * 18) * K, (x + 46) * K, (336 + (x // 40 % 3) * 18) * K), 180, 360, fill=(226, 236, 240), width=4 * K) for x in range(0, 1024, 58)]
for x, w, h, c, r in ((250, 90, 80, (226, 150, 120), (170, 50, 44)), (372, 76, 104, (240, 224, 180), (60, 90, 150)), (478, 100, 74, (186, 210, 170), (120, 70, 40)), (610, 80, 96, (232, 190, 204), (90, 60, 120))): d.rectangle((x * K, (292 - h) * K, (x + w) * K, 292 * K), fill=c); d.polygon([((x - 10) * K, (292 - h) * K), ((x + w / 2) * K, (292 - h - 42) * K), ((x + w + 10) * K, (292 - h) * K)], fill=r); d.rectangle(((x + w * .4) * K, 256 * K, (x + w * .62) * K, 292 * K), fill=(90, 62, 44)); d.rectangle(((x + 10) * K, (302 - h) * K, (x + 30) * K, (322 - h) * K), fill=(250, 246, 214))
for x, s, c in ((742, 1., (220, 80, 70)), (784, .8, (70, 100, 180)), (816, .62, (240, 180, 60))): d.ellipse(((x - 14 * s) * K, (292 - 86 * s) * K, (x + 14 * s) * K, (292 - 58 * s) * K), fill=(244, 214, 186)); d.polygon([(x * K, (292 - 62 * s) * K), ((x - 20 * s) * K, 292 * K), ((x + 20 * s) * K, 292 * K)], fill=c)
text(d, 640, 62, "우리 동네 우리 강", "jua", 70, (250, 250, 244)); text(d, 900, 126, "새터초 3학년 2반", "jua", 28, (250, 250, 244)); put(im, 0, 640, 1024, 384, 1.1, False)
for i, (a, b) in enumerate((((44, 96, 160), (236, 234, 224)), ((36, 122, 78), (236, 234, 224)), ((190, 52, 40), (240, 214, 120)))): im, d = card(1024, 128, b); [d.rectangle((x * K, 0, (x + 32) * K, 128 * K), fill=a) for x in range(0, 1024, 64)]; put(im, 1024, 640 + i * 128, 1024, 128, 1., False)
Image.fromarray((np.clip(sheet, 0, 1) * 255).astype(np.uint8)).save(os.path.join(OUT, "HomeSigns_Color.png")); print("ok")


def plain(out):
    """집 안의 벽지(Paper)와 매끈한 칠(Plain). 벽지는 옅은 줄과 작은 꽃무늬"""
    import numpy as np
    from PIL import Image as I
    n = 1024; y, x = np.mgrid[0:n, 0:n] / n; r = np.random.default_rng(4); grain = r.normal(0, 1, (n, n))
    stripe = .5 + .5 * np.sin(x * 2 * np.pi * 16); flower = np.zeros((n, n))
    for j in range(8):
        for i in range(8):
            cx, cy = (i + .5 * (j % 2) + .25) / 8, (j + .5) / 8; dx = (x - cx + .5) % 1 - .5; dy = (y - cy + .5) % 1 - .5; d = np.hypot(dx, dy) * 8; a = np.arctan2(dy, dx); flower = np.maximum(flower, np.clip((.16 + .07 * np.cos(5 * a) - d) * 30, 0, 1))
    h = .25 * stripe + .8 * flower; v = .93 - .022 * stripe - .05 * flower + .006 * grain; col = np.stack([v, v * (1 - .02 * flower), v * (1 - .05 * flower)], -1)
    def save(name, a): I.fromarray((np.clip(a, 0, 1) * 255 + .5).astype("uint8")).save(f"{out}/{name}.png")
    def bump(h, k): gx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * k; gy = (np.roll(h, 1, 0) - np.roll(h, -1, 0)) * k; m = np.stack([-gx, -gy, np.ones_like(h)], -1); return m / np.linalg.norm(m, axis=-1, keepdims=True) * .5 + .5
    save("Paper_Color", col); save("Paper_Normal", bump(h + .05 * grain, .5)); flat = np.ones((256, 256)); g2 = r.normal(0, 1, (256, 256)); save("Plain_Color", np.repeat((.95 + .006 * g2)[..., None], 3, -1)); save("Plain_Normal", bump(g2 * .02, .5))
    for name, like, size in (("Paper", "Plaster", n), ("Plain", "Canvas", 256)):
        m = np.asarray(I.open(f"{out}/{like}_Mask.png").convert("RGBA")).reshape(-1, 4); q = np.median(m, 0); print(name, like, m.mean(0).round(), q); I.fromarray(np.broadcast_to(q.astype("uint8"), (size, size, 4)).copy(), "RGBA").save(f"{out}/{name}_Mask.png")


if __name__ == "__main__":
    import sys as _s
    plain(_s.argv[2])
