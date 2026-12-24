using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 홍보 영상의 재료를 찍는다 (실행 파일에 -film을 붙였을 때만 움직인다). 한 장씩 멈춰 가며 ffmpeg로 보내므로 느린 PC에서도 끊기지 않는다.
    ///   -film 파일.mp4 시작초 길이초 [-fps 60]   시작초만큼 그냥 흘려보낸 뒤 길이초를 찍고 끝낸다
    ///   파일 이름이 .wav이면 그림 대신 같은 자리의 소리만 (음악은 빼고) 제 빠르기로 받는다
    ///   -clean                글과 화면 정보를 숨긴다
    ///   -lens "x z 높이 볼x 볼z 볼높이 / x z 높이 볼x 볼z 볼높이 / 시야각"   카메라를 처음 자리에서 나중 자리로 천천히 옮긴다
    ///   -tale begin|end       미션의 시작 장면이나 끝 장면을 튼다
    ///   -hunt 초              가장 가까운 적 전차를 곁에서 따라가다가 찍기 시작한 뒤 그 초에 로켓이 날아와 멈춘다
    /// </summary>
    [DefaultExecutionOrder(-40)]   // 전장이 보이는 사람을 고르기 전에 카메라를 옮긴다
    public class Film : MonoBehaviour
    {
        static readonly string[] args = Environment.GetCommandLineArgs(); static string Arg(string n, int k = 1) { int i = Array.IndexOf(args, n); return i >= 0 && i + k < args.Length ? args[i + k] : null; }
        static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Go() { if (Arg("-film") == null || FindAnyObjectByType<Film>() != null) return; Flow.NoDisk = true; DontDestroyOnLoad(new GameObject("촬영").AddComponent<Film>().gameObject); }

        Tank prey; float hunt = -1f; bool shot1; float[] a, b; float fov = 40f, began, length; bool rolling, clean;

        IEnumerator Start()
        {
            string path = Arg("-film"); float skip = F(Arg("-film", 2)); length = F(Arg("-film", 3)); int fps = int.Parse(Arg("-fps") ?? "60"); clean = args.Contains("-clean"); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Application.runInBackground = true;
            if (Arg("-lens") is string lens) { var p = lens.Split('/').Select(s => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(F).ToArray()).ToArray(); a = p[0]; b = p[1]; fov = p[2][0]; }
            while (Loading.Busy || PlayerRig.Instance == null || Operation.I == null && Mission6.I == null) yield return null; yield return null; Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            var rig = PlayerRig.Instance; if (Arg("-bot") == null) rig.inputs.simulated = true; if (GameSession.Instance.Phase == SessionPhase.Paused) GameSession.Instance.SetPaused(false); StartCoroutine(Alive(rig));
            if (Arg("-tale") is string tale) { bool end = tale == "end"; yield return new WaitForSeconds(1f); while (Cinema.I == null) yield return null; Cinema.Mute = false; if (Operation.I != null) { var (scene, then) = Operation.I.Tale(end); Cinema.I.Play(scene, then); } else { var s = Mission6.I.story; Cinema.I.Play(tale == "after" ? s.After() : end ? s.Closing() : s.Opening(), null); } }
            if (a != null) { rig.controller.enabled = false; foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; }
            if (Arg("-hunt") is string when) { hunt = F(when); rig.controller.enabled = false; foreach (var v in rig.GetComponentsInChildren<WeaponView>(true)) foreach (var r in v.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true; while (prey == null) { prey = Tank.All.Where(t => t.team == 1 && !t.Dead).OrderBy(t => (t.transform.position - rig.transform.position).sqrMagnitude).FirstOrDefault(); yield return null; } }
            float t0 = Time.time; while (Time.time - t0 < skip) yield return null;
            if (path.EndsWith(".wav")) { var m = FindAnyObjectByType<Music>(); if (m != null) foreach (var s in m.GetComponentsInChildren<AudioSource>()) s.mute = true; began = Time.time; rolling = true; Ear.Take(path, length); yield return new WaitForSecondsRealtime(length + 1.5f); Application.Quit(); yield break; }
            int w = Screen.width, h = Screen.height; var ff = Process.Start(new ProcessStartInfo("ffmpeg", $"-v error -y -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {fps} -i - -vf vflip -c:v libx264 -preset veryfast -crf 14 -pix_fmt yuv420p \"{path}\"") { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true });
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false); byte[] raw = new byte[w * h * 3]; Time.captureFramerate = fps; began = Time.time; rolling = true; yield return null; began = Time.time;
            for (int n = 0; n < length * fps; n++) { yield return new WaitForEndOfFrame(); shot.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); shot.GetRawTextureData<byte>().CopyTo(raw); ff.StandardInput.BaseStream.Write(raw, 0, raw.Length); }
            ff.StandardInput.Close(); ff.WaitForExit(30000); Application.Quit();
        }

        static IEnumerator Alive(PlayerRig rig) { while (rig != null) { if (Arg("-bot") == null || rig.health.Current < 60) rig.health.Heal(1000); yield return null; } }

        void LateUpdate()
        {
            if (clean) foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude)) if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) c.targetDisplay = 7;   // 끄면 게임이 다시 켜므로 없는 화면으로 보낸다
            if (prey != null)
            {
                var eye = PlayerRig.Instance.controller.cam; Transform p = prey.transform; Vector3 side = p.position + p.forward * 9.5f + p.right * 6.5f, on = p.position + Vector3.up * 1.5f; side.y = Field.I.Height(side) + 1.15f; if (rolling && prey.Dead && a == null) { side = eye.transform.position; } eye.transform.SetPositionAndRotation(side, Quaternion.LookRotation(on - side)); eye.fieldOfView = 46f;
                if (rolling && !shot1 && Time.time - began > hunt - .45f) { shot1 = true; Vector3 from = on - p.forward * 34f + p.right * 26f + Vector3.up * 1.2f; Rocket.Launch(from, from, (on - from).normalized, 0, War.Me); }
            }
            if (a == null || PlayerRig.Instance == null) return; float k = rolling ? Mathf.Clamp01((Time.time - began) / length) : 0f; Vector3 P(float[] p, int i) => Field.I != null ? Field.I.On(p[i], p[i + 1], p[i + 2]) : Hometown.On(p[i], p[i + 1], p[i + 2]);
            var cam = PlayerRig.Instance.controller.cam; Vector3 at = Vector3.Lerp(P(a, 0), P(b, 0), k), look = Vector3.Lerp(P(a, 3), P(b, 3), k); cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at)); cam.fieldOfView = fov;
        }
    }
}
