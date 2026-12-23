"""적의 소총. 나무 덮개와 굽은 탄창을 쓰는 7.62mm급 구형 소총의 치수를 따른다. 상표와 각인은 넣지 않는다.
원점은 총열 중심선, 몸통 앞면. 앞이 +z(스크립트에서는 v)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit import *


def build():
    st, bl, wd, pl = (slot(n) for n in ("steel", "bright", "wood", "polymer")); P = []
    # 몸통과 덮개
    P.append(prism("receiver", [(4, -24), (4, 8), (-262, 8), (-270, 2), (-270, -20), (-262, -24)], 16.5, st, 1.4, 2))
    sec = []
    for v in (4, 2, -248, -256, -262):
        k = {4: .96, 2: 1, -248: 1, -256: .92, -262: .70}[v]; sec.append([(x * .001 * k, -v * .001, (6 + (u * k)) * .001) for x, u in [(-15.5, 0), (-15.5, 11), (-13, 19), (-7, 24), (0, 25.5), (7, 24), (13, 19), (15.5, 11), (15.5, 0)]])
    P.append(loft("cover", sec, st))
    for v in (-60, -100, -140, -180): P.append(prism("rib", [(v - 5, 6), (v + 5, 6), (v + 5, 32.6), (v - 5, 32.6)], 9.5, st, 1.6, 2))
    P.append(box("port", (-118, -36), (9, 21), (-16.6, -14.4), bl, .6)); P.append(rod("handle", (-.014, .060, .013), (-.036, .058, .015), 4.2, bl, 14, 1.0)); P.append(prism("selector", [(-150, 10), (-150, -4), (-206, -14), (-206, -7), (-160, 10)], (-18.4, -16.4), st, .5))
    # 총열, 가스관, 가늠쇠, 가늠자
    P.append(lathe("barrel", [(0, 9.5), (30, 9.5), (32, 7.6), (398, 7.4)], st, 20)); P.append(lathe("brake", [(392, 9), (420, 9), (422, 8), (422, 4.5), (410, 4.5)], st, 20))
    P.append(lathe("gastube", [(-2, 9), (190, 9), (194, 8)], st, 16, 24)); P.append(prism("gasblock", [(186, -9), (186, 34), (206, 34), (216, 12), (216, -9)], 9, st, 1.6)); P.append(prism("fsbase", [(338, -10), (338, 12), (346, 38), (366, 38), (372, 12), (372, -10)], 7.6, st, 1.6))
    P.append(rod("fspost", (0, -.356, .036), (0, -.356, .060), 1.5, st, 8, .2)); 
    for x in (-1, 1): P.append(prism("ear", [(348, 36), (346, 52), (350, 63), (362, 63), (366, 52), (364, 36)], 1.3, st, .4, 1, x=x * 7.0))
    P.append(prism("rearsight", [(8, 8), (8, 34), (-4, 40), (-22, 38), (-26, 8)], 12, st, 1.4)); P.append(prism("leaf", [(2, 38), (-52, 34), (-56, 44), (-46, 44), (2, 43)], 6.4, st, .6)); P.append(rod("cleaning", (0, -.21, -.014), (0, -.40, -.014), 2.0, st, 8, .3))
    # 나무 덮개 (아래, 위)
    low = [(8, -15, 20.5, 26), (14, -18, 22.5, 30), (80, -20, 23.5, 31), (150, -17, 21.5, 27), (166, -14, 19.5, 22)]
    def oval(v, c, w, h, top): return [(w * .001 * math.sin(a), -v * .001, max(-60, min(top, c + h * .82 * math.cos(a) * (1 if math.cos(a) < 0 else 1.1))) * .001) for a in (2 * math.pi * k / 24 for k in range(24))]
    P.append(loft("guard", [oval(v, c + 6, w, h * .86, 11) for v, c, w, h in low], wd)); P.append(loft("guard_top", [[(19.5 * k * .001 * math.sin(a), -v * .001, (19 + 20 * k * math.cos(a)) * .001) for a in (math.pi * (-.60 + 1.20 * i / 14) for i in range(15))] for v, k in ((8, .92), (14, 1), (150, .96), (158, .86))], wd))
    P.append(lathe("collar", [(162, 21), (164, 22), (174, 22), (176, 21)], st, 24, -4)); 
    # 개머리판, 손잡이
    stock = [(-266, -3, 16, 17), (-300, -5, 16, 19), (-380, -17, 16.5, 29), (-450, -30, 17.5, 44), (-500, -38, 18.5, 56), (-508, -39, 18, 56)]
    P.append(loft("stock", [[(w * .001 * math.copysign(abs(math.sin(a)) ** .75, math.sin(a)), -v * .001, (c + h * math.copysign(abs(math.cos(a)) ** .8, math.cos(a))) * .001) for a in (2 * math.pi * k / 24 for k in range(24))] for v, c, w, h in stock], wd)); P.append(prism("butt", [(-506, 17), (-512, 15), (-513, -94), (-507, -96)], 16.5, st, 1.0))
    P.append(prism("grip", [(-196, -22), (-206, -60), (-228, -106), (-234, -112), (-262, -106), (-264, -98), (-246, -56), (-240, -22)], 14.5, wd, 5.5, 3))
    # 방아쇠
    P.append(wire("guardwire", [(0, .112, -.024), (0, .114, -.050), (0, .122, -.058), (0, .176, -.058), (0, .188, -.050), (0, .194, -.024)], 2.2, st, 8)); P.append(prism("trigger", [(-150, -22), (-152, -36), (-146, -47), (-149, -49), (-158, -38), (-160, -22)], 3, st, .8)); P.append(prism("magcatch", [(-112, -22), (-112, -44), (-116, -46), (-119, -22)], 5, st, .6))
    return join("EnemyRifle", P), magazine(st)


def magazine(st):
    # 앞쪽으로 휘는 곡선
    f = [(-40 + 78 * (i / 11) ** 2, -16 - 212 * (i / 11) * (1 - .10 * i / 11)) for i in range(12)]; b = [(-108 + 92 * (i / 11) ** 2, -16 - 232 * (i / 11) * (1 - .02 * i / 11)) for i in range(12)]
    body = prism("mag", f + b[::-1], 12.6, st, 2.2, 2); P = [body]
    for k in (.30, .52, .74): P.append(prism("magrib", [(f[i][0] * (1 - k) + b[i][0] * k + d, f[i][1] * (1 - k) + b[i][1] * k) for i, d in [(j, 3.) for j in range(2, 12)] + [(j, -3.) for j in range(11, 1, -1)]], 13.8, st, .8, 1))
    e0, e1 = f[-1], b[-1]; P.append(prism("magfloor", [(e0[0] + 4, e0[1] + 6), (e0[0] + 6, e0[1] - 4), (e1[0] - 3, e1[1] - 4), (e1[0] - 5, e1[1] + 6)], 14.2, st, 1.0)); return join("EnemyMagazine", P)


def main(size):
    reset(); a, b = build()
    if "--clay" in sys.argv:
        m = clay(); [use_material(o, m) for o in (a, b)]; render("ar_L", (.55, .1, .22), (0, .05, -.03), 42, (1100, 600), 24, sun=(50, 0, 60)); print(tris(a), tris(b)); return
    whole = join("EnemyRifle", [a, b]); smooth(whole, 38); unwrap(whole, 62, .002); P = bake(whole, size, "position"); ids = np.rint(bake(whole, size, "id")[..., 0] * 64).astype(int); ao = bake(whole, size, "ao", 24, distance=.06)[..., 0]; e = bake(whole, size, "edge", 8, radius=.0012); edge = np.clip((1 - e[..., 0]) * 5, 0, 1) * smoothstep(.49, .53, e[..., 1])
    fine, mid = noise3(P, .02, 2.8, 1), noise3(P, .08, 3.4, 2); wear = smoothstep(.25, .8, edge * (1 + .45 * mid + .3 * fine)) * smoothstep(.3, .7, ao)
    grain = noise3(P * np.array((9., .9, 9.), np.float32), .05, 3.0, 5); col = np.zeros((size, size, 3), np.float32); met = np.zeros((size, size), np.float32); rou = np.full((size, size), .5, np.float32); h = fine * .15
    k = (ids == slot_id("steel")); c = np.array((.030, .031, .034), np.float32) * (1 + .12 * mid + .06 * fine)[..., None]; c = mix(c, np.array((.30, .29, .27)), wear * .75); c = mix(c, np.array((.11, .062, .036)), np.clip(smoothstep(1.3, 2.6, mid + fine * .4) * .4, 0, 1)); col[k] = c[k]; met[k] = (.35 + .6 * wear)[k]; rou[k] = (.48 + .06 * fine + .05 * mid - .1 * wear)[k]
    k = ids == slot_id("bright"); col[k] = np.array((.33, .32, .30)); met[k] = .95; rou[k] = (.34 + .05 * fine)[k]
    k = ids == slot_id("wood"); c = mix(np.array((.150, .062, .024), np.float32), np.array((.062, .022, .009)), smoothstep(-.6, 1.4, grain + .25 * mid)[..., None]); c = mix(c, np.array((.235, .125, .062)), wear * .7); c = c * (.75 + .25 * smoothstep(-1.5, .5, mid))[..., None]; col[k] = c[k]; rou[k] = (.46 + .08 * fine + .10 * wear)[k]; h[k] = (grain * .35)[k]
    dirt = np.clip(smoothstep(.75, .3, ao) * .6 + smoothstep(1.1, 2.4, mid) * .35, 0, 1); col = mix(col, np.array((.085, .066, .046)), dirt * .55); rou = mix(rou, np.full_like(rou, .85), dirt * .6); met *= 1 - dirt * .7
    save_set("EnemyRifle", col, met, rou, ao, normal_from_height(h, .5, wrap=False)); m = preview_material("EnemyRifle"); use_material(whole, m); obs = with_lod(whole, .25); export("EnemyRifle", obs); obs[1].hide_render = True
    render("ar_L", (.55, .1, .22), (0, .05, -.03), 42, (1100, 600), 32, sun=(50, 0, 60)); os.environ.get('ART_NOSHOW') or render("ar_R", (-.45, .35, .30), (0, .05, -.03), 42, (1100, 600), 32, sun=(50, 0, -60))


if __name__ == "__main__": main(int(os.environ.get("ART_SIZE", "1024")))
