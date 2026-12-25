using System.Linq;
using UnityEditor;
using UnityEngine;

namespace WayHome.EditorTools
{
    /// <summary>편지가 끼워진 물건 둘을 만든다: 땅에 꽂아 세우고 철모를 씌운 총, 두고 간 가방. 실행할 때 Resources에서 불러 쓴다.</summary>
    public static class LetterProps
    {
        const string Dir = "Assets/Game/Resources/", Kept = "Assets/Game/Art/Generated/";
        public static void Build()
        {
            var paper = AssetDatabase.LoadAssetAtPath<Material>(Kept + "편지 종이.mat"); if (paper == null) { paper = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "편지 종이" }; AssetDatabase.CreateAsset(paper, Kept + "편지 종이.mat"); }
            paper.SetColor("_BaseColor", new Color(.93f, .90f, .82f)); paper.SetFloat("_Smoothness", .12f); paper.EnableKeyword("_EMISSION"); paper.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; paper.SetColor("_EmissionColor", new Color(.05f, .047f, .04f)); EditorUtility.SetDirty(paper);
            var shell = Helmet(); var old = AssetDatabase.LoadAssetAtPath<Mesh>(Kept + "철모.asset"); if (old != null) { EditorUtility.CopySerialized(shell, old); shell = old; } else AssetDatabase.CreateAsset(shell, Kept + "철모.asset");
            var green = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/국방색.mat");

            var a = new GameObject("LetterRifle"); var up = new GameObject("세운 총").transform; up.SetParent(a.transform, false); up.localRotation = Quaternion.Euler(4f, 0, 3f); var gun = SceneArt.Place("Rifle", up, Vector3.zero, 0, 1, false); gun.transform.localRotation = Quaternion.Euler(90, 0, 0) * gun.transform.localRotation;
            Bounds b = Of(up.gameObject); gun.transform.position += new Vector3(-b.center.x, -b.min.y - .13f, -b.center.z); b = Of(up.gameObject); Debug.Log($"[편지] 총 {b.size} 꼭대기 {b.max.y:0.00}");
            var cap = Part("철모", up, shell, green); cap.localPosition = new Vector3(0, b.max.y - .075f, 0); cap.localRotation = Quaternion.Euler(-9f, 24f, 6f); var note = Envelope(a.transform, paper); note.localPosition = new Vector3(0, b.max.y * .60f, b.extents.z * .55f + .012f); note.localRotation = Quaternion.Euler(-6f, 0, 9f); Save(a);

            var bag = new GameObject("LetterBag"); var lay = SceneArt.Place("Backpack", bag.transform, Vector3.zero, 0, 1, false); b = Of(lay); lay.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z); b = Of(lay); Debug.Log($"[편지] 가방 {b.size}");
            var slip = Envelope(bag.transform, paper); slip.localPosition = new Vector3(.02f, b.max.y + .035f, b.center.z); slip.localRotation = Quaternion.Euler(-24f, 0, 7f); Save(bag);

            var drop = new GameObject("AirCrate"); var wood = SceneArt.Place("AmmoCrate", drop.transform, Vector3.zero, 0, 1, false); b = Of(wood); float grow = .95f / Mathf.Max(b.size.x, b.size.z); wood.transform.localScale *= grow; b = Of(wood); wood.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z); Debug.Log($"[편지] 보급 상자 {Of(wood).size}"); Save(drop);
            var oil = new GameObject("OilDrum"); var can = SceneArt.Place("Drum", oil.transform, Vector3.zero, 0, 1, false); foreach (var c in can.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); b = Of(can); can.transform.localScale *= .90f / b.size.y; b = Of(can); can.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z); foreach (var r in can.GetComponentsInChildren<Renderer>()) { var ms = r.sharedMaterials; for (int k = 0; k < ms.Length; k++) if (ms[k] != null) ms[k] = SceneArt.Oil(); r.sharedMaterials = ms; } Debug.Log($"[편지] 드럼통 {Of(can).size}"); Save(oil); AssetDatabase.SaveAssets();
        }
        static void Save(GameObject g) { SceneArt.Loose(g); PrefabUtility.SaveAsPrefabAsset(g, Dir + g.name + ".prefab"); Object.DestroyImmediate(g); }
        static Bounds Of(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs.Skip(1)) b.Encapsulate(r.bounds); return b; }
        static Transform Part(string name, Transform parent, Mesh mesh, Material m) { var g = new GameObject(name); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = m; return g.transform; }
        static Transform Envelope(Transform parent, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = "봉투"; g.transform.SetParent(parent, false); g.transform.localScale = new Vector3(.19f, .125f, .005f); g.GetComponent<Renderer>().sharedMaterial = m; return g.transform; }

        /// 철모: 둥근 머리, 귀 쪽이 더 내려온 가장자리, 얇은 테. 안쪽 면도 있다
        static Mesh Helmet()
        {
            const int A = 40, R = 14; const float rx = .118f, rz = .142f, ry = .128f; var v = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>(); var u = new System.Collections.Generic.List<Vector2>();
            for (int side = 0; side < 2; side++) for (int r = 0; r <= R; r++) for (int i = 0; i <= A; i++)
            {
                float a = i * Mathf.PI * 2f / A, ear = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 2.2f), back = Mathf.Clamp01(-Mathf.Cos(a)), last = Mathf.Deg2Rad * (88f + 26f * ear + 20f * back), f = Mathf.Min(1f, r / (R - 1f)) * last, k = side == 0 ? 1f : .955f; float brim = r == R ? 1.045f : 1f; v.Add(new Vector3(Mathf.Sin(a) * Mathf.Sin(Mathf.Min(f, 1.62f)) * rx * k * brim, Mathf.Cos(f) * ry * k - (r == R ? .006f : 0f), Mathf.Cos(a) * Mathf.Sin(Mathf.Min(f, 1.62f)) * rz * k * brim)); u.Add(new Vector2(i * 4f / A, r * 1.5f / R));
            }
            int row = A + 1, half = (R + 1) * row; for (int side = 0; side < 2; side++) for (int r = 0; r < R; r++) for (int i = 0; i < A; i++) { int p = side * half + r * row + i, q = p + row; if (side == 0) t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); else t.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q }); }
            for (int i = 0; i < A; i++) { int p = R * row + i, q = half + p; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            var m = new Mesh { name = "철모" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m;
        }
    }
}
