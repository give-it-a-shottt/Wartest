"""이웃 찾기와 행렬곱만으로 만든 희소 3차원 합성곱 (spconv 대용, 추론 전용)."""
import torch, torch.nn as nn


class ConvAlgo: Native = 0; MaskImplicitGemm = 1


class SparseConvTensor:
    def __init__(s, features, indices, spatial_shape, batch_size, grid=None, voxel_num=None, indice_dict=None, benchmark=False):
        s._features, s.indices, s.spatial_shape, s.batch_size, s.grid, s.voxel_num = features, indices, spatial_shape, batch_size, grid, voxel_num
        s.indice_dict = {} if indice_dict is None else indice_dict; s.benchmark = benchmark; s.benchmark_record = {}; s.thrust_allocator = s._timer = s.force_algo = s.int8_scale = None
    @property
    def features(s): return s._features
    @features.setter
    def features(s, v): s._features = v
    def replace_feature(s, f): return SparseConvTensor(f, s.indices, s.spatial_shape, s.batch_size, s.grid, s.voxel_num, s.indice_dict)


def neighbours(c):
    """27방향 이웃의 번호. 없으면 -1."""
    c = c.long(); M = 1100; key = lambda q: ((q[:, 0] * M + q[:, 1] + 1) * M + q[:, 2] + 1) * M + q[:, 3] + 1
    k, order = torch.sort(key(c)); r = []
    for a in (-1, 0, 1):
        for b in (-1, 0, 1):
            for d in (-1, 0, 1):
                q = key(c + torch.tensor([0, a, b, d], device=c.device)); i = torch.searchsorted(k, q).clamp(max=len(k) - 1); r.append(torch.where(k[i] == q, order[i], -1))
    return torch.stack(r)


ORDER = [lambda k: k]          # 커널 27칸을 읽는 방향


class SubMConv3d(nn.Module):
    def __init__(s, in_channels, out_channels, kernel_size, dilation=1, bias=True, indice_key=None, algo=None, **_):
        super().__init__(); s.in_channels, s.out_channels, s.k = in_channels, out_channels, kernel_size; assert dilation == 1 and kernel_size in (1, 3)
        s.weight = nn.Parameter(torch.zeros(out_channels, *[kernel_size] * 3, in_channels)); s.bias = nn.Parameter(torch.zeros(out_channels)) if bias else None
    def forward(s, x):
        f = x.features; w = s.weight if s.k == 1 else ORDER[0](s.weight); w = w.reshape(s.out_channels, -1, s.in_channels)
        if s.k == 1: y = f @ w[:, 0].T
        else:
            t = ("n", x.indices.shape[0], id(x.indices)); hold = x.indice_dict.get(t)
            if hold is None: x.indice_dict.clear(); hold = (neighbours(x.indices), x.indices); x.indice_dict[t] = hold
            y = torch.zeros(f.shape[0], s.out_channels, dtype=torch.float32, device=f.device); g = torch.cat([f, torch.zeros_like(f[:1])]); n = hold[0]
            for i in range(27): y += (g[n[i]] @ w[:, i].T).float()
            y = y.to(f.dtype)
        return x.replace_feature(y if s.bias is None else y + s.bias)


class SparseConv3d(nn.Module):
    def __init__(s, *a, **k): raise NotImplementedError
SparseInverseConv3d = SparseConv3d
