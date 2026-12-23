"""blender --python low.py -- <몸 면 수> : 정밀한 한 벌에서 가벼운 모양을 만들고, 손까지 함께 UV를 편다. 무게 계산용 뼈대 무게도 여기서 얻는다."""
import sys; sys.path[:0] = [__import__("os").path.abspath("../../../blender"), "."]
from soldier import *; import time; t0 = time.time(); reset(); target = int(sys.argv[sys.argv.index("--") + 1])
def make(name, v, f, mat="body"):
    me = bpy.data.meshes.new(name); me.vertices.add(len(v)); me.vertices.foreach_set("co", np.stack([-v[:, 0], -v[:, 2], v[:, 1]], 1).astype(np.float32).ravel()); f = np.asarray(f); k = f.shape[1]; me.loops.add(f.size); me.loops.foreach_set("vertex_index", f.ravel().astype(np.int32)); me.polygons.add(len(f)); me.polygons.foreach_set("loop_start", np.arange(0, f.size, k, dtype=np.int32)); me.update(calc_edges=True); me.validate(); o = link(bpy.data.objects.new(name, me)); me.materials.append(slot(mat)); me.shade_smooth(); return o
d = np.load("out/whole.npz"); high = make("whole", d["v"], d["f"][:, ::-1]); print("정밀", tris(high), round(time.time() - t0, 1), flush=True)
o = link(bpy.data.objects.new("body", high.data.copy())); m = o.modifiers.new("d", "DECIMATE"); m.ratio = min(1, 120000 / tris(high)); apply_mods(o); print("1차", tris(o), round(time.time() - t0, 1), flush=True)
p = coords(o); c = np.array([p[list(q.vertices)].mean(0) for q in o.data.polygons]); isface = (c[:, 1] > 1.515) & (c[:, 1] < 1.70) & (c[:, 2] > .02) & (np.abs(c[:, 0]) < .085); g = o.vertex_groups.new(name="keep"); lock = np.zeros(len(p), bool); lock[np.unique(np.array([list(q.vertices) for q in o.data.polygons])[isface])] = True; g.add(np.nonzero(~lock)[0].tolist(), 1., "REPLACE"); print("얼굴 면", int(isface.sum())); m = o.modifiers.new("d", "DECIMATE"); m.ratio = target / tris(o); m.vertex_group = "keep"; m.vertex_group_factor = 1.; apply_mods(o); o.vertex_groups.clear(); o.data.shade_smooth(); p = coords(o); print("2차", tris(o), "얼굴 점", int(((p[:, 1] > 1.52) & (p[:, 1] < 1.68) & (p[:, 2] > .05)).sum()), round(time.time() - t0, 1), flush=True)
q = o.data; q.calc_loop_triangles(); bm = bmesh.new(); bm.from_mesh(q); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(q); bm.free()
hands = []
for n in "RL":
    a = np.load(f"out/hand{n}.npz"); f = np.concatenate([a["t"], a["f"][:, [0, 1, 2]], a["f"][:, [0, 2, 3]]]); hh = make("handhigh" + n, a["v"], f, "skin"); l = lighten(hh, 2400, "hand" + n); bm = bmesh.new(); bm.from_mesh(l.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(l.data); bm.free(); hands.append(l)
for q in [o] + hands:
    while q.data.validate(): print("겹친 면을 지움", q.name, tris(q))
    bm = bmesh.new(); bm.from_mesh(q.data); loose = [x for x in bm.faces if all(len(y.link_faces) == 1 for y in x.edges)]; bmesh.ops.delete(bm, geom=loose, context="FACES"); left = sum(len(y.link_faces) == 1 for y in bm.edges); bm.to_mesh(q.data); bm.free(); q.data.shade_smooth(); print("떠 있는 조각을 지움", q.name, len(loose), "열린 모서리", left)
out = dict(v=coords(o), f=np.array([list(x.vertices) for x in o.data.polygons]))
q = np.load("out/strap.npz"); out["f"] = np.concatenate([out["f"], q["f"][:, ::-1] + len(out["v"])]); out["v"] = np.concatenate([out["v"], q["v"]]); c = out["v"][out["f"]].mean(1); print("얼굴 삼각형", int(((c[:, 1] > 1.52) & (c[:, 1] < 1.69) & (c[:, 2] > .02) & (np.abs(c[:, 0]) < .085)).sum()), "턱끈", len(q["f"]))
for l, n in zip(hands, "RL"): out["hv" + n], out["hf" + n] = coords(l), np.array([list(x.vertices) for x in l.data.polygons])
np.savez("out/low0.npz", **out); print("끝", round(time.time() - t0, 1))
