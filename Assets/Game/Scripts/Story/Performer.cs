using System;
using UnityEngine;

namespace WayHome
{
    /// <summary>이야기 장면에 나오는 사람. 걷고, 바라보고, 말하고, 손짓한다. 모양을 움직이는 일은 FigureAnimator가 한다.</summary>
    [DefaultExecutionOrder(-30)]
    public class Performer : MonoBehaviour
    {
        public FigureAnimator figure;
        [Tooltip("가장 자세한 얼굴")] public SkinnedMeshRenderer face;
        /// <summary>발밑의 높이. 전장에서는 땅이 정한다.</summary>
        public static Func<Vector3, float> Ground = p => p.y;

        Vector3 goal; float pace, now, facing, turnSpeed = 200f; bool going; float talkUntil, wide;
        public bool Arrived => !going;
        Transform look;
        /// <summary>얼굴 모델의 점을 기본 자세로 옮기는 행렬. 움직이기 전에 적어 둔다.</summary>
        internal Matrix4x4 Rest { get; private set; }

        void Awake()
        {
            facing = transform.eulerAngles.y; if (face != null) Rest = RestOf(face);
            look = new GameObject("눈길").transform; look.SetParent(transform.parent, false);
        }
        /// <summary>옷을 갈아입는다: 옷장의 겉모양으로 바꾼다.</summary>
        public void Wear(string name) { if (face == null || face.name.StartsWith(name + "_")) return; Wardrobe.Dress(this, name); Rest = RestOf(face); }
        void OnDestroy() { if (look != null) Destroy(look.gameObject); }

        /// <summary>자리에 세운다.</summary>
        public Performer Put(Vector3 at, float yaw) { gameObject.SetActive(true); at.y = Ground(at); transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); facing = yaw; going = false; now = 0f; figure.speed = 0f; figure.Settle(); return this; }
        public void Hide() => gameObject.SetActive(false);
        public void Walk(Vector3 to, float speed = 1.35f) { goal = to; pace = speed; going = true; }
        public void Stop() => going = false;
        public void Face(Vector3 point, float speed = 200f) { Vector3 d = point - transform.position; facing = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; turnSpeed = speed; }
        public void Turn(float yaw, float speed = 200f) { facing = yaw; turnSpeed = speed; }
        /// <summary>눈길을 준다. 사람이면 눈을, 자리면 그곳을 본다.</summary>
        public void Look(Performer who) { figure.gaze = who == null ? null : who.figure.head; }
        public void Look(Vector3 point) { look.position = point; figure.gaze = look; }
        public void LookAhead() => figure.gaze = null;
        public void Talk(float seconds, float force = 1f) { talkUntil = Time.time + seconds; wide = force; }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; Vector3 p = transform.position;
            if (going)
            {
                Vector3 to = goal - p; to.y = 0f; if (to.magnitude < Mathf.Max(.12f, now * dt * 1.5f)) going = false; else { facing = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; turnSpeed = 300f; }
            }
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, facing, turnSpeed * dt); transform.rotation = Quaternion.Euler(0, yaw, 0);
            float ease = going ? Mathf.InverseLerp(100f, 20f, Mathf.Abs(Mathf.DeltaAngle(yaw, facing))) * Mathf.Lerp(.35f, 1f, Mathf.Clamp01((goal - p).magnitude / 1.2f)) : 0f; now = Mathf.MoveTowards(now, going ? pace * ease : 0f, (pace > 2.5f ? 6f : 3f) * dt);
            if (now > .01f) { p += transform.forward * (now * dt); } p.y = Mathf.Lerp(p.y, Ground(p), 1f - Mathf.Exp(-14f * dt)); transform.position = p; figure.speed = now;

            // 말: 고개와 손만 조금 움직인다. 입과 눈꺼풀은 움직이지 않는다(2026-12-26 결정)
            figure.talk = Mathf.MoveTowards(figure.talk, Time.time < talkUntil ? wide : 0f, dt * 3f);
        }

        /// 메시의 점을 사람의 기본 자세(발밑이 원점, 앞이 +z, m)로 옮기는 행렬
        static Matrix4x4 RestOf(SkinnedMeshRenderer skin)
        {
            var poses = skin.sharedMesh.bindposes; int k = 0; for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] != null && skin.bones[i].name == "Head") k = i; var root = skin.GetComponentInParent<FigureAnimator>(true).transform; return root.worldToLocalMatrix * skin.bones[k].localToWorldMatrix * poses[k];
        }
    }
}
