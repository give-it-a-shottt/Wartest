"""TRELLIS(MIT)를 이 PC의 Intel 그래픽에서 돌린다. 그림 여러 장 → 거리장 → 삼각형 모양.
부속 렌더러와 FlexiCubes는 쓰지 않고, 거리장에서 표면을 뽑는 일은 marching cubes로 한다."""
import os, sys, types, json, time
G = os.path.dirname(os.path.abspath(__file__)); S = os.environ.get("AI_HOME") or os.path.dirname(G); SRC = os.path.join(S, "trellis_src", "TRELLIS-main", "trellis"); W = os.path.join(S, "trellis_w")
os.environ.update(ATTN_BACKEND="sdpa", SPARSE_ATTN_BACKEND="xformers", SPARSE_BACKEND="spconv", SPCONV_ALGO="native", HF_HUB_OFFLINE="1", UR_L0_USE_IMMEDIATE_COMMANDLISTS="0", TRANSFORMERS_OFFLINE="1")
sys.path.insert(0, os.path.join(G, "shim"))
import numpy as np, torch, torch.nn.functional as F
from PIL import Image
from safetensors.torch import load_file


def package(name, path):
    m = types.ModuleType(name); m.__path__ = [path]; sys.modules[name] = m; return m


for n in ("", ".models", ".models.structured_latent_vae", ".utils"): package("trellis" + n, os.path.join(SRC, *n.strip(".").split(".")) if n else SRC)
rep = package("trellis.representations", os.path.join(SRC, "representations")); mesh = package("trellis.representations.mesh", os.path.join(SRC, "representations", "mesh")); rep.MeshExtractResult = object


class SparseFeatures2Mesh:
    """마지막 층의 값에서 모서리 거리와 위치 보정을 꺼낸다."""
    feats_channels = 8 + 24 + 21 + 48
    def __init__(s, res=64, use_color=True, device=None): s.res = res
    def __call__(s, x, training=False):
        from trellis.representations.mesh.utils_cube import cube_corners
        c, f = x.coords[:, 1:].long(), x.feats.float(); sdf = f[:, :8].reshape(-1, 8, 1) - 1. / s.res; off = f[:, 8:32].reshape(-1, 8, 3); a = torch.cat([sdf, off], -1).cpu()
        v = (cube_corners[None].long() + c.cpu()[:, None]).reshape(-1, 3); R = s.res + 1; k = (v[:, 0] * R + v[:, 1]) * R + v[:, 2]
        tot = torch.zeros(R ** 3, 4).index_add_(0, k, a.reshape(-1, 4)); n = torch.zeros(R ** 3).index_add_(0, k, torch.ones(len(k))); d = tot / n.clamp(min=1)[:, None]; d[n == 0, 0] = 1.
        return d.reshape(R, R, R, 4).numpy()


mesh.SparseFeatures2Mesh = SparseFeatures2Mesh
from trellis.modules import sparse as sp
from trellis.models.sparse_structure_flow import SparseStructureFlowModel
from trellis.models.sparse_structure_vae import SparseStructureDecoder
from trellis.models.structured_latent_flow import SLatFlowModel
from trellis.models.structured_latent_vae.decoder_mesh import SLatMeshDecoder
DEV = torch.device("xpu" if torch.xpu.is_available() else "cpu"); PIPE = json.load(open(os.path.join(W, "pipeline.json")))["args"]; T0 = time.time()
def say(*a): print(f"[{time.time() - T0:6.1f}s]", *a, flush=True)


def load(cls, name):
    p = os.path.join(W, "ckpts", name); a = json.load(open(p + ".json"))["args"]; m = cls(**a); r = m.load_state_dict(load_file(p + ".safetensors"), strict=False); assert not r.missing_keys and not r.unexpected_keys, r; return m.eval().to(DEV)


def free(): import gc; gc.collect(); torch.xpu.empty_cache() if DEV.type == "xpu" else None


def features(images):
    from transformers import AutoModel
    m = AutoModel.from_pretrained(os.path.join(W, "dino")).eval().to(DEV); out = []
    for im in images:
        x = torch.from_numpy(np.asarray(im.convert("RGB"), np.float32) / 255).permute(2, 0, 1)[None]; x = (x - torch.tensor([.485, .456, .406])[None, :, None, None]) / torch.tensor([.229, .224, .225])[None, :, None, None]
        h = m(x.to(DEV), output_hidden_states=True).hidden_states[-1]; out.append(F.layer_norm(h, h.shape[-1:]).cpu())
    del m; free(); return torch.cat(out)


