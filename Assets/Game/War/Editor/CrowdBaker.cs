using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using WayHome.EditorTools;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace WayHome.War.EditorTools
{
    /// <summary>게임에 있는 병사의 움직임(FigureAnimator)과 쓰러짐(Ragdoll)을 장면마다의 뼈 자리로 적고, 거리별 모양을 한 덩어리로 묶는다.</summary>
    static class CrowdBaker
    {
        const string Models = "Assets/Game/War/Models", Out = "Assets/Game/War/Baked";
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly string[] Names = { "Hips", "Spine", "Chest", "Neck", "Head", "UpperArmR", "ForearmR", "HandR", "UpperArmL", "ForearmL", "HandL", "ThighR", "ShinR", "FootR", "ThighL", "ShinL", "FootL" };
        static readonly int Gun = Names.Length;

        /// 한 사람을 세워 놓고 자세를 준 뒤 뼈 자리를 적는다
        class Poser
        {
            public readonly Transform root; public readonly PrototypeSceneBuilder.Body body; public readonly Transform[] bones; readonly Matrix4x4[] undo; readonly MethodInfo pose;
            public Poser(string model, string rifle)
            {
                root = new GameObject(model).transform; body = PrototypeSceneBuilder.Figure(root, model, rifle, 0);
                bones = Names.Select(n => body.Bone(n)).Append(body.gun).ToArray(); undo = bones.Select(b => (root.worldToLocalMatrix * b.localToWorldMatrix).inverse).ToArray();
                typeof(FigureAnimator).GetMethod("Awake", Hidden).Invoke(body.anim, null); pose = typeof(FigureAnimator).GetMethod("Pose", Hidden);
            }
            void Put(string field, float value) => typeof(FigureAnimator).GetField(field, Hidden).SetValue(body.anim, value);
            public void Pose(float phase = 0, float low = 0, float aim = 0, float walk = 0, float run = 0, float recoil = 0, float time = 0, float look = 0, float yaw = 0, float stoop = 0, float prone = 0, float toss = 0)
            {
                Put("phase", phase); Put("crouchNow", low); Put("aimNow", aim); Put("walk", walk); Put("turn", 0); Put("flinch", 0); Put("recoil", recoil); Put("seed", time - Time.time); Put("moveYaw", yaw); Put("attention", 0);
                body.anim.aimPitch = 0; body.anim.lookAround = look; body.anim.stoop = stoop; body.anim.prone = prone; body.anim.throwing = toss; pose.Invoke(body.anim, new object[] { low, aim, run, FigureAnimator.Cycle(run) });
            }
            public Matrix4x4 Bone(int i) => root.worldToLocalMatrix * bones[i].localToWorldMatrix * undo[i];
            public void Record(List<Vector4> table) { for (int i = 0; i < bones.Length; i++) { var m = Bone(i); table.Add(m.GetRow(0)); table.Add(m.GetRow(1)); table.Add(m.GetRow(2)); } }
        }

        /// 이음매 없이 되풀이되는 시간: 앞으로 갔다가 되돌아온다
        static float Swing(int k, int n, float seconds) => seconds * .5f * (1f - Mathf.Cos(2f * Mathf.PI * k / n));

        [MenuItem("The Way Home/전투 시험/1  병사 동작 굽기")]
        public static void Bake()
        {
            System.IO.Directory.CreateDirectory(Out); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Bake("Sejin", "Rifle", "SejinFar", "SejinGun", new Vector2(.473f, .818f), .55f, new[] { (0f, .47f, .050f, .055f), (-.26f, 0f, .052f, .085f), (-.52f, -.26f, .045f, .11f) }, "Ally", "Doyun", "Haram", "Geonu:MachineGun", "Jiho:Sniper", "Taesik", "Oh", "AllyB", "AllyC", "AllyD", "AllyE", "AllyF");
            Bake("Soldier", "EnemyRifle", "SoldierFar", "SoldierGun", new Vector2(.854f, .592f), .43f, new[] { (0f, .43f, .040f, .045f), (-.25f, 0f, .046f, .080f), (-.48f, -.25f, .042f, .10f) }, "FoeA", "FoeB", "FoeC", "FoeD", "FoeF", "FoeG", "FoeH", "FoeI", "FoeJ");
            Fill(); AssetDatabase.SaveAssets(); Debug.Log("[군중] 굽기 끝");
        }

        /// 옷장(Resources/Wardrobe)을 채운다
        static void Fill()
        {
            const string path = "Assets/Game/Resources/Wardrobe.asset"; var w = AssetDatabase.LoadAssetAtPath<Wardrobe>(path); if (w == null) { w = ScriptableObject.CreateInstance<Wardrobe>(); AssetDatabase.CreateAsset(w, path); } var root = new GameObject("옷장").transform;
            w.looks = Wardrobe.Reserves.Concat(Wardrobe.Foes).Append("ManOhHome").Select(n => { var s = SceneArt.Place(n, root, Vector3.zero, 0, 1, false).GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(x => x.name).ToArray(); return new Wardrobe.Look { name = n, shapes = s.Select(x => x.sharedMesh).ToArray(), skins = s[0].sharedMaterials, bones = s[0].bones.Select(b => b.name).ToArray() }; }).ToArray(); EditorUtility.SetDirty(w); Object.DestroyImmediate(root.gameObject); Debug.Log($"[군중] 옷장 {w.looks.Length}명");
        }

        static void Bake(string model, string rifle, string far, string gunModel, Vector2 dark, float muzzle, (float from, float to, float wide, float tall)[] boxes, params string[] people)
        {
            var table = new List<Vector4>(); var clips = new List<CrowdBody.Clip>(); var p = new Poser(model, rifle); int stride = p.bones.Length * 3;
            void Clip(string name, int count, float seconds, bool loop, Action<int> at) { int start = table.Count / stride; for (int k = 0; k < count; k++) { at(k); p.Record(table); } clips.Add(new CrowdBody.Clip { name = name, start = start, count = count, seconds = seconds, loop = loop }); }

            // ---- 모양: 자세를 주기 전에 몸 좌표로 옮겨 둔다
            var skins = p.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name.Substring(s.name.Length - 1));
            var farRoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{far}.fbx"), p.root); var farSkins = farRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(s => s.name).ToArray();
            var gunRoot = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{gunModel}.fbx"), p.root); gunRoot.transform.localPosition = p.body.gun.localPosition;
            var guns = gunRoot.GetComponentsInChildren<MeshFilter>(true).OrderBy(s => s.name).ToArray();
            var shapes = new List<Mesh>(); var kinds = new List<CrowdBody.Kind>();
            foreach (var who in people)
            {
                string n = who.Split(':')[0], hand = who.Contains(':') ? who.Split(':')[1] : null; var man = SceneArt.Place("Man" + n, p.root, Vector3.zero, 0, 1, false); var lods = man.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name.Substring(s.name.Length - 1));
                var away = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/Man{n}Far.fbx"), p.root); var held = guns[0]; GameObject other = null; if (hand != null) { other = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{hand}Hand.fbx"), p.root); other.transform.localPosition = p.body.gun.localPosition; held = other.GetComponentInChildren<MeshFilter>(true); }
                Mesh Full(string name, SkinnedMeshRenderer s) { var b = new Builder(p.root); b.Skin(s, 4, true); b.Part(); b.Rigid(held); return b.Done($"{n} {name}"); }
                Mesh Small(string name, bool split) { var b = new Builder(p.root); foreach (var x in boxes) b.Box(p.body.gun.localPosition + new Vector3(0, x.from < -.2f ? -.025f : 0, (x.from + x.to) / 2), new Vector3(x.wide, x.tall, x.to - x.from), dark); b.Skin(away.GetComponentInChildren<SkinnedMeshRenderer>(true), 2, split); return b.Done($"{n} {name}"); }
                var k = new CrowdBody.Kind { name = n, near = Full("가까이", lods["1"]), mid = Full("보통", lods["2"]), far = Small("멀리", true), cast = Small("그림자", false), body = Skin($"Man{n} 군중", "Man" + n, 1.12f, .55f, model), gear = Skin("장구 군중", "Gear", 1.08f, .7f), gun = Skin($"{hand ?? rifle} 군중", hand ?? rifle, 1f, 1f) }; kinds.Add(k); shapes.AddRange(new[] { k.near, k.mid, k.far, k.cast });
                foreach (var m in new[] { k.near, k.mid, k.far }) Debug.Log($"[군중] {m.name} 조각 {string.Join("/", Enumerable.Range(0, m.subMeshCount).Select(i => (int)m.GetIndexCount(i) / 3))} 점 {m.vertexCount} 크기 {m.bounds.min:F2} ~ {m.bounds.max:F2}");
                Object.DestroyImmediate(man); Object.DestroyImmediate(away); if (other != null) Object.DestroyImmediate(other);
            }
            Bounds skull = default; void Cap(Builder b, int rings, int sides) { if (model != "Sejin") return; if (skull.size == Vector3.zero) skull = b.Skull(); b.Helmet(skull, rings, sides, new Rect(.068f, .036f, .18f, .11f), new Vector2(.27f, .47f)); }
            Mesh Away(string n, SkinnedMeshRenderer s, int count) { var b = new Builder(p.root); b.Skin(s, 2); Cap(b, count == 1 ? 2 : 3, count == 1 ? 7 : 12); foreach (var x in boxes.Take(count)) b.Box(p.body.gun.localPosition + new Vector3(0, count == 1 ? 0 : (x.from < -.2f ? -.025f : 0), (x.from + x.to) / 2), new Vector3(x.wide, x.tall, x.to - x.from), dark); return b.Done($"{model} {n}"); }
            boxes[0].from = boxes[2].from; var speck = Away("아주 멀리", farSkins[1], 1); shapes.Add(speck);
            Object.DestroyImmediate(farRoot); Object.DestroyImmediate(gunRoot);

            // ---- 되풀이되는 동작
            Clip("Idle", 40, 7f, true, k => p.Pose(time: 20 + Swing(k, 40, 5f), look: .5f));
            Clip("Walk", 24, 1f, true, k => p.Pose(k / 24f, walk: 1, run: .07f, time: 20));
            Clip("Jog", 24, 1f, true, k => p.Pose(k / 24f, walk: 1, run: .72f, time: 20));
            Clip("Run", 24, 1f, true, k => p.Pose(k / 24f, walk: 1, run: 1, time: 20));
            Clip("Dash", 24, 1f, true, k => p.Pose(k / 24f, walk: 1, run: .72f, time: 20, stoop: 1));        // 숙여 달리기
            Clip("Press", 24, 1f, true, k => p.Pose(k / 24f, aim: 1, walk: 1, run: .07f, time: 20));          // 겨눈 채 걷기
            Clip("Aim", 24, 5f, true, k => p.Pose(aim: 1, time: 20 + Swing(k, 24, 3.5f)));
            Clip("Kneel", 24, 5f, true, k => p.Pose(low: 1, aim: 1, time: 20 + Swing(k, 24, 3.5f)));
            Clip("Fire", 6, .1f, true, k => p.Pose(aim: 1, time: 20 + k * .017f, recoil: Mathf.Clamp01(1.35f - k / 4f)));
            Clip("KneelFire", 6, .1f, true, k => p.Pose(low: 1, aim: 1, time: 20 + k * .017f, recoil: Mathf.Clamp01(1.35f - k / 4f)));
            Vector3 Muzzle(float low, float prone = 0) { p.Pose(low: low, aim: 1, time: 20, prone: prone); if (prone > 0) Debug.Log($"[군중] {model} 엎드린 자세: 머리 {p.root.InverseTransformPoint(p.body.Bone("Head").position):F2} 골반 {p.root.InverseTransformPoint(p.body.Bone("Hips").position):F2} 발 {p.root.InverseTransformPoint(p.body.Bone("FootR").position):F2}"); return p.Bone(Gun).MultiplyPoint3x4(new Vector3(.105f, 1.485f, .470f + muzzle)); }
            Vector3 stand = Muzzle(0), kneel = Muzzle(1), lying = Muzzle(0, 1); Object.DestroyImmediate(p.root.gameObject);

            // ---- 쓰러짐: 물리로 무너뜨린 것을 그대로 적는다
            var was = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; var ground = new GameObject("땅").AddComponent<BoxCollider>(); ground.size = new Vector3(60, 2, 60); ground.center = Vector3.down;
            var falls = new (string, Vector3 shot, Vector3 speed, Action<Poser> from)[]
            {
                ("Fall 앞에서", Vector3.back, Vector3.zero, q => q.Pose(aim: 1, time: 20)), ("Fall 왼쪽에서", new Vector3(.7f, 0, -.7f), Vector3.zero, q => q.Pose(aim: 1, time: 23)), ("Fall 오른쪽에서", new Vector3(-.7f, 0, -.7f), Vector3.zero, q => q.Pose(aim: 1, time: 26)),
                ("Fall 달리다 1", new Vector3(.2f, 0, -1), Vector3.forward * 3.6f, q => q.Pose(.2f, walk: 1, run: .72f, time: 20)), ("Fall 달리다 2", new Vector3(-.5f, 0, -.8f), Vector3.forward * 3.8f, q => q.Pose(.7f, walk: 1, run: .72f, time: 20)),
                ("Fall 앉아서 1", Vector3.back, Vector3.zero, q => q.Pose(low: 1, aim: 1, time: 20)), ("Fall 앉아서 2", new Vector3(.8f, 0, -.5f), Vector3.zero, q => q.Pose(low: 1, aim: 1, time: 24)),
                ("Blast 1", new Vector3(0, 0, -1), new Vector3(.6f, 4.2f, -3.4f), q => q.Pose(.3f, walk: 1, run: .72f, time: 20)), ("Blast 2", new Vector3(.8f, 0, .4f), new Vector3(3.2f, 4.6f, 1.4f), q => q.Pose(aim: 1, time: 20)),
            };
            for (int f = 0; f < falls.Length; f++)
            {
                var (name, shot, speed, from) = falls[f]; p = new Poser(model, rifle); from(p); Random.InitState(100 + f); p.body.anim.ragdoll.Collapse(shot, speed);
                foreach (var b in p.root.GetComponentsInChildren<Rigidbody>()) b.interpolation = RigidbodyInterpolation.None;
                Physics.SyncTransforms(); Clip(name, 84, 2.8f, false, k => { if (k > 0) for (int s = 0; s < 4; s++) Physics.Simulate(1f / 120f); });
                var hips = p.root.InverseTransformPoint(p.body.Bone("Hips").position); Debug.Log($"[군중] {model} {name}: 골반이 멈춘 자리 {hips:F2}"); Object.DestroyImmediate(p.root.gameObject);
            }
            Object.DestroyImmediate(ground.gameObject); Physics.simulationMode = was;

            // ---- 엎드려 쏘기, 엎드린 채 쓰러짐, 수류탄 던지기. 번호가 밀리지 않게 끝에 붙인다
            p = new Poser(model, rifle); Clip("Prone", 24, 5f, true, k => p.Pose(aim: 1, time: 20 + Swing(k, 24, 3.5f), prone: 1)); Clip("ProneFire", 6, .1f, true, k => p.Pose(aim: 1, time: 20 + k * .017f, recoil: Mathf.Clamp01(1.35f - k / 4f), prone: 1));
            Clip("Fall 엎드려서", 40, 1.33f, false, k => { float t = Mathf.SmoothStep(0, 1, k / 26f); p.Pose(aim: 1 - t, time: 20, prone: 1); Slump(p, t); });
            Clip("Throw", 36, 1.15f, false, k => p.Pose(aim: 1, time: 20, toss: Mathf.Max(.001f, k / 35f))); Object.DestroyImmediate(p.root.gameObject);

            // ---- 저장
            string path = $"{Out}/{model}.asset"; AssetDatabase.DeleteAsset(path); var asset = ScriptableObject.CreateInstance<CrowdBody>(); AssetDatabase.CreateAsset(asset, path); foreach (var m in shapes) AssetDatabase.AddObjectToAsset(m, asset);
            asset.shapes = shapes.ToArray(); asset.table = table.ToArray(); asset.bones = stride / 3; asset.clips = clips.ToArray(); asset.muzzleStand = stand; asset.muzzleKneel = kneel; asset.muzzleProne = lying; asset.kinds = kinds.ToArray(); asset.speck = speck;
            asset.body = Skin($"{model} 군중", model, 1.12f, .55f); asset.gun = Skin($"{rifle} 군중", rifle, 1f, 1f); EditorUtility.SetDirty(asset);
            Debug.Log($"[군중] {model}: 장면 {table.Count / stride}, 뼈 {stride / 3}, 표 {table.Count * 16 / 1024} KB, 총구 {stand:F2} {kneel:F2}");
        }

        /// 엎드린 채 고개를 떨구고 총을 놓는다
        static void Slump(Poser p, float t)
        {
            Transform head = p.body.Bone("Head"), neck = p.body.Bone("Neck"), chest = p.body.Bone("Chest"); Vector3 right = p.root.right; chest.RotateAround(chest.position, right, 13f * t); neck.RotateAround(neck.position, right, 26f * t); head.RotateAround(head.position, right, 22f * t); head.RotateAround(head.position, p.root.up, 34f * t);
            foreach (var (n, side) in new[] { ("ForearmR", 1f), ("ForearmL", -1f) }) { var b = p.body.Bone(n); b.RotateAround(b.position, p.root.up, side * 24f * t); b.RotateAround(b.position, right, 9f * t); } var g = p.body.gun; g.position += p.root.up * (-.13f * t) + p.root.right * (.07f * t); g.RotateAround(g.position, p.root.forward, -68f * t);
        }

        static Material Skin(string name, string set, float bright, float gloss, string detail = null)
        {
            string path = $"{Out}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("WayHome/Crowd")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("WayHome/Crowd"); Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/{set}_{n}.png");
            m.SetTexture("_BaseMap", Tex("Color")); Texture2D Fine(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Game/Art/Textures/{detail ?? set}_{n}.png"); m.SetTexture("_NormalMap", Fine("Normal")); m.SetTexture("_MaskMap", Fine("Mask")); m.SetColor("_Tint", new Color(bright, bright, bright)); m.SetFloat("_Gloss", gloss); EditorUtility.SetDirty(m); return m;
        }

        /// 여러 조각을 몸 좌표의 한 모양으로 묶는다
        class Builder
        {
            readonly Transform root; readonly List<Vector3> v = new(), n = new(); readonly List<Vector4> t = new(), w = new(), b = new(); readonly List<Vector2> uv = new(); readonly List<List<int>> parts = new() { new() };
            public Builder(Transform root) => this.root = root;
            public void Part() => parts.Add(new());
            public void Skin(SkinnedMeshRenderer s, int most, bool split = false)
            {
                var m = s.sharedMesh; int first = v.Count; var map = s.bones.Select(x => Array.IndexOf(Names, x.name)).ToArray(); var here = s.bones.Select((x, i) => root.worldToLocalMatrix * x.localToWorldMatrix * m.bindposes[i]).ToArray();
                if (map.Any(i => i < 0)) throw new Exception("모르는 뼈: " + string.Join(", ", s.bones.Where(x => Array.IndexOf(Names, x.name) < 0).Select(x => x.name)));
                var mv = m.vertices; var mn = m.normals; var mt = m.tangents; var mu = m.uv; var mw = m.boneWeights;
                for (int i = 0; i < mv.Length; i++)
                {
                    var x = mw[i]; var q = new[] { (x.weight0, x.boneIndex0), (x.weight1, x.boneIndex1), (x.weight2, x.boneIndex2), (x.weight3, x.boneIndex3) }.OrderByDescending(a => a.Item1).Take(most).ToArray(); float sum = q.Sum(a => a.Item1); var k = Matrix4x4.zero;
                    foreach (var (a, j) in q) for (int e = 0; e < 16; e++) k[e] += here[j][e] * a / sum;
                    v.Add(k.MultiplyPoint3x4(mv[i])); n.Add(k.MultiplyVector(mn[i]).normalized); Vector4 g = mt.Length > 0 ? mt[i] : new Vector4(1, 0, 0, 1); Vector3 g3 = k.MultiplyVector(g).normalized; t.Add(new Vector4(g3.x, g3.y, g3.z, g.w)); uv.Add(mu[i]);
                    Vector4 ww = Vector4.zero, bb = Vector4.zero; for (int e = 0; e < q.Length; e++) { ww[e] = q[e].Item1 / sum; bb[e] = q[e].Item1 > 0 ? map[q[e].Item2] : 0; } w.Add(ww); b.Add(bb);
                }
                int own = parts.Count - 1; if (split) Part(); for (int i = 0; i < m.subMeshCount; i++) parts[split && s.sharedMaterials[i].name.StartsWith("Gear") ? own + 1 : own].AddRange(m.GetIndices(i).Select(j => j + first));
            }
            /// 머리뼈에만 붙은 살의 크기
            public Bounds Skull()
            {
                int head = Array.IndexOf(Names, "Head"); Bounds s = default; bool any = false; float low = v.Where((x, i) => b[i].x == head && w[i].x > .85f).Max(x => x.y) - .135f;
                for (int i = 0; i < v.Count; i++) if (b[i].x == head && w[i].x > .85f && v[i].y > low) { if (!any) { s = new Bounds(v[i], Vector3.zero); any = true; } else s.Encapsulate(v[i]); } return s;
            }
            /// 방탄모: 머리에 맞춘 둥근 껍데기. 앞은 눈썹 위, 옆은 귀 위쪽, 뒤는 목덜미까지 내려온다. 무늬는 군복 그림에서 빌린다
            public void Helmet(Bounds s, int rings, int sides, Rect cloth, Vector2 dark)
            {
                int head = Array.IndexOf(Names, "Head"), first = v.Count; float top = s.max.y + .024f, cx = s.center.x, cz = s.center.z, ax = s.extents.x + .021f, az = s.extents.z + .020f, belt = s.max.y - .082f; int rows = rings + 4;      // 둥근 지붕, 치마 두 줄, 안쪽으로 접힌 테 한 줄
                for (int j = 0; j < rows; j++) for (int i = 0; i <= sides; i++)
                {
                    float a = 2f * Mathf.PI * i / sides, sn = Mathf.Sin(a), cs = Mathf.Cos(a), front = Mathf.Max(0, cs), back = Mathf.Max(0, -cs), side = Mathf.Abs(sn); float edge = belt - .010f - .034f * side * side - .040f * back * back; Vector3 at, up; float far;
                    if (j <= rings) { float f = Mathf.PI * .5f * j / rings, r = Mathf.Pow(Mathf.Sin(f), .86f); at = new Vector3(cx + ax * r * sn, belt + (top - belt) * Mathf.Pow(Mathf.Max(0, Mathf.Cos(f)), .92f), cz + az * r * cs); up = new Vector3(Mathf.Sin(f) * sn / ax, Mathf.Cos(f) / (top - belt), Mathf.Sin(f) * cs / az).normalized; far = .80f * j / rings; }
                    else
                    {
                        float k = j - rings; float flare = 1f + (k >= 2 ? .035f + .075f * front * front * front : .012f); float y = k == 1 ? Mathf.Lerp(belt, edge, .5f) : edge; if (k == 3) { flare -= .075f; y += .006f; }
                        at = new Vector3(cx + ax * flare * sn, y, cz + az * flare * cs); up = k == 3 ? new Vector3(-sn * .4f, -.9f, -cs * .4f).normalized : new Vector3(sn, k == 2 ? -.1f : .12f, cs).normalized; far = .80f + .10f * Mathf.Min(k, 2);
                    }
                    Vector3 side3 = Vector3.Cross(Vector3.up, up); if (side3.sqrMagnitude < 1e-4f) side3 = Vector3.right; side3.Normalize();
                    v.Add(at); n.Add(up); t.Add(new Vector4(side3.x, side3.y, side3.z, 1)); uv.Add(j == rows - 1 ? dark : new Vector2(cloth.center.x + cloth.width * .5f * far * sn, cloth.center.y + cloth.height * .5f * far * cs)); w.Add(new Vector4(1, 0, 0, 0)); b.Add(new Vector4(head, 0, 0, 0));
                }
                for (int j = 0; j < rows - 1; j++) for (int i = 0; i < sides; i++) { int q = first + j * (sides + 1) + i, z = q + sides + 1; if (j > 0) parts[^1].AddRange(new[] { q, z + 1, q + 1 }); parts[^1].AddRange(new[] { q, z, z + 1 }); }
            }
            void One(Vector3 p, Vector3 normal, Vector4 tangent, Vector2 at) { v.Add(p); n.Add(normal); t.Add(tangent); uv.Add(at); w.Add(new Vector4(1, 0, 0, 0)); b.Add(new Vector4(Gun, 0, 0, 0)); }
            public void Rigid(MeshFilter f)
            {
                var m = f.sharedMesh; int first = v.Count; var k = root.worldToLocalMatrix * f.transform.localToWorldMatrix; var mt = m.tangents; var mv = m.vertices; var mn = m.normals; var mu = m.uv;
                for (int i = 0; i < mv.Length; i++) { Vector4 g = mt.Length > 0 ? mt[i] : new Vector4(1, 0, 0, 1); Vector3 g3 = k.MultiplyVector(g).normalized; One(k.MultiplyPoint3x4(mv[i]), k.MultiplyVector(mn[i]).normalized, new Vector4(g3.x, g3.y, g3.z, g.w), mu[i]); }
                for (int i = 0; i < m.subMeshCount; i++) parts[^1].AddRange(m.GetIndices(i).Select(j => j + first));
            }
            public void Box(Vector3 at, Vector3 size, Vector2 where)
            {
                for (int d = 0; d < 3; d++) for (int s = -1; s <= 1; s += 2)
                {
                    int first = v.Count; Vector3 normal = Vector3.zero, a = Vector3.zero, c = Vector3.zero; normal[d] = s; a[(d + 1) % 3] = 1; c[(d + 2) % 3] = s;
                    foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) }) One(at + Vector3.Scale(normal + a * x + c * y, size) * .5f, normal, new Vector4(a.x, a.y, a.z, 1), where);
                    parts[^1].AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
                }
            }
            public Mesh Done(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(v); m.SetNormals(n); m.SetTangents(t); m.SetUVs(0, uv); m.SetUVs(2, w); m.SetUVs(3, b); m.subMeshCount = parts.Count; for (int i = 0; i < parts.Count; i++) m.SetTriangles(parts[i], i); m.RecalculateBounds(); MeshUtility.Optimize(m); return m;
            }
        }
    }
}
