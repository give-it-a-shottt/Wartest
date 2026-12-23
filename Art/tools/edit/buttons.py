"""'귀가' 캐릭터 수정 단추.

이 글은 오세진.blend, 적병사.blend 안에 들어 있다. 파일을 열 때 [Allow Execution]을 누르면 화면 오른쪽에 단추가 생긴다.
하는 일은 세 가지다: 모양 고치기와 색 칠하기를 쉽게 켜 주기, 처음으로 되돌리기, 고친 인물을 게임 파일(FBX와 PNG)로 저장하기.
인터넷에 접속하지 않고, 아래 네 곳 말고는 아무 파일도 건드리지 않는다.
  Assets/Game/Art/Models/<이름>.fbx, Assets/Game/Art/Textures/<이름>_Color.png, 이 .blend 파일, 임시 폴더
"""
import os
import shutil
import tempfile
import time

import bpy
import numpy as np
from mathutils import Euler, Vector

TAB = "귀가"
OURS = ("a0", "aim", "jx", "jy", "jz")          # 점마다 적어 둔 것: 처음 자리, 게임 자세의 자리, 고친 만큼을 게임 자세로 돌리는 값
SCULPT = {"GRAB": ("Grab", "잡아당기기"), "INFLATE": ("Inflate/Deflate", "부풀리기"), "SMOOTH": ("Smooth", "매끈하게")}
START = {"GRAB": .4, "INFLATE": .3, "SMOOTH": .5}          # 붓의 처음 세기. 블렌더의 원래 값(매끈하게 0.7)으로는 살살 문질러도 턱이 1cm 넘게 뭉개졌다
seen = set()                                              # 이 파일을 연 뒤에 한 번이라도 고른 붓
PAINT = {"DRAW": ("Paint Soft", "칠하기"), "SOFTEN": ("Blur", "번지게 하기")}
VIEWS = {"FRONT": ("얼굴 앞", 0, 0, .74), "HALF": ("얼굴 비스듬히", 4, 40, .74), "SIDE": ("얼굴 옆", 0, 90, .74), "BODY": ("온몸", 4, 20, 3.4)}

SHAPE = (
    ("둘러보기", "휠 굴리기: 가까이, 멀리", "휠을 누른 채 끌기: 돌려 보기", "길을 잃으면 [얼굴 앞]"),
    ("고칠 준비", "[얼굴 앞]을 누르고", "[모양 고치기]를 누릅니다.", "[잡아당기기]가 켜집니다."),
    ("턱 당겨 보기", "마우스를 턱 끝에 올립니다.", "동그라미가 붓의 크기입니다.", "왼쪽 단추를 누른 채 아래로", "조금 내렸다가 놓습니다."),
    ("되돌려 보기", "Ctrl 을 누른 채 Z 를 누르면", "방금 한 것이 취소됩니다.", "마음에 들 때까지 3번과 4번을", "되풀이해 보세요."),
    ("다듬기", "울퉁불퉁해졌으면", "[매끈하게]를 누르고", "그 자리를 살살 문지릅니다."),
    ("게임에 넣기", "아래 [게임에 넣기]를 누르고", "상자가 뜨면 [확인]을 누릅니다."),
    ("게임에서 보기", "유니티 창을 한 번 누르고", "막대가 사라질 때까지 기다린 뒤", "Ctrl+Shift+P 를 누릅니다."),
)
COLOUR = (
    ("칠할 준비", "[얼굴 앞]을 누르고", "[색 칠하기]를 누릅니다."),
    ("색 고르기", "작은 색 네모를 하나 누릅니다.", "큰 색 칸이 그 색으로 바뀝니다."),
    ("칠해 보기", "볼 위에서 왼쪽 단추를 누른 채", "쓱 긋습니다.", "반대쪽 볼도 같이 칠해집니다."),
    ("되돌려 보기", "Ctrl 을 누른 채 Z 를 누르면", "방금 칠한 것이 지워집니다."),
    ("게임에 넣기", "아래 [게임에 넣기]를 누르고", "유니티에서 확인합니다."),
)
LESSON = {"SHAPE": SHAPE, "COLOUR": COLOUR}


# ------------------------------------------------------------------ 찾기
def body():
    return next((o for o in bpy.data.objects if o.type == "MESH" and "model" in o), None)


