using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WayHome.EditorTools
{
    /// <summary>
    /// 총알만 부딪히는 모양을 만든다. 몸이 부딪히는 상자는 실제 물건보다 커서, 조준선에는 적이 보이는데 총알이 빈 모서리에 박히곤 했다.
    /// 상자(와 나무의 원통)는 사람만 막게 옮기고, 그 자리에 보이는 겉모양을 그대로 총알용으로 얹는다.
    /// </summary>
    public static class Precise
    {
        const string Mark = "총알 판정";

        /// 사람은 막지만 총알은 지나가는 것: 철조망, 성긴 난간, 눈에 보이지 않는 싸움터의 끝
        static readonly HashSet<string> open = new() { "철조망", "난간", "계단 난간", "산길 경계", "공원 끝", "동네 끝", "시장 끝" };

        /// 지금 열린 장면을 고친다. 여러 번 불러도 같은 결과가 된다
        public static void Fix()
        {
            foreach (var old in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include).Where(c => c.gameObject.layer == Layers.Shell).ToArray()) Object.DestroyImmediate(old.gameObject);
            var asleep = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include).Where(g => !g.gameObject.activeSelf && g.transform.parent == null && g.GetComponent<Rigidbody>() != null).Select(g => g.gameObject).ToArray(); foreach (var g in asleep) g.SetActive(true); Physics.SyncTransforms();
            var far = new HashSet<Renderer>(); foreach (var g in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude)) { var l = g.GetLODs(); for (int k = 1; k < l.Length; k++) foreach (var r in l[k].renderers) if (r != null && !l[0].renderers.Contains(r)) far.Add(r); }
            var seen = new List<(MeshRenderer r, Bounds b)>(); foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)) { var f = r.GetComponent<MeshFilter>(); if (!r.enabled || far.Contains(r) || f == null || f.sharedMesh == null || r.gameObject.layer != 0 || r.bounds.size.magnitude > 34f || r.sharedMaterials.All(Thin)) continue; seen.Add((r, r.bounds)); }
            int boxes = 0, shapes = 0; long triangles = 0; var done = new HashSet<MeshRenderer>(); var left = new Dictionary<string, int>();
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            {
                if (c.isTrigger || c is not (BoxCollider or CapsuleCollider) || c.gameObject.layer is not (0 or Layers.Husk) || c.GetComponent<MeshFilter>() != null) continue; c.gameObject.layer = open.Contains(c.name) ? Layers.Husk : 0; if (c.gameObject.layer != 0) { boxes++; continue; } Bounds b = c.bounds; if (b.size.magnitude > 22f) continue;
                // 상자와 넉넉히 겹치는 겉모양이 그 물건의 모양이다
                var mine = seen.Where(s => s.b.Intersects(b) && Share(b, s.b) > .3f).ToArray(); if (mine.Length == 0) { left[c.name] = left.TryGetValue(c.name, out int n) ? n + 1 : 1; continue; }
                c.gameObject.layer = Layers.Husk; boxes++; foreach (var (r, _) in mine)
                {
                    var mesh = r.GetComponent<MeshFilter>().sharedMesh; if (!done.Add(r) || r.GetComponent<MeshCollider>() != null) continue; var g = new GameObject(Mark) { layer = Layers.Shell }; g.transform.SetParent(r.transform, false); g.AddComponent<MeshCollider>().sharedMesh = mesh; shapes++; for (int k = 0; k < mesh.subMeshCount; k++) triangles += mesh.GetIndexCount(k) / 3;
                }
            }
            foreach (var g in asleep) g.SetActive(false); Debug.Log($"[총알] {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}: 상자 {boxes}, 겉모양 {shapes} ({triangles / 1000}k), 그대로 둔 것 {string.Join(" ", left.OrderByDescending(k => k.Value).Take(12).Select(k => $"{k.Key} {k.Value}"))}");
        }
        /// 잎, 풀, 빛, 연기처럼 총알이 지나가는 것
        static bool Thin(Material m) => m == null || m.renderQueue >= 2450 || m.name.StartsWith("Leaf") || m.name.StartsWith("Grass");
        static float Share(Bounds a, Bounds b) { Vector3 lo = Vector3.Max(a.min, b.min), hi = Vector3.Min(a.max, b.max), d = Vector3.Max(hi - lo, Vector3.zero); return d.x * d.y * d.z / Mathf.Max(1e-5f, a.size.x * a.size.y * a.size.z); }

        /// 이미 만들어 둔 장면을 모두 고친다
        public static void All(params string[] scenes) { foreach (string path in scenes) { var s = EditorSceneManager.OpenScene(path, OpenSceneMode.Single); Fix(); EditorSceneManager.MarkSceneDirty(s); EditorSceneManager.SaveScene(s); } }
    }
}
