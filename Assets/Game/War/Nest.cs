using UnityEngine;
using Unity.Mathematics;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 도로 옆 기관총 진지. 총구는 천천히 돌아서 예광탄이 다가오는 것이 먼저 보인다.
    /// 푸는 법은 셋이다: 사수와 이어 잡는 사람까지 다섯을 쏜다, 곁으로 돌아가 쏜다, 계속 쏘아 고개를 숙이게 해서 아군이 붙게 한다.
    /// </summary>
    public class Nest
    {
        public const float Rate = 8f, Turn = 30f, Damage = 10f, Still = .22f, Moving = .11f, PressSeconds = 9f;
        readonly Battle b; readonly PlayerRig rig; readonly int first; readonly float lift; readonly Vector3 spot; readonly Transform gun; int gunner; float angry, comeAt, burst, rest, next, look, heat, downUntil, lastSeen; int mark = -1; Vector3 dir = Vector3.back, want = Vector3.back;
        /// <summary>연막이 이때까지 플레이어를 가린다.</summary>
        public float Blind; /// <summary>가까이서 마주 보는 벙커는 조금 무디다</summary>
        readonly float dull = Field.I.map == Field.Map.Pass ? .85f : 1f; public bool AtPlayer { get; private set; } public bool Down { get; private set; } public float Press { get; private set; }
        public const int Hands = 5; public int Crew { get { int n = 0; for (int j = 0; j < Hands; j++) n += b.Men[first + j].alive; return n; } }
        public Vector3 Muzzle => spot + dir * 1.12f;
        public Vector3 Head { get { if (gunner < 0) return spot; var m = b.Men[gunner]; return Field.I.On(m.pos.x, m.pos.y, lift + (Down ? 1.15f : 1.6f)); } }
        public int Gunner => gunner;

        public Nest(Battle battle, PlayerRig player, int firstMan, Transform model, Vector3 place) { lift = place.y; gun = model; b = battle; rig = player; first = firstMan; spot = Field.I.On(place.x, place.z + .5f, 1.46f + lift); gunner = b.Men[first].alive == 1 ? first : -1; Take(); player.weapon.Fired += Heard; }

        void Take() { if (gunner < 0) return; var men = b.Men; var m = men[gunner]; m.guard = 3; m.pos = m.goal = float2(spot.x, spot.z + .1f); m.kneel = 0; men[gunner] = m; next = Time.time + .8f; }

        /// 플레이어의 총알이 사수 곁을 스치면 고개를 숙인다. 기관총은 여러 발, 저격총은 두세 발이면 된다
        void Heard()
        {
            if (gunner < 0) return; var cam = rig.controller.cam.transform; Vector3 to = Head - cam.position; float along = Vector3.Dot(to, cam.forward); if (along < 5f || along > 300f || (to - cam.forward * along).magnitude > 1.1f + along * .006f) return;
            int k = Roles.I.Current; heat = Mathf.Min(1.5f, heat + (k == 1 ? .40f : k == 2 ? .10f : .095f)); if (heat >= 1f) downUntil = Time.time + 2.2f;
            angry = Time.time + 5f;       // 쏜 사람을 찾는다
        }

        public void Tick(float dt, bool ours, bool act)
        {
            gun.SetPositionAndRotation(spot + dir * .46f - Vector3.up * .05f, Quaternion.LookRotation(gunner >= 0 && !Down ? dir : (dir + Vector3.up * .32f).normalized)); var men = b.Men; if (Crew == 0) { gunner = -1; AtPlayer = Down = false; return; } heat = Mathf.Max(0f, heat - dt * .30f); Down = Time.time < downUntil && gunner >= 0;
            if (gunner >= 0 && men[gunner].alive == 0) { gunner = -1; AtPlayer = Down = false; comeAt = Time.time + Random.Range(4.5f, 7f); downUntil = 0; }
            if (gunner < 0)
            {
                // 곁의 사람이 총을 이어 잡는다
                if (Time.time < comeAt) return; int who = -1; for (int j = 0; j < Hands; j++) if (men[first + j].alive == 1) { who = first + j; break; } if (who < 0) return; var m = men[who]; float2 at = float2(spot.x, spot.z + .1f); if (distance(m.pos, at) < 1.2f || Time.time > comeAt + 4f) { gunner = who; Take(); } else { m.slot = at - b.Squads[m.squad].at; if (lift > 0f) m.pos = Vector2.MoveTowards(m.pos, at, 2.2f * dt); men[who] = m; } return;
            }
            var g = men[gunner]; g.pos = g.goal = float2(spot.x, spot.z + .1f); g.kneel = (byte)(Down ? 1 : 0); g.yaw = g.face = atan2(dir.x, dir.z);
            // 눌린 동안 아군이 다가간다. 다 다가가면 진지가 무너진다
            if (ours && Down) { Press = Mathf.Min(1f, Press + dt / PressSeconds); men[gunner] = g; if (Press >= 1f) { Vector3 p = Field.I.On(spot.x, spot.z + 2.2f, lift); b.Burst(p); for (int j = 0; j < Hands; j++) b.Fall(first + j, Random.insideUnitSphere, -1, 1e9f); } return; }
            if (!Down) Press = Mathf.Max(0f, Press - dt * .012f); if (Down) { men[gunner] = g; return; }

            Vector3 chest = rig.ChestPosition; bool sees = act && ours && Time.time > Blind && Vector3.Distance(spot, chest) < Mathf.Lerp(150f, 62f, b.Hidden) && chest.z < spot.z + 8f && !Physics.Linecast(Muzzle, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            if (Time.time > look) { look = Time.time + Random.Range(3f, 4.6f); AtPlayer = sees && (Time.time < angry || Random.value < .72f * Mathf.Lerp(1f, dull, .6f)); if (!AtPlayer) mark = Choose(); }
            if (!AtPlayer && sees && Time.time < angry) AtPlayer = true;
            if (AtPlayer) { if (sees) { lastSeen = Time.time; want = (chest - spot).normalized; } else if (Time.time - lastSeen > 1.8f) look = 0; }
            else if (mark >= 0) { var t = men[mark]; if (t.alive == 0) { mark = -1; look = Mathf.Min(look, Time.time + .5f); } else want = (Field.I.On(t.pos.x, t.pos.y, 1f) - spot).normalized; }
            dir = Vector3.RotateTowards(dir, want, Turn * Mathf.Deg2Rad * dt, 0f); float off = Vector3.Angle(dir, want);
            if (Time.time > rest) { burst = Time.time + Random.Range(1.3f, 2.2f); rest = burst + Random.Range(.9f, 1.6f); }
            if (Time.time < burst && Time.time > next && off < 9f && (AtPlayer || mark >= 0))
            {
                next = Time.time + 1f / Rate; g.quiet = Time.time + .2f; Vector3 from = Muzzle, aim = Quaternion.Euler(Random.Range(-.7f, .5f), Random.Range(-.8f, .8f), 0) * dir, to = Physics.Raycast(from, aim, out var stop, 260f, Layers.WorldMask, QueryTriggerInteraction.Ignore) ? stop.point : from + aim * 260f;
                if (AtPlayer && sees && off < 2.2f)
                {
                    float d = Vector3.Distance(from, chest), chance = dull * (rig.controller.IsMoving ? Moving : Still) * b.Exposed(true) * (rig.controller.IsProne ? .38f : rig.controller.IsCrouching ? .6f : 1f) * Mathf.Clamp(1.25f - d / 200f, .4f, 1f); if (Random.value < chance) { to = chest; b.Wound(Damage, from); } else SoundBank.PlayAt(SoundId.Whizz, rig.EyePosition + Random.onUnitSphere, .55f);
                }
                else if (!AtPlayer && mark >= 0 && off < 2f && Random.value < .05f) { to = Field.I.On(men[mark].pos.x, men[mark].pos.y, 1f); men[gunner] = g; b.Fall(mark, dir, gunner, Random.Range(8f, 15f)); g = men[gunner]; }
                b.Tracer(from, to, Random.value < .6f); if (stop.collider != null && Vector3.Distance(to, rig.EyePosition) < 40f) Fx.Impact(to, stop.normal); SoundBank.PlayAt(SoundId.EnemyShot, from, 1f, Random.Range(.70f, .76f));
            }
            men[gunner] = g;
        }

        int Choose() { var men = b.Men; int best = -1; float near = 1e9f; for (int k = 0; k < 30; k++) { int i = Random.Range(0, men.Length / 2); var m = men[i]; if (m.alive == 0 || m.pos.y > spot.z - 10f) continue; Vector3 p = Field.I.On(m.pos.x, m.pos.y, 1f); float d = Vector3.Distance(p, spot) * Random.Range(.6f, 1.4f); if (d < near && d < 165f && Field.I.Sees(spot, p)) { near = d; best = i; } } return best; }
    }
}