def project():
    """이 파일이 들어 있는 유니티 프로젝트의 폴더."""
    here = os.path.dirname(bpy.data.filepath)
    while here and here != os.path.dirname(here):
        if os.path.isdir(os.path.join(here, "Assets", "Game", "Art", "Models")):
            return here
        here = os.path.dirname(here)
    return None


def picture(ob):
    return bpy.data.images.get(ob["model"] + "_Color.png")


def vectors(me, name):
    v = np.empty(len(me.vertices) * 3, np.float32)
    (me.vertices.foreach_get("co", v) if name == "co" else me.attributes[name].data.foreach_get("vector", v))
    return v.reshape(-1, 3)


def sign(show):
    """'여는 법' 글. 단추가 켜져 있을 때는 숨기고, 저장된 파일에는 늘 보이게 남겨서 다음에 열 때 다시 나오게 한다."""
    c = bpy.data.collections.get("여는 법")
    if c is not None:
        c.hide_viewport = not show


def before_save(*_):
    sign(True)


def after_save(*_):                                         # 끝까지 취소(Ctrl+Z)하면 글이 다시 나오므로, 취소한 뒤에도 부른다
    sign(False)


# ------------------------------------------------------------------ 게임 파일 만들기
def posed(me):
    """팔 벌린 자세에서 고친 만큼을, 게임의 총 든 자세로 옮긴 점의 자리."""
    d = vectors(me, "co") - vectors(me, "a0")
    return vectors(me, "aim") + d[:, :1] * vectors(me, "jx") + d[:, 1:2] * vectors(me, "jy") + d[:, 2:] * vectors(me, "jz")


def lighter(ob, name, ratio):
    """멀리서 보일 간단한 모양."""
    o = bpy.data.objects.new(name, ob.data.copy())
    ob.users_collection[0].objects.link(o)
    m = o.modifiers.new("d", "DECIMATE")
    m.ratio = ratio
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg)
    old = o.data
    o.modifiers.clear()
    o.data = me
    bpy.data.meshes.remove(old)
    return o


def write_model(context, ob, path):
    name = ob["model"]
    rig = bpy.data.objects["Armature"]
    for n in ("_LOD0", "_LOD1", "_LOD2"):                     # 지난번에 남은 것이 있으면 이름이 겹치므로 치운다
        if name + n in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[name + n])
    box = bpy.data.collections.new("내보내기")
    context.scene.collection.children.link(box)
    made = []
    try:
        me = ob.data.copy()
        me.name = name
        me.vertices.foreach_set("co", posed(ob.data).ravel())
        for a in [a.name for a in me.attributes if a.name in OURS or a.name.startswith(".sculpt")]:
            me.attributes.remove(me.attributes[a])
        me.update()
        near = bpy.data.objects.new(name + "_LOD0", me)
        box.objects.link(near)
        made = [near, lighter(near, name + "_LOD1", .33), lighter(near, name + "_LOD2", .085)]
        groups = [g.name for g in ob.vertex_groups]
        for o in made:
            if not o.vertex_groups:
                for g in groups:
                    o.vertex_groups.new(name=g)
            o.data.shade_smooth()
            o.parent = rig
            o.modifiers.new("rig", "ARMATURE").object = rig
        box.objects.link(rig)
        rig.hide_viewport = rig.hide_select = False
        context.view_layer.update()
        rig.hide_set(False)
        for o in context.view_layer.objects:
            o.select_set(False)
        for o in made + [rig]:
            o.select_set(True)
        context.view_layer.objects.active = near
        missing = [o.name for o in made + [rig] if not o.select_get()]
        if missing or [o.name for o in made] != [name + n for n in ("_LOD0", "_LOD1", "_LOD2")]:
            raise RuntimeError("내보낼 것을 고르지 못했습니다: " + ", ".join(missing))
        bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "ARMATURE", "EMPTY"}, apply_scale_options="FBX_SCALE_ALL",
                                 axis_forward="-Z", axis_up="Y", bake_space_transform=False, use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False,
                                 add_leaf_bones=False, bake_anim=False, use_armature_deform_only=False, path_mode="STRIP")
    finally:
        for o in made:
            data = o.data
            bpy.data.objects.remove(o)
            if not data.users:
                bpy.data.meshes.remove(data)
        rig.hide_viewport = rig.hide_select = True
        bpy.data.collections.remove(box)
        context.view_layer.objects.active = ob


