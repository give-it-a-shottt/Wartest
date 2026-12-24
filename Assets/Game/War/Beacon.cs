using UnityEngine;

namespace WayHome.War
{
    /// <summary>통신탑 꼭대기의 붉은 등. 어두워도 갈 곳을 알려 준다.</summary>
    public class Beacon : MonoBehaviour
    {
        public Light lamp; public Renderer bulb; MaterialPropertyBlock block; static readonly int glow = Shader.PropertyToID("_EmissionColor");
        void Update() { float t = Mathf.Repeat(Time.time, 2.6f), on = Mathf.Clamp01(t * 9f) * Mathf.Clamp01((1.25f - t) * 5f); lamp.intensity = 260f * on; block ??= new MaterialPropertyBlock(); block.SetColor(glow, new Color(1f, .06f, .03f) * (.4f + 26f * on)); bulb.SetPropertyBlock(block); }
    }
}
