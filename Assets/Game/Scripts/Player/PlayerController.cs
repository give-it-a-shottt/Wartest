using UnityEngine;

namespace WayHome
{
    /// <summary>이동, 앉기, 눕기, 넘기, 시점, 반동.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public PlayerRig rig;
        public Camera cam;
        public float walkSpeed = 3.6f, sprintSpeed = 5.8f, crouchSpeed = 1.9f, aimSpeed = 2.3f;
        public float standHeight = 1.8f, crouchHeight = 1.15f, proneHeight = .66f, proneSpeed = 1.05f;
        [Tooltip("이보다 가파른 비탈은 오르지 못한다")] public float steepest = 68f;
        public float baseFov = 72f, aimFov = 50f;

        public bool IsCrouching { get; private set; }
        public bool IsProne { get; private set; }
        /// <summary>장애물을 넘는 중.</summary>
        public bool IsVaulting => vault > 0f;
        public bool IsSprinting { get; private set; }
        public bool IsMoving => PlanarSpeed > .4f;
        public float PlanarSpeed { get; private set; }
        public float CurrentHeight => body.height;
        /// <summary>반동으로 들린 조준이 저절로 돌아오는 정도 (0~1)</summary>
        [System.NonSerialized] public float recoilReturn = .6f;
        /// <summary>조준경의 흔들림 (도). 총알도 이 방향으로 나간다.</summary>
        [System.NonSerialized] public Vector2 sway;
        [System.NonSerialized] public float lookScale = 1f;
        [System.NonSerialized] public bool scope; public const float ScopeAt = .80f;

