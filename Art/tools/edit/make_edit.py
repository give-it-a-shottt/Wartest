"""blender --factory-startup --python make_edit.py -- <gen 폴더> <계산한 값.npz> <모델 이름> <화면 이름> <프로젝트 폴더>
사용자가 직접 고칠 블렌더 파일을 Art/캐릭터/<화면 이름>.blend 로 만든다. 화면 배치를 저장해야 하므로 창이 있는 블렌더에서 돌린다(--background 안 됨)."""
import sys, os, math, shutil, traceback
gen, data, MODEL, TITLE, ROOT = sys.argv[sys.argv.index("--") + 1:][:5]; MINE = os.path.dirname(os.path.abspath(__file__)); data = os.path.abspath(data); os.environ.setdefault("ART_OUT", os.path.join(ROOT, "Assets", "Game", "Art")); os.environ.setdefault("ART_PREVIEW", os.path.join(gen, "..", "pv"))
sys.path[:0] = [os.path.join(ROOT, "Art", "blender"), gen]; os.chdir(gen); import bpy
from soldier import *; from low_make import make
ART = os.path.join(ROOT, "Assets", "Game", "Art"); HOME = os.path.join(ROOT, "Art", "캐릭터"); FILE = os.path.join(HOME, TITLE + ".blend"); FONT = "C:/Windows/Fonts/malgunbd.ttf"

WHERE = dict(Sejin="Ctrl+Shift+P 를 누르면 시작하는 방에 서 있습니다.", Soldier="위쪽 메뉴 The Way Home > 중간부터 플레이 에서\n3번 연병장을 고르면 만날 수 있습니다.")          # 게임의 어디에서 볼 수 있는지

def model():
    """build.py와 같은 방법으로 게임 모델을 만든 뒤, 점마다 두 자세의 자리를 적고 팔 벌린 자세로 바꾼다."""
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    D = np.load("out/posed.npz"); names = [str(n) for n in D["names"]]; J = np.load(os.path.join(CACHE, "joints.npz")); JOINT.update({k: J[k] for k in J}); E = np.load(data)
    def piece(name, v, f, uv, w):
        o = make(name, v, f); u = o.data.uv_layers.new(name="UVMap"); u.data.foreach_set("uv", uv.astype(np.float32).ravel())
        k = np.argsort(-w, 1)[:, :4]; m = np.zeros_like(w); np.put_along_axis(m, k, np.take_along_axis(w, k, 1), 1); m[m < .02] = 0; m /= m.sum(1, keepdims=True); m = np.round(m * 100)
        for i, n in enumerate(names):
            g = o.vertex_groups.new(name=n)
            for lv in np.unique(m[:, i]):
                if lv > 0: g.add(np.nonzero(m[:, i] == lv)[0].tolist(), float(lv) / 100, "REPLACE")
        return o
    whole = join(MODEL, [piece("body", D["v"], D["f"], D["uv"], D["w"])] + [piece("hand" + s, D["hv" + s], D["hf" + s], D["huv" + s], D["hw" + s]) for s in "RL"]); me = whole.data
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); assert (co.reshape(-1, 3) == E["aim"]).all(), "점의 순서가 다르다"
    use_material(whole, preview_material(MODEL)); me.shade_smooth()
    for n in ("a0", "aim", "jx", "jy", "jz"): me.attributes.new(n, "FLOAT_VECTOR", "POINT").data.foreach_set("vector", E[n].ravel())
    me.vertices.foreach_set("co", E["a0"].ravel()); me.update(); rig = skeleton(); whole.name = TITLE; me.name = TITLE; whole["model"] = MODEL; whole["face"], whole["middle"], whole["lip"] = E["face"].tolist(), E["middle"].tolist(), float(E["lip"]); whole.location = E["origin"]; whole["where"] = WHERE[MODEL]
    whole.lock_location = whole.lock_rotation = whole.lock_scale = (True,) * 3; whole.hide_select = True; me.use_mirror_x = True; rig.hide_viewport = rig.hide_select = True; rig.name = "Armature"
    c = bpy.data.collections.new("인물"); bpy.context.scene.collection.children.link(c)
    for o in (whole, rig): [k.objects.unlink(o) for k in list(o.users_collection)]; c.objects.link(o)
    for k in list(bpy.data.collections):
        if k != c: bpy.data.collections.remove(k)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    bpy.context.view_layer.objects.active = whole; return whole

