"""blender --python bake.py -- <크기> : 정밀한 모양의 요철, 가림, 위치, 방향을 가벼운 모양의 텍스처로 옮긴다."""
import sys; sys.path[:0] = [__import__("os").path.abspath("../../../blender"), "."]
from soldier import *; from low_make import make; import time; t0 = time.time(); reset(); size = int(sys.argv[sys.argv.index("--") + 1]); d = np.load("out/whole.npz"); L = np.load("out/low.npz")
def low(name, v, f, uv): o = make(name, v, f); u = o.data.uv_layers.new(name="UVMap"); u.data.foreach_set("uv", uv.astype(np.float32).ravel()); return o
q = np.load("out/strap.npz"); whole_ = make("whole", np.concatenate([d["v"], q["v"]]), np.concatenate([d["f"], q["f"] + len(d["v"])])[:, ::-1]); part(whole_, np.r_[np.zeros(len(d["v"])), np.ones(len(q["v"]))])
pairs = [(low("body", L["v"], L["f"], L["uv"]), whole_, .007)]
for n in "RL": a = np.load(f"out/hand{n}.npz"); h = make("hh" + n, a["v"], np.concatenate([a["t"], a["f"][:, [0, 1, 2]], a["f"][:, [0, 2, 3]]]), "skin"); part(h, a["nail"]); pairs.append((low("hand" + n, L["hv" + n], L["hf" + n], L["huv" + n]), h, .004))
for o in (p[1] for p in pairs):                                                          # 부위끼리는 자세가 달라 따로 가린다
    for q in bpy.data.objects: q.hide_render = q is not o
    shade_ao([o], .10, 6); print("가림", o.name, round(time.time() - t0, 1), flush=True)
s = bpy.context.scene; s.cycles.samples = 1; b = s.render.bake; b.margin = 0; b.use_selected_to_active = True; s.render.bake.target = "IMAGE_TEXTURES"
def dat(nt, sock):
    v = nt.nodes.new("ShaderNodeVertexColor"); v.layer_name = "ao"; g = nt.nodes.new("ShaderNodeNewGeometry"); c = nt.nodes.new("ShaderNodeCombineXYZ"); sp = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(v.outputs[0], sp.inputs[0]); nt.links.new(sp.outputs[0], c.inputs[0]); nt.links.new(g.outputs["Pointiness"], c.inputs[1]); pt = nt.nodes.new("ShaderNodeAttribute"); pt.attribute_name = "part"; mt = nt.nodes.new("ShaderNodeMath"); mt.operation = "MULTIPLY_ADD"; mt.inputs[1].default_value = -.4; mt.inputs[2].default_value = 1; nt.links.new(pt.outputs["Fac"], mt.inputs[0]); nt.links.new(mt.outputs[0], c.inputs[2]); nt.links.new(c.outputs[0], sock)
def pos(nt, sock): n = nt.nodes.new("ShaderNodeNewGeometry"); a = nt.nodes.new("ShaderNodeVectorMath"); a.operation = "ADD"; a.inputs[1].default_value = (2, 2, 2); nt.links.new(n.outputs["Position"], a.inputs[0]); nt.links.new(a.outputs[0], sock)
def nrm(nt, sock): g = nt.nodes.new("ShaderNodeNewGeometry"); v = nt.nodes.new("ShaderNodeVectorMath"); v.operation = "MULTIPLY_ADD"; v.inputs[1].default_value = v.inputs[2].default_value = (.5, .5, .5); nt.links.new(g.outputs["Normal"], v.inputs[0]); nt.links.new(v.outputs[0], sock)
out = {k: np.zeros((size, size, 3), np.float32) for k in ("tan", "dat", "pos", "nor")}; who = np.zeros((size, size), np.uint8)
for i, (l, h, ex) in enumerate(pairs):
    b.cage_extrusion = ex; b.max_ray_distance = ex * 2.4
    for o in bpy.data.objects: o.hide_render = o not in (l, h)
    for k, build in (("dat", dat), ("tan", None), ("pos", pos), ("nor", nrm)):
        for m in {*l.data.materials, *h.data.materials}:
            if build: _e = __import__("kit")._emit(m, build)
            else: m.use_nodes = True; m.node_tree.nodes.clear(); o = m.node_tree.nodes.new("ShaderNodeOutputMaterial"); e = m.node_tree.nodes.new("ShaderNodeBsdfDiffuse"); m.node_tree.links.new(e.outputs[0], o.inputs[0])
        im = _image("t", size) if "_image" in globals() else __import__("kit")._image("t", size)
        for m in l.data.materials: t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = im; m.node_tree.nodes.active = t; t.select = True
        activate(l, h); bpy.context.view_layer.objects.active = l; bpy.ops.object.bake(type="EMIT" if build else "NORMAL"); a = read(im); bpy.data.images.remove(im)
        if k == "dat": hit = a[..., 2] > .5; who[hit] = i + 1
        out[k][hit] = a[hit]
    print(l.name, "칸", round(float(hit.mean()), 3), round(time.time() - t0, 1), flush=True)
p = out["pos"] - 2; out["pos"] = np.stack([-p[..., 0], p[..., 2], -p[..., 1]], -1); n = out["nor"] * 2 - 1; out["nor"] = np.stack([-n[..., 0], n[..., 2], -n[..., 1]], -1); out["tan"] = out["tan"] * 2 - 1
for k in out: np.save(f"out/bk_{k}.npy", out[k].astype(np.float32 if k == "pos" else np.float16))
np.save("out/bk_who.npy", who); print("끝", round(time.time() - t0, 1))
