using UnityEngine;
using UnityEngine.InputSystem;

namespace WayHome
{
    /// <summary>입력을 한곳에 모은다. simulated를 켜면 테스트가 값을 직접 넣는다.</summary>
    [DefaultExecutionOrder(-100)]
    public class PlayerInputs : MonoBehaviour
    {
        [HideInInspector] public bool simulated;
        public float mouseSensitivity = 0.08f;
        public float stickDegreesPerSecond = 170f;

        [System.NonSerialized] public Vector2 move, look;
        [System.NonSerialized] public bool fire, fireDown, aim, sprint, crouch, reload;
        [System.NonSerialized] public bool crouchDown, proneDown, jumpDown, phoneDown, lightDown, interactDown, bandageDown, pauseDown, restartDown, helpDown, hudDown, reloadDown, swapDown, callDown, grenadeDown, droneDown, sendDown, strikeDown;
        /// <summary>게임패드로만: 다음 주무기, 조준경 배율. 물음에 고른 답 (0, 1, 없으면 -1)은 키보드와 함께 쓴다.</summary>
        [System.NonSerialized] public bool nextDown, zoomDown, grenadeHeld; [System.NonSerialized] public int answer = -1, choice = -1;
        /// <summary>이야기 장면 넘기기: 누르고 있는 동안, 짧게 눌렀다 뗀 순간. 아무 키나 누른 순간.</summary>
        [System.NonSerialized] public bool skip, skipTap, anyDown; float skipSince;

        /// <summary>조준경이 달린 총을 들고 있다: 겨누기를 짧게 누르면 켜 두고, 한 번 더 누르면 더 크게, 또 누르면 푼다. 길게 누르면 누르는 동안만 겨눈다</summary>
        [System.NonSerialized] public bool clicks; int stage; bool opened, spent; float pressed;
        /// <summary>한 번 더 눌러서 가장 크게 보는 중</summary>
        public bool Closer => stage == 2;
        /// <summary>휠로 배율을 바꿨다: 고른 배율 그대로 본다</summary>
        public void Steady() { if (stage == 2) stage = 1; }
        /// <summary>켜 둔 조준을 푼다. 단추를 누르고 있으면 그대로 둔다</summary>
        public void Unaim() { if (stage == 0 || aAim == null || aAim.IsPressed()) return; stage = 0; aim = false; }
        void Aim()
        {
            bool held = aAim.IsPressed(); if (!clicks) { stage = 0; opened = spent = false; aim = held; return; }
            if (aAim.WasPressedThisFrame()) { if (stage == 0) { stage = 1; opened = true; pressed = Time.unscaledTime; } else { stage = stage == 1 ? 2 : 0; opened = false; spent = stage == 0; SoundBank.Play2D(SoundId.PhoneTap, .25f); } }
            else if (held && stage == 0 && !spent) { stage = 1; opened = true; pressed = -9f; }
            if (!held) { if (opened && Time.unscaledTime - pressed > .28f) stage = 0; opened = spent = false; } aim = stage > 0;
        }

        bool swallowFire;
        InputActionMap map;
        InputAction aMove, aMouse, aStick, aFire, aAim, aSprint, aCrouch, aReload, aPhone, aLight, aInteract, aBandage, aPause, aRestart, aHelp, aHud, aLow, aProne, aJump, aSkip, aSwap, aCall, aNext, aZoom, aGrenade, aDrone, aSend, aStrike;

