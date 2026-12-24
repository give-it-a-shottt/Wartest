#if UNITY_EDITOR
using System.Collections; using System.IO; using System.Linq; using NUnit.Framework; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.SceneManagement; using UnityEngine.TestTools;
namespace WayHome.War.Tests {
public class WarShots {
  PlayerRig rig; readonly string dir = System.Environment.GetEnvironmentVariable("SHOT_DIR"), only = System.Environment.GetEnvironmentVariable("SHOT_ONLY") ?? "";
  bool Want(string n) => only == "" || only.Split(',').Any(k => n.StartsWith(k));
  IEnumerator Alive() { while (rig != null) { rig.health.Heal(1000); yield return null; } }
  static WaitForSeconds W(float s) => new WaitForSeconds(s);
  void Snap(string n, bool hud = false, int w = 1600, int h = 900) {
    var cam = rig.controller.cam; var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude).Where(c => c.isRootCanvas && c.renderMode != RenderMode.WorldSpace).ToArray();
    foreach (var c in canvases) { c.enabled = hud; if (hud) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = .05f; } }
    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var old = cam.targetTexture; cam.targetTexture = rt; if (hud) { Canvas.ForceUpdateCanvases(); foreach (var c in canvases) c.GetComponent<UnityEngine.UI.CanvasScaler>().SendMessage("Handle"); Canvas.ForceUpdateCanvases(); }
    Battle.I.SendMessage("LateUpdate"); cam.Render(); RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); File.WriteAllBytes(Path.Combine(dir, n + ".png"), t.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = old;
    foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.enabled = true; } Debug.Log($"[사진] {n} t {Time.timeSinceLevelLoad:0.0} 아군 {Battle.I.Alive(0)} 적 {Battle.I.Alive(1)} 잃음 {Battle.I.Lost(0)}/{Battle.I.Lost(1)} 전선 {Battle.I.Front:0} 그린 사람 {Battle.I.Drawn} 삼각형 {Battle.I.Triangles / 1000}k 생각 {Battle.I.ThinkMs:0.00} ms 그리기 준비 {Battle.I.DrawMs:0.00} ms"); }
  void At(float x, float z, float up, Vector3 look) { rig.controller.Teleport(Field.I.On(x, z, .05f)); rig.controller.cam.transform.localPosition = Vector3.up * up; rig.controller.LookAt(look); }
  IEnumerator Free(float x, float z, float up, float lx, float lz, float lup, string n, bool hud = false) { if (!Want(n)) yield break; var c = rig.controller; c.enabled = false; c.Teleport(Field.I.On(x, z, .05f)); yield return null; c.cam.transform.localPosition = Vector3.up * up; c.LookAt(Field.I.On(lx, lz, lup)); yield return null; Snap(n, hud); c.enabled = true; }
  [UnityTest, Timeout(170000)] public IEnumerator Look() {
    LogAssert.ignoreFailingMessages = true; Time.timeScale = 1; yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Game/War/War.unity", new LoadSceneParameters(LoadSceneMode.Single)); rig = PlayerRig.Instance; rig.inputs.simulated = true; yield return null; GameSession.Instance.SetPaused(false); rig.health.Init(100); GameSession.Instance.StartCoroutine(Alive());
    yield return W(3f); rig.controller.LookAt(Field.I.On(0, 40, 0)); yield return null; if (Want("a")) Snap("a1_start", true); yield return Free(-8, -150, 16, 0, 40, 0, "a2_high");
    if (Want("z")) { Debug.Log($"[측정] 숲 {Battle.I.meadow.Trees} 풀 {Battle.I.meadow.Tufts}"); yield return Free(-292, 0, 6f, -390, 10, 20f, "z1_wood"); }
    if (Want("b") || Want("c") || Want("e") || Want("d")) yield return W(5f); yield return Free(-60, -60, 1.7f, -40, 20, 1f, "b1_line", true); yield return Free(-46, -38, 1.5f, -58, -52, 1.2f, "b2_faces"); yield return Free(20, 62, 1.6f, 10, 40, 1f, "b3_enemy"); yield return Free(-150, -20, 1.7f, -100, 40, 1f, "b4_west");
    if (Want("c") || Want("e") || Want("d")) yield return W(6f); yield return Free(-60, -70, 2.2f, -30, 30, 0f, "c2_line"); yield return Free(-20, -36, 1.7f, 20, 60, 1f, "c3_front"); yield return Free(0, -30, 30, 0, 60, 0f, "c4_above"); yield return Free(60, -40, 2f, 0, 20, 1f, "c5_side");
    if (Want("e")) { rig.controller.Teleport(Field.I.On(-8, -146, .05f)); rig.controller.LookAt(Field.I.On(10, 50, 1f)); Roles.I.Pick(1); yield return null; rig.inputs.aim = true; yield return W(.5f); Snap("e1_scope", true); rig.inputs.aim = false; yield return W(.4f); }
    if (Want("d")) yield return W(6f); if (Want("d")) { rig.controller.Teleport(Field.I.On(-30, -48, .05f)); rig.controller.LookAt(Field.I.On(-20, 40, 1f)); Roles.I.Pick(2); rig.inputs.fire = true; yield return W(1.2f); Snap("d1_gun", true); rig.inputs.fire = false; } yield return Free(0, -60, 60, 0, 40, 0f, "d4_above"); } } }
#endif
