"""blender --python build.py -- [보기] : 뼈대에 붙여 LOD0~2로 내보내고, 총을 들려 미리 본다."""
import sys; sys.path[:0] = [__import__("os").path.abspath("../../../blender"), "."]
from soldier import *; from low_make import make; reset(); D = np.load("out/posed.npz"); names = [str(n) for n in D["names"]]; J = np.load(os.path.join(CACHE, "joints.npz")); JOINT.update({k: J[k] for k in J})
def piece(name, v, f, uv, w):
    o = make(name, v, f); u = o.data.uv_layers.new(name="UVMap"); u.data.foreach_set("uv", uv.astype(np.float32).ravel())
    k = np.argsort(-w, 1)[:, :4]; m = np.zeros_like(w); np.put_along_axis(m, k, np.take_along_axis(w, k, 1), 1); m[m < .02] = 0; m /= m.sum(1, keepdims=True); m = np.round(m * 100)
    for i, n in enumerate(names):
        g = o.vertex_groups.new(name=n)
        for lv in np.unique(m[:, i]):
            if lv > 0: g.add(np.nonzero(m[:, i] == lv)[0].tolist(), float(lv) / 100, "REPLACE")
    return o
obs = [piece("body", D["v"], D["f"], D["uv"], D["w"])] + [piece("hand" + s, D["hv" + s], D["hf" + s], D["huv" + s], D["hw" + s]) for s in "RL"]; whole = join("Sejin", obs); m = preview_material("Sejin"); use_material(whole, m); a, b = with_lod(whole, .33); c = link(bpy.data.objects.new("Sejin_LOD2", a.data.copy())); d = c.modifiers.new("d", "DECIMATE"); d.ratio = .085; apply_mods(c); rig = skeleton()
for o in (b, c):
    if not o.vertex_groups:
        for g in a.vertex_groups: o.vertex_groups.new(name=g.name)
for o in (a, b, c): o.data.shade_smooth(); o.parent = rig; k = o.modifiers.new("rig", "ARMATURE"); k.object = rig
export("Sejin", [a, b, c], rig); b.hide_render = c.hide_render = True; before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(PROJECT, "Assets/Game/Art/Models/Rifle.fbx"))
A_ = os.path.join(OUT, "Textures", "Rifle_Color.png"); g = preview_material("Rifle") if os.path.exists(A_) else clay()
for o in set(bpy.data.objects) - before:
    if o.type == "MESH": use_material(o, g); o.hide_render = "LOD1" in o.name; o.matrix_world = Matrix.Translation(B(GUN)) @ o.matrix_world
eye = JOINT['head'] + HR @ vec(-.002, .085, .10); front = HR @ vec(0, 0, 1)
V = dict(front0=(eye + front * .95, eye, 85, (800, 900), 40, (50, 0, 180)), front=((.9, 1.35, 2.9), (0, .9, .1), 50, (700, 1100), 24, (50, 0, 160)), face=((-.42, 1.62, 1.25), (.03, 1.52, .15), 70, (900, 900), 32, (45, 0, 200)), back=((1.8, 1.5, -2.4), (0, .95, 0), 50, (700, 1100), 24, (50, 0, 60)), left=((-2.7, 1.3, .8), (0, .95, .1), 50, (700, 1100), 24, (50, 0, 250)), right=((2.7, 1.4, .9), (0, .95, .1), 50, (700, 1100), 24, (50, 0, 110)), hands=((.75, 1.62, .95), (.08, 1.42, .30), 60, (900, 700), 32, (50, 0, 150)), crown=((.55, 2.15, 1.05), (.04, 1.70, .08), 70, (900, 900), 32, (45, 0, 200)), nape=((.55, 1.75, -1.15), (.02, 1.56, .02), 70, (900, 900), 32, (50, 0, 60)), pits=((-.9, 1.2, 1.5), (0, 1.3, .1), 60, (900, 900), 24, (60, 0, 200)))
for n in (sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else "front,face,back,left").split(","):
    e, t, l, s, q, u = V[n]
    for o in bpy.data.objects:
        if o.name.startswith("Rifle"): o.hide_render = n in ("front0", "crown", "nape") or "LOD1" in o.name
    render("n_" + n, B(e), B(t), l, s, q, sun=u)
