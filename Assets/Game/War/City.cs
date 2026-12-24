using System.Collections;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>신도시의 전기. 중계기에 전기가 들어오면 가로등이 옥상 아래부터 차례로 켜지고, 빈 아파트의 창에도 불이 들어온다.</summary>
    public class City : MonoBehaviour
    {
        [Tooltip("꺼 둔 가로등 빛")] public Renderer[] lamps = new Renderer[0]; [Tooltip("중계기의 초록 불")] public GameObject relayLight; static readonly int Power_ = Shader.PropertyToID("_TownPower"); float power, want; bool on;
        void Awake() => Shader.SetGlobalFloat(Power_, 0f);
        void OnDestroy() => Shader.SetGlobalFloat(Power_, 0f);

        /// <summary>전기를 넣는다. at에서 가까운 가로등부터 켜진다. now면 한꺼번에 켠다.</summary>
        public void Light(Vector3 at, bool now = false) { if (relayLight != null) relayLight.SetActive(true); if (on && !now) return; on = true; want = 1f; if (now) { power = 1f; Shader.SetGlobalFloat(Power_, 1f); StopAllCoroutines(); foreach (var l in lamps) Burn(l, at); } else StartCoroutine(Spread(at)); }

        IEnumerator Spread(Vector3 at)
        {
            yield return new WaitForSeconds(1.2f); var order = (Renderer[])lamps.Clone(); System.Array.Sort(order, (a, b) => Vector3.Distance(a.transform.position, at).CompareTo(Vector3.Distance(b.transform.position, at)));
            for (int i = 0; i < order.Length; i++) { Burn(order[i], at); if (i % 2 == 1) yield return new WaitForSeconds(.16f); }
        }
        /// 가까운 가로등은 정말로 길을 비춘다
        static void Burn(Renderer l, Vector3 at)
        {
            if (l == null || l.gameObject.activeSelf) return; l.gameObject.SetActive(true); if (Vector3.Distance(l.transform.position, at) > 190f) return; var g = new GameObject("불빛").AddComponent<UnityEngine.Light>(); g.transform.SetParent(l.transform, false); g.transform.localPosition = new Vector3(0, 8.9f, -2.7f); g.transform.localRotation = Quaternion.Euler(90f, 0, 0);
            g.type = LightType.Spot; g.spotAngle = 128f; g.innerSpotAngle = 60f; g.range = 17f; g.intensity = 210f; g.color = new Color(1f, .80f, .56f); g.shadows = LightShadows.None;
        }
        void Update() { if (power >= want) return; power = Mathf.MoveTowards(power, want, Time.deltaTime / 9f); Shader.SetGlobalFloat(Power_, power); }
    }
}
