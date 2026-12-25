using System;
using UnityEngine;

namespace WayHome
{
    /// <summary>플레이어 소총. 화면 정보를 끄면(F2) 남은 탄약은 탄창 확인으로만 알 수 있다.</summary>
    public class Weapon : MonoBehaviour
    {
        public enum State { Ready, Reloading, Checking, Striking }

        public GameBalance balance;
        public PlayerRig rig;
        public Transform muzzle;

        public State Current { get; private set; }
        public int RoundsInMagazine { get; private set; }
        public int Reserve { get; private set; }
        public int TotalRounds => RoundsInMagazine + Reserve;
        public float StateProgress => stateLength <= 0f ? 0f : Mathf.Clamp01((Time.time - stateStart) / stateLength);
        public float Aim01 { get; private set; }
        public WeaponSpec Spec => balance.oldRifle;

        /// <summary>총을 가지고 있는가. 미션 1은 맨손으로 시작한다.</summary>
        public bool Armed { get; private set; } = true;

        /// <summary>총이 없거나, 휴대폰, 붕대, 달리기 때문에 총을 내린 상태.</summary>
        /// <summary>한 번 당길 때마다 한 발만 나간다.</summary>
        [NonSerialized] public bool semi;
        /// <summary>총알 대신 로켓을 쏘는 무기: 눈의 자리와 겨눈 방향을 넘겨받아 대신 처리한다.</summary>
        [NonSerialized] public Action<Vector3, Vector3> launch;
        [NonSerialized] public SoundId shotSound = SoundId.PlayerShot;
        /// <summary>무기를 바꾸는 중.</summary>
        [NonSerialized] public bool switching;

        /// <summary>탄이 줄지 않는다 (거치 기관총), 잠깐 쏠 수 없다</summary>
        [System.NonSerialized] public bool endless, jam; [System.NonSerialized] public float heat;
        public bool Lowered => !Armed || switching || jam || rig.controller.IsVaulting || rig.phone.IsOpen || rig.vitals.IsBandaging || rig.controller.IsSprinting || rig.controller.burden < 1f;

        public delegate bool CrowdRay(Vector3 from, Vector3 direction, float reach, float damage, out Vector3 point, out bool head);
        /// <summary>군중 전투가 있을 때 총알이 누구를 맞혔는지 묻는다.</summary>
        public static CrowdRay Crowd;

        public event Action Fired;
        public event Action<bool> HitEnemy;   // true = 머리
        public event Action<string> MagazineChecked;

        float nextShot, stateStart, stateLength, reloadHeldSince = -1f;
        bool magazineSwapped;

        void Awake() => RoundsInMagazine = Spec.magazineSize;

        /// <summary>총을 손에 든다. 탄약은 정해 준 만큼만 있다.</summary>
        public void Give(int magazine, int reserve) { Armed = true; Current = State.Ready; RoundsInMagazine = magazine; Reserve = reserve; }
        /// <summary>맨손이 된다.</summary>
        public void TakeAway() { Armed = false; Current = State.Ready; RoundsInMagazine = Reserve = 0; Aim01 = 0f; }

        void Update()
        {
            if (!rig.CanAct || !Armed) { reloadHeldSince = -1f; return; }
            var input = rig.inputs;

            if (input.strikeDown) TryStrike(); UpdateState();
            bool aiming = input.aim && !Lowered && Current == State.Ready;
            Aim01 = Mathf.MoveTowards(Aim01, aiming ? 1f : 0f, Time.deltaTime / 0.16f);
            HandleReloadKey(input);

            if (Lowered || Current != State.Ready) return;
            if (RoundsInMagazine == 0)
            {
                if (input.fireDown) SoundBank.Play2D(SoundId.DryFire, .7f);
                return;
            }
            if ((semi && !input.simulated ? input.fireDown : input.fire) && Time.time >= nextShot) Fire();
        }

