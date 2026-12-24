using UnityEngine;

namespace WayHome
{
    /// <summary>1인칭 총과 팔의 움직임. 총의 원점은 총열 중심선과 몸통 앞면이 만나는 곳이다.</summary>
    public class WeaponView : MonoBehaviour
    {
        public PlayerRig rig;
        public Weapon weapon;
        public Transform magazine, leftArm;

        // 조준선은 총열 중심에서 66mm 위에 있다. 조준하면 그 선이 화면 가운데에 온다
        static readonly Vector3 Hip = new Vector3(.112f, -.150f, .325f), Aim = new Vector3(0f, -.066f, .315f), Low = new Vector3(.13f, -.33f, .20f);
        static readonly Vector3 HipTurn = new Vector3(-.4f, -1.6f, 2f), LowTurn = new Vector3(34f, -30f, 10f);
        // 왼손이 총열 덮개를 쥔 자리와 탄창을 쥔 자리(손목, 총 기준), 그 사이에 손이 도는 각도. Art/blender/arms.py가 팔을 만들 때 찍어 주는 값이다
        static readonly Vector3 WristOnGuard = new Vector3(-.0571f, -.0671f, .1203f), WristOnMagazine = new Vector3(-.0444f, -.1976f, -.1119f);
        static readonly Quaternion TurnToMagazine = new Quaternion(-.4305f, -.4719f, -.6116f, .4667f);

        Vector3 magazineHome, armHome, kick, kickSpeed;
        Quaternion armTurn;
        SkinnedMeshRenderer fingers;
        int openShape, magazineShape;
        float kickAngle, kickAngleSpeed, kickRoll, low, bob;
        Vector2 sway;
        Renderer[] parts;
        bool shown = true;

        void Start()
        {
            magazineHome = magazine.localPosition; armHome = leftArm.localPosition; armTurn = leftArm.localRotation;
            fingers = leftArm.GetComponent<SkinnedMeshRenderer>();
            for (int i = 0; i < fingers.sharedMesh.blendShapeCount; i++)
                if (fingers.sharedMesh.GetBlendShapeName(i).EndsWith("Open")) openShape = i; else magazineShape = i;
            parts = GetComponentsInChildren<Renderer>();
            weapon.Fired += () => { kickSpeed += new Vector3(Random.Range(-.08f, .08f), .10f, -1.15f); kickAngleSpeed -= 62f; kickRoll = Random.Range(-1.4f, 1.4f); };
        }

        void LateUpdate()
        {
            if (shown != weapon.Armed) { shown = weapon.Armed; low = 1.6f; foreach (var r in parts) r.enabled = shown; }   // 집어 든 총은 아래에서 올라온다
            if (!shown) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float aim = Mathf.SmoothStep(0, 1, weapon.Aim01), time = Time.time;
            low = Mathf.MoveTowards(low, weapon.Lowered ? 1f : 0f, dt / .24f);
            float down = Mathf.SmoothStep(0, 1, low);

            float speed = rig.controller.PlanarSpeed;
            bob += speed * dt * 2.0f;
            float size = Mathf.Clamp01(speed / 4f) * Mathf.Lerp(.011f, .0014f, aim);
            Vector3 walk = new Vector3(Mathf.Sin(bob) * size, -Mathf.Abs(Mathf.Cos(bob)) * size, 0);
            Vector3 breathe = new Vector3(Mathf.Sin(time * .9f) * .0011f, Mathf.Sin(time * 1.6f) * .0018f, 0) * Mathf.Lerp(1f, .22f, aim);

            // 반동은 용수철처럼 밀렸다가 돌아온다
            float h = Mathf.Min(dt, .02f);
            for (float left = dt; left > 0f; left -= h)
            {
                kickSpeed += (-kick * 420f - kickSpeed * 30f) * h; kick += kickSpeed * h;
                kickAngleSpeed += (-kickAngle * 360f - kickAngleSpeed * 26f) * h; kickAngle += kickAngleSpeed * h;
            }
            kickRoll = Mathf.Lerp(kickRoll, 0f, 1f - Mathf.Exp(-12f * dt));
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(rig.inputs.look, 5f) * Mathf.Lerp(.55f, .07f, aim), 1f - Mathf.Exp(-9f * dt));

