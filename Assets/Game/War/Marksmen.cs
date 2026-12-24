using System.Collections.Generic;
using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 바위 지대를 지키는 저격수들. 한 번에 한 사람만 플레이어를 노리고, 쏘기 전에 늘 조준경이 반짝인다.
    /// 숨거나 뛰면 겨누던 것을 놓친다. 두 번 쏘거나 총알이 곁을 스치면 다른 바위로 옮긴다.
    /// </summary>
    public class Marksmen
    {
        public const float Damage = 48f; public const int Count = 3, Spots = 4;
        sealed class One { public int man, at, shots, mark = -1; public float aim, next, hidden, seen = -99f, lost; public bool mine; public Vector3 Spot(Vector3[] all, int k) => all[k * Spots + at]; }
        readonly Battle b; readonly PlayerRig rig; readonly Vector3[] perches; readonly One[] all = new One[Count]; readonly ParticleSystem glint; float free, warned; int misses = 1;
        public int Left { get { int n = 0; foreach (var o in all) n += b.Men[o.man].alive; return n; } }
        /// <summary>플레이어를 겨누는 정도 (0~1)</summary>
        public float Threat { get; private set; }

        public Marksmen(Battle battle, PlayerRig player, int first, Vector3[] spots)
        {
            b = battle; rig = player; perches = spots; for (int k = 0; k < Count; k++) { all[k] = new One { man = first + k, next = Time.time + 5f + k * 2.5f }; if (b.Men[all[k].man].alive == 1) Settle(k); } player.weapon.Fired += Heard;
            glint = Flare.Make(b.transform, "조준경의 빛", Star(Object.FindAnyObjectByType<Fx>().particleMaterial), Color.white, .05f, false);
        }
        /// 조준경의 빛 한 점을 뿜는 것
        internal static ParticleSystem Glint(Transform parent) => Flare.Make(parent, "조준경의 빛", Star(Object.FindAnyObjectByType<Fx>().particleMaterial), Color.white, .05f, false);
        static Material star; static Material Star(Material like)
        {
            if (star != null) return star; const int N = 128; var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp }; for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float u = (x + .5f) / N * 2 - 1, v = (y + .5f) / N * 2 - 1, r = Mathf.Sqrt(u * u + v * v), e = Mathf.Clamp01(1f - r), a = Mathf.Pow(e, 5f) + .8f * e * Mathf.Exp(-Mathf.Abs(v) * 42f) + .45f * e * Mathf.Exp(-Mathf.Abs(u) * 42f); tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a))); } tex.Apply(); star = new Material(like) { name = "조준경의 빛" }; star.SetTexture("_BaseMap", tex); star.mainTexture = tex; return star;
        }

        void Settle(int k) { var o = all[k]; Vector3 s = o.Spot(perches, k); var men = b.Men; var m = men[o.man]; m.guard = 3; m.pos = m.goal = float2(s.x, s.z); m.lift = s.y; m.kneel = 1; m.size = 1f; m.yaw = m.face = PI; m.speed = 0; men[o.man] = m; o.shots = 0; o.aim = 0; }
        Vector3 Eye(int k) { var m = b.Men[all[k].man]; return Field.I.On(m.pos.x, m.pos.y, Tall.Eye(1) + m.lift); }
        /// <summary>표시할 저격수: 겨누고 있거나 방금 반짝인 사람</summary>
        public bool Shown(int k, out Vector3 at, out bool aims) { var o = all[k]; at = Eye(k) + Vector3.up * .9f; aims = o.mine && o.aim > 0f; return b.Men[o.man].alive == 1 && o.hidden <= 0f && Time.time - o.seen < 5f; }
        /// <summary>눈에 보이는 가장 가까운 저격수. 자동 시험이 쓴다</summary>
        public int Visible(Vector3 eye) { int best = -1; float near = 1e9f; for (int k = 0; k < Count; k++) { if (all[k].hidden > 0f || !b.Visible(all[k].man, eye, out Vector3 c)) continue; float d = Vector3.Distance(eye, c); if (d < near) { near = d; best = all[k].man; } } return best; }
        /// <summary>모두 쓰러뜨린다. 촬영과 시험이 쓴다</summary>
        public void Clear() { foreach (var o in all) b.Fall(o.man, Vector3.forward, -1, 1e9f); }

        void Heard()
        {
            var cam = rig.controller.cam.transform; for (int k = 0; k < Count; k++) { var o = all[k]; if (b.Men[o.man].alive == 0 || o.hidden > 0f) continue; Vector3 to = Eye(k) - cam.position; float along = Vector3.Dot(to, cam.forward); if (along < 5f || along > 320f || (to - cam.forward * along).magnitude > .9f + along * .005f) continue; if (Random.value < .55f) Move(k); else { o.aim = Mathf.Max(0f, o.aim - .5f); o.next = Mathf.Max(o.next, Time.time + 1f); } }
        }
        /// 엎드려 사라졌다가 다른 바위 뒤에서 나타난다
        void Move(int k)
        {
            var o = all[k]; var men = b.Men; var m = men[o.man]; Vector3 from = o.Spot(perches, k); o.at = (o.at + Random.Range(1, Spots)) % Spots; o.hidden = 1.6f + Vector3.Distance(from, o.Spot(perches, k)) / 3.4f; m.kneel = 2; men[o.man] = m; if (o.mine) { o.mine = false; free = Time.time + Random.Range(2f, 3.5f); } o.aim = 0f; o.next = Time.time + o.hidden + Random.Range(1f, 2.4f);
        }

        public void Tick(float dt, bool ours, bool act)
        {
            var men = b.Men; Threat = 0f; if (!ours) return; float now = Time.time, dark = StarShell.Dark; Vector3 chest = rig.ChestPosition, me = rig.transform.position; bool taken = false; foreach (var o in all) taken |= o.mine && men[o.man].alive == 1; float reach = Mathf.Lerp(230f, 74f, b.Hidden);
            for (int k = 0; k < Count; k++)
            {
                var o = all[k]; var m = men[o.man]; if (m.alive == 0) { if (o.mine) { o.mine = false; free = now + Random.Range(3f, 5f); } continue; }
                if (o.hidden > 0f) { o.hidden -= dt; if (o.hidden < 1f && m.size > 0f && m.kneel == 2) { m.size = 0f; men[o.man] = m; } if (o.hidden <= 0f) Settle(k); continue; }
                Vector3 eye = Eye(k); bool sees = act && Vector3.Distance(eye, chest) < reach && !Physics.Linecast(eye, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore) && Field.I.Sees(eye, chest);
                if (o.aim <= 0f)
                {
                    if (now < o.next) continue; if (!taken && now > free && sees) { o.mine = taken = true; o.aim = .01f; o.lost = 0f; if (now > warned) { warned = now + 14f; Operation.I.Shout($"한지호: 반짝였다! {Operation.I.Mates.Hour(eye - rig.EyePosition)} 방향, {(Field.I.map == Field.Map.River ? "쇠기둥 위" : "바위 위")}!"); } }
                    else { o.mine = false; o.mark = Choose(eye); if (o.mark < 0) { o.next = now + 1.5f; continue; } o.aim = .01f; }
                }
                Vector3 to; if (o.mine)
                {
                    if (!sees) { o.lost += dt; o.aim = Mathf.Max(.01f, o.aim - dt * .5f); if (o.lost > 1.4f || !act) { o.mine = false; o.aim = 0f; o.next = now + Random.Range(1f, 2.4f); free = now + Random.Range(1.2f, 2.6f); continue; } } else o.lost = 0f;
                    float speed = rig.controller.IsMoving ? .62f : 1f; if (sees) o.aim += dt / Mathf.Lerp(2.1f, 3.1f, dark) * speed; Threat = Mathf.Max(Threat, o.aim); o.seen = now; to = chest;
                }
                else { var t = men[o.mark]; if (t.alive == 0) { o.aim = 0f; o.next = now + 1f; continue; } to = Field.I.On(t.pos.x, t.pos.y, 1.1f); o.aim += dt / 2.2f; }
                m.yaw = m.face = atan2(to.x - m.pos.x, to.z - m.pos.y); men[o.man] = m; Shine(eye, to, o.aim, o.mine); if (o.aim >= 1f) Fire(k, eye, to);
            }
        }

        /// 렌즈에 빛이 걸린다: 겨눌수록 밝아진다. 멀어도 보이게 거리만큼 크게 그린다
        void Shine(Vector3 eye, Vector3 to, float aim, bool mine)
        {
            Vector3 cam = rig.controller.cam.transform.position; float d = Vector3.Distance(eye, cam), pulse = .7f + .3f * Mathf.Sin(Time.time * 21f), size = (mine ? 1.1f + d * .034f : .5f + d * .012f) * (.45f + .75f * Mathf.Clamp01(aim)) * pulse; glint.Emit(new ParticleSystem.EmitParams { position = eye + (to - eye).normalized * .7f, startSize = size, startColor = new Color(.86f, .94f, 1f, mine ? 1f : .55f), applyShapeToPosition = false }, 1);
        }

        void Fire(int k, Vector3 eye, Vector3 to)
        {
            var o = all[k]; Vector3 from = eye + (to - eye).normalized * .95f; float d = Vector3.Distance(from, rig.EyePosition); b.Later(d / 340f, SoundId.SniperShot, from, .95f, Random.Range(.80f, .88f), 26f); o.aim = 0f; o.shots++; o.seen = Time.time;
            if (!o.mine) { b.Tracer(from, to, true); if (Random.value < .6f) b.Fall(o.mark, to - from, o.man, Random.Range(8f, 15f)); o.next = Time.time + Random.Range(4f, 8f); if (o.shots >= 3) Move(k); return; }
            var c = rig.controller; Vector3 v = c.GetComponent<CharacterController>().velocity; float speed = new Vector2(v.x, v.z).magnitude, chance = Mathf.Lerp(.92f, .24f, speed / 5.5f) * (c.IsProne ? .55f : c.IsCrouching ? .88f : 1f) * (misses > 0 ? .3f : 1f); bool hit = Random.value < chance && !Physics.Linecast(from, to, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            if (hit) { b.Tracer(from, to, true); b.Wound(Damage, from); misses = 1; } else { misses = Mathf.Max(0, misses - 1); Vector3 dir = (to + Random.onUnitSphere * .55f - from).normalized, end = Physics.Raycast(from, dir, out var stop, 320f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? stop.point : from + dir * 320f; b.Tracer(from, end, true); if (stop.collider != null) Fx.Impact(end, stop.normal); SoundBank.PlayAt(SoundId.Whizz, rig.EyePosition + Random.onUnitSphere, .9f); c.Shake(.12f); }
            o.next = Time.time + Random.Range(2.6f, 4f); if (o.shots >= 2) Move(k); else { o.mine = false; free = Time.time + Random.Range(2.4f, 4f); }
        }
        /// <summary>한지호가 맞는 순간: 살아 있는 저격수 하나가 그 자리를 쏜다</summary>
        public void Hit(Vector3 at) { for (int k = 0; k < Count; k++) if (b.Men[all[k].man].alive == 1) { Vector3 e = Eye(k); b.Tracer(e, at, true); b.Later(Vector3.Distance(e, rig.EyePosition) / 340f, SoundId.SniperShot, e, 1f, .84f, 30f); all[k].seen = Time.time; return; } }

        int Choose(Vector3 eye) { var men = b.Men; int best = -1; float near = 1e9f; for (int n = 0; n < 24; n++) { int i = Random.Range(0, men.Length / 2); var m = men[i]; if (m.alive == 0 || (m.guard & 1) != 0) continue; Vector3 p = Field.I.On(m.pos.x, m.pos.y, 1.1f); float d = Vector3.Distance(p, eye) * Random.Range(.6f, 1.4f); if (d < near && d < 170f && Field.I.Sees(eye, p)) { near = d; best = i; } } return best; }
    }
}