        // R을 짧게 누르면 재장전, 길게 누르면 탄창 확인
        void HandleReloadKey(PlayerInputs input)
        {
            if (Current != State.Ready || Lowered) { reloadHeldSince = -1f; return; }
            if (input.reload)
            {
                if (reloadHeldSince < 0f) reloadHeldSince = Time.time;
                else if (reloadHeldSince > 0f && Time.time - reloadHeldSince >= 0.35f) { reloadHeldSince = -1f; TryCheckMagazine(); }
            }
            else if (reloadHeldSince >= 0f) { reloadHeldSince = -1f; TryReload(); }
        }

        void UpdateState()
        {
            if (Current == State.Ready) return;
            if (Current == State.Reloading && !magazineSwapped && StateProgress >= 0.7f)
            {
                magazineSwapped = true;
                int moved = Mathf.Min(Spec.magazineSize - RoundsInMagazine, Reserve);
                RoundsInMagazine += moved;
                Reserve -= moved;
                SoundBank.Play2D(SoundId.MagazineIn, .8f);
            }
            if (Current == State.Striking && !blown && StateProgress >= .36f) { blown = true; Strike(); }
            if (StateProgress >= 1f)
            {
                if (Current == State.Checking) MagazineChecked?.Invoke(DescribeAmmo());
                Current = State.Ready;
            }
        }

        public bool TryReload()
        {
            if (!Armed || Current != State.Ready || Reserve <= 0 || RoundsInMagazine >= Spec.magazineSize) return false;
            Begin(State.Reloading, Spec.reloadSeconds);
            magazineSwapped = false;
            SoundBank.Play2D(SoundId.MagazineOut, .8f);
            return true;
        }

