using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 수류탄. 적의 것은 한자리에 오래 있으면 날아오고, 떨어진 뒤 잠깐 있다가 터지므로 보고 피할 수 있다.
    /// 내가 던진 것은 땅과 벽에 튀며 구르다가 터진다.
    /// </summary>
    public class Grenade : MonoBehaviour
    {
        public const float Radius = 6.5f, Damage = 85f; public static Grenade Live { get; private set; }
        Vector3 from, to; float born, flight, fuse, high; bool down;

        public static void Throw(Vector3 from, Vector3 to, Material look)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = "수류탄"; Destroy(g.GetComponent<Collider>()); g.transform.localScale = new Vector3(.085f, .11f, .085f); if (look != null) g.GetComponent<MeshRenderer>().sharedMaterial = look; var s = g.AddComponent<Grenade>();
            float d = Vector3.Distance(from, to); s.from = from; s.to = to; s.born = Time.time; s.flight = .75f + d * .026f; s.fuse = s.flight + 1.9f; s.high = 1.6f + d * .16f; g.transform.position = from; Live = s;
        }
        void OnDestroy() { if (Live == this) Live = null; }

        // ---------------------------------------------------------------- 내가 던진 것
        public const float Reach = 6f; Vector3 speed; bool mine, still; float knock;
        public static void Toss(Vector3 from, Vector3 speed, Material look)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); g.name = "던진 수류탄"; Destroy(g.GetComponent<Collider>()); g.transform.localScale = new Vector3(.085f, .11f, .085f); if (look != null) g.GetComponent<MeshRenderer>().sharedMaterial = look; var s = g.AddComponent<Grenade>(); s.mine = true; s.speed = speed; s.born = Time.time; s.fuse = 3.3f; g.transform.position = from;
        }
        /// <summary>한 걸음 날아간다. 땅이나 벽에 닿으면 튀고 참을 돌려준다. 던질 길을 미리 보여 줄 때도 이 셈을 쓴다</summary>
        internal static bool Move(ref Vector3 p, ref Vector3 speed, float dt, ref bool still, out float into)
        {
            speed += Physics.gravity * dt; Vector3 step = speed * dt; float l = step.magnitude; bool hit = Physics.Raycast(p, step / Mathf.Max(l, 1e-4f), out var at, l + .06f, Layers.WorldMask, QueryTriggerInteraction.Ignore); Vector3 n = at.normal, stop = at.point; Vector3 q = p + step; into = 0f;
            if (!hit && Field.I != null) { float floor = Field.I.Height(q); if (q.y < floor + .05f && q.y > floor - 1.2f) { hit = true; n = Vector3.up; stop = new Vector3(q.x, floor, q.z); } }
            if (hit) { into = -Vector3.Dot(speed, n); speed = Vector3.Reflect(speed, n) * .34f; q = stop + n * .06f; if (n.y > .6f && speed.magnitude < .7f) still = true; } p = q; return hit;
        }
        void Roll(float dt)
        {
            if (!still && dt > 0f)
            {
                Vector3 q = transform.position; if (Move(ref q, ref speed, dt, ref still, out float into) && into > 1.4f && Time.time > knock) { knock = Time.time + .12f; SoundBank.PlayAt(SoundId.Footstep, q, Mathf.Clamp01(into * .1f), 1.6f); }
                transform.position = q; transform.Rotate(620f * dt * Mathf.Clamp01(speed.magnitude * .2f), 340f * dt * Mathf.Clamp01(speed.magnitude * .2f), 0);
            }
            if (Time.time - born < fuse) return; var b = Battle.I; Vector3 e = transform.position; if (b != null) { if (Splash.Wet(ref e)) { Splash.Up(e, .6f); b.Boom(e, .55f, SoundId.Boom); } else { Fx.Explosion(e, .55f, .62f); b.Boom(e, .6f, SoundId.Boom); } int had = b.Kills; b.Blast(e, Reach, War.Me, 0); if (b.Kills - had >= 4) Feats.Earn("grenade"); b.Harm(e, Radius, Damage, .75f); } Destroy(gameObject);
        }

        void Update()
        {
            if (mine) { Roll(Time.deltaTime); return; } float t = Time.time - born; if (t < flight) { float k = t / flight; transform.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * high * k * (1f - k)); transform.Rotate(540f * Time.deltaTime, 300f * Time.deltaTime, 0); return; }
            if (!down) { down = true; transform.position = to + Vector3.up * .05f; SoundBank.PlayAt(SoundId.Footstep, to, .8f, 1.5f); } if (t < fuse) return;
            var b = Battle.I; var rig = b.mission.rig; Fx.Explosion(to, .55f, .62f); b.Boom(to, .55f, SoundId.Boom); b.Blast(to, 3.6f, -1); b.Harm(to, Radius, Damage);
            Destroy(gameObject);
        }
    }
}