def say(title, *lines, good=True):
    bpy.ops.gwiga.say("INVOKE_DEFAULT", title=title, text="\n".join(lines), good=good)


# ------------------------------------------------------------------ 단추
class GWIGA_OT_say(bpy.types.Operator):
    bl_idname = "gwiga.say"
    bl_label = "알림"
    bl_options = {"INTERNAL"}
    title: bpy.props.StringProperty()
    text: bpy.props.StringProperty()
    good: bpy.props.BoolProperty(default=True)

    def invoke(self, context, event):
        return context.window_manager.invoke_props_dialog(self, width=430, title=self.title)

    def draw(self, context):
        c = self.layout.column()
        for i, t in enumerate(self.text.split("\n")):
            c.label(text=t, icon=("CHECKMARK" if self.good else "ERROR") if i == 0 else "BLANK1")
        self.layout.template_popup_confirm("gwiga.ok", text="확인", cancel_text="")

    def execute(self, context):
        return {"FINISHED"}


class GWIGA_OT_ok(bpy.types.Operator):
    bl_idname = "gwiga.ok"
    bl_label = "확인"
    bl_options = {"INTERNAL"}

    def execute(self, context):
        return {"FINISHED"}


class GWIGA_OT_mode(bpy.types.Operator):
    bl_idname = "gwiga.mode"
    bl_label = "하는 일 바꾸기"
    bl_options = {"UNDO"}
    to: bpy.props.StringProperty()

    @classmethod
    def description(cls, context, p):
        return {"OBJECT": "둘러보기만 합니다. 아무것도 바뀌지 않습니다", "SCULPT": "찰흙을 만지듯 모양을 고칩니다", "TEXTURE_PAINT": "피부나 옷에 색을 칠합니다"}[p.to]

    def execute(self, context):
        ob = body()
        context.view_layer.objects.active = ob
        if ob.mode != self.to:
            bpy.ops.object.mode_set(mode=self.to)
        if self.to == "SCULPT":
            bpy.ops.gwiga.brush(kind="GRAB")
        elif self.to == "TEXTURE_PAINT":
            p = context.scene.tool_settings.image_paint
            p.mode, p.canvas = "IMAGE", picture(ob)            # 늘 색 그림에만 칠한다
            bpy.ops.gwiga.brush(kind="DRAW")
        return {"FINISHED"}


class GWIGA_OT_brush(bpy.types.Operator):
    bl_idname = "gwiga.brush"
    bl_label = "붓 고르기"
    bl_options = {"INTERNAL"}
    kind: bpy.props.StringProperty()

    @classmethod
    def description(cls, context, p):
        return {"GRAB": "누른 채 끌면 그 부분이 따라옵니다", "INFLATE": "문지르면 부풀어 오릅니다. Ctrl 을 누른 채 문지르면 꺼집니다", "SMOOTH": "문지르면 울퉁불퉁한 곳이 펴집니다",
                "DRAW": "고른 색을 칠합니다", "SOFTEN": "문지르면 색의 경계가 부드러워집니다"}[p.kind]

    def execute(self, context):
        sculpt = self.kind in SCULPT
        file, brush = ("mesh_sculpt", SCULPT[self.kind][0]) if sculpt else ("mesh_texture", PAINT[self.kind][0])
        bpy.ops.wm.tool_set_by_id(name="builtin.brush")
        bpy.ops.brush.asset_activate(asset_library_type="ESSENTIALS", relative_asset_identifier=f"brushes/essentials_brushes-{file}.blend/Brush/{brush}")
        b = context.scene.tool_settings.sculpt.brush
        if sculpt and b is not None and self.kind not in seen:             # 처음 고를 때만 정하고, 그다음부터는 사용자가 바꾼 세기를 지킨다
            seen.add(self.kind)
            b.strength = START[self.kind]
            if self.kind == "SMOOTH":
                b.smooth_deform_type = "SURFACE"                            # 부피는 지키고 울퉁불퉁한 곳만 편다
        return {"FINISHED"}


