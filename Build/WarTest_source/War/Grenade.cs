using UnityEngine;

namespace WayHome.War
{
    /// <summary>적이 던진 수류탄. 한자리에 오래 있으면 날아온다. 떨어진 뒤 잠깐 있다가 터지므로 보고 피할 수 있다.</summary>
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

        void Update()
        {
            float t = Time.time - born; if (t < flight) { float k = t / flight; transform.position = Vector3.Lerp(from, to, k) + Vector3.up * (4f * high * k * (1f - k)); transform.Rotate(540f * Time.deltaTime, 300f * Time.deltaTime, 0); return; }
            if (!down) { down = true; transform.position = to + Vector3.up * .05f; SoundBank.PlayAt(SoundId.Footstep, to, .8f, 1.5f); } if (t < fuse) return;
            var b = Battle.I; var rig = b.mission.rig; Vector3 p = to + Vector3.up * .35f, chest = rig.ChestPosition; float d = Vector3.Distance(p, chest); Fx.Explosion(to, .55f, .62f); SoundBank.PlayAt(SoundId.Boom, to, .95f, 1.25f); rig.controller.Shake(Mathf.Clamp01(1f - d / 22f) * .9f); b.Blast(to, 3.6f, -1);
            // 교통호나 물건 뒤에 있으면 파편을 피한다
            if (d < Radius && rig.CanAct && (!Physics.Linecast(p, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore) || !Physics.Linecast(p, rig.EyePosition, Layers.WorldMask, QueryTriggerInteraction.Ignore))) b.Wound(Damage * (1f - d / Radius) + 8f, to);
            Destroy(gameObject);
        }
    }
}
