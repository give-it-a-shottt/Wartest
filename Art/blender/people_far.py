"""먼 곳의 사람과 병사 손에 든 총을 줄인다. blender --background --factory-startup --python people_far.py -- <모델 폴더> <사람 모델 폴더> <낼 폴더>
사람: 가장 간단한 모양(LOD2)을 몸과 장구 합쳐 900개 삼각형으로. 총: 기관총과 저격총을 1,000개로."""
import bpy, sys, os
SRC, MEN, OUT = sys.argv[sys.argv.index("--") + 1:][:3]
tri = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons)
def only(o): bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
def reduce(o, target):
    only(o)
    for m in list(o.modifiers): o.modifiers.remove(m)
    for _ in range(4):
        n = tri(o)
        if n <= target * 1.03: break
        d = o.modifiers.new("d", "DECIMATE"); d.ratio = target / n; d.use_collapse_triangulate = True; bpy.ops.object.modifier_apply(modifier="d")
def out(path, obs, rigged):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in obs]; bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "ARMATURE"} if rigged else {"MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=not rigged, use_mesh_modifiers=False, mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False, use_armature_deform_only=False, path_mode="STRIP")
for f in sorted(os.listdir(MEN)):
    if not (f.startswith("Man") and f.endswith(".fbx")) or f == "Mannequin.fbx": continue
    n = f[:-4]; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(MEN, f)); rig = next(o for o in bpy.data.objects if o.type == "ARMATURE"); o = bpy.data.objects[n + "_LOD2"]
    for x in list(bpy.data.objects):
        if x.type == "MESH" and x != o: bpy.data.objects.remove(x)
    reduce(o, 900); only(o); bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=2); bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False); o.data.shade_smooth(); o.name = o.data.name = n + "Far_0"; o.parent = rig; m = o.modifiers.new("rig", "ARMATURE"); m.object = rig
    out(os.path.join(OUT, n + "Far.fbx"), [o, rig], True); print("FAR", n, tri(o), [s.material.name for s in o.material_slots])
for n in ("MachineGun", "Sniper"):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, n + ".fbx")); a, b = bpy.data.objects[n + "_Far"], bpy.data.objects["Magazine"]
    for x in list(bpy.data.objects):
        if x not in (a, b): bpy.data.objects.remove(x)
    reduce(b, 220); bpy.ops.object.select_all(action="DESELECT"); a.select_set(True); b.select_set(True); bpy.context.view_layer.objects.active = a; bpy.ops.object.join(); only(a); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True); reduce(a, 1000); a.name = a.data.name = n + "Hand_0"; a.data.shade_smooth()
    out(os.path.join(OUT, n + "Hand.fbx"), [a], False); print("GUN", n, tri(a), [round(x, 2) for x in a.dimensions])
