using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    public enum SoundId
    {
        PlayerShot, EnemyShot, DryFire, MagazineOut, MagazineIn, HitBody, HitHead, Impact, Whizz,
        Footstep, Hurt, Bandage, Pickup, PhoneBuzz, PhoneTap, FarBlast
    }

    /// <summary>프로토타입용 임시 소리. 전부 코드로 합성하며, 총성은 나중에 실제 음원으로 바꾼다.</summary>
    [DefaultExecutionOrder(-150)]
    public class SoundBank : MonoBehaviour
    {
        const int Rate = 44100;
        [NoAutoStaticsCleanup] static SoundBank I;

        readonly Dictionary<SoundId, AudioClip[]> clips = new Dictionary<SoundId, AudioClip[]>();
        AudioSource flat;
        AudioSource[] pool;
        int next;
        System.Random rng;

        void Awake()
        {
            I = this;
            rng = new System.Random(7);
            flat = gameObject.AddComponent<AudioSource>();
            flat.spatialBlend = 0f;
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++)
            {
                var source = new GameObject("소리").AddComponent<AudioSource>();
                source.transform.SetParent(transform);
                source.spatialBlend = 1f; source.minDistance = 4f; source.maxDistance = 140f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                pool[i] = source;
            }
            Add(SoundId.PlayerShot, 4, .55f, t => Noise(t, 60f) * 1.1f + Noise(t, 11f) * .42f + Thump(t, 120f, 42f, 20f) * 1.1f, .75f);
            Add(SoundId.EnemyShot, 4, .6f, t => Noise(t, 75f) * .9f + Noise(t, 9f) * .32f + Thump(t, 165f, 70f, 26f) * .7f, .6f);
            Add(SoundId.DryFire, 1, .06f, t => Noise(t, 160f) * .5f + Tone(t, 2100f, 120f) * .3f, .9f);
            Add(SoundId.MagazineOut, 1, .16f, t => Noise(t, 70f) * .4f + Click(t, .07f, 900f) * .6f, .7f);
            Add(SoundId.MagazineIn, 1, .3f, t => Click(t, 0f, 520f) + Click(t, .15f, 1300f) * .8f, .8f);
            Add(SoundId.HitBody, 2, .12f, t => Thump(t, 190f, 80f, 40f) + Noise(t, 70f) * .3f, .5f);
            Add(SoundId.HitHead, 1, .2f, t => Tone(t, 1750f, 26f) * .5f + Noise(t, 90f) * .4f, 1f);
            Add(SoundId.Impact, 4, .18f, t => Noise(t, 45f) * .7f + Thump(t, 260f, 120f, 45f) * .4f, .55f);
            Add(SoundId.Whizz, 3, .16f, t => Noise(t, 0f) * Mathf.Exp(-Mathf.Pow((t - .06f) / .03f, 2f)) * .7f, .95f);
            Add(SoundId.Footstep, 4, .14f, t => Noise(t, 42f) * .5f + Thump(t, 95f, 55f, 38f) * .6f, .22f);
            Add(SoundId.Hurt, 2, .3f, t => Thump(t, 110f, 48f, 15f) + Noise(t, 26f) * .3f, .25f);
            Add(SoundId.Bandage, 1, 1.4f, t => Noise(t, 0f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 14f)), 3f) * .3f, .5f);
            Add(SoundId.Pickup, 1, .22f, t => Click(t, 0f, 1500f) * .6f + Click(t, .06f, 1900f) * .5f + Click(t, .11f, 1300f) * .4f, .9f);
            Add(SoundId.PhoneBuzz, 1, .75f, t => (t % .4f < .26f ? 1f : 0f) * (Mathf.Sin(t * 2f * Mathf.PI * 155f) > 0 ? .3f : -.3f), .3f);
            Add(SoundId.PhoneTap, 1, .05f, t => Tone(t, 1250f, 90f) * .5f, 1f);
            Add(SoundId.FarBlast, 3, 2.6f, t => Noise(t, 1.7f) * Mathf.Clamp01(t * 12f) + Thump(t, 52f, 26f, 2.4f) * .8f, .035f);
        }

        void OnDestroy() { if (I == this) I = null; }

        float Noise(float t, float decay) => ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-decay * t);
        static float Tone(float t, float hz, float decay) => Mathf.Sin(2f * Mathf.PI * hz * t) * Mathf.Exp(-decay * t);
        static float Thump(float t, float from, float to, float decay) =>
            Mathf.Sin(2f * Mathf.PI * (to * t + (from - to) * (1f - Mathf.Exp(-18f * t)) / 18f)) * Mathf.Exp(-decay * t);
        float Click(float t, float at, float hz) => t < at ? 0f : Noise(t - at, 130f) * .6f + Tone(t - at, hz, 95f) * .5f;

        /// <param name="brightness">1이면 그대로, 낮을수록 먹먹하다</param>
        void Add(SoundId id, int variants, float seconds, System.Func<float, float> wave, float brightness)
        {
            var list = new AudioClip[variants];
            for (int v = 0; v < variants; v++)
            {
                int n = (int)(seconds * Rate);
                var data = new float[n];
                float low = 0f, peak = .001f;
                for (int i = 0; i < n; i++)
                {
                    low += (wave(i / (float)Rate) - low) * brightness;
                    data[i] = low * Mathf.Clamp01((n - i) / (Rate * .01f));
                    peak = Mathf.Max(peak, Mathf.Abs(data[i]));
                }
                for (int i = 0; i < n; i++) data[i] *= .85f / peak;
                list[v] = AudioClip.Create($"{id}_{v}", n, 1, Rate, false);
                list[v].SetData(data, 0);
            }
            clips[id] = list;
        }

        AudioClip Pick(SoundId id) { var list = clips[id]; return list[Random.Range(0, list.Length)]; }

        public static void Play2D(SoundId id, float volume)
        {
            if (I != null) I.flat.PlayOneShot(I.Pick(id), volume);
        }

        public static void PlayAt(SoundId id, Vector3 position, float volume)
        {
            if (I == null) return;
            var source = I.pool[I.next];
            I.next = (I.next + 1) % I.pool.Length;
            source.transform.position = position;
            source.pitch = Random.Range(.93f, 1.07f);
            source.clip = I.Pick(id);
            source.volume = volume;
            source.Play();
        }
    }
}
