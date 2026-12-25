using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 사진 찍기. 멈춘 전장에서 카메라만 떼어 둘레를 돌아다니며 그림 파일로 남긴다. 화면의 글과 내 손은 숨긴다.
    /// 플레이어에게서 30 m까지만 갈 수 있고 벽은 지나지 못한다.
    /// </summary>
    [DefaultExecutionOrder(900)] public class PhotoMode : MonoBehaviour
    {
        const float Far = 30f; static PhotoMode live; public static bool On => live != null;
        Camera cam; Vector3 pos, home, local; Quaternion turn; float yaw, pitch, fov, fovWas, told, born; int wait; string saved = ""; Canvas own; Text help, note; readonly List<Canvas> hid = new(); readonly List<Renderer> hands = new(); static readonly RaycastHit[] hits = new RaycastHit[1];
        /// <summary>찍은 그림이 쌓이는 곳: 내 사진 폴더 안</summary>
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "The Way Home");

        public static void Begin(PlayerRig rig)
        {
            if (live != null) return; live = new GameObject("사진 찍기").AddComponent<PhotoMode>(); live.Open(rig.controller.cam);
        }
        void Open(Camera c)
        {
            cam = c; born = Time.unscaledTime; local = c.transform.localPosition; turn = c.transform.localRotation; fovWas = c.fieldOfView; fov = 60f; pos = home = c.transform.position; Vector3 e = c.transform.eulerAngles; yaw = e.y; pitch = Mathf.DeltaAngle(0f, e.x);
            foreach (var v in FindObjectsByType<Canvas>()) if (v.isRootCanvas && v.enabled) { v.enabled = false; hid.Add(v); } foreach (var r in c.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hands.Add(r); }
            own = gameObject.AddComponent<Canvas>(); own.renderMode = RenderMode.ScreenSpaceOverlay; own.sortingOrder = 60; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; var low = new Vector2(.5f, 0f); var paper = new Color(.93f, .91f, .85f);
            help = UiKit.Shadowed(UiKit.Label(transform, "도움말", low, new Vector2(0, 54), new Vector2(1700, 40), 24, TextAnchor.MiddleCenter, paper)); help.text = "움직이기 [W A S D]    위아래 [E] [Q]    빠르게 [Shift]    당기기 [휠]    찍기 [Space]    글 숨기기 [H]    끝내기 [Esc]"; note = UiKit.Shadowed(UiKit.Label(transform, "알림", low, new Vector2(0, 100), new Vector2(1700, 40), 26, TextAnchor.MiddleCenter, new Color(.96f, .74f, .38f)));
        }
        void Update()
        {
            if (cam == null) { Destroy(gameObject); return; } if (wait > 0 && --wait == 0) { own.enabled = true; told = Time.unscaledTime + 4f; } note.text = Time.unscaledTime < told ? saved : ""; if (Time.unscaledTime - born < .15f) return;
            var k = Keyboard.current; var m = Mouse.current; var p = Gamepad.current; float dt = Mathf.Min(Time.unscaledDeltaTime, .05f); Vector3 go = default; Vector2 look = default; bool fast = false, shoot = false, leave = false; float zoom = 0f;
            if (k != null) { go += new Vector3((k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0), (k.eKey.isPressed ? 1 : 0) - (k.qKey.isPressed ? 1 : 0), (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0)); fast = k.leftShiftKey.isPressed; shoot = k.spaceKey.wasPressedThisFrame; leave = k.escapeKey.wasPressedThisFrame; if (k.hKey.wasPressedThisFrame) help.enabled = !help.enabled; }
            if (m != null) { look += m.delta.ReadValue() * Options.Sensitivity; zoom += m.scroll.ReadValue().y; }
            if (p != null) { Vector2 a = p.leftStick.ReadValue(); go += new Vector3(a.x, (p.rightShoulder.isPressed ? 1 : 0) - (p.leftShoulder.isPressed ? 1 : 0), a.y); look += p.rightStick.ReadValue() * (110f * dt); zoom += (p.rightTrigger.ReadValue() - p.leftTrigger.ReadValue()) * dt * 8f; shoot |= p.buttonSouth.wasPressedThisFrame; leave |= p.buttonEast.wasPressedThisFrame || p.startButton.wasPressedThisFrame; }
            if (leave) { Close(); return; } Move(go, look, zoom, fast, dt); if (shoot && wait == 0) Shoot();
        }
        /// <summary>카메라를 옮긴다. 자동 시험도 이것을 부른다</summary>
        public void Move(Vector3 go, Vector2 look, float zoom, bool fast, float dt)
        {
            float slow = fov / 60f; yaw += look.x * slow; pitch = Mathf.Clamp(pitch - look.y * slow, -88f, 88f); fov = Mathf.Clamp(fov * Mathf.Exp(-zoom * .09f), 14f, 85f); Vector3 step = Quaternion.Euler(pitch, yaw, 0) * new Vector3(go.x, 0, go.z) + Vector3.up * go.y; step = Vector3.ClampMagnitude(step, 1f) * ((fast ? 11f : 3.4f) * dt); float l = step.magnitude; if (l < 1e-5f) return;
            if (Physics.SphereCastNonAlloc(pos, .16f, step / l, hits, l + .05f, Layers.WorldMask, QueryTriggerInteraction.Ignore) > 0) { step -= hits[0].normal * Mathf.Min(0f, Vector3.Dot(step, hits[0].normal)); l = step.magnitude; if (l < 1e-5f || Physics.SphereCastNonAlloc(pos, .16f, step / l, hits, l + .05f, Layers.WorldMask, QueryTriggerInteraction.Ignore) > 0) return; }
            pos = home + Vector3.ClampMagnitude(pos + step - home, Far);
        }
        public string Shoot()
        {
            string path; try { Directory.CreateDirectory(Folder); path = Path.Combine(Folder, $"TheWayHome_{DateTime.Now:yyyyMMdd_HHmmss_ff}.png"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { saved = "사진을 저장할 수 없다"; told = Time.unscaledTime + 4f; return null; }
            own.enabled = false; wait = 3; ScreenCapture.CaptureScreenshot(path); saved = $"사진 폴더에 저장했다      {Path.GetFileName(path)}"; return path;
        }
        /// 스스로 켜지는 화면 정보가 있으므로 장면마다 다시 끈다
        void LateUpdate() { if (cam == null || hid.Count == 0) return; foreach (var c in hid) if (c != null && c.enabled) c.enabled = false; cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(pitch, yaw, 0)); cam.fieldOfView = fov; }
        public void Close()
        {
            Restore(); live = null; Destroy(gameObject); GameSession.Instance.SetPaused(true);
        }
        void Restore() { if (cam != null) { cam.transform.localPosition = local; cam.transform.localRotation = turn; cam.fieldOfView = fovWas; } foreach (var c in hid) if (c != null) c.enabled = true; foreach (var r in hands) if (r != null) r.enabled = true; hid.Clear(); hands.Clear(); }
        void OnDestroy() { if (live == this) { live = null; Restore(); } }
        public static PhotoMode Live => live;
    }
}
