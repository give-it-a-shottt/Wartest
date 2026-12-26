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

        Vector3 goal; float pace, now, facing, turnSpeed = 200f; bool going; float talkUntil, talkSince, blinkAt; Transform eyes; int jaw = -1, lids = -1; float open, wide, shut;
        public bool Arrived => !going;
        Transform look;
        /// <summary>얼굴 모델의 점을 기본 자세로 옮기는 행렬. 움직이기 전에 적어 둔다.</summary>
        internal Matrix4x4 Rest { get; private set; }

        void Awake()
        {
            facing = transform.eulerAngles.y; blinkAt = Time.time + UnityEngine.Random.Range(.5f, 3f); if (face != null) { Rest = FaceShapes.Rest(face); FaceShapes.Add(face, out jaw, out lids); }
            look = new GameObject("눈길").transform; look.SetParent(transform.parent, false);
        }
        /// <summary>옷을 갈아입는다: 옷장의 겉모양으로 바꾸고 표정을 새로 넣는다.</summary>
        public void Wear(string name) { if (face == null || face.name.StartsWith(name + "_")) return; Wardrobe.Dress(this, name); if (jaw >= 0 || lids >= 0) { Rest = FaceShapes.Rest(face); FaceShapes.Add(face, out jaw, out lids); } }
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
        public void Talk(float seconds, float force = 1f) { talkSince = Time.time; talkUntil = Time.time + seconds; wide = force; }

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

            // 말: 음절마다 입이 여닫히고, 힘주는 말에서 고개와 손이 조금 움직인다
            bool talk = Time.time < talkUntil; float t = Time.time - talkSince; float beat = Mathf.Abs(Mathf.Sin(t * 10.3f)) * (.45f + .55f * Mathf.PerlinNoise(t * 3.1f, 4f)) * (Mathf.PerlinNoise(t * 1.7f, 11f) > .28f ? 1f : .12f); open = Mathf.Lerp(open, talk ? beat * wide : 0f, 1f - Mathf.Exp(-26f * dt)); figure.talk = Mathf.MoveTowards(figure.talk, talk ? wide : 0f, dt * 3f);
            if (Time.time > blinkAt) { shut += dt / .075f; if (shut >= 2f) { shut = 0f; blinkAt = Time.time + (UnityEngine.Random.value < .15f ? .22f : UnityEngine.Random.Range(2f, 5.5f)); } }
            if (jaw >= 0) face.SetBlendShapeWeight(jaw, open * 100f); if (lids >= 0) face.SetBlendShapeWeight(lids, Mathf.Clamp01(1f - Mathf.Abs(1f - shut)) * 100f * (shut > 0f ? 1f : 0f));
        }
    }

    /// <summary>
    /// 얼굴 모델에 두 가지 표정을 더한다: 입 벌리기, 눈 감기. 모든 얼굴이 같은 자리에 눈과 입이 있어서(높이 mm) 점의 자리만 보고 계산한다.
    /// </summary>
    public static class FaceShapes
    {
        public static void Add(SkinnedMeshRenderer skin, out int jaw, out int lids)
        {
            jaw = lids = -1; var mesh = skin.sharedMesh; if (mesh == null || !mesh.isReadable) { Debug.LogWarning($"표정을 넣지 못했다: {skin.name}"); return; }
            bool foe = skin.name.Contains("Foe") || skin.name.Contains("Soldier"), mom = skin.name.Contains("Mom"), bare = skin.name.Contains("Home"); float eye = mom ? 1648f : 1654.7f, mouth = mom ? 1575f : bare ? 1579.5f : 1576.3f, pupil = foe ? 39.5f : mom || bare ? 32.5f : 36.5f;      // Art/tools/tripo가 놓은 자리(mm)
            // 기본 자세에서의 점의 자리(m). 모델 좌표가 cm이거나 축이 다르면 뼈의 기본 자세로 되돌린다
            var bind = Rest(skin); var v = mesh.vertices; var n = v.Length; var a = new Vector3[n]; var b = new Vector3[n]; var back = bind.inverse; int moved = 0, blinked = 0; float middle = 0f, front = -1f; int c = 0; for (int i = 0; i < n; i++) { Vector3 p = bind.MultiplyPoint3x4(v[i]); if (p.y > 1.60f && p.y < 1.66f) { front = Mathf.Max(front, p.z); if (p.z > 0.02f) { middle += p.x; c++; } } } middle = c > 0 ? middle / c : 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = bind.MultiplyPoint3x4(v[i]); float x = Mathf.Abs(p.x - middle) * 1000f, y = p.y * 1000f, z = p.z * 1000f, f = front * 1000f; if (y < 1490f || y > 1700f || x > 80f || z < f - 150f) continue;
                // 턱: 입술 틈 아래가 귀 앞의 턱관절을 축으로 돈다. 목과 뺨으로 갈수록 덜 움직인다
                float under = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(mouth + .5f, mouth - 3f, y)), ahead = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(f - 95f, f - 50f, z)), neck = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1512f, 1538f, y)), cheek = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(24f, 58f, x)) * Mathf.InverseLerp(mouth - 30f, mouth + 4f, y);
                float k = under * ahead * neck * cheek; if (k > .001f) { Vector3 hinge = new Vector3(p.x, 1.612f, front - .095f); Vector3 q = hinge + Quaternion.Euler(5.2f * k, 0, 0) * (p - hinge); a[i] = back.MultiplyVector(q - p); moved++; }
                // 눈꺼풀: 윗눈꺼풀이 아래로 내려와 덮는다
                float ex = (x - pupil) / 17f; if (Mathf.Abs(ex) < 1f && z > f - 62f) { float edge = Mathf.Sqrt(1f - ex * ex), hi = eye + 4.6f * edge, lo = eye - 4.2f * edge, crease = eye + 12f; if (y > lo && y < crease) { float to = y > hi ? Mathf.Lerp(lo, crease, (y - hi) / (crease - hi)) : lo; b[i] = back.MultiplyVector(new Vector3(0, (to - y) * .001f, .0007f * edge)); blinked++; } }
            }
            var own = UnityEngine.Object.Instantiate(mesh); own.name = mesh.name + " 표정"; if (moved > 0) { jaw = own.blendShapeCount; own.AddBlendShapeFrame("입", 100f, a, null, null); } if (blinked > 0) { lids = own.blendShapeCount; own.AddBlendShapeFrame("눈", 100f, b, null, null); } skin.sharedMesh = own;
        }

        /// 메시의 점을 사람의 기본 자세(발밑이 원점, 앞이 +z, m)로 옮기는 행렬
        internal static Matrix4x4 Rest(SkinnedMeshRenderer skin)
        {
            var poses = skin.sharedMesh.bindposes; int k = 0; for (int i = 0; i < skin.bones.Length; i++) if (skin.bones[i] != null && skin.bones[i].name == "Head") k = i; var root = skin.GetComponentInParent<FigureAnimator>(true).transform; return root.worldToLocalMatrix * skin.bones[k].localToWorldMatrix * poses[k];
        }
    }
}
