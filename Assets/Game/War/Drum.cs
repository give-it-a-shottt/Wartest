using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 붉은 기름 드럼통. 쏘거나 곁에서 무엇이 터지면 터지고, 옆의 드럼통도 이어서 터진다. 병사들은 이것을 엄폐물로 여기고 뒤에 숨는다.
    /// 자리는 싸움터마다 미리 골라 두었다(빈 땅이고, 전차가 다니는 길이 아니고, 고비의 시작점에서 떨어진 곳).
    /// </summary>
    public class Drum : MonoBehaviour, IShot
    {
        public const float Wide = .75f; const float Reach = 7.5f; static readonly List<Drum> all = new(); public static int Left => all.Count; bool gone; Vector2 spot;
        public static Vector2[] Spots(Field.Map map) => map switch { Field.Map.Valley => valley, Field.Map.City => city, Field.Map.Pass => pass, Field.Map.River => river, _ => new Vector2[0] };
        static readonly Vector2[]
            valley = { new(1.9f, -7.4f), new(-26.2f, 12.3f), new(6.8f, 4.1f), new(-22.8f, -28.2f), new(-36.8f, 8.8f), new(36.6f, 69.8f), new(18.7f, 67.2f), new(28.7f, 82.0f), new(37.6f, 92.4f), new(47.7f, 82.4f), new(5.7f, 142.2f), new(16.3f, 150.0f), new(-10.5f, 158.4f), new(-7.4f, 140.8f), new(33.0f, 127.1f), new(-23.4f, -92.8f), new(13.3f, -81.1f), new(-3.9f, -56.0f), new(1.7f, -34.8f) },
            city = { new(-8.5f, -54.3f), new(-22.3f, -69.9f), new(29.5f, -50.8f), new(-13.0f, -43.4f), new(-11.8f, -66.5f), new(45.3f, -38.5f), new(45.1f, 18.7f), new(72.2f, -7.8f), new(31.0f, -26.7f), new(30.2f, 22.6f), new(-2.3f, 64.4f), new(-14.0f, 66.1f), new(-1.1f, 6.1f), new(17.2f, 23.4f), new(-22.4f, 107.8f), new(-21.4f, 130.4f), new(-7.4f, 79.9f), new(37.4f, -114.3f), new(-21.5f, -125.8f), new(-13.8f, -136.0f), new(-31.1f, -96.4f), new(35.5f, -98.0f), new(-5.7f, 108.3f) },
            pass = { new(-41.7f, -67.8f), new(4.4f, -78.9f), new(-32.5f, -31.1f), new(23.2f, -47.1f), new(4.5f, -53.0f), new(33.9f, 27.7f), new(-17.0f, 26.5f), new(-3.7f, 36.0f), new(-10.7f, -9.2f), new(-11.2f, 54.3f), new(19.1f, 74.6f), new(36.5f, 93.1f), new(22.3f, 95.8f), new(24.9f, 52.5f), new(-29.7f, 99.4f), new(-1.6f, -115.5f), new(-7.4f, -154.8f), new(-14.5f, -125.1f), new(-12.9f, -136.9f), new(-21.6f, -155.3f) },
            river = { new(37.5f, -102.8f), new(-20.5f, -117.4f), new(-17.1f, -99.8f), new(-21.5f, -129.5f), new(27.3f, -107.7f), new(3.6f, 13.8f), new(8.6f, -22.1f), new(-8.2f, 6.8f), new(-7.8f, -26.4f), new(-22.1f, -21.7f), new(2.4f, 85.1f), new(3.4f, 142.8f), new(7.8f, 95.8f), new(6.4f, 111.7f), new(-8.2f, 119.8f), new(-7.2f, 242.9f), new(7.2f, 230.2f), new(-7.5f, 204.6f), new(7.2f, 179.0f), new(6.6f, 202.7f), new(7.9f, 242.3f) };

        /// <summary>비어 있는 자리마다 다시 세운다. 플레이어 코앞에는 세우지 않는다</summary>
        public static void Stand(Field.Map map, Vector3? away = null)
        {
            var look = Resources.Load<GameObject>("OilDrum"); if (look == null) return; all.RemoveAll(d => d == null); int n = 0; foreach (var s in Spots(map))
            {
                n++; if (all.Exists(d => (d.spot - s).sqrMagnitude < .5f) || away is { } me && Vector2.Distance(s, new(me.x, me.z)) < 14f) continue; int many = 1 + n * 7 % 3; for (int k = 0; k < many; k++)
                {
                    float a = n * 1.9f + k * 2.2f; Vector2 at = s + (k == 0 ? Vector2.zero : new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .66f); if (k == 0 && Battle.I != null) Battle.I.Shelter(s, true); var g = Instantiate(look, Field.I.On(at.x, at.y), Quaternion.Euler(0, n * 77f + k * 140f, 0)); g.name = "기름 드럼통"; var c = g.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, .46f, 0); c.radius = .30f; c.height = .94f; var d = g.AddComponent<Drum>(); d.spot = s; all.Add(d);
                }
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => all.Clear();

        /// <summary>내 총알에 맞았다</summary>
        public void Shot(Vector3 way) => Go(War.Me);
        /// <summary>곁에서 무엇이 터졌다</summary>
        public static void Near(Vector3 p, float radius, int by) { for (int k = all.Count - 1; k >= 0; k--) { var d = all[k]; if (d != null && !d.gone && Vector3.Distance(d.transform.position, p) < radius) d.StartCoroutine(d.Later(Random.Range(.12f, .4f), by)); } }
        IEnumerator Later(float wait, int by) { if (gone) yield break; yield return new WaitForSeconds(wait); Go(by); }
        void Go(int by)
        {
            if (gone) return; gone = true; all.Remove(this); Vector3 p = transform.position; var b = Battle.I; foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false; if (b == null) { Destroy(gameObject); return; }
            Fx.Explosion(p + Vector3.up * .3f, .95f, 1.05f); b.Boom(p, .85f, SoundId.Boom); int had = b.Kills; b.Blast(p, Reach, by); if (by == War.Me && b.Kills - had >= 3) Feats.Earn("oil"); b.Harm(p, 7.5f, 78f, 1f); if (!all.Exists(d => (d.spot - spot).sqrMagnitude < .1f)) b.Shelter(spot, false); StartCoroutine(Burn(p));
        }
        /// 터진 자리가 잠깐 탄다
        IEnumerator Burn(Vector3 p)
        {
            float end = Time.time + 9f; while (Time.time < end) { float k = Mathf.Clamp01((end - Time.time) / 4f); Fx.Smoke(p + new Vector3(Random.Range(-.5f, .5f), .2f, Random.Range(-.5f, .5f)), new Vector3(Random.Range(-.3f, .3f), Random.Range(1.4f, 2.4f), Random.Range(-.3f, .3f)), 1.1f * k + .3f, 2.6f, new Color(.07f, .065f, .06f, .55f * k)); yield return new WaitForSeconds(.11f); } Destroy(gameObject);
        }
        void OnDestroy() => all.Remove(this);
        /// 처음 눈에 들어왔을 때 한 번 알려 준다
        static float look; void Update()
        {
            if (Time.time < look && look < Time.time + 2f || all.Count == 0 || all[0] != this) return; look = Time.time + .5f; if (Flow.Chosen("note_drum") > 0 || !GameSession.IsPlaying) return; var rig = PlayerRig.Instance; if (rig == null || rig.inputs.simulated) return; var cam = rig.controller.cam; Vector3 eye = cam.transform.position;
            foreach (var d in all) { Vector3 p = d.transform.position + Vector3.up * .7f; float l = Vector3.Distance(p, eye); if (l > 34f || l < 8f || Vector3.Angle(cam.transform.forward, p - eye) > 26f || Physics.Linecast(eye, Vector3.MoveTowards(p, eye, .6f), Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; Flow.Record("note_drum", 1); Hud.Hint("붉은 드럼통에는 기름이 들어 있다. 쏘면 터진다", 7f); return; }
        }
    }
}
