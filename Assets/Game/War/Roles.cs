using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>플레이어의 무기: 소총, 저격, 기관총(1~3), 바주카포(4 또는 Q), 수류탄(5 또는 G). 어디서나 바꿀 수 있고, 탄은 무기마다 따로 센다.</summary>
    [DefaultExecutionOrder(-80)]
    public class Roles : MonoBehaviour
    {
        [Serializable] public class Role { public string name; public float damage, rpm, hip, aim, up, side, range, reload, fov, pace, back = .6f; public int magazine, reserve; public bool semi; public SoundId sound = SoundId.PlayerShot; [NonSerialized] public int now, left; }
        public static Roles I { get; private set; }
        public const int Rifle = 0, Sniper = 1, Gun = 2, Bazooka = 3;

        public PlayerRig rig;
        public Role[] roles =
        {
            new Role { name = "소총", damage = 60, rpm = 600, hip = 1.5f, aim = .12f, up = .80f, side = .32f, range = 420, reload = 2.4f, fov = 46, pace = 1f, magazine = 30, reserve = 180 },
            new Role { name = "저격", damage = 180, rpm = 50, hip = 4f, aim = .01f, up = 2.4f, side = .35f, range = 700, reload = 3.0f, fov = 11, pace = .92f, back = .98f, magazine = 10, reserve = 40, semi = true, sound = SoundId.SniperShot },
            new Role { name = "기관총", damage = 50, rpm = 780, hip = 2.8f, aim = .55f, up = .34f, side = .30f, range = 420, reload = 5.2f, fov = 52, pace = .78f, magazine = 200, reserve = 400, sound = SoundId.HeavyShot },
            new Role { name = "바주카포", damage = 0, rpm = 60, hip = 1.2f, aim = .15f, up = 3.0f, side = .8f, range = 400, reload = 3.4f, fov = 48, pace = .86f, back = .8f, magazine = 1, reserve = 3, semi = true, sound = SoundId.Rocket },
        };
        public int Current { get; private set; } public bool Scoped { get; private set; }
        /// <summary>주무기: 소총, 저격, 기관총 가운데 하나</summary>
        public int Main { get; private set; }
        /// <summary>조준경의 배율과, 숨을 참고 있는 정도 (1 넉넉함, 0 바닥남)</summary>
        public float Zoom => 60f / roles[Sniper].fov; public float Breath { get; private set; } = 1f; public bool Holding { get; private set; }
        public event Action Changed;
        /// <summary>남은 수류탄. 보급 상자에서 다시 채운다.</summary>
        public int Grenades { get; private set; } = 3; [NonSerialized] public int pouch = 3; float tossed = -9f, heldAt, force = 1f; bool winding, aimed, shown; int taught; Arc arc; float look; /// <summary>수류탄을 겨누는 중</summary>
        public bool Winding => winding;

        /// <summary>물음에 답하는 동안에는 숫자 키로 무기를 바꾸지 않는다</summary>
        public static bool Locked;
        WeaponSpec spec; WeaponView view; Renderer[] parts; float walk, sprint, gasp, drift; bool hidden; static readonly float[] zooms = { 20f, 11f, 6.5f }; int zoom = 1; int Level => rig.inputs.Closer ? zooms.Length - 1 : zoom; bool told;

        void Awake() { I = this; rig.weapon.balance = Instantiate(rig.weapon.balance); spec = rig.weapon.balance.oldRifle; foreach (var r in roles) { r.now = r.magazine; r.left = r.reserve; } }
        void OnDestroy() { if (I == this) I = null; }
        /// 시험할 때 줄여 둔 창 크기가 남지 않게, 보통으로 켜면 늘 전체 화면으로 연다
        static bool Testing => Options.Window || Application.isEditor || Array.Exists(Environment.GetCommandLineArgs(), a => a == "-perf" || a == "-bot");
        void Start()
        {
            if (!Testing) { var d = Screen.currentResolution; Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow); } walk = rig.controller.walkSpeed; sprint = rig.controller.sprintSpeed;
            view = rig.GetComponentInChildren<WeaponView>(true); parts = view.GetComponentsInChildren<Renderer>(true); Current = -1; Main = last; Pick(last, true);
        }
        static int last;        // 쓰러져 다시 시작해도 고른 무기를 그대로 쥔다

        /// <summary>보급 상자: 모든 무기의 탄을 채운다.</summary>
        /// <summary>수류탄 하나를 더 받는다. 주머니보다 둘까지 더 넣는다</summary>
        public void Gift() { Grenades = Mathf.Min(pouch + 2, Grenades + 1); Changed?.Invoke(); }
        public void Refill() { Grenades = pouch; foreach (var r in roles) { r.now = r.magazine; r.left = r.reserve; } if (Fixed) { Changed?.Invoke(); return; } var c = roles[Current]; rig.weapon.Give(c.now, c.left); Changed?.Invoke(); }

        public void Pick(int k, bool atOnce = false)
        {
            if (k == Current || !atOnce && rig.weapon.Current == Weapon.State.Checking) return; if (Current >= 0) { roles[Current].now = rig.weapon.RoundsInMagazine; roles[Current].left = rig.weapon.Reserve; } Current = k; if (k != Bazooka) Main = last = k; var r = roles[k];
            spec.displayName = r.name; spec.bodyDamage = r.damage; spec.roundsPerMinute = r.rpm; spec.hipSpread = r.hip; spec.aimSpread = r.aim; spec.recoilPitch = r.up; spec.recoilYaw = r.side; spec.range = r.range; spec.reloadSeconds = r.reload; spec.magazineSize = r.magazine;
            rig.weapon.semi = r.semi; rig.weapon.shotSound = r.sound; rig.weapon.launch = k == Bazooka ? Launch : null; rig.controller.scope = k == Sniper; Optic.On(rig).Fit(k == Rifle ? Optic.Kind.Rifle : k == Bazooka ? Optic.Kind.Rocket : Optic.Kind.None, view.models[k].root.transform); rig.controller.recoilReturn = r.back;
            rig.controller.aimFov = r.fov; rig.controller.walkSpeed = walk * r.pace; rig.controller.sprintSpeed = sprint * r.pace; rig.weapon.Give(r.now, r.left); view.Use(k, atOnce); if (!atOnce) SoundBank.Play2D(SoundId.MagazineIn, .6f); if (k == Sniper && !atOnce && !told) { told = true; Hud.Hint("[오른쪽 버튼] 조준경   한 번 더 누르면 더 크게   또 누르면 해제", 8f); } Changed?.Invoke();
        }
        /// <summary>모든 무기의 성질을 고친다 (버티기에서 강해질 때). 손에 든 무기에도 바로 먹는다</summary>
        public void Tune(Action<Role> how)
        {
            if (Fixed) global::WayHome.War.Mount.I.Leave(); int k = Current; roles[k].now = rig.weapon.RoundsInMagazine; roles[k].left = rig.weapon.Reserve; foreach (var r in roles) { int magazine = r.magazine, reserve = r.reserve; how(r); r.now += r.magazine - magazine; r.left += r.reserve - reserve; } int main = Main; Current = -1; Pick(k, true); Main = last = main;
        }
        /// <summary>거치 기관총을 잡고 있다. 그동안 다른 무기로 바꾸거나 수류탄을 던지지 않는다</summary>
        public bool Fixed { get; private set; } int kept, keptMain;
        public void Mount(bool on)
        {
            if (on == Fixed) return; if (on) { kept = Current; keptMain = Main; Pick(Gun, true); Fixed = true; spec.bodyDamage = 68f; spec.hipSpread = .85f; spec.aimSpread = .32f; spec.recoilPitch = .12f; spec.recoilYaw = .15f; rig.weapon.endless = true; rig.weapon.Give(200, 0); return; }
            rig.weapon.endless = false; Fixed = false; rig.weapon.Give(roles[Gun].now, roles[Gun].left); Current = -1; Pick(kept, true); Main = last = keptMain;
        }
        void Launch(Vector3 eye, Vector3 dir) => Rocket.Launch(rig.weapon.muzzle.position, eye + dir * 4f, dir, 0, War.Me);

        void Update()
        {
            var key = Keyboard.current; Toss(); rig.weapon.switching = view.Switching || winding || Time.time - tossed < .5f;
            if (key != null && rig.CanAct && !rig.inputs.simulated && !Locked && !Fixed)
            {
                for (int i = 0; i < 3; i++) if (key[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame && i != Current) Pick(i);
                if (key.digit4Key.wasPressedThisFrame && Current != Bazooka) Pick(Bazooka); else if (rig.inputs.swapDown) Pick(Current == Bazooka ? Main : Bazooka);
            }
            if (rig.CanAct && !rig.inputs.simulated && !Locked && !Fixed && !Scoped && rig.inputs.nextDown) { Pick(Current == Bazooka ? Main : (Current + 1) % 3); }
            Scoped = Current == Sniper && rig.weapon.Aim01 > PlayerController.ScopeAt && rig.CanAct; Steady(Time.deltaTime);
        }

        /// 수류탄: 누르고 있는 동안 마우스로 방향과 높이를, 휠로 세기를 정하고, 떼면 던진다. 오른쪽 버튼을 누르면 그만둔다
        void Toss()
        {
            if ((rig.inputs.grenadeDown || !rig.inputs.simulated && Keyboard.current != null && Keyboard.current.digit5Key.wasPressedThisFrame) && rig.CanAct && !Locked && !Fixed && !Ride.On && Battle.I != null && !rig.weapon.switching && rig.weapon.Current == Weapon.State.Ready && !rig.phone.IsOpen && Time.time - tossed > 1f)
            {
                if (Grenades <= 0) Hud.Say("수류탄이 없다. 초록 표시가 있는 보급 상자에서 채운다."); else { winding = shown = true; aimed = rig.inputs.aim; heldAt = Time.time; force = 1f; SoundBank.Play2D(SoundId.MagazineOut, .55f); if (taught++ < 3) Hud.Hint("마우스로 방향과 높이   [휠] 세기   [G]를 떼면 던진다   [오른쪽 버튼] 그만두기", 7f); }
            }
            if (winding)
            {
                bool drop = rig.inputs.aim && !aimed || !rig.CanAct || Locked || Fixed || Ride.On || Battle.I == null || rig.phone.IsOpen; aimed = rig.inputs.aim; if (drop) { winding = false; arc?.Hide(); Hud.Hint(null); }
                else
                {
                    if (!rig.inputs.simulated && Mouse.current != null) { float w = Mouse.current.scroll.ReadValue().y; if (Mathf.Abs(w) > .01f) force = Mathf.Clamp(force + (w > 0f ? .08f : -.08f), .45f, 1.24f); }
                    var eye = rig.controller.cam.transform; Vector3 way = Quaternion.AngleAxis(-13f, eye.right) * eye.forward * (15.5f * force), from = eye.position + eye.right * .16f + eye.forward * .25f; float t = Time.time - heldAt; bool held = rig.inputs.grenadeHeld || !rig.inputs.simulated && Keyboard.current != null && Keyboard.current.digit5Key.isPressed;
                    if (t > .16f) { arc ??= Arc.Make(rig); arc.Show(from, way); }
                    if (!held && t > .18f) { winding = false; arc.Hide(); Hud.Hint(null); Grenades--; tossed = Time.time; Grenade.Toss(from, way, Battle.I.grenade); SoundBank.Play2D(SoundId.PhoneTap, .3f); Changed?.Invoke(); }
                }
            }
            // 처음으로 적이 던질 만한 거리에 들어오면 한 번 알려 준다
            if (shown || Time.time < look || Battle.I == null || !rig.CanAct || Ride.On) return; look = Time.time + 1f; Vector3 me = rig.transform.position; foreach (var m in Battle.I.Men) { if (m.alive == 0 || m.team == 0) continue; float x = m.pos.x - me.x, z = m.pos.y - me.z, d = x * x + z * z; if (d > 100f && d < 576f) { shown = true; Hud.Hint("[G]를 누른 채 겨누고, 떼면 수류탄을 던진다", 9f); break; } }
        }

        /// 조준경: 휠로 배율을 바꾸고, 숨 때문에 조금씩 흔들린다. Shift를 누르면 숨을 참는다
        void Steady(float dt)
        {
            var c = rig.controller; if (dt <= 0f) return; bool hold = Scoped && gasp <= 0f && rig.inputs.sprint; if (hold && !Holding) SoundBank.Play2D(SoundId.Heart, .35f); Holding = hold;
            if (Scoped && rig.inputs.zoomDown && !rig.inputs.simulated) { zoom = (Level + 1) % zooms.Length; rig.inputs.Steady(); SoundBank.Play2D(SoundId.PhoneTap, .25f); }
            if (Scoped && Mouse.current != null && !rig.inputs.simulated) { float w = Mouse.current.scroll.ReadValue().y; if (Mathf.Abs(w) > .01f) { zoom = Mathf.Clamp(Level + (w > 0 ? 1 : -1), 0, zooms.Length - 1); rig.inputs.Steady(); SoundBank.Play2D(SoundId.PhoneTap, .25f); } } if (Current == Sniper) c.aimFov = roles[Sniper].fov = zooms[Level];
            Breath = Mathf.Clamp01(Breath + (hold ? -dt / 5f : dt / 4f)); if (hold && Breath <= 0f) gasp = 2.2f; gasp -= dt; drift += dt;
            float wide = !Scoped ? 0f : (c.IsProne ? .035f : c.IsCrouching ? .10f : .19f) * (c.IsMoving ? 3f : 1f) * (hold ? .06f : gasp > 0f ? 1.7f : 1f); Vector2 want = new Vector2(Mathf.Sin(drift * .83f) + .45f * Mathf.Sin(drift * 2.1f + 1f), Mathf.Sin(drift * 1.27f + 2f) * .8f + .35f * Mathf.Sin(drift * 2.9f)) * wide;
            c.sway = Vector2.Lerp(c.sway, want, 1f - Mathf.Exp(-6f * dt));
            // 확대한 만큼 마우스도 느리게: 화면에서 같은 거리만큼 움직인다
            c.lookScale = Scoped ? Mathf.Tan(c.aimFov * .5f * Mathf.Deg2Rad) / Mathf.Tan(c.baseFov * .5f * Mathf.Deg2Rad) * 1.75f : 1f;
        }

        void LateUpdate()
        {
            if (hidden != Scoped) { hidden = Scoped; foreach (var r in parts) r.enabled = !hidden; }
            // 싸움터 밖으로는 나가지 못한다
            Vector3 p = rig.transform.position, q = new Vector3(Mathf.Clamp(p.x, -300f, 300f), p.y, Mathf.Clamp(p.z, -262f, 262f)); if (p != q) { q.y = Field.I.Height(q) + .05f; rig.controller.Teleport(q); }
        }
    }
}
