using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace WayHome
{
    public enum EnemyState { Patrol, Investigate, Combat, Search, Dead }

    /// <summary>순찰 → 의심 → 교전(엄폐, 내다보기, 점사, 이동) → 수색.</summary>
    [RequireComponent(typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        enum Step { Move, Hide, Peek, Burst }

        public GameBalance balance;
        public EnemyKind kind;
        public FigureAnimator figure;
        public Transform eyes, muzzle;
        public Vector3[] patrolPoints;
        public float viewDistance = 38f, viewAngle = 110f, dull = 1f;      // dull: 알아채는 데 걸리는 시간의 배수

        public EnemyState State { get; private set; }
        public Health Health { get; private set; }
        /// <summary>의심 정도. 1이 되면 발각.</summary>
        public float Suspicion { get; private set; }
        /// <summary>마지막으로 총을 쏜 시각. 총소리가 나면 레이더에 잡힌다.</summary>
        public float LastFired { get; private set; } = -999f;
        [NoAutoStaticsCleanup] public static readonly List<EnemyAI> All = new List<EnemyAI>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        EnemySpec spec;
        NavMeshAgent agent;
        Step step;
        Vector3 lastKnown;
        bool hasCover, seesPlayer, firstShotFired;
        float nextSense, spottedAt, lastSeen = -999f, stepUntil, nextBurst, nextRound, waitUntil, searchUntil;
        int patrolIndex, roundsLeft, bursts;

        PlayerRig Player => PlayerRig.Instance;
        bool blind;

        // 동료가 쓰러진 것을 본 뒤로는 조심한다. 모퉁이 앞에서 멈추고, 살짝 내다보고, 물러났다가 나아간다
        enum Creep { None, Walk, Listen, Out, Look, Back }
        Creep creep; Vector3[] legs; int leg; float creepUntil, wary, pause; Vector3 stand, edge, ahead;
        /// <summary>모퉁이에서 내다보는 중인가. 시험이 본다.</summary>
        public bool Peeking => creep is Creep.Listen or Creep.Out or Creep.Look or Creep.Back;
        // 정문으로 쳐들어오는 적: 플레이어만이 아니라 함께 지키는 사람들과도 싸운다
        System.Func<EnemyAI, Transform> storm; Transform mark; bool atMark, turn;
        /// <summary>자리를 지키지 않고 밀고 들어온다. target은 플레이어 말고 노릴 사람을 고른다.</summary>
        public void Storm(System.Func<EnemyAI, Transform> target) { storm = target; mark = target(this); EnterCombat(mark != null ? mark.position : Player.transform.position, false); }

        /// <summary>플레이어를 놓치고 순찰로 돌아간다. 그 뒤로는 찾지 않는다.</summary>
        public void LoseTrack()
        {
            blind = true; seesPlayer = false;
            if (State == EnemyState.Dead) return;
            ShooterLimit.Release(this); figure.crouch = 0; Calm();
        }

        void Awake()
        {
            spec = balance.Get(kind);
            Health = GetComponent<Health>();
            Health.Init(spec.health);
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
        }

        void OnEnable() { All.Add(this); Noise.Emitted += OnNoise; }
        void OnDisable() { All.Remove(this); Noise.Emitted -= OnNoise; ShooterLimit.Release(this); }

        void Start()
        {
            agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = .35f; agent.height = 1.8f; agent.acceleration = 14f; agent.angularSpeed = 420f;
            agent.stoppingDistance = .2f;
            nextSense = Time.time + Random.value * .1f;
        }

        void Update()
        {
            if (State == EnemyState.Dead || Player == null) return;
            if (!GameSession.IsPlaying) { agent.isStopped = true; figure.speed = 0; return; }
            agent.isStopped = false;

            if (Time.time >= nextSense) { Sense(.1f); nextSense = Time.time + .1f; }
            switch (State)
            {
                case EnemyState.Patrol: Patrol(); break;
                case EnemyState.Investigate: Investigate(); break;
                case EnemyState.Combat: Combat(); break;
                case EnemyState.Search: Search(); break;
            }
            figure.speed = agent.velocity.magnitude;
            figure.aiming = State == EnemyState.Combat && step != Step.Move || State != EnemyState.Combat && (seesPlayer || creep != Creep.None && Time.time < wary || Peeking);
            figure.lookAround = State == EnemyState.Search ? 1f : State == EnemyState.Patrol ? .6f : .25f;
            UpdateAimPitch();
        }

        // ---------- 감각 ----------
        void Sense(float interval)
        {
            seesPlayer = CanSeePlayer(out float distance);
            if (seesPlayer)
            {
                lastSeen = Time.time;
                lastKnown = Player.transform.position;
                if (State == EnemyState.Combat) return;
                float seconds = Mathf.Lerp(.25f, 1.7f, distance / viewDistance) * dull; if (distance < 9f || Peeking) seconds *= .6f;      // 코앞에서 마주치거나 내다보다가 보면 바로 안다
                if (Player.controller.IsProne) seconds *= 2.8f; else if (Player.controller.IsCrouching) seconds *= 1.6f;
                if (Player.phone.LightOn) seconds *= .5f;
                if (State != EnemyState.Patrol) seconds *= .6f;
                Suspicion += interval / seconds;
                if (Suspicion >= 1f) EnterCombat(Player.transform.position, true);
                else if (Suspicion > .45f && State == EnemyState.Patrol) StartInvestigate(Player.transform.position);
            }
            else if (State == EnemyState.Patrol) Suspicion = Mathf.Max(0f, Suspicion - interval * .25f);
        }

        /// 뒷산 비탈의 덤불에서 몸을 낮추면 멀리서는 보이지 않는다 (쏘면 소리로 들킨다)
        bool InBrush => Mission1.Instance != null && Player.transform.position.z > 101f && (Player.controller.IsCrouching || Player.controller.IsProne) && !Player.phone.LightOn;
        bool CanSeePlayer(out float distance)
        {
            Vector3 target = Player.EyePosition;
            Vector3 to = target - eyes.position;
            distance = to.magnitude;
            if (blind || Player.health.IsDead || distance > (storm != null ? Mathf.Max(viewDistance, 60f) : viewDistance) * (Player.phone.LightOn ? 1.3f : 1f)) return false;
            if (distance > 13f && InBrush) return false;
            float angle = State == EnemyState.Combat ? 170f : viewAngle;
            if (distance > 1.6f && Vector3.Angle(Flat(transform.forward), Flat(to)) > angle * .5f) return false;
            return !Physics.Linecast(eyes.position, target, Layers.WorldMask, QueryTriggerInteraction.Ignore)
                || !Physics.Linecast(eyes.position, Player.ChestPosition, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void OnNoise(Vector3 position, float radius)
        {
            if (blind || State == EnemyState.Dead || agent == null || (position - transform.position).sqrMagnitude > radius * radius) return;
            if (State == EnemyState.Combat) { if (!seesPlayer && radius > 20f) lastKnown = position; return; }
            // 소리로는 대강의 위치만 안다
            Vector2 blur = Random.insideUnitCircle * Mathf.Clamp(radius * .08f, .5f, 4f);
            StartInvestigate(position + new Vector3(blur.x, 0, blur.y));
        }

        void OnDamaged(DamageInfo info)
        {
            if (Health.IsDead) return;
            figure.Flinch();
            EnterCombat(info.sourcePosition, false);
        }

        // ---------- 평시 ----------
        void Patrol()
        {
            agent.speed = 1.4f;
            figure.crouch = 0;
            if (seesPlayer) { Freeze(); waitUntil = Time.time + 1.2f; return; }      // 누가 보이면 걸음을 멈추고 총을 겨눈 채 확인한다
            if (Time.time < pause) { Freeze(false); return; }
            if (patrolPoints == null || patrolPoints.Length == 0 || Time.time < waitUntil || !Arrived()) return;
            agent.SetDestination(patrolPoints[patrolIndex]);
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            waitUntil = Time.time + Random.Range(2f, 5f);
        }

        void StartInvestigate(Vector3 position)
        {
            State = EnemyState.Investigate;
            lastKnown = position;
            Sneak(position);
            searchUntil = Time.time + 24f;
        }

        void Investigate()
        {
            if (seesPlayer) { Freeze(); creep = Creep.None; Sneaked(lastKnown); return; }
            if (Creeping()) { if (Time.time > searchUntil) Calm(); return; }
            if (Arrived()) { BeginSearch(6f); return; }
            if (Time.time > searchUntil) Calm();
        }

        void BeginSearch(float seconds)
        {
            State = EnemyState.Search;
            figure.crouch = 0;
            ShooterLimit.Release(this);
            searchUntil = Time.time + seconds;
            Sneak(lastKnown);
        }

        void Search()
        {
            if (seesPlayer) { Freeze(); Sneaked(lastKnown); return; }
            if (Time.time > searchUntil) { Calm(); return; }
            if (Creeping()) return;
            if (!Arrived() || Time.time < waitUntil) return;
            Vector2 r = Random.insideUnitCircle * 7f;
            Sneak(lastKnown + new Vector3(r.x, 0, r.y));
            waitUntil = Time.time + Random.Range(1f, 2f);
        }

        /// 그 자리에 서서 보이는 쪽을 겨눈다
        void Freeze(bool face = true) { if (agent.isOnNavMesh) { agent.ResetPath(); agent.velocity = Vector3.MoveTowards(agent.velocity, Vector3.zero, 12f * Time.deltaTime); } if (face) Face(lastKnown); }
        /// 보이던 사람이 사라지면 그 자리로 다시 살피며 간다
        void Sneaked(Vector3 to) { creep = Creep.None; legs = null; again = to; }
        Vector3? again;

        /// 길을 모퉁이마다 끊어서 간다
        void Sneak(Vector3 to)
        {
            again = null; creep = Creep.None; legs = null; if (agent == null || !agent.isOnNavMesh) return; if (!NavMesh.SamplePosition(to, out var nav, 4f, NavMesh.AllAreas)) return; var way = new NavMeshPath(); if (!agent.CalculatePath(nav.position, way) || way.corners.Length < 2) { GoTo(to, 2.2f); return; } legs = way.corners; leg = 1; Next();
        }
        void Next()
        {
            if (legs == null || leg >= legs.Length) { creep = Creep.None; agent.updateRotation = true; return; }
            Vector3 way = Flat(legs[leg] - legs[leg - 1]); bool last = leg == legs.Length - 1; stand = legs[leg]; if (!last) { ahead = Flat(legs[leg + 1] - legs[leg]).normalized; stand -= way.normalized * Mathf.Min(.75f, way.magnitude * .6f); edge = legs[leg] + ahead * .35f; } creep = Creep.Walk; agent.updateRotation = true; GoTo(stand, Time.time < wary ? 1.9f : 2.5f); creepUntil = Time.time + 12f;
        }
        /// <returns>아직 살피며 가는 중인가</returns>
        bool Creeping()
        {
            if (again is Vector3 to) Sneak(to); if (creep == Creep.None) return false; figure.crouch = 0f;
            switch (creep)
            {
                case Creep.Walk:
                    if (!Arrived() && Time.time < creepUntil) return true; if (leg >= legs.Length - 1) { creep = Creep.None; legs = null; return false; }
                    // 꺾인 뒤가 이미 보이면 그냥 지나간다
                    if (Vector3.Angle(Flat(legs[leg] - legs[leg - 1]), ahead) < 24f || !Physics.Linecast(eyes.position, legs[leg] + ahead * 5f + Vector3.up * 1.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { leg++; Next(); return true; }
                    creep = Creep.Listen; creepUntil = Time.time + Random.Range(.35f, .9f) + (Time.time < wary ? .5f : 0f); agent.updateRotation = false; return true;
                case Creep.Listen: Face(transform.position + ahead * 4f); figure.crouch = Time.time < wary ? .5f : 0f; if (Time.time > creepUntil) { creep = Creep.Out; GoTo(edge, 1.5f); creepUntil = Time.time + 1.1f; } return true;
                case Creep.Out: Face(transform.position + ahead * 4f); if (Arrived() || Time.time > creepUntil) { creep = Creep.Look; creepUntil = Time.time + Random.Range(.45f, .8f); } return true;
                case Creep.Look: Face(transform.position + ahead * 4f); if (Time.time < creepUntil) return true; if (Time.time < wary) { creep = Creep.Back; GoTo(stand, 1.7f); creepUntil = Time.time + Random.Range(.8f, 1.3f); } else { leg++; Next(); } return true;
                case Creep.Back: Face(transform.position + ahead * 4f); if (Time.time > creepUntil) { leg++; Next(); } return true;
            }
            return false;
        }

        /// 가까이에서 동료가 쓰러졌다: 멈칫하고, 그 자리를 조심스럽게 살핀다
        void Mourn(Vector3 where) { if (blind || State == EnemyState.Dead) return; wary = Time.time + 45f; if (State == EnemyState.Combat) return; pause = Time.time + Random.Range(.5f, 1.3f); Suspicion = Mathf.Max(Suspicion, .55f); StartInvestigate(where); }

        void Calm() { creep = Creep.None; legs = null; again = null; if (agent != null) agent.updateRotation = true; State = EnemyState.Patrol; Suspicion = 0f; waitUntil = Time.time + 1f; }

        // ---------- 교전 ----------
        void EnterCombat(Vector3 position, bool sighted)
        {
            lastKnown = position;
            Suspicion = 1f;
            if (State == EnemyState.Combat) return;
            State = EnemyState.Combat; creep = Creep.None; legs = null; again = null; if (agent != null) agent.updateRotation = true;
            spottedAt = lastSeen = Time.time;
            firstShotFired = false;
            bursts = 0;
            hasCover = false;
            if (!sighted) { BeginMove(); return; }
            // 직접 봤으면 그 자리에서 먼저 쏘고, 그다음 엄폐물로 뛴다
            Shout();
            if (agent.isOnNavMesh) agent.ResetPath();
            BeginPeek();
        }

        // 본 사람만 외친다. 전해 들은 사람은 다시 전하지 않는다.
        void Shout()
        {
            foreach (var other in All)
                if (other != this && other.State != EnemyState.Dead && other.State != EnemyState.Combat
                    && Vector3.Distance(other.transform.position, transform.position) < 16f)
                    other.EnterCombat(lastKnown, false);
        }

        void Combat()
        {
            if (storm != null) { lastSeen = Time.time; if (mark == null || Random.value < Time.deltaTime * .15f) mark = storm(this); if (!seesPlayer && mark != null) lastKnown = mark.position; }
            if (Time.time - lastSeen > (step == Step.Move && !hasCover ? 3f : 5.5f)) { BeginSearch(20f); return; }      // 놓쳤으면 있던 자리로 걸어 나가지 않고 살피며 다가간다
            Face(atMark && mark != null ? mark.position : lastKnown);
            switch (step)
            {
                case Step.Move:
                    figure.crouch = 0;
                    if (Arrived() || Time.time > stepUntil) { if (agent.isOnNavMesh) agent.ResetPath(); if (hasCover) BeginHide(); else BeginPeek(); }
                    break;
                case Step.Hide:
                    figure.crouch = 1;
                    if (Time.time > stepUntil) BeginPeek();
                    break;
                case Step.Peek:
                    figure.crouch = 0; Pick();
                    bool ready = (atMark ? MarkSeen() : seesPlayer) && Time.time >= spottedAt + balance.reactionSeconds && Time.time >= nextBurst;
                    if (ready && Time.time > stepUntil - 2.1f && (atMark || ShooterLimit.TryAcquire(this, balance.maxSimultaneousShooters)))
                    {
                        step = Step.Burst;
                        roundsLeft = spec.burst;
                        nextRound = Time.time;
                    }
                    else if (Time.time > stepUntil) BeginMove();
                    break;
                case Step.Burst:
                    if (Time.time < nextRound) break;
                    FireRound();
                    nextRound = Time.time + .1f;
                    if (--roundsLeft > 0) break;
                    ShooterLimit.Release(this);
                    nextBurst = Time.time + spec.burst / spec.shotsPerSecond - spec.burst * .1f;
                    if (++bursts % 3 == 0 || (bursts == 1 && !hasCover)) BeginMove();
                    else if (hasCover) BeginHide();
                    else BeginPeek();
                    break;
            }
        }

        void BeginMove()
        {
            step = Step.Move;
            stepUntil = Time.time + 5f;
            hasCover = FindCover(out Vector3 spot);
            if (!hasCover)
            {
                Vector3 to = Flat(lastKnown - transform.position);
                float advance = to.magnitude > 18f || !seesPlayer ? 6f : 0f;
                spot = transform.position + to.normalized * advance + Vector3.Cross(Vector3.up, to.normalized) * Random.Range(-4f, 4f);
            }
            GoTo(spot, kind == EnemyKind.Assault ? 4.6f : 3.7f);
        }

        void BeginHide() { step = Step.Hide; stepUntil = Time.time + Random.Range(.7f, 1.6f); }
        void BeginPeek() { step = Step.Peek; stepUntil = Time.time + 2.4f; turn = Random.value < .45f; Pick(); }
        /// 숨어 있을 때는 플레이어가 안 보인다. 그래서 누구를 쏠지는 일어선 뒤에 정한다
        void Pick() => atMark = storm != null && mark != null && (!seesPlayer || turn);
        bool MarkSeen() => mark != null && !Physics.Linecast(eyes.position, mark.position + Vector3.up * .25f, Layers.WorldMask, QueryTriggerInteraction.Ignore);

        /// 앉으면 가려지고 서면 플레이어가 보이는 자리를 찾는다.
        bool FindCover(out Vector3 best)
        {
            best = transform.position;
            float bestScore = float.MaxValue;
            Vector3 threat = lastKnown + Vector3.up * 1.6f;
            float wanted = kind == EnemyKind.Assault ? 7f : 15f;
            for (int i = 0; i < 28; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(1.5f, 13f);
                if (!NavMesh.SamplePosition(transform.position + new Vector3(r.x, 0, r.y), out var nav, 1f, NavMesh.AllAreas)) continue;
                float range = Vector3.Distance(nav.position, lastKnown);
                if (range < 5f || range > 34f) continue;
                if (!Physics.Linecast(threat, nav.position + Vector3.up * 1.05f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Linecast(threat, nav.position + Vector3.up * 1.6f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                float score = r.magnitude * .6f + Mathf.Abs(range - wanted) * .5f + Random.value * 3f;
                foreach (var other in All)
                    if (other != this && other.State != EnemyState.Dead && Vector3.Distance(other.transform.position, nav.position) < 2.5f) score += 20f;
                if (score < bestScore) { bestScore = score; best = nav.position; }
            }
            return bestScore < 1000f;
        }

        void FireRound()
        {
            LastFired = Time.time;
            if (atMark && mark != null)      // 함께 지키는 사람을 쏜다. 맞고 쓰러지는 것은 이야기가 정한다
            {
                Vector3 mouth = muzzle.position, dir = (mark.position + Vector3.down * Random.Range(-.45f, .5f) + Random.insideUnitSphere * .5f - mouth).normalized, stop = mouth + dir * 120f; if (Physics.Raycast(mouth, dir, out var struck, 120f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) { stop = struck.point; Fx.Impact(struck.point, struck.normal); SoundBank.PlayAt(SoundId.Impact, struck.point, .5f); }
                figure.Recoil(); Fx.MuzzleFlash(mouth, dir); Fx.Tracer(mouth, stop); SoundBank.PlayAt(SoundId.EnemyShot, mouth, 1f); return;
            }
            Vector3 origin = muzzle.position, chest = Player.ChestPosition;
            // 가슴이 모래주머니에 가려 있으면 그 위로 드러난 어깨와 머리를 노린다. 작은 과녁이라 덜 맞는다
            bool low = Physics.Linecast(origin, chest, Layers.WorldMask, QueryTriggerInteraction.Ignore) && !Physics.Linecast(origin, Player.EyePosition, Layers.WorldMask, QueryTriggerInteraction.Ignore); if (low) chest = Player.EyePosition + Vector3.down * .06f;
            Vector3 aim = (chest - origin).normalized;
            bool hit = Random.value < spec.accuracy * (low ? .75f : 1f) * (Player.controller.PlanarSpeed > 3.2f ? Vector3.Distance(origin, chest) > 14f ? .4f : .65f : 1f);      // 멀리서 뛰는 사람은 맞히기 어렵다
            // 화면 밖의 적이 쏘는 첫 발은 반드시 빗나간다
            if (!firstShotFired)
            {
                firstShotFired = true;
                Vector3 v = Player.controller.cam.WorldToViewportPoint(eyes.position);
                if (v.z < 0 || v.x < 0 || v.x > 1 || v.y < 0 || v.y > 1) hit = false;
            }
            if (!hit)
            {
                Vector3 side = Vector3.Cross(aim, Vector3.up).normalized;
                float a = Random.Range(-.3f, Mathf.PI + .3f);
                aim = (chest + (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * Random.Range(.7f, 1.6f) - origin).normalized;
            }

            Vector3 end;
            float distance = Vector3.Distance(origin, chest);
            if (Physics.Raycast(origin, aim, out var wall, 120f, Layers.WorldMask, QueryTriggerInteraction.Ignore) && (!hit || wall.distance < distance))
            {
                end = wall.point;
                Fx.Impact(wall.point, wall.normal);
                SoundBank.PlayAt(SoundId.Impact, wall.point, .5f);
            }
            else if (hit)
            {
                end = chest;
                Player.health.Apply(new DamageInfo { amount = spec.damage * balance.DamageScale, point = chest, direction = aim, sourcePosition = transform.position });
            }
            else end = origin + aim * 120f;

            if (!hit) SoundBank.PlayAt(SoundId.Whizz, chest + Random.onUnitSphere, .5f);
            figure.Recoil();
            Fx.MuzzleFlash(origin, aim);
            Fx.Tracer(origin, end);
            SoundBank.PlayAt(SoundId.EnemyShot, origin, 1f);
        }

        void OnDied(DamageInfo info)
        {
            State = EnemyState.Dead;
            ShooterLimit.Release(this);
            foreach (var other in All) if (other != this && (other.transform.position - transform.position).sqrMagnitude < 26f * 26f) other.Mourn(transform.position);
            if (agent != null) agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            figure.Die(info.direction);
            AmmoPickup.Drop(transform.position + Flat(info.direction).normalized * -.7f, balance.EnemyDrop);
            Telemetry.Kill();
        }

        // ---------- 도구 ----------
        bool Arrived() => !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .15f);

        void GoTo(Vector3 position, float speed)
        {
            if (agent == null || !agent.isOnNavMesh) return;
            agent.speed = speed;
            if (NavMesh.SamplePosition(position, out var nav, 4f, NavMesh.AllAreas)) agent.SetDestination(nav.position);
        }

        void Face(Vector3 point)
        {
            Vector3 to = Flat(point - transform.position);
            if (to.sqrMagnitude < .01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 480f * Time.deltaTime);
        }

        void UpdateAimPitch()
        {
            float target = 0f;
            if (State == EnemyState.Combat)
            {
                Vector3 to = lastKnown + Vector3.up * 1.2f - eyes.position;
                target = -Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg;
            }
            figure.aimPitch = Mathf.Lerp(figure.aimPitch, Mathf.Clamp(target, -40f, 40f), 8f * Time.deltaTime);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
