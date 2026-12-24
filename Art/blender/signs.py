"""signs.py <글꼴 폴더> <출력 폴더> : 시가지의 간판 한 장(Signs)과 벽과 길에 칠한 글씨 한 장(Marks).
상호는 모두 지어낸 것이고, 글꼴은 SIL 오픈 폰트 라이선스(Black Han Sans, Do Hyeon, Jua, 나눔손글씨 펜, Noto Sans KR)다. Pillow와 numpy가 필요하다.

Signs 2048 x 2048, 위에서부터: 가로 간판 114px 12줄 x 3칸, 세로 간판 340px 18칸, 현수막 102px 2줄, 나머지 136px는 표지판 8칸
Marks 2048 x 1024, 투명도에 모양: 위 512px에 숫자 0~9와 '동', 단지 무늬(12칸), 아래 512px에 길 글씨 8칸
"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
F, OUT = sys.argv[1], sys.argv[2]; rng = np.random.default_rng(11); N = 2048; K = 2            # 두 배로 그려서 줄인다
FILES = dict(han="BlackHanSans-Regular.ttf", do="DoHyeon-Regular.ttf", jua="Jua-Regular.ttf", pen="NanumPenScript-Regular.ttf", noto="NotoSansKR_wght.ttf")
def font(n, s, w=800):
    f = ImageFont.truetype(os.path.join(F, FILES[n]), int(s))
    if n == "noto": f.set_variation_by_axes([w])
    return f
def fit(d, text, n, s, wide, w=800):
    f = font(n, s, w)
    while d.textlength(text, font=f) > wide: s *= .95; f = font(n, s, w)
    return f
def noise(h, w, r):
    a = rng.normal(0, 1, (h, w)); a = np.asarray(Image.fromarray(((a - a.min()) / np.ptp(a) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32); return (a - a.mean()) / (a.std() + 1e-6)
def aged(im, dirt=.5):
    """비와 먼지에 바랜 판: 위에서 흘러내린 때, 가장자리의 그늘"""
    a = np.asarray(im.convert("RGB"), np.float32) / 255; h, w = a.shape[:2]; y = np.linspace(0, 1, h)[:, None]
    streak = noise(1, w, 0 if w < 50 else 1.6)[0]; streak = np.convolve(streak, np.ones(9) / 9, "same"); run = np.clip(streak * .9, 0, 1)[None] * (1 - y) ** .7; blot = np.clip(noise(h, w, 9) * .16, -.2, .3)
    a = a * (1 - dirt * (.34 * run + .30 * np.clip(blot, 0, 1)))[..., None]; a = a + (np.array((.55, .52, .47)) - a) * (.10 + .10 * dirt * y)[..., None]
    e = np.minimum(np.minimum(np.arange(w)[None], np.arange(w)[None, ::-1]), np.minimum(np.arange(h)[:, None], np.arange(h)[::-1, None])); a *= (.62 + .38 * np.clip(e / 4., 0, 1))[..., None]; return a
sheet = np.zeros((N, N, 3), np.float32)
def put(im, x, y, w, h, dirt=.5): sheet[y:y + h, x:x + w] = aged(im.resize((w, h), Image.LANCZOS), dirt)

# (이름, 덧붙인 말, 글꼴, 바탕, 글자, 모양)  모양: plain 한 색, chip 왼쪽에 색 칸, led 어두운 판에 빛나던 글자, line 아래 띠
W, B = (244, 243, 238), (30, 32, 36); R, G, Y, U, O, P, T = (196, 38, 34), (28, 120, 66), (246, 196, 40), (26, 74, 150), (226, 108, 30), (112, 62, 140), (20, 128, 132)
shops = [("온편의점", "24시", "han", U, W, "line"), ("행복한약국", "약", "noto", W, G, "chip"), ("김밥하루", "분식 · 도시락", "jua", Y, (120, 40, 20), "plain"),
 ("바른수학", "초 · 중 · 고", "do", W, U, "chip"), ("별빛커피", "coffee", "jua", (52, 36, 28), (240, 222, 190), "led"), ("한결치과", "임플란트 · 교정", "noto", W, T, "line"),
 ("새봄부동산", "매매 · 전세 · 월세", "han", R, W, "plain"), ("달빛노래연습장", "지하 1층", "han", P, Y, "led"), ("순두부 콩마을", "아침 식사 됩니다", "do", (92, 46, 22), W, "plain"),
 ("톡톡영어", "", "jua", O, W, "plain"), ("헤어 봄날", "커트 · 펌 · 염색", "noto", B, (236, 210, 170), "led"), ("크린빨래방", "셀프 24시", "do", T, W, "line"),
 ("한빛문구", "복사 · 제본", "jua", W, O, "chip"), ("청룡태권도", "품새 · 겨루기", "han", U, Y, "plain"), ("도레미 피아노", "", "jua", W, P, "line"),
 ("삼겹한상", "숯불구이", "han", B, R, "led"), ("보름달족발", "보쌈 · 막국수", "do", Y, B, "plain"), ("두마리네 치킨", "포장 · 배달", "jua", R, Y, "plain"),
 ("밀밭베이커리", "매일 아침 굽습니다", "do", (232, 214, 180), (96, 56, 30), "plain"), ("밝은날안경", "", "noto", W, R, "chip"), ("으뜸휴대폰", "번호이동 · 기기변경", "han", (240, 90, 30), W, "line"),
 ("곁에 동물병원", "예방접종 · 미용", "jua", G, W, "plain"), ("중화요리 청해루", "짜장 · 짬뽕", "han", R, Y, "line"), ("몰입 스터디카페", "", "noto", B, W, "led"),
 ("단단 헬스", "PT · 필라테스", "han", B, Y, "led"), ("엄마손반찬", "국 · 찌개 · 김치", "jua", W, R, "line"), ("오월의 꽃", "꽃다발 · 화분", "pen", (236, 226, 232), (150, 50, 90), "plain"),
 ("한우리정육식당", "국내산", "han", W, R, "chip"), ("동해횟집", "활어 · 매운탕", "do", U, W, "line"), ("은하분식", "떡볶이 · 순대 · 튀김", "do", O, W, "plain"),
 ("튼튼소아청소년과", "", "noto", W, O, "chip"), ("서른내과", "건강검진", "noto", W, U, "line"), ("고요독서실", "남 · 여 분리", "do", G, W, "plain"),
 ("한빛마을 분양사무소", "", "noto", (226, 222, 210), (60, 70, 90), "plain"), ("만물철물", "전기 · 설비 · 열쇠", "han", (40, 60, 50), Y, "plain"), ("싱싱과일", "", "jua", G, Y, "plain")]
w, h = 682, 114
for i, (name, sub, f, bg, fg, kind) in enumerate(shops):
    im = Image.new("RGB", (w * K, h * K), bg); d = ImageDraw.Draw(im); x0, wide = 26, w - 52
    if kind == "chip": d.rectangle((0, 0, 104 * K, h * K), fill=fg); d.text((52 * K, 57 * K), name[0], font=font("han", 74 * K), fill=bg, anchor="mm"); x0, wide = 128, w - 150
    if kind == "line": d.rectangle((0, 94 * K, w * K, h * K), fill=fg if fg != W else tuple(int(c * .6) for c in bg))
    if kind == "led": d.rectangle((5 * K, 5 * K, (w - 5) * K, (h - 5) * K), outline=tuple(int(c * .5 + 40) for c in bg), width=3 * K)
    part = .66 if sub else 1.; ft = fit(d, name, f, 84 * K, wide * part * K); cy = 50 if kind == "line" else 57; d.text((x0 * K, cy * K), name, font=ft, fill=fg, anchor="lm") if sub else d.text(((x0 + wide / 2) * K, cy * K), name, font=ft, fill=fg, anchor="mm")
    if sub: e = d.textlength(name, font=ft) / K + x0 + 22; fs = fit(d, sub, "noto", 34 * K, (w - 18 - e) * K, 600); d.text((e * K, (cy + 14) * K), sub, font=fs, fill=tuple(int(a * .75 + b * .25) for a, b in zip(fg, bg)), anchor="lm")
    put(im, (i % 3) * w, (i // 3) * h, w, h, rng.uniform(.3, .9))

tall = [("약국", G, W), ("수학", U, W), ("치과", W, T), ("PC방", B, Y), ("노래방", P, Y), ("카페", (60, 40, 30), W), ("미용실", W, P), ("내과", W, U), ("부동산", R, W), ("분식", O, W), ("호프", Y, R), ("세탁", T, W), ("태권도", U, Y), ("독서실", G, W), ("한의원", (110, 40, 30), W), ("안경", W, R), ("족발", Y, B), ("꽃집", (220, 120, 160), W)]
w, h = 113, 340
for i, (t, bg, fg) in enumerate(tall):
    im = Image.new("RGB", (w * K, h * K), bg); d = ImageDraw.Draw(im); n = len(t) if t != "PC방" else 2; rows = ["PC", "방"] if t == "PC방" else list(t); s = min(96, 290 / n)
    for k, ch in enumerate(rows): d.text((w * K / 2, (h / 2 + (k - (n - 1) / 2) * s * 1.02) * K), ch, font=font("han", (s if len(ch) == 1 else 62) * K), fill=fg, anchor="mm")
    d.rectangle((3 * K, 3 * K, (w - 3) * K, (h - 3) * K), outline=fg, width=2 * K); put(im, i * w, 1368, w, h, .6)

for i, (t, bg, fg, f) in enumerate([("새빛 시민 여러분, 꼭 다시 만납시다", (238, 236, 228), (30, 60, 130), "do"), ("대피 버스 타는 곳   남쪽 사거리   짐은 한 사람에 하나", (248, 208, 60), (150, 24, 20), "han")]):
    im = Image.new("RGB", (N * K, 102 * K), bg); d = ImageDraw.Draw(im); d.text((N * K / 2, 51 * K), t, font=fit(d, t, f, 76 * K, 1880 * K), fill=fg, anchor="mm"); put(im, 0, 1708 + i * 102, N, 102, .7)

# 표지판 8칸: 길 이름 둘, 버스 정류장, 속도, 버스 노선, 공사 가림막, 대피 안내문, 차 번호판
def plate(i, paint, bg):
    im = Image.new("RGB", (256 * K, 136 * K), bg); paint(ImageDraw.Draw(im)); put(im, i * 256, 1912, 256, 136, .35)
def road(name, en): return lambda d: (d.rectangle((4 * K, 4 * K, 252 * K, 132 * K), outline=W, width=3 * K), d.text((128 * K, 52 * K), name, font=fit(d, name, "noto", 46 * K, 224 * K), fill=W, anchor="mm"), d.text((128 * K, 100 * K), en, font=fit(d, en, "noto", 22 * K, 220 * K, 500), fill=W, anchor="mm"))
plate(0, road("새빛대로", "Saebit-daero"), (22, 70, 150)); plate(1, road("↑ 강변  9 km", "Riverside"), (18, 104, 62))
plate(2, lambda d: (d.rectangle((0, 0, 256 * K, 40 * K), fill=(26, 74, 150)), d.text((128 * K, 20 * K), "버스 정류장", font=font("noto", 26 * K), fill=W, anchor="mm"), d.text((128 * K, 86 * K), "새빛사거리", font=font("noto", 38 * K), fill=B, anchor="mm")), W)
plate(3, lambda d: (d.ellipse((72 * K, 12 * K, 184 * K, 124 * K), fill=W, outline=(200, 30, 30), width=13 * K), d.text((128 * K, 67 * K), "50", font=font("noto", 56 * K), fill=B, anchor="mm")), (90, 92, 94))
plate(4, lambda d: [d.text((14 * K, (14 + 20 * k) * K), t, font=font("noto", 14 * K, 500), fill=B) for k, t in enumerate(["52    새빛역 - 강변공원", "88    시청 - 한빛마을", "704   신도시 - 강 건너", "마을 3  단지 순환", "운행을 멈췄습니다"])], W)
plate(5, lambda d: (d.rectangle((0, 0, 256 * K, 136 * K), fill=(214, 218, 214)), d.rectangle((0, 96 * K, 256 * K, 136 * K), fill=(36, 116, 74)), d.text((128 * K, 48 * K), "안전 제일", font=font("han", 52 * K), fill=(36, 116, 74), anchor="mm")), W)
plate(6, lambda d: [d.text((128 * K, (24 + 29 * k) * K), t, font=fit(d, t, "noto", s * K, 236 * K, w_), fill=c, anchor="mm") for k, (t, s, w_, c) in enumerate([("주민 대피 안내", 30, 800, (170, 24, 20)), ("가스를 잠그고 문을 열어 두세요", 17, 600, B), ("버스는 남쪽 사거리에서 출발합니다", 17, 600, B), ("가족과 만날 곳을 정하세요", 17, 600, B)])], (236, 232, 214))
plate(7, lambda d: (d.rectangle((4 * K, 30 * K, 252 * K, 106 * K), fill=W, outline=(90, 90, 90), width=2 * K), d.text((128 * K, 67 * K), "00가 0000", font=font("noto", 50 * K, 700), fill=B, anchor="mm")), (60, 62, 64))
Image.fromarray(np.clip(sheet * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, "Signs_Color.png"))

# ---- 칠한 글씨: 색은 흰색, 투명도가 모양이다. 닳은 자국을 투명도에서 뺀다
a = Image.new("L", (N * K, 1024 * K), 0); d = ImageDraw.Draw(a); c = N / 12
for i, t in enumerate(list("0123456789") + ["동"]): d.text(((i + .5) * c * K, 256 * K), t, font=font("noto", (262 if i < 10 else 170) * K, 900), fill=255, anchor="mm")
cx, cy = 11.5 * c * K, 256 * K                                                                      # 단지 무늬: 잎 세 장
for k in range(3): q = Image.new("L", (400, 400), 0); ImageDraw.Draw(q).ellipse((150, 30, 250, 220), fill=255); q = q.rotate(120 * k, center=(200, 230)); a.paste(255, (int(cx - 200), int(cy - 230)), q)
def arrow(x, turn):
    m = lambda px, py: ((x + px) * K, (512 + py) * K)
    d.rectangle((*m(118, 210), *m(138, 490)), fill=255); d.polygon([m(128, 40), m(84, 220), m(172, 220)], fill=255)
    if turn: d.line([m(128, 400), m(128 + turn * 62, 300)], fill=255, width=22 * K); d.polygon([m(128 + turn * 110, 262), m(128 + turn * 36, 290), m(128 + turn * 84, 366)], fill=255)
arrow(0, 0); arrow(256, 1); arrow(512, -1)
def tall_text(x, t, size=236):
    im = Image.new("L", (256 * K, 256 * K), 0); e = ImageDraw.Draw(im); e.text((128 * K, 128 * K), t, font=fit(e, t, "noto", size * K, 236 * K, 900), fill=255, anchor="mm"); a.paste(im.resize((256 * K, 500 * K), Image.LANCZOS), (x * K, 518 * K))
tall_text(768, "50"); tall_text(1024, "천천"); tall_text(1280, "히"); tall_text(1536, "버스"); d.rectangle((1800 * K, 520 * K, 2040 * K, 1016 * K), fill=255)          # 마지막 칸은 줄을 칠할 때 쓰는 빈 칠
m = np.asarray(a.resize((N, 1024), Image.LANCZOS), np.float32) / 255; worn = noise(1024, N, 2.2) * .5 + noise(1024, N, 9) * .55; m[512:] *= np.clip(1.15 - .55 * np.clip(worn[512:] - .35, 0, 1.4), .0, 1); m[:512] *= np.clip(1.1 - .35 * np.clip(worn[:512] - .7, 0, 1), 0, 1)
g = np.clip(.86 + .05 * noise(1024, N, 1.2), 0, 1); Image.fromarray((np.dstack([g, g, g, np.clip(m, 0, 1)]) * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "Marks_Color.png")); print("signs", len(shops), len(tall))
