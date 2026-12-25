using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 전장 위를 낮게 지나가는 전투기. 가끔 그냥 지나가고, 자유 전투와 버티기에서 스무 번을 이어 쓰러뜨리면 적이 모인 줄에 폭탄을 떨어뜨린다.
    /// </summary>
    public class Jet : MonoBehaviour
    {
        const float Speed = 235f, Bombs = 6, Drop = 1.7f; public static int Passing { get; private set; }
        class Bomb { public Transform body; public Vector3 from, to; public float start; }
        Battle b; Vector3 over, way; float born, reach; bool heard, armed; int let; readonly List<Bomb> bombs = new(); float roll;
        static Mesh body, canopy, shell; static Material skin, glass;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Passing = 0; body = canopy = shell = null; skin = glass = null; }

        // ---------------------------------------------------------------- 부르기
        /// <summary>over의 위를 way 쪽으로 지나간다. bomb이면 그 자리에 줄지어 떨어뜨린다</summary>
        public static Jet Fly(Battle b, Vector3 over, Vector3 way, float height, bool bomb)
        {
            var j = new GameObject("전투기").AddComponent<Jet>(); j.b = b; j.way = new Vector3(way.x, 0, way.z).normalized; j.over = over; j.reach = height; j.armed = bomb; j.born = Time.time + 5.2f; j.roll = Random.Range(-9f, 9f); j.Make(); Passing++; return j;
        }
        /// <summary>적이 가장 많이 모인 곳을 때린다. 나와 우리 편에게서 먼 곳만 고르고, 없으면 오지 않는다</summary>
        public static bool Strike(Battle b, PlayerRig rig)
        {
            Vector3 me = rig.transform.position; var men = b.Men; int half = men.Length / 2; float best = 2.5f; Vector3 at = default, way = default;
            for (int k = half; k < men.Length; k += 3)
            {
                var m = men[k]; if (m.alive == 0) continue; float dx = m.pos.x - me.x, dz = m.pos.y - me.z, far = Mathf.Sqrt(dx * dx + dz * dz); if (far < 46f || far > 210f || dz < -20f) continue; float turn = Random.Range(-35f, 35f) + (Random.value < .5f ? 90f : -90f); Vector3 d = Quaternion.Euler(0, turn, 0) * Vector3.forward; float sum = 0f;
                for (int i = 0; i < men.Length; i++) { var o = men[i]; if (o.alive == 0) continue; float x = o.pos.x - m.pos.x, z = o.pos.y - m.pos.y, along = x * d.x + z * d.z, side = Mathf.Abs(x * d.z - z * d.x); if (i < half) { if (Mathf.Abs(along) < 46f && side < 17f) sum -= 2f; } else if (Mathf.Abs(along) < 34f && side < 9f) sum += 1f; }
                Vector3 mine = new(-dx, 0, -dz); if (Mathf.Abs(mine.x * d.z - mine.z * d.x) < 24f && Mathf.Abs(mine.x * d.x + mine.z * d.z) < 62f) continue; if (sum > best) { best = sum; at = new Vector3(m.pos.x, 0, m.pos.y); way = d; }
            }
            if (best <= 2.5f) return false; at.y = Field.I.Height(at); Fly(b, at, way, 105f, true); b.mission.Shout("박도윤 하사: 우리 전투기다! 머리 숙여!"); return true;
        }

        // ---------------------------------------------------------------- 날기
        /// <summary>둘째 비행기는 소리를 겹쳐 내지 않는다</summary>
        public void Quiet() => heard = true;
        void Update()
        {
            float t = Time.time - born; Vector3 cam = b.mission.rig.controller.cam.transform.position; Vector3 p = over + Vector3.up * (reach + Mathf.Max(0, t) * Mathf.Max(0, t) * 5f) + way * (Speed * t); transform.SetPositionAndRotation(p, Quaternion.LookRotation(way + Vector3.up * (Mathf.Max(0, t) * 10f / Speed)) * Quaternion.Euler(0, 0, roll + Mathf.Max(0, t) * 9f * Mathf.Sign(roll)));
            float near = Vector3.Dot(cam - over, way) / Speed; if (!heard && t > near - 1.45f) { heard = true; SoundBank.Play2D(SoundId.Jet, armed ? 1f : .8f); }
            // 지나가는 순간 땅이 떨린다
            if (heard && Mathf.Abs(t - near - .15f) < .35f && !b.hush) b.mission.rig.controller.Shake(.10f);
            if (armed)
            {
                while (let < Bombs && t > -1.15f + let * .055f) { float along = (let - (Bombs - 1) * .5f) * 11f; Vector3 to = over + way * along + Vector3.Cross(Vector3.up, way) * Random.Range(-3.5f, 3.5f); to.y = Field.I.Height(to); var o = new GameObject("폭탄").transform; o.gameObject.AddComponent<MeshFilter>().sharedMesh = shell; o.gameObject.AddComponent<MeshRenderer>().sharedMaterial = skin; bombs.Add(new Bomb { body = o, from = p + Vector3.down * 1.2f, to = to, start = Time.time }); let++; if (let == 1) { b.Duck(over, 34f, 3f); } }
                for (int i = bombs.Count - 1; i >= 0; i--)
                {
                    var s = bombs[i]; float u = (Time.time - s.start) / Drop; if (u >= 1f) { Destroy(s.body.gameObject); bombs.RemoveAt(i); b.Burst(s.to, 1.75f, 9.5f, War.Me, true); b.Harm(s.to, 11f, 96f); foreach (var k in Tank.All.ToArray()) if (k.team == 1) k.Shell(Vector3.Distance(k.transform.position, s.to), War.Me); continue; }
                    float ahead = 1f - (1f - u) * (1f - u); Vector3 q = Vector3.Lerp(s.from, s.to, ahead); q.y = Mathf.Lerp(s.from.y, s.to.y, u * u); Vector3 v = q - s.body.position; s.body.position = q; if (u > .02f && v.sqrMagnitude > .001f) s.body.rotation = Quaternion.LookRotation(v);
                }
            }
            if (t > 9f) Destroy(gameObject);
        }
        void OnDestroy() { Passing = Mathf.Max(0, Passing - 1); foreach (var s in bombs) if (s.body != null) Destroy(s.body.gameObject); }

        // ---------------------------------------------------------------- 모양
        void Make()
        {
            if (skin == null) { skin = new Material(b.grenade); skin.SetTexture("_BaseMap", null); skin.SetTexture("_BumpMap", null); skin.SetColor("_BaseColor", new Color(.30f, .33f, .36f)); skin.SetFloat("_Smoothness", .34f); skin.SetFloat("_Metallic", .1f); glass = new Material(skin); glass.SetColor("_BaseColor", new Color(.03f, .035f, .04f)); glass.SetFloat("_Smoothness", .9f); }
            if (body == null) Build(); void Part(Mesh m, Material how) { var o = new GameObject(m.name); o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = how; r.shadowCastingMode = ShadowCastingMode.On; } Part(body, skin); Part(canopy, glass);
            var streak = b.guns != null ? b.guns.streak : null; if (streak == null) return;
            float mist = RenderSettings.fogColor.grayscale < .14f ? .05f : .34f; foreach (float side in new[] { -1f, 1f }) { Tail(streak, new Vector3(side * .62f, .02f, -7.6f), .075f, .85f, new Color(1f, .62f, .28f, 1f), new Color(.9f, .35f, .2f, 0f)); Tail(streak, new Vector3(side * 5.1f, .02f, -2.9f), .75f, .16f, new Color(.95f, .96f, 1f, mist), new Color(1f, 1f, 1f, 0f)); }
            transform.position = over + Vector3.up * reach + way * (Speed * (Time.time - born)); foreach (var r in GetComponentsInChildren<TrailRenderer>()) r.Clear();
        }
        void Tail(Material how, Vector3 at, float seconds, float width, Color from, Color to) { var t = new GameObject("꼬리").AddComponent<TrailRenderer>(); t.transform.SetParent(transform, false); t.transform.localPosition = at; t.sharedMaterial = how; t.time = seconds; t.startWidth = width; t.endWidth = width * .25f; t.minVertexDistance = 1f; t.shadowCastingMode = ShadowCastingMode.Off; t.startColor = from; t.endColor = to; }

        static readonly (float z, float w, float up, float low)[] Hull = { (8.2f, .03f, .03f, .03f), (7.2f, .30f, .26f, .26f), (5.8f, .52f, .50f, .46f), (4.0f, .66f, .66f, .60f), (2.6f, .98f, .66f, .66f), (.5f, 1.24f, .60f, .68f), (-2.5f, 1.30f, .56f, .64f), (-5.0f, 1.18f, .50f, .54f), (-7.2f, .98f, .40f, .42f), (-7.7f, .86f, .32f, .34f) };
        static void Build()
        {
            var v = new List<Vector3>(); var t = new List<int>(); Skin(v, t, Hull, 18, .72f);
            foreach (float s in new[] { -1f, 1f })
            {
                Plate(v, t, new(s * 1.0f, .05f, 2.0f), new(s * 5.2f, .02f, -1.7f), new(s * 5.2f, .02f, -3.0f), new(s * 1.0f, .05f, -3.6f), Vector3.up * .11f); Plate(v, t, new(s * .55f, .12f, 5.0f), new(s * 1.35f, .06f, 1.6f), new(s * 1.35f, .06f, .4f), new(s * .55f, .12f, 1.2f), Vector3.up * .07f);
                Plate(v, t, new(s * .95f, .0f, -4.9f), new(s * 3.2f, -.04f, -7.0f), new(s * 3.2f, -.04f, -8.0f), new(s * .95f, .0f, -7.3f), Vector3.up * .07f); Plate(v, t, new(s * .88f, .35f, -3.7f), new(s * 1.45f, 3.0f, -6.1f), new(s * 1.45f, 3.0f, -7.2f), new(s * .88f, .35f, -6.7f), Vector3.right * .06f);
                Plate(v, t, new(s * .82f, .22f, 2.7f), new(s * 1.42f, .22f, 2.5f), new(s * 1.42f, .22f, -1.4f), new(s * .82f, .22f, -1.4f), Vector3.up * .44f + Vector3.down * .02f);
            }
            body = Done("몸", v, t); v = new(); t = new(); Skin(v, t, new[] { (5.9f, .05f, .46f, -.30f), (5.2f, .30f, .84f, -.30f), (4.4f, .40f, 1.08f, -.30f), (3.5f, .40f, 1.06f, -.30f), (2.4f, .28f, .82f, -.30f), (1.6f, .05f, .62f, -.30f) }, 14, 1f); canopy = Done("덮개", v, t);
            v = new(); t = new(); Skin(v, t, new[] { (1.1f, .02f, .02f, .02f), (.7f, .15f, .15f, .15f), (.1f, .19f, .19f, .19f), (-.7f, .15f, .15f, .15f), (-1.1f, .06f, .06f, .06f) }, 10, 1f); foreach (var d in new[] { Vector3.up, Vector3.right }) Plate(v, t, d * .30f + Vector3.back * .8f, d * -.30f + Vector3.back * .8f, d * -.30f + Vector3.back * 1.15f, d * .30f + Vector3.back * 1.15f, (d == Vector3.up ? Vector3.right : Vector3.up) * .02f); shell = Done("폭탄", v, t);
        }
        static Mesh Done(string name, List<Vector3> v, List<int> t) { var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m; }
        /// 길이를 따라 자른 면들을 이어 매끈한 몸통을 만든다. square가 작을수록 모서리가 각지다
        static void Skin(List<Vector3> v, List<int> t, (float z, float w, float up, float low)[] cuts, int around, float square)
        {
            int start = v.Count; foreach (var c in cuts) for (int i = 0; i <= around; i++) { float a = i * Mathf.PI * 2f / around, x = Mathf.Sin(a), y = Mathf.Cos(a); x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), square); y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), square); v.Add(new Vector3(x * c.w, y > 0 ? y * c.up : y * c.low, c.z)); }
            for (int r = 0; r < cuts.Length - 1; r++) for (int i = 0; i < around; i++) { int p = start + r * (around + 1) + i, q = p + around + 1; t.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q }); }
            int end = start + (cuts.Length - 1) * (around + 1), mid = v.Count; var last = cuts[^1]; v.Add(new Vector3(0, 0, last.z)); int ring = v.Count; for (int i = 0; i <= around; i++) v.Add(v[end + i]); for (int i = 0; i < around; i++) t.AddRange(new[] { ring + i, ring + i + 1, mid });
        }
        /// 네 모서리와 두께로 얇은 판을 만든다. 앞뒤 어느 쪽에서도 보인다
        static void Plate(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 thick)
        {
            Vector3 h = thick * .5f; void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 outward) { if (Vector3.Dot(Vector3.Cross(q - p, r - p), outward) < 0) (q, s) = (s, q); int n = v.Count; v.AddRange(new[] { p, q, r, s }); t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 }); }
            Vector3 mid = (a + b + c + d) * .25f; Face(a + h, b + h, c + h, d + h, h); Face(a - h, b - h, c - h, d - h, -h); foreach (var (p, q) in new[] { (a, b), (b, c), (c, d), (d, a) }) Face(p + h, q + h, q - h, p - h, Vector3.Cross(q - p, h).normalized * Mathf.Sign(Vector3.Dot(Vector3.Cross(q - p, h), (p + q) * .5f - mid)));
        }
    }

    /// <summary>큰 전투가 벌어지는 동안 이따금 전투기가 지나가게 한다</summary>
    public class Overflight : MonoBehaviour
    {
        Operation m; float next; public static void Begin(Operation m) { var o = m.gameObject.AddComponent<Overflight>(); o.m = m; o.next = Time.time + Random.Range(26f, 48f); }
        void Update()
        {
            if (Time.time < next || m.battle == null) return; next = Time.time + Random.Range(70f, 130f); if (!m.Fighting || m.battle.hush || m.battle.over || Jet.Passing > 0 || Cinema.Playing) return;
            // 우리 쪽에서 적 쪽으로, 또는 줄을 따라. 둘이 나란히 가기도 한다
            Vector3 me = m.rig.transform.position, way = Quaternion.Euler(0, Random.value < .6f ? Random.Range(-28f, 28f) : Random.Range(60f, 110f) * (Random.value < .5f ? -1f : 1f), 0) * Vector3.forward, over = me + Vector3.forward * Random.Range(25f, 80f) + Vector3.right * Random.Range(-45f, 45f); float h = Random.Range(85f, 125f); over.y = Field.I.Height(me); Jet.Fly(m.battle, over, way, h, false); if (Random.value < .5f) { var two = Jet.Fly(m.battle, over + Quaternion.Euler(0, 90f, 0) * way * 26f - way * 24f, way, h + 7f, false); two.Quiet(); }
        }
    }
}
