"""blender --python weights.py : 겉면을 성기게 다시 짠 모양에 뼈 무게(열 확산)를 구해 저장한다."""
import sys; sys.path[:0] = [__import__("os").path.abspath("../../../blender"), "."]
from soldier import *; import time; from low_make import make; t0 = time.time(); reset()
A = dict(np.load("out/joints_A.npz")); d = np.load("out/whole.npz"); high = make("w", d["v"], d["f"][:, ::-1]); m = high.modifiers.new("r", "REMESH"); m.mode = "VOXEL"; m.voxel_size = .009; apply_mods(high); print("성긴 모양", len(high.data.vertices), round(time.time() - t0, 1), flush=True)
a = bpy.data.armatures.new("Armature"); rig = link(bpy.data.objects.new("Armature", a)); activate(rig); bpy.ops.object.mode_set(mode="EDIT")
for n, h, t, parent, _ in BONES:
    if n.startswith("Hand"): continue
    b = a.edit_bones.new(n); b.head, b.tail = B(A[h]), B(A[t])
    if parent: b.parent = a.edit_bones[parent]
bpy.ops.object.mode_set(mode="OBJECT"); activate(high, rig); bpy.context.view_layer.objects.active = rig; bpy.ops.object.parent_set(type="ARMATURE_AUTO"); names = [g.name for g in high.vertex_groups]; w = np.zeros((len(high.data.vertices), len(names)), np.float32)
for i, v in enumerate(high.data.vertices):
    for g in v.groups: w[i, g.group] = g.weight
print({n: round(float(w[:, i].sum())) for i, n in enumerate(names)}, "무게 없는 점", int((w.sum(1) < .01).sum()), round(time.time() - t0, 1)); np.savez("out/weights.npz", p=coords(high), w=w, names=names)
