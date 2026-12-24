using UnityEngine;

namespace WayHome
{
    /// <summary>지평선의 포격: 먼저 번쩍이고 몇 초 뒤에 소리가 온다.</summary>
    public class DistantWar : MonoBehaviour
    {
        public Light sky; [Tooltip("연기 기둥이 선 하늘")] public Material dusk;
        public Vector2 interval = new Vector2(7f, 18f);
        float nextFlash, soundAt = -1f, glow;
        Vector3 soundFrom;

        /// <summary>이야기에서 직접 하늘을 밝힌다.</summary>
        public void Glow(float level) { if (!enabled) sky.intensity = level; else glow = level; }

        void OnEnable() { nextFlash = Time.time + 4f; if (dusk != null) RenderSettings.skybox = dusk; }
        void OnDisable() { soundAt = -1f; glow = 0f; if (sky != null) sky.intensity = 0f; }

        void Update()
        {
            if (Time.time >= nextFlash)
            {
                nextFlash = Time.time + Random.Range(interval.x, interval.y);
                float angle = Random.Range(-60f, 60f);
                sky.transform.rotation = Quaternion.Euler(12f, angle + 180f, 0);
                soundFrom = transform.position + Quaternion.Euler(0, angle, 0) * Vector3.forward * 60f;
                soundAt = Time.time + Random.Range(1.6f, 3.2f);
                glow = Random.Range(.5f, 1.1f);
            }
            if (soundAt > 0f && Time.time >= soundAt) { soundAt = -1f; SoundBank.PlayAt(SoundId.FarBlast, soundFrom, 1f); }
            glow = Mathf.MoveTowards(glow, 0f, Time.deltaTime * 2.6f);
            sky.intensity = glow * (Random.value > .25f ? 1f : .4f);
        }
    }
}
