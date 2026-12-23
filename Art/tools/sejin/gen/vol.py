"""blender --python vol.py -- <칸 크기 m> <부위.npz ...> : 삼각형 모양 → 거리장(.npy). 좌표는 그대로."""
import sys, numpy as np, openvdb as vdb, time
a = sys.argv[sys.argv.index("--") + 1:]; h = float(a[0])
for path in a[1:]:
    t = time.time(); d = np.load(path); v = d["v"].astype(np.float32); f = d["f"].astype(np.uint32); g = vdb.FloatGrid.createLevelSetFromPolygons(v, triangles=f, transform=vdb.createLinearTransform(h), halfWidth=6.)
    lo = np.floor(v.min(0) / h).astype(int) - 8; hi = np.ceil(v.max(0) / h).astype(int) + 9; b = np.empty(hi - lo, np.float32); g.copyToArray(b, ijk=tuple(int(q) for q in lo)); out = path.replace(".npz", "_vol.npz"); np.savez(out, d=b, lo=lo, h=h); print(path, b.shape, b.min(), b.max(), "안쪽", round(float((b < 0).mean()), 3), round(time.time() - t, 1))
