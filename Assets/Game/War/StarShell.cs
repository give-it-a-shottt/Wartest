using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 조명탄. 낙하산에 매달려 흔들리며 내려오는 동안 비탈 전체가 드러나고, 꺼지면 달빛만 남는다.
    /// 어두울 때는 적이 플레이어를 가까이에서만 본다. 이 물건이 없는 전장은 늘 밝은 것으로 친다.
    /// </summary>
    public class StarShell : MonoBehaviour
    {
        public static StarShell I { get; private set; }
        /// <summary>어두운 정도 (0~1)</summary>
        public static float Dark => I == null ? 0f : 1f - Mathf.Clamp01(I.Power * 1.8f);
        /// <summary>가장 밝은 조명탄의 세기 (0~1)</summary>
        public float Power { get; private set; }
        /// <summary>저절로 계속 쏘아 올린다. 장면에서는 끈다</summary>
        [System.NonSerialized] public bool auto = true; [System.NonSerialized] public float gap = 15f, last = 27f;
        public Daylight sky; public PlayerRig rig; sealed class Star { public Vector3 from, at; public float born, burn, seed, on, next; public bool popped; }
        readonly List<Star> up = new(); float next; ParticleSystem glow, smoke; int shot;

        void Awake() { I = this; next = Time.time + 4f; }
        void OnDestroy() { if (I == this) I = null; }
        void Start() { var fx = FindAnyObjectByType<Fx>(); glow = Flare.Make(transform, "조명탄 빛", Flare.Round(fx.particleMaterial), Color.white, .07f, false); smoke = Flare.Make(transform, "조명탄 연기", fx.softMaterial, new Color(.75f, .72f, .66f, .34f), 7f, true); Fx.Animate(smoke, 8, true, true); smoke.Play(); }

        /// <summary>그 자리 위로 쏘아 올린다. 1.7초 뒤에 켜져서 burn초 동안 탄다</summary>
        public void Launch(Vector3 over, float burn, bool now = false) { over.y = Field.I.Height(over); up.Add(new Star { from = over, born = Time.time - (now ? 1.7f : 0f), burn = burn, seed = Random.value * 9f, popped = now }); if (!now) SoundBank.PlayFar(SoundId.FarGun, over + Vector3.back * 60f, .55f, 1.5f, 40f); }
        public void Clear() { up.Clear(); next = Time.time + gap; }

        void Update()
        {
            float dt = Time.deltaTime, now = Time.time; if (dt <= 0f || sky == null) return;
            if (auto && up.Count == 0 && now > next && Operation.I != null) { Vector3 me = rig.transform.position; next = now + last + gap * Random.Range(.8f, 1.2f); shot++; Launch(new Vector3(Mathf.Clamp(me.x + (shot % 2 == 0 ? 1f : -1f) * Random.Range(22f, 52f), -120f, 120f), 0f, me.z + Random.Range(14f, 48f)), last); }
            Vector3 middle = default; float sum = 0f, top = 0f;      // 여럿이 떠 있으면 밝기로 섞은 자리에서 비춘다. 가장 밝은 것만 고르면 빛의 방향이 이리저리 튄다
            for (int i = up.Count - 1; i >= 0; i--)
            {
                var s = up[i]; float t = now - s.born; if (t > 1.7f + s.burn) { up.RemoveAt(i); if (up.Count == 0) next = Mathf.Max(next, now + gap * .8f); continue; }
                if (t < 1.7f) { s.on = 0f; float k = t / 1.7f; s.at = s.from + new Vector3(0, 112f * (1f - (1f - k) * (1f - k)), -26f * (1f - k)); if (now > s.next) { s.next = now + .03f; glow.Emit(new ParticleSystem.EmitParams { position = s.at, startSize = .9f, startLifetime = .12f, startColor = new Color(1f, .75f, .45f, .8f), applyShapeToPosition = false }, 1); } continue; }
                if (!s.popped) { s.popped = true; SoundBank.PlayFar(SoundId.FarBlast, s.at, .5f, 1.75f, 60f); }
                float b = t - 1.7f, fade = Mathf.Clamp01((s.burn - b) / 4.5f); s.on = Mathf.Clamp01(b * 3.5f) * fade * (1f - (1.25f - fade * .25f) * .10f * Mathf.PerlinNoise(now * 9f, s.seed)); if (fade < 1f) s.on *= .82f + .18f * Mathf.PerlinNoise(now * 16f, s.seed + 3f);
                s.at = s.from + new Vector3(Mathf.Sin(now * .8f + s.seed) * 4f + b * .7f, 112f - b * 2.05f, Mathf.Cos(now * .63f + s.seed) * 3f + b * .3f); float w = s.on * s.on + 1e-5f; middle += s.at * w; sum += w; top = Mathf.Max(top, s.on);
                if (now < s.next) continue; s.next = now + .025f; void Dot(float size, Color c) => glow.Emit(new ParticleSystem.EmitParams { position = s.at, startSize = size, startColor = c, applyShapeToPosition = false }, 1);
                Dot(46f * s.on, new Color(1f, .86f, .62f, .16f)); Dot(13f * s.on, new Color(1f, .92f, .74f, .7f)); Dot(4.4f, Color.white); Dot(3f, Color.white); if (Random.value < .16f) smoke.Emit(new ParticleSystem.EmitParams { position = s.at + Vector3.up * 2f, startSize = 9f, velocity = Vector3.up * 1.4f, applyShapeToPosition = false }, 1);
            }
            Power = top; sky.Star(sum > 0f ? middle / sum : Vector3.up, View, Power);
        }
        /// 그림자의 방향을 재는 자리: 보고 있는 쪽의 땅
        Vector3 View { get { var c = Camera.main; Vector3 p = c == null ? rig.transform.position : c.transform.position + Vector3.ProjectOnPlane(c.transform.forward, Vector3.up).normalized * 34f; return Field.I.On(p.x, p.z); } }
    }
}
