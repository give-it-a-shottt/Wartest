using System.Collections.Generic;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 버티기에서 앞쪽에 떨어지는 보급. 낙하산을 타고 내려와 초록 연기를 낸다. 싸우는 가운데 나가서 열면 탄이 차고 강화 하나를 그냥 얻는다.
    /// 자리에서 스무 걸음 넘게 나가야 하므로, 나갈지 말지를 스스로 정하게 한다.
    /// </summary>
    public class Airdrop : MonoBehaviour
    {
        public static Airdrop I { get; private set; } public bool Down { get; private set; } public Vector3 Place => ground; public System.Action Opened;
        const float Height = 62f, Fall = 8f, Stay = 75f; Vector3 ground, drift; Transform crate, chute; float born, puff, opened = -1f; Handle lid; Material cloth;

        /// <summary>자리 앞쪽의 걸어갈 수 있는 빈 땅에 떨어뜨린다. 알맞은 곳이 없으면 없음</summary>
        public static Airdrop Drop(Operation m, float near = 24f, float far = 36f)
        {
            if (I != null) return null; var look = Resources.Load<GameObject>("AirCrate"); if (look == null) return null; Vector3 post = m.Target;
            for (int k = 0; k < 24; k++)
            {
                float a = Random.Range(-42f, 42f) * Mathf.Deg2Rad, d = Random.Range(near, far); var at = Field.I.On(post.x + Mathf.Sin(a) * d, post.z + Mathf.Cos(a) * d, 0f); if (!Letters.Spot(at, out var p) || Vector3.Distance(p, at) > 5f || Physics.Raycast(p + Vector3.up * 2f, Vector3.up, 50f, Layers.WorldMask, QueryTriggerInteraction.Ignore) || !Walk(p, post)) continue;
                var o = new GameObject("보급 낙하").AddComponent<Airdrop>(); o.ground = p; o.Make(look, m.battle); I = o; return o;
            }
            return null;
        }
        /// 자리까지 걸어갈 길이 있는지 칸을 넓혀 가며 본다
        static bool Walk(Vector3 from, Vector3 to)
        {
            const float C = 1.1f; const QueryTriggerInteraction No = QueryTriggerInteraction.Ignore; var seen = new HashSet<(int, int)> { (0, 0) }; var open = new List<(int i, int j, float y, float d)> { (0, 0, from.y, Vector2.Distance(new(from.x, from.z), new(to.x, to.z))) }; int steps = 0;
            while (open.Count > 0 && steps++ < 900)
            {
                int best = 0; for (int k = 1; k < open.Count; k++) if (open[k].d < open[best].d) best = k; var (i, j, y, d) = open[best]; open.RemoveAt(best); if (d < 7f) return true;
                foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { if (!seen.Add((i + a, j + b))) continue; var p = new Vector3(from.x + (i + a) * C, y + 1.3f, from.z + (j + b) * C); if (!Physics.Raycast(p, Vector3.down, out var h, 3f, Layers.WorldMask, No) || h.normal.y < .7f || Physics.CheckCapsule(h.point + Vector3.up * .8f, h.point + Vector3.up * 1.45f, .3f, Layers.WorldMask, No)) continue; open.Add((i + a, j + b, h.point.y, Vector2.Distance(new(p.x, p.z), new(to.x, to.z)))); }
            }
            return false;
        }

        void Make(GameObject look, Battle b)
        {
            born = Time.time; drift = new Vector3(Random.Range(-7f, 7f), 0, Random.Range(3f, 9f)); crate = Instantiate(look, transform).transform; cloth = new Material(b.grenade); cloth.SetTexture("_BaseMap", null); cloth.SetTexture("_BumpMap", null); cloth.SetColor("_BaseColor", new Color(.47f, .50f, .37f)); cloth.SetFloat("_Smoothness", .08f); cloth.SetFloat("_Metallic", 0f); cloth.SetFloat("_Cull", 0f);
            chute = new GameObject("낙하산").transform; chute.SetParent(transform, false); chute.gameObject.AddComponent<MeshFilter>().sharedMesh = Dome(); chute.gameObject.AddComponent<MeshRenderer>().sharedMaterial = cloth; transform.position = ground + Vector3.up * Height + drift; SoundBank.PlayFar(SoundId.Engine, transform.position, .8f, .7f, 60f);
        }
        static Mesh dome;
        /// 열두 폭 낙하산과 줄. 폭마다 조금씩 부풀어 있다
        static Mesh Dome()
        {
            if (dome != null) return dome; const int G = 12, S = 4, R = 8, A = G * S; const float W = 2.3f, H = 1.5f; var v = new List<Vector3>(); var t = new List<int>(); for (int r = 0; r <= R; r++) for (int i = 0; i <= A; i++) { float a = i * Mathf.PI * 2f / A, f = r / (float)R * 1.45f, puffed = 1f + .07f * Mathf.Abs(Mathf.Sin(a * G * .5f)) * r / R; v.Add(new Vector3(Mathf.Sin(a) * Mathf.Sin(f) * W * puffed, 3.2f + Mathf.Cos(f) * H, Mathf.Cos(a) * Mathf.Sin(f) * W * puffed)); }
            for (int r = 0; r < R; r++) for (int i = 0; i < A; i++) { int p = r * (A + 1) + i, q = p + A + 1; t.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
            for (int g = 0; g < G; g++) { Vector3 top = v[R * (A + 1) + g * S], foot = new(top.x * .10f, .72f, top.z * .10f), side = Vector3.Cross(top - foot, Vector3.up).normalized * .012f; int n = v.Count; v.AddRange(new[] { top - side, top + side, foot - side, foot + side }); t.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3 }); }
            dome = new Mesh { name = "낙하산" }; dome.SetVertices(v); dome.SetTriangles(t, 0); dome.RecalculateNormals(); dome.RecalculateBounds(); return dome;
        }

        void Update()
        {
            float t = Time.time - born; if (!Down)
            {
                float k = Mathf.Clamp01(t / Fall), up = 1f - k; transform.position = ground + Vector3.up * (Height * up) + drift * up * up; transform.rotation = Quaternion.Euler(Mathf.Sin(t * 1.7f) * 7f * up, t * 14f, Mathf.Cos(t * 1.3f) * 7f * up); if (k < 1f) return;
                Down = true; heap = ground + Quaternion.Euler(0, Random.Range(-60f, 60f), 0) * Vector3.forward * 1.75f; transform.SetPositionAndRotation(ground, Quaternion.Euler(0, transform.eulerAngles.y, 0)); SoundBank.PlayAt(SoundId.Boom, ground, .35f, 1.7f); for (int i = 0; i < 8; i++) Fx.Smoke(ground + Vector3.up * .1f, new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(.2f, .8f), Random.Range(-1.6f, 1.6f)), 1.1f, 1.8f); var box = gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = Vector3.up * .5f; box.size = new Vector3(1.5f, 1.1f, 1.5f); lid = gameObject.AddComponent<Handle>(); lid.prompt = "보급 상자를 연다"; lid.use = Open; return;
            }
            // 땅에 닿으면 낙하산이 옆으로 주저앉는다
            float rest = t - Fall; if (chute != null) { float f = Mathf.Clamp01(rest / 1.3f); chute.localScale = new Vector3(1f - .45f * f, 1f - .9f * f * f, 1f - .45f * f); chute.position = Vector3.Lerp(ground, heap, f * f); if (f >= 1f) { Destroy(chute.gameObject); chute = null; Drape(); } }
            if (Time.time > puff && opened < 0f) { puff = Time.time + .17f; Fx.Smoke(ground + Vector3.up * .8f, new Vector3(Random.Range(-.25f, .25f), Random.Range(1.5f, 2.3f), Random.Range(-.25f, .25f)), .8f, 3.4f, new Color(.42f, .78f, .36f, .5f)); }
            if (opened > 0f && Time.time - opened > 6f || opened < 0f && rest > Stay) Destroy(gameObject);
        }
        Vector3 heap; Mesh fallen;
        /// 구겨져 땅에 깔린 천: 땅의 높낮이를 따라가고 주름이 잡힌다
        void Drape()
        {
            const int A = 44, R = 12; float seed = Random.value * 90f; var v = new List<Vector3>(); var t = new List<int>(); for (int r = 0; r <= R; r++) for (int i = 0; i <= A; i++)
            {
                float a = i * Mathf.PI * 2f / A, k = r / (float)R, edge = 1.05f + .42f * Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.4f, Mathf.Sin(a) * 1.4f + 5f); Vector3 p = heap + new Vector3(Mathf.Cos(a) * 1.35f, 0, Mathf.Sin(a) * .95f) * (k * edge); float fold = Mathf.Abs(Mathf.PerlinNoise(p.x * 2.6f + seed, p.z * 2.1f) - .5f) * 2f, small = Mathf.PerlinNoise(p.x * 7f, p.z * 6f + seed); float up = (.05f + .30f * (1f - fold) * (1f - k * k) + .07f * small) * Mathf.Clamp01((1f - k) * 5f) + (r == R ? -.03f : .012f); Vector3 on = Physics.Raycast(new Vector3(p.x, ground.y + 1.6f, p.z), Vector3.down, out var h, 4f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? h.point : new Vector3(p.x, ground.y, p.z); v.Add(on + Vector3.up * up);
            }
            for (int r = 0; r < R; r++) for (int i = 0; i < A; i++) { int p = r * (A + 1) + i, q = p + A + 1; t.AddRange(new[] { p, p + 1, q, p + 1, q + 1, q }); }
            fallen = new Mesh { name = "깔린 낙하산" }; fallen.SetVertices(v); fallen.SetTriangles(t, 0); fallen.RecalculateNormals(); fallen.RecalculateBounds(); var g = new GameObject("깔린 낙하산"); g.transform.SetParent(transform, true); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); g.AddComponent<MeshFilter>().sharedMesh = fallen; g.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        }
        string Open() { if (opened > 0f) return null; opened = Time.time; lid.Open(false); SoundBank.PlayAt(SoundId.MagazineIn, ground, 1f, .7f); Roles.I.Refill(); Opened?.Invoke(); return null; }
        /// <summary>자동 시험과 촬영이 대신 연다</summary>
        public void Take() { if (Down) Open(); }
        /// <summary>아직 열지 않았는가</summary>
        public bool Waiting => opened < 0f;
        void OnDestroy() { if (I == this) I = null; if (cloth != null) Destroy(cloth); if (fallen != null) Destroy(fallen); }
    }
}
