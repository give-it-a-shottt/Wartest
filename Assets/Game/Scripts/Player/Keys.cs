using System;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WayHome
{
    /// <summary>바꿀 수 있는 키. 안내 글에 적힌 [E] 같은 표시도 바꾼 키로 보여 준다.</summary>
    public static class Keys
    {
        public class Key
        {
            public readonly string action, label, basic, pad; public string now; public Key(string action, string label, string basic, string pad) { this.action = action; this.label = label; this.basic = basic; this.pad = pad; now = PlayerPrefs.GetString("wayhome.key." + action, basic); }
            public string Tag => Name(now);
        }

        [NoAutoStaticsCleanup] static Key[] all;
        public static Key[] All => all ??= new[]
        {
            new Key("Up", "앞으로 걷기", "<Keyboard>/w", null), new Key("Left", "왼쪽으로 걷기", "<Keyboard>/a", null), new Key("Down", "뒤로 걷기", "<Keyboard>/s", null), new Key("Right", "오른쪽으로 걷기", "<Keyboard>/d", null),
            new Key("Sprint", "달리기, 숨 참기", "<Keyboard>/leftShift", "L3"), new Key("Crouch", "누르는 동안 숙이기", "<Keyboard>/leftCtrl", "B"), new Key("Low", "앉기", "<Keyboard>/c", "B"), new Key("Prone", "엎드리기", "<Keyboard>/z", "R3"), new Key("Jump", "넘기, 장면 넘기기", "<Keyboard>/space", "LB"),
            new Key("Reload", "재장전", "<Keyboard>/r", "X"), new Key("Swap", "바주카포 꺼내기", "<Keyboard>/q", "Y"), new Key("Grenade", "수류탄 겨누기, 떼면 던지기", "<Keyboard>/g", "RB"), new Key("Call", "포격 부르기", "<Keyboard>/t", "◀"), new Key("Drone", "드론 띄우기", "<Keyboard>/v", "LB+◀"), new Key("Send", "분대 보내기, 부르기", "<Keyboard>/x", "LB+▶"), new Key("Strike", "개머리판으로 치기", "<Keyboard>/b", "LB+X"), new Key("Interact", "줍기, 열기, 타기", "<Keyboard>/e", "A"), new Key("Bandage", "붕대 감기", "<Keyboard>/h", "▼"), new Key("Light", "손전등", "<Keyboard>/f", "▲"), new Key("Phone", "휴대폰", "<Keyboard>/tab", "View"),
        };
        /// <summary>지금 게임패드로 하고 있는가. 안내 글이 패드의 단추로 바뀐다.</summary>
        [NoAutoStaticsCleanup] public static bool Pad { get; private set; }
        public static void Hold(bool pad) { if (Pad == pad) return; Pad = pad; Lang.Refresh(); }
        /// <summary>방금 만진 쪽이 패드인지 키보드와 마우스인지 살핀다.</summary>
        public static void Watch()
        {
            if (Pad) { var k = Keyboard.current; var m = Mouse.current; if (k != null && k.anyKey.wasPressedThisFrame || m != null && (m.leftButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 16f) || Gamepad.current == null) Hold(false); return; }
            var p = Gamepad.current; if (p == null) return; if (p.leftStick.ReadValue().sqrMagnitude > .16f || p.rightStick.ReadValue().sqrMagnitude > .16f) { Hold(true); return; } foreach (var c in p.allControls) if (c is UnityEngine.InputSystem.Controls.ButtonControl b && !b.synthetic && b.wasPressedThisFrame) { Hold(true); return; }
        }
        /// <summary>하나라도 처음과 다른가.</summary>
        public static bool Moved { get { if (Pad) return true; foreach (var k in All) if (k.now != k.basic) return true; return false; } }
        [NoAutoStaticsCleanup] public static event Action Changed;

        static readonly string[] kept = { "escape", "enter", "numpadEnter", "f1", "f2", "1", "2", "3", "4", "backspace", "leftMeta", "rightMeta", "contextMenu", "printScreen" };
        public static bool Allowed(string path) => !kept.Contains(path.Substring(path.IndexOf('/') + 1));

        /// <summary>키를 바꾼다. 이미 다른 일에 쓰는 키면 둘을 맞바꾼다.</summary>
        public static void Give(Key key, string path)
        {
            if (!Allowed(path)) return; var other = All.FirstOrDefault(k => k != key && k.now == path); if (other != null) Keep(other, key.now); Keep(key, path); Tell();
        }
        public static void Reset() { foreach (var k in All) Keep(k, k.basic); Tell(); }
        static void Keep(Key k, string path) { k.now = path; if (path == k.basic) PlayerPrefs.DeleteKey("wayhome.key." + k.action); else PlayerPrefs.SetString("wayhome.key." + k.action, path); }
        static void Tell() { Changed?.Invoke(); Lang.Refresh(); }

        static string Name(string path)
        {
            string k = path.Substring(path.IndexOf('/') + 1); return k switch
            {
                "leftShift" => "Shift", "leftCtrl" => "Ctrl", "leftAlt" => "Alt", "rightShift" => "R Shift", "rightCtrl" => "R Ctrl", "rightAlt" => "R Alt", "space" => "Space", "tab" => "Tab", "capsLock" => "Caps", "middleButton" => "Mouse 3", "backButton" => "Mouse 4", "forwardButton" => "Mouse 5",
                _ => k.Length == 1 ? k.ToUpperInvariant() : InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice)
            };
        }

        static readonly Regex sign = new Regex(@"([\[(])([^\[\]()<>]{1,12})([\])])"), twice = new Regex(@"(\[[^\[\]]+\])( \1)+");
        /// <summary>안내 글 속의 [Z], (Tab) 같은 표시를 지금의 키로 바꾼다.</summary>
        public static string Swap(string s) => s.IndexOf('[') < 0 && s.IndexOf('(') < 0 ? s : twice.Replace(sign.Replace(s, m =>
        {
            string t = m.Groups[2].Value; if (Pad && Button(t) is { } b) t = b; else if (t == "W A S D") t = string.Join(" ", All.Take(4).Select(k => k.Tag)); else { var key = All.FirstOrDefault(k => Name(k.basic) == t); if (key == null) return m.Value; t = Pad && key.pad != null ? key.pad : key.Tag; } return m.Groups[1].Value + t + m.Groups[3].Value;
        }), "$1");
        /// 키보드와 마우스에만 있는 표시를 패드의 단추로
        static string Button(string t) => t switch { "W A S D" => "L Stick", "마우스" or "Mouse" => "R Stick", "왼쪽 버튼" or "Left button" or "왼쪽" or "Left" => "RT", "오른쪽 버튼" or "Right button" or "오른쪽" or "Right" => "LT", "휠" or "Wheel" => "▶", "1" or "2" or "3" => "▶", "4" => "Y", "Esc" => "Menu", _ => null };

        /// <summary>메뉴가 새 키를 기다릴 때, 방금 누른 키의 자리. 없으면 null.</summary>
        public static string Pressed()
        {
            var board = Keyboard.current; if (board != null) foreach (var k in board.allKeys) if (k != null && k.wasPressedThisFrame) return "<Keyboard>/" + k.name;
            var mouse = Mouse.current; if (mouse != null) { if (mouse.middleButton.wasPressedThisFrame) return "<Mouse>/middleButton"; if (mouse.backButton.wasPressedThisFrame) return "<Mouse>/backButton"; if (mouse.forwardButton.wasPressedThisFrame) return "<Mouse>/forwardButton"; } return null;
        }
    }
}
