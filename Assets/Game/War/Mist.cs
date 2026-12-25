using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 연막이 깔리는 동안 안개를 짙게 덧씌운다. 해, 조명탄, 날씨가 쓰는 값은 건드리지 않도록 그릴 때만 바꾸고 다음 장면이 오기 전에 되돌린다.
    /// </summary>
    [DefaultExecutionOrder(600)] public class Mist : MonoBehaviour
    {
        float thickSet, thick; Color toneSet, tone; bool on;
        void Update() => Back();
        void Back() { if (!on) return; on = false; if (RenderSettings.fogDensity == thickSet) RenderSettings.fogDensity = thick; if (RenderSettings.fogColor == toneSet) RenderSettings.fogColor = tone; Shader.SetGlobalFloat("_FogSpan", RenderSettings.fogDensity); }
        void LateUpdate()
        {
            float v = Mathf.Clamp01(Weather.Veil / .75f); if (v <= 0f) return; if (on) Back(); on = true; thick = RenderSettings.fogDensity; tone = RenderSettings.fogColor; float lum = tone.grayscale; bool dark = lum < .14f;
            RenderSettings.fogDensity = Mathf.Lerp(thick, Mathf.Max(thick, dark ? .026f : .0235f), v); RenderSettings.fogColor = Color.Lerp(tone, dark ? tone * 1.35f : new Color(1f, .99f, .96f) * (lum * 1.12f), v); thickSet = RenderSettings.fogDensity; toneSet = RenderSettings.fogColor; Shader.SetGlobalFloat("_FogSpan", thickSet);
        }
        void OnDestroy() => Back();
    }
}
