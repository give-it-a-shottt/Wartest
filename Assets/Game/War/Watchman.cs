using UnityEngine;

namespace WayHome.War
{
    /// <summary>시장 골목을 내려다보는 저격수. 보이면 조준경이 반짝이고, 그 사이에 숨지 않으면 쏜다. 쓰러뜨릴 수도, 숨어 지나갈 수도 있다.</summary>
    [RequireComponent(typeof(Health))]
    public class Watchman : MonoBehaviour
    {
        public PlayerRig rig; public FigureAnimator figure; public Transform eyes, muzzle; public float range = 78f, cone = 74f, damage = 58f, hold = 1.75f;
        /// <summary>겨누는 정도. 1이 되면 쏜다</summary>
        public float Aim { get; private set; } public bool Dead { get; private set; } public int Shots { get; private set; }
        Health health; ParticleSystem glint; Quaternion home; float next, sparkle, warned = -99f;

        void Awake() { health = GetComponent<Health>(); health.Init(60f); health.Died += Fall; health.Damaged += _ => { figure.Flinch(); Aim = 0f; next = Time.time + 2.5f; }; home = transform.rotation; }
        void Start() { glint = Marksmen.Glint(transform); }

        public bool Sees()
        {
            if (rig.health.IsDead || !rig.CanAct) return false; Vector3 to = rig.EyePosition - eyes.position; if (to.magnitude > range || Vector3.Angle(home * Vector3.forward, new Vector3(to.x, 0, to.z)) > cone * .5f) return false;
            return !Physics.Linecast(eyes.position, rig.EyePosition, Layers.WorldMask, QueryTriggerInteraction.Ignore) || !Physics.Linecast(eyes.position, rig.ChestPosition, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void Update()
        {
            if (Dead || !GameSession.IsPlaying || Cinema.Playing) return; float dt = Time.deltaTime; bool sees = Time.time > next && Sees(); figure.aiming = true;
            Aim = sees ? Aim + dt / (hold * (rig.controller.IsCrouching ? 1.35f : 1f)) : Mathf.MoveTowards(Aim, 0f, dt * 1.6f);
            Vector3 d = rig.ChestPosition - eyes.position; Quaternion want = Aim > .02f ? Quaternion.LookRotation(new Vector3(d.x, 0, d.z)) : home * Quaternion.Euler(0, Mathf.Sin(Time.time * .33f) * 9f, 0); transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 70f * dt); figure.aimPitch = Mathf.MoveTowards(figure.aimPitch, Aim > .02f ? -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg : 6f, 40f * dt);
            if (Aim > .06f && Time.time > sparkle) { sparkle = Time.time + Mathf.Lerp(.42f, .10f, Aim); Vector3 to = (rig.EyePosition - eyes.position).normalized; glint.Emit(new ParticleSystem.EmitParams { position = eyes.position + to * .45f, startSize = Mathf.Lerp(.7f, 1.7f, Aim), startLifetime = .16f, velocity = Vector3.zero }, 1); if (Time.time - warned > 20f) { warned = Time.time; Hud.Say("지붕 위에서 뭔가 반짝였다. 저격수다. 숨어야 한다."); SoundBank.Play2D(SoundId.Heart, .8f); } }
            if (Aim < 1f) return; Aim = 0f; next = Time.time + 3.2f; Shots++; Vector3 aim = (rig.ChestPosition - muzzle.position).normalized; bool clear = !Physics.Linecast(muzzle.position, rig.ChestPosition, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore); Vector3 end = clear ? rig.ChestPosition : wall.point;
            if (clear) rig.health.Apply(new DamageInfo { amount = damage, point = end, direction = aim, sourcePosition = transform.position }); else { Fx.Impact(wall.point, wall.normal); SoundBank.PlayAt(SoundId.Impact, wall.point, .7f); } figure.Recoil(); Fx.MuzzleFlash(muzzle.position, aim); Fx.Tracer(muzzle.position, end); SoundBank.PlayAt(SoundId.SniperShot, muzzle.position, 1f);
        }

        void Fall(DamageInfo info) { Dead = true; Aim = 0f; foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; figure.Die(info.direction); Telemetry.Kill(); }
    }
}
