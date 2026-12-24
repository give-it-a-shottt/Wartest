using UnityEngine;
using Unity.Mathematics;
using Random = UnityEngine.Random;

namespace WayHome.War
{
    /// <summary>
    /// 기관총 고비의 선택. 건우가 앞장서다 다리를 맞고 들판에 쓰러진다. 플레이어가 하람이 있는 교통호까지 끌고 오면 구한 것이고,
    /// 기관총부터 잠재우면 하람이 나중에 데려온다. 어느 쪽이든 살지만, 건우는 그것을 기억한다.
    /// </summary>
    public class Rescue : MonoBehaviour
    {
        public enum State { Waiting, Running, Down, Dragged, Safe, Gone }
        public State Now { get; private set; } public bool Open => Now == State.Down || Now == State.Dragged;
        /// <summary>화면에 표시할 자리: 쓰러진 건우, 끄는 동안은 하람</summary>
        public Vector3 Mark => (Now == State.Dragged ? shelter : him.transform.position) + Vector3.up * 1.25f;
        public const float Slow = .46f, Rope = .92f, Near = 3.4f; static readonly Vector2 fallen = new(9, 30), trench = new(-7, 18);

        Mission2 mission; Battle b; PlayerRig rig; Performer him, medic; Vector3 shelter; float startAt, nag, smokeUntil, puff, grabbed; int said; bool smoked;
        static readonly string[] calls = { "최건우: 저 아직 여기 있어요…!", "이하람: 건우 씨 못 움직여요! 누가 좀 데려와 줘요!", "세진: 형, 건우 저기 있어요! 저 혼자는 못 끌어요!", "최건우: 총알이 자꾸 이쪽으로 와요…!" };

        /// 다친 사람에게 붙는 손잡이: [E]로 잡는다
        class Grip : MonoBehaviour, IInteractable { public Rescue r; public string Prompt => "건우를 끌고 가기"; public string Interact(PlayerRig rig) { r.Grab(); return null; } }

        public static Rescue Begin(Mission2 m)
        {
            if (m.story == null) return null; var r = new GameObject("건우 구하기").AddComponent<Rescue>(); r.mission = m; r.b = m.battle; r.rig = m.rig; r.him = m.story.geonu; r.medic = m.story.haram; r.startAt = Time.time + 3.5f; r.shelter = Field.I.On(trench.x, trench.y); return r;
        }

        void Hide(int mate) { int i = mission.Mates.First + mate; var men = b.Men; var m = men[i]; m.size = 0f; m.alive = 0; m.until = 1e9f; men[i] = m; }
        bool Clear(Vector2 p, float r) { foreach (var o in b.obstacles) if ((new Vector2(o.x, o.y) - p).sqrMagnitude < (o.z + r) * (o.z + r)) return false; return true; }
        bool Clear(Vector2 a, Vector2 c) { float l = Vector2.Distance(a, c); for (float t = 1.5f; t < l; t += .5f) if (!Clear(Vector2.Lerp(a, c, t / l), .35f)) return false; return true; }

        void Update()
        {
            if (Time.deltaTime <= 0f || Cinema.Playing) return; float now = Time.time; Vector3 me = rig.transform.position;
            if (now < smokeUntil && now > puff) { puff = now + .07f; Vector3 s = him.transform.position, to = mission.Nest.Muzzle - s; to.y = 0f; s += to.normalized * 4.5f; Vector2 o = Random.insideUnitCircle * 3.4f; Fx.Smoke(Field.I.On(s.x + o.x, s.z + o.y, Random.Range(.2f, 1.3f)), new Vector3(.4f, .35f, 0), Random.Range(2.6f, 4.4f), Random.Range(4f, 6f), new Color(.74f, .74f, .72f, .55f)); }
            switch (Now)
            {
                case State.Waiting:
                    if (now < startAt || rig.health.IsDead) return; var man = b.Men[mission.Mates.First + 1]; Vector2 from = new(man.pos.x, man.pos.y), best = fallen; bool ok = false;
                    for (int k = 0; k < 90 && !ok; k++) { Vector2 p = fallen + Random.insideUnitCircle * (k * .11f); if (!Clear(p, 1.6f) || !Clear(from, p)) continue; best = p; ok = true; }
                    Now = State.Running; him.Put(new Vector3(from.x, 0, from.y), man.yaw * Mathf.Rad2Deg); him.figure.seat = him.figure.recline = him.figure.stretch = 0f; him.figure.left.weight = him.figure.right.weight = 0f; him.figure.gun.gameObject.SetActive(true); him.Walk(new Vector3(best.x, 0, best.y), 4.7f); Hide(1); mission.Shout("최건우: 제가 앞에서 엄호할게요! 따라와요!"); break;
                case State.Running: if (him.Arrived) Hit(); break;
                case State.Down:
                    if (now > nag) { nag = now + Random.Range(20f, 27f); mission.Shout(calls[said++ % calls.Length]); } break;
                case State.Dragged: Drag(me); break;
            }
        }

