using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WayHome.War
{
    /// <summary>
    /// 자유 전투와 버티기의 날씨. 비는 하늘을 낮추고 땅을 적시며 멀리 보지 못하게 하고, 안개는 70 m 밖을 지운다. 병사들의 눈도 똑같이 어두워진다.
    /// 해와 안개는 밤과 조명탄도 건드리므로, 그쪽이 정한 값 위에 장면마다 덧씌운다.
    /// </summary>
    [DefaultExecutionOrder(500)] public class Weather : MonoBehaviour
    {
        public static readonly string[] Names = { "맑음", "비", "안개" }; public const int Rain = 1, Fog = 2;
        static Weather I; public int kind; Daylight day; Light sun; Camera cam; Material sky, given; readonly List<Material> soaked = new();
        /// <summary>눈앞이 가려지는 정도 (0 맑음, 1 짙은 안개)</summary>
        public static float Murk => Mathf.Max(Veil, I == null ? 0f : I.kind == Fog ? 1f : .22f);
        /// <summary>싸움터에 깔린 연막의 짙기. 전투를 시작할 때 걷힌다</summary>
        public static float Veil;
        public static void Begin(Operation m)
        {
            int k = Flow.Free == null ? 0 : Flow.Free.sky; if (k == 0 || I != null) return; I = new GameObject("날씨").AddComponent<Weather>(); I.kind = k; I.sun = m.battle.sun != null ? m.battle.sun.GetComponent<Light>() : RenderSettings.sun; I.cam = m.rig.controller.cam;
        }

        // ---------------------------------------------------------------- 하늘과 안개
        Color fogSet, fogFrom; float thickSet, thickFrom, sunSet, sunFrom, bolt; bool dark, ready; Light flash; SphericalHarmonicsL2 aroundSet, aroundFrom;
        IEnumerator Start()
        {
            yield return null; day = FindAnyObjectByType<Daylight>(); ready = true; if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break; if (kind == Rain) { Shower(); Soak(); }
        }
        void LateUpdate()
        {
            if (!ready) return; dark = day != null && day.Night; bool rain = kind == Rain;
            // 남이 바꾼 값이면 새 바탕으로 삼고, 내가 써 둔 값이면 그대로 둔다
            if (RenderSettings.fogDensity != thickSet) thickFrom = RenderSettings.fogDensity; RenderSettings.fogDensity = thickSet = rain ? Mathf.Max(thickFrom * 2.1f, .0055f) : dark ? .021f : .024f; Shader.SetGlobalFloat("_FogSpan", thickSet);
            if (RenderSettings.fogColor != fogSet) fogFrom = RenderSettings.fogColor; float lum = fogFrom.grayscale; Color grey = new(.94f, 1f, 1.07f); Color to = rain ? grey * (dark ? lum * .55f : lum * .46f) : dark ? Color.Lerp(fogFrom, grey * lum, .5f) * 1.25f : grey * (lum * .92f); to.a = 1f; RenderSettings.fogColor = fogSet = to + new Color(.30f, .33f, .40f) * bolt * (dark ? .5f : .8f);
            if (sun != null) { if (sun.intensity != sunSet) sunFrom = sun.intensity; sun.intensity = sunSet = sunFrom * (dark ? (rain ? .65f : .55f) : rain ? .13f : .16f); }
            if (!dark) { if (RenderSettings.ambientProbe != aroundSet) aroundFrom = RenderSettings.ambientProbe; var p = aroundFrom; for (int k = 0; k < 9; k++) { float g = (p[0, k] + p[1, k] + p[2, k]) / 3f; float s = rain ? .92f : .95f; p[0, k] = Mathf.Lerp(p[0, k], g * .95f, .8f) * s; p[1, k] = Mathf.Lerp(p[1, k], g, .8f) * s; p[2, k] = Mathf.Lerp(p[2, k], g * 1.06f, .8f) * s; } RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = p; aroundSet = RenderSettings.ambientProbe; }
            if (!dark) RenderSettings.reflectionIntensity = rain ? .70f : .75f;
            if (kind == Fog) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = fogSet; }
            else { if (RenderSettings.skybox != sky) { given = RenderSettings.skybox; if (sky != null) Destroy(sky); sky = new Material(given); if (!dark) sky.SetColor("_Tint", new Color(.50f, .50f, .50f, .5f)); RenderSettings.skybox = sky; } sky.SetFloat("_Exposure", given.GetFloat("_Exposure") * (dark ? .8f : .62f) * (1f + 2.2f * bolt)); }
            if (rain) Storm();
        }
        float nextBolt = 12f, second; bool struck;
        void Storm()
        {
            if (flash == null) { flash = new GameObject("번개").AddComponent<Light>(); flash.transform.SetParent(transform); flash.type = LightType.Directional; flash.shadows = LightShadows.None; flash.color = new Color(.80f, .88f, 1f); flash.intensity = 0f; flash.transform.rotation = Quaternion.Euler(62f, 30f, 0); nextBolt = Time.time + Random.Range(9f, 16f); }
            bolt *= Mathf.Exp(-9f * Time.deltaTime); if (bolt < .01f) bolt = 0f; if (struck && Time.time > second) { struck = false; bolt = 1f; } if (Time.time > nextBolt) { nextBolt = Time.time + Random.Range(16f, 38f); bolt = Random.Range(.45f, .8f); struck = Random.value < .6f; second = Time.time + Random.Range(.12f, .3f); float far = Random.Range(1.2f, 4.5f); StartCoroutine(Thunder(far)); } flash.enabled = bolt > 0f; flash.intensity = bolt * (dark ? 1.1f : 1.6f);
        }
        IEnumerator Thunder(float far) { yield return new WaitForSeconds(far); Vector3 p = cam.transform.position + Quaternion.Euler(0, Random.Range(0, 360f), 0) * new Vector3(0, 22f, 30f); SoundBank.PlayAt(SoundId.FarBlast, p, .9f / far + .25f, Random.Range(.42f, .52f)); }

        // ---------------------------------------------------------------- 빗줄기, 튀는 물, 젖은 땅, 빗소리
        ParticleSystem drops, splash; AudioSource hiss; AudioLowPassFilter dull; AudioClip noise; float nextLook, roof; static readonly RaycastHit[] hits = new RaycastHit[1];
        void Shower()
        {
            var fx = FindAnyObjectByType<Fx>(); var look = fx.particleMaterial; Color tone = dark ? new Color(.38f, .44f, .56f, .30f) : new Color(.78f, .82f, .87f, .34f);
            drops = Make("빗줄기", look, 3000, out var main, out var emission); main.startLifetime = new ParticleSystem.MinMaxCurve(.62f, .8f); main.startSize = new ParticleSystem.MinMaxCurve(.0055f, .0115f); main.startSpeed = 0f; main.startColor = tone; emission.enabled = true; emission.rateOverTime = 3400f; var shape = drops.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 15f; shape.radiusThickness = .86f; shape.rotation = new Vector3(90f, 0, 0);
            var v = drops.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(1.4f, 2.2f); v.y = new ParticleSystem.MinMaxCurve(-19f, -16f); v.z = new ParticleSystem.MinMaxCurve(-.9f, -.3f); var r = drops.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .034f; r.lengthScale = 1f; r.maxParticleSize = .5f;
            splash = Make("튀는 물", look, 260, out main, out _); main.startLifetime = .14f; main.startSize = .05f; main.startColor = tone; r = splash.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .03f; r.lengthScale = 1f; drops.Play(); splash.Play();
            const int Rate = 22050, N = Rate * 4, Tail = Rate / 2; var raw = new float[N + Tail]; var rnd = new System.Random(3); float a = 0, b = 0; for (int i = 0; i < raw.Length; i++) { float w = (float)rnd.NextDouble() * 2f - 1f; a += (w - a) * .55f; b += (w - b) * .06f; raw[i] = (a - b) * .20f + b * .34f; if (rnd.Next(420) == 0) { int len = 40 + rnd.Next(90); float amp = .10f + .16f * (float)rnd.NextDouble(), step = .25f + .5f * (float)rnd.NextDouble(); for (int k = 0; k < len && i + k < raw.Length; k++) raw[i + k] += amp * Mathf.Sin(k * step) * (1f - k / (float)len); } }
            var data = new float[N]; for (int i = 0; i < N; i++) { float k = i < Tail ? i / (float)Tail : 1f; data[i] = Mathf.Clamp(raw[i] * Mathf.Sqrt(k) + (i < Tail ? raw[N + i] * Mathf.Sqrt(1f - k) : 0f), -1f, 1f); } noise = AudioClip.Create("비", N, 1, Rate, false); noise.SetData(data, 0);
            var ear = new GameObject("빗소리"); ear.transform.SetParent(transform); hiss = ear.AddComponent<AudioSource>(); hiss.clip = noise; hiss.loop = true; hiss.spatialBlend = 0f; hiss.volume = 0f; hiss.Play(); dull = ear.AddComponent<AudioLowPassFilter>(); dull.cutoffFrequency = 9000f;
        }
        ParticleSystem Make(string name, Material m, int most, out ParticleSystem.MainModule main, out ParticleSystem.EmissionModule emission)
        {
            var p = new GameObject(name).AddComponent<ParticleSystem>(); p.transform.SetParent(transform); p.Stop(); main = p.main; main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = most; emission = p.emission; emission.enabled = false; var s = p.shape; s.enabled = false; var r = p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; return p;
        }
        void Update()
        {
            if (drops == null) return; Vector3 eye = cam.transform.position; if (Time.time > nextLook) { nextLook = Time.time + .2f; roof = Physics.RaycastNonAlloc(eye, Vector3.up, hits, 40f, Layers.WorldMask, QueryTriggerInteraction.Ignore) > 0 ? 1f : 0f; var s = drops.shape; s.radiusThickness = roof > 0f ? .55f : .86f; }
            Vector3 ahead = cam.transform.forward; ahead.y = 0; drops.transform.position = eye + new Vector3(-1.1f, 8.5f, .3f) + ahead * 4f; hiss.volume = Mathf.MoveTowards(hiss.volume, !GameSession.IsPlaying ? .08f : roof > 0f ? .20f : .34f, Time.unscaledDeltaTime * .5f); dull.cutoffFrequency = Mathf.MoveTowards(dull.cutoffFrequency, roof > 0f ? 1500f : 9000f, Time.unscaledDeltaTime * 14000f); if (Time.deltaTime <= 0f) return;
            for (int k = 0; k < 7; k++) { Vector2 o = Random.insideUnitCircle * 9f; Vector3 p = eye + ahead * 5f + new Vector3(o.x, 0f, o.y); if (Physics.RaycastNonAlloc(p + Vector3.up * 5f, Vector3.down, hits, 12f, Layers.WorldMask, QueryTriggerInteraction.Ignore) == 0) continue; for (int j = 0; j < 2; j++) splash.Emit(new ParticleSystem.EmitParams { position = hits[0].point + Vector3.up * .02f, velocity = new Vector3(Random.Range(-.7f, .7f), Random.Range(.8f, 1.7f), Random.Range(-.7f, .7f)), startSize = Random.Range(.012f, .024f), startLifetime = Random.Range(.08f, .16f), applyShapeToPosition = false }, 1); }
        }
        /// 땅은 셰이더가 적시고, 보도와 지붕 같은 딱딱한 것은 재질을 베껴 어둡고 매끄럽게 한다
        void Soak()
        {
            Shader.SetGlobalFloat("_Rain", 1f); var made = new Dictionary<Material, Material>(); string[] hard = { "Paver", "Concrete", "Granite", "CityStone", "Apron", "CarPaint", "Road", "Roof" };
            foreach (var r in FindObjectsByType<MeshRenderer>()) { var ms = r.sharedMaterials; bool any = false; for (int k = 0; k < ms.Length; k++) { var m = ms[k]; if (m == null || !m.HasProperty("_Smoothness") || !System.Array.Exists(hard, h => m.name.Contains(h))) continue; if (!made.TryGetValue(m, out var wet)) { wet = new Material(m); bool paint = m.name.Contains("Paint"); wet.SetFloat("_Smoothness", Mathf.Lerp(m.GetFloat("_Smoothness"), .92f, .55f)); if (wet.HasProperty("_BaseColor")) { Color c = m.GetColor("_BaseColor"); float d = paint ? .85f : .62f; wet.SetColor("_BaseColor", new Color(c.r * d, c.g * d, c.b * d, c.a)); } made[m] = wet; soaked.Add(wet); } ms[k] = wet; any = true; } if (any) r.sharedMaterials = ms; }
        }
        void OnDestroy() { if (I == this) I = null; Shader.SetGlobalFloat("_Rain", 0f); if (sky != null) Destroy(sky); if (noise != null) Destroy(noise); foreach (var m in soaked) Destroy(m); }
    }
}