            Vector3 pos = Vector3.Lerp(Vector3.Lerp(Hip, Aim, aim), Low, down);
            Vector3 turn = Vector3.Lerp(Vector3.Lerp(HipTurn, Vector3.zero, aim), LowTurn, down);
            Quaternion rot = Quaternion.Euler(turn.x + kickAngle * Mathf.Lerp(1f, .45f, aim) + sway.y, turn.y - sway.x, turn.z - sway.x * .6f + kickRoll * (1f - aim * .7f));

            Vector3 path = Vector3.zero; float hand = 0f, p = weapon.StateProgress;
            if (weapon.Current == Weapon.State.Reloading)
            {
                float tilt = Bell(p, .14f, .86f), pull = Bell2(p, .20f, .36f, .50f, .69f), seat = Pulse(p, .70f, .035f);
                pos += new Vector3(-.045f, .125f, .095f) * tilt + Vector3.up * (.010f * seat);
                rot *= Quaternion.Euler(-9f * tilt - 2.5f * seat, 7f * tilt, -26f * tilt);
                hand = Ramp(p, .02f, .19f, .74f, .96f); path = new Vector3(-.10f, -.34f, -.08f) * pull;
            }
            else if (weapon.Current == Weapon.State.Checking)
            {
                float tilt = Bell(p, .2f, .8f), pull = Bell2(p, .24f, .40f, .62f, .78f);
                pos += new Vector3(-.055f, .115f, .06f) * tilt;
                rot *= Quaternion.Euler(-14f * tilt, 16f * tilt, -40f * tilt);
                hand = Ramp(p, .02f, .23f, .79f, .98f); path = new Vector3(-.01f, -.105f, -.01f) * pull;
            }
            magazine.localPosition = magazineHome + path; MoveLeftHand(hand, path);
            transform.localPosition = pos + kick * Mathf.Lerp(1f, .55f, aim) + walk + breathe;
            transform.localRotation = rot;
        }

        /// hand 0 = 총열 덮개, 1 = 탄창. 손가락을 펴고, 옮겨 가서, 다시 쥔다. path는 탄창과 함께 움직이는 거리
        void MoveLeftHand(float hand, Vector3 path)
        {
            float open = Mathf.SmoothStep(0, 1, hand / .34f), close = Mathf.SmoothStep(0, 1, (hand - .70f) / .30f), go = Mathf.SmoothStep(0, 1, (hand - .14f) / .72f);
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, TurnToMagazine, go);
            Vector3 wrist = Vector3.Lerp(WristOnGuard, WristOnMagazine, go) + new Vector3(-.035f, -.045f, 0f) * Mathf.Sin(go * Mathf.PI);      // 총에 걸리지 않게 조금 내려서 돌아간다
            leftArm.localPosition = wrist + turn * (armHome - WristOnGuard) + path; leftArm.localRotation = turn * armTurn;
            fingers.SetBlendShapeWeight(openShape, (open - close) * 100f); fingers.SetBlendShapeWeight(magazineShape, close * 100f);
        }

        // a에서 b까지 0→1, c에서 d까지 1→0 (고른 빠르기)
        static float Ramp(float t, float a, float b, float c, float d) => Mathf.Clamp01((t - a) / (b - a)) * (1f - Mathf.Clamp01((t - c) / (d - c)));
        // rise까지 0→1, fall부터 1→0
        static float Bell(float t, float rise, float fall) => Mathf.SmoothStep(0, 1, t / rise) * (1f - Mathf.SmoothStep(0, 1, (t - fall) / (1f - fall)));
        static float Bell2(float t, float a, float b, float c, float d) => Mathf.SmoothStep(0, 1, (t - a) / (b - a)) * (1f - Mathf.SmoothStep(0, 1, (t - c) / (d - c)));
        static float Pulse(float t, float at, float width) => Mathf.Exp(-(t - at) * (t - at) / (width * width));
    }
}
