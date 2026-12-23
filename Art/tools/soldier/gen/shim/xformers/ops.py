"""PyTorch 기본 어텐션으로 xformers가 하던 일을 대신한다."""
import torch, torch.nn.functional as F


class BlockDiagonalMask:
    def __init__(s, q, kv): s.q, s.kv = q, kv
    @staticmethod
    def from_seqlens(q, kv=None): return BlockDiagonalMask(list(q), list(kv if kv is not None else q))


class fmha: BlockDiagonalMask = BlockDiagonalMask


def plain(q, k, v, m=None): return F.scaled_dot_product_attention(q.transpose(1, 2), k.transpose(1, 2), v.transpose(1, 2), attn_mask=m).transpose(1, 2)


def memory_efficient_attention(q, k, v, mask=None):
    if mask is None or len(mask.q) == 1: return plain(q, k, v)
    # 창마다 길이가 다르다: 같은 길이로 채워 한꺼번에 계산한다 (긴 것부터 묶어 낭비를 줄인다)
    assert mask.q == mask.kv
    d = q.device; L = torch.tensor(mask.q, device=d); start = torch.cumsum(L, 0) - L; order = torch.argsort(L, descending=True); out = torch.empty_like(q); i = 0
    while i < len(order):
        n = int(L[order[i]]); b = max(1, min(len(order) - i, int(4e6 // (n * n)) or 1)); w = order[i:i + b]; i += b
        idx = start[w][:, None] + torch.arange(n, device=d)[None]; ok = torch.arange(n, device=d)[None] < L[w][:, None]; idx = torch.where(ok, idx, start[w][:, None])
        r = plain(q[0][idx], k[0][idx], v[0][idx], ok[:, None, None, :]); out[0][idx[ok]] = r[ok]
    return out
