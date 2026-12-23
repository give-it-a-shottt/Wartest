"""이 PC의 XPU 드라이버는 정렬과 조건 찾기에서 틀린 값을 낸다(optest.py). 그런 연산만 CPU에서 하고 결과를 돌려보낸다."""
import torch
def on_cpu(fn):
    def g(x, *a, **k):
        if not (isinstance(x, torch.Tensor) and x.device.type == "xpu"): return fn(x, *a, **k)
        d = x.device; a = [t.cpu() if isinstance(t, torch.Tensor) else t for t in a]; r = fn(x.cpu(), *a, **k); return r.to(d) if isinstance(r, torch.Tensor) else type(r)(t.to(d) for t in r) if type(r) is tuple else tuple(t.to(d) for t in r)
    return g
for n in ("argwhere", "nonzero", "sort", "argsort", "unique", "searchsorted", "bincount"):
    setattr(torch, n, on_cpu(getattr(torch, n)))
    if n != "searchsorted" and hasattr(torch.Tensor, n): setattr(torch.Tensor, n, on_cpu(getattr(torch.Tensor, n)))
_get = torch.Tensor.__getitem__; _set = torch.Tensor.__setitem__
def fix(x, i):
    """참/거짓으로 고르는 색인을 번호 색인으로 바꾼다."""
    one = lambda t: [u.to(x.device) for u in t.cpu().nonzero(as_tuple=True)] if isinstance(t, torch.Tensor) and t.dtype == torch.bool and t.dim() else [t]
    if isinstance(i, tuple): return tuple(u for t in i for u in one(t))
    r = one(i); return tuple(r) if len(r) > 1 else r[0]
torch.Tensor.__getitem__ = lambda x, i: _get(x, fix(x, i) if x.device.type == "xpu" else i)
torch.Tensor.__setitem__ = lambda x, i, v: _set(x, fix(x, i) if x.device.type == "xpu" else i, v)
