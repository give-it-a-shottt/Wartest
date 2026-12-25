using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>실행 파일에서 프레임을 잰다. "-perf"를 붙여 켰을 때만 움직인다.</summary>
    public class WarPerf : MonoBehaviour
    {
        static bool Asked => Environment.GetCommandLineArgs().Contains("-perf");
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Go() { if (Asked) DontDestroyOnLoad(new GameObject("측정").AddComponent<WarPerf>().gameObject); }
        static string Out(string n) => Path.Combine(Path.GetDirectoryName(Application.dataPath), n);
        readonly StringBuilder sb = new(); readonly FrameTiming[] t = new FrameTiming[1]; PlayerRig rig; int hits;

        IEnumerator Spot(string n, float x, float z, float lx, float lz, float lift, float seconds, Action each = null)
        {
            var c = rig.controller; c.Teleport(Field.I.On(x, z, .05f + lift)); c.LookAt(Field.I.On(lx, lz, 1.2f)); yield return new WaitForSecondsRealtime(.7f); float s = Time.realtimeSinceStartup, worst = 0; int f = 0, k = 0, drawn = 0, tri = 0; double gpu = 0, cpu = 0; var all = new System.Collections.Generic.List<float>();
            while (Time.realtimeSinceStartup - s < seconds) { f++; float dt = Time.unscaledDeltaTime; all.Add(dt); worst = Mathf.Max(worst, dt); drawn = Mathf.Max(drawn, Battle.I.Drawn); tri = Mathf.Max(tri, Battle.I.Triangles); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, t) > 0) { gpu += t[0].gpuFrameTime; cpu += t[0].cpuMainThreadFrameTime; k++; } if (lift > 0) { c.Teleport(Field.I.On(x, z, lift)); } each?.Invoke(); yield return null; }
            float d = Time.realtimeSinceStartup - s; all.Sort(); float low = all[Mathf.Clamp((int)(all.Count * .99f), 0, all.Count - 1)]; k = Mathf.Max(1, k);
            sb.AppendLine($"{n,-16} {f / d,6:0.0} fps  low1% {1 / low,5:0}  worst {worst * 1000,5:0.0} ms  gpu {gpu / k,5:0.0}  cpu {cpu / k,5:0.0}  men {drawn,4}  tri {tri / 1000,5}k  grass {Battle.I.meadow.Tufts,5}  think {Battle.I.ThinkMs:0.00}  draw {Battle.I.DrawMs:0.00}");
            ScreenCapture.CaptureScreenshot(Out("perf_" + n.Trim().Replace(' ', '_') + ".png")); yield return null; yield return null;
        }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Screen.SetResolution(1920, 1080, FullScreenMode.Windowed); yield return null; rig = PlayerRig.Instance; rig.inputs.simulated = true; yield return null; GameSession.Instance.SetPaused(false);
            if (Mission6.I != null) { yield return Town(); yield break; }
            rig.health.Damaged += _ => hits++; var alive = StartCoroutine(Alive()); yield return new WaitForSecondsRealtime(4f); if (Array.IndexOf(Environment.GetCommandLineArgs(), "-photo") >= 0) { yield return Picture(); yield break; } sb.AppendLine($"{SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} {Screen.width}x{Screen.height}, forest {Battle.I.meadow.Trees}");
            void Line() => sb.AppendLine($"   t {Time.timeSinceLevelLoad:0} alive {Battle.I.Alive(0)}/{Battle.I.Alive(1)} lost {Battle.I.Lost(0)}/{Battle.I.Lost(1)} front {Battle.I.Front:0} hits on me {hits}");
            if (Field.I.Town)
            {
                yield return Spot("avenue", 1, -150, 0, 0, 0, 6f); Line(); yield return Spot("junction", 0, -36, 20, 60, 0, 6f); yield return Spot("yard", 46, -20, 40, 30, 0, 5f); yield return Spot("street", -66, -100, -66, 40, 0, 5f); yield return Spot("roof", -22, 96, 10, -60, Mission4.Roof, 6f); yield return Spot("high", 0, -170, 0, 60, 45, 5f); Line(); StopCoroutine(alive); File.WriteAllText(Out("perf.txt"), sb.ToString()); Application.Quit(); yield break;
            }
            yield return Spot("ridge", -8, -146, 0, 60, 0, 6f); Line(); yield return Spot("line", -40, -52, -30, 40, 0, 6f); yield return Spot("line east", 40, -46, 80, 10, 0, 6f); yield return Spot("behind enemy", 0, 80, -10, -30, 0, 6f); Line(); yield return Spot("high", 0, -60, 0, 40, 45, 5f);
            Roles.I.Pick(1); yield return null; rig.inputs.aim = true; yield return Spot("scope", -8, -146, 10, 60, 0, 5f); rig.inputs.aim = false; yield return new WaitForSecondsRealtime(.4f); Roles.I.Pick(2); yield return null; rig.inputs.fire = true; yield return Spot("machine gun", -40, -58, -30, 40, 0, 6f); rig.inputs.fire = false; Line();
            StopCoroutine(alive); File.WriteAllText(Out("perf.txt"), sb.ToString()); Application.Quit();
        }
        /// 사진 찍기를 실제 실행 파일에서 해 본다
        IEnumerator Picture()
        {
            GameSession.Instance.SetPaused(true); yield return new WaitForSecondsRealtime(.5f); GameSession.Instance.Photo(); yield return new WaitForSecondsRealtime(.3f); var p = PhotoMode.Live; Vector3 from = rig.controller.cam.transform.position; for (int k = 0; k < 60; k++) { p.Move(new Vector3(.5f, .35f, 1f), new Vector2(.25f, -.1f), 0f, true, 1f / 60f); yield return null; } string path = p.Shoot(); yield return new WaitForSecondsRealtime(1.5f); bool made = File.Exists(path); ScreenCapture.CaptureScreenshot(Out("perf_photo.png")); yield return new WaitForSecondsRealtime(.6f); float moved = Vector3.Distance(from, rig.controller.cam.transform.position); p.Close(); yield return new WaitForSecondsRealtime(.3f);
            File.WriteAllText(Out("perf.txt"), $"사진 {made} {path} 움직임 {moved:0.0} m, 돌아온 거리 {Vector3.Distance(from, rig.controller.cam.transform.position):0.00} m, 켜짐 {PhotoMode.On}, 멈춤 {GameSession.Instance.Phase}"); Application.Quit();
        }
        /// <summary>미션 6은 큰 전투가 없는 장면이라 따로 잰다</summary>
        IEnumerator Town()
        {
            Cinema.Mute = true; StartCoroutine(Alive()); yield return new WaitForSecondsRealtime(3f); Mission6.I.Halt(); Mission6.I.enemies.SetActive(true); sb.AppendLine($"{SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}");
            foreach (var (n, at, look) in new[] { ("park", Hometown.On(0, 24), Hometown.On(0, 80, 1.6f)), ("street", Hometown.On(0, 90), Hometown.On(0, 160, 1.6f)), ("market", Hometown.On(0, 175), Hometown.On(0, 240, 1.6f)), ("alley", Hometown.On(-14.2f, 247), Hometown.On(-14.2f, 275, 1.6f)), ("home front", Hometown.On(-32f, 284), Hometown.On(-38f, 306, 4f)), ("room", Hometown.Inside, Hometown.Room + new Vector3(1f, 1f, .5f)) })
            {
                var c = rig.controller; c.Teleport(at + Vector3.up * .05f, 0f); c.LookAt(look); yield return new WaitForSecondsRealtime(.8f); float s = Time.realtimeSinceStartup; double gpu = 0, cpu = 0; int k = 0; var all = new System.Collections.Generic.List<float>(); while (Time.realtimeSinceStartup - s < 4f) { all.Add(Time.unscaledDeltaTime); FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, t) > 0) { gpu += t[0].gpuFrameTime; cpu += t[0].cpuMainThreadFrameTime; k++; } yield return null; } all.Sort(); k = Mathf.Max(1, k);
                sb.AppendLine($"{n,-12} {all.Count / all.Sum(),6:0.0} fps  low1% {1 / all[(int)(all.Count * .99f)],5:0}  gpu {gpu / k,5:0.0}  cpu {cpu / k,5:0.0}"); ScreenCapture.CaptureScreenshot(Out("perf_home_" + n.Replace(' ', '_') + ".png")); yield return null; yield return null;
            }
            File.WriteAllText(Out("perf.txt"), sb.ToString()); Application.Quit();
        }
        IEnumerator Alive() { while (true) { rig.health.hurt = 0f; rig.health.Heal(1000); yield return null; } }
    }
}