        void Hit()
        {
            Now = State.Down; var f = him.figure; f.seat = 1f; f.seatHeight = .05f; f.recline = 30f; f.stretch = 1f; f.gun.gameObject.SetActive(false); f.left = new FigureAnimator.Hand { at = new Vector3(.02f, .34f, .26f), elbow = new Vector3(-.9f, -.2f, -.3f), weight = 1f, roll = 170f }; f.right = new FigureAnimator.Hand { at = new Vector3(.42f, .05f, -.16f), elbow = new Vector3(.8f, .2f, -.9f), weight = 1f };
            Vector3 p = him.transform.position; for (int i = 0; i < 5; i++) { Vector3 to = Field.I.On(p.x + Random.Range(-1.4f, 1.4f), p.z + Random.Range(-1.2f, 1.2f), .05f); b.Tracer(mission.Nest.Muzzle, to, true); Fx.Impact(to, Vector3.up); } SoundBank.PlayAt(SoundId.EnemyShot, mission.Nest.Muzzle, 1f, .72f); SoundBank.PlayAt(SoundId.Hurt, p, .9f);
            var grip = him.gameObject.GetComponent<Grip>(); if (grip == null) { grip = him.gameObject.AddComponent<Grip>(); var box = him.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = new Vector3(0, .45f, .2f); box.size = new Vector3(1.1f, 1f, 1.7f); } grip.r = this;
            Hide(2); medic.Put(shelter, Yaw(shelter, p)); medic.figure.crouch = 1f; medic.figure.Settle(); medic.Look(him); him.Look(medic); nag = Time.time + 16f;
            mission.Shout("최건우: 윽…! 다리! 다리 맞았어요!"); mission.Radio("이하람: 건우 씨가 맞았어요! 여기 교통호까지만 끌고 와 주세요!", "박도윤 하사: 기관총부터 끄든, 건우부터 데려오든 네가 정해! 엄호한다!"); Hud.Hint("건우를 하람에게 끌고 온다 [E]      또는  기관총부터 잠재운다", 13f);
        }
        static float Yaw(Vector3 a, Vector3 c) => Mathf.Atan2(c.x - a.x, c.z - a.z) * Mathf.Rad2Deg;

        void Grab()
        {
            if (Now != State.Down) return; Now = State.Dragged; grabbed = Time.time; rig.controller.burden = Slow; him.GetComponent<BoxCollider>().enabled = false; him.LookAhead(); Hud.Hint("[E] 놓기      끄는 동안에는 총을 쏠 수 없다", 6f);
            if (!smoked) { smoked = true; smokeUntil = Time.time + 17f; mission.Nest.Blind = Time.time + 18f; mission.Shout("이하람: 연막 던졌어요! 지금 와요!"); SoundBank.PlayAt(SoundId.FarBlast, him.transform.position, .5f, 1.8f); }
        }
        void Drop() { Now = State.Down; him.GetComponent<BoxCollider>().enabled = true; rig.controller.burden = 1f; nag = Time.time + 12f; }

