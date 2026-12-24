using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using static Unity.Mathematics.math;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 전차 한 대. 정해 준 길을 따라 나아가며 상대 분대와 전차, 보이면 플레이어를 쏜다.
    /// 플레이어의 로켓은 옆과 뒤에 한 발, 앞에는 두 발이면 멈춘다. 멈춘 전차는 숨을 곳이 된다.
    /// </summary>
    public class Tank : MonoBehaviour
    {
        public static readonly List<Tank> All = new();
        public Transform turret, gun, muzzle; public Transform[] wheels; public float[] radii; public Renderer[] tracks, near, far; public LODGroup lod; public int team; public float pace = 3.4f, half = 3.6f, wide = 1.75f; [Tooltip("기관포를 쏘는 장갑차")] public bool light; int belt; float nextRound;
        /// <summary>앞으로 지나갈 자리들 (x, z). 끝에 닿으면 멈추어 싸운다.</summary>
        public Vector2[] road = new Vector2[0]; public int Team => team; public bool Dead { get; private set; } public float Armor { get; private set; } = 100f; public string Label = "전차";
        /// <summary>플레이어를 겨누고 있는 정도 (0~1). 1이면 곧 쏜다.</summary>
        public float Threat { get; private set; }

        int leg; float speed, yaw, turretYaw, gunPitch, kick, nextShot, nextLook, nextBurst, burstLeft, roll, smoke, dust, sunk, popped; Vector3 popSpeed, popTurn, up = Vector3.up; Vector3? aim; Tank rival; bool atMe; Material[] skins; AudioSource engine; static readonly int Shift = Shader.PropertyToID("_BaseMap_ST"); Vector3 lastMe; float still;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);
        public void Begin(Vector2 at, Vector2[] way) { road = way; leg = 0; transform.position = Field.I.On(at.x, at.y); Vector2 d = way.Length > 0 ? way[0] - at : new Vector2(0, team == 0 ? 1 : -1); yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; nextShot = Time.time + Random.Range(3f, 8f); nextLook = Time.time + Random.Range(0f, 2f); Rest(1f); }
        /// <summary>이 길을 이어서 간다.</summary>
        public void Go(Vector2[] more) { var way = new List<Vector2>(); for (int i = leg; i < road.Length; i++) way.Add(road[i]); way.AddRange(more); road = way.ToArray(); leg = 0; }
        void Start() { if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) skins = System.Array.ConvertAll(tracks, t => t.material); engine = SoundBank.Loop(SoundId.Engine, transform, 0f, 9f); if (engine != null) { engine.pitch = Random.Range(.88f, 1.06f); engine.maxDistance = 320f; engine.time = Random.Range(0f, 1.5f); } }

        /// 땅의 기울기에 맞춰 앉는다
        void Rest(float ease)
        {
            Vector3 p = transform.position, f = Quaternion.Euler(0, yaw, 0) * Vector3.forward, r = Quaternion.Euler(0, yaw, 0) * Vector3.right; float H(Vector3 q) => Field.I.Height(q); float a = H(p + f * half * .75f), b = H(p - f * half * .75f), c = H(p + r * wide * .8f), d = H(p - r * wide * .8f);
            up = Vector3.Slerp(up, Vector3.Cross(f * half * 1.5f + Vector3.up * (a - b), r * wide * 1.6f + Vector3.up * (c - d)).normalized, ease); float y = Mathf.Max((a + b) * .5f, (c + d) * .5f) - .03f; p.y = Mathf.Lerp(p.y, y, ease); transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(f, up), up));
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; if (Dead) { Burn(dt); return; } var b = Battle.I; Vector3 at = transform.position; bool fighting = !b.over;
            // ---- 움직임: 앞에 우리 편이나 플레이어가 있으면 선다
            Vector2 here = new(at.x, at.z); if (leg < road.Length && (road[leg] - here).magnitude < 3f) leg++; float want = 0f; if (b.over && team == 1 && leg >= road.Length) { road = new[] { new Vector2(at.x + 6f, at.z + 16f), new Vector2(at.x * .8f, 262f) }; leg = 0; }
            if (leg < road.Length) { Vector2 d = road[leg] - here; float to = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(yaw, to); yaw += Mathf.Clamp(off, -26f * dt, 26f * dt); want = pace * Mathf.Clamp01(1.15f - Mathf.Abs(off) / 40f); if (Time.time > nextLook) blocked = Blocked(); if (blocked) want = 0f; }
            speed = Mathf.MoveTowards(speed, want, (want > speed ? 1.5f : 4f) * dt); transform.position += Quaternion.Euler(0, yaw, 0) * Vector3.forward * (speed * dt); Rest(1f - Mathf.Exp(-5f * dt)); roll += speed * dt;
            for (int i = 0; i < wheels.Length; i++) wheels[i].localRotation = Quaternion.Euler(roll / radii[i] * Mathf.Rad2Deg, 0, 0) * (wheels[i].localPosition.x < 0 ? Quaternion.Euler(0, 180f, 0) : Quaternion.identity); if (skins != null) foreach (var m in skins) m.SetVector(Shift, new Vector4(1, 1, 0, roll / .6f));
            if (engine != null) engine.volume = Mathf.MoveTowards(engine.volume, .30f + .5f * Mathf.Clamp01(speed / 3f), dt); if (speed > .8f && (dust += dt * speed) > 1.5f) { dust = 0; Fx.Smoke(at - transform.forward * half + transform.right * Random.Range(-1.3f, 1.3f) + Vector3.up * .3f, Vector3.up * .5f + Random.insideUnitSphere * .4f, Random.Range(1.6f, 2.8f), 2.6f, new Color(.42f, .35f, .27f, .22f)); }
            // ---- 표적
            if (Time.time > nextLook) { nextLook = Time.time + Random.Range(.8f, 1.3f); if (fighting) Look(b); else { aim = null; atMe = false; rival = null; } } if (atMe) { aim = b.rig.ChestPosition; if (!b.rig.CanAct) atMe = false; } else if (rival != null) { if (rival.Dead) { rival = null; aim = null; } else aim = rival.transform.position + Vector3.up * 1.4f; }
            float ty = 0f, gp = 0f; if (aim.HasValue) { Vector3 l = transform.InverseTransformPoint(aim.Value) - turret.localPosition; ty = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; gp = Mathf.Clamp(-Mathf.Atan2(l.y - .3f, new Vector2(l.x, l.z).magnitude) * Mathf.Rad2Deg, -16f, 8f); }
            float left = Mathf.DeltaAngle(turretYaw, ty); turretYaw += Mathf.Clamp(left, -24f * dt, 24f * dt); gunPitch = Mathf.MoveTowards(gunPitch, gp, 7f * dt); kick = Mathf.MoveTowards(kick, 0f, dt * .42f); turret.localRotation = Quaternion.Euler(0, turretYaw, 0); gun.localRotation = Quaternion.Euler(gunPitch, 0, 0); gun.localPosition = home + gun.localRotation * Vector3.back * (kick * kick * .55f);
            bool on = aim.HasValue && Mathf.Abs(left) < 1.6f; var c2 = b.rig.transform.position; still = Vector3.Distance(c2, lastMe) < 2.2f ? still + dt : 0f; if (still == 0f) lastMe = c2;
            Threat = atMe && on ? Mathf.MoveTowards(Threat, 1f, dt / 2.6f) : Mathf.MoveTowards(Threat, 0f, dt); if (on && Time.time > nextShot && (!atMe || Threat >= 1f)) Shoot(b); if (light && belt > 0 && Time.time > nextRound) Round(b); if (fighting) Rattle(b);
        }
        bool blocked; public Vector3 home;

        bool Blocked()
        {
            Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward, p = transform.position; bool Ahead(Vector3 q, float reach) { Vector3 d = q - p; d.y = 0; float z = Vector3.Dot(d, f); return z > 0 && z < half + reach && Mathf.Abs(Vector3.Cross(f, d).y) < wide + .9f; } if (Ahead(Battle.I.rig.transform.position, 5f)) return true; foreach (var t in All) if (t != this && Ahead(t.transform.position, 5.5f)) return true; return false;
        }

        void Look(Battle b)
        {
            Vector3 eye = turret.position + Vector3.up * .8f; atMe = false; rival = null; aim = null; bool See(Vector3 q) => Field.I.Sees(eye, q) && !Physics.Linecast(eye + (q - eye).normalized * 4.6f, q, Layers.WorldMask, QueryTriggerInteraction.Ignore);
            if (team == 1 && b.rig.CanAct && Time.time > b.tankTruce) { float d = Vector3.Distance(eye, b.rig.EyePosition); bool taken = false; foreach (var t in All) taken |= t != this && t.atMe; bool noticed = d < 130f && (d < 45f || Roles.I.Current == Roles.Bazooka || b.LastShot > Time.time - 5f || Random.value < .35f); if (!taken && noticed && See(b.rig.EyePosition)) { atMe = true; return; } }
            float best = 230f; foreach (var t in All) if (t.team != team && !t.Dead) { float d = Vector3.Distance(eye, t.transform.position); if (d < best && Random.value < .75f && See(t.transform.position + Vector3.up * 1.5f)) { best = d; rival = t; } } if (rival != null) return;
            for (int tries = 0; tries < 14; tries++) { int half_ = b.Men.Length / 2, i = Random.Range(0, half_) + (team == 0 ? half_ : 0); var m = b.Men[i]; if (m.alive == 0) continue; Vector3 q = Field.I.On(m.pos.x, m.pos.y, 1f); float d = Vector3.Distance(eye, q); if (d < 26f || d > 200f || Vector3.Angle(transform.forward, q - eye) > 75f || !See(q)) continue; aim = q; return; }
        }

        /// 장갑차의 기관포: 작은 포탄이 줄지어 떨어진다
        void Round(Battle b)
        {
            belt--; nextRound = Time.time + .17f; Vector3 from = muzzle.position, to = (aim ?? from + muzzle.forward * 60f) + Random.insideUnitSphere * (atMe ? still > 1.4f ? 1.5f : 3.0f : 2.4f); kick = .55f; Fx.Smoke(from, muzzle.forward * 2f, .7f, .5f, new Color(.6f, .57f, .52f, .35f)); SoundBank.PlayAt(SoundId.HeavyShot, from, 1f, Random.Range(.55f, .62f));
            Vector3 way = (to - from).normalized; if (Physics.Linecast(from + way * 1.5f, to + way * 6f, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore)) to = wall.point; b.Tracer(from, to, true); Fx.Explosion(to, .16f, .42f); b.Harm(to, 3.4f, 30f); if (rival != null) rival.Strike(to, way, -1); else if (Random.value < .3f) b.Sweep(to, 2.4f, 1 - team, way);
        }
        void Shoot(Battle b)
        {
            if (light) { belt = Random.Range(5, 9); nextShot = Time.time + Random.Range(4.5f, 7f); if (atMe) Threat = .35f; return; }
            Vector3 from = muzzle.position, dir = muzzle.forward, to = aim.Value; nextShot = Time.time + Random.Range(6.5f, 9.5f); kick = 1f; Fx.Cannon(from, dir); Fx.Smoke(transform.position + Vector3.up * .5f + transform.forward * half, Vector3.up * .3f, 3.4f, 2.2f, new Color(.42f, .35f, .27f, .3f)); float ear = Vector3.Distance(from, b.rig.EyePosition); b.Later(ear / 340f, SoundId.Cannon, from, 1f, Random.Range(.92f, 1.06f), 16f); b.rig.controller.Shake(Mathf.Clamp01(1f - ear / 45f) * .55f);
            Vector3 off = Random.insideUnitSphere; off.y = 0; if (atMe) { Threat = 0f; to = b.rig.transform.position + off.normalized * (still > 1.6f ? Random.Range(1.2f, 4.2f) : Random.Range(4f, 8.5f)); } else if (rival != null) { bool hit = Random.value < .55f; if (hit) { b.Tracer(from, to, true); rival.Strike(to + (from - to).normalized * 1.6f, (to - from).normalized, -1); b.Boom(to, .7f, SoundId.Boom); return; } to += off.normalized * Random.Range(3f, 7f); } else to += off * 5f;
            Vector3 way = (to - from).normalized; to.y = Field.I.Height(to) + .1f; if (Physics.Linecast(from + way * 1.5f, to, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore)) to = wall.point; b.Tracer(from, to, true); b.Burst(to, .62f, 5.2f, -1, false); b.Harm(to, 8.5f, 88f);
        }

        /// 포탑 옆 기관총: 가까운 상대를 훑는다
        void Rattle(Battle b)
        {
            if (Time.time < nextBurst || !aim.HasValue || rival != null) return; if (burstLeft <= 0) { burstLeft = Random.Range(6, 13); nextBurst = Time.time + Random.Range(1.6f, 3.8f); return; } burstLeft--; nextBurst = Time.time + .09f; Vector3 from = gun.position + turret.forward * 1.2f + turret.right * .3f, to = aim.Value + Random.insideUnitSphere * (atMe ? 1.5f : 2.6f); if (Mathf.Abs(Mathf.DeltaAngle(turretYaw, Mathf.Atan2(transform.InverseTransformPoint(to).x, transform.InverseTransformPoint(to).z) * Mathf.Rad2Deg)) > 6f) return;
            bool open = !Physics.Linecast(from, to, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore) || wall.collider.GetComponentInParent<Tank>() == this; if (!open) to = wall.point; b.Tracer(from, to, burstLeft % 3 == 0); if (Vector3.Distance(from, b.rig.EyePosition) < 170f) SoundBank.PlayAt(SoundId.HeavyShot, from, .55f, Random.Range(.8f, .92f));
            if (atMe && open && Random.value < .10f * b.Exposed(true) * (b.rig.controller.IsProne ? .35f : b.rig.controller.IsMoving ? .6f : 1f)) b.Wound(11f, from); else if (atMe) SoundBank.PlayAt(SoundId.Whizz, b.rig.EyePosition + Random.onUnitSphere, .5f); else if (Random.value < .05f) b.Sweep(to, 2.2f, 1 - team, to - from);
        }

        /// <summary>포탄이나 로켓에 맞았다. by가 플레이어면 옆과 뒤 한 발, 앞 두 발에 멈춘다.</summary>
        public void Strike(Vector3 at, Vector3 dir, int by)
        {
            Fx.Explosion(at, .45f, .6f); if (Dead) return; float face = Vector3.Dot(dir, transform.forward), harm = by == War.Me ? face < -.62f && !light ? 55f : 100f : Random.Range(9f, 17f); Armor -= harm; if (by == War.Me) { Battle.I.TankHurt?.Invoke(this, Armor <= 0f); if (Armor > 0f && team == 1) { nextShot = Mathf.Min(nextShot, Time.time + 3f); } } if (Armor <= 0f) Die();
        }
        /// <summary>곁에서 터진 큰 포탄.</summary>
        public void Shell(float distance, int by) { if (!Dead && distance < 4.2f) Strike(transform.position + Vector3.up, Vector3.up, by); }

        void Die()
        {
            Dead = true; Threat = 0f; speed = 0f; if (engine != null) engine.Stop(); Vector3 p = transform.position; Fx.Explosion(p + Vector3.up * 1.6f, 1f, 1.25f); Battle.I.Boom(p, 1f, SoundId.Boom); Battle.I.Blast(p, 5f, -1); Battle.I.Harm(p, 7f, 60f); popped = 0f; popSpeed = transform.up * Random.Range(5.5f, 8.5f) + Random.insideUnitSphere * 1.4f; popTurn = new Vector3(Random.Range(-70f, 70f), Random.Range(-50f, 50f), Random.Range(-60f, 60f));
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (System.Array.IndexOf(tracks, r) < 0) foreach (var m in r.materials) { m.SetColor("_BaseColor", new Color(.15f, .13f, .12f)); m.SetFloat("_Smoothness", .35f); } gunPitch = 7f; gun.localRotation = Quaternion.Euler(gunPitch, 0, 0);
            var light = new GameObject("불빛").AddComponent<Light>(); light.transform.SetParent(transform, false); light.transform.localPosition = Vector3.up * 2.6f; light.color = new Color(1f, .5f, .2f); light.range = 13f; light.gameObject.AddComponent<Flicker>().baseIntensity = 9f; fire = light; Battle.I.Fallen(this);
        }
        Light fire;

        void Burn(float dt)
        {
            sunk += dt; if (popped >= 0f)      // 포탑이 튀어 올랐다가 비스듬히 얹힌다
            {
                popSpeed += Vector3.down * 16f * dt; turret.position += popSpeed * dt; turret.Rotate(popTurn * dt, Space.Self); popped += dt; Vector3 l = transform.InverseTransformPoint(turret.position), rest = turretHome; if (l.y < rest.y - .12f && popSpeed.y < 0f) { l.y = rest.y - .12f; turret.position = transform.TransformPoint(l); Vector3 e = turret.localEulerAngles; turret.localRotation = Quaternion.Euler(Mathf.Clamp(Mathf.DeltaAngle(0, e.x), -9f, 9f), e.y, Mathf.Clamp(Mathf.DeltaAngle(0, e.z), -11f, 11f)); popped = -1f; Fx.Smoke(turret.position, Vector3.up, 3f, 2f, new Color(.2f, .18f, .16f, .5f)); }
            }
            if (sunk > 60f && fire != null) { Destroy(fire.gameObject); fire = null; } smoke -= dt; if (smoke > 0f) return; float young = Mathf.Clamp01(1f - sunk / 60f); smoke = Mathf.Lerp(.55f, .16f, young); Vector3 at = transform.position + transform.up * 1.7f; if (young > 0f) Fx.Flame(at + Random.insideUnitSphere * .6f, Random.Range(1.2f, 2.2f) * (.4f + .6f * young)); Fx.Smoke(at + Vector3.up * 1.2f, Vector3.up * Random.Range(2.4f, 3.8f) + new Vector3(.8f, 0, .1f), Random.Range(2.2f, 3.6f), Random.Range(6f, 9f), new Color(.045f, .042f, .040f, Mathf.Lerp(.34f, .72f, young)));
        }
        public Vector3 turretHome;

        /// <summary>날아가는 것이 이번 장면에 지나는 길에 상대 전차가 있는가. 충돌체보다 조금 넉넉하게 본다.</summary>
        public static Tank Hit(Vector3 a, Vector3 d, float l, int team, out Vector3 at)
        {
            at = default; Tank best = null; float near = l; foreach (var t in All)
            {
                if (t.team == team || t.Dead) continue; Vector3 o = t.transform.InverseTransformPoint(a), v = t.transform.InverseTransformDirection(d); var box = new Bounds(new Vector3(0, 1.2f, -.1f), new Vector3(t.wide * 2 + .5f, 2.5f, t.half * 2 + .4f)); if (box.IntersectRay(new Ray(o, v), out float x) && x < near) { near = Mathf.Max(0, x); best = t; at = a + d * near; }
            } return best;
        }
    }
}