def sample(model, x, cond, weights, steps, cfg, lo=.5, hi=1., rescale=3., mode="multi"):
    """흐름을 따라 잡음에서 모양으로 간다. 네 방향의 예측을 섞는다."""
    t = np.linspace(1, 0, steps + 1); t = rescale * t / (1 + (rescale - 1) * t); neg = torch.zeros_like(cond[:1]).to(DEV); cond = cond.to(DEV); order = [i for i, w in enumerate(weights) for _ in range(int(round(w * 4)))]
    run = lambda x, a, c: model(x, torch.tensor([1000 * a], dtype=torch.float32, device=DEV), c)
    for i in range(steps):
        a, b = float(t[i]), float(t[i + 1])
        if mode == "multi":
            v = None
            for c, w in zip(cond, weights): p = run(x, a, c[None]) * (w / sum(weights)); v = p if v is None else v + p
        else: v = run(x, a, cond[[order[(i * 5) % len(order)]]])
        if lo <= a <= hi: v = v * (1 + cfg) - run(x, a, neg) * cfg
        x = x - v * (a - b)
        if i % 5 == 0 or i == steps - 1: say(f"step {i + 1}/{steps}")
    return x


@torch.no_grad()
def generate(images, weights, seed, out, ss=(25, 7.5), sl=(25, 3.), mode="multi"):
    cond = features(images); say("features", tuple(cond.shape)); g = torch.Generator().manual_seed(seed)
    m = load(SparseStructureFlowModel, "ss_flow_img_dit_L_16l8_fp16"); say("structure model"); z = sample(m, torch.randn(1, 8, 16, 16, 16, generator=g).to(DEV), cond, weights, *ss, mode=mode); del m; free()
    np.save(out + "_z.npy", z.float().cpu().numpy())
    m = load(SparseStructureDecoder, "ss_dec_conv3d_16l8_fp16"); occ = m(z) > 0; c = torch.argwhere(occ)[:, [0, 2, 3, 4]].int(); del m; free(); say("voxels", len(c)); np.save(out + "_vox.npy", c[:, 1:].cpu().numpy())
    m = load(SLatFlowModel, "slat_flow_img_dit_L_64l8p2_fp16"); x = sp.SparseTensor(feats=torch.randn(len(c), 8, generator=g).to(DEV), coords=c); x = sample(m, x, cond, weights, *sl, mode=mode); del m; free()
    n = PIPE["slat_normalization"]; x = x * torch.tensor(n["std"])[None].to(DEV) + torch.tensor(n["mean"])[None].to(DEV)
    torch.save((x.feats.cpu(), x.coords.cpu()), out + "_slat.pt")
    m = load(SLatMeshDecoder, "slat_dec_mesh_swin8_B_64l8m256c_fp16"); d = m(x)[0]; del m; free(); say("distance field", d.shape, float(d[..., 0].min()))
    surface(d, out)


def surface(d, out):
    import skin; np.savez_compressed(out + "_grid.npz", d=d.astype(np.float16)); v, f = skin.surface(d); np.savez_compressed(out + ".npz", v=v.astype(np.float32), f=f.astype(np.int32)); say("mesh", len(v), len(f), v.min(0), v.max(0))


def square(im, box=None, pad=1.2, size=518):
    """투명 배경 그림을 정사각형으로 맞춘다(검은 배경)."""
    a = np.asarray(im)[..., 3]
    if box is None: y, x = np.nonzero(a > 204); box = (x.min(), y.min(), x.max(), y.max())
    cx, cy = (box[0] + box[2]) / 2, (box[1] + box[3]) / 2; r = max(box[2] - box[0], box[3] - box[1]) * pad / 2; im = im.crop((int(cx - r), int(cy - r), int(cx + r), int(cy + r))).resize((size, size), Image.LANCZOS); q = np.asarray(im, np.float32); return Image.fromarray((q[..., :3] * q[..., 3:] / 255).astype(np.uint8))
