using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 양편의 포병. 우리 곡사포는 뒤쪽 능선에서 쏘고, 포탄은 머리 위를 넘어 적의 줄에 떨어진다.
    /// 적의 포탄은 싸우는 줄 가까이에만 떨어지고, 그 전에 휘파람 소리가 난다. 엎드리면 파편을 거의 피한다.
    /// 플레이어는 [T]로 겨눈 곳에 우리 포병을 부를 수 있다.
    /// </summary>
    public class Artillery : MonoBehaviour
    {
        class Shell { public Vector3 from, to; public float start, land, size; public int team, by; public bool heard, passed, ducked; public TrailRenderer trail; }
        public Battle battle; public PlayerRig rig; public Howitzer[] guns = new Howitzer[0]; public Material streak;
        /// <summary>남은 포격 요청과, 다음 요청까지 기다릴 시간</summary>
        public int Calls { get; private set; } = 1; public float Wait => Mathf.Max(0f, ready - Time.time);
        /// <summary>머리 위로 떨어지는 포탄. 가까우면 위험을 알린다.</summary>
        public float Danger { get; private set; }
        /// <summary>요청한 포격이 떨어질 자리</summary>
        public Vector3? Marked { get; private set; }

        readonly List<Shell> shells = new(); readonly Queue<TrailRenderer> trails = new(); float nextOurs, nextTheirs, nextSalvo, ready, markUntil; int turn; bool shouted; public float opening = -1f; /// <summary>이때까지는 적의 포가 쉰다</summary>
        public float calm = -99f;
        void Start() { nextOurs = Time.time + 3f; nextTheirs = Time.time + 9f; nextSalvo = Time.time + Random.Range(14f, 22f); }
        public void Grant(int n) => Calls = Mathf.Min(most, Calls + n); /// <summary>모아 둘 수 있는 포격 요청</summary>
        [System.NonSerialized] public int most = 3;
        /// <summary>정찰 드론이 알려 준 자리에 적의 박격포가 떨어진다. 첫 발은 조금 빗나가 피할 틈을 준다.</summary>
        public void Rain(Vector3 at, int n, float wait) { for (int i = 0; i < n; i++) { Vector2 s = Random.insideUnitCircle.normalized * (i == 0 ? 9f : Random.Range(1f, 8f)); Send(1, at + new Vector3(s.x, 0, s.y), Random.Range(.75f, 1f), -1, wait + i * .7f); } }

        void Update()
        {
            float now = Time.time; if (Time.deltaTime <= 0f) return; Vector3 me = rig.transform.position; Fly(now, me); if (battle.over || battle.hush) return; float a = battle.line.x, b = battle.line.y;
            // 우리 포: 몇 초마다 한 발씩, 가끔 여러 문이 함께. 시작할 때는 한꺼번에 퍼붓는다
            if (now > nextOurs)
            {
                bool storm = now < opening; nextOurs = now + (storm ? Random.Range(.28f, .62f) : Random.value < .22f ? Random.Range(.35f, .6f) : Random.Range(2.4f, 5.2f)); float z = storm ? Random.Range(Mathf.Max(b - 34f, a + 48f), b + 60f) : b + Random.Range(6f, 80f); Vector3 p = new(me.x + Random.Range(-120f, 120f), 0, z); if (Vector3.Distance(p, new Vector3(me.x, 0, me.z)) > 42f) Send(0, p, Random.Range(1.1f, 1.7f), -1);
            }
            // 적의 포: 우리 줄 가까이. 뒤로 빠져 있는 플레이어 곁에는 떨어지지 않는다
            bool front = me.z > a - 34f; if (now > nextTheirs && now > Mathf.Max(opening, calm) + 4f)
            {
                nextTheirs = now + Random.Range(3.2f, 6.5f); Vector3 p = new(me.x + Random.Range(-110f, 110f), 0, a + Random.Range(-16f, 26f)); if (Vector3.Distance(p, new Vector3(me.x, 0, me.z)) > (front ? 17f : 45f)) Send(1, p, Random.Range(.8f, 1.15f), -1);
            }
            if (now > nextSalvo && now > Mathf.Max(opening, calm) + 10f && rig.CanAct && rig.controller.burden >= 1f)
            {
                nextSalvo = now + Random.Range(46f, 74f); if (front) { Vector2 off = Random.insideUnitCircle.normalized * Random.Range(5f, 10f); Vector3 mid = me + new Vector3(off.x, 0, off.y); int n = Random.Range(3, 6); for (int i = 0; i < n; i++) { Vector2 s = Random.insideUnitCircle * 15f; Vector3 p = mid + (i == 0 ? Vector3.zero : new Vector3(s.x, 0, s.y)); if (Vector3.Distance(p, me) < 4f) p = me + (p - me + Vector3.forward * .1f).normalized * 4.5f; Send(1, p, Random.Range(.8f, 1.1f), -1, i * Random.Range(.35f, .6f)); } }
            }
            if (Marked.HasValue && now > markUntil) Marked = null;
            if (!rig.inputs.simulated && rig.CanAct && rig.inputs.callDown) Call();
        }

        /// <summary>겨눈 곳에 포격을 부른다.</summary>
        public bool Call()
        {
            var cam = rig.controller.cam.transform; if (Calls <= 0) { Hud.Say("더 부를 포격이 없다. 고비를 넘거나 전차를 잡으면 하나씩 늘어난다."); return false; } if (Wait > 0f) { Hud.Say("포병이 다시 겨누는 중이다."); return false; }
            Vector3 d = cam.forward; float hit = -1f; for (float t = 8f; t < 380f; t += 1.5f) { Vector3 p = cam.position + d * t; if (Field.I.Height(p) > p.y) { hit = t; break; } } if (Physics.Raycast(cam.position, d, out var wall, 380f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && (hit < 0 || wall.distance < hit)) hit = wall.distance; if (hit < 0f) { Hud.Say("땅을 겨누고 불러야 한다."); return false; } if (Vector3.Distance(rig.transform.position, cam.position + d * hit) < 34f) { Hud.Say("너무 가깝다. 더 먼 곳을 겨눠야 한다."); return false; }
            Vector3 at = cam.position + d * hit; Calls--; ready = Time.time + 30f; Marked = at; markUntil = Time.time + 11f; SoundBank.Play2D(SoundId.RadioStatic, .6f); battle.mission.Radio("현우: 포병, 여기 표적! 쏘는 곳에 쏴 줘요!", "포병: 확인. 여섯 발 간다. 머리 숙여."); for (int i = 0; i < 6; i++) { Vector2 s = Random.insideUnitCircle * (i == 0 ? 1.5f : 9f); Send(0, at + new Vector3(s.x, 0, s.y), Random.Range(1.2f, 1.6f), War.Me, 3.2f + i * .55f); } return true;
        }

        /// 포탄 한 발을 보낸다. wait만큼 뒤에 쏜다
        void Send(int team, Vector3 to, float size, int by, float wait = 0f)
        {
            to.x = Mathf.Clamp(to.x, -285f, 285f); to.y = Field.At(Field.I.sight, new Unity.Mathematics.float2(to.x, to.z)); var s = new Shell { team = team, to = to, size = size, by = by, start = Time.time + wait }; if (team == 0 && guns.Length > 0) { var g = guns[turn++ % guns.Length]; g.Fire(wait); s.from = g.Muzzle; } else s.from = new Vector3(to.x * .6f + Random.Range(-90f, 90f), 40f, team == 0 ? -300f : 330f);
            s.land = s.start + (team == 0 ? 2.6f : 2.9f); shells.Add(s);
        }

        void Fly(float now, Vector3 me)
        {
            float danger = 0f; for (int i = shells.Count - 1; i >= 0; i--)
            {
                var s = shells[i]; if (now < s.start) continue; float t = (now - s.start) / (s.land - s.start); Vector3 p = Vector3.Lerp(s.from, s.to, t) + Vector3.up * (4f * (s.team == 0 ? 62f : 85f) * t * (1f - t)); if (s.trail == null && streak != null) { s.trail = trails.Count > 0 ? trails.Dequeue() : Streak(); s.trail.transform.position = p; s.trail.Clear(); s.trail.emitting = true; } if (s.trail != null) s.trail.transform.position = p; float away = Vector3.Distance(s.to, me);
                if (!s.ducked && s.land - now < 1.7f) { s.ducked = true; battle.Duck(s.to, s.team == 1 ? 20f : 15f, s.land - now + 1f); }
                if (s.team == 0 && !s.passed && p.z > me.z - 30f) { s.passed = true; if (Random.value < .6f || s.by == War.Me) SoundBank.PlayFar(SoundId.ShellOver, me + new Vector3(Random.Range(-20f, 20f), 30f, 0), .55f, Random.Range(.85f, 1.15f), 25f); }
                if (s.team == 1 && !s.heard && s.land - now < 1.9f && away < 60f) { s.heard = true; SoundBank.PlayFar(SoundId.Whistle, s.to + Vector3.up * 6f, away < 24f ? .9f : .45f, Random.Range(.92f, 1.08f), 14f); if (away < 24f && !shouted) { shouted = true; battle.mission.Shout("박도윤 하사: 포탄! 엎드려!"); } } if (s.team == 1 && s.heard && away < 24f) danger = Mathf.Max(danger, 1f - away / 32f);
                if (now < s.land) continue; if (s.trail != null) { s.trail.emitting = false; trails.Enqueue(s.trail); } shells.RemoveAt(i); battle.Burst(s.to, s.size, 7.5f * Mathf.Lerp(.8f, 1.1f, s.size - .7f), s.by, true); battle.Harm(s.to, s.by == War.Me ? 10f : 12f, 96f); foreach (var k in Tank.All.ToArray()) if (k.team != s.team) k.Shell(Vector3.Distance(k.transform.position, s.to), s.by); if (s.team == 1 && away < 24f) shouted = false;
            } Danger = danger;
        }

        TrailRenderer Streak()
        {
            var t = new GameObject("포탄 줄기").AddComponent<TrailRenderer>(); t.transform.SetParent(transform); t.sharedMaterial = streak; t.time = .32f; t.startWidth = .42f; t.endWidth = .10f; t.minVertexDistance = 3f; t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; t.startColor = new Color(1f, .82f, .58f, .55f); t.endColor = new Color(.6f, .6f, .6f, 0f); return t;
        }
    }
}
