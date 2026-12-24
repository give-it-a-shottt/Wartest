"""주인공이 고르는 다른 무기: 저격총, 기관총, 대전차 로켓 발사기와 탄두. 상표와 각인은 넣지 않는다.

원점은 소총(rifle.py)과 같다: 총열 중심선, 몸통 앞면. 권총 손잡이와 왼손 자리도 소총과 같은 곳에 두어
1인칭 팔 모델을 그대로 쥐게 한다. 조준선은 총열 중심에서 66 mm 위.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from rifle import *


def grip(mat, wide=1.0):
    g = loft("grip", [[((9.5 + 4.6 * (1 - abs(2 * t - 1) ** 2.2)) * wide * math.cos(a) * .001 * (1.0 + .10 * t), -(-157 - 26 * t + (16.5 + 2.5 * t) * math.sin(a) + 2.0 * math.sin(t * 9)) * .001, (-37 - 94 * t + (-4.5) * math.sin(a)) * .001)
                       for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)] for t in np.linspace(0, 1, 15)], mat); return bevel(g, .002, 3, 50)


def trigger_set(al, st):
    guard = [(-79, -40), (-84, -63), (-130, -65), (-139, -57), (-143, -40)]; inner = [(-140, -40), (-136, -55), (-129, -61.5), (-86.5, -60), (-82, -40)]
    return [prism("guard", guard + inner, 5.2, al, .9, 2), prism("trigger", [(-107, -36), (-108, -46), (-105.5, -54), (-103, -58.5), (-105.5, -59), (-110, -54), (-113, -46), (-116, -36)], 3.1, st, .9, 3)]


def rounded(w, top, bottom, u, n=28, p=.55):
    """모서리가 둥근 네모 단면"""
    c, h = (top + bottom) / 2, (top - bottom) / 2; return [(w * math.copysign(abs(math.cos(a)) ** p, math.cos(a)) * .001, -u * .001, (c + h * math.copysign(abs(math.sin(a)) ** p, math.sin(a))) * .001) for a in np.linspace(0, 2 * math.pi, n, endpoint=False)]


def tube_x(name, r, x0, x1, u, v, mat, seg=24, bev=.6):
    return rod(name, (-x0 * .001, -u * .001, v * .001), (-x1 * .001, -u * .001, v * .001), r, mat, seg, bev)


# ------------------------------------------------------------------ 저격총: 노리쇠를 당기는 긴 총과 조준경
def sniper():
    al, st, pl, bright, rub, gl = (slot(n) for n in ("aluminum", "steel", "polymer", "bright", "rubber", "glass")); P = []
    P.append(lathe("receiver", [(-208, 13), (-206, 16.5), (0, 16.5), (4, 15)], st, 40)); cut(P[-1], box("t", (-118, -30), (-2, 14), (-30, -4), st, 0)); P.append(lathe("boltbody", [(-119, 11.4), (-28, 11.4)], bright, 28))
    P.append(prism("chassis", [(12, -8), (14, -30), (-4, -36), (-82, -38), (-146, -40), (-196, -34), (-212, -20), (-212, 2), (-150, 4), (0, 0)], 15.5, al, 2.6, 3)); P += trigger_set(al, st); P.append(grip(pl))
    # 앞 덮개: 왼손이 쥐는 곳은 소총과 같은 두께
    fore = loft("fore", [rounded(24, 12, -22, 10), rounded(25.5, 14, -24, 26), rounded(25.5, 14, -24, 210), rounded(24, 13, -22, 330), rounded(20, 9, -17, 346)], pl); tools = []
    for i in range(6):
        for s in (-1, 1): tools.append(prism("t", [(222 + i * 18, -8), (232 + i * 18, -8), (232 + i * 18, 6), (222 + i * 18, 6)], (min(s * 20, s * 40), max(s * 20, s * 40)), pl, 0))
    cut(fore, join("tools", tools)); P.append(bevel(fore, .0006, 1, 45)); P.append(lathe("inside", [(200, 17), (335, 15)], bright, 24))
    P.append(lathe("barrel", [(2, 14.5), (60, 14), (120, 11.8), (640, 9.6), (642, 9)], st, 32))
    for k in range(6): a = math.radians(60 * k); P.append(rod("flute", (.0104 * math.cos(a), -.36, .0104 * math.sin(a)), (.0092 * math.cos(a), -.62, .0092 * math.sin(a)), 1.5, bright, 8, 0))
    br = lathe("brake", [(638, 9), (640, 13), (700, 13), (703, 11), (703, 5), (655, 5)], st, 36); tools = []
    for i in range(3): tools.append(box("t", (650 + i * 15, 658 + i * 15), (-5.5, 5.5), 30, st, 0))
    cut(br, join("tools", tools)); P.append(bevel(br, .0005, 1, 45))
    # 개머리판: 뼈대와 뺨받침, 어깨받침
    P.append(prism("stock", [(-206, 0), (-206, -22), (-250, -30), (-300, -52), (-420, -84), (-452, -86), (-452, 4), (-430, 8), (-250, 8)], 11, al, 3, 3)); cut(P[-1], prism("t", [(-262, -16), (-306, -36), (-410, -64), (-424, -58), (-424, -14), (-410, -8), (-268, -8)], 30, al, 5, 3)); bevel(P[-1], .001, 2, 50)
    P.append(loft("cheek", [rounded(k * 17, 40, 12, u, 24, .7) for u, k in ((-250, .7), (-256, .95), (-300, 1), (-388, 1), (-394, .8))], pl)); P.append(tube_x("knob", 6, -15, 15, -320, 16, st)); P.append(prism("butt", [(-452, 24), (-466, 20), (-476, -30), (-470, -84), (-464, -98), (-452, -96)], 16, rub, 4, 3))
    for i in range(8): P.append(box("rib", (-477, -466), (-88 + i * 13, -84 + i * 13), 11, rub, .8))
    # 받침 레일과 조준경 (중심 66 mm 위)
    P.append(prism("rail", [(6, 15), (6, 22), (-196, 22), (-196, 15)], 10.5, al, .6))
    for i in range(18): P.append(box("rail_tooth", (-190 + i * 10.8, -184.6 + i * 10.8), (21.5, 25), 10.5, al, .4))
    v = SIGHT; P.append(lathe("scope", [(-196, 15), (-196, 21.5), (-192, 22.5), (-150, 22.5), (-146, 20), (-120, 17), (-116, 15.2), (66, 15.2), (72, 17), (104, 27), (108, 28.5), (166, 28.5), (170, 27.5), (170, 24.5), (164, 24.5)], al, 44, v, close=False)); P.append(lathe("bell_in", [(-196, 18.5), (-140, 14)], rub, 32, v, close=False)); P.append(lathe("front_in", [(166, 24.6), (120, 19)], rub, 32, v, close=False))
    P.append(lathe("lens_front", [(158, .5), (156.5, 14), (153, 24.4)], gl, 32, v)); P.append(lathe("lens_back", [(-186, .5), (-184.5, 10), (-182, 18)], gl, 32, v))
    for k in range(26): a = 2 * math.pi * k / 26; P.append(rod("ring", (.0225 * math.cos(a), .152, v * .001 + .0225 * math.sin(a)), (.0225 * math.cos(a), .180, v * .001 + .0225 * math.sin(a)), 1.1, al, 6, 0))
    P.append(rod("turret", (0, .030, (v + 12) * .001), (0, .030, (v + 40) * .001), 13, al, 32, 1.2)); P.append(rod("turret2", (-.012, .030, v * .001), (-.038, .030, v * .001), 12, al, 32, 1.2)); P.append(rod("turret3", (.012, .030, v * .001), (.032, .030, v * .001), 14, al, 32, 1.2))
    for u in (-92, 34):
        P.append(lathe("clamp", [(u - 11, 18.5), (u - 10, 19.5), (u + 10, 19.5), (u + 11, 18.5)], al, 36, v)); P.append(box("clamp_foot", (u - 11, u + 11), (22, v - 14), 13, al, 1.2)); P += [tube_x("nut", 4.2, 12, 20, u + d, 31, st, 8, .5) for d in (-5, 5)]
    # 접어 둔 두 다리
    P.append(prism("bipod_head", [(292, -20), (292, -34), (322, -34), (326, -26), (322, -18)], 17, st, 1.6)); P += [rod("leg", (s * .013, -.300, -.034), (s * .010, -.140, -.040), 5.0, al, 16, .8) for s in (-1, 1)] + [rod("foot", (s * .010, -.140, -.040), (s * .0098, -.120, -.041), 6.6, rub, 16, 1.4) for s in (-1, 1)]
    body = join("Sniper", P)
    B = [rod("arm", (-.012, .1325, -.004), (-.034, .140, -.020), 4.4, bright, 16, .6), rod("arm2", (-.033, .1395, -.019), (-.052, .147, -.034), 4.0, bright, 16, .6)]; ball = lathe("ball", [(-11, .5), (-10, 5), (-6.5, 9), (0, 10.6), (6.5, 9), (10, 5), (11, .5)], pl, 20); ball.data.transform(Matrix.Translation((-.056, .150, -.0375))); B.append(ball); B.append(lathe("shroud", [(-236, 8), (-234, 12), (-208, 13.4), (-122, 11.6)], bright, 28)); bolt = join("Bolt", B)
    mt = slot("mag_metal"); M = [prism("mag", [(-14, -30), (-14, -88), (-20, -93), (-68, -93), (-73, -86), (-73, -30)], 10.8, mt, 1.6, 3), prism("floor", [(-11, -90), (-13, -98), (-72, -98), (-76, -90)], 12.6, mt, 1.2, 3)]; M += [prism("rib", [(u - 3, -44), (u + 3, -44), (u + 3, -86), (u - 3, -86)], 11.8, mt, .7) for u in (-28, -44, -60)]
    return dict(name="Sniper", parts=[body, bolt, join("Magazine", M)], muzzle=703)


# ------------------------------------------------------------------ 기관총: 띠 탄창과 두꺼운 총열
def machinegun():
    al, st, pl, bright, rub, br = (slot(n) for n in ("aluminum", "steel", "polymer", "bright", "rubber", "brass")); P = []
    P.append(prism("receiver", [(2, -30), (2, 20), (-206, 20), (-214, 12), (-214, -30), (-190, -38), (-84, -38), (-20, -34)], 19, st, 2.0, 3)); P.append(prism("cover", [(-6, 20), (-10, 34), (-30, 41), (-176, 41), (-196, 30), (-200, 20)], 20.5, st, 3, 3))
    for i in range(5): P.append(prism("cover_rib", [(-40 - i * 28, 38), (-40 - i * 28, 43.5), (-52 - i * 28, 43.5), (-52 - i * 28, 38)], 15, st, 1.0))
    P.append(prism("rail", [(-28, 40), (-28, 46), (-168, 46), (-168, 40)], 10, al, .6)); P += [box("tooth", (-162 + i * 10.4, -157 + i * 10.4), (45.5, 49), 10, al, .4) for i in range(13)]
    P.append(box("tray", (-112, -18), (12, 20), (17, 46), st, 1.0)); P.append(tube_x("latch", 5, -24, 24, -186, 28, st)); P.append(box("slot", (-150, -40), (-4, 4), (-20.4, -18.6), bright, .4)); P.append(prism("charge", [(-52, -2), (-52, 6), (-66, 6), (-66, -2)], (-40, -19), st, 1.2)); P += [tube_x("pin", 3.6, -20.2, 20.2, u, v, bright, 14, .4) for u, v in ((-14, -22), (-150, -28), (-196, -20))]
    P += trigger_set(al, st); P.append(grip(pl, 1.05)); P.append(prism("tang", [(-146, -34), (-186, -34), (-190, -44), (-176, -46), (-146, -44)], 10, pl, 3, 3))
    # 앞 덮개와 총열, 가스관, 손잡이
    fore = loft("fore", [rounded(25, 8, -23, 4), rounded(26.5, 11, -24.5, 18), rounded(26.5, 11, -24.5, 210), rounded(24, 9, -21, 224)], pl); tools = []
    for i in range(6): tools += [prism("t", [(36 + i * 28, -14), (54 + i * 28, -14), (54 + i * 28, -8), (36 + i * 28, -8)], (min(s * 22, s * 40), max(s * 22, s * 40)), pl, 0) for s in (-1, 1)]
    cut(fore, join("tools", tools)); P.append(bevel(fore, .0006, 1, 45)); P.append(lathe("barrel", [(-4, 17), (30, 17), (34, 14), (250, 13.4), (252, 11.4), (520, 10.2), (522, 9)], st, 36)); P += [lathe("fin", [(u, 13), (u + 1, 15.6), (u + 5, 15.6), (u + 6, 13)], st, 28) for u in range(228, 330, 11)]
    P.append(lathe("gas", [(210, 7), (212, 8.4), (386, 8.4), (390, 11), (420, 11), (424, 7)], st, 22, -22)); P.append(prism("gasblock", [(392, -14), (392, 12), (418, 12), (418, -14)], 10, st, 1.6)); P.append(lathe("hider", [(518, 9), (520, 12.4), (528, 12.6), (532, 11), (536, 12.6), (582, 12.6), (586, 10.6), (586, 5), (545, 5)], st, 32))
    for k in range(5): t = box("t", (542, 576), (4, 18), 1.9, st, 0); t.data.transform(Matrix.Rotation(math.radians(72 * k + 36), 4, "Y")); cut(P[-1], t)
    P.append(wire("carry", [(-.004, -.040, .018), (-.030, -.050, .036), (-.046, -.060, .060), (-.050, -.075, .066), (-.050, -.170, .066)], 4.2, st, 12)); P.append(rod("carry_grip", (-.050, -.085, .066), (-.050, -.185, .066), 10, pl, 20, 2.0))
    # 가늠쇠와 가늠자 (66 mm 위)
    P.append(prism("fs_base", [(436, 6), (440, 30), (446, 52), (462, 52), (468, 30), (472, 6)], 7, st, 1.4)); cut(P[-1], prism("t", [(446, 16), (452, 42), (457, 42), (463, 16)], 20, st, 1.2)); P.append(rod("post", (0, -.454, .050), (0, -.454, SIGHT * .001), 1.25, st, 12, .15)); P += [prism("ear", [(444, 50), (444, 64), (449, 75), (459, 75), (464, 64), (464, 50)], 1.3, st, .5, 2, x=s * 9.2) for s in (-1, 1)]; P.append(box("ear_base", (444, 464), (48, 53), 10.4, st, .8))
    P.append(prism("rs_base", [(-150, 44), (-152, 54), (-172, 54), (-176, 44)], 12, st, 1.2)); P += [box("rs", (-168, -164), (52, SIGHT + 3.5), (min(s * 3.2, s * 11), max(s * 3.2, s * 11)), st, .6) for s in (-1, 1)]; P.append(box("rs_low", (-167.2, -164.8), (52, SIGHT - 5), 11, st, .5)); P.append(tube_x("rs_knob", 5.5, 11, 17, -163, 56, st, 16))
    # 개머리판
    P.append(loft("stock", [rounded(w, t, b, u, 28, .6) for u, w, t, b in ((-210, 17, 17, -28), (-230, 16, 14, -26), (-300, 15, 10, -34), (-400, 18, 12, -84), (-458, 19, 13, -100))], pl)); cut(P[-1], prism("t", [(-300, -10), (-392, -44), (-420, -60), (-424, -14), (-410, -4), (-310, -2)], 40, pl, 5, 3)); bevel(P[-1], .001, 2, 50); P.append(prism("butt", [(-457, 15), (-470, 12), (-476, -44), (-470, -98), (-457, -102)], 18, rub, 3.4, 3))
    # 접은 두 다리
    P.append(prism("bipod_head", [(352, -26), (352, -40), (380, -40), (384, -30), (380, -24)], 15, st, 1.4)); P += [rod("leg", (s * .015, -.366, -.036), (s * .020, -.140, -.040), 4.6, st, 14, .6) for s in (-1, 1)]; P += [prism("foot", [(132, -46), (132, -34), (146, -34), (150, -46)], (min(s * 13, s * 27), max(s * 13, s * 27)), st, 1.0) for s in (-1, 1)]
    body = join("MachineGun", P)
    # 탄통과 띠: 왼쪽에 매단 천 주머니
    cv = slot("canvas"); M = [loft("pouch", [[(x * .001, -(-66 + z * k) * .001, v * .001) for x, z in [(44 * k * math.copysign(abs(math.cos(a)) ** .5, math.cos(a)), 52 * math.copysign(abs(math.sin(a)) ** .5, math.sin(a))) for a in np.linspace(0, 2 * math.pi, 28, endpoint=False)]] for v, k in ((-34, .80), (-42, .97), (-80, 1.02), (-120, 1.0), (-134, .90), (-137, .7))], cv)]
    M += [box("strap", (-66 + d - 8, -66 + d + 8), (-137, -36), 45.6, slot("rubber"), 1.0) for d in (-26, 26)]; M.append(box("lid", (-112, -20), (-42, -32), 36, slot("mag_metal"), 1.6))
    for i in range(7):
        a = i / 6; x, v = 44 - 8 * math.sin(a * 3.1), -30 + a * 44; c = [lathe("case", [(-98, 5.4), (-96, 5.8), (-60, 5.6), (-55, 4)], br, 14, v, x), lathe("bullet", [(-55, 3.8), (-46, 3), (-38, .6)], slot("copper"), 14, v, x), box("link", (-88, -74), (v - 6.6, v + 6.6), (x - 6.6, x + 6.6), slot("mag_metal"), 1.0)]
        M += c
    return dict(name="MachineGun", parts=[body, join("Magazine", M)], muzzle=586)


# ------------------------------------------------------------------ 대전차 로켓: 관과 나무 덮개, 뒤쪽 나팔, 앞에 끼운 탄두
def launcher():
    st, pl, wd, bright, rub, gl = (slot(n) for n in ("steel", "polymer", "wood", "bright", "rubber", "glass")); P = []
    P.append(lathe("tube", [(262, 20), (262, 24.5), (258, 25.5), (240, 25.5), (236, 23), (-420, 23), (-430, 26), (-470, 30), (-540, 47), (-560, 52), (-566, 52), (-566, 48), (-470, 24), (-420, 19)], st, 44, close=False))
    P.append(lathe("inside", [(262, 19.4), (-430, 19.4)], rub, 28, close=False))
    for a, b, r in ((14, 212, 26.4), (-392, -196, 31)):          # 나무 덮개: 왼손 자리와 어깨 위
        P.append(lathe("wrap", [(a, r - 3), (a + 4, r), (b - 4, r), (b, r - 3)], wd, 40)); P += [lathe("band", [(u, r + .2), (u + 1, r + 1.6), (u + 9, r + 1.6), (u + 10, r + .2)], st, 40) for u in (a + 8, b - 18)]
    P.append(prism("trigger_box", [(-60, -18), (-64, -36), (-80, -41), (-150, -41), (-186, -36), (-190, -18)], 13, st, 2, 3)); P += trigger_set(st, st); P.append(grip(pl)); P.append(prism("hammer", [(-184, -28), (-198, -26), (-204, -14), (-198, -12), (-188, -20)], 4, st, 1, 2))
    # 뒤쪽 손잡이, 어깨 받침, 멜빵 고리
    P.append(prism("rear_grip", [(-236, -26), (-240, -92), (-252, -98), (-266, -94), (-270, -26)], 11, pl, 5, 3)); P += [wire("sling", [(x * .001, -u * .001, v * .001) for x, v in ((-10, -24), (-13, -38), (13, -38), (10, -24))], 1.8, st) for u in (232, -404)]
    # 접이 가늠쇠와 가늠자, 왼쪽 광학 조준기
    P.append(box("fs_foot", (196, 214), (22, 32), 8, st, 1)); P.append(rod("fs", (0, -.205, .030), (0, -.205, SIGHT * .001), 1.4, st, 12, .2)); P += [prism("fs_ear", [(198, 30), (200, 66), (205, 74), (210, 66), (212, 30)], 1.4, st, .5, 2, x=s * 10) for s in (-1, 1)]; P.append(box("fs_bar", (198, 212), (28, 34), 11, st, .8))
    P.append(box("rs_foot", (-62, -34), (20, 36), 10, st, 1.2)); P += [box("rs", (-50, -46), (34, SIGHT + 5), (min(s * 4, s * 14), max(s * 4, s * 14)), st, .7) for s in (-1, 1)]; P.append(box("rs_low", (-49.2, -46.8), (34, SIGHT - 7), 14, st, .6))
    P.append(prism("optic", [(-84, 34), (-84, 66), (-40, 72), (20, 72), (28, 60), (28, 38), (-20, 30)], (30, 56), slot("aluminum"), 3, 3)); P.append(rod("eye", (.043, .080, .054), (.043, .128, .054), 13, rub, 24, 2.5)); P.append(rod("eye_glass", (.043, .127, .054), (.043, .1285, .054), 9, gl, 20, .2)); P.append(rod("lens", (.043, -.027, .055), (.043, -.030, .055), 12, gl, 20, .3)); P.append(box("optic_arm", (-60, -20), (10, 40), (22, 34), st, 1.4))
    body = join("Launcher", P)
    # 탄두: 앞이 뾰족한 원뿔과 가는 몸통. 날 때는 날개를 편다
    gr = slot("warhead"); W = [lathe("war", [(258, 19), (292, 20), (300, 26), (330, 41), (352, 43), (372, 42), (470, 17), (500, 9), (506, 5.5), (520, 5), (524, 1)], gr, 40), lathe("ring", [(346, 43.2), (348, 44.4), (358, 44.4), (360, 43.2)], bright, 40), lathe("motor", [(30, 14), (32, 18.4), (258, 18.4)], st, 28), lathe("fuse", [(498, 9.6), (506, 7.5), (522, 6.4), (530, 2.0)], bright, 20)]
    rocket = join("Rocket", W); fins = []
    for k in range(4):
        f = box("fin", (34, 92), (17, 62), .8, slot("bright"), .3); f.data.transform(Matrix.Rotation(math.radians(90 * k + 45), 4, "Y")); fins.append(f)
    return dict(name="Launcher", parts=[body, rocket, join("Fins", fins)], muzzle=262)


def paint(name, ob, size):
    """rifle.compose와 같은 방식에 유리, 나무, 천, 탄두 칠을 더한다"""
    for n in ("aluminum", "steel", "bright", "mag_metal", "polymer", "rubber", "brass", "copper", "glass", "wood", "canvas", "warhead"): slot(n)
    P = bake(ob, size, "position"); ids = np.rint(bake(ob, size, "id")[..., 0] * 64).astype(int); e = bake(ob, size, "edge", 8, radius=.0011); ao = bake(ob, size // 2, "ao", 24, distance=.05)[..., 0].repeat(2, 0).repeat(2, 1); convex = np.clip((1 - e[..., 0]) * 5.5, 0, 1) * smoothstep(.49, .53, e[..., 1]) * smoothstep(.45, .85, ao)
    big, mid, fine, grain = noise3(P, .11, 3.2, 1), noise3(P, .035, 2.6, 2), noise3(P, .009, 2.0, 3), noise3(P, .0045, .6, 4); scr, deep = scratches(size, size // 3, 25, (.004, .03)), scratches(size, size // 28, 29, (.01, .06)); cavity = 1 - smoothstep(.35, .95, ao)
    col = np.zeros(P.shape, np.float32); met = np.zeros(ids.shape, np.float32); rou = np.full(ids.shape, .5, np.float32); hgt = np.zeros(ids.shape, np.float32)
    def lay(n, base, bare, m, r, bare_r, wear, gh):
        k = ids == slot_id(n)
        if not k.any(): return
        amount = np.maximum(smoothstep(.42, .85, convex * wear * (1 + .55 * mid + .3 * fine) + .06 * big * wear), np.clip(scr * .35 + deep * .8, 0, 1) * wear * smoothstep(-.3, 1.2, big + .4 * mid)); c = np.asarray(base, np.float32)[None, None] * (1 + .10 * big + .05 * mid + .035 * grain)[..., None]; c = mix(c, np.asarray(bare, np.float32) * (1 + .08 * fine[..., None]), amount); rr = mix(r + .055 * big + .03 * mid + .02 * grain - .10 * smoothstep(.3, 1.6, big + .3 * mid) * wear, bare_r, amount)
        col[k], rou[k], hgt[k] = c[k], rr[k], (grain * gh - amount * .5 - deep * .7 * wear)[k]; met[k] = (m + (1 - m) * amount * (1 if bare[0] > .2 else 0))[k]
    tan = name == "Sniper"
    lay("aluminum", (.040, .042, .046) if name != "Sniper" else (.026, .027, .028), (.36, .36, .37), .75, .47, .30, .8, .10); lay("steel", (.026, .026, .028) if name != "Launcher" else (.050, .058, .036), (.28, .275, .27), .85 if name != "Launcher" else .15, .50, .34, .75, .14); lay("bright", (.36, .355, .35), (.50, .50, .50), 1.0, .30, .22, .6, .05); lay("mag_metal", (.050, .052, .050), (.38, .38, .38), .8, .50, .33, 1.0, .10)
    lay("polymer", (.085, .078, .052) if tan else (.018, .0175, .017), (.14, .13, .10) if tan else (.075, .073, .07), .0, .52, .56, .6, .30); lay("rubber", (.018, .0175, .017), (.05, .05, .048), .0, .74, .8, .4, .35); lay("brass", (.62, .42, .17), (.74, .55, .27), 1.0, .30, .24, .4, .03); lay("copper", (.60, .27, .15), (.70, .40, .27), 1.0, .30, .24, .4, .03); lay("glass", (.012, .010, .022), (.012, .010, .022), .0, .06, .06, 0, 0); lay("warhead", (.060, .070, .036), (.16, .15, .13), .1, .55, .45, .9, .12); lay("canvas", (.085, .082, .050), (.12, .115, .08), 0, .92, .9, .4, 1.0)
    k = ids == slot_id("wood"); g = noise3(P * np.array((9., .9, 9.), np.float32), .05, 3.0, 5); w = mix(np.array((.150, .066, .026), np.float32), np.array((.066, .026, .011)), smoothstep(-.6, 1.4, g + .25 * mid)[..., None]); w = mix(w, np.array((.23, .125, .065)), smoothstep(.4, .9, convex) * .6); col[k] = w[k]; rou[k] = (.48 + .08 * fine)[k]; hgt[k] = (g * .35)[k]
    if name == "Launcher":            # 탄두의 노란 띠
        u = -P[..., 1]; k = (ids == slot_id("warhead")) & (u > .306) & (u < .314); col[k] = (.55, .36, .03)
    clean = ids == slot_id("glass"); dust = np.clip(cavity * (.75 + .35 * mid) + .10 * smoothstep(.6, 2, big), 0, 1) * .62 * ~clean; col = mix(col, np.array((.115, .098, .072)) * (1 + .15 * fine[..., None]), dust * .5); rou = mix(rou, .82, dust * .8); met *= 1 - dust * .7
    save_set(name, col, np.clip(met, 0, 1), np.clip(rou, .05, .95), .35 + .65 * ao, normal_from_height(hgt, .55, wrap=False))


def finish(m, size):
    name = m["name"]; counts = []
    for o in m["parts"]: smooth(o, 38); counts.append((o.name, len(o.data.polygons)))
    whole = join("Joined", m["parts"]); print("TRIS", name, counts, tris(whole)); unwrap(whole, 62, .0015); paint(name, whole, size); mat = preview_material(name); use_material(whole, mat); parts, start = [], 0
    for nm, n in counts:
        bm = bmesh.new(); bm.from_mesh(whole.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f in bm.faces if not start <= f.index < start + n], context="FACES"); me = bpy.data.meshes.new(nm); bm.to_mesh(me); bm.free(); me.materials.append(mat); o = link(bpy.data.objects.new(nm, me)); smooth(o, 38); parts.append(o); start += n
    bpy.data.objects.remove(whole)
    # 군중과 먼 곳에서 쓸 모양: 부품을 모두 합쳐 줄인다
    far = join(name + "_Far", [link(bpy.data.objects.new("f", o.data.copy())) for o in parts if o.name.split(".")[0] != "Fins"]); d = far.modifiers.new("d", "DECIMATE"); d.ratio = 1500 / tris(far); apply_mods(far); far.hide_render = True
    for o in parts:
        if o.name.startswith("Fins"): o.hide_render = True
    em = link(bpy.data.objects.new("At_muzzle", None)); em.location = (0, -m["muzzle"] * .001, 0); shots(name); export(name, parts + [far, em])


def shots(name):
    render(f"g_{name}_L", (1.05, .0, .22), (0, -.05, -.02), 40, (1200, 600), 24, sun=(50, 0, 120)); render(f"g_{name}_R", (-.75, .55, .30), (0, -.05, -.02), 38, (1200, 600), 24, sun=(50, 0, -120)); render(f"g_{name}_V", (-.10, .40, .16), (.02, -.6, .02), 30, (1200, 700), 24, sun=(40, 0, -30))


if __name__ == "__main__":
    size = int(os.environ.get("ART_SIZE", "2048"))
    for n in sys.argv[sys.argv.index("--") + 1:]:
        reset(); m = {"sniper": sniper, "machinegun": machinegun, "launcher": launcher}[n]()
        if os.environ.get("CLAY"):
            c = clay(); print("TRIS", {o.name: tris(o) for o in m["parts"]})
            for o in m["parts"]: smooth(o, 38); use_material(o, c)
            shots("clay_" + m["name"])
        else: finish(m, size)