        // ---------------------------------------------------------------- 개머리판
        /// <summary>군중 전투에서 바로 앞의 적을 친다: 눈의 자리, 보는 방향, 닿는 거리</summary>
        public static Func<Vector3, Vector3, float, bool> Blow; const float BlowReach = 2.3f; bool blown;
        /// <summary>개머리판으로 친다. 재장전하다가도 칠 수 있다. 그러면 재장전은 처음부터 다시 한다</summary>
        public bool TryStrike()
        {
            if (!Armed || Current == State.Striking || switching || endless || rig.controller.IsVaulting || rig.phone.IsOpen || rig.vitals.IsBandaging || rig.controller.burden < 1f || !rig.CanAct) return false;
            Begin(State.Striking, .66f); blown = false; reloadHeldSince = -1f; SoundBank.Play2D(SoundId.Footstep, 1f); return true;
        }
        void Strike()
        {
            Transform cam = rig.controller.cam.transform; Vector3 from = cam.position, way = cam.forward; bool hit = false; rig.controller.Shake(.16f);
            foreach (var c in Physics.OverlapSphere(from + way * (BlowReach * .5f), BlowReach * .5f, 1 << Layers.Enemy, QueryTriggerInteraction.Collide))
            {
                var zone = c.GetComponent<HitZone>(); if (zone == null || zone.owner.IsDead) continue; Vector3 p = c.bounds.center; if (Vector3.Dot((p - from).normalized, way) < .5f || Physics.Linecast(from, p, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; zone.owner.Apply(new DamageInfo { amount = 150f, point = p, direction = way, sourcePosition = from }); hit = true; break;
            }
            if (!hit && Blow != null) hit = Blow(from, way, BlowReach); if (hit) { SoundBank.Play2D(SoundId.HitBody, 1f); rig.controller.Shake(.30f); HitEnemy?.Invoke(false); }
            else if (Physics.Raycast(from, way, out var wall, 1.5f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) SoundBank.PlayAt(SoundId.Impact, wall.point, .5f); Noise.Emit(from, 6f);
        }

        public bool TryCheckMagazine()
        {
            if (!Armed || Current != State.Ready) return false;
            Begin(State.Checking, Spec.checkSeconds);
            SoundBank.Play2D(SoundId.MagazineOut, .5f);
            return true;
        }

        void Begin(State state, float seconds) { Current = state; stateStart = Time.time; stateLength = seconds; }

        public bool Fire()
        {
            if (!Armed || Current != State.Ready || RoundsInMagazine <= 0) return false;
            nextShot = Time.time + 60f / Spec.roundsPerMinute;
            if (!endless) RoundsInMagazine--;

            var cam = rig.controller.cam.transform;
            float spread = Mathf.Lerp(Spec.hipSpread, Spec.aimSpread, Aim01);
            if (rig.controller.IsMoving) spread *= 1.4f; if (rig.controller.IsProne) spread *= .5f; else if (rig.controller.IsCrouching) spread *= .8f;
            Vector2 offset = UnityEngine.Random.insideUnitCircle * spread;
            Vector3 direction = Quaternion.AngleAxis(offset.x, cam.up) * Quaternion.AngleAxis(offset.y, cam.right) * cam.forward;

            Vector3 end = cam.position + direction * Spec.range;
            bool hitEnemy = false, head = false;
            if (launch != null) launch(cam.position, direction);
            else if (Physics.Raycast(cam.position, direction, out var hit, Spec.range, Layers.PlayerShotMask, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var zone = hit.collider.GetComponent<HitZone>();
                if (zone != null && !zone.owner.IsDead)
                {
                    hitEnemy = true;
                    head = zone.isHead;
                    zone.owner.Apply(new DamageInfo
                    {
                        amount = Spec.bodyDamage * (head ? Spec.headMultiplier : 1f), headshot = head,
                        point = hit.point, direction = direction, sourcePosition = cam.position
                    });
                    Fx.Blood(hit.point, hit.normal);
                    SoundBank.Play2D(head ? SoundId.HitHead : SoundId.HitBody, .55f);
                }
                else
                {
                    Fx.Impact(hit.point, hit.normal);
                    SoundBank.PlayAt(SoundId.Impact, hit.point, .6f);
                    hit.collider.GetComponentInParent<RangeTarget>()?.Hit(); hit.collider.GetComponentInParent<IShot>()?.Shot(direction);
                    Noise.Emit(hit.point, 6f);
                }
            }

            if (launch == null && !hitEnemy && Crowd != null && Crowd(cam.position, direction, Vector3.Distance(cam.position, end), Spec.bodyDamage, out var struck, out head)) { hitEnemy = true; end = struck; Fx.Blood(struck, -direction); SoundBank.Play2D(head ? SoundId.HitHead : SoundId.HitBody, .55f); }

            Fx.MuzzleFlash(muzzle.position, muzzle.forward);
            if (launch == null) Fx.Tracer(muzzle.position, end);
            if (launch == null) Fx.Shell(cam.position + cam.right * .16f - cam.up * .1f + cam.forward * .3f, cam.right);
            SoundBank.Play2D(shotSound, .9f);
            Noise.Emit(rig.transform.position, 45f);

            float steady = Mathf.Lerp(1f, .72f, Aim01) * (rig.controller.IsProne ? .45f : rig.controller.IsCrouching ? .75f : 1f);
            rig.controller.AddRecoil(Spec.recoilPitch * steady, UnityEngine.Random.Range(-1f, 1f) * Spec.recoilYaw * steady);

            if (launch == null) Telemetry.Shot(hitEnemy, head);
            Fired?.Invoke();
            if (hitEnemy) HitEnemy?.Invoke(head);
            return true;
        }

        /// <returns>실제로 주운 양</returns>
        public int AddRounds(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, Mathf.Max(0, balance.maxCarriedRounds - TotalRounds));
            Reserve += taken;
            return taken;
        }

        public string DescribeAmmo()
        {
            float ratio = RoundsInMagazine / (float)Spec.magazineSize;
            string mag = RoundsInMagazine == 0 ? "비었다"
                : RoundsInMagazine <= 5 ? "몇 발 안 남았다"
                : ratio < .35f ? "얼마 없다"
                : ratio < .65f ? "절반쯤 남았다"
                : ratio < .95f ? "꽤 남았다" : "가득 찼다";
            string reserve = Reserve == 0 ? "여분은 없다"
                : Reserve < 10 ? "여분은 한 줌뿐이다"
                : Reserve < Spec.magazineSize ? "여분은 한 탄창이 안 된다"
                : $"여분은 {Reserve / Spec.magazineSize}탄창쯤 된다";
            return $"탄창이 {mag}. {reserve}.";
        }
    }
}
