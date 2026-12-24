using System; using System.Linq; using System.Reflection; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using WayHome.EditorTools;
namespace WayHome.War.EditorTools
{
    /// <summary>걷고 뛰는 자세를 옆에서 늘어놓고 무릎 각도와 발의 미끄러짐을 잰다.</summary>
    static class GaitLook
    {
        const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        public static void Run()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string outTo = Environment.GetEnvironmentVariable("GAIT_OUT"); var text = new StringBuilder();
            var gaits = new (string name, float low, float aim, float run, float stoop)[] { ("Walk", 0, 0, .07f, 0), ("Press", 0, 1, .07f, 0), ("Jog", 0, 0, .72f, 0), ("Run", 0, 0, 1, 0), ("Dash", .36f, 0, .72f, 1) };
            var cycleOf = typeof(FigureAnimator).GetMethod("Cycle", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            foreach (var (model, rifle) in new[] { ("Sejin", "Rifle"), ("Soldier", "EnemyRifle") })
            {
                var root = new GameObject(model).transform; var body = PrototypeSceneBuilder.Figure(root, model, rifle, 0); var anim = body.anim;
                Vector3 P(string n) => root.InverseTransformPoint(body.Bone(n).position);
                text.AppendLine($"# {model} hips {P("Hips"):F4} thighR {P("ThighR"):F4} shinR {P("ShinR"):F4} footR {P("FootR"):F4} chest {P("Chest"):F4}");
                var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name.EndsWith("1")); var mesh = new Mesh(); skin.BakeMesh(mesh, true);
                var points = mesh.vertices.Select(v => root.InverseTransformPoint(skin.transform.TransformPoint(v))).Where(v => v.y < .02f && v.x > 0).ToArray();
                float heel = points.Min(v => v.z), tip = points.Max(v => v.z); text.AppendLine($"# {model} sole z {heel:F3} ~ {tip:F3} y {points.Min(v => v.y):F3}");
                typeof(FigureAnimator).GetMethod("Awake", Hidden).Invoke(anim, null); var pose = typeof(FigureAnimator).GetMethod("Pose", Hidden);
                void Put(string f, float v) => typeof(FigureAnimator).GetField(f, Hidden | BindingFlags.Public)?.SetValue(anim, v);
                Transform foot = body.Bone("FootR"); Vector3 h0 = foot.InverseTransformPoint(root.TransformPoint(new Vector3(P("FootR").x, 0, heel + .015f))), t0 = foot.InverseTransformPoint(root.TransformPoint(new Vector3(P("FootR").x, 0, tip - .03f)));
                for (int row = 0; row < gaits.Length; row++)
                {
                    var g = gaits[row]; bool stoops = typeof(FigureAnimator).GetField("stoop", Hidden | BindingFlags.Public) != null; float cycle = cycleOf != null ? (float)cycleOf.Invoke(null, new object[] { g.run }) : Mathf.Lerp(1.25f, 2.5f, g.run);
                    void Pose(float p) { Put("phase", p); Put("walk", 1); Put("aimNow", g.aim); Put("crouchNow", stoops ? 0 : g.low); Put("seed", 20 - Time.time); Put("stoop", g.stoop); anim.lookAround = 0; pose.Invoke(anim, new object[] { stoops ? 0 : g.low, g.aim, g.run, cycle }); }
                    for (int k = 0; k < 40; k++)
                    {
                        Pose(k / 40f); Vector3 a = P("ThighR"), b = P("ShinR"), c = P("FootR"), h = root.InverseTransformPoint(foot.TransformPoint(h0)), t = root.InverseTransformPoint(foot.TransformPoint(t0));
                        text.AppendLine($"{model} {g.name} {k / 40f:F3} knee {Vector3.Angle(b - a, c - b):F1} thigh {Mathf.Atan2(b.z - a.z, a.y - b.y) * Mathf.Rad2Deg:F1} hip {P("Hips").y:F3} ankle {c.z:F3} {c.y:F3} heel {h.z:F3} {h.y:F3} toe {t.z:F3} {t.y:F3} cycle {cycle:F3}");
                    }
                    if (model == "Sejin") for (int k = 0; k < 10; k++)
                    {
                        Pose(k / 10f); var stand = new GameObject().transform; stand.position = new Vector3(0, -row * 2.05f, k * 1.25f + 5);
                        var m = new Mesh(); skin.BakeMesh(m, true); var o = new GameObject("p", typeof(MeshFilter), typeof(MeshRenderer)); o.transform.SetPositionAndRotation(skin.transform.position + stand.position, skin.transform.rotation); o.transform.localScale = skin.transform.lossyScale; o.GetComponent<MeshFilter>().sharedMesh = m; o.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials;
                        foreach (var f in body.gun.GetComponentsInChildren<MeshFilter>().Take(1)) { var q = new GameObject("g", typeof(MeshFilter), typeof(MeshRenderer)); q.transform.SetPositionAndRotation(f.transform.position + stand.position, f.transform.rotation); q.transform.localScale = f.transform.lossyScale; q.GetComponent<MeshFilter>().sharedMesh = f.sharedMesh; q.GetComponent<MeshRenderer>().sharedMaterials = f.GetComponent<MeshRenderer>().sharedMaterials; }
                    }
                }
                root.gameObject.SetActive(false);
            }
            for (int row = 0; row < gaits.Length; row++) { var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.transform.position = new Vector3(0, -row * 2.05f - .02f, 10.6f); slab.transform.localScale = new Vector3(3, .04f, 13); }
            var sun = new GameObject("sun", typeof(Light)).GetComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 2.2f; sun.transform.rotation = Quaternion.Euler(35, -60, 0); RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.gray;
            var cam = new GameObject("cam", typeof(Camera)).GetComponent<Camera>(); cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.62f, .66f, .70f); cam.transform.SetPositionAndRotation(new Vector3(20, -3.15f, 10.6f), Quaternion.Euler(0, -90, 0)); cam.orthographicSize = 5.2f; cam.farClipPlane = 60;
            int w = 1950, hgt = 1560; var rt = new RenderTexture(w, hgt, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; for (int i = 0; i < 6; i++) cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(w, hgt, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, hgt), 0, 0); System.IO.File.WriteAllBytes(outTo + ".png", tex.EncodeToPNG()); System.IO.File.WriteAllText(outTo + ".txt", text.ToString()); Debug.Log("[전장] 걸음 그림 " + outTo);
        }
    }
}
