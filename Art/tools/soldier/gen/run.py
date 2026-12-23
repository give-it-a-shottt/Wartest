"""run.py <부위 body|head|torso|legs> <seed> [views] [mode] [ss_cfg] [sl_cfg] [steps]"""
import sys, os
from trellis_local import *
part, seed = sys.argv[1], int(sys.argv[2]); a = sys.argv[3:] + [None] * 5
views = (a[0] or "F,FR,R,BR,B,BL,L").split(","); mode = a[1] or "multi"; ss = float(a[2] or 7.5); sl = float(a[3] or 3); steps = int(a[4] or 25)
src = os.path.join(S, os.environ.get("RGBA", "rgba")); im = {v: Image.open(os.path.join(src, v + ".png")).convert("RGBA") for v in views}
# 부위별로 확대해 넣으면 같은 해상도로 더 촘촘한 모양이 나온다. 숫자는 그림 높이에서의 비율
CUT = dict(body=(0, 1), head=(.055, .245), torso=(.055, .553), legs=(.577, 1.), lower=(.40, 1.), pants=(.577, .885), boots=(.845, 1.), bust=(.055, .335)); lo, hi = CUT[part]; out = []
for v, i in im.items():
    x = np.asarray(i).copy(); h = x.shape[0]; x[:int(h * lo), :, 3] = 0; x[int(h * hi):, :, 3] = 0; i = Image.fromarray(x)
    y, c = np.nonzero(x[..., 3] > 204); out.append(square(i, (c.min(), y.min(), c.max(), y.max())))
w = Image.new("RGB", (518 * len(out), 518)); [w.paste(o, (518 * k, 0)) for k, o in enumerate(out)]; w.resize((w.width // 2, 259)).save(os.path.join(G, "out", part + "_in.png"))
generate(out, [1.] * len(out), seed, os.path.join(G, "out", f"{part}_{seed}" + (os.environ.get("TAG", ""))), (steps, ss), (steps, sl), mode)