class GWIGA_OT_view(bpy.types.Operator):
    bl_idname = "gwiga.view"
    bl_label = "보는 방향"
    bl_description = "그 방향에서 보이게 화면을 옮깁니다"
    bl_options = {"INTERNAL"}
    to: bpy.props.StringProperty()

    def execute(self, context):
        aim_view(context.space_data.region_3d, body(), self.to)
        return {"FINISHED"}


def aim_view(r, ob, to):
    _, up, turn, far = VIEWS[to]
    r.view_perspective = "PERSP"
    r.view_rotation = Euler((np.radians(90 - up), 0, np.radians(-turn)), "XYZ").to_quaternion()
    r.view_location = ob.matrix_world.translation + (ob.matrix_world.to_3x3() @ Vector(ob["face" if to != "BODY" else "middle"]))
    r.view_distance = far


class GWIGA_OT_first(bpy.types.Operator):
    bl_idname = "gwiga.first"
    bl_label = "처음으로 되돌리기"
    bl_options = {"UNDO"}
    what: bpy.props.StringProperty()

    @classmethod
    def description(cls, context, p):
        return "고친 모양을 모두 버리고 처음 모양으로 돌아갑니다" if p.what == "SHAPE" else "칠한 색을 모두 버리고 처음 색으로 돌아갑니다"

    def invoke(self, context, event):
        shape = self.what == "SHAPE"
        return context.window_manager.invoke_confirm(self, event, title="처음 모양으로 되돌릴까요?" if shape else "처음 색으로 되돌릴까요?",
                                                     message="지금까지 고친 모양이 모두 사라집니다." if shape else "지금까지 칠한 색이 모두 사라집니다.", confirm_text="되돌리기", icon="WARNING")

    def execute(self, context):
        ob = body()
        back = ob.mode
        if back != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
        if self.what == "SHAPE":
            ob.data.vertices.foreach_set("co", vectors(ob.data, "a0").ravel())
            ob.data.update()
        else:
            im = picture(ob)
            first = os.path.join(os.path.dirname(bpy.data.filepath), "처음", im.name)
            if not os.path.exists(first):
                self.report({"ERROR"}, "'처음' 폴더에 처음 색 그림이 없습니다: " + first)
                return {"CANCELLED"}
            shutil.copyfile(first, bpy.path.abspath(im.filepath))
            im.reload()
        if back != "OBJECT":
            bpy.ops.object.mode_set(mode=back)
        self.report({"INFO"}, "처음으로 되돌렸습니다. 게임에도 넣으려면 [게임에 넣기]를 누르세요")
        return {"FINISHED"}


class GWIGA_OT_put(bpy.types.Operator):
    bl_idname = "gwiga.put"
    bl_label = "게임에 넣기"
    bl_description = "지금 모양과 색을 게임의 인물로 저장합니다. 이 블렌더 파일도 함께 저장됩니다"
    bl_options = {"UNDO"}
    quiet: bpy.props.BoolProperty(options={"HIDDEN", "SKIP_SAVE"})

    def execute(self, context):
        ob, root = body(), project()
        if root is None:
            say("게임 폴더를 찾지 못했습니다", "이 블렌더 파일을 UnityStudy 폴더의 Art/캐릭터 안에 두고", "다시 열어 주세요.", good=False)
            return {"CANCELLED"}
        name, back, t0 = ob["model"], ob.mode, time.time()
        if back != "OBJECT":
            bpy.ops.object.mode_set(mode="OBJECT")
        art = os.path.join(root, "Assets", "Game", "Art")
        hold = tempfile.mkdtemp(prefix="gwiga_")
        try:
            write_model(context, ob, os.path.join(hold, name + ".fbx"))        # 다 만든 뒤에 옮겨서, 유니티가 반쯤 쓴 파일을 읽지 않게 한다
            shutil.copyfile(os.path.join(hold, name + ".fbx"), os.path.join(art, "Models", name + ".fbx"))
            im = picture(ob)
            if im.is_dirty:
                im.save()                                                       # 색 그림은 게임의 그림 파일을 바로 열어 쓰고 있다
        except RuntimeError as e:
            say("게임에 넣지 못했습니다", "게임 파일은 그대로입니다. 아래 글을 그대로 알려 주세요.", str(e), good=False)
            return {"CANCELLED"}
        except PermissionError:
            say("지금은 저장할 수 없습니다", "유니티가 이 파일을 읽고 있습니다.", "10초쯤 뒤에 다시 눌러 주세요.", good=False)
            return {"CANCELLED"}
        finally:
            shutil.rmtree(hold, ignore_errors=True)
            if back != "OBJECT":
                bpy.ops.object.mode_set(mode=back)
        context.scene["put"] = time.strftime("%m/%d %H:%M")
        bpy.ops.wm.save_mainfile()
        print("게임에 넣음", name, f"{time.time() - t0:.1f}초")
        if not self.quiet:
            say("게임에 넣었습니다", ob.name + "의 지금 모습을 게임에 저장했습니다.", "유니티 창을 한 번 누르고 막대가 사라질 때까지 기다린 뒤,", *ob["where"].split("\n"))
        return {"FINISHED"}


