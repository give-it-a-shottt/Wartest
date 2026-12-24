using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using WayHome.EditorTools;

namespace WayHome.War.EditorTools
{
    /// <summary>게임의 나무를 옆에서 찍어 먼 숲에 쓸 그림 한 장(다섯 그루)을 만든다. 그림자와 햇빛 없이 색만 찍는다.</summary>
    static class ForestBaker
    {
        public const string Path = "Assets/Game/War/Baked/Forest.png"; public const float Size = 10.4f; static readonly string[] Trees = { "PineA", "PineB", "PineC", "OakA", "OakB" };

        [MenuItem("The Way Home/전투 시험/3  먼 숲 그림 굽기")]
        public static void Bake()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.white; RenderSettings.reflectionIntensity = 0; RenderSettings.fog = false;
            const int Big = 1024, Small = 256; var cam = new GameObject("카메라").AddComponent<Camera>(); cam.orthographic = true; cam.orthographicSize = Size / 2; cam.aspect = 1; cam.nearClipPlane = .1f; cam.farClipPlane = 60; cam.clearFlags = CameraClearFlags.SolidColor; cam.transform.position = new Vector3(0, Size / 2 - .1f, -25); var extra = cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); extra.renderPostProcessing = false; extra.antialiasing = AntialiasingMode.None;
            var rt = new RenderTexture(Big, Big, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); cam.targetTexture = rt; var atlas = new Color[Small * Trees.Length * Small];
            bool lazy = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            for (int k = 0; k < Trees.Length; k++)
            {
                var holder = new GameObject(Trees[k]).transform; var go = SceneArt.Place(Trees[k], holder, Vector3.zero, 35 * k, 1); foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) if (r.name.EndsWith("_far")) r.enabled = false;
                Color[] Shot(Color back) { cam.backgroundColor = back; cam.Render(); RenderTexture.active = rt; var t = new Texture2D(Big, Big, TextureFormat.RGBAFloat, false, true); t.ReadPixels(new Rect(0, 0, Big, Big), 0, 0); t.Apply(); RenderTexture.active = null; var c = t.GetPixels(); Object.DestroyImmediate(t); return c; }
                for (int warm = 0; warm < 3; warm++) Shot(Color.black);      // 처음 몇 번은 그림이 덜 읽혀 있다
                Color[] dark = Shot(Color.black), light = Shot(Color.white); int n = Big / Small; float solid = 0;
                for (int y = 0; y < Small; y++) for (int x = 0; x < Small; x++)
                {
                    Vector3 sum = Vector3.zero; float cover = 0; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int q = (y * n + j) * Big + x * n + i; Color d = dark[q], l = light[q]; float a = Mathf.Clamp01(1f - ((l.r - d.r) + (l.g - d.g) + (l.b - d.b)) / 3f); sum += new Vector3(d.r, d.g, d.b); cover += a; }
                    Color c = cover > .01f ? new Color(sum.x / cover, sum.y / cover, sum.z / cover, cover / (n * n)) : Color.clear; if (x < 3 || y < 1 || x > Small - 4 || y > Small - 3) c.a = 0; atlas[y * Small * Trees.Length + k * Small + x] = c; solid += c.a;
                }
                Debug.Log($"[군중] 숲 그림 {Trees[k]} 채운 넓이 {solid / (Small * Small):P0}"); Object.DestroyImmediate(holder.gameObject);
            }
            ShaderUtil.allowAsyncCompilation = lazy;
            // 투명한 곳에도 이웃의 색을 채워 둔다: 줄여 볼 때 테두리가 검어지지 않는다
            int W = Small * Trees.Length; for (int pass = 0; pass < 24; pass++) { var next = (Color[])atlas.Clone(); for (int y = 0; y < Small; y++) for (int x = 0; x < W; x++) { if (atlas[y * W + x].r + atlas[y * W + x].g > 0) continue; Color s = Color.clear; int m = 0; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int u = x + i, v = y + j; if (u < 0 || v < 0 || u >= W || v >= Small) continue; var c = atlas[v * W + u]; if (c.r + c.g > 0) { s += c; m++; } } if (m > 0) next[y * W + x] = new Color(s.r / m, s.g / m, s.b / m, 0); } atlas = next; }
            var image = new Texture2D(W, Small, TextureFormat.RGBA32, false); for (int i = 0; i < atlas.Length; i++) { var c = atlas[i]; if (c.r + c.g <= 0) c = new Color(.03f, .035f, .015f, 0); float a = c.a; c = new Color(Mathf.LinearToGammaSpace(Mathf.Clamp01(c.r)), Mathf.LinearToGammaSpace(Mathf.Clamp01(c.g)), Mathf.LinearToGammaSpace(Mathf.Clamp01(c.b)), a); atlas[i] = c; }
            image.SetPixels(atlas); File.WriteAllBytes(Path, image.EncodeToPNG()); cam.targetTexture = null; AssetDatabase.ImportAsset(Path); var im = (TextureImporter)AssetImporter.GetAtPath(Path); im.sRGBTexture = true; im.alphaIsTransparency = false; im.mipmapEnabled = true; im.mipMapsPreserveCoverage = true; im.alphaTestReferenceValue = .42f; im.wrapMode = TextureWrapMode.Clamp; im.anisoLevel = 2; im.maxTextureSize = 2048; im.textureCompression = TextureImporterCompression.CompressedHQ; im.SaveAndReimport(); Debug.Log("[군중] 숲 그림 끝");
        }
    }
}