def swatches(ob):
    """그 인물의 색 그림에서 뽑은 색과 위장 크림 색을 작은 네모로 준비한다."""
    im = bpy.data.images[MODEL + "_Color.png"]; w, h = im.size; px = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(h, w, 4)[..., :3]; me = ob.data; n = len(me.loops); uv = np.empty(n * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); at = np.empty(n, np.int32); me.loops.foreach_get("vertex_index", at); co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); p = co.reshape(-1, 3)[at]; uv = uv.reshape(-1, 2); face = np.array(ob["face"]); pal = bpy.data.palettes.new("색"); pal.use_fake_user = True; got = {}
    def near(name, x, z, r=.008):
        q = p - np.array([face[0], face[1], ob["lip"]]); k = (np.abs(np.abs(q[:, 0]) - x) < r) & (np.abs(q[:, 2] - z) < r) & (q[:, 1] < -.02); xy = np.clip((uv[k] * [w, h]).astype(int), 0, [w - 1, h - 1]); got[name] = np.median(px[xy[:, 1], xy[:, 0]], 0) if len(xy) else np.array([.5, .4, .35])
    near("볼", .042, .032); near("입술", .008, .005, .004); near("턱", 0, -.028)
    for n, c in (("위장 검정", (.11, .115, .10)), ("위장 초록", (.25, .275, .19)), ("위장 갈색", (.31, .235, .17)), ("먼지", (.47, .42, .35)), ("피", (.34, .07, .055)), *got.items()): pal.colors.new().color = [float(x) / 12.92 if x <= .04045 else ((float(x) + .055) / 1.055) ** 2.4 for x in c]          # 붓의 색은 밝기에 비례하는 값(linear)으로 적는다
    print("색", {k: v.round(2).tolist() for k, v in got.items()}); return pal

def lights():
    """좌우가 똑같이 밝은 조명: 얼굴의 비뚤어짐이 그림자 때문인지 모양 때문인지 헷갈리지 않게 한다. 게임에는 들어가지 않는다."""
    c = bpy.data.collections.new("조명"); bpy.context.scene.collection.children.link(c)
    for n, up, turn, power in (("앞", 38, 0, 1.6), ("왼쪽", 20, 72, .95), ("오른쪽", 20, -72, .95), ("뒤", 40, 180, 1.2)):
        d = bpy.data.lights.new(n, "SUN"); d.energy = power; d.angle = .5; d.use_shadow = False; o = bpy.data.objects.new("조명 " + n, d); o.rotation_euler = (math.radians(90 - up), 0, math.radians(turn)); o.hide_select = True; c.objects.link(o)
    w = bpy.context.scene.world = bpy.data.worlds.new("배경"); t = w.node_tree; t.nodes.clear(); new = t.nodes.new; out, a, b, mix, ray = new("ShaderNodeOutputWorld"), new("ShaderNodeBackground"), new("ShaderNodeBackground"), new("ShaderNodeMixShader"), new("ShaderNodeLightPath"); a.inputs[0].default_value, b.inputs[0].default_value = (.42, .44, .47, 1), (.030, .033, .038, 1); t.links.new(ray.outputs["Is Camera Ray"], mix.inputs[0]); t.links.new(a.outputs[0], mix.inputs[1]); t.links.new(b.outputs[0], mix.inputs[2]); t.links.new(mix.outputs[0], out.inputs[0])

def sign(ob):
    """파일을 열 때 뜨는 상자에서 무엇을 눌러야 하는지 알려 주는 글. 단추(buttons.py)가 켜지면 스스로 숨는다. 게임에는 들어가지 않는다."""
    c = bpy.data.collections.new("여는 법"); bpy.context.scene.collection.children.link(c); m = bpy.data.materials.new("글씨"); t = m.node_tree; t.nodes.clear(); e, out = t.nodes.new("ShaderNodeEmission"), t.nodes.new("ShaderNodeOutputMaterial"); e.inputs[0].default_value = (1, .72, .18, 1); t.links.new(e.outputs[0], out.inputs[0]); font = bpy.data.fonts.load(FONT)
    for i, (text, size, z) in enumerate((("상자의 왼쪽 단추 [Allow Execution]을 누르세요", .0135, .119), ("그러면 오른쪽에 한국어 단추가 생깁니다. 상자가 없으면 파일을 닫고 다시 여세요.", .0085, .103))):
        k = bpy.data.curves.new("글", "FONT"); k.body, k.font, k.size, k.align_x, k.resolution_u = text, font, size, "CENTER", 3; o = bpy.data.objects.new("글", k); me = bpy.data.meshes.new_from_object(o); bpy.data.objects.remove(o); me.materials.clear(); me.materials.append(m); q = bpy.data.objects.new(f"여는 법 {i + 1}", me); q.rotation_euler = (math.radians(90), 0, 0); q.location = Vector(ob["face"]) + ob.location + Vector((0, -.16, z)); q.hide_select = True; c.objects.link(q)

def alone():
    """작업 화면은 하나만 남긴다."""
    ws = bpy.context.window_manager.windows[0].workspace; ws.name = "캐릭터 수정"
    for k in [k for k in bpy.data.workspaces if k != ws]:
        with bpy.context.temp_override(workspace=k): bpy.ops.workspace.delete()

