using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>플레이어와 함께 다니는 3분대 여섯 명. 싸우는 것은 전투의 규칙이 맡고, 여기서는 세우고, 본 것을 말하게 한다.</summary>
    public class Mates
    {
        public static readonly string[] Names = { "박도윤 하사", "최건우", "이하람", "한지호", "문태식", "오세진" }; static readonly float2[] places = { new(-4f, 5f), new(4.4f, 4.2f), new(-7.4f, 1f), new(7.6f, 0), new(.6f, -4.4f), new(-3.2f, -3.0f) };
        static readonly string[] hours = { "열두", "한", "두", "세", "네", "다섯", "여섯", "일곱", "여덟", "아홉", "열", "열한" };
        static readonly byte[] roles = { Cast.Sergeant, Cast.Gunner, Cast.Medic, Cast.Sniper, Cast.Rocket, Cast.Friend }; static readonly float[] sizes = { 1f, 1.045f, .97f, .985f, 1.01f, .98f };
        readonly Battle b; readonly PlayerRig rig; readonly int squad; float next, warned; int talker = 1; Grenade told; bool flanked;
        public int First => squad * War.PerSquad;

        public Mates(Battle battle, PlayerRig player, Vector2 at)
        {
            b = battle; rig = player; squad = b.Squads.Length / 2 - 1; var units = b.Squads; var q = units[squad]; q.mate = 1; q.at = q.old = q.mean = float2(at.x, at.y - 1.5f); q.home = at.x; q.depth = 0; q.order = Order.Fight; units[squad] = q; var men = b.Men; next = Time.time + 9f;
            for (int j = 0; j < War.PerSquad; j++) { var m = men[First + j]; if (j >= Names.Length) { m.alive = 0; m.until = 1e9f; } else { m.slot = places[j]; m.pos = m.goal = q.at + m.slot; m.guard = 1; m.nerve = .5f; m.basis = 9999f; m.kind = roles[j]; m.size = sizes[j]; m.tint = 0f; } men[First + j] = m; }
        }

        /// <summary>이야기 장면에서는 배우가 대신 나오므로 감춘다. 다시 보일 때는 플레이어 곁의 제자리에 선다.</summary>
        public void Show(bool on)
        {
            Call(); var men = b.Men; float2 at = float2(rig.transform.position.x, rig.transform.position.z); for (int j = 0; j < Names.Length; j++) { var m = men[First + j]; m.size = on ? sizes[j] : 0f; if (on) { m.pos = m.goal = at + places[j]; m.speed = 0f; m.yaw = m.face = 0f; } men[First + j] = m; }
        }

        // ---------------------------------------------------------------- 분대 보내기
        /// <summary>분대를 보내 둔 자리. 함께 다니는 중이면 없음</summary>
        public Vector3? Post { get; private set; } public const float Reach = 90f; float sentAt = -9f;
        /// <summary>보고 있는 곳으로 분대를 보내거나, 보내 둔 분대를 다시 부른다. 분대가 할 말을 돌려준다</summary>
        public string Send()
        {
            if (Time.time - sentAt < .6f) return null; if (Post != null) { Call(); return Random.value < .5f ? "박도윤 하사: 돌아간다! 곁으로 붙어!" : "문태식: 알았어, 간다!"; }
            var cam = rig.controller.cam.transform; if (!Physics.Raycast(rig.EyePosition, cam.forward, out var hit, Reach + 30f, Layers.WorldMask, QueryTriggerInteraction.Ignore) || hit.distance > Reach) return "박도윤 하사: 거기는 너무 멀다. 가까운 데를 찍어!"; if (hit.distance < 7f) return null;
            Vector3 p = hit.normal.y > .6f ? hit.point : hit.point - Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized * 1.4f; float2 at = float2(p.x, p.z); if (Field.I.Town) at = Field.Free(Field.I.wall, at, .7f); Post = Field.I.On(at.x, at.y); sentAt = Time.time; Set(1, at); return new[] { "박도윤 하사: 저기로 간다! 붙어서 엄폐해!", "박도윤 하사: 봤다. 저 자리 잡는다!", "한지호: 저기요? 먼저 뛸게요!" }[Random.Range(0, 3)];
        }
        /// <summary>보내 둔 분대가 다시 따라다닌다</summary>
        public void Call() { if (Post == null) return; Post = null; sentAt = Time.time; Set(0, default); }
        void Set(byte on, float2 at) { var units = b.Squads; var q = units[squad]; q.sent = on; q.spot = at; units[squad] = q; }

        internal string Hour(Vector3 to) { Vector3 f = rig.controller.cam.transform.forward; float a = Vector3.SignedAngle(new Vector3(f.x, 0, f.z), new Vector3(to.x, 0, to.z), Vector3.up); return hours[((int)Mathf.Round(a / 30f) + 12) % 12] + " 시"; }
        string Who() { for (int k = 0; k < 8; k++) { talker = 1 + (talker + Random.Range(0, 3)) % (Names.Length - 1); if (b.Men[First + talker].alive == 1) break; } return Names[talker]; }
        /// <summary>자리를 비웠던 사람이 분대로 돌아온다.</summary>
        public void Back(int j) { var men = b.Men; var m = men[First + j]; m.size = sizes[j]; m.alive = 1; m.hp = 1f; m.target = -1; m.speed = 0f; m.pos = m.goal = b.Squads[squad].at + places[j]; men[First + j] = m; }

        /// 할 말이 있으면 돌려준다. 급한 것부터: 수류탄, 옆으로 도는 적, 가까운 적
        public string Speak(bool quiet)
        {
            Vector3 me = rig.transform.position; if (Grenade.Live != null && Grenade.Live != told && Vector3.Distance(Grenade.Live.transform.position, me) < 30f) { told = Grenade.Live; next = Time.time + 6f; return $"{Who()}: 수류탄! 피해!"; }
            if (!quiet || Time.time < next || b.over) return null; var units = b.Squads; bool any = false; for (int s = units.Length / 2; s < units.Length; s++) { var q = units[s]; if (q.hunt == 0 || q.alive < 3) continue; any = true; if (flanked) continue; flanked = true; next = Time.time + Random.Range(7f, 11f); Vector3 d = new Vector3(q.mean.x, 0, q.mean.y) - me; return $"{Who()}: 놈들이 옆으로 돈다! {Hour(d)} 방향!"; } if (!any) flanked = false;
            var men = b.Men; int best = -1; float near = 75f; for (int i = men.Length / 2; i < men.Length; i++) { var m = men[i]; if (m.alive == 0) continue; float d = distance(m.pos, float2(me.x, me.z)); if (d < near) { near = d; best = i; } } if (best < 0) { next = Time.time + 3f; return null; }
            next = Time.time + Random.Range(11f, 18f); var t = men[best]; Vector3 to = new Vector3(t.pos.x, 0, t.pos.y) - me; bool trench = Field.I.Dug(t.pos) < 1.8f; return $"{Who()}: {Hour(to)} 방향, {Mathf.Max(5, Mathf.RoundToInt(near / 5f) * 5)}미터!{(trench ? " 교통호 안이다!" : t.low == 1 ? " 뭐 뒤에 숨었어!" : t.moving == 1 ? " 뛰어온다!" : "")}";
        }
    }
}
