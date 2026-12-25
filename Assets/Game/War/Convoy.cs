using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 흰 천을 단 피란 차들. 북쪽에서 내려와 두 편 사이를 지나 남쪽으로 빠져나간다. 버려진 차와 잔해를 피해 그때그때 길을 찾는다.
    /// 앞에 사람이 있으면 멈춰서 경적을 울린다.
    /// </summary>
    public class Convoy : MonoBehaviour
    {
        sealed class Car { public Transform body; public float at, speed; public AudioSource engine; }
        readonly List<Car> cars = new(); readonly List<Vector2> way = new(); readonly List<float> mile = new(); PlayerRig rig; Battle battle; float honk; float3[] rooms;
        /// <summary>맨 앞 차와 맨 뒤 차의 자리 (z). 아직 떠나지 않았으면 아주 멀다</summary>
        public float Head => cars.Count == 0 ? 999f : Spot(cars[0].at).y; public float Tail => cars.Count == 0 ? -999f : Spot(cars[^1].at).y; public Vector3 Middle => cars.Count == 0 ? default : cars[cars.Count / 2].body.position; public bool Gone { get; private set; }

        public static Convoy Send(Operation m, GameObject look, Vector2 from, Vector2 to, int n)
        {
            if (look == null) return null; var c = new GameObject("피란 차").AddComponent<Convoy>(); c.rig = m.rig; c.battle = m.battle; if (!c.Plan(from, to)) { Debug.LogWarning("[피란 차] 길을 찾지 못했다"); Destroy(c.gameObject); return null; }
            for (int i = 0; i < n; i++) { var g = Instantiate(look, c.transform); g.SetActive(true); g.name = "피란 차"; var car = new Car { body = g.transform, at = 14f + (n - 1 - i) * 11f }; car.engine = SoundBank.Loop(SoundId.Engine, g.transform, .35f, 6f); if (car.engine != null) { car.engine.pitch = Random.Range(1.3f, 1.5f); car.engine.maxDistance = 120f; } c.cars.Add(car); c.Seat(car); } c.rooms = new float3[n * 2]; return c;
        }

        /// 2 m 칸으로 나눠 가장 짧은 길을 찾는다. 물건에 가까운 칸은 멀게 친다
        bool Plan(Vector2 from, Vector2 to)
        {
            const float Cell = 1.5f; const int W = 22; float x0 = -15.75f, z0 = Mathf.Min(from.y, to.y) - 3f; int H = Mathf.CeilToInt((Mathf.Abs(from.y - to.y) + 6f) / Cell); var cost = new float[W * H]; for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
            {
                Vector3 p = Field.I.On(x0 + x * Cell, z0 + z * Cell, 1.15f); const QueryTriggerInteraction No = QueryTriggerInteraction.Ignore; cost[z * W + x] = Physics.CheckSphere(p, 1.05f, Layers.WorldMask, No) ? 60f : Physics.CheckSphere(p, 1.6f, Layers.WorldMask, No) ? 9f : Physics.CheckSphere(p + Vector3.up * .8f, 2.3f, Layers.WorldMask, No) ? 2.2f : 1f;
            }
            int At(Vector2 p) => Mathf.Clamp(Mathf.RoundToInt((p.y - z0) / Cell), 0, H - 1) * W + Mathf.Clamp(Mathf.RoundToInt((p.x - x0) / Cell), 0, W - 1); int a = At(from), b = At(to); var far = new float[W * H]; var back = new int[W * H]; System.Array.Fill(far, 1e9f); var open = new SortedSet<(float, int)>(); far[a] = 0; back[a] = -1; open.Add((0, a));
            while (open.Count > 0)
            {
                var (d, k) = open.Min; open.Remove(open.Min); if (k == b) break; int kx = k % W, kz = k / W; for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { if (dx == 0 && dz == 0) continue; int nx = kx + dx, nz = kz + dz; if (nx < 0 || nz < 0 || nx >= W || nz >= H) continue; int n = nz * W + nx; float to_ = d + (dx != 0 && dz != 0 ? 1.45f : dx != 0 ? 1.6f : 1f) * cost[n]; if (to_ >= far[n]) continue; open.Remove((far[n], n)); far[n] = to_; back[n] = k; open.Add((to_, n)); }
            }
            if (far[b] > 1e8f) return false; var raw = new List<Vector2>(); for (int k = b; k >= 0; k = back[k]) raw.Add(new(x0 + k % W * Cell, z0 + k / W * Cell)); raw.Reverse(); for (int pass = 0; pass < 6; pass++) for (int i = 1; i < raw.Count - 1; i++) raw[i] = (raw[i - 1] + raw[i] * 2f + raw[i + 1]) / 4f;
            float sum = 0; for (int i = 0; i < raw.Count; i++) { if (i > 0) sum += Vector2.Distance(raw[i - 1], raw[i]); way.Add(raw[i]); mile.Add(sum); } return true;
        }
        Vector2 Spot(float s) { int k = mile.BinarySearch(s); if (k < 0) k = ~k; if (k <= 0) return way[0]; if (k >= way.Count) return way[^1]; return Vector2.Lerp(way[k - 1], way[k], Mathf.InverseLerp(mile[k - 1], mile[k], s)); }
        void Seat(Car c) { Vector2 f = Spot(c.at + 1.4f), r = Spot(c.at - 1.4f); Vector3 a = Field.I.On(f.x, f.y), b = Field.I.On(r.x, r.y); c.body.SetPositionAndRotation((a + b) / 2f, Quaternion.LookRotation(a - b)); }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f || Gone) return; Vector3 me = rig.transform.position; for (int i = 0; i < cars.Count; i++)
            {
                var c = cars[i]; Vector3 d = me - c.body.position; float along = Vector3.Dot(d, c.body.forward), side = Mathf.Abs(Vector3.Dot(d, c.body.right)); bool stop = along > 0f && along < 6.2f && side < 1.7f && !rig.Held; if (stop && Time.time > honk) { honk = Time.time + 2.5f; SoundBank.PlayAt(SoundId.Alert, c.body.position, .5f, .6f); }
                float want = stop ? 0f : i > 0 && cars[i - 1].at - c.at < 8.5f ? 0f : 6.2f; c.speed = Mathf.MoveTowards(c.speed, want, dt * (want < c.speed ? 9f : 2.4f)); c.at += c.speed * dt; Seat(c); rooms[i * 2] = new float3(c.body.position.x + c.body.forward.x * 1.2f, c.body.position.z + c.body.forward.z * 1.2f, 1.7f); rooms[i * 2 + 1] = new float3(c.body.position.x - c.body.forward.x * 1.2f, c.body.position.z - c.body.forward.z * 1.2f, 1.7f);
            }
            battle.shut = rooms; if (cars[^1].at < mile[^1] - 1f && cars[0].at < mile[^1] + 60f) return; Gone = true; battle.shut = new float3[0]; foreach (var c in cars) Destroy(c.body.gameObject); cars.Clear();
        }
    }
}
