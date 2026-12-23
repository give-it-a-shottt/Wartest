"""notice.py <출력 폴더> : 생활관 벽에 붙은 훈련 일정표 그림. 글꼴은 Pretendard(SIL 오픈 폰트 라이선스)를 쓴다.
부대 이름은 넣지 않는다. 실행: python notice.py <폴더>  (Pillow와 numpy 필요)"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
W, H = 724, 1024; F = os.environ.get("FONT_DIR", r"C:\Windows\Fonts")
font = lambda n, s: ImageFont.truetype(os.path.join(F, f"Pretendard-{n}.ttf"), s)
im = Image.new("RGB", (W, H), (226, 222, 208)); d = ImageDraw.Draw(im); ink = (38, 38, 42)
d.text((W / 2, 74), "동원훈련 일정", font=font("Bold", 60), fill=ink, anchor="mm")
d.text((W / 2, 128), "2박 3일", font=font("Medium", 30), fill=(90, 88, 86), anchor="mm")
rows = [("1일차", [("13:00", "입소, 총기 확인"), ("15:00", "안보 교육"), ("17:30", "저녁 식사"), ("19:00", "야간 사격")]),
        ("2일차", [("06:30", "기상, 점호"), ("09:00", "진지 구축"), ("14:00", "시가지 전투 훈련"), ("19:00", "개인 정비")]),
        ("3일차", [("09:00", "장비 반납"), ("13:00", "마무리 교육"), ("17:00", "퇴소")])]
y = 176; x0, x1, x2, x3 = 44, 172, 320, W - 44; rh = 62
for day, items in rows:
    top = y
    for t, what in items:
        d.line((x1, y, x3, y), fill=(120, 118, 112), width=2); d.text(((x1 + x2) / 2, y + rh / 2), t, font=font("Medium", 30), fill=ink, anchor="mm"); d.text((x2 + 20, y + rh / 2), what, font=font("Medium", 32), fill=ink, anchor="lm"); y += rh
    d.rectangle((x0, top, x1, y), outline=(90, 88, 84), width=3, fill=(206, 203, 188)); d.text(((x0 + x1) / 2, (top + y) / 2), day, font=font("SemiBold", 32), fill=ink, anchor="mm"); d.rectangle((x0, top, x3, y), outline=(90, 88, 84), width=3)
d.line((x2, 176, x2, y), fill=(120, 118, 112), width=2)
# 누군가 빨간 펜으로 퇴소에 동그라미를 쳐 놓았다
rng = np.random.default_rng(3); cx, cy = x2 + 56, y - rh / 2; pts = [(cx + (74 + 5 * np.sin(a * .5)) * np.cos(a) + rng.normal(0, .8), cy + (30 + 3 * np.cos(a)) * np.sin(a) + rng.normal(0, .8)) for a in np.linspace(-.6, 6.5, 70)]
d.line(pts, fill=(176, 36, 32), width=5, joint="curve"); d.text((x2 + 160, cy), "집!!", font=font("SemiBold", 40), fill=(176, 36, 32), anchor="lm")
d.text((W / 2, y + 54), "사격 중에는 휴대폰을 생활관에 두고 이동", font=font("SemiBold", 30), fill=ink, anchor="mm"); d.text((W / 2, y + 98), "당번은 문단속을 하고 마지막에 나온다", font=font("Medium", 27), fill=(70, 68, 66), anchor="mm")
a = np.asarray(im.filter(ImageFilter.GaussianBlur(.6)), np.float32)
g = rng.normal(0, 1, (H, W)); g = np.asarray(Image.fromarray(((g - g.min()) / np.ptp(g) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32); a += (g - g.mean())[..., None] * .10
yy, xx = np.mgrid[0:H, 0:W]; a *= (1 - .10 * np.exp(-((np.minimum(np.minimum(xx, W - xx), np.minimum(yy, H - yy))) / 22.) ** 1))[..., None]          # 가장자리의 때
for c in ((26, 26), (W - 26, 26), (26, H - 26), (W - 26, H - 26)): a *= (1 - .75 * np.exp(-(((xx - c[0]) ** 2 + (yy - c[1]) ** 2) / 60.)))[..., None]                 # 압정
Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(os.path.join(sys.argv[1], "Notice_Color.png")); print("Notice_Color.png")
