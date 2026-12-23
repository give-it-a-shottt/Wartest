using UnityEngine;

namespace WayHome
{
    /// <summary>이동, 앉기, 시점, 반동.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public PlayerRig rig;
        public Camera cam;
        public float walkSpeed = 3.6f, sprintSpeed = 5.8f, crouchSpeed = 1.9f, aimSpeed = 2.3f;
        public float standHeight = 1.8f, crouchHeight = 1.15f;
        public float baseFov = 72f, aimFov = 50f;

        public bool IsCrouching { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsMoving => PlanarSpeed > .4f;
        public float PlanarSpeed { get; private set; }
        public float CurrentHeight => body.height;

        CharacterController body;
        float pitch, yaw, vertical, stepDistance, recoverPitch, shake;
        Vector3 planar;
        Vector2 pendingRecoil;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
        }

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
        public void Shake(float strength) => shake = Mathf.Max(shake, strength);

        public void Teleport(Vector3 position)
        {
            body.enabled = false;
            transform.position = position;
            body.enabled = true;
            planar = Vector3.zero; vertical = 0;
        }

        public void AddRecoil(float up, float side) => pendingRecoil += new Vector2(side, up);

        void Update()
        {
            if (!rig.CanAct) { IsSprinting = false; PlanarSpeed = 0; return; }
            UpdateLook(rig.inputs);
            UpdateMove(rig.inputs);
        }

        void UpdateLook(PlayerInputs input)
        {
            float dt = Time.deltaTime;
            float scale = Mathf.Lerp(1f, .65f, rig.weapon.Aim01);
            yaw += input.look.x * scale;
            pitch -= input.look.y * scale;
            // 아래로 당긴 만큼은 자동 회복에서 뺀다
            if (input.look.y < 0) recoverPitch = Mathf.Max(0, recoverPitch + input.look.y * scale);

            Vector2 step = pendingRecoil * (1f - Mathf.Exp(-28f * dt));
            pendingRecoil -= step;
            yaw += step.x;
            pitch -= step.y;
            recoverPitch += step.y * .6f;

            float back = Mathf.Min(recoverPitch, recoverPitch * 5f * dt);
            recoverPitch -= back;
            pitch = Mathf.Clamp(pitch + back, -85f, 85f);
            shake = Mathf.MoveTowards(shake * Mathf.Exp(-1.6f * dt), 0f, .12f * dt);
            ApplyLook();
            cam.fieldOfView = Mathf.Lerp(baseFov, aimFov, Mathf.SmoothStep(0, 1, rig.weapon.Aim01));
        }

        void ApplyLook()
        {
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            float t = Time.time * 17f, s = shake * shake * 5f;
            cam.transform.localRotation = Quaternion.Euler(pitch + Wobble(t, 0f) * s, Wobble(t, 7f) * s * .7f, Wobble(t, 13f) * s * 1.3f);
        }

        static float Wobble(float t, float row) => (Mathf.PerlinNoise(t, row) - .5f) * 2f;

        void UpdateMove(PlayerInputs input)
        {
            float dt = Time.deltaTime;
            bool blockedAbove = Physics.SphereCast(transform.position + Vector3.up * (crouchHeight - body.radius), body.radius * .9f,
                Vector3.up, out _, standHeight - crouchHeight, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            IsCrouching = input.crouch || (body.height < standHeight - .05f && blockedAbove);

            float height = Mathf.MoveTowards(body.height, IsCrouching ? crouchHeight : standHeight, 3.6f * dt);
            body.height = height;
            body.center = Vector3.up * (height * .5f);
            cam.transform.localPosition = Vector3.up * (height - .14f);

            bool busy = rig.phone.IsOpen || rig.vitals.IsBandaging || rig.weapon.Current != Weapon.State.Ready;
            IsSprinting = input.sprint && input.move.y > .5f && !IsCrouching && !busy && !input.aim && !input.fire;
            float speed = IsCrouching ? crouchSpeed : IsSprinting ? sprintSpeed : input.aim && !busy ? aimSpeed : walkSpeed;
            if (rig.vitals.IsBandaging) speed *= .45f;
            else if (rig.phone.IsOpen) speed *= .75f;

            Vector3 wish = transform.TransformDirection(new Vector3(input.move.x, 0, input.move.y)) * speed;
            planar = Vector3.MoveTowards(planar, wish, (wish.sqrMagnitude > .01f ? 28f : 36f) * dt);
            vertical = body.isGrounded ? -2f : vertical - 19f * dt;

            Vector3 before = transform.position;
            body.Move((planar + Vector3.up * vertical) * dt);
            Vector3 moved = transform.position - before; moved.y = 0;
            PlanarSpeed = dt > 0 ? moved.magnitude / dt : 0;
            UpdateFootsteps(moved.magnitude);
        }

        void UpdateFootsteps(float distance)
        {
            if (!body.isGrounded) return;
            stepDistance += distance;
            if (stepDistance < (IsSprinting ? 2.1f : IsCrouching ? 1.2f : 1.65f)) return;
            stepDistance = 0;
            SoundBank.Play2D(SoundId.Footstep, IsSprinting ? .5f : IsCrouching ? .1f : .28f);
            Noise.Emit(transform.position, IsSprinting ? 13f : IsCrouching ? 1.5f : 6f);
        }
    }
}
