using System.Collections.Generic;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>보급 상자. 모든 무기의 탄과 수류탄을 채우고 붕대를 두 개까지 준다. 앞쪽 상자는 그 고비를 넘어야 열린다.</summary>
    public class Supply : MonoBehaviour, IInteractable
    {
        public int opens; static readonly List<Supply> all = new();
        public bool Open => Operation.I == null || Operation.I.Stock >= opens;
        void OnEnable() => all.Add(this); void OnDisable() => all.Remove(this);
        public string Prompt => Open ? "보급 받기 (탄약, 수류탄, 붕대)" : "아직 적의 자리다";
        public string Interact(PlayerRig rig) { if (!Open) return null; Roles.I.Refill(); if (rig.vitals.Bandages < 2) rig.vitals.SetBandages(2); SoundBank.Play2D(SoundId.Pickup, .7f); return "탄약과 수류탄, 붕대를 채웠다."; }
        public static Supply Closest(Vector3 p) { Supply best = null; float near = 1e9f; foreach (var s in all) { float d = (s.transform.position - p).sqrMagnitude; if (s.Open && d < near) { near = d; best = s; } } return best; }
        /// <summary>가까운 순서로 열린 상자를 담는다. 화면에 자리를 표시할 때 쓴다</summary>
        public static int Around(Vector3 p, Supply[] into, float far)
        {
            int n = 0; foreach (var s in all) { if (!s.Open) continue; float d = (s.transform.position - p).sqrMagnitude; if (d > far * far) continue; int k = n < into.Length ? n++ : into.Length; while (k > 0 && (into[k - 1].transform.position - p).sqrMagnitude > d) { if (k < into.Length) into[k] = into[k - 1]; k--; } if (k < into.Length) into[k] = s; } return n;
        }
    }

    /// <summary>함께 나아가자는 초록 신호탄. 솟아올라 흔들리며 천천히 떨어진다.</summary>
    public class Flare : MonoBehaviour
    {
        ParticleSystem glow, smoke; Light lamp; float born; Vector3 from; float next;
        public static void Launch(Vector3 ground) { var f = new GameObject("신호탄").AddComponent<Flare>(); f.from = ground; f.born = Time.time; f.transform.position = ground; SoundBank.PlayAt(SoundId.FarBlast, ground, .6f, 1.7f); }
        internal static ParticleSystem Make(Transform parent, string name, Material material, Color color, float life, bool grow)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>(); ps.transform.SetParent(parent, false); ps.Stop(); var main = ps.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSpeed = 0; main.startLifetime = life; main.startColor = color; main.maxParticles = 400; var e = ps.emission; e.enabled = false; var s = ps.shape; s.enabled = false;
            var over = ps.sizeOverLifetime; over.enabled = true; over.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, grow ? .3f : 1f, 1, grow ? 1f : .2f)); var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.6f, .4f), new GradientAlphaKey(0, 1) }); fade.color = g; ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = material; ps.Play(); return ps;
        }
        /// 가장자리로 갈수록 옅어지는 둥근 빛
        static Material round; internal static Material Round(Material like)
        {
            if (round != null) return round; const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float r = new Vector2(x + .5f - N / 2, y + .5f - N / 2).magnitude / (N / 2); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1f - r), 2.2f))); } tex.Apply(); round = new Material(like) { name = "신호탄 빛" }; round.SetTexture("_BaseMap", tex); round.mainTexture = tex; return round;
        }
        void Start()
        {
            var fx = FindAnyObjectByType<Fx>(); glow = Make(transform, "불빛", Round(fx.particleMaterial), new Color(.55f, 1f, .5f, .9f), .16f, false); smoke = Make(transform, "연기 꼬리", fx.softMaterial, new Color(.62f, .70f, .60f, .5f), 6f, true); Fx.Animate(smoke, 8, true, true); smoke.Play();
            lamp = gameObject.AddComponent<Light>(); lamp.type = LightType.Point; lamp.color = new Color(.45f, 1f, .42f); lamp.range = 95f; lamp.intensity = 0; lamp.shadows = LightShadows.None;
        }
        void Update()
        {
            float t = Time.time - born; if (t > 17f) { Destroy(gameObject); return; } float up = t < 2.4f ? Mathf.Sin(t / 2.4f * Mathf.PI * .5f) * 78f : 78f - (t - 2.4f) * 2.6f; transform.position = from + new Vector3(Mathf.Sin(t * .7f) * 1.6f + t * .5f, up, t * .35f); float on = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((15f - t) / 2f) * Random.Range(.82f, 1f); lamp.intensity = on * 420f;
            if (Time.time < next || on <= 0f) return; next = Time.time + .03f; Vector3 p = transform.position; glow.Emit(new ParticleSystem.EmitParams { position = p, startSize = 13f * on, applyShapeToPosition = false }, 1); glow.Emit(new ParticleSystem.EmitParams { position = p, startSize = 5f, startColor = Color.white, applyShapeToPosition = false }, 1); if (Random.value < .55f) smoke.Emit(new ParticleSystem.EmitParams { position = p, startSize = 5f, applyShapeToPosition = false }, 1);
        }
    }
}