        void Awake()
        {
            mouseSensitivity = PlayerPrefs.GetFloat("wayhome.sensitivity", mouseSensitivity);
            map = new InputActionMap("WayHome");
            aMove = map.AddAction("Move", InputActionType.Value);
            aMove.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            aMove.AddBinding("<Gamepad>/leftStick");
            aMouse = map.AddAction("Mouse", InputActionType.Value, "<Mouse>/delta");
            aStick = map.AddAction("Stick", InputActionType.Value, "<Gamepad>/rightStick");
            aFire = Button("Fire", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            aAim = Button("Aim", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            aSprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            aCrouch = Button("Crouch", "<Keyboard>/leftCtrl", null);
            aLow = Button("Low", "<Keyboard>/c", "<Gamepad>/buttonEast");
            aProne = Button("Prone", "<Keyboard>/z", "<Gamepad>/rightStickPress");
            aJump = Button("Jump", "<Keyboard>/space", "<Gamepad>/leftShoulder");
            aSkip = Button("Skip", "<Keyboard>/space", "<Gamepad>/leftShoulder"); aSkip.AddBinding("<Keyboard>/enter");
            aReload = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            aPhone = Button("Phone", "<Keyboard>/tab", "<Gamepad>/select");
            aLight = Button("Light", "<Keyboard>/f", "<Gamepad>/dpad/up");
            aInteract = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonSouth");
            aBandage = Button("Bandage", "<Keyboard>/h", "<Gamepad>/dpad/down");
            aPause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            aRestart = Button("Restart", "<Keyboard>/backspace", null);
            aHelp = Button("Help", "<Keyboard>/f1", null);
            aHud = Button("Status", "<Keyboard>/f2", null);
            aSwap = Button("Swap", "<Keyboard>/q", "<Gamepad>/buttonNorth"); aGrenade = Button("Grenade", "<Keyboard>/g", "<Gamepad>/rightShoulder"); aDrone = Button("Drone", "<Keyboard>/v", null); aSend = Button("Send", "<Keyboard>/x", null); aStrike = Button("Strike", "<Keyboard>/b", null); aCall = Button("Call", "<Keyboard>/t", "<Gamepad>/dpad/left"); aNext = Button("Next", "<Gamepad>/dpad/right", null); aZoom = Button("Zoom", "<Gamepad>/dpad/right", null); Rebind(); Keys.Changed += Rebind;
        }

        /// 스틱은 조금 밀면 천천히, 끝까지 밀면 빠르게 돈다
        static Vector2 Curve(Vector2 s) => s * Mathf.Lerp(.45f, 1.15f, s.sqrMagnitude);

        /// 설정에서 바꾼 키를 입힌다. 장면 넘기기는 '넘기' 키를 함께 쓴다
        void Rebind()
        {
            foreach (var k in Keys.All) { int step = k.action switch { "Up" => 1, "Down" => 2, "Left" => 3, "Right" => 4, _ => 0 }; (step > 0 ? aMove : map.FindAction(k.action)).ApplyBindingOverride(step, k.now); if (k.action == "Jump") aSkip.ApplyBindingOverride(0, k.now); }
        }

        InputAction Button(string name, string key, string pad)
        {
            var a = map.AddAction(name, InputActionType.Button, key);
            if (pad != null) a.AddBinding(pad);
            return a;
        }

        void OnEnable() => map.Enable();
        void OnDisable() => map.Disable();
        void OnDestroy() { Keys.Changed -= Rebind; map.Dispose(); }

        void Update()
        {
            if (simulated) return; Keys.Watch();
            move = Vector2.ClampMagnitude(aMove.ReadValue<Vector2>(), 1f);
            look = aMouse.ReadValue<Vector2>() * mouseSensitivity + Curve(aStick.ReadValue<Vector2>()) * (stickDegreesPerSecond * Time.deltaTime);
            if (Options.Flip) look.y = -look.y; swapDown = aSwap.WasPressedThisFrame(); callDown = aCall.WasPressedThisFrame(); droneDown = aDrone.WasPressedThisFrame(); if (callDown && Gamepad.current is { } grip && grip.leftShoulder.isPressed) { droneDown = true; callDown = false; } grenadeDown = aGrenade.WasPressedThisFrame(); grenadeHeld = aGrenade.IsPressed(); nextDown = aNext.WasPressedThisFrame(); zoomDown = aZoom.WasPressedThisFrame(); sendDown = aSend.WasPressedThisFrame(); strikeDown = aStrike.WasPressedThisFrame() || Gamepad.current is { } lb && lb.leftShoulder.isPressed && lb.buttonWest.wasPressedThisFrame; if (nextDown && Gamepad.current is { } hold && hold.leftShoulder.isPressed) { sendDown = true; nextDown = zoomDown = false; }
            var board = Keyboard.current; var pad = Gamepad.current; answer = board != null && (board.digit1Key.wasPressedThisFrame || board.numpad1Key.wasPressedThisFrame) || pad != null && pad.dpad.left.wasPressedThisFrame ? 0 : board != null && (board.digit2Key.wasPressedThisFrame || board.numpad2Key.wasPressedThisFrame) || pad != null && pad.dpad.right.wasPressedThisFrame ? 1 : -1;
            bool Hit(Key a, Key b) => board != null && (board[a].wasPressedThisFrame || board[b].wasPressedThisFrame); choice = Hit(Key.Digit1, Key.Numpad1) || pad != null && pad.dpad.left.wasPressedThisFrame ? 0 : Hit(Key.Digit2, Key.Numpad2) || pad != null && pad.dpad.up.wasPressedThisFrame ? 1 : Hit(Key.Digit3, Key.Numpad3) || pad != null && pad.dpad.right.wasPressedThisFrame ? 2 : -1;
            fire = aFire.IsPressed(); fireDown = aFire.WasPressedThisFrame();
            if (swallowFire) { swallowFire = fire; fire = fireDown = false; }
            Aim(); sprint = aSprint.IsPressed(); crouch = aCrouch.IsPressed(); reload = aReload.IsPressed();
            crouchDown = aLow.WasPressedThisFrame(); proneDown = aProne.WasPressedThisFrame(); jumpDown = aJump.WasPressedThisFrame();
            phoneDown = aPhone.WasPressedThisFrame(); lightDown = aLight.WasPressedThisFrame();
            interactDown = aInteract.WasPressedThisFrame(); bandageDown = aBandage.WasPressedThisFrame();
            bool was = skip; skip = aSkip.IsPressed(); if (skip && !was) skipSince = Time.unscaledTime; skipTap = was && !skip && Time.unscaledTime - skipSince < .32f; anyDown = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || fireDown || skip && !was;
            pauseDown = aPause.WasPressedThisFrame(); restartDown = aRestart.WasPressedThisFrame(); helpDown = aHelp.WasPressedThisFrame();
            hudDown = aHud.WasPressedThisFrame(); reloadDown = aReload.WasPressedThisFrame();
        }

        /// <summary>메뉴를 닫은 클릭이 그대로 발사로 이어지지 않게, 버튼을 뗄 때까지 무시한다.</summary>
        public void SwallowFire() { swallowFire = true; fire = fireDown = false; }

        public void ChangeSensitivity(float factor)
        {
            mouseSensitivity = Mathf.Clamp(mouseSensitivity * factor, .01f, .5f);
            PlayerPrefs.SetFloat("wayhome.sensitivity", mouseSensitivity);
        }
    }
}
