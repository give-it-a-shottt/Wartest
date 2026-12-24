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
        [System.NonSerialized] public bool crouchDown, proneDown, jumpDown, phoneDown, lightDown, interactDown, bandageDown, pauseDown, restartDown, helpDown, hudDown, reloadDown;
        /// <summary>이야기 장면 넘기기: 누르고 있는 동안, 짧게 눌렀다 뗀 순간. 아무 키나 누른 순간.</summary>
        [System.NonSerialized] public bool skip, skipTap, anyDown; float skipSince;

        bool swallowFire;
        InputActionMap map;
        InputAction aMove, aMouse, aStick, aFire, aAim, aSprint, aCrouch, aReload, aPhone, aLight, aInteract, aBandage, aPause, aRestart, aHelp, aHud, aLow, aProne, aJump, aSkip;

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
            aCrouch = Button("Crouch", "<Keyboard>/leftCtrl", "<Gamepad>/buttonEast");
            aLow = Button("Low", "<Keyboard>/c", "<Gamepad>/rightStickPress");
            aProne = Button("Prone", "<Keyboard>/z", "<Gamepad>/dpad/up");
            aJump = Button("Jump", "<Keyboard>/space", "<Gamepad>/leftShoulder");
            aSkip = Button("Skip", "<Keyboard>/space", "<Gamepad>/buttonSouth"); aSkip.AddBinding("<Keyboard>/enter");
            aReload = Button("Reload", "<Keyboard>/r", "<Gamepad>/buttonWest");
            aPhone = Button("Phone", "<Keyboard>/tab", "<Gamepad>/select");
            aLight = Button("Light", "<Keyboard>/f", "<Gamepad>/dpad/up");
            aInteract = Button("Interact", "<Keyboard>/e", "<Gamepad>/buttonSouth");
            aBandage = Button("Bandage", "<Keyboard>/h", "<Gamepad>/dpad/down");
            aPause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            aRestart = Button("Restart", "<Keyboard>/backspace", "<Gamepad>/buttonNorth");
            aHelp = Button("Help", "<Keyboard>/f1", "<Gamepad>/dpad/left");
            aHud = Button("Status", "<Keyboard>/f2", "<Gamepad>/dpad/right");
        }

        InputAction Button(string name, string key, string pad)
        {
            var a = map.AddAction(name, InputActionType.Button, key);
            a.AddBinding(pad);
            return a;
        }

        void OnEnable() => map.Enable();
        void OnDisable() => map.Disable();
        void OnDestroy() => map.Dispose();

        void Update()
        {
            if (simulated) return;
            move = Vector2.ClampMagnitude(aMove.ReadValue<Vector2>(), 1f);
            look = aMouse.ReadValue<Vector2>() * mouseSensitivity + aStick.ReadValue<Vector2>() * (stickDegreesPerSecond * Time.deltaTime);
            fire = aFire.IsPressed(); fireDown = aFire.WasPressedThisFrame();
            if (swallowFire) { swallowFire = fire; fire = fireDown = false; }
            aim = aAim.IsPressed(); sprint = aSprint.IsPressed(); crouch = aCrouch.IsPressed(); reload = aReload.IsPressed();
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
