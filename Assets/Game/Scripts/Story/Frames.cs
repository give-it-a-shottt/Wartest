using UnityEngine;

namespace WayHome
{
    /// <summary>이야기 장면에서 자주 쓰는 화면 구도: 어깨 너머, 옆에서 둘, 가까운 얼굴.</summary>
    public static class Frames
    {
        static Cinema C => Cinema.I;

        /// <summary>눈의 높이: 선 사람, 앉은 사람, 무릎 꿇은 사람</summary>
        public static float Eye(Performer p) => p.figure.seat > .5f ? p.figure.seatHeight + .78f : p.figure.crouch > .5f ? 1.10f : 1.57f;
        /// <summary>쉬는 사람: 총을 내려놓고 손을 무릎에 얹는다</summary>
        public static void Rest(Performer p, bool gun = false) { p.figure.gun.gameObject.SetActive(gun); p.figure.right = new FigureAnimator.Hand { at = new Vector3(.15f, p.figure.seatHeight + .16f, .34f), elbow = new Vector3(.9f, -.3f, -.4f), roll = 222f, weight = 1f }; p.figure.left = new FigureAnimator.Hand { at = new Vector3(-.12f, p.figure.seatHeight + .16f, .32f), elbow = new Vector3(-.9f, -.3f, -.4f), roll = 172f, weight = 1f }; p.figure.Settle(); }
        /// <summary>어깨 너머로 말하는 사람의 얼굴을 본다</summary>
        public static void Two(Performer from, Performer to, float fov) { Vector3 a = from.transform.position, b = to.transform.position, d = (b - a).normalized, r = new Vector3(d.z, 0, -d.x); float e = Eye(from), l = Eye(to), k = from.figure.seat > .5f ? .35f : 0f; C.Cut(a - d * (.55f + k) + r * (.42f + k * .3f) + Vector3.up * (e + .09f), b + Vector3.up * (l - .01f) + r * .04f, fov); C.Glide(a - d * (.50f + k) + r * (.36f + k * .3f) + Vector3.up * (e + .08f), b + Vector3.up * l, 6f); }
        /// <summary>두 사람을 옆에서 함께 본다</summary>
        public static void Side(Performer a, Performer b, float far = 3f) { Vector3 p = a.transform.position, q = b.transform.position, d = (q - p).normalized, r = new Vector3(d.z, 0, -d.x), m = (p + q) * .5f; float e = (Eye(a) + Eye(b)) * .5f - .07f; C.Cut(m + r * far + Vector3.up * e, m + Vector3.up * (e - .08f), 34f); C.Glide(m + r * (far * .94f) + d * .25f + Vector3.up * e, m + Vector3.up * (e - .08f), 6f); }
        /// <summary>한 사람을 앞에서 가까이 본다. side는 얼굴의 어느 쪽에서 보는가(도)</summary>
        public static void Close(Performer who, float side, float far, float eye, float up, float fov) { var t = who.transform; Quaternion q = Quaternion.Euler(0, t.eulerAngles.y + side, 0); Vector3 at = t.position + q * Vector3.forward * far + Vector3.up * up, look = t.position + Vector3.up * eye; C.Cut(at, look, fov); C.Glide(at + q * new Vector3(.16f, .02f, -.10f), look, 5f); }
    }
}