class GWIGA_OT_step(bpy.types.Operator):
    bl_idname = "gwiga.step"
    bl_label = "따라하기 넘기기"
    bl_description = "따라하기의 앞이나 뒤 단계를 봅니다"
    bl_options = {"INTERNAL"}
    by: bpy.props.IntProperty()
    lesson: bpy.props.StringProperty()

    def execute(self, context):
        s = context.scene
        if self.lesson:
            s["lesson"], s["step"] = self.lesson, 0
        s["step"] = int(np.clip(s.get("step", 0) + self.by, 0, len(LESSON[s.get("lesson", "SHAPE")]) - 1))
        return {"FINISHED"}


class GWIGA_OT_clay(bpy.types.Operator):
    bl_idname = "gwiga.clay"
    bl_label = "찰흙으로 보기"
    bl_description = "색을 빼고 모양만 봅니다. 울퉁불퉁한 곳을 찾기 쉽습니다. 다시 누르면 색이 돌아옵니다"
    bl_options = {"INTERNAL"}

    def execute(self, context):
        h = context.space_data.shading
        h.type = "MATERIAL" if h.type == "SOLID" else "SOLID"
        return {"FINISHED"}


class GWIGA_OT_korean(bpy.types.Operator):
    bl_idname = "gwiga.korean"
    bl_label = "블렌더 메뉴를 한국어로"
    bl_description = "블렌더의 메뉴와 설명을 한국어로 바꿉니다. Edit > Preferences > Interface > Language 에서 되돌릴 수 있습니다"
    bl_options = {"INTERNAL"}

    def execute(self, context):
        v = context.preferences.view
        v.language = "ko_KR"
        v.use_translate_interface = v.use_translate_tooltips = True
        return {"FINISHED"}


# ------------------------------------------------------------------ 오른쪽 단추 상자
class Side:
    bl_space_type = "VIEW_3D"
    bl_region_type = "UI"
    bl_category = TAB

    @classmethod
    def poll(cls, context):
        return body() is not None


class GWIGA_PT_lesson(Side, bpy.types.Panel):
    bl_idname = "GWIGA_PT_lesson"
    bl_label = "따라하기"
    bl_order = 0

    def draw(self, context):
        s, c = context.scene, self.layout.column()
        which = s.get("lesson", "SHAPE")
        r = c.row(align=True)
        r.operator("gwiga.step", text="모양", depress=which == "SHAPE").lesson = "SHAPE"
        r.operator("gwiga.step", text="색", depress=which == "COLOUR").lesson = "COLOUR"
        steps = LESSON[which]
        i = min(s.get("step", 0), len(steps) - 1)
        b = c.box().column(align=True)
        b.label(text=f"{i + 1}. {steps[i][0]}", icon="INFO")
        for t in steps[i][1:]:
            b.label(text=t)
        r = c.row(align=True)
        a = r.row(align=True)
        a.enabled = i > 0
        a.operator("gwiga.step", text="이전").by = -1
        a = r.row(align=True)
        a.enabled = i < len(steps) - 1
        a.operator("gwiga.step", text=f"다음 ({i + 1}/{len(steps)})").by = 1


