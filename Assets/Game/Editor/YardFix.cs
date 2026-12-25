using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WayHome.EditorTools
{
    /// <summary>
    /// 미션 1의 장면을 구운 빛은 그대로 두고 고친다: 뒷산을 걸어 오를 수 있게 하고, 막사의 북쪽 문을 실제로 열리는 문으로 바꾼다.
    /// 여러 번 불러도 같은 결과가 된다.
    /// </summary>
    public static class YardFix
    {
        const string Folder = "Assets/Game/Scenes/Prototype";
        public static void Run() { var s = EditorSceneManager.OpenScene("Assets/Game/Scenes/Prototype.unity", OpenSceneMode.Single); Fix(); EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); }

        public static void Fix()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include); Hill(all); Doors(all); AssetDatabase.SaveAssets();
        }
        static Mesh Keep(Mesh m, string name) { string p = $"{Folder}/{name}.asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(p); m.name = name; if (old == null) { AssetDatabase.CreateAsset(m, p); return m; } EditorUtility.CopySerialized(m, old); return old; }

        /// 보이는 땅을 그대로 밟는다. 끝에는 보이지 않는 벽을 세운다
        static void Hill(Transform[] all)
        {
            var old = all.First(t => t.name == "산비탈"); var parent = old.parent; Object.DestroyImmediate(old.gameObject); foreach (var t in all) if (t != null && t.name == "산길 경계") Object.DestroyImmediate(t.gameObject);
            var at = new List<Vector3>(); var tri = new List<int>(); foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include))
            {
                if (f.sharedMesh == null || !f.name.StartsWith("Ground") && !(f.transform.parent != null && f.transform.parent.name.StartsWith("Ground"))) continue; var v = f.sharedMesh.vertices; for (int i = 0; i < v.Length; i++) v[i] = f.transform.TransformPoint(v[i]); var map = new Dictionary<int, int>(); var ix = f.sharedMesh.triangles;
                for (int i = 0; i < ix.Length; i += 3) { bool Near(Vector3 p) => p.z > 110f && p.z < 176f && Mathf.Abs(p.x) < 46f; if (!Near(v[ix[i]]) || !Near(v[ix[i + 1]]) || !Near(v[ix[i + 2]])) continue; for (int k = 0; k < 3; k++) { int j = ix[i + k]; if (!map.TryGetValue(j, out int n)) { map[j] = n = at.Count; at.Add(v[j]); } tri.Add(n); } }
            }
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(at); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); m = Keep(m, "HillSlope");
            var hill = new GameObject("산비탈"); hill.transform.SetParent(parent); hill.AddComponent<MeshCollider>().sharedMesh = m;
            void Edge(Vector3 p, Vector3 size) { var g = new GameObject("산길 경계") { layer = Layers.Husk }; g.transform.SetParent(parent); g.transform.position = p; g.AddComponent<BoxCollider>().size = size; }
            foreach (int s in new[] { -1, 1 }) { Edge(new Vector3(33 * s, 2, 104), new Vector3(2, 4, 28)); Edge(new Vector3(27 * s, 9, 129), new Vector3(2, 18, 24)); Edge(new Vector3(30 * s, 9, 117.5f), new Vector3(6, 18, 1)); } Edge(new Vector3(0, 10, 140), new Vector3(56, 20, 2)); Debug.Log($"[연병장] 비탈 삼각형 {tri.Count / 3}, 높이 {m.bounds.min.y:0.0}~{m.bounds.max.y:0.0}");
        }

        /// 전쟁 전 막사에 붙어 있던 닫힌 문 두 짝을 떼어 경첩에 단다. 둘째 막사의 같은 문은 잠겨 있다
        static void Doors(Transform[] all)
        {
            var bar = all.FirstOrDefault(t => t != null && t.name == "잠긴 북쪽 문"); if (bar != null) Object.DestroyImmediate(bar.gameObject);
            var home = all.First(t => t != null && t.name == "전쟁 전 막사"); if (home.Find("북쪽 문") != null) Object.DestroyImmediate(home.Find("북쪽 문").gameObject);
            var root = new GameObject("북쪽 문").transform; root.SetParent(home, false); root.localPosition = new Vector3(0, 0, 10); var door = root.gameObject.AddComponent<Door>(); var leaf = new Transform[2]; int cut = 0;
            for (int q = 0; q < 2; q++) { leaf[q] = new GameObject(q == 0 ? "왼쪽 문짝" : "오른쪽 문짝").transform; leaf[q].SetParent(root, false); leaf[q].localPosition = new Vector3(q == 0 ? -1.2f : 1.2f, 0, 0); var box = leaf[q].gameObject.AddComponent<BoxCollider>(); box.center = new Vector3(q == 0 ? .59f : -.59f, 1.13f, 0); box.size = new Vector3(1.18f, 2.2f, .07f); }
            foreach (var f in home.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null || f.transform.IsChildOf(root)) continue; var source = f.sharedMesh; string file = AssetDatabase.GetAssetPath(source); if (file.EndsWith("BarracksOpen.asset")) source = AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Art/Models/BarracksWhole.fbx").OfType<Mesh>().First(x => x.vertexCount == f.sharedMesh.vertexCount);
                var r = f.GetComponent<MeshRenderer>(); var v = source.vertices.Select(p => home.InverseTransformPoint(f.transform.TransformPoint(p))).ToArray(); bool Leaf(Vector3 p) => Mathf.Abs(p.x) < 1.23f && p.y > .01f && p.y < 2.27f && Mathf.Abs(p.z - 10f) < .09f; if (!v.Any(Leaf)) continue;
                var rest = Object.Instantiate(source); var normals = source.normals; var uv = source.uv; for (int s = 0; s < source.subMeshCount; s++)
                {
                    var ix = source.GetTriangles(s); var stay = new List<int>(); var part = new[] { new List<int>(), new List<int>() }; for (int i = 0; i < ix.Length; i += 3) { Vector3 a = v[ix[i]], b = v[ix[i + 1]], c = v[ix[i + 2]]; if (Leaf(a) && Leaf(b) && Leaf(c)) { part[a.x + b.x + c.x < 0f ? 0 : 1].AddRange(new[] { ix[i], ix[i + 1], ix[i + 2] }); cut++; } else stay.AddRange(new[] { ix[i], ix[i + 1], ix[i + 2] }); }
                    rest.SetTriangles(stay, s, false); for (int q = 0; q < 2; q++)
                    {
                        if (part[q].Count == 0) continue; var map = new Dictionary<int, int>(); var P = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>(); foreach (int j in part[q]) { if (!map.TryGetValue(j, out int n)) { map[j] = n = P.Count; P.Add(leaf[q].InverseTransformPoint(home.TransformPoint(v[j]))); N.Add(leaf[q].InverseTransformDirection(f.transform.TransformDirection(normals[j]))); U.Add(uv[j]); } T.Add(n); }
                        var m = new Mesh(); m.SetVertices(P); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateTangents(); m.RecalculateBounds(); string name = r.sharedMaterials[s].name; var g = new GameObject(name); g.transform.SetParent(leaf[q], false); g.AddComponent<MeshFilter>().sharedMesh = Keep(m, $"BarracksDoor{q}{name}"); var show = g.AddComponent<MeshRenderer>(); show.sharedMaterial = r.sharedMaterials[s]; show.receiveGI = ReceiveGI.LightProbes;
                    }
                }
                var open = Keep(rest, "BarracksOpen"); f.sharedMesh = open; foreach (var c in f.GetComponentsInChildren<MeshCollider>(true)) c.sharedMesh = open;
            }
            door.leaves = leaf; door.angles = new[] { -104f, 97f };
            var other = all.First(t => t != null && t.name == "멀쩡한 둘째 막사"); var had = other.Find("잠긴 문"); if (had != null) Object.DestroyImmediate(had.gameObject); var shut = new GameObject("잠긴 문"); shut.transform.SetParent(other); shut.transform.position = new Vector3(-9.96f, 1.15f, 42f); shut.AddComponent<BoxCollider>().size = new Vector3(.12f, 2.3f, 2.4f); var e = shut.AddComponent<Examine>(); e.prompt = "문 열기"; e.line = "잠겨 있다. 이 막사는 올해 쓰지 않는다.";
            Debug.Log($"[연병장] 떼어 낸 문 삼각형 {cut}");
        }
    }
}
