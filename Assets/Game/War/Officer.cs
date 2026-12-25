using Unity.Mathematics;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 적의 지휘관. 무전기의 긴 안테나를 진 사람이 한 번에 한 명 있고, 눈에 들어오면 표시가 뜬다. 아군의 총에는 잘 쓰러지지 않는다.
    /// 플레이어가 쓰러뜨리면 둘레의 분대가 물러나 한동안 다시 나오지 못하고, 우리 쪽은 밀고 나간다.
    /// </summary>
    public class Officer : MonoBehaviour
    {
        /// <summary>몸이 버티는 정도. 내 총알은 이만큼 더 아프게 맞으므로 플레이어에게는 다른 사람과 같다</summary>
        public const float Tough = 4f; const float Around = 55f;
        public static Officer I { get; private set; }
        /// <summary>몇 번째 사람인가. 없으면 -1</summary>
        public int Who { get; private set; } = -1; public int Down { get; private set; }
        Operation host; Battle b; PlayerRig rig; float next, look, seen = -99f, tint; Vector3 last; Transform pole, flag; Material dark, cloth; bool told;

        public static void Begin(Operation m) { if (I != null) return; var o = new GameObject("적 지휘관").AddComponent<Officer>(); o.host = m; o.b = m.battle; o.rig = m.rig; o.next = Time.time + 16f; o.b.Laid += o.Fell; I = o; }
        /// <summary>눈에 띄었는가. 놓친 뒤에도 몇 초는 마지막 자리를 가리킨다</summary>
        public bool Marked(out Vector3 p) { p = last + Vector3.up * .75f; return Who >= 0 && Time.time - seen < 5f; }

        void Update()
        {
            if (b == null || !host.Fighting) { Show(false); return; }
            if (Who < 0) { if (Time.time > next) { next = Time.time + 3f; Pick(); } if (Who < 0) return; }
            var m = b.Men[Who]; if (m.alive == 0 || m.tint != tint) { Lose(); return; }
            Vector3 p = Field.I.On(m.pos.x, m.pos.y, m.lift); bool up = m.speed > .5f || m.kneel == 0; float h = up ? 1.30f : m.kneel == 1 ? .86f : .34f; Quaternion q = Quaternion.Euler(0, m.yaw * Mathf.Rad2Deg, 0) * Quaternion.Euler(m.kneel == 2 && !up ? -58f : -7f, 0, 5f + 2.5f * Mathf.Sin(Time.time * (m.speed > .5f ? 9f : 1.7f))); Show(true); pole.SetPositionAndRotation(p + Vector3.up * h + Quaternion.Euler(0, m.yaw * Mathf.Rad2Deg, 0) * new Vector3(.12f, 0, -.17f), q); flag.localRotation = Quaternion.Euler(0, 18f * Mathf.Sin(Time.time * 3.1f), 0);
            if (Time.time < look) return; look = Time.time + .2f; Vector3 eye = rig.controller.cam.transform.position; float far = Vector3.Distance(eye, p); if (far > 190f || p.z < rig.transform.position.z - 60f && far > 60f) { if (Time.time - seen > 12f) Lose(); return; }
            Vector3 v = rig.controller.cam.WorldToViewportPoint(p + Vector3.up); if (v.z < 0f || v.x < .06f || v.x > .94f || v.y < .06f || v.y > .92f || far > Mathf.Lerp(150f, 62f, Weather.Murk) || !b.Visible(Who, eye, out _)) return; last = p + Vector3.up * (up ? 1.75f : m.kneel == 1 ? 1.3f : .6f); seen = Time.time;
            if (told || !rig.CanAct) return; told = true; host.Shout("이하람: 안테나 진 사람 보여요? 저 사람이 지휘관이에요."); if (Flow.Chosen("note_officer") == 0 && !rig.inputs.simulated) { Flow.Record("note_officer", 1); Hud.Hint("지휘관을 쓰러뜨리면 둘레의 적이 물러난다", 7f); }
        }
        /// 플레이어 앞쪽 45~125 m의 분대에서 한 사람을 고른다
        void Pick()
        {
            if (host.Here.task == Operation.Task.Hunt || Time.timeSinceLevelLoad < 10f) return; var men = b.Men; int half = men.Length / 2, best = -1; float score = 1e9f; Vector3 me = rig.transform.position; for (int k = 0; k < 60; k++)
            {
                int i = half + Random.Range(0, half); var m = men[i]; var q = b.Squads[i / War.PerSquad]; if (m.alive == 0 || m.guard != 0 || m.lift > .1f || q.post == 1 || q.alive < 5) continue; float d = math.distance(m.pos, new float2(me.x, me.z)); if (d < 45f || d > 125f || m.pos.y < me.z + 8f) continue; float s = Mathf.Abs(d - 75f) + Mathf.Abs(m.pos.x - me.x) * .5f; if (s < score) { score = s; best = i; }
            }
            if (best < 0) return; var one = men[best]; one.hp = Tough; men[best] = one; tint = one.tint; Who = best; seen = -99f; if (pole == null) Make();
        }
        void Lose() { Who = -1; next = Time.time + Random.Range(18f, 30f) * Today.Often; Show(false); }
        void Show(bool on) { if (pole != null && pole.gameObject.activeSelf != on) pole.gameObject.SetActive(on); }
        /// 누군가 쓰러졌다. 지휘관이고 내가 쓰러뜨렸으면 둘레가 무너진다
        void Fell(Death d)
        {
            if (Who < 0 || d.team != 1 || d.tint != tint || math.distance(d.pos, b.Men[Who].pos) > .6f) return; Lose(); if (d.by != War.Me) return; Down++; next = Time.time + Random.Range(45f, 70f) * Today.Often; int n = b.Rout(d.pos, Around, 24f, 10f); SoundBank.Play2D(SoundId.HitHead, .8f); FindAnyObjectByType<BattleHud>()?.Tell($"지휘관을 쓰러뜨렸다      {n}개 분대가 물러난다", 4f); host.Shout("문태식: 지휘관이 쓰러졌다! 저놈들 물러난다, 밀어!"); if (Streak.I != null) Streak.I.Bonus("지휘관", 40); if (Down == 3) Feats.Earn("officer");
        }
        void Make()
        {
            dark = new Material(b.grenade); cloth = new Material(b.grenade); foreach (var m in new[] { dark, cloth }) { m.SetTexture("_BaseMap", null); m.SetTexture("_BumpMap", null); m.SetFloat("_Smoothness", .12f); m.SetFloat("_Metallic", 0f); m.SetFloat("_Cull", 0f); } dark.SetColor("_BaseColor", new Color(.035f, .037f, .035f)); cloth.SetColor("_BaseColor", new Color(.50f, .10f, .06f));
            pole = new GameObject("안테나").transform; pole.SetParent(transform, false); Piece(PrimitiveType.Cylinder, pole, dark, new Vector3(0, .62f, 0), new Vector3(.014f, .62f, .014f)); Piece(PrimitiveType.Cube, pole, dark, new Vector3(0, -.12f, 0), new Vector3(.24f, .30f, .11f)); flag = new GameObject("천").transform; flag.SetParent(pole, false); flag.localPosition = new Vector3(0, 1.12f, 0); Piece(PrimitiveType.Cube, flag, cloth, new Vector3(0, 0, -.13f), new Vector3(.006f, .15f, .26f));
        }
        static void Piece(PrimitiveType t, Transform parent, Material m, Vector3 at, Vector3 size) { var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m; }
        void OnDestroy() { if (I == this) I = null; if (b != null) b.Laid -= Fell; if (dark != null) Destroy(dark); if (cloth != null) Destroy(cloth); }
    }
}