        CharacterController body;
        float pitch, yaw, vertical, stepDistance, recoverPitch, shake;
        Vector3 planar, vaultFrom, vaultTo; float vault, vaultTime; bool low, lying;
        Vector2 pendingRecoil;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            if (!rig.inputs.simulated) baseFov = Options.Fov;
            yaw = transform.eulerAngles.y; body.slopeLimit = steepest; body.stepOffset = .45f;
        }

        /// <summary>자세를 바로 정한다. 자동 시험과 이야기가 쓴다.</summary>
        public void Stance(bool crouch, bool prone) { low = crouch; lying = prone; }

        public void LookAt(Vector3 point)
        {
            var angles = Quaternion.LookRotation(point - cam.transform.position).eulerAngles;
            yaw = angles.y;
            pitch = Mathf.DeltaAngle(0, angles.x);
            recoverPitch = 0; pendingRecoil = Vector2.zero;
            ApplyLook();
        }

        public void Teleport(Vector3 position, float newYaw) { Teleport(position); yaw = newYaw; pitch = 0f; ApplyLook(); }

        /// <summary>폭발의 흔들림. 1이면 바로 옆에서 터진 정도다.</summary>
        public void Shake(float strength) => shake = Mathf.Max(shake, strength * Options.Shake);

        public void Teleport(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            planar = Vector3.zero; vertical = 0; vault = 0;
        }

        public void AddRecoil(float up, float side) => pendingRecoil += new Vector2(side, up);

        void Update()
        {
            if (!rig.CanAct) { IsSprinting = false; PlanarSpeed = 0; return; }
            UpdateLook(rig.inputs);
            UpdateMove(rig.inputs);
        }

        /// <summary>한자리에 서서 앞쪽만 돌아본다 (거치 기관총)</summary>
        public void Root(float middle, float swing) { rooted = true; rootYaw = middle; rootSwing = swing; }
        public void Free() => rooted = false;
        bool rooted; float rootYaw, rootSwing;

        void UpdateLook(PlayerInputs input)
        {
            float dt = Time.deltaTime;
            float scale = Mathf.Lerp(1f, .65f, rig.weapon.Aim01) * lookScale;
            yaw += input.look.x * scale;
            pitch -= input.look.y * scale;
            // 아래로 당긴 만큼은 자동 회복에서 뺀다
            if (input.look.y < 0) recoverPitch = Mathf.Max(0, recoverPitch + input.look.y * scale);

            Vector2 step = pendingRecoil * (1f - Mathf.Exp(-28f * dt));
            pendingRecoil -= step;
            yaw += step.x;
            pitch -= step.y;
            recoverPitch += step.y * recoilReturn;

            float back = Mathf.Min(recoverPitch, recoverPitch * 5f * dt);
            recoverPitch -= back;
            pitch = Mathf.Clamp(pitch + back, -85f, 85f);
            shake = Mathf.MoveTowards(shake * Mathf.Exp(-1.6f * dt), 0f, .12f * dt);
            if (rooted) { yaw = rootYaw + Mathf.Clamp(Mathf.DeltaAngle(rootYaw, yaw), -rootSwing, rootSwing); pitch = Mathf.Clamp(pitch, -28f, 24f); }
            ApplyLook();
            // 조준경: 눈이 렌즈에 닿는 순간에 확대한다
            cam.fieldOfView = scope ? rig.weapon.Aim01 > ScopeAt ? aimFov : Mathf.Lerp(baseFov, 56f, rig.weapon.Aim01 / ScopeAt) : Mathf.Lerp(baseFov, aimFov, Mathf.SmoothStep(0, 1, rig.weapon.Aim01));
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            float t = Time.time * 17f, s = shake * shake * 5f;
            cam.transform.localRotation = Quaternion.Euler(pitch + sway.y + Wobble(t, 0f) * s, sway.x + Wobble(t, 7f) * s * .7f, Wobble(t, 13f) * s * 1.3f - lean.x * 13f);
        }

        static float Wobble(float t, float row) => (Mathf.PerlinNoise(t, row) - .5f) * 2f;

        void UpdateMove(PlayerInputs input)
        {
            float dt = Time.deltaTime;
            if (vault > 0f) { Vault(dt); return; }
            bool busy = rig.phone.IsOpen || rig.vitals.IsBandaging || rig.weapon.Current != Weapon.State.Ready;
            bool loaded = burden < 1f; if (loaded) lying = false;
            // 자세: Ctrl은 누르는 동안 앉기, C는 앉기 켜고 끄기, Z는 눕기, Space는 일어서기와 넘기
            if (rooted) { lying = false; if (input.crouchDown) low = !low; }
            else if (input.proneDown && !loaded) { lying = !lying; low = false; } else if (input.crouchDown) { low = lying || !low; lying = false; }
            if (input.jumpDown && !loaded && !rooted) { if (lying) { lying = false; low = false; } else if (low) low = false; else if (body.isGrounded && !input.crouch) { if (!TryVault()) vertical = 4.7f; else return; } }
            if (input.sprint && input.move.y > .5f && low && !busy && !input.aim && !input.fire) low = false;
            bool Room(float to) => !Physics.SphereCast(transform.position + Vector3.up * (body.radius + .02f), body.radius * .9f, Vector3.up, out _, to - body.radius * 2f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            IsProne = lying || body.height < crouchHeight - .05f && !Room(crouchHeight); IsCrouching = !IsProne && (low || input.crouch || body.height < standHeight - .05f && !Room(standHeight));

            float want = IsProne ? proneHeight : IsCrouching ? crouchHeight : standHeight, height = Mathf.MoveTowards(body.height, want, (Mathf.Min(want, body.height) < crouchHeight - .05f ? 2.1f : 3.6f) * dt);
            body.height = height;
            body.center = Vector3.up * (height * .5f);
            Peek(input, dt, height - Mathf.Lerp(.24f, .14f, Mathf.InverseLerp(proneHeight, crouchHeight, height)));

            IsSprinting = input.sprint && input.move.y > .5f && !IsCrouching && !IsProne && !busy && !loaded && !input.aim && !input.fire;
            float speed = IsProne ? proneSpeed : IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : input.aim && !busy ? aimSpeed : walkSpeed;
            if (rooted) { speed = 0f; IsSprinting = false; } speed *= burden; if (rig.vitals.IsBandaging) speed *= .45f;
            else if (rig.phone.IsOpen) speed *= .75f;

            Vector3 wish = transform.TransformDirection(new Vector3(input.move.x, 0, input.move.y)) * speed;
            planar = Vector3.MoveTowards(planar, wish, (!body.isGrounded ? 7f : wish.sqrMagnitude > .01f ? 28f : 36f) * dt);
            // 내리막에서 발이 뜨지 않게, 빠를수록 땅에 세게 붙인다
            vertical = body.isGrounded && vertical <= 0f ? -2f - planar.magnitude * 1.5f : vertical < -2f && lastGrounded ? 0f : vertical - 19f * dt; lastGrounded = body.isGrounded;

            Vector3 before = transform.position;
            body.Move((planar + Vector3.up * vertical) * dt);
            Vector3 moved = transform.position - before; moved.y = 0;
            PlanarSpeed = dt > 0 ? moved.magnitude / dt : 0;
            UpdateFootsteps(moved.magnitude);
        }
        bool lastGrounded;

        // ---------------------------------------------------------------- 내다보기
        /// <summary>엄폐물 옆에서 겨누면 몸을 기울인 정도 (옆, 위. 미터)</summary>
        public Vector2 Lean => lean; Vector2 lean, leanTo; float nextPeek;
        static readonly Vector2[] sides = { new Vector2(.28f, 0), new Vector2(-.28f, 0), new Vector2(.55f, 0), new Vector2(-.55f, 0) }, overs = { new Vector2(0, .20f), new Vector2(0, .42f) };
        /// 겨눈 쪽이 코앞에서 막혀 있으면, 트인 쪽으로 머리와 총을 내민다. 옆이 먼저고, 앉거나 엎드렸을 때는 위로도 내다본다
        void Peek(PlayerInputs input, float dt, float eye)
        {
            bool may = input.aim && Options.Peek && !rooted && burden >= 1f && body.isGrounded && PlanarSpeed < 3f && !rig.phone.IsOpen; if (!may) leanTo = Vector2.zero;
            else if (Time.time > nextPeek)
            {
                nextPeek = Time.time + .06f; Vector3 head = transform.position + Vector3.up * eye, way = cam.transform.forward; bool out_ = leanTo != Vector2.zero;
                if (!Shut(head, way, out_ ? .13f : .04f, 1.6f)) leanTo = Vector2.zero;
                else
                {
                    Vector2 best = Vector2.zero; float least = 9f; void Try(Vector2 v) { float cost = v.magnitude + (v.y > 0f ? .06f : 0f) - (v == leanTo ? .2f : 0f); if (cost >= least) return; Vector3 to = transform.right * v.x + Vector3.up * v.y; if (Physics.SphereCast(head, .13f, to.normalized, out _, to.magnitude + .04f, Layers.WorldMask, QueryTriggerInteraction.Ignore) || Shut(head + to, way, .05f, 3.2f)) return; least = cost; best = v; }
                    foreach (var v in sides) if (!IsProne || Mathf.Abs(v.x) < .3f) Try(v); if (IsCrouching || IsProne) foreach (var v in overs) Try(v); leanTo = best;
                }
            }
            lean = Vector2.MoveTowards(lean, Vector2.Lerp(lean, leanTo, 1f - Mathf.Exp(-13f * dt)), 2.6f * dt); if ((lean - leanTo).sqrMagnitude < .00001f) lean = leanTo; cam.transform.localPosition = new Vector3(lean.x, eye + lean.y, 0f);
        }
        static bool Shut(Vector3 from, Vector3 way, float thick, float far) => Physics.SphereCast(from, thick, way, out _, far, Layers.ShotMask, QueryTriggerInteraction.Ignore);
        /// <summary>사람을 끌거나 무거운 것을 들고 있을 때의 빠르기 배율. 1보다 작으면 뛰거나 눕거나 쏠 수 없다.</summary>
        [System.NonSerialized] public float burden = 1f;

        /// 앞을 막은 낮은 담, 모래주머니, 무너진 벽을 짚고 넘는다 (0.4 m ~ 1.45 m)
        bool TryVault()
        {
            Vector3 feet = transform.position, ahead = transform.forward; const QueryTriggerInteraction No = QueryTriggerInteraction.Ignore; int world = Layers.WorldMask;
            if (!Physics.SphereCast(feet + Vector3.up * .62f - ahead * .1f, .16f, ahead, out var wall, 1.05f, world, No) && !Physics.SphereCast(feet + Vector3.up * 1.05f - ahead * .1f, .16f, ahead, out wall, 1.05f, world, No)) return false;
            float reach = Vector3.Dot(wall.point - feet, ahead) + .34f; Vector3 over = feet + ahead * reach + Vector3.up * 2.05f; if (Physics.CheckSphere(over, .2f, world, No) || !Physics.SphereCast(over, .2f, Vector3.down, out var top, 1.75f, world, No)) return false;
            float rise = top.point.y - feet.y; if (rise < .40f || rise > 1.45f) return false; Vector3 to = new Vector3(over.x, top.point.y + .06f, over.z);
            if (Physics.CheckCapsule(to + Vector3.up * (body.radius + .05f), to + Vector3.up * (crouchHeight - body.radius), body.radius * .85f, world, No)) return false;
            vaultFrom = feet; vaultTo = to; vaultTime = .30f + rise * .28f; vault = vaultTime; IsSprinting = false; SoundBank.Step(.5f); return true;
        }

        void Vault(float dt)
        {
            vault = Mathf.Max(0f, vault - dt); float t = 1f - vault / vaultTime, up = Mathf.SmoothStep(0, 1, t / .72f), on = Mathf.SmoothStep(0, 1, (t - .30f) / .70f); Vector3 p = Vector3.Lerp(vaultFrom, vaultTo, on); p.y = Mathf.Lerp(vaultFrom.y, vaultTo.y, up);
            body.enabled = false; transform.position = p; body.enabled = true; PlanarSpeed = 0; float dip = Mathf.Sin(t * Mathf.PI); cam.transform.localPosition = Vector3.up * (body.height - .14f - .26f * dip); if (vault <= 0f) { planar = transform.forward * 2.2f; vertical = -1f; SoundBank.Step(.45f); }
        }

        void UpdateFootsteps(float distance)
        {
            if (!body.isGrounded) return;
            stepDistance += distance;
            if (stepDistance < (IsSprinting ? 2.1f : IsProne ? .7f : IsCrouching ? 1.2f : 1.65f)) return;
            stepDistance = 0;
            SoundBank.Step(IsSprinting ? .5f : IsProne ? .07f : IsCrouching ? .1f : .28f);
            Noise.Emit(transform.position, IsSprinting ? 13f : IsProne ? 1f : IsCrouching ? 1.5f : 6f);
        }
    }
}
