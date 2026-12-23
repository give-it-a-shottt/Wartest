using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    /// <summary>생활관 형광등. 전기가 끊기면 깜빡이다 꺼지고 비상등이 켜진다.</summary>
    public class PowerLine : MonoBehaviour
    {
        static readonly int Emission = Shader.PropertyToID("_EmissionColor"), RoomGlow = Shader.PropertyToID("_RoomGlow");
        public Light[] lamps;
        [Tooltip("형광등 기구가 들어 있는 건물들")] public Renderer[] fixtures;
        public GameObject emergency;
        public Color tubeColor = new Color(3.2f, 3.6f, 3.8f);
        [Tooltip("등은 아래만 비춘다. 천장은 바닥에서 되비친 빛처럼 고르게 밝힌다.")] public Color ceilingColor = new Color(.38f, .415f, .425f);

        public bool On { get; private set; }
        float[] full;
        readonly List<Material> tubes = new List<Material>();
        AudioSource hum;

        void Awake()
        {
            full = System.Array.ConvertAll(lamps, l => l.intensity);
            foreach (var r in fixtures)                       // 이 물체만 쓰는 재질로 나눠 켜고 끈다
            {
                var all = r.sharedMaterials;
                for (int i = 0; i < all.Length; i++) if (all[i].name == "TubeLit") tubes.Add(all[i] = new Material(all[i]));
                r.sharedMaterials = all;
            }
        }

        void OnDestroy() { foreach (var t in tubes) Destroy(t); Shader.SetGlobalColor(RoomGlow, Color.clear); }

        public void Set(bool on)
        {
            StopAllCoroutines();
            On = on; Glow(on ? 1f : 0f); emergency.SetActive(!on);
            if (on && hum == null) hum = SoundBank.Loop(SoundId.Hum, lamps[0].transform.parent, .22f, 3f);
            if (hum != null) hum.volume = on ? .22f : 0f;
        }

        void Glow(float k)
        {
            for (int i = 0; i < lamps.Length; i++) { lamps[i].intensity = full[i] * k; lamps[i].enabled = k > 0f; }
            Shader.SetGlobalColor(RoomGlow, ceilingColor * k);
            foreach (var t in tubes) t.SetColor(Emission, tubeColor * k);
        }

        public void Fail() { StopAllCoroutines(); StartCoroutine(Failing()); }

        IEnumerator Failing()
        {
            foreach (var (level, seconds) in new[] { (.25f, .07f), (.9f, .12f), (.1f, .05f), (.7f, .35f), (0f, .10f), (.5f, .06f), (.15f, .22f), (.4f, .05f) })
            { Glow(level); if (hum != null) hum.volume = .3f * level; yield return new WaitForSeconds(seconds); }
            SoundBank.PlayAt(SoundId.PowerDown, transform.position, .9f, 1f);
            Glow(0f); if (hum != null) hum.volume = 0f; On = false;
            yield return new WaitForSeconds(2.2f);
            emergency.SetActive(true);
            SoundBank.PlayAt(SoundId.PhoneTap, emergency.transform.position, .5f, 1f);
        }
    }
}