def layout(ob):
    """창 하나에 큰 3D 화면과 오른쪽 단추 상자만 남긴다."""
    win = bpy.context.window_manager.windows[0]; assert len(bpy.data.workspaces) == 1, [w.name for w in bpy.data.workspaces]
    for _ in range(8):
        rest = [a for a in win.screen.areas if a.type != "VIEW_3D"]
        if not rest: break
        for a in rest:
            with bpy.context.temp_override(window=win, screen=win.screen, area=a):
                try: bpy.ops.screen.area_close()
                except RuntimeError: pass
    area = next(a for a in win.screen.areas if a.type == "VIEW_3D"); s = area.spaces.active; print("남은 화면", [a.type for a in win.screen.areas], flush=True)
    with bpy.context.temp_override(window=win, screen=win.screen, area=area): s.show_region_ui, s.show_region_toolbar, s.show_region_tool_header = True, False, False
    s.lens, s.clip_start, s.clip_end = 70, .01, 50; h = s.shading; h.type = "SOLID"; h.light = "STUDIO"; h.color_type = "SINGLE"; h.single_color = (.62, .55, .50); h.show_cavity = True; h.cavity_type = "WORLD"; h.type = "MATERIAL"; h.use_scene_lights = h.use_scene_world = True
    o = s.overlay; o.show_floor = o.show_axis_x = o.show_axis_y = o.show_cursor = o.show_object_origins = o.show_outline_selected = o.show_text = o.show_stats = o.show_relationship_lines = o.show_extras = False; o.sculpt_mode_mask_opacity = 0; s.show_gizmo = True; s.show_gizmo_navigate = True
    return area

def paint(ob, pal):
    """붓의 크기를 실제 길이(cm)로 정하고, 색은 늘 색 그림에만 칠하게 한다."""
    sc = bpy.context.scene; sc.unit_settings.system = "METRIC"; sc.unit_settings.length_unit = "CENTIMETERS"; ts = sc.tool_settings
    for mode, tool in (("SCULPT", "sculpt"), ("TEXTURE_PAINT", "image_paint")):
        bpy.ops.object.mode_set(mode=mode); p = getattr(ts, tool); u = p.unified_paint_settings; u.use_unified_size = True
        if tool == "sculpt": u.use_locked_size = "SCENE"; u.unprojected_size = .04
        else: u.size = 26; u.use_unified_color = True; u.color = pal.colors[1].color; p.palette = pal; p.mode = "IMAGE"; p.canvas = bpy.data.images[MODEL + "_Color.png"]; p.seam_bleed = 4
    bpy.ops.object.mode_set(mode="OBJECT")

def main():
    """한 단계가 끝날 때마다 화면이 다시 그려지도록 쉬었다 간다(yield)."""
    if os.path.exists(FILE) and "--over" not in sys.argv: raise SystemExit("이미 있는 파일은 덮어쓰지 않는다: " + FILE)
    os.makedirs(os.path.join(HOME, "처음"), exist_ok=True); first = os.path.join(HOME, "처음", MODEL + "_Color.png")
    if not os.path.exists(first): shutil.copyfile(os.path.join(ART, "Textures", MODEL + "_Color.png"), first)
    model(); find = lambda: bpy.data.objects[TITLE]; pal = swatches(find()).name; lights(); sign(find()); alone(); yield
    layout(find()); yield
    win = lambda: bpy.context.window_manager.windows[0]; area = lambda: next(a for a in win().screen.areas if a.type == "VIEW_3D"); here = lambda: bpy.context.temp_override(window=win(), area=area(), region=[r for r in area().regions if r.type == "WINDOW"][0])          # 화면을 다시 그리면 예전 것은 못 쓰므로 그때마다 찾는다
    with here(): paint(find(), bpy.data.palettes[pal])
    for mode in ("SCULPT", "TEXTURE_PAINT"):                                               # 아래쪽 붓 그림 줄은 숨긴다. 붓은 오른쪽 단추로 고른다
        with here(): bpy.ops.object.mode_set(mode=mode)
        yield
        with here(): area().spaces.active.show_region_asset_shelf = False
        yield
    with here(): bpy.ops.object.mode_set(mode="OBJECT")
    yield
    t = bpy.data.texts.new("buttons.py"); t.write(open(os.path.join(MINE, "buttons.py"), encoding="utf-8").read()); t.use_module = True
    m = t.as_module(); m.aim_view(area().spaces.active.region_3d, find(), "FRONT"); bpy.data.orphans_purge(do_recursive=True); yield
    print("재질", [x.name for x in bpy.data.materials], "그림", [x.name for x in bpy.data.images], "붓", [x.name for x in bpy.data.brushes], "글", [x.name for x in bpy.data.texts])
    with here(): bpy.context.preferences.filepaths.save_version = 0; bpy.ops.wm.save_as_mainfile(filepath=FILE, compress=True, relative_remap=True); bpy.ops.file.make_paths_relative(); bpy.ops.wm.save_mainfile(compress=True)
    print("그림 경로", [i.filepath for i in bpy.data.images if i.source == "FILE"]); print("저장", FILE, os.path.getsize(FILE) // 1024, "KB")

steps = main()
def go():
    try: next(steps); return .4
    except StopIteration: pass
    except BaseException: traceback.print_exc(); print("실패")
    bpy.ops.wm.quit_blender()
if __name__ == "__main__": bpy.app.timers.register(go, first_interval=1)
