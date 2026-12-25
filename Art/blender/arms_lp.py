"""1인칭 팔을 각지게: 지금 팔의 장갑과 소매를 줄이고, 손가락 모양(열기, 탄창 쥐기)은 원래 면의 움직임을 옮겨 그대로 남긴다. -- 옛 fbx, 옛 색, 낼 폴더"""
import bpy, bmesh, sys, os
from mathutils import Vector as V, noise
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
FBX, COL, DEST = sys.argv[sys.argv.index("--") + 1:]; sys.argv = ["x", "--", DEST, DEST, "none"]
here = os.path.dirname(os.path.abspath(__file__)); src = open(here + "/men.py", encoding="utf-8").read(); exec(src[:src.index("hands = {}")])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=FBX); img = bpy.data.images.load(COL); img.scale(512, 512); px = list(img.pixels); pal = Palette(ARMY[0]); TAN, GREY = "7f6a52", "474b45"; done = []
def pick(u): i = (min(511, max(0, int(u[1] * 512))) * 512 + min(511, max(0, int(u[0] * 512)))) * 4; return px[i:i + 3]
for n in ("ArmL", "ArmPhone", "ArmR"):
    o = bpy.data.objects[n]; me = o.data; keys = {k.name: [d.co.copy() for d in k.data] for k in me.shape_keys.key_blocks} if me.shape_keys else {}; base = [v.co.copy() for v in me.vertices]; polys = [list(p.vertices) for p in me.polygons]; tree = BVHTree.FromPolygons(base, polys); uvs = me.uv_layers[0].data; tint = []
    for p in me.polygons: u = sum((uvs[l].uv for l in p.loop_indices), V((0, 0))) / len(p.loop_indices); tint.append(pick(u))
    # 이어진 덩어리로 나눈다: 가장 멀리 뻗은 것이 장갑, 나머지는 소매
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); seen = set(); parts = []
    for v in bm.verts:
        if v in seen: continue
        todo = [v]; seen.add(v); mine = []
        while todo:
            a = todo.pop(); mine.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b not in seen: seen.add(b); todo.append(b)
        parts.append([x.index for x in mine])
    bm.verts.ensure_lookup_table(); parts.sort(key=len, reverse=True); print("PART", n, [(len(p), [round(x, 2) for x in (sum((bm.verts[i].co for i in p), V()) / len(p))]) for p in parts[:8]])
    vs = []; fs = []; cs = []
    for ix in parts:
        if len(ix) < 40: continue
        keep = set(ix); b2 = bm.copy(); b2.verts.ensure_lookup_table(); bmesh.ops.delete(b2, geom=[v for v in b2.verts if v.index not in keep], context="VERTS"); m = bpy.data.meshes.new("p"); b2.to_mesh(m); b2.free(); t = bpy.data.objects.new("p", m); sc = bpy.context.scene.collection; sc.objects.link(t); only(t)
        want = max(60, int(len(ix) * float(os.environ.get("KEEP", ".085"))))
        for _ in range(5):
            m = t.data; m.calc_loop_triangles(); have = len(m.loop_triangles)
            if have <= want * 1.05: break
            d = t.modifiers.new("d", "DECIMATE"); d.ratio = want / have; bpy.ops.object.modifier_apply(modifier="d")
        k = len(vs); vs += [v.co.copy() for v in t.data.vertices]; glove = ix is parts[int(os.environ.get("GLOVE", "0"))]
        for p in t.data.polygons:
            c = sum((t.data.vertices[i].co for i in p.vertices), V()) / len(p.vertices); q = tint[tree.find_nearest(c)[2]]; fs.append([k + i for i in p.vertices])
            if glove: cs.append(TAN if q[0] - q[2] > .055 else GREY)
            else: z = noise.noise(c * 11) * .5 + .5 + noise.noise(c * 31) * .14; cs.append(ARMY[max(0, min(4, int((z - .25) / .5 * 5)))])
        bpy.data.objects.remove(t)
    bm.free(); new = bpy.data.meshes.new("새"); new.from_pydata([v[:] for v in vs], [], fs); new.materials.append(me.materials[0]); uv = new.uv_layers.new(name="UVMap").data
    for p in new.polygons:
        for l in p.loop_indices: uv[l].uv = pal.uv(cs[p.index])
    new.shade_flat(); o.shape_key_clear() if keys else None; o.data = new
    for name, co in keys.items():
        s = o.shape_key_add(name=name, from_mix=False)
        for i, v in enumerate(vs):
            at, _, f, _ = tree.find_nearest(v); w = poly_3d_calc([base[j] for j in polys[f]], at); s.data[i].co = v + sum(((co[j] - base[j]) * x for j, x in zip(polys[f], w)), V())
    bpy.data.meshes.remove(me); new.name = n; done.append(o); print("ARM", n, len(new.polygons), list(keys))
pal.save(OUT + "/Arms_Color.png"); bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in done]; bpy.context.view_layer.objects.active = done[0]
bpy.ops.export_scene.fbx(filepath=OUT + "/Arms.fbx", use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=False, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
