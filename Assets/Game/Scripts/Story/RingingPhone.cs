using System.Collections;
using UnityEngine;

namespace WayHome
{
    /// <summary>생활관에 두고 간 휴대폰. 울리면 화면이 켜지고 떨린다.</summary>
    public class RingingPhone : MonoBehaviour
    {
        public Light glow;
        public Renderer screen;
        Vector3 home;
        float offAt;

        void Awake() { home = transform.localPosition; Light(false); }

        public void Ring(int times, float delay) { StopAllCoroutines(); StartCoroutine(Buzz(times, delay)); }

        IEnumerator Buzz(int times, float delay)
        {
            yield return new WaitForSeconds(delay);
            for (int i = 0; i < times; i++)
            {
                Light(true);
                SoundBank.PlayAt(SoundId.Alert, transform.position, .5f, 1f);
                for (float t = 0; t < 1.05f; t += Time.deltaTime)
                {
                    transform.localPosition = home + new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f)) * .0012f;
                    yield return null;
                }
                transform.localPosition = home;
                yield return new WaitForSeconds(.55f);
            }
            yield return new WaitForSeconds(Random.Range(5f, 9f));
            Light(false);
        }

        void Light(bool on) { glow.enabled = on; screen.enabled = on; }
    }
}
