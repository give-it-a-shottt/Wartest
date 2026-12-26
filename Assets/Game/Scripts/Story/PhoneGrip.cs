using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 이야기 장면에서 왼손에 쥔 휴대폰. 주인공의 손 모델은 총을 받치는 모양이라, 휴대폰을 감싸 쥔 모양을 따로 구해 두고(Resources/PhoneGrip)
    /// 휴대폰이 나와 있는 동안에만 그 모양으로 바꾼다. 휴대폰은 손바닥과 손가락 사이의 구한 자리에 놓인다.
    /// </summary>
    public class PhoneGrip : MonoBehaviour
    {
        const string Shape = "휴대폰 쥔 손"; const int Head = 9, Row = 9;
        SkinnedMeshRenderer skin; int shape = -1;

        /// <summary>휴대폰을 꺼내 at(사람 기준 손목의 자리)에 들고 화면을 내려다본다.</summary>
        public static void Hold(Performer who, GameObject phone, Vector3 at)
        {
            var h = who.figure; if (phone != null) { if (!phone.TryGetComponent<PhoneGrip>(out var grip)) grip = phone.AddComponent<PhoneGrip>(); if (grip.shape < 0) grip.Fit(who); phone.SetActive(true); grip.Close(100f); }
            h.left = new FigureAnimator.Hand { at = at, elbow = Elbow, palm = Palm, weight = 1f }; h.Settle(); who.Look(who.transform.TransformPoint(at + Screen));
        }
        /// <summary>팔꿈치가 처지는 쪽, 손바닥(휴대폰 화면)이 향하는 쪽, 손목에서 화면 가운데까지</summary>
        public static Vector3 Elbow = new Vector3(-.75f, -1f, -.1f), Palm = new Vector3(.12f, .45f, -.89f), Screen = new Vector3(.05f, .06f, .04f);

        void OnEnable() => Close(100f);
        void OnDisable() => Close(0f);
        void Close(float weight) { if (skin != null && shape >= 0 && shape < skin.sharedMesh.blendShapeCount) skin.SetBlendShapeWeight(shape, weight); }

        void Fit(Performer who)
        {
            var file = Resources.Load<TextAsset>("PhoneGrip"); skin = who.face; var mesh = skin != null ? skin.sharedMesh : null; if (file == null || mesh == null || !mesh.isReadable) { Debug.LogWarning("휴대폰 쥔 손을 만들지 못했다"); return; }
            var raw = file.bytes; var d = new float[raw.Length / 4]; System.Buffer.BlockCopy(raw, 0, d, 0, raw.Length); Vector3 At(int i) => new Vector3(d[i], d[i + 1], d[i + 2]);
            var rest = who.Rest; var back = rest.inverse; var bone = who.figure.armL.end; int hand = System.Array.IndexOf(skin.bones, bone);
            // 뼈의 기본 자세에서 휴대폰이 놓일 자리
            if (hand >= 0) { var hold = (rest * mesh.bindposes[hand].inverse).inverse * Matrix4x4.TRS(At(0), Quaternion.LookRotation(At(3), At(6)), Vector3.one); transform.SetParent(bone, true); transform.localPosition = hold.GetPosition(); transform.localRotation = hold.rotation; }
            int n = (d.Length - Head) / Row; var v = mesh.vertices; var move = new Vector3[v.Length]; var turn = new Vector3[v.Length]; int found = 0; Vector3 low = At(Head), high = low; for (int k = 0; k < n; k++) { low = Vector3.Min(low, At(Head + k * Row)); high = Vector3.Max(high, At(Head + k * Row)); }
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = rest.MultiplyPoint3x4(v[i]); if (p.x < low.x - .002f || p.y < low.y - .002f || p.z < low.z - .002f || p.x > high.x + .002f || p.y > high.y + .002f || p.z > high.z + .002f) continue;
                int best = -1; float near = .0004f * .0004f; for (int k = 0; k < n; k++) { float l = (At(Head + k * Row) - p).sqrMagnitude; if (l < near) { near = l; best = k; } }
                if (best < 0) continue; int o = Head + best * Row; move[i] = back.MultiplyVector(At(o + 3)); found++;
            }
            var tri = mesh.triangles; for (int k = 0; k < tri.Length; k += 3) { int x = tri[k], y = tri[k + 1], z = tri[k + 2]; if (move[x] == Vector3.zero && move[y] == Vector3.zero && move[z] == Vector3.zero) continue; Vector3 was = Vector3.Cross(v[y] - v[x], v[z] - v[x]).normalized, now = Vector3.Cross(v[y] + move[y] - v[x] - move[x], v[z] + move[z] - v[x] - move[x]).normalized; turn[x] = turn[y] = turn[z] = now - was; }
            if (found < n / 4) { Debug.LogWarning($"휴대폰 쥔 손: 점을 {found}/{n}개만 찾았다"); return; }
            var own = Instantiate(mesh); own.name = mesh.name; shape = own.blendShapeCount; own.AddBlendShapeFrame(Shape, 100f, move, turn, null); var weights = new float[mesh.blendShapeCount]; for (int i = 0; i < weights.Length; i++) weights[i] = skin.GetBlendShapeWeight(i); skin.sharedMesh = own; for (int i = 0; i < weights.Length; i++) skin.SetBlendShapeWeight(i, weights[i]);
        }
    }
}