        void Drag(Vector3 me)
        {
            if (rig.health.IsDead) { Drop(); return; } if (rig.inputs.interactDown && Time.time > grabbed + .3f) { Drop(); return; }
            // 목덜미를 잡고 끈다: 몸은 늘 한 팔 길이 뒤를 따라오고, 등이 플레이어 쪽이다
            Vector3 p = him.transform.position, d = p - me; d.y = 0f; float l = d.magnitude; bool moving = l > Rope + .01f; if (moving) p = me + d / l * Rope; if (l > .05f) him.Turn(Yaw(me, p), 260f); p.y = Mathf.Lerp(him.transform.position.y, Field.I.Height(p), .5f); him.transform.position = p;
            var f = him.figure; f.recline = Mathf.MoveTowards(f.recline, 46f + (moving ? Mathf.Sin(Time.time * 6f) * 2.5f : 0f), 60f * Time.deltaTime); if (moving && Time.time > puff + .22f) { puff = Time.time; Fx.Smoke(p + him.transform.forward * .8f + Vector3.up * .06f, Vector3.up * .2f, .5f, 1.1f, new Color(.42f, .36f, .28f, .28f)); }
            if (Vector3.Distance(me, shelter) < Near) Saved();
        }

        void Saved()
        {
            Now = State.Safe; rig.controller.burden = 1f; Flow.Choose("geonu", 1); if (mission.Now != Mission2.Stage.Nest) return; Vector3 side = Field.I.On(shelter.x + 1.05f, shelter.z - .3f); him.transform.position = side; him.Turn(Yaw(side, medic.transform.position) - 60f); him.figure.recline = 28f; him.Look(medic); medic.Turn(Yaw(medic.transform.position, side)); medic.figure.gun.gameObject.SetActive(false); medic.figure.right = new FigureAnimator.Hand { at = new Vector3(.12f, .58f, .55f), weight = 1f }; medic.figure.left = new FigureAnimator.Hand { at = new Vector3(-.10f, .56f, .50f), weight = 1f }; medic.figure.bow = 14f;
            var grip = him.GetComponent<Grip>(); if (grip != null) { Destroy(grip); Destroy(him.GetComponent<BoxCollider>()); }
            mission.Shout("이하람: 됐어요, 제가 볼게요! 고마워요, 현우 씨!"); mission.Radio("최건우: 형… 빚졌어요. 꼭 갚을게요.", "박도윤 하사: 잘했다. 이제 저 기관총이다!"); if (b.guns != null) b.guns.Grant(1); FindAnyObjectByType<BattleHud>()?.Tell("건우를 구했다. 포병이 한 번 더 쏴 주기로 했다", 5f); him.Talk(2f);
        }

        /// <summary>기관총이 멎었다. 끌고 오던 중이었으면 구한 것으로 친다. 아직 쓰러져 있었으면 하람이 뒤늦게 데려온다.</summary>
        public string End()
        {
            if (Now == State.Gone) return null; bool saved = Now is State.Safe or State.Dragged; rig.controller.burden = 1f; Now = State.Gone; Flow.Choose("geonu", saved ? 1 : 0); smokeUntil = 0f; him.Hide(); medic.Hide(); medic.figure.crouch = medic.figure.bow = 0f; medic.figure.left.weight = medic.figure.right.weight = 0f; medic.figure.gun.gameObject.SetActive(true); var g = him.GetComponent<Grip>(); if (g != null) { Destroy(g); Destroy(him.GetComponent<BoxCollider>()); }
            Hide(1); mission.Mates.Back(2); return saved ? "이하람: 건우 씨는 뒤로 보냈어요. 걸을 수 있을 거예요." : "이하람: 건우 씨는 제가 데려왔어요. …조금만 더 늦었으면 큰일 날 뻔했어요.";
        }
        /// <summary>다음 고비부터 시작할 때: 건우는 이미 다쳐서 뒤에 있다.</summary>
        public static void Absent(Mission2 m) { int i = m.Mates.First + 1; var men = m.battle.Men; var x = men[i]; x.size = 0f; x.alive = 0; x.until = 1e9f; men[i] = x; }
    }
}
