using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WayHome.War
{
    /// <summary>플레이어가 고르는 역할: 소총수, 저격수, 기관총 사수. 보급 상자 곁에서 숫자 키로 바꾼다. 총 모양은 아직 하나를 함께 쓴다.</summary>
    [DefaultExecutionOrder(-80)]
    public class Roles : MonoBehaviour
    {
        [Serializable] public class Role { public string name; public float damage, rpm, hip, aim, up, side, range, reload, fov, pace; public int magazine, reserve; [NonSerialized] public int now, left; }
        public static Roles I { get; private set; }

        public PlayerRig rig;
        public Role[] roles =
        {
            new Role { name = "소총", damage = 60, rpm = 600, hip = 1.5f, aim = .12f, up = .80f, side = .32f, range = 420, reload = 2.4f, fov = 46, pace = 1f, magazine = 30, reserve = 180 },
            new Role { name = "저격", damage = 180, rpm = 48, hip = 4f, aim = .015f, up = 2.6f, side = .5f, range = 620, reload = 3.0f, fov = 11, pace = .92f, magazine = 10, reserve = 40 },
            new Role { name = "기관총", damage = 50, rpm = 780, hip = 2.8f, aim = .55f, up = .34f, side = .30f, range = 420, reload = 5.2f, fov = 52, pace = .74f, magazine = 200, reserve = 400 },
        };
        public int Current { get; private set; } public bool Scoped { get; private set; }
        public event Action Changed;

        WeaponSpec spec; Renderer[] view; float feel, walk, sprint; bool hidden;

        void Awake() { I = this; rig.weapon.balance = Instantiate(rig.weapon.balance); spec = rig.weapon.balance.oldRifle; foreach (var r in roles) { r.now = r.magazine; r.left = r.reserve; } }
        void OnDestroy() { if (I == this) I = null; }
        /// 시험할 때 줄여 둔 창 크기가 남지 않게, 보통으로 켜면 늘 전체 화면으로 연다
        static bool Testing => Application.isEditor || Array.Exists(Environment.GetCommandLineArgs(), a => a == "-perf" || a == "-bot");
        void Start() { if (!Testing) { var d = Screen.currentResolution; Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); } walk = rig.controller.walkSpeed; sprint = rig.controller.sprintSpeed; view = rig.GetComponentInChildren<WeaponView>(true).GetComponentsInChildren<Renderer>(true); Current = -1; Pick(last); }
        static int last;        // 쓰러져 다시 시작해도 고른 무기를 그대로 쥔다

        /// <summary>보급 상자: 세 무기의 탄을 모두 채운다.</summary>
        public void Refill() { foreach (var r in roles) { r.now = r.magazine; r.left = r.reserve; } var c = roles[Current]; rig.weapon.Give(c.now, c.left); Changed?.Invoke(); }

        public void Pick(int k)
        {
            if (k == Current || rig.weapon.Current != Weapon.State.Ready) return; if (Current >= 0) { roles[Current].now = rig.weapon.RoundsInMagazine; roles[Current].left = rig.weapon.Reserve; } Current = last = k; var r = roles[k];
            spec.displayName = r.name; spec.bodyDamage = r.damage; spec.roundsPerMinute = r.rpm; spec.hipSpread = r.hip; spec.aimSpread = r.aim; spec.recoilPitch = r.up; spec.recoilYaw = r.side; spec.range = r.range; spec.reloadSeconds = r.reload; spec.magazineSize = r.magazine;
            rig.controller.aimFov = r.fov; rig.controller.walkSpeed = walk * r.pace; rig.controller.sprintSpeed = sprint * r.pace; rig.weapon.Give(r.now, r.left); SoundBank.Play2D(SoundId.MagazineIn, .6f); Changed?.Invoke();
        }

        void Update()
        {
            var key = Keyboard.current; if (key != null && rig.CanAct && !rig.inputs.simulated) for (int i = 0; i < roles.Length; i++) if (key[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && i != Current) { if (Supply.Near(rig.transform.position)) Pick(i); else Hud.Say("무기는 보급 상자 곁에서 바꿀 수 있다."); }
            Scoped = Current == 1 && rig.weapon.Aim01 > .82f && rig.CanAct;
            if (Scoped && feel == 0f) { feel = rig.inputs.mouseSensitivity; rig.inputs.mouseSensitivity = feel * .30f; } else if (!Scoped && feel > 0f) { rig.inputs.mouseSensitivity = feel; feel = 0f; }
        }

        void LateUpdate()
        {
            if (hidden != Scoped) { hidden = Scoped; foreach (var r in view) r.enabled = !hidden; }
            // 싸움터 밖으로는 나가지 못한다
            Vector3 p = rig.transform.position, q = new Vector3(Mathf.Clamp(p.x, -300f, 300f), p.y, Mathf.Clamp(p.z, -262f, 262f)); if (p != q) { q.y = Field.I.Height(q) + .05f; rig.controller.Teleport(q); }
        }
    }
}
