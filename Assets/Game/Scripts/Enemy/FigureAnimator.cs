using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 병사의 걷기, 앉기, 겨눔, 쓰러짐. 애니메이션 파일 없이 뼈를 직접 움직인다.
    /// 발은 땅에, 두 손은 총에 붙어 있도록 팔다리는 역운동학(IK)으로 계산한다.
    /// </summary>
    public class FigureAnimator : MonoBehaviour
    {
        [System.Serializable] public class Limb { public Transform upper, lower, end; }

        public Transform hips, spine, torso, neck, head, gun;
        public Limb armR, armL, legR, legL;
        public Ragdoll ragdoll;
        [Tooltip("총이 없는 사람. 팔을 늘어뜨리고 걸을 때 흔든다.")] public bool unarmed;
        [HideInInspector] public float crouch;
        [HideInInspector] public float speed;
        [HideInInspector] public float aimPitch;
        /// <summary>총을 어깨에 대고 겨누는가. 아니면 총구를 내린다.</summary>
        [HideInInspector] public bool aiming;
        /// <summary>두리번거리는 정도.</summary>
        [HideInInspector] public float lookAround;
        /// <summary>눈길을 주는 곳. 비우면 앞을 본다.</summary>
        [HideInInspector] public Transform gaze;
        /// <summary>얼굴이 향한 쪽.</summary>
        public Vector3 Facing => head.rotation * Quaternion.Inverse(jHead.rest) * Vector3.forward;

        class Joint
        {
            public Transform bone; public Vector3 restPosition; public Quaternion rest;
            public Joint(Transform b, Transform figure) { bone = b; restPosition = figure.InverseTransformPoint(b.position); rest = Quaternion.Inverse(figure.rotation) * b.rotation; }
        }
        class Chain
        {
            public Joint a, b, c; public float lengthA, lengthB; public Quaternion undoA, undoB; public Vector3 pole, restLower;
            public Chain(Limb l, Transform figure, Vector3 fallbackPole)
            {
                a = new Joint(l.upper, figure); b = new Joint(l.lower, figure); c = new Joint(l.end, figure);
                Vector3 ab = b.restPosition - a.restPosition, bc = c.restPosition - b.restPosition, ac = (c.restPosition - a.restPosition).normalized;
                lengthA = ab.magnitude; lengthB = bc.magnitude; restLower = bc.normalized;
                pole = Vector3.ProjectOnPlane(ab, ac);
                if (pole.magnitude < .03f) pole = fallbackPole;
                pole.Normalize();
                undoA = Quaternion.Inverse(Quaternion.LookRotation(ab, pole)) * a.rest;
                undoB = Quaternion.Inverse(Quaternion.LookRotation(bc, pole)) * b.rest;
            }
        }

        // 총을 겨눌 때 개머리판이 닿는 어깨 안쪽 (기본 자세 기준)
        static readonly Vector3 Shoulder = new Vector3(.105f, 1.43f, .06f);
        static readonly Vector3 ElbowR = new Vector3(.75f, -1f, -.15f), ElbowL = new Vector3(-.55f, -1f, .05f);

        Joint jHips, jSpine, jTorso, jNeck, jHead, jGun;
        Chain cArmR, cArmL, cLegR, cLegL;
        Quaternion gripR, gripL; Vector3 handR, handL;
        float phase, crouchNow, aimNow, walk, turn, flinch, recoil, seed, moveYaw;
        Vector3 lastPosition; float lastYaw;
        Vector2 flinchDirection, eyes; float attention;     // 고개를 돌린 각도(좌우, 위아래)와 눈길을 준 정도
        bool dead;

        public void Flinch() { flinch = 1f; flinchDirection = Random.insideUnitCircle; }
        public void Recoil() => recoil = 1f;

        void Awake()
        {
            var t = transform;
            jHips = new Joint(hips, t); jSpine = new Joint(spine, t); jTorso = new Joint(torso, t); jNeck = new Joint(neck, t); jHead = new Joint(head, t);
            cArmR = new Chain(armR, t, ElbowR); cArmL = new Chain(armL, t, ElbowL); cLegR = new Chain(legR, t, Vector3.forward); cLegL = new Chain(legL, t, Vector3.forward);
            if (!unarmed)
            {
                jGun = new Joint(gun, t);
                Quaternion g = Quaternion.Inverse(jGun.rest);
                handR = g * (cArmR.c.restPosition - jGun.restPosition); handL = g * (cArmL.c.restPosition - jGun.restPosition);
                gripR = g * cArmR.c.rest; gripL = g * cArmL.c.rest;
            }
            seed = Random.value * 100f; phase = Random.value;
            lastPosition = t.position; lastYaw = t.eulerAngles.y;
        }

        public void Die(Vector3 shotDirection)
        {
            dead = true;
            Vector3 velocity = Time.deltaTime > 0 ? transform.forward * Mathf.Min(speed, 4f) : Vector3.zero;
            ragdoll.Collapse(shotDirection, velocity);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dead || dt <= 0f) return;
            var t = transform;

            // 몸이 향한 쪽과 실제 움직이는 쪽이 다르면(옆걸음, 뒷걸음) 발은 움직이는 쪽을 따른다
            Vector3 moved = Quaternion.Inverse(t.rotation) * (t.position - lastPosition); moved.y = 0;
            if (moved.magnitude > .15f * dt) moveYaw = Mathf.MoveTowardsAngle(moveYaw, Mathf.Atan2(moved.x, moved.z) * Mathf.Rad2Deg, 540f * dt);
            float yawRate = Mathf.Abs(Mathf.DeltaAngle(lastYaw, t.eulerAngles.y)) / dt;
            lastPosition = t.position; lastYaw = t.eulerAngles.y;

            crouchNow = Mathf.MoveTowards(crouchNow, crouch, dt / .32f);
            aimNow = Mathf.MoveTowards(aimNow, aiming ? 1f : 0f, dt / .28f);
            walk = Mathf.MoveTowards(walk, Mathf.Clamp01(speed / .8f), dt / .18f);
            turn = Mathf.MoveTowards(turn, speed < .3f ? Mathf.Clamp01(yawRate / 90f) : 0f, dt / .2f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt / .35f); recoil = Mathf.MoveTowards(recoil, 0f, dt / .09f);

            Vector2 seen = eyes; bool sees = gaze != null && Toward(gaze.position, out seen);
            eyes = attention > 0f ? Vector2.Lerp(eyes, seen, 1f - Mathf.Exp(-9f * dt)) : seen;
            attention = Mathf.MoveTowards(attention, sees ? 1f : 0f, dt / .45f);

            float run = Mathf.InverseLerp(1.4f, 4.2f, speed), cycle = Mathf.Lerp(1.25f, 2.5f, run);
            phase = Mathf.Repeat(phase + (speed / cycle + turn * 1.3f * (1f - walk)) * dt, 1f);
            Pose(Mathf.SmoothStep(0, 1, crouchNow), Mathf.SmoothStep(0, 1, aimNow), run, cycle);
        }

        void Pose(float low, float aim, float run, float cycle)
        {
            var t = transform; Quaternion up = t.rotation; float time = Time.time + seed;
            float breath = Mathf.Sin(time * 1.7f), step = Mathf.Sin(phase * Mathf.PI * 2f), bounce = Mathf.Cos(phase * Mathf.PI * 4f);
            float hit = flinch * flinch;

            // ---- 골반과 몸통
            Vector3 at = jHips.restPosition;
            at.y = Mathf.Lerp(at.y - .02f - .035f * run * walk - .02f * aim, .50f, low) + bounce * Mathf.Lerp(.012f, .034f, run) * walk * (1f - low) + breath * .002f - hit * .05f;
            at.x += step * .022f * walk * (1f - run) + Mathf.Sin(time * .6f) * .006f * (1f - walk);
            at.z += Mathf.Lerp(0, -.05f, low);
            Quaternion hipTurn = Quaternion.Euler(Mathf.Lerp(3f * walk + 7f * run, 6f, low), step * -7f * walk, step * 2.2f * walk);
            Set(jHips, at, hipTurn);
            float lean = Mathf.Lerp(3f * walk + 13f * run + 3f * aim, 13f, low) + breath * .5f - hit * 13f, share = aimPitch * aim;
            Quaternion back = Quaternion.Euler(lean * .5f + share * .25f, step * 5f * walk + flinchDirection.x * hit * 14f, flinchDirection.y * hit * 9f);
            Quaternion chest = Quaternion.Euler(lean + share * .55f + breath * .5f, step * 7f * walk * (1f - aim) + flinchDirection.x * hit * 22f, flinchDirection.y * hit * 12f);
            Turn(jSpine, back); Turn(jTorso, chest);

            // ---- 머리: 겨눌 때는 조준선에 눈을 맞추고, 평소에는 고개를 세우고 두리번거린다
            float glance = (Mathf.PerlinNoise(time * .23f, seed) - .5f) * 110f * lookAround;
            Quaternion look = Quaternion.Euler(Mathf.Lerp(-7f + lean * .15f, share + 1f, aim), Mathf.Lerp(glance, 0f, aim), Mathf.Lerp(-5f, 1.5f, aim));
            if (attention > 0f)     // 누군가를 볼 때는 고개를 기울이지 않고 눈을 맞춘다. 아주 조금씩 움직여야 살아 있어 보인다
                look = Quaternion.Slerp(look, Quaternion.Euler(eyes.y + Mathf.Sin(time * 1.3f) * .9f, eyes.x + Mathf.Sin(time * .83f) * 1.3f, Mathf.Sin(time * .47f) * 1.6f), Mathf.SmoothStep(0, 1, attention) * (1f - aim));
            Turn(jNeck, Quaternion.Slerp(chest, look, .5f)); Turn(jHead, look);

            if (unarmed)
            {
                float swing = Mathf.Cos(phase * Mathf.PI * 2f) * Mathf.Lerp(17f, 40f, run) * walk;      // 팔은 반대쪽 발과 함께 나간다
                Hang(cArmR, -swing, 1f, run * walk, breath); Hang(cArmL, swing, -1f, run * walk, breath);
                Leg(cLegR, phase, low, 0f, run, cycle, true); Leg(cLegL, Mathf.Repeat(phase + .5f, 1f), low, 0f, run, cycle, false);
                return;
            }

            // ---- 총: 개머리판이 어깨에 닿은 채로 회전한다
            Quaternion ready = Quaternion.Euler(38f + breath * .8f + bounce * 2f * walk, -30f + step * 5f * walk, 6f);
            Quaternion rotation = Quaternion.Slerp(ready, Quaternion.Euler(share - recoil * 1.6f + Mathf.Sin(time * 1.1f) * .3f, Mathf.Sin(time * .8f) * .35f, 0f), aim);
            Vector3 pocket = InFigure(torso.position) + chest * (Shoulder - jTorso.restPosition) + chest * Vector3.Lerp(new Vector3(.015f, -.085f, .02f), new Vector3(0, 0, -.018f * recoil), aim);
            Vector3 gunAt = pocket + rotation * (jGun.restPosition - Shoulder);
            gun.SetPositionAndRotation(t.TransformPoint(gunAt), up * rotation * jGun.rest);

            Reach(cArmR, gunAt + rotation * jGun.rest * handR, chest * Vector3.Lerp(new Vector3(.8f, -1f, -.5f), ElbowR, aim), rotation * jGun.rest * gripR);
            Reach(cArmL, gunAt + rotation * jGun.rest * handL, chest * ElbowL, rotation * jGun.rest * gripL);

            // ---- 다리
            Leg(cLegR, phase, low, aim, run, cycle, true); Leg(cLegL, Mathf.Repeat(phase + .5f, 1f), low, aim, run, cycle, false);
        }

        /// 늘어뜨린 팔. swing은 앞으로 나가는 각도
        void Hang(Chain arm, float swing, float side, float bend, float breath)
        {
            Quaternion q = Quaternion.Euler(-swing - 4f - 14f * bend, 0f, side * (8f + breath * .4f));
            Vector3 from = InFigure(arm.a.bone.position), down = q * Vector3.down;
            float reach = (arm.lengthA + arm.lengthB) * Mathf.Lerp(.978f - Mathf.Max(0f, swing) * .0012f, .80f, bend);
            Vector3 elbow = q * new Vector3(side * .35f, 0f, -1f);
            Reach(arm, from + down * reach, elbow, arm.c.rest);
            // 손은 아래팔이 돌아간 만큼 함께 돈다
            Vector3 lower = Quaternion.Inverse(transform.rotation) * (arm.c.bone.position - arm.b.bone.position);
            arm.c.bone.rotation = transform.rotation * Quaternion.FromToRotation(arm.restLower, lower) * arm.c.rest;
        }

        void Leg(Chain leg, float p, float low, float aim, float run, float cycle, bool right)
        {
            Vector3 rest = leg.c.restPosition; float side = right ? 1f : -1f;
            // 서 있는 자세: 겨눌 때는 왼발을 앞에 둔다. 앉으면 오른쪽 무릎을 땅에 댄다
            Vector3 stand = rest + new Vector3(side * .015f, 0, (right ? -.13f : .16f) * Mathf.Lerp(.35f, 1f, aim));
            float lift = Mathf.Max(0, Mathf.Sin((p - .5f) * 2f * Mathf.PI)) * .07f * turn; stand.y += lift;
            float pitch = 0f, toe = side * Mathf.Lerp(4f, right ? 22f : 2f, aim);

            // 걷기: 디딘 발은 땅에 붙어 뒤로 밀리고, 뜬 발은 들려 앞으로 온다
            float ground = Mathf.Lerp(.60f, .40f, run), half = Mathf.Min(.42f, ground * cycle * .5f), along, height = 0f, walkPitch;
            if (p < ground) { float k = p / ground; along = Mathf.Lerp(half, -half, k); walkPitch = Mathf.Lerp(-16f, 0f, k * 5f) + Mathf.SmoothStep(0, 1, (k - .62f) / .38f) * 34f; height = Mathf.SmoothStep(0, 1, (k - .62f) / .38f) * .065f; }
            else { float k = (p - ground) / (1f - ground); along = Mathf.Lerp(-half, half, Mathf.SmoothStep(0, 1, k)); height = Mathf.Sin(k * Mathf.PI) * Mathf.Lerp(.10f, .27f, run) + .065f * (1f - k); walkPitch = Mathf.Lerp(34f + 26f * run, -16f, k); }
            Vector3 direction = Quaternion.Euler(0, moveYaw, 0) * Vector3.forward;
            Vector3 moving = new Vector3(rest.x * .72f, rest.y + height, rest.z) + direction * along;
            Vector3 at = Vector3.Lerp(stand, moving, walk); pitch = Mathf.Lerp(pitch, walkPitch * Mathf.Abs(direction.z), walk); toe = Mathf.Lerp(toe, side * 3f, walk);

            Vector3 kneel = right ? new Vector3(.13f, .125f, -.40f) : new Vector3(-.13f, rest.y, .27f);
            at = Vector3.Lerp(at, kneel, low * (1f - walk)); pitch = Mathf.Lerp(pitch, right ? 58f : 0f, low * (1f - walk));
            Vector3 knee = new Vector3(side * Mathf.Lerp(.12f, .22f, low), right ? -.25f * low : 0f, 1f);
            Reach(leg, at, knee, Quaternion.Euler(pitch, toe, 0) * leg.c.rest);
        }

        /// 고개를 돌려 볼 수 있는 각도. 등 뒤에 있는 것은 보지 못한다
        bool Toward(Vector3 target, out Vector2 angles)
        {
            Vector3 to = Quaternion.Inverse(transform.rotation) * (target - head.position) + Vector3.down * .09f;      // 눈은 목뼈 끝보다 조금 위에 있다
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            angles = new Vector2(Mathf.Clamp(yaw, -65f, 65f), Mathf.Clamp(pitch, -25f, 30f));
            return Mathf.Abs(yaw) < 110f;
        }

        Vector3 InFigure(Vector3 world) => transform.InverseTransformPoint(world);
        void Set(Joint j, Vector3 position, Quaternion delta) => j.bone.SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * delta * j.rest);
        void Turn(Joint j, Quaternion delta) => j.bone.rotation = transform.rotation * delta * j.rest;

        // 두 마디 역운동학. 모든 값은 몸 기준 좌표
        void Reach(Chain c, Vector3 target, Vector3 pole, Quaternion endRotation)
        {
            Vector3 from = InFigure(c.a.bone.position), to = target - from;
            float a = c.lengthA, b = c.lengthB, distance = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + .01f, (a + b) * .998f);
            Vector3 line = to.normalized, bend = Vector3.ProjectOnPlane(pole, line).normalized;
            float x = (a * a - b * b + distance * distance) / (2f * distance), h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 middle = line * x + bend * h, end = line * distance;
            Quaternion up = transform.rotation;
            c.a.bone.rotation = up * Quaternion.LookRotation(middle, bend) * c.undoA;
            c.b.bone.rotation = up * Quaternion.LookRotation(end - middle, bend) * c.undoB;
            c.c.bone.rotation = up * endRotation;
        }
    }
}
