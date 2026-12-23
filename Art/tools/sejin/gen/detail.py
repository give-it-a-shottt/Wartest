"""detail.py <부위> <번호> <seed> : 이미 정해진 덩어리(칸)에 세부만 만든다. run.py의 두 번째 단계와 같다."""
import sys, os
from trellis_local import *
part, tag, seed = sys.argv[1], sys.argv[2], int(sys.argv[3]); src = os.environ["RGBA"]; lo, hi = dict(pants=(.535, .895))[part]; out = []
for v in "F,FR,R,BR,B,BL,L,FL".split(","):
    x = np.asarray(Image.open(os.path.join(src, v + ".png")).convert("RGBA")).copy(); h = x.shape[0]; x[:int(h * lo), :, 3] = 0; x[int(h * hi):, :, 3] = 0; y, c = np.nonzero(x[..., 3] > 204); out.append(square(Image.fromarray(x), (c.min(), y.min(), c.max(), y.max())))
with torch.no_grad():
    cond = features(out); say("features"); c = torch.from_numpy(np.load(os.path.join(G, "out", f"{part}_{tag}_vox.npy")).astype(np.int32)); c = torch.cat([torch.zeros(len(c), 1, dtype=torch.int32), c], 1).to(DEV); say("voxels", len(c)); g = torch.Generator().manual_seed(seed); weights = [1.] * len(out)
    m = load(SLatFlowModel, "slat_flow_img_dit_L_64l8p2_fp16"); x = sp.SparseTensor(feats=torch.randn(len(c), 8, generator=g).to(DEV), coords=c); x = sample(m, x, cond, weights, 20, 3., mode="multi"); del m; free()
    n = PIPE["slat_normalization"]; x = x * torch.tensor(n["std"])[None].to(DEV) + torch.tensor(n["mean"])[None].to(DEV); m = load(SLatMeshDecoder, "slat_dec_mesh_swin8_B_64l8m256c_fp16"); d = m(x)[0]; del m; free(); say("distance field", d.shape, float(d[..., 0].min())); surface(d, os.path.join(G, "out", f"{part}_{tag}"))
