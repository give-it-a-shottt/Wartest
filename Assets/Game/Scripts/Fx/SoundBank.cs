using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    public enum SoundId
    {
        PlayerShot, EnemyShot, DryFire, MagazineOut, MagazineIn, HitBody, HitHead, Impact, Whizz,
        Footstep, Hurt, Bandage, Pickup, PhoneBuzz, PhoneTap, FarBlast,
        Alert, Hum, PowerDown, Boom, Rattle, RadioStatic, Siren, Whistle, Wind, Ringing,
        SniperShot, HeavyShot, Rocket, Cannon, FarGun, ShellOver, Bolt, Engine, Heart, FootHard, Drone, Jet
    }

    /// <summary>게임의 모든 효과음. Resources/Sounds/<이름>에 녹음한 소리가 있으면 그것을, 없으면 코드로 합성한 소리를 쓴다.</summary>
    [DefaultExecutionOrder(-150)]
    public class SoundBank : MonoBehaviour
    {
        const int Rate = 44100;
        [NoAutoStaticsCleanup] static SoundBank I;

        readonly Dictionary<SoundId, AudioClip[]> clips = new Dictionary<SoundId, AudioClip[]>();
        /// <summary>발밑이 아스팔트나 시멘트인가: 발소리가 달라진다</summary>
        [NoAutoStaticsCleanup] public static bool Hard;
        public static void Step(float volume) => Play2D(Hard ? SoundId.FootHard : SoundId.Footstep, volume);
        AudioSource flat;
        AudioSource[] pool; AudioLowPassFilter[] veil; Transform ear;
        int next;
        System.Random rng;

        void Awake()
        {
            I = this; Hard = false;
            rng = new System.Random(7);
            flat = gameObject.AddComponent<AudioSource>();
            flat.spatialBlend = 0f;
            pool = new AudioSource[40]; veil = new AudioLowPassFilter[pool.Length];
            for (int i = 0; i < pool.Length; i++)
            {
                var source = new GameObject("소리").AddComponent<AudioSource>();
                source.transform.SetParent(transform);
                source.spatialBlend = 1f; source.minDistance = 4f; source.maxDistance = 140f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                pool[i] = source; veil[i] = source.gameObject.AddComponent<AudioLowPassFilter>(); veil[i].cutoffFrequency = 22000f;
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
            Add(SoundId.FootHard, 4, .12f, t => Noise(t, 60f) * .6f + Thump(t, 130f, 70f, 45f) * .5f, .5f);
            Add(SoundId.Hurt, 2, .3f, t => Thump(t, 110f, 48f, 15f) + Noise(t, 26f) * .3f, .25f);
            Add(SoundId.Bandage, 1, 1.4f, t => Noise(t, 0f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 14f)), 3f) * .3f, .5f);
            Add(SoundId.Pickup, 1, .22f, t => Click(t, 0f, 1500f) * .6f + Click(t, .06f, 1900f) * .5f + Click(t, .11f, 1300f) * .4f, .9f);
            Add(SoundId.PhoneBuzz, 1, .75f, t => (t % .4f < .26f ? 1f : 0f) * (Mathf.Sin(t * 2f * Mathf.PI * 155f) > 0 ? .3f : -.3f), .3f);
            Add(SoundId.PhoneTap, 1, .05f, t => Tone(t, 1250f, 90f) * .5f, 1f);
            Add(SoundId.FarBlast, 3, 2.6f, t => Noise(t, 1.7f) * Mathf.Clamp01(t * 12f) + Thump(t, 52f, 26f, 2.4f) * .8f, .035f);

            // 재난문자 알림은 실제 경보음을 흉내 내지 않고 새로 지었다: 두 음이 엇갈려 세 번 운다
            Add(SoundId.Alert, 1, 1.05f, t => t % .35f < .27f ? (Square(t, t % .35f < .13f ? 740f : 988f) * .5f + Square(t, 172f) * .22f) : 0f, .42f);
            Add(SoundId.PowerDown, 1, 1.1f, t => Click(t, 0f, 340f) * 1.3f + Mathf.Sin(2f * Mathf.PI * (120f * t - 48f * t * t)) * Mathf.Exp(-3.2f * t) * .5f, .5f);
            Add(SoundId.Boom, 2, 3.6f, t => Noise(t, 26f) * .9f + Noise(t, 1.5f) * 1.3f * Mathf.Clamp01(t * 25f) + Thump(t, 78f, 27f, 1.9f) * 1.1f, .085f);
            Add(SoundId.Rattle, 2, 1.7f, t => Noise(t, 1.9f) * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 61f + Mathf.Sin(t * 23f) * 1.7f)), 9f) + Tone(t, 2350f, 5f) * .10f, .7f);
            Add(SoundId.RadioStatic, 3, .9f, t => Noise(t, 0f) * (.35f + .3f * Mathf.Sin(t * 37f) * Mathf.Sin(t * 13f)) * Mathf.Clamp01((.9f - t) * 14f) + (t < .06f ? Square(t, 610f) * .2f : 0f), .5f);
            Add(SoundId.Whistle, 1, 1.9f, t => (Mathf.Sin(2f * Mathf.PI * (1500f * t - 270f * t * t)) * .55f + Noise(t, 0f) * .22f) * Mathf.Pow(t / 1.9f, 1.6f), .75f);
            Add(SoundId.Ringing, 1, 5f, t => (Mathf.Sin(2f * Mathf.PI * 3150f * t) + Mathf.Sin(2f * Mathf.PI * 3158f * t) * .6f) * Mathf.Clamp01(t * 9f) * Mathf.Exp(-.75f * t), 1f);
            // 다른 무기와 대포
            Add(SoundId.SniperShot, 3, 1.5f, t => Noise(t, 48f) * 1.2f + Noise(t, 5.5f) * .40f + Thump(t, 105f, 34f, 13f) * 1.3f, .62f);
            Add(SoundId.HeavyShot, 4, .5f, t => Noise(t, 52f) * 1.1f + Noise(t, 13f) * .40f + Thump(t, 104f, 46f, 22f) * 1.2f, .56f);
            Add(SoundId.Rocket, 2, 1.7f, t => Noise(t, 30f) * 1.1f + Thump(t, 90f, 32f, 9f) + Noise(t, 2.4f) * .55f * Mathf.Clamp01(t * 30f), .34f);
            Add(SoundId.Cannon, 3, 2.8f, t => Noise(t, 22f) * 1.2f + Noise(t, 2.6f) * .8f * Mathf.Clamp01(t * 40f) + Thump(t, 92f, 30f, 3.4f) * 1.5f, .13f);
            Add(SoundId.FarGun, 4, 3.2f, t => Noise(t, 2.1f) * Mathf.Clamp01(t * 16f) * .9f + Thump(t, 60f, 24f, 2.2f) * 1.1f + (t > .16f ? Thump(t - .16f, 48f, 25f, 2.6f) * .5f : 0f), .045f);
            Add(SoundId.ShellOver, 3, 2.4f, t => Noise(t, 0f) * Mathf.Exp(-Mathf.Pow((t - 1.15f) / .52f, 2f)) * (1f + .25f * Mathf.Sin(t * 31f)), .11f);
            Add(SoundId.Jet, 1, 6f, t => { float e = t < 1.45f ? Mathf.Exp(-Mathf.Pow((t - 1.45f) / .42f, 2f)) : .25f * Mathf.Exp(-(t - 1.45f) * 4f) + .75f * Mathf.Exp(-(t - 1.45f) * .85f); return (Noise(t, 0f) * (1f + .5f * Mathf.Sin(2f * Mathf.PI * 23f * t) * Mathf.Sin(2f * Mathf.PI * 7.3f * t)) + Mathf.Sin(2f * Mathf.PI * 46f * t) * .30f) * e; }, .20f);
            Add(SoundId.Bolt, 1, .62f, t => Click(t, .0f, 760f) * .7f + Click(t, .17f, 1100f) + Click(t, .43f, 640f) * .9f + Noise(t, 9f) * .05f, .8f);
            Add(SoundId.Heart, 1, .5f, t => Thump(t, 62f, 38f, 17f) + (t > .19f ? Thump(t - .19f, 54f, 34f, 19f) * .7f : 0f), .25f);
            AddLoop(SoundId.Engine, 2f, t => { float r = 0f; for (int k = 1; k < 8; k++) r += Mathf.Sin(2f * Mathf.PI * 27f * k * t + k * k) / k * (k % 2 == 0 ? .7f : 1f); return r * (.75f + .25f * Mathf.Sin(2f * Mathf.PI * 13.5f * t)) + (Mathf.Sin(2f * Mathf.PI * 9f * t) > .55f ? .25f : 0f) * Mathf.Sin(2f * Mathf.PI * 410f * t); }, .5f, .10f);
            AddLoop(SoundId.Drone, 2f, t => { float r = 0f; for (int j = 0; j < 4; j++) { float f = 168f + j * 5.5f + (j == 2 ? 2f : 0f); for (int k = 1; k < 9; k++) r += Mathf.Sin(2f * Mathf.PI * f * k * t + j * 1.7f + k * k * .6f) / Mathf.Pow(k, .75f); } return r * (.86f + .14f * Mathf.Sin(2f * Mathf.PI * 3f * t)); }, .5f, .55f);
            // 이어서 도는 소리: 끝과 시작이 맞물리게 주기를 정수로 둔다
            AddLoop(SoundId.Hum, 2f, t => Mathf.Sin(2f * Mathf.PI * 120f * t) * .6f + Mathf.Sin(2f * Mathf.PI * 240f * t) * .3f + Mathf.Sin(2f * Mathf.PI * 360f * t) * .16f, .012f, .5f);
            AddLoop(SoundId.Siren, 8f, t => { float w = .5f - .5f * Mathf.Cos(2f * Mathf.PI * t / 8f); return Mathf.Sin(SirenPhase(t)) * .6f + Mathf.Sin(2f * SirenPhase(t)) * .22f * w; }, .02f, .16f);
            AddLoop(SoundId.Wind, 6f, t => 0f, 1f, .012f);
        }

        static float Square(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t) > 0f ? 1f : -1f;
        /// 낮은 음에서 높은 음으로 올라갔다 내려오는 소리의 위상 (8초에 한 번, 정수 바퀴)
        static float SirenPhase(float t) => 2f * Mathf.PI * (405f * t - 105f * (8f / (2f * Mathf.PI)) * Mathf.Sin(2f * Mathf.PI * t / 8f));

        /// <summary>끊기지 않고 되풀이되는 소리. 앞뒤 0.4초를 겹쳐 이음매를 없앤다.</summary>
        void AddLoop(SoundId id, float seconds, System.Func<float, float> wave, float noise, float brightness)
        {
            int n = (int)(seconds * Rate), fold = (int)(.4f * Rate);
            var raw = new float[n + fold]; float low = 0f, peak = .001f;
            for (int i = 0; i < raw.Length; i++) { low += (wave(i % n / (float)Rate) + ((float)rng.NextDouble() * 2f - 1f) * noise - low) * brightness; raw[i] = low; }
            var data = new float[n];
            for (int i = 0; i < n; i++) { float k = Mathf.Clamp01(i / (float)fold); data[i] = i < fold ? raw[i] * k + raw[n + i] * (1f - k) : raw[i]; peak = Mathf.Max(peak, Mathf.Abs(data[i])); }
            for (int i = 0; i < n; i++) data[i] *= .8f / peak;
            var clip = AudioClip.Create($"{id}", n, 1, Rate, false); clip.SetData(data, 0);
            clips[id] = new[] { clip };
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
            var real = Resources.LoadAll<AudioClip>($"Sounds/{id}"); if (real.Length > 0) { clips[id] = real; return; }      // 녹음한 소리가 있으면 그것을 쓴다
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

        /// <summary>멀리까지 들리는 큰 소리. 거리에 따라 소리가 늦게 닿는 것은 부르는 쪽이 정한다.</summary>
        public static void PlayFar(SoundId id, Vector3 position, float volume, float pitch, float near)
        {
            if (I == null) return; PlayAt(id, position, volume, pitch); var s = I.pool[(I.next + I.pool.Length - 1) % I.pool.Length]; s.minDistance = near; s.maxDistance = 900f;
        }

        AudioClip Pick(SoundId id) { var list = clips[id]; return list[Random.Range(0, list.Length)]; }

        public static void Play2D(SoundId id, float volume)
        {
            if (I != null) I.flat.PlayOneShot(I.Pick(id), volume);
        }

        public static void PlayAt(SoundId id, Vector3 position, float volume) => PlayAt(id, position, volume, Random.Range(.93f, 1.07f));

        /// <summary>되풀이되는 소리를 parent 자리에 붙인다. spatial이 0이면 어디서나 똑같이 들린다. 음량은 돌려준 소리로 조절한다.</summary>
        public static AudioSource Loop(SoundId id, Transform parent, float volume, float minDistance, float spatial = 1f)
        {
            if (I == null) return null;
            var source = new GameObject($"소리: {id}").AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.clip = I.Pick(id); source.loop = true; source.volume = volume; source.spatialBlend = spatial;
            source.minDistance = minDistance; source.maxDistance = 200f; source.rolloffMode = AudioRolloffMode.Logarithmic; source.dopplerLevel = 0f;
            source.Play();
            return source;
        }

        public static void PlayAt(SoundId id, Vector3 position, float volume, float pitch)
        {
            if (I == null) return;
            var source = I.pool[I.next];
            // 멀수록 높은 소리가 공기에 먼저 묻힌다
            if (I.ear == null) { var l = FindAnyObjectByType<AudioListener>(); I.ear = l != null ? l.transform : I.transform; } float away = Vector3.Distance(I.ear.position, position); I.veil[I.next].cutoffFrequency = Mathf.Lerp(1500f, 21000f, Mathf.Exp(-away / 85f));
            I.next = (I.next + 1) % I.pool.Length;
            source.transform.position = position; source.minDistance = 4f; source.maxDistance = 140f;
            source.pitch = pitch;
            source.clip = I.Pick(id);
            source.volume = volume;
            source.Play();
        }
    }
}
