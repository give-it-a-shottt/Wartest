"""upscale.py <입력> <출력>: Real-ESRGAN x4plus(BSD-3)로 4배 확대한다. 조각으로 나눠 메모리를 아낀다."""
import os; os.environ["UR_L0_USE_IMMEDIATE_COMMANDLISTS"] = "0"
import sys, numpy as np, torch, torch.nn as nn, torch.nn.functional as F
from PIL import Image
D = torch.device("xpu" if torch.xpu.is_available() else "cpu"); S = os.environ.get("AI_HOME") or os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
class RDB(nn.Module):
    def __init__(s, n=64, g=32):
        super().__init__()
        for i in range(5): setattr(s, f"conv{i + 1}", nn.Conv2d(n + i * g, n if i == 4 else g, 3, 1, 1))
    def forward(s, x):
        a = [x]
        for i in range(4): a.append(F.leaky_relu(getattr(s, f"conv{i + 1}")(torch.cat(a, 1)), .2))
        return x + s.conv5(torch.cat(a, 1)) * .2
class RRDB(nn.Module):
    def __init__(s): super().__init__(); s.rdb1, s.rdb2, s.rdb3 = RDB(), RDB(), RDB()
    def forward(s, x): return x + s.rdb3(s.rdb2(s.rdb1(x))) * .2
class Net(nn.Module):
    def __init__(s):
        super().__init__(); c = lambda a, b: nn.Conv2d(a, b, 3, 1, 1)
        s.conv_first = c(3, 64); s.body = nn.Sequential(*[RRDB() for _ in range(23)]); s.conv_body = c(64, 64); s.conv_up1 = c(64, 64); s.conv_up2 = c(64, 64); s.conv_hr = c(64, 64); s.conv_last = c(64, 3)
    def forward(s, x):
        l = lambda v: F.leaky_relu(v, .2); f = s.conv_first(x); f = f + s.conv_body(s.body(f)); up = lambda v: F.interpolate(v, scale_factor=2, mode="nearest"); f = l(s.conv_up1(up(f))); f = l(s.conv_up2(up(f))); return s.conv_last(l(s.conv_hr(f)))
def load():
    m = Net(); m.load_state_dict(torch.load(os.path.join(S, "esr", "RealESRGAN_x4plus.pth"), map_location="cpu", weights_only=True)["params_ema"]); return m.eval().to(D)
@torch.no_grad()
def upscale(m, a, tile=256, pad=16):
    h, w = a.shape[:2]; x = torch.from_numpy(a.astype(np.float32) / 255).permute(2, 0, 1)[None]; out = np.zeros((h * 4, w * 4, 3), np.uint8); x = F.pad(x, (pad,) * 4, mode="replicate")
    for i in range(0, h, tile):
        for j in range(0, w, tile):
            th, tw = min(tile, h - i), min(tile, w - j); y = m(x[..., i:i + th + 2 * pad, j:j + tw + 2 * pad].to(D))[0, :, pad * 4:(pad + th) * 4, pad * 4:(pad + tw) * 4]; out[i * 4:(i + th) * 4, j * 4:(j + tw) * 4] = (y.clamp(0, 1) * 255).round().byte().permute(1, 2, 0).cpu().numpy()
    return out
if __name__ == "__main__":
    import time; t = time.time(); m = load(); a = np.asarray(Image.open(sys.argv[1]).convert("RGB")); y0, y1 = (int(float(v) * a.shape[0]) for v in (sys.argv[3:5] or (.26, .78))); r = upscale(m, a[y0:y1]); Image.fromarray(r).save(sys.argv[2]); print(r.shape, "y0", y0, "sec", round(time.time() - t))
