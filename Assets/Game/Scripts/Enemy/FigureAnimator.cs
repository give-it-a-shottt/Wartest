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
        /// <summary>턱이 옷깃에 닿기 전까지 고개를 숙일 수 있는 각도</summary>
        internal static float ChinRoom = 8f;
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
        float phase, duckNow, proneNow, crouchNow, aimNow, walk, turn, flinch, recoil, seed, moveYaw;
        Vector3 lastPosition; float lastYaw;
        [HideInInspector] public float stoop;               // 총알을 피해 몸을 숙이고 달리는 정도
        [HideInInspector] public float duck;                // 담 뒤에서 허리를 굽히고 걷는 정도
        [HideInInspector] public float prone, throwing;     // 엎드린 정도, 던지는 동작의 때 (0이면 던지지 않는다)
        // ---- 이야기 장면의 몸짓
        /// <summary>말하는 정도. 고개와 손이 조금 움직인다.</summary>
        [HideInInspector] public float talk;
        /// <summary>앉은 정도, 엉덩이가 닿는 높이(m), 뒤로 기댄 각도, 한쪽 다리를 뻗은 정도, 고개를 숙인 각도.</summary>
        [HideInInspector] public float seat, seatHeight = .42f, recline, stretch, bow;
        /// <summary>손을 둘 자리(몸 기준, m), 팔꿈치가 향할 쪽, 손목을 돌린 각도, 정도(0~1).</summary>
        public struct Hand { public Vector3 at, elbow; public float roll, weight; /* 손바닥이 볼 쪽. 정하면 손목을 곧게 펴서 손가락이 팔뚝을 따라 뻗는다 */ public Vector3 palm; }
        [System.NonSerialized] public Hand right, left; float seatNow, bowNow, rightNow, leftNow;
        /// <summary>자리를 옮긴 뒤 지금 자세를 바로 잡는다.</summary>
        public void Settle() { lastPosition = transform.position; lastYaw = transform.eulerAngles.y; crouchNow = crouch; duckNow = duck; proneNow = prone; aimNow = aiming ? 1f : 0f; seatNow = seat; bowNow = bow; walk = Mathf.Clamp01(speed / .8f); attention = gaze != null ? 1f : 0f; rightNow = right.weight; leftNow = left.weight; turn = 0f; }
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

            crouchNow = Mathf.MoveTowards(crouchNow, crouch, dt / .32f); duckNow = Mathf.MoveTowards(duckNow, duck, dt / .45f); proneNow = Mathf.MoveTowards(proneNow, prone > .5f ? 1f : 0f, dt / .75f);
            aimNow = Mathf.MoveTowards(aimNow, aiming ? 1f : 0f, dt / .28f);
            walk = Mathf.MoveTowards(walk, Mathf.Clamp01(speed / .8f), dt / .18f);
            turn = Mathf.MoveTowards(turn, speed < .3f ? Mathf.Clamp01(yawRate / 90f) : 0f, dt / .2f);
            seatNow = Mathf.MoveTowards(seatNow, seat, dt / .7f); bowNow = Mathf.MoveTowards(bowNow, bow, dt * 40f); rightNow = Mathf.MoveTowards(rightNow, right.weight, dt / .45f); leftNow = Mathf.MoveTowards(leftNow, left.weight, dt / .45f);
            flinch = Mathf.MoveTowards(flinch, 0f, dt / .35f); recoil = Mathf.MoveTowards(recoil, 0f, dt / .09f);

            Vector2 seen = eyes; bool sees = gaze != null && Toward(gaze.position, out seen);
            eyes = attention > 0f ? Vector2.Lerp(eyes, seen, 1f - Mathf.Exp(-9f * dt)) : seen;
            attention = Mathf.MoveTowards(attention, sees ? 1f : 0f, dt / .45f);

            float run = Mathf.InverseLerp(1.4f, 4.2f, speed), ahead = Mathf.Cos(moveYaw * Mathf.Deg2Rad);
            float cycle = Cycle(run) * Mathf.Lerp(.72f, 1f, Mathf.InverseLerp(.5f, 1.3f, speed)) * Mathf.Lerp(.68f, 1f, ahead);      // 천천히 걷거나 옆, 뒤로 갈 때는 보폭이 짧다
            if (proneNow > .5f) cycle = .92f;       // 기어갈 때 한 바퀴에 나아가는 거리
            phase = Mathf.Repeat(phase + (speed / cycle + turn * 1.3f * (1f - walk)) * dt, 1f);
            if (proneNow <= 0f || proneNow >= 1f) { float was = prone; prone = proneNow; Pose(Mathf.SmoothStep(0, 1, crouchNow), Mathf.SmoothStep(0, 1, aimNow), run, cycle); prone = was; }
            else Sink(run, cycle);
        }

        Transform[] bones; Quaternion[] turned; Vector3 hipsAt, gunSpot;
        /// 엎드리거나 일어나는 동안: 무릎 꿇은 자세와 엎드린 자세를 섞는다
        void Sink(float run, float cycle)
        {
            if (bones == null) { var l = new System.Collections.Generic.List<Transform> { hips, spine, torso, neck, head }; foreach (var m in new[] { armR, armL, legR, legL }) { l.Add(m.upper); l.Add(m.lower); l.Add(m.end); } if (gun != null) l.Add(gun); bones = l.ToArray(); turned = new Quaternion[bones.Length]; }
            float was = prone, k = Mathf.SmoothStep(0, 1, proneNow); prone = 0f; Pose(Mathf.Max(Mathf.SmoothStep(0, 1, crouchNow), Mathf.SmoothStep(0, 1, proneNow * 2.2f)), Mathf.SmoothStep(0, 1, aimNow), run, cycle);
            var up = Quaternion.Inverse(transform.rotation); for (int i = 0; i < bones.Length; i++) turned[i] = up * bones[i].rotation; hipsAt = InFigure(hips.position); if (gun != null) gunSpot = InFigure(gun.position);
            prone = 1f; Pose(0f, Mathf.SmoothStep(0, 1, aimNow), run, cycle); prone = was; for (int i = 0; i < bones.Length; i++) turned[i] = Quaternion.Slerp(turned[i], up * bones[i].rotation, k); hipsAt = Vector3.Lerp(hipsAt, InFigure(hips.position), k); if (gun != null) gunSpot = Vector3.Lerp(gunSpot, InFigure(gun.position), k);
            hips.position = transform.TransformPoint(hipsAt); for (int i = 0; i < bones.Length; i++) bones[i].rotation = transform.rotation * turned[i]; if (gun != null) gun.position = transform.TransformPoint(gunSpot);
        }

        void Pose(float low, float aim, float run, float cycle)
        {
            var t = transform; Quaternion up = t.rotation; float time = Time.time + seed;
            if (prone > .5f) { Lie(aim, time, walk); return; }
            if (throwing > 0f) aim *= 1f - Mathf.SmoothStep(0, 1, throwing / .28f) * (1f - Mathf.SmoothStep(0, 1, (throwing - .78f) / .22f));      // 던지는 동안 총을 내린다
            float breath = Mathf.Sin(time * 1.7f), step = Mathf.Sin(phase * Mathf.PI * 2f);
            Gait g = Gait.At(run); float bounce = Mathf.Cos((phase - g.at) * Mathf.PI * 4f), reachOut = Mathf.Cos(phase * Mathf.PI * 2f) * walk * Mathf.Max(0f, Mathf.Cos(moveYaw * Mathf.Deg2Rad));     // 오른발이 앞으로 나간 정도
            Step right = Plant(cLegR, phase, g, run, cycle, 1f), left = Plant(cLegL, Mathf.Repeat(phase + .5f, 1f), g, run, cycle, -1f);
            float hit = flinch * flinch;

            // ---- 골반과 몸통
            Vector3 at = jHips.restPosition;
            // 걸을 때 골반은 몸이 디딘 발 바로 위를 지날 때 가장 높고 두 발이 모두 땅에 있을 때 가장 낮다. 그래야 디딘 다리의 무릎이 펴진다
            float standing = at.y - .008f - .02f * aim, going = at.y - g.drop + bounce * g.bob * (1f - .4f * aim) - .012f * aim - .035f * stoop;
            at.y = Mathf.Lerp(Mathf.Lerp(standing, going, walk), .50f, low) + breath * .002f - hit * .05f;
            float bent = Mathf.SmoothStep(0, 1, duckNow) * (1f - low); at.y = Mathf.Lerp(at.y, .63f + bounce * .012f * walk, bent);
            at.z += Mathf.Lerp(0, -.05f, low) - .15f * bent;
            at.x += step * .022f * walk * (1f - run) + Mathf.Sin(time * .6f) * .006f * (1f - walk);
            Quaternion hipTurn = Quaternion.Euler(Mathf.Lerp(2f * walk + 6f * run + 9f * stoop, 6f, low) + 24f * bent, reachOut * -Mathf.Lerp(5f, 8f, run), step * 3f * walk);
            at.y = Mathf.Min(at.y, Mathf.Lerp(at.y, Mathf.Min(Highest(cLegR, right, at, hipTurn), Highest(cLegL, left, at, hipTurn)), walk));
            float sit = Mathf.SmoothStep(0, 1, seatNow); if (sit > 0f) { at = Vector3.Lerp(at, new Vector3(0f, seatHeight + .095f + breath * .002f, -.02f), sit); at.z -= Mathf.Sin(sit * Mathf.PI) * .05f; hipTurn = Quaternion.Slerp(hipTurn, Quaternion.Euler(-6f - recline * .7f, 0f, 0f), sit); }
            Set(jHips, at, hipTurn);
            float lean = Mathf.Lerp(2.5f * walk + 11f * run + 3f * aim + 17f * stoop, 13f, low) + breath * .5f - hit * 13f + 50f * bent, share = aimPitch * aim; lean = Mathf.Lerp(lean, 9f + breath * .6f - recline, sit) + Mathf.Sin(sit * Mathf.PI) * 22f;
            Quaternion back = Quaternion.Euler(lean * .5f + share * .25f, reachOut * -1f + flinchDirection.x * hit * 14f, flinchDirection.y * hit * 9f);
            Quaternion chest = Quaternion.Euler(lean + share * .55f + breath * .5f, reachOut * (unarmed ? 6f : 4f) * (1f - aim) + flinchDirection.x * hit * 22f, flinchDirection.y * hit * 12f);
            Turn(jSpine, back); Turn(jTorso, chest);

            // ---- 머리: 겨눌 때는 조준선에 눈을 맞추고, 평소에는 고개를 세우고 두리번거린다
            float glance = (Mathf.PerlinNoise(time * .23f, seed) - .5f) * 110f * lookAround;
            Quaternion look = Quaternion.Euler(Mathf.Lerp(-7f + lean * .15f, share + 1f, aim), Mathf.Lerp(glance, 0f, aim), Mathf.Lerp(-5f, 1.5f, aim));
            if (attention > 0f)     // 누군가를 볼 때는 고개를 기울이지 않고 눈을 맞춘다. 아주 조금씩 움직여야 살아 있어 보인다
                look = Quaternion.Slerp(look, Quaternion.Euler(eyes.y + Mathf.Sin(time * 1.3f) * .9f, eyes.x + Mathf.Sin(time * .83f) * 1.3f, Mathf.Sin(time * .47f) * 1.6f), Mathf.SmoothStep(0, 1, attention) * (1f - aim));
            if (talk > 0f) look *= Quaternion.Euler(Mathf.Sin(time * 4.7f) * 1.9f * talk + Mathf.Max(0f, Mathf.Sin(time * 1.9f)) * 2.4f * talk, Mathf.Sin(time * 2.9f) * 2.2f * talk, Mathf.Sin(time * 3.3f) * 1.5f * talk);
            if (bowNow > 0f) look *= Quaternion.Euler(bowNow, 0f, 0f);
            if (attention > 0f || bowNow > 0f)      // 고개는 가슴보다 어느 만큼까지만 숙여진다. 그보다 더 숙이면 턱이 옷깃 속으로 파묻힌다
            {
                Vector3 face = look * Vector3.forward; float over = -Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg - (lean + share * .55f + ChinRoom); if (over > 0f) look = Quaternion.AngleAxis(-over, Vector3.Cross(Vector3.up, new Vector3(face.x, 0f, face.z)).normalized) * look;
            }
            Turn(jNeck, Quaternion.Slerp(chest, look, .5f)); Turn(jHead, look);

            if (unarmed)
            {
                float swing = Mathf.Cos(phase * Mathf.PI * 2f) * Mathf.Lerp(17f, 40f, run) * walk;      // 팔은 반대쪽 발과 함께 나간다
                float say = talk * (1f - walk) * (1f - sit); Hang(cArmR, -swing + 16f * say * Mathf.Max(0f, Mathf.Sin(time * 2.3f)), 1f, Mathf.Max(run * walk, say * (.35f + .3f * Mathf.Sin(time * 2.3f))), breath); Hang(cArmL, swing, -1f, run * walk, breath);
                if (sit > 0f) { Vector3 lap = new Vector3(.13f, seatHeight + .20f, .27f); Place(cArmR, lap, new Vector3(.7f, -.6f, -.5f), 0f, sit * (1f - recline / 60f)); Place(cArmL, new Vector3(-lap.x, lap.y, lap.z), new Vector3(-.7f, -.6f, -.5f), 0f, sit * (1f - recline / 60f)); }
                Hands();
                Leg(cLegR, phase, low, 0f, right, g, true); Leg(cLegL, Mathf.Repeat(phase + .5f, 1f), low, 0f, left, g, false);
                return;
            }

            // ---- 총: 개머리판이 어깨에 닿은 채로 회전한다
            Quaternion ready = Quaternion.Euler(38f + breath * .8f + bounce * 2f * walk, -30f + reachOut * 3f, 6f);
            ready = Quaternion.Slerp(ready, Quaternion.Euler(6f, -64f, 12f), sit);
            Quaternion rotation = Quaternion.Slerp(ready, Quaternion.Euler(share - recoil * 1.6f + Mathf.Sin(time * 1.1f) * .3f, Mathf.Sin(time * .8f) * .35f, 0f), aim);
            Vector3 pocket = InFigure(torso.position) + chest * (Shoulder - jTorso.restPosition) + chest * Vector3.Lerp(new Vector3(.015f, -.085f, .02f), new Vector3(0, 0, -.018f * recoil), aim);
            Vector3 gunAt = pocket + rotation * (jGun.restPosition - Shoulder);
            gun.SetPositionAndRotation(t.TransformPoint(gunAt), up * rotation * jGun.rest);

            if (throwing > 0f)
            {
                // 왼손은 총을 쥔 채로, 오른손을 뒤로 젖혔다가 앞으로 뿌린다
                float k = throwing, back01 = Mathf.SmoothStep(0, 1, k / .42f), go = Mathf.SmoothStep(0, 1, (k - .46f) / .16f), home = Mathf.SmoothStep(0, 1, (k - .74f) / .26f); Vector3 shoulder = InFigure(cArmR.a.bone.position);
                Vector3 hold = gunAt + rotation * jGun.rest * handR, cocked = shoulder + new Vector3(.20f, .22f, -.34f), over = shoulder + new Vector3(.06f, .50f, .08f), away = shoulder + new Vector3(-.10f, -.02f, .52f);
                Vector3 hand = Vector3.Lerp(hold, cocked, back01); if (go > 0f) hand = go < .5f ? Vector3.Lerp(cocked, over, go * 2f) : Vector3.Lerp(over, away, go * 2f - 1f); hand = Vector3.Lerp(hand, hold, home);
                Quaternion palm = Quaternion.Slerp(rotation * jGun.rest * gripR, Quaternion.Euler(Mathf.Lerp(-120f, -20f, go), 0f, 0f) * cArmR.c.rest, back01 * (1f - home)); Reach(cArmR, hand, new Vector3(1f, -.2f, -.3f), palm); Reach(cArmL, gunAt + rotation * jGun.rest * handL, chest * ElbowL, rotation * jGun.rest * gripL); Leg(cLegR, phase, low, 1f, right, g, true); Leg(cLegL, Mathf.Repeat(phase + .5f, 1f), low, 1f, left, g, false); return;
            }
            Reach(cArmR, gunAt + rotation * jGun.rest * handR, chest * Vector3.Lerp(new Vector3(.8f, -1f, -.5f), ElbowR, aim), rotation * jGun.rest * gripR);
            Reach(cArmL, gunAt + rotation * jGun.rest * handL, chest * ElbowL, rotation * jGun.rest * gripL);

            Hands();

            // ---- 다리
            Leg(cLegR, phase, low, aim, right, g, true); Leg(cLegL, Mathf.Repeat(phase + .5f, 1f), low, aim, left, g, false);
        }

        /// 이야기 장면에서 정한 자리로 손을 옮긴다
        void Hands() { if (rightNow > 0f) Place(cArmR, right.at, right.elbow == default ? new Vector3(.8f, -1f, -.4f) : right.elbow, right.roll, Mathf.SmoothStep(0, 1, rightNow), right.palm, new Vector3(-.30f, -.12f, .94f), new Vector3(-.97f, .14f, -.22f)); if (leftNow > 0f) Place(cArmL, left.at, left.elbow == default ? new Vector3(-.8f, -1f, -.4f) : left.elbow, left.roll, Mathf.SmoothStep(0, 1, leftNow), left.palm, new Vector3(.78f, .42f, .44f), new Vector3(-.24f, .79f, -.56f)); }
        void Place(Chain arm, Vector3 to, Vector3 elbow, float roll, float weight, Vector3 palm = default, Vector3 fingers = default, Vector3 inside = default)
        {
            Quaternion before = Quaternion.Inverse(transform.rotation) * arm.c.bone.rotation; Vector3 now = InFigure(arm.c.bone.position), was = Vector3.ProjectOnPlane(InFigure(arm.b.bone.position) - InFigure(arm.a.bone.position), now - InFigure(arm.a.bone.position)).normalized;
            Reach(arm, Vector3.Lerp(now, to, weight), Vector3.Slerp(was, elbow.normalized, weight), arm.c.rest); Vector3 lower = Quaternion.Inverse(transform.rotation) * (arm.c.bone.position - arm.b.bone.position); Quaternion natural = Quaternion.AngleAxis(roll, lower) * Quaternion.FromToRotation(arm.restLower, lower) * arm.c.rest; if (palm != default) natural = Quaternion.LookRotation(lower, palm) * Quaternion.Inverse(Quaternion.LookRotation(fingers, inside)) * arm.c.rest; arm.c.bone.rotation = transform.rotation * Quaternion.Slerp(before, natural, weight);
        }

        /// 엎드려 쏘기: 배를 땅에 대고 두 팔꿈치로 가슴을 받친다. 다리는 뒤로 벌려 뻗는다
        void Lie(float aim, float time, float crawl)
        {
            float beat = Mathf.Sin(phase * Mathf.PI * 2f) * crawl;
            float breath = Mathf.Sin(time * 1.7f), kick = recoil; Quaternion up = transform.rotation; Set(jHips, new Vector3(.03f * beat, .150f + .025f * crawl, -.36f - .012f * kick), Quaternion.Euler(84f, 9f * beat, 7f * beat)); Quaternion back = Quaternion.Euler(74f + breath * .3f + 3f * crawl, 3f * beat, 4f * beat), chest = Quaternion.Euler(58f + breath * .6f + 9f * crawl, -8f * beat, -6f * beat); Turn(jSpine, back); Turn(jTorso, chest);
            Turn(jNeck, Quaternion.Euler(30f, 0, 0)); Turn(jHead, Quaternion.Euler(Mathf.Lerp(14f, 6f, aim), Mathf.Lerp((Mathf.PerlinNoise(time * .23f, seed) - .5f) * 60f * lookAround, 0f, aim), 2f));
            Quaternion rotation = Quaternion.Slerp(Quaternion.Euler(-2f - kick * 1.4f + Mathf.Sin(time * 1.1f) * .25f, Mathf.Sin(time * .8f) * .3f, 0f), Quaternion.Euler(-4f, -52f + 12f * beat, 20f), crawl); Vector3 pocket = InFigure(torso.position) + chest * (Shoulder - jTorso.restPosition) + new Vector3(.05f * crawl, .015f, .02f - .018f * kick + (.07f + .09f * beat) * crawl), gunAt = pocket + rotation * (jGun.restPosition - Shoulder);
            gun.SetPositionAndRotation(transform.TransformPoint(gunAt), up * rotation * jGun.rest); Reach(cArmR, gunAt + rotation * jGun.rest * handR, new Vector3(.75f, -1f, .1f), rotation * jGun.rest * gripR); Reach(cArmL, gunAt + rotation * jGun.rest * handL, new Vector3(-.55f, -1f, .15f), rotation * jGun.rest * gripL);
            foreach (var (leg, side) in new[] { (cLegR, 1f), (cLegL, -1f) }) { Vector3 hip = InFigure(leg.a.bone.position); float length = (leg.lengthA + leg.lengthB) * .985f; Vector3 to = new Vector3(side * .34f, 0f, -1f).normalized * length; Vector3 at = hip + to; at.y = .095f; float pull = Mathf.SmoothStep(0, 1, .5f + .5f * side * Mathf.Sin(phase * Mathf.PI * 2f + .5f)) * crawl; at = Vector3.Lerp(at, hip + new Vector3(side * .30f, 0f, -.40f), pull); at.y = .095f; Reach(leg, at, Vector3.Lerp(new Vector3(side * .4f, -1f, 0f), new Vector3(side, -.15f, .5f), pull), Quaternion.Euler(78f, side * Mathf.Lerp(32f, 58f, pull), 0f) * leg.c.rest); }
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

        // ---- 걸음. 숫자는 사람이 걷고 뛸 때의 무릎 각도(걷기: 닿을 때 5도, 체중을 받을 때 18도, 밀 때 5도, 뜬 다리 60도)에 맞춰 구한 값이다
        const float Heel = -.06f, Ball = .105f, Toe = .16f;      // 발목에서 뒤꿈치, 앞꿈치, 발끝까지의 앞뒤 거리
        struct Gait
        {
            public float ground, front, strike, flat, off, push, peak, top, drop, bob, at;
            // ground 땅에 붙어 있는 비율, front 앞으로 딛는 거리, strike 닿을 때 발끝을 든 각도, off 뒤꿈치가 뜨는 때, push 밀 때의 발 각도, peak 뜬 다리의 무릎, top 그때, drop·bob·at 골반의 높이와 출렁임, 가장 높은 때
            public static Gait At(float run)
            {
                float m = Mathf.SmoothStep(0, 1, run / .9f);
                return new Gait { ground = Mathf.Lerp(.60f, .324f, m), front = Mathf.Lerp(.350f, .201f, m), strike = Mathf.Lerp(-23f, -12f, m), flat = Mathf.Lerp(.13f, .10f, m), off = Mathf.Lerp(.66f, .455f, m), push = Mathf.Lerp(43.6f, 63.2f, m),
                    peak = Mathf.Lerp(62.7f, 96f, m), top = Mathf.Lerp(.357f, .515f, m), drop = Mathf.Lerp(.0203f, .0488f, m), bob = Mathf.Lerp(.0215f, .034f, m), at = Mathf.Lerp(.278f, .482f, m) };
            }
        }
        struct Step { public Vector3 at, leave, land; public float pitch, leavePitch, landPitch, swing; }      // swing: 뜬 동안 0에서 1, 디디고 있으면 -1

        /// 한 바퀴(오른발과 왼발 한 번씩)에 나아가는 거리
        public static float Cycle(float run) => Mathf.Lerp(1.36f, 2.62f, Mathf.Min(run, Mathf.SmoothStep(0, 1, run / .9f)));

        /// 발이 땅에 있을 때의 발목 자리. 뒤꿈치로 딛고, 발바닥을 붙이고, 앞꿈치로 민다. 닿은 곳은 땅에서 미끄러지지 않는다
        Step Plant(Chain leg, float p, Gait g, float run, float cycle, float side)
        {
            Vector3 rest = leg.c.restPosition, direction = Quaternion.Euler(0, moveYaw, 0) * Vector3.forward; float straight = Mathf.Max(0f, direction.z), scale = cycle / Cycle(run);
            Vector3 Ankle(float q, out float pitch)
            {
                float k = q / g.ground; pitch = (g.strike * (1f - Mathf.SmoothStep(0, 1, k / g.flat)) + g.push * Mathf.Pow(Mathf.Max(0f, (k - g.off) / (1f - g.off)), 1.6f)) * straight;
                float r = pitch * Mathf.Deg2Rad, pivot = pitch < 0f ? Heel : Mathf.Lerp(Ball, Toe, pitch / 45f), s = Mathf.Sin(r), c = Mathf.Cos(r);
                return new Vector3(rest.x * .72f, pivot * s + rest.y * c, leg.a.restPosition.z + pivot - pivot * c + rest.y * s) + direction * (g.front * scale - cycle * q);
            }
            var step = new Step { swing = p < g.ground ? -1f : (p - g.ground) / (1f - g.ground) };
            step.leave = Ankle(g.ground, out step.leavePitch); step.land = Ankle(0f, out step.landPitch);
            if (step.swing < 0f) step.at = Ankle(p, out step.pitch); else { step.at = step.land; step.pitch = Mathf.Lerp(step.leavePitch, step.landPitch, Mathf.SmoothStep(0, 1, step.swing / .8f)); }
            return step;
        }

        /// 디딘 다리가 닿을 수 있는 가장 높은 골반 자리
        float Highest(Chain leg, Step step, Vector3 hips, Quaternion turned)
        {
            if (step.swing >= 0f) return 9f;
            Vector3 joint = turned * (leg.a.restPosition - jHips.restPosition), to = step.at - hips - joint; float length = (leg.lengthA + leg.lengthB) * .997f;
            return step.at.y + Mathf.Sqrt(Mathf.Max(.04f, length * length - to.x * to.x - to.z * to.z)) - joint.y;
        }

        /// 뜬 다리: 무릎을 접어 앞으로 가져오고, 닿기 직전에 편다
        Vector3 Swing(Chain leg, Step step, Gait g)
        {
            Vector3 hip = InFigure(leg.a.bone.position), a = step.leave - hip, b = step.land - hip; float k = step.swing, A = leg.lengthA, B = leg.lengthB;
            float Knee(float d) => Mathf.Acos(Mathf.Clamp((d * d - A * A - B * B) / (2f * A * B), -1f, 1f)) * Mathf.Rad2Deg;
            float ka = Knee(a.magnitude), kb = Knee(b.magnitude), most = Mathf.Min(140f, Mathf.Max(g.peak, Mathf.Max(ka, kb) + 14f));
            float knee = k < g.top ? Mathf.Lerp(ka, most, Mathf.Sin(Mathf.PI * .5f * k / g.top)) : Mathf.Lerp(most, kb, .5f - .5f * Mathf.Cos(Mathf.PI * Mathf.Clamp01((k - g.top) / (.97f - g.top))));
            float s = Mathf.Lerp(Mathf.SmoothStep(0, 1, k), k - .1f * Mathf.Sin(2f * Mathf.PI * k), .3f), length = Mathf.Sqrt(A * A + B * B + 2f * A * B * Mathf.Cos(knee * Mathf.Deg2Rad));
            Vector3 at = hip + Vector3.Slerp(a.normalized, b.normalized, s) * length;
            // 신발 바닥이 땅을 스치지 않게 한다
            float r = step.pitch * Mathf.Deg2Rad, sole = leg.c.restPosition.y * Mathf.Cos(r) + Mathf.Max(Toe * Mathf.Sin(r), Heel * Mathf.Sin(r)); at.y = Mathf.Max(at.y, sole + .005f * Mathf.Sin(Mathf.PI * k));
            return at;
        }

        void Leg(Chain leg, float p, float low, float aim, Step step, Gait g, bool right)
        {
            Vector3 rest = leg.c.restPosition; float side = right ? 1f : -1f;
            // 서 있는 자세: 겨눌 때는 왼발을 앞에 둔다. 앉으면 오른쪽 무릎을 땅에 댄다
            Vector3 stand = rest + new Vector3(side * .015f, 0, (right ? -.13f : .16f) * Mathf.Lerp(.35f, 1f, aim));
            float lift = Mathf.Max(0, Mathf.Sin((p - .5f) * 2f * Mathf.PI)) * .07f * turn; stand.y += lift;
            float pitch = 0f, toe = side * Mathf.Lerp(4f, right ? 22f : 2f, aim);

            // 걷기
            if (walk > 0f)
            {
                Vector3 moving = step.swing < 0f ? step.at : Swing(leg, step, g);
                stand = Vector3.Lerp(stand, moving, walk); pitch = Mathf.Lerp(pitch, step.pitch, walk); toe = Mathf.Lerp(toe, side * 5f, walk);
            }
            Vector3 at = stand;

            Vector3 kneel = right ? new Vector3(.13f, .125f, -.40f) : new Vector3(-.13f, rest.y, .27f);
            at = Vector3.Lerp(at, kneel, low * (1f - walk)); pitch = Mathf.Lerp(pitch, right ? 58f : 0f, low * (1f - walk));
            float sit = Mathf.SmoothStep(0, 1, seatNow); if (sit > 0f) { float far = right ? stretch : 0f, ground = Mathf.InverseLerp(.35f, .10f, seatHeight); at = Vector3.Lerp(at, new Vector3(side * Mathf.Lerp(.13f, .17f, ground), rest.y + .02f * far, Mathf.Lerp(Mathf.Lerp(right ? .43f : .37f, right ? .50f : .56f, ground), .80f, far)), sit); pitch = Mathf.Lerp(pitch, -22f * far, sit); toe = Mathf.Lerp(toe, side * (9f + 14f * far), sit); }
            Vector3 knee = new Vector3(side * Mathf.Lerp(.12f, .22f, low), right ? -.25f * low : 0f, 1f); knee = Vector3.Lerp(knee, new Vector3(side * .2f, 1f, .5f), sit);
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
