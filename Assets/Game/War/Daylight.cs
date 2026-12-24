using UnityEngine;
using UnityEngine.Rendering;

namespace WayHome.War
{
    /// <summary>전장의 때. 장면은 낮은 해로 만들어 두고, 이야기에 따라 밤으로 바꾼다. 하늘, 해(달), 안개, 둘레의 빛을 함께 바꾼다.</summary>
    public class Daylight : MonoBehaviour
    {
        public Light sun; Material sky, night; Color sunColor, fog; float sunPower, density; Quaternion sunTurn; SphericalHarmonicsL2 around; bool ready; public bool Night { get; private set; } /// <summary>싸움이 끝난 밤: 포화가 번쩍이지 않는다</summary>
        public bool Calm;
        Light flash; float power, nextFlash, bright1; Color nightFog; SphericalHarmonicsL2[] probes;
        /// 배우는 구워 둔 탐침의 빛을 받는다. 밤에는 그것도 함께 어둡고 푸르게 한다
        void Probes(float r, float g, float b) { var l = LightmapSettings.lightProbes; if (l == null || l.count == 0) return; probes ??= l.bakedProbes; var p = (SphericalHarmonicsL2[])probes.Clone(); for (int i = 0; i < p.Length; i++) for (int k = 0; k < 9; k++) { p[i][0, k] *= r; p[i][1, k] *= g; p[i][2, k] *= b; } l.bakedProbes = p; }

        void Keep() { if (ready) return; ready = true; sky = RenderSettings.skybox; sunColor = sun.color; sunPower = sun.intensity; sunTurn = sun.transform.rotation; fog = RenderSettings.fogColor; density = RenderSettings.fogDensity; around = RenderSettings.ambientProbe; }
        void OnDestroy() { if (night != null) Destroy(night); if (ready) Shader.SetGlobalFloat("_Dim", 0f); if (Night) Probes(1f, 1f, 1f); }

        public void Day() { Keep(); if (Night) Probes(1f, 1f, 1f); Night = false; RenderSettings.skybox = sky; sun.color = sunColor; sun.intensity = sunPower; sun.transform.rotation = sunTurn; RenderSettings.fogColor = fog; RenderSettings.fogDensity = density; RenderSettings.ambientProbe = around; RenderSettings.ambientIntensity = 1f; RenderSettings.reflectionIntensity = 1f; Shader.SetGlobalFloat("_FogSpan", density); Shader.SetGlobalFloat("_Dim", 0f); }

        /// <summary>달밤. bright는 1이 보름달쯤이고, glow는 불타는 들판이 먼 공기를 붉게 물들이는 정도이다.</summary>
        public void Dark(float bright = 1f, float glow = .4f)
        {
            Keep(); Probes(.26f * bright, .32f * bright, .46f * bright); Night = true; if (night == null) night = new Material(sky); night.SetFloat("_Exposure", .15f * bright); night.SetColor("_Tint", new Color(.30f, .40f, .60f, .5f)); night.SetFloat("_Rotation", 140f); RenderSettings.skybox = night;
            sun.color = new Color(.52f, .66f, 1f); sun.intensity = .80f * bright; sun.transform.rotation = Quaternion.Euler(33f, 208f, 0); bright1 = bright; nightFog = new Color(.050f, .068f, .110f) * bright + new Color(.170f, .080f, .030f) * glow; RenderSettings.fogColor = nightFog; RenderSettings.fogDensity = density * .8f; Shader.SetGlobalFloat("_FogSpan", density * .8f); Shader.SetGlobalFloat("_Dim", 1f);
            var p = around; for (int k = 0; k < 9; k++) { float g = (around[0, k] + around[1, k] + around[2, k]) / 3f * .24f * bright; p[0, k] = g * .55f; p[1, k] = g * .78f; p[2, k] = g * 1.35f; } RenderSettings.ambientMode = AmbientMode.Custom; RenderSettings.ambientProbe = dim = p; moon = 1f; lit = false; star = default; RenderSettings.reflectionIntensity = .12f * bright;
            if (flash == null) { flash = new GameObject("포화").AddComponent<Light>(); flash.transform.SetParent(transform); flash.type = LightType.Point; flash.range = 420f; flash.shadows = LightShadows.None; flash.color = new Color(1f, .66f, .36f); flash.intensity = 0f; }
        }

        SphericalHarmonicsL2 dim; float moon = 1f; bool lit;
        /// <summary>조명탄이 떠 있는 동안 그 빛이 달을 대신한다. 그림자가 불빛을 따라 돈다. power 0이면 달로 돌아간다</summary>
        public void Star(Vector3 at, Vector3 focus, float power)
        {
            if (!Night) return; if (!lit) { if (power <= 0f && moon >= 1f) return; }
            lit = power > 0f; var p = dim; float up = 1f + 1.9f * power; for (int k = 0; k < 9; k++) { p[0, k] *= up * (1f + .55f * power); p[1, k] *= up; p[2, k] *= up * (1f - .35f * power); } RenderSettings.ambientProbe = p; star = new Color(.150f, .135f, .110f) * (power * .30f);
            if (lit) { moon = 0f; sun.transform.rotation = Quaternion.LookRotation((focus - at).normalized); sun.color = new Color(1f, .93f, .79f); sun.intensity = 1.35f * power; return; }
            moon = Mathf.MoveTowards(moon, 1f, Time.deltaTime / 1.6f); sun.color = new Color(.52f, .66f, 1f); sun.transform.rotation = Quaternion.Euler(33f, 208f, 0); sun.intensity = .80f * bright1 * moon;
        }
        Color star;

        /// 밤의 전장은 쉬지 않고 번쩍인다: 골짜기 위의 빛 하나가 자리를 옮겨 가며 켜졌다 꺼지고, 안개도 함께 붉어진다
        void Update()
        {
            if (flash == null) return; flash.enabled = Night; if (!Night) return; power *= Mathf.Exp(-6.5f * Time.deltaTime);
            if (Calm) power = 0f; else if (Time.time > nextFlash) { nextFlash = Time.time + (Random.value < .4f ? Random.Range(.05f, .16f) : Random.Range(.25f, 1.1f)); power = Mathf.Max(power, Random.Range(.35f, 1f)); flash.transform.position = new Vector3(Random.Range(-170f, 170f), 34f, Random.Range(-20f, 130f)); }
            flash.intensity = 9000f * power * bright1; RenderSettings.fogColor = nightFog + star + new Color(.130f, .068f, .028f) * (power * bright1);
        }
    }
}
