"""총을 쥔 맨손. 손 자세와 손목 위치는 soldier.py와 같다. blender --python hands.py -- <출력 폴더>"""
import sys, os
sys.path.insert(0, os.path.abspath("../../../blender"))
from soldier import *


def skin_hand(n, w, R, fx, th, el):
    f = Field(np.minimum(w, w + R[:, 0] * .14) - .10, np.maximum(w, w + R[:, 0] * .14) + .10, .0014); back = unit(el - w); J = hand(f, w, R, fx, th, glove=-.0004, back=back)
    f.capsule(w + back * .085, w + back * .004, .0300, .0245, .010, flat=(R[:, 1], .80)); W = lambda *p: w + R @ np.array(p, np.float32); nail = []
    for name, pts in J.items():
        pts = [np.asarray(p, np.float32) for p in pts]
        for i, p in enumerate(pts[1:-1]):                                               # 마디: 뼈가 도드라지고 위에 주름이 잡힌다
            d = unit(pts[i + 2] - pts[i]); up = unit(R[:, 1] - d * (R[:, 1] @ d)) if name != "thumb" else unit(np.cross(d, R[:, 0])) * (1 if np.cross(d, R[:, 0]) @ R[:, 1] > 0 else -1); r = .0088 if name != "thumb" else .0104
            f.ellipsoid(p + up * r * .42, vec(.0072, .0072, .0072), None, .004)
        a, b = pts[-2], pts[-1]; d = unit(b - a); up = unit(np.cross(unit(np.cross(d, unit(pts[-2] - pts[-3]))), d)) if np.linalg.norm(np.cross(d, unit(pts[-2] - pts[-3]))) > .08 else unit(R[:, 1] - d * (R[:, 1] @ d))
        if up @ R[:, 1] < 0 and name == "thumb": up = -up
        if name != "thumb":
            up = unit(R[:, 1] - d * (R[:, 1] @ d)) if abs(d @ R[:, 1]) < .75 else unit(R[:, 0] - d * (R[:, 0] @ d)) * (1 if d @ R[:, 1] < 0 else -1)
        side = np.cross(up, d); r = .0080 if name != "thumb" else .0092; c = b + d * .0015 + up * r * .86; F = np.stack([side, up, d], 1); nail.append((c, F, r)); f.box(c, (r * .62, .0009, r * .82), .0008, F, .0012)
    for z0, z1 in ((.024, .029), (.004, .009), (-.012, -.011), (-.026, -.030)): f.capsule(W(.018, .0105, z0 * .55), W(.080, .0125, z1), .0021, .0026, .007)      # 손등 힘줄
    f.displace(lambda q: lumps(q, .05, 61) * .00035 + noise3(q, .02, 2.4, 62) * .00010); f.half(w + back * .070, back); o = f.mesh("hand" + n, "skin", relax=1)
    p = coords(o); k = np.zeros(len(p), np.float32)
    for c, F, r in nail: u = (p - c) @ F; k = np.maximum(k, (np.abs(u[:, 0]) < r * .64) * (np.abs(u[:, 2]) < r * .84) * (u[:, 1] > -.0012))
    part(o, k); return o


if __name__ == "__main__":
    out = sys.argv[sys.argv.index("--") + 1]; reset(); obs = [skin_hand(*a) for a in (("R", RW, RR, RF, RT, ER), ("L", LW, LR, LF, LT, EL))]
    for o in obs:
        a = np.empty(len(o.data.vertices), np.float32); o.data.attributes["part"].data.foreach_get("value", a); np.savez(os.path.join(out, o.name + ".npz"), v=coords(o), f=np.array([list(p.vertices) for p in o.data.polygons if len(p.vertices) == 4], np.int32), t=np.array([list(p.vertices) for p in o.data.polygons if len(p.vertices) == 3], np.int32).reshape(-1, 3), nail=a)
    m = clay(); [use_material(o, m) for o in obs]; bpy.ops.import_scene.fbx(filepath=os.path.join(PROJECT, "Assets/Game/Art/Models/EnemyRifle.fbx")); g = clay(); g.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.05, .05, .05, 1)
    for o in bpy.data.objects:
        if o.type == "MESH" and o not in obs: use_material(o, g); o.hide_render = "LOD1" in o.name; o.matrix_world = Matrix.Translation(B(GUN)) @ o.matrix_world
    render("hands_a", B((.55, 1.62, .75)), B((.10, 1.43, .33)), 60, (900, 700), 24, sun=(50, 0, 150)); render("hands_b", B((-.45, 1.40, .85)), B((.06, 1.43, .38)), 60, (900, 700), 24, sun=(50, 0, 200)); print({o.name: len(o.data.vertices) for o in obs})