class GWIGA_PT_work(Side, bpy.types.Panel):
    bl_idname = "GWIGA_PT_work"
    bl_label = "고치기"
    bl_order = 1

    def draw(self, context):
        ob, ts, c = body(), context.scene.tool_settings, self.layout.column()
        g = c.grid_flow(columns=2, align=True, row_major=True, even_columns=True)
        for k, v in VIEWS.items():
            g.operator("gwiga.view", text=v[0]).to = k
        c.operator("gwiga.clay", depress=context.space_data.shading.type == "SOLID", icon="SHADING_SOLID")
        c.separator()
        b = c.column(align=True)
        b.scale_y = 1.35
        for to, text, icon in (("OBJECT", "구경하기", "HIDE_OFF"), ("SCULPT", "모양 고치기", "SCULPTMODE_HLT"), ("TEXTURE_PAINT", "색 칠하기", "TPAINT_HLT")):
            b.operator("gwiga.mode", text=text, icon=icon, depress=ob.mode == to).to = to
        if ob.mode not in ("SCULPT", "TEXTURE_PAINT"):
            return
        sculpt = ob.mode == "SCULPT"
        p = ts.sculpt if sculpt else ts.image_paint
        ups = p.unified_paint_settings
        c.separator()
        q = c.box().column()
        t = q.column(align=True)
        for k, (n, text) in (SCULPT if sculpt else PAINT).items():
            t.operator("gwiga.brush", text=text, depress=p.brush is not None and p.brush.name == n).kind = k
        if p.brush is None:
            return
        if not sculpt and p.brush.name == PAINT["DRAW"][0]:
            q.prop(ups if getattr(p.brush, "use_unified_color", True) else p.brush, "color", text="")
            if p.palette:
                q.template_palette(p, "palette")
        q.prop(ups if getattr(p.brush, "use_unified_size", True) else p.brush, "unprojected_size" if sculpt else "size", text="붓 크기", slider=True)
        q.prop(ups if getattr(p.brush, "use_unified_strength", True) else p.brush, "strength", text="세기", slider=True)
        q.prop(ob.data, "use_mirror_x", text="좌우 똑같이 고치기")


class GWIGA_PT_done(Side, bpy.types.Panel):
    bl_idname = "GWIGA_PT_done"
    bl_label = "되돌리기와 게임에 넣기"
    bl_order = 2

    def draw(self, context):
        c = self.layout.column()
        c.operator("ed.undo", text="한 번 취소 (Ctrl+Z)", icon="LOOP_BACK")
        r = c.row(align=True)
        r.operator("gwiga.first", text="처음 모양으로").what = "SHAPE"
        r.operator("gwiga.first", text="처음 색으로").what = "COLOUR"
        c.separator()
        b = c.column()
        b.scale_y = 1.9
        b.operator("gwiga.put", icon="EXPORT")
        when = context.scene.get("put")
        c.label(text=f"마지막으로 넣은 때: {when}" if when else "아직 게임에 넣지 않았습니다")
        if context.preferences.view.language != "ko_KR":
            c.separator()
            c.operator("gwiga.korean", icon="WORLD")


CLASSES = (GWIGA_OT_ok, GWIGA_OT_say, GWIGA_OT_mode, GWIGA_OT_brush, GWIGA_OT_view, GWIGA_OT_first, GWIGA_OT_put, GWIGA_OT_step, GWIGA_OT_clay, GWIGA_OT_korean,
           GWIGA_PT_lesson, GWIGA_PT_work, GWIGA_PT_done)


def ready():
    """파일을 연 직후 '여는 법' 글을 숨기고, 오른쪽 상자를 '귀가' 쪽으로 맞춘다."""
    sign(False)
    for w in bpy.context.window_manager.windows:
        for a in w.screen.areas:
            if a.type == "VIEW_3D":
                for r in a.regions:
                    if r.type == "UI":
                        try:
                            r.active_panel_category = TAB
                            a.tag_redraw()
                        except (TypeError, AttributeError):
                            return .3                         # 아직 화면이 그려지기 전이다
    return None


def register():
    for c in CLASSES:
        old = getattr(bpy.types, c.__name__, None)
        if old is not None:
            bpy.utils.unregister_class(old)
        bpy.utils.register_class(c)
    h = bpy.app.handlers
    for box, f in ((h.save_pre, before_save), (h.save_post, after_save), (h.save_post_fail, after_save), (h.undo_post, after_save), (h.redo_post, after_save)):
        for old in [k for k in box if getattr(k, "__name__", "") == f.__name__]:
            box.remove(old)
        box.append(f)
    if not bpy.app.background:
        bpy.app.timers.register(ready, first_interval=.3)


register()
