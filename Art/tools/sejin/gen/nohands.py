"""nohands.py : 바지 모양을 만들 때 쓰는 그림. 손을 지우고, 손이 바지를 가린 자리는 바로 아래의 바지 무늬로 메운다 → ../rgba4p"""
from fig import *; OUT = os.path.join(S, "rgba4p"); os.makedirs(OUT, exist_ok=True); K = 4 / 3; row = lambda r: int(3160 + (r - 2372) * K); w = []
for n in YAW:
    a = np.asarray(Image.open(os.path.join(S, "rgba4", n + ".png")).convert("RGBA")).copy(); lo, hi = row(1240), row(1500); c = a[..., :3].astype(np.float32); on = a[..., 3] > 127; skin = np.zeros(on.shape, bool); skin[lo:hi] = (on & (c[..., 0] > 1.27 * c[..., 1]) & (c[..., 0] > 62))[lo:hi]; skin = nd.binary_opening(skin, iterations=3); lab, k = nd.label(nd.binary_closing(skin, iterations=10)); size = np.bincount(lab.ravel()); size[0] = 0; hand = nd.binary_dilation(size[lab] > 2500, iterations=9)
    cloth = on & ~hand; lab, k = nd.label(cloth[row(1200):row(2150)]); size = np.bincount(lab.ravel()); size[0] = 0; body = np.zeros(on.shape, bool); body[row(1200):row(2150)] = lab == size.argmax(); body[row(2150):] = on[row(2150):]; body[:row(1200)] = on[:row(1200)]; fill = np.zeros(on.shape, bool)                       # 바지와 이어진 곳만 남긴다
    ed = {}
    for y in range(row(1240), row(1500)):
        x = np.nonzero(body[y])[0]
        if len(x): ed[y] = x[0], x[-1]
    clean = [y for y in ed if not hand[y].any()]; 
    for s in (0, 1):                                                                     # 손이 바지 가장자리를 가린 높이는 위아래 가장자리를 곧게 잇는다
        good = [y for y in ed if not hand[y, max(0, ed[y][s] - 14):ed[y][s] + 14].any()]; e = np.interp(sorted(ed), good, [ed[y][s] for y in good]) if len(good) > 9 else np.array([ed[y][s] for y in sorted(ed)])
        for y, q in zip(sorted(ed), e): ed[y] = (int(q), ed[y][1]) if s == 0 else (ed[y][0], int(q))
    for y, (p, q) in ed.items(): fill[y, p:q + 1] = hand[y, p:q + 1]
    fill &= ~body; ys, xs = np.nonzero(fill); a[..., 3] = np.where(body | fill, a[..., 3], 0); shift = int(150 * K); a[ys, xs, :3] = a[np.minimum(ys + shift, a.shape[0] - 1), xs, :3]; a[ys, xs, 3] = 255; print(n, "손", int(hand.sum()), "메운 칸", len(ys)); Image.fromarray(a).save(os.path.join(OUT, n + ".png"), compress_level=1); b = Image.new("RGBA", (a.shape[1], a.shape[0]), (130, 90, 130, 255)); b.alpha_composite(Image.fromarray(a)); w.append(np.asarray(b.convert("RGB").crop((600, row(1240), 1448, row(2150))).resize((318, 455))))
Image.fromarray(np.concatenate(w, 1)).resize((1908, 341)).save("../pv/nohands.png")
