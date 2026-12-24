using UnityEngine;

namespace WayHome.War
{
    /// <summary>대전차 로켓 한 발. 연기를 끌며 날아가 닿는 곳에서 터진다. 플레이어, 아군, 적이 모두 쓴다.</summary>
    public class Rocket : MonoBehaviour
    {
        public static GameObject Look;      // 탄두 모양 (장면을 만들 때 넣어 둔 것)
        const float Gravity = 3.2f, Reach = 5.2f; Vector3 speed; float born, puff; int team, by; Vector3 origin;

        /// <param name="aim">눈으로 겨눈 길 위의 한 점. 총구가 눈보다 아래에 있어도 겨눈 곳으로 간다.</param>
        public static void Launch(Vector3 from, Vector3 aim, Vector3 dir, int team, int by)
        {
            var g = Look != null ? Instantiate(Look) : new GameObject(); g.SetActive(true); g.name = "로켓"; var r = g.AddComponent<Rocket>(); r.origin = from; r.team = team; r.by = by; r.born = Time.time; float up = Gravity * 60f / 110f * .5f / 110f;      // 60 m에서 겨눈 자리에 맞춘다
            r.speed = ((aim + dir * 56f - from).normalized + Vector3.up * up).normalized * 110f; g.transform.SetPositionAndRotation(from, Quaternion.LookRotation(r.speed)); Fx.MuzzleFlash(from, dir);
            for (int i = 0; i < 5; i++) Fx.Smoke(from - dir * (1.1f + i * .5f), -dir * Random.Range(2f, 7f), Random.Range(.5f, 1.1f), 1.6f); if (by != War.Me) SoundBank.PlayFar(SoundId.Rocket, from, .8f, Random.Range(.9f, 1.1f), 9f);
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; Vector3 a = transform.position; speed += Vector3.down * Gravity * dt; Vector3 b = a + speed * dt, d = b - a; float l = d.magnitude; transform.SetPositionAndRotation(b, Quaternion.LookRotation(speed) * Quaternion.Euler(0, 0, Time.time * 700f));
            for (puff += l; puff > 1.1f; puff -= 1.1f) Fx.Smoke(b - d / l * puff, Random.insideUnitSphere * .35f, Random.Range(.35f, .62f), Random.Range(1.5f, 2.6f), new Color(.72f, .70f, .66f, .55f));
            var tank = Tank.Hit(a, d / l, l, team, out Vector3 at); bool stop = tank != null; if (Physics.Raycast(a, d / l, out var hit, l, Layers.WorldMask, QueryTriggerInteraction.Ignore) && (!stop || hit.distance < Vector3.Distance(a, at) - .3f)) { at = hit.point; stop = true; tank = hit.collider.GetComponentInParent<Tank>(); if (tank != null && tank.Team == team) tank = null; }
            if (!stop && Time.time - born > .05f && Battle.I.Struckby(a, d / l, l, 1 - team, out Vector3 body)) { at = body; stop = true; } if (!stop && Time.time - born < 4f && Mathf.Abs(b.x) < 420f && Mathf.Abs(b.z) < 420f) return;
            if (stop) { if (tank != null) { bool was = tank.Dead; tank.Strike(at, speed.normalized, by); if (by == War.Me && !was && tank.Dead && ++Battle.I.rockets >= 3) Feats.Earn("rocket"); } else Fx.Explosion(at, .55f, .7f); Battle.I.Boom(at, tank != null ? .8f : .7f, SoundId.Boom); Battle.I.Blast(at, Reach, by); Battle.I.Harm(at, 6f, 70f, by == War.Me ? .6f : 1f); } Destroy(gameObject);
        }
    }
}
