#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace WayHome.Tests
{
    /// <summary>프로토타입 장면을 실제로 재생해 기획서의 규칙이 지켜지는지 확인한다.</summary>
    public class PrototypeTests
    {
        const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        PlayerRig rig;
        readonly System.Collections.Generic.HashSet<EnemyAI> noticed = new System.Collections.Generic.HashSet<EnemyAI>();

        /// 규칙만 보는 시험은 포격이 끝난 세상에서, 이야기를 멈추고, 사격장에 총을 들고 서서 시작한다. 적은 아직 잠들어 있다.
        [UnitySetUp]
        public IEnumerator Load()
        {
            Checkpoint.Last = null; Cinema.Mute = true; Flow.NoDisk = true;
            yield return Open(MissionStep.Attack);
            Mission1.Instance.StopStory();
            Mission1.Instance.enemies.SetActive(false);
            rig.weapon.Give(30, 0);
            rig.controller.Teleport(new Vector3(0, .05f, -2), 0f);
            yield return null;
        }

        IEnumerator Open(MissionStep? step)
        {
            // 그래픽 장치 없이 빠르게 돌릴 때는 화면 그리기 오류가 난다. 규칙과 상관없으니 넘긴다
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) LogAssert.ignoreFailingMessages = true;
            Mission1.StartAt = step;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            rig = PlayerRig.Instance;
            rig.inputs.simulated = true;
            yield return null;
            GameSession.Instance.SetPaused(false);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Clean()
        {
            Time.timeScale = 1f;
            Mission1.StartAt = null; Checkpoint.Last = null;
            string log = GameSession.Instance != null ? GameSession.Instance.LogPath : null;
            if (!string.IsNullOrEmpty(log) && File.Exists(log)) File.Delete(log);   // 테스트 기록이 실제 플레이 기록과 섞이지 않게
            yield return null;
        }

        static void WakeEnemies() => Mission1.Instance.enemies.SetActive(true);
        static void FreezeEnemies() { WakeEnemies(); foreach (var e in EnemyAI.All.ToArray()) e.enabled = false; }

        /// 적 한 명을 시험 위치에 세우고 나머지는 멈춘다.
        EnemyAI Stage(Vector3 player, Vector3 enemy)
        {
            FreezeEnemies();
            var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude).First();
            var walk = e.GetComponent<UnityEngine.AI.NavMeshAgent>(); walk.enabled = false;      // 순찰하던 길이 남아 있으면 겨누는 사이에 걸어가 버린다
            e.transform.position = enemy; walk.enabled = true;
            rig.controller.Teleport(player);
            return e;
        }

        IEnumerator ShootUntilDead(EnemyAI e, Transform at, int limit)
        {
            rig.inputs.aim = true;
            yield return new WaitForSeconds(.3f);
            for (int i = 0; i < limit && !e.Health.IsDead; i++)
            {
                rig.controller.LookAt(at.position);
                Physics.SyncTransforms();
                Assert.IsTrue(rig.weapon.Fire(), "발사되지 않음");
                yield return new WaitForSeconds(.12f);
            }
        }

        [UnityTest]
        public IEnumerator 소총수는_몸통_세_발에_쓰러지고_탄약을_남긴다()
        {
            var e = Stage(new Vector3(-20, .05f, 56), new Vector3(-20, 0, 64));
            int before = rig.weapon.RoundsInMagazine;
            yield return ShootUntilDead(e, e.figure.torso.Find("몸통 판정"), 10);
            Assert.IsTrue(e.Health.IsDead);
            Assert.AreEqual(3, before - rig.weapon.RoundsInMagazine);
            Assert.AreEqual(5, Object.FindObjectsByType<AmmoPickup>(FindObjectsInactive.Exclude).Single().rounds);
        }

        [UnityTest]
        public IEnumerator 소총수는_머리_한_발에_쓰러진다()
        {
            var e = Stage(new Vector3(-20, .05f, 56), new Vector3(-20, 0, 64));
            yield return ShootUntilDead(e, e.figure.head.Find("머리 판정"), 3);
            Assert.AreEqual(1, Telemetry.Current.shots);
            Assert.AreEqual(1, Telemetry.Current.headshots);
        }

        [UnityTest]
        public IEnumerator 재장전은_여분에서_옮기고_소지량을_넘지_않는다()
        {
            FreezeEnemies();
            var w = rig.weapon;
            Assert.AreEqual(30, w.TotalRounds);
            Assert.IsFalse(w.TryReload(), "여분이 없는데 재장전됨");
            for (int i = 0; i < 10; i++) { w.Fire(); yield return null; }
            Assert.AreEqual(4, w.AddRounds(4));
            Assert.IsTrue(w.TryReload());
            Assert.IsFalse(w.Fire(), "재장전 중에 발사됨");
            yield return new WaitForSeconds(2.8f);
            Assert.AreEqual(24, w.RoundsInMagazine);
            Assert.AreEqual(0, w.Reserve);
            w.AddRounds(1000);
            Assert.AreEqual(150, w.TotalRounds);
        }

        [UnityTest]
        public IEnumerator R을_길게_누르면_탄창을_확인한다()
        {
            FreezeEnemies();
            string said = null;
            rig.weapon.MagazineChecked += s => said = s;
            rig.inputs.reload = true;
            yield return new WaitForSeconds(.5f);
            rig.inputs.reload = false;
            Assert.AreEqual(Weapon.State.Checking, rig.weapon.Current);
            yield return new WaitForSeconds(1.5f);
            StringAssert.Contains("가득", said);
            StringAssert.DoesNotMatch("[0-9]", said);
        }

        [UnityTest]
        public IEnumerator 조준점은_겨눌_때도_가운데_점이_남는다()
        {
            FreezeEnemies();
            var hud = Object.FindObjectsByType<Hud>(FindObjectsInactive.Exclude).Single();
            yield return null; yield return null;
            Assert.AreEqual(1f, hud.CrossVisible, .01f);
            Assert.AreEqual(1f, hud.DotVisible, .01f);
            rig.inputs.aim = true;
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(0f, hud.CrossVisible, .01f);   // 겨누면 선은 사라지고
            Assert.AreEqual(1f, hud.DotVisible, .01f);     // 점은 남는다
            rig.inputs.aim = false;
            rig.phone.Toggle();
            yield return null; yield return null;
            Assert.AreEqual(0f, hud.DotVisible, .01f);     // 쏠 수 없을 때는 숨긴다
        }

        [Test]
        public void 같은_고비에서_거듭_쓰러지면_덜_아프다()
        {
            int level = Flow.Data.level;
            try
            {
                Flow.Data.level = 2; Flow.Mercy = Flow.Ease(1); Assert.AreEqual(1.3f, Flow.Hurt, .001f, "한 번 쓰러진 것으로는 그대로다"); float last = 1f;
                for (int falls = 2; falls <= 4; falls++) { float now = Flow.Ease(falls); Assert.Less(now, last); last = now; }
                Assert.AreEqual(.5f, Flow.Ease(50), .001f, "반보다 더 줄지는 않는다"); Assert.IsFalse(Flow.Scaled, "차례대로 하는 중이 아니면 난이도를 걸지 않는다");
            }
            finally { Flow.Mercy = 1f; Flow.Data.level = level; }
        }

        [Test]
        public void 해낸_일은_조건이_맞을_때_한_번만_기록된다()
        {
            Assert.IsTrue(Flow.NoDisk); var keys = new System.Collections.Generic.List<string>(Flow.Data.keys); var values = new System.Collections.Generic.List<int>(Flow.Data.values); int level = Flow.Data.level, seen = 0; Flow.Data.keys.Clear(); Flow.Data.values.Clear(); Flow.Data.level = 1; Feats.Earned += _ => seen++;
            bool Has(string id) => System.Array.Find(Feats.All, f => f.id == id).Done;
            try
            {
                Feats.Finish(0, 3); Assert.IsTrue(Has("camp")); Assert.IsFalse(Has("clean")); Assert.AreEqual(1, Feats.Count); Feats.Finish(0, 3); Assert.AreEqual(1, seen, "같은 일을 두 번 알리지 않는다");
                Feats.Finish(1, 1); Assert.IsFalse(Has("clean")); Flow.Choose("soldier", 0); Feats.Finish(2, 0); Assert.IsTrue(Has("clean")); Assert.IsFalse(Has("boy")); Flow.Choose("soldier", 1); Feats.Finish(2, 2); Assert.IsTrue(Has("boy"));
                Flow.Choose("geonu", 1); Flow.Choose("sejin", 0); Feats.Finish(5, 0); Assert.IsTrue(Has("home")); Assert.IsFalse(Has("table")); Flow.Choose("sejin", 1); Feats.Finish(5, 0); Assert.IsTrue(Has("table")); Assert.IsFalse(Has("hard")); Flow.Data.level = 2; Feats.Finish(3, 4); Assert.IsTrue(Has("hard"));
                Feats.Won(new Flow.Fight { map = 0, role = 4 }, 2); Assert.IsTrue(Has("free") && Has("tank")); Assert.IsFalse(Has("steady")); Feats.Won(new Flow.Fight { map = 1 }, 0); Assert.IsTrue(Has("steady")); Assert.IsFalse(Has("grounds")); Feats.Won(new Flow.Fight { map = 2, night = true }, 1); Assert.IsTrue(Has("grounds"));
                foreach (var f in Feats.All) { Lang.Show(1); Assert.AreNotEqual(f.name, Lang.T(f.name)); Assert.AreNotEqual(f.text, Lang.T(f.text)); }
            }
            finally { Lang.Show(0); Feats.Earned = null; Flow.Data.keys = keys; Flow.Data.values = values; Flow.Data.level = level; foreach (var b in Object.FindObjectsByType<FeatBanner>(FindObjectsInactive.Include)) Object.DestroyImmediate(b.gameObject); }
        }

        [Test]
        public void 영어로_바꾸면_글이_조각마다_옮겨지고_바꾼_키가_안내에_보인다()
        {
            int was = Lang.Now;
            try
            {
                Lang.Show(0); Assert.AreEqual("새 게임", Lang.T("새 게임")); Assert.AreEqual("육교 밑을 빼앗는다 정자를", Lang.T("육교 밑를 빼앗는다 정자를"));   // 받침에 맞는 조사
                Lang.Show(1);
                Assert.AreEqual("New game", Lang.T("새 게임"));
                Assert.AreEqual("Haram: Ten o'clock, 40 meters! In the trench!", Lang.T("이하람: 열 시 방향, 40미터! 교통호 안이다!"));   // 말하는 사람, 끼운 말
                Assert.AreEqual("Magazine about half full. About 3 spare magazines.", Lang.T("탄창이 절반쯤 남았다. 여분은 3탄창쯤 된다."));
                Assert.AreEqual("<color=#EDB861>[C]</color> Crouch   <color=#EDB861>[Space]</color> Vault", Lang.T("<color=#EDB861>[C]</color> 앉기   <color=#EDB861>[Space]</color> 넘기"));
                Assert.AreEqual("Take the Pavilion below the Slope", Lang.T("비탈 아래 정자를 빼앗는다"));   // 관사가 겹치지 않는다
                Assert.AreEqual("[Z] [C] (Tab) [G] [1]", Keys.Swap("[Z] [C] (Tab) [G] [1]"));
                Assert.IsFalse(Keys.Allowed("<Keyboard>/escape")); Assert.IsTrue(Keys.Allowed("<Keyboard>/g"));
                foreach (var line in Resources.Load<TextAsset>("Text/en").text.Split('\n')) if (line != "") Assert.AreEqual(2, line.Split('\t').Length, line);
            }
            finally { Lang.Show(was); }
        }

        [UnityTest]
        public IEnumerator 휴대폰을_들면_쏠_수_없고_배터리가_기획대로_준다()
        {
            FreezeEnemies();
            rig.phone.Toggle();
            rig.phone.ToggleLight();
            float before = rig.phone.Battery;
            rig.phone.Drain(60f);
            Assert.AreEqual(.031f, before - rig.phone.Battery, .0005f);   // 대기 0.1 + 화면 1 + 손전등 2 (%)
            rig.inputs.fire = rig.inputs.fireDown = true;
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual(0, Telemetry.Current.shots);
            rig.phone.Drain(60f * 60f);
            Assert.AreEqual(0f, rig.phone.Battery);
            Assert.IsFalse(rig.phone.LightOn);
        }

        [UnityTest]
        public IEnumerator 붕대는_사십을_회복하고_저절로는_삼십까지만_찬다()
        {
            FreezeEnemies();
            Time.timeScale = 4f;
            rig.health.Apply(new DamageInfo { amount = 90 });
            yield return new WaitForSeconds(11f);
            Assert.AreEqual(30f, rig.health.Current, .5f);
            Assert.IsTrue(rig.vitals.TryBandage());
            yield return new WaitForSeconds(4.3f);
            Assert.AreEqual(70f, rig.health.Current, .5f);
            Assert.AreEqual(1, rig.vitals.Bandages);
        }

        [UnityTest]
        public IEnumerator 적은_플레이어를_발견해_쏘고_동시에_세_명을_넘지_않는다()
        {
            Time.timeScale = 3f;
            WakeEnemies();
            yield return null;
            rig.controller.Teleport(new Vector3(0, .05f, 60));
            rig.weapon.Fire();   // 총성을 듣고 모인다
            int most = 0;
            float start = Time.time;
            while (!rig.health.IsDead && Time.time - start < 90f) { most = Mathf.Max(most, ShooterLimit.Count); yield return null; }
            Debug.Log($"[측정] 연병장 한가운데 서 있을 때 {Time.time - start:0.0}초 만에 사망, 동시 사격 최대 {most}명");
            Assert.IsTrue(rig.health.IsDead, "90초 동안 살아 있음: 적이 제대로 공격하지 않음");
            Assert.LessOrEqual(most, 3);
            Assert.Greater(Time.time - start, 3f, "너무 빨리 사망");
        }

        [UnityTest]
        public IEnumerator 숙이고_서쪽으로_돌면_들키지_않고_도착한다([Values(1, 2, 3)] int seed)
        {
            Random.InitState(seed);
            Checkpoint.Last = null;
            yield return Open(MissionStep.Attack);
            Time.timeScale = 4f;
            foreach (var p in new[] { new Vector3(6.3f, 0, 3), new Vector3(5, 0, 10), new Vector3(4.5f, 0, 24.5f), new Vector3(-10, 0, 24.8f), new Vector3(-15, 0, 26), new Vector3(-28.5f, 0, 31), new Vector3(-28.5f, 0, 92.5f), new Vector3(-22f, 0, 104), new Vector3(-7f, 0, 108), new Vector3(-1.6f, 0, 114), new Vector3(-1.6f, 0, 123) })
                yield return Walk(p, true, 60f);
            Assert.AreEqual(MissionStep.Hill, Mission1.Instance.Step);
            Assert.AreEqual(100f, rig.health.Current);
            for (float until = Time.time + 120f; GameSession.IsPlaying && Time.time < until;) yield return null;     // 집결지에서 말을 나누고, 답장을 쓰지 못하고 끝난다
            Debug.Log($"[측정] 우회 완료: {GameSession.Instance.Phase}, 교전한 적 {EnemyAI.All.Count(e => e.State == EnemyState.Combat)}명, {Telemetry.Current.minutes:0.0}분");
            Assert.AreEqual(SessionPhase.Complete, GameSession.Instance.Phase);
            Assert.AreEqual(0, EnemyAI.All.Count(e => e.State == EnemyState.Combat));
            Assert.IsTrue(File.Exists(GameSession.Instance.LogPath));
        }

        IEnumerator Walk(Vector3 target, bool crouch, float limit)
        {
            float start = Time.time;
            rig.inputs.crouch = crouch;
            while (GameSession.IsPlaying)
            {
                Vector3 to = target - rig.transform.position; to.y = 0;
                if (to.magnitude < .5f) break;
                if (Time.time - start > limit) Assert.Fail($"{target}까지 가지 못하고 {rig.transform.position}에서 멈춤. 앞에 있는 것: " + string.Join(", ", Physics.OverlapCapsule(rig.transform.position + to.normalized * .5f + Vector3.up * .4f, rig.transform.position + to.normalized * .5f + Vector3.up * 1.5f, .4f).Select(c => $"{c.name}({c.transform.parent?.name}) 층 {c.gameObject.layer} {c.bounds}")));
                rig.controller.LookAt(rig.EyePosition + to);
                rig.inputs.move = Vector2.up;
                foreach (var e in EnemyAI.All)
                    if (e.State != EnemyState.Patrol && noticed.Add(e)) Debug.Log($"[측정] {e.transform.position}의 적이 {rig.transform.position}의 플레이어를 알아챔 ({e.State})");
                yield return null;
            }
            rig.inputs.move = Vector2.zero;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator 정문을_지키다_물러나면_포격이_떨어지고_길이_열린다()
        {
            Checkpoint.Last = null;
            yield return Open(MissionStep.Range);
            var mission = Mission1.Instance;
            Assert.AreEqual(0, rig.weapon.TotalRounds);
            Assert.IsTrue(Closed(new Vector3(-10, 1, 25.3f), new Vector3(-14, 1, 25.3f)), "포격 전인데 서쪽 벽이 뚫려 있음");
            Assert.IsTrue(Closed(new Vector3(0, 1, 87.5f), new Vector3(0, 1, 91.5f)), "싸우기 전인데 정문이 열려 있음");
            Assert.IsFalse(Closed(new Vector3(20, 1, 45), new Vector3(20, 1, 47.5f)), "막사 북쪽 문이 막혀 있음");
            Assert.IsFalse(Closed(new Vector3(11, 1, 26.6f), new Vector3(11, 1, 31)), "막사 서쪽 길이 막혀 있음");
            Assert.AreEqual(0, EnemyAI.All.Count, "아직 적이 있으면 안 됨");
            yield return Guard();
            rig.controller.Teleport(new Vector3(4, .05f, 20f), 0f);
            for (float until = Time.time + 40f; mission.Step == MissionStep.Range && Time.time < until;) { rig.health.Heal(100); yield return null; }
            Time.timeScale = 1f;
            Assert.AreEqual(MissionStep.Attack, mission.Step); yield return null;
            Assert.AreEqual(8, EnemyAI.All.Count(e => e.State != EnemyState.Dead));
            Assert.IsFalse(Closed(new Vector3(-10, 1, 25.3f), new Vector3(-14, 1, 25.3f)), "포격 뒤에도 서쪽 벽이 막혀 있음");
            Assert.IsFalse(Closed(new Vector3(0, 1, 87.5f), new Vector3(0, 1, 91.5f)), "포격 뒤에도 정문이 막혀 있음");
        }

        /// 실탄을 받아 장전하고, 모래주머니 뒤에서 물러나라는 말이 나올 때까지 버틴다. 들어온 적은 셋째 숨마다 하나씩 쓰러뜨린다
        IEnumerator Guard()
        {
            var y = Mission1.Instance.Grounds; var hud = Object.FindObjectsByType<Hud>(FindObjectsInactive.Exclude).Single(); Time.timeScale = 4f;
            yield return new WaitForSeconds(.5f); y.Crate.Interact(rig); Assert.AreEqual(90, rig.weapon.TotalRounds, "실탄 배급"); yield return new WaitForSeconds(.3f); Assert.IsTrue(rig.weapon.TryReload()); yield return new WaitForSeconds(3.5f);
            rig.controller.Teleport(new Vector3(4.6f, .05f, 55.4f), 0f); float began = Time.time, next = Time.time + 20f; int most = 0;
            while (!hud.ObjectiveText.Contains("물러난다")) { Assert.Less(Time.time - began, 170f, $"물러나라는 말이 없음. 들어온 적 {y.Sent}, 쓰러진 적 {y.Down}, 목표 '{hud.ObjectiveText}'"); rig.health.Heal(100); most = Mathf.Max(most, y.Alive); if (Time.time > next && y.Alive > 0) { next = Time.time + 3f; EnemyAI.All.First(e => e.State != EnemyState.Dead).Health.Apply(new DamageInfo { amount = 999, direction = Vector3.forward }); } yield return null; }
            Debug.Log($"[측정] 정문을 지킨 시간 {Time.time - began:0}초, 들어온 적 {y.Sent}, 쓰러진 적 {y.Down}, 한꺼번에 가장 많을 때 {most}, 받은 피해 {Telemetry.Current.damageTaken:0}"); Assert.GreaterOrEqual(y.Sent, 9);
        }

        static bool Closed(Vector3 from, Vector3 to) => Physics.Linecast(from, to, Layers.WorldMask, QueryTriggerInteraction.Ignore);

        [UnityTest]
        public IEnumerator 맨손으로_시작하고_총을_챙겨야_쏠_수_있다()
        {
            Checkpoint.Last = null;
            yield return Open(null);
            var hud = Object.FindObjectsByType<Hud>(FindObjectsInactive.Exclude).Single();
            Assert.IsFalse(rig.weapon.Armed);
            Assert.IsTrue(rig.Held, "제목이 나오는 동안 움직일 수 있음");
            Assert.IsFalse(rig.weapon.Fire());
            Assert.IsFalse(rig.weapon.TryReload());
            Mission1.Instance.StopStory();
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(0f, hud.DotVisible, "총이 없는데 조준점이 보임");
            Mission1.Instance.rifle.GetComponent<RiflePickup>().Interact(rig);
            Assert.IsTrue(rig.weapon.Armed);
            Assert.AreEqual(0, rig.weapon.TotalRounds, "탄약은 사격장에서 받아야 함");
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(1f, hud.DotVisible, .01f);
        }

        /// 세진은 두 마디를 하고 문으로 나간다. 벽을 지나가거나 길에 멈춰 서지 않는다.
        [UnityTest]
        public IEnumerator 세진은_말을_마치면_문으로_걸어_나간다()
        {
            Checkpoint.Last = null;
            yield return Open(null);
            Time.timeScale = 3f;
            var sejin = Mission1.Instance.sejin;
            Assert.IsTrue(sejin.gameObject.activeInHierarchy, "세진이 생활관에 없음");
            Vector3 last = sejin.transform.position, from = last;
            for (float until = Time.time + 25f; (sejin.transform.position - from).magnitude < .3f;) { Assert.Less(Time.time, until, "세진이 나가지 않음"); yield return null; }
            for (float until = Time.time + 40f; sejin.gameObject.activeSelf;)
            {
                Assert.Less(Time.time, until, $"세진이 {last}에 멈춰 섬");
                yield return null;
                Vector3 now = sejin.transform.position;
                foreach (var hit in Physics.RaycastAll(last + Vector3.up, now - last, (now - last).magnitude, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                    Assert.IsTrue(hit.transform.IsChildOf(sejin.transform), $"세진이 {now}에서 {hit.transform.name}을(를) 지나감");
                last = now;
            }
            Assert.Greater(last.z, 53f, "세진이 연병장에 닿기 전에 사라짐");
            Mission1.Instance.StopStory();
        }

        /// 말하는 동안 세진은 플레이어의 눈을 본다. 옆으로 비켜서도 고개가 따라온다.
        [UnityTest]
        public IEnumerator 세진은_말하는_동안_플레이어를_본다()
        {
            Checkpoint.Last = null;
            yield return Open(null);
            var sejin = Mission1.Instance.sejin; var rig = PlayerRig.Instance;
            for (float until = Time.time + 15f; sejin.figure.gaze == null;) { Assert.Less(Time.time, until, "세진이 말을 걸지 않음"); yield return null; }
            foreach (float side in new[] { 0f, 1.3f, -1.1f })
            {
                rig.controller.Teleport(sejin.transform.position + sejin.transform.rotation * new Vector3(side, .05f, 1.7f));
                yield return new WaitForSeconds(1.2f);
                Vector3 to = rig.EyePosition - (sejin.figure.head.position + Vector3.up * .09f);
                Assert.Less(Vector3.Angle(sejin.figure.Facing, to), 9f, $"옆으로 {side}m 비켜선 플레이어를 보지 않음");
            }
            Mission1.Instance.StopStory();
        }

        /// 색만 정하고 스위치를 켜지 않으면 형광등과 휴대폰 화면이 까맣게 나온다.
        [UnityTest]
        public IEnumerator 빛나는_재질은_켜져_있고_정전되면_형광등이_꺼진다()
        {
            Checkpoint.Last = null;
            yield return Open(null);
            foreach (var m in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).SelectMany(r => r.sharedMaterials).Where(m => m != null && m.HasProperty("_EmissionColor")).Distinct())
                if (m.GetColor("_EmissionColor").maxColorComponent > 0f) Assert.IsTrue(m.IsKeywordEnabled("_EMISSION"), $"{m.name} 재질이 빛나지 않음");
            var power = Mission1.Instance.power;
            float Tubes() => power.fixtures.SelectMany(r => r.sharedMaterials).Where(m => m.name.StartsWith("TubeLit")).Max(m => m.GetColor("_EmissionColor").maxColorComponent);
            Assert.AreEqual(2, power.fixtures.Length, "두 막사의 형광등이 함께 꺼져야 함");
            Assert.Greater(Tubes(), 1f, "형광등이 켜져 있지 않음");
            power.Fail();
            for (float until = Time.time + 8f; power.On;) { Assert.Less(Time.time, until, "정전이 끝나지 않음"); yield return null; }
            Assert.AreEqual(0f, Tubes(), "정전 뒤에도 형광등이 켜져 있음");
            Mission1.Instance.StopStory();
        }

        /// 사람 대신 처음부터 끝까지 해 본다. 총을 줍고, 연병장에서 말을 걸고, 정문을 지키고, 물러나고, 포격 뒤에 서쪽으로 돌아 산에 닿는다.
        [UnityTest, Timeout(240000)]
        public IEnumerator 처음부터_끝까지_이어진다()
        {
            Checkpoint.Last = null;
            yield return Open(null);
            Time.timeScale = 4f;
            var mission = Mission1.Instance; float began = Time.time;
            IEnumerator Until(System.Func<bool> done, float limit, string what)
            {
                for (float until = Time.time + limit; !done();) { if (Time.time > until) Assert.Fail($"{what}: {limit}초 안에 일어나지 않음. 목표 '{Object.FindObjectsByType<Hud>(FindObjectsInactive.Exclude).Single().ObjectiveText}'"); yield return null; }
            }
            yield return Until(() => rig.phone.Messages.Count == 1, 40f, "엄마의 메시지");
            Assert.AreEqual("엄마", rig.phone.Messages[0].sender);
            mission.rifle.GetComponent<RiflePickup>().Interact(rig); float armed = Time.time;
            foreach (var p in new[] { new Vector3(20, 0, 40), new Vector3(20, 0, 48.6f), new Vector3(16.8f, 0, 50.4f) }) yield return Walk(p, false, 40f);
            var talks = Object.FindObjectsByType<global::WayHome.Yard.Talk>(FindObjectsInactive.Exclude); Assert.GreaterOrEqual(talks.Length, 5, "연병장에 사람이 없음");
            foreach (var t in talks.OrderBy(t => (t.transform.position - rig.transform.position).sqrMagnitude).Take(2)) { Assert.IsNotEmpty(t.Interact(rig)); yield return new WaitForSeconds(1f); }
            yield return Until(() => rig.phone.Messages.Any(m => m.sender == "긴급재난문자"), 60f, "재난문자");
            Assert.IsTrue(mission.power.On);
            yield return Until(() => !mission.power.On, 25f, "정전"); Debug.Log($"[측정] 총을 챙기고 사이렌까지 {Time.time - armed:0}초");
            yield return Until(() => mission.Step == MissionStep.Range, 12f, "비상");
            Assert.AreEqual(MissionStep.Range, Checkpoint.Last.step);
            yield return Guard();
            float hurt = Telemetry.Current.damageTaken; bool back = false; IEnumerator Mend() { while (!back) { rig.health.Heal(100); foreach (var e in EnemyAI.All.ToArray()) if (e.State != EnemyState.Dead && (e.transform.position - rig.transform.position).sqrMagnitude < 5f) { Debug.Log($"[측정] 길을 막은 적 {e.transform.position:F1} {e.State}"); e.Health.Apply(new DamageInfo { amount = 999, direction = Vector3.forward }); } yield return null; } } mission.StartCoroutine(Mend()); float went = Time.time;
            var path = new UnityEngine.AI.NavMeshPath(); Vector3 at = rig.transform.position; UnityEngine.AI.NavMesh.SamplePosition(at, out var a, 2f, -1); Assert.IsTrue(UnityEngine.AI.NavMesh.CalculatePath(a.position, new Vector3(5.5f, 0, 19.5f), -1, path) && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete, "사격장으로 물러날 길이 없음"); foreach (var p in path.corners.Skip(1)) yield return Walk(p, false, 40f);
            back = true; Debug.Log($"[측정] 걸어서 물러난 {Time.time - went:0}초 동안 받은 피해 {Telemetry.Current.damageTaken - hurt:0}");
            Assert.AreEqual(5, mission.Grounds.GetComponentsInChildren<Performer>().Count(p => p.enabled), "물러나는 동안 사라진 사람이 있음");
            yield return Until(() => mission.Step == MissionStep.Attack, 45f, "포격"); rig.health.Heal(100); Time.timeScale = 4f;
            foreach (var p in new[] { new Vector3(5.8f, 0, 1.6f), new Vector3(5.8f, 0, 6), new Vector3(4.5f, 0, 24.5f), new Vector3(-10, 0, 24.8f), new Vector3(-15, 0, 26), new Vector3(-28.5f, 0, 31), new Vector3(-28.5f, 0, 92.5f), new Vector3(-22f, 0, 104), new Vector3(-7f, 0, 108), new Vector3(-1.6f, 0, 114), new Vector3(-1.6f, 0, 123) }) yield return Walk(p, true, 70f);
            Assert.IsTrue(rig.phone.Messages.Any(m => m.sender == "지은"), "지은의 메시지가 오지 않음");
            yield return Until(() => mission.Step == MissionStep.Hill, 10f, "뒷산"); Assert.Greater(rig.transform.position.y, 4f, "뒷산에 올라가지 못함"); yield return new WaitForSeconds(1.5f); Assert.AreEqual(5, mission.Grounds.GetComponentsInChildren<Performer>().Count(p => p.enabled && (p.transform.position - rig.transform.position).magnitude < 24f), "집결지에 다 모이지 않음");
            yield return Until(() => Object.FindObjectsByType<Hud>(FindObjectsInactive.Exclude).Single().ObjectiveText.Contains("답장"), 60f, "답장할 차례");
            if (!rig.phone.IsOpen) rig.phone.Toggle();
            yield return Until(() => GameSession.Instance.Phase == SessionPhase.Complete, 60f, "결말");
            var last = rig.phone.Messages[rig.phone.Messages.Count - 1];
            Assert.AreEqual("나 → 엄마", last.sender); Assert.AreEqual("전송 안 됨", last.time);
            Debug.Log($"[측정] 적에게 들킨 횟수 {noticed.Count}, 체력 {rig.health.Current:0}");
            Debug.Log($"[측정] 처음부터 끝까지 {(Time.time - began) / 60f:0.0}분(헤매지 않고 글을 바로 넘길 때의 최소 시간), 시각 {MissionClock.Now}, 남은 탄 {rig.weapon.TotalRounds}");
        }

        [UnityTest]
        public IEnumerator 죽으면_마지막_저장_지점에서_이어진다()
        {
            Checkpoint.Last = null;
            yield return Open(MissionStep.Attack);
            var mission = Mission1.Instance;
            var victim = EnemyAI.All.OrderBy(e => (e.transform.position - new Vector3(11, 0, 43)).sqrMagnitude).First();
            victim.Health.Apply(new DamageInfo { amount = 999, direction = Vector3.forward });
            foreach (var e in EnemyAI.All.ToArray()) e.enabled = false;
            Object.FindObjectsByType<BandagePickup>(FindObjectsInactive.Exclude).Single().Interact(rig);
            rig.weapon.Give(12, 40); rig.health.Apply(new DamageInfo { amount = 25 });
            rig.controller.Teleport(new Vector3(8.5f, .05f, 51f), 20f);
            for (float until = Time.time + 8f; mission.Step != MissionStep.Yard && Time.time < until;) yield return null;
            Assert.AreEqual(MissionStep.Yard, mission.Step);
            rig.weapon.Give(0, 0);      // 저장한 뒤에 쓴 탄약은 되돌아온다
            var old = rig;
            rig.health.Apply(new DamageInfo { amount = 999 });
            string log = GameSession.Instance.LogPath; if (File.Exists(log)) File.Delete(log);
            yield return new WaitForSecondsRealtime(3.8f);
            Assert.IsTrue(old == null, "장면이 다시 시작되지 않음");
            rig = PlayerRig.Instance; rig.inputs.simulated = true;
            GameSession.Instance.SetPaused(false);
            Assert.AreEqual(MissionStep.Yard, Mission1.Instance.Step);
            Assert.Less(Vector3.Distance(rig.transform.position, new Vector3(8.5f, .05f, 51f)), 1f);
            Assert.AreEqual(75f, rig.health.Current, 1f);
            Assert.AreEqual(12, rig.weapon.RoundsInMagazine); Assert.AreEqual(40, rig.weapon.Reserve);
            Assert.AreEqual(3, rig.vitals.Bandages);
            Assert.AreEqual(7, EnemyAI.All.Count, "쓰러진 적이 다시 나타남");
            Assert.AreEqual(0, Object.FindObjectsByType<BandagePickup>(FindObjectsInactive.Exclude).Length, "이미 챙긴 붕대가 다시 있음");
            Assert.IsTrue(EnemyAI.All.All(e => Vector3.Distance(e.transform.position, rig.transform.position) > 9f), "저장 지점 바로 옆에 적이 있음");
            Assert.AreEqual(1, Telemetry.Current.deaths); Assert.AreEqual(1, Telemetry.Current.kills);
        }

        /// 이길 수 있는지, 탄약이 얼마나 드는지 재는 자동 플레이. 사람보다 단순하게 서서 쏜다.
        [UnityTest]
        public IEnumerator 측정용_자동_전투([Values(1, 2, 3)] int seed)
        {
            Random.InitState(seed);
            Checkpoint.Last = null;
            yield return Open(MissionStep.Attack);
            EnemyAI last = null;
            float ready = 0f;
            Time.timeScale = 3f;
            yield return Walk(new Vector3(6.3f, 0, 3), false, 20f);
            yield return Walk(new Vector3(6, 0, 19), false, 20f);
            var goals = new[] { new Vector3(10, 0, 20), new Vector3(11, 0, 24.5f), new Vector3(11, 0, 48), new Vector3(4, 0, 55), new Vector3(3, 0, 70), new Vector3(3, 0, 85), new Vector3(3, 0, 107) };
            int at = 0;
            float start = Time.time;
            while (GameSession.IsPlaying && Time.time - start < 240f)
            {
                var w = rig.weapon; var input = rig.inputs;
                EnemyAI foe = EnemyAI.All.Where(e => e.State != EnemyState.Dead && !Physics.Linecast(rig.EyePosition, e.eyes.position, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                    .OrderBy(e => Vector3.Distance(e.transform.position, rig.transform.position)).FirstOrDefault();
                input.move = Vector2.zero; input.aim = foe != null; input.crouch = false;
                foreach (var a in Object.FindObjectsByType<AmmoPickup>(FindObjectsInactive.Exclude))
                    if (Vector3.Distance(a.transform.position, rig.transform.position) < 9f) a.Interact(rig);
                if (w.RoundsInMagazine < 6 && w.Reserve > 0) { w.TryReload(); input.crouch = true; }
                else if (foe != null && w.TotalRounds > 0)
                {
                    rig.controller.LookAt(foe.eyes.position + Vector3.down * .35f + Random.insideUnitSphere * .5f);
                    if (foe != last) { last = foe; ready = Time.time + .7f; }   // 사람이 알아보고 겨누는 시간
                    if (w.Aim01 > .9f && Time.time > ready) { w.Fire(); float until = Time.time + .36f; while (Time.time < until) yield return null; }
                }
                else if (rig.health.Current < 60 && rig.vitals.Bandages > 0 && !rig.vitals.IsBandaging) rig.vitals.TryBandage();
                else if (!rig.vitals.IsBandaging)
                {
                    Vector3 to = goals[at] - rig.transform.position; to.y = 0;
                    if (to.magnitude < 1f && at < goals.Length - 1) at++;
                    var path = new NavMeshPath();
                    if (NavMesh.CalculatePath(rig.transform.position, goals[at], NavMesh.AllAreas, path) && path.corners.Length > 1) to = path.corners[1] - rig.transform.position;
                    to.y = 0;
                    if (to.sqrMagnitude > .01f) rig.controller.LookAt(rig.EyePosition + to);
                    input.move = Vector2.up;
                }
                yield return null;
            }
            var t = Telemetry.Current;
            Debug.Log($"[측정] 자동 전투 {GameSession.Instance.Phase}: 처치 {t.kills}, 발사 {t.shots}, 명중 {t.hits}, 받은 피해 {t.damageTaken:0}, 남은 탄 {rig.weapon.TotalRounds}, {Time.time - start:0}초");
            Assert.Greater(t.kills, 0);
        }

        [UnityTest]
        public IEnumerator 화면_정보가_체력과_탄약을_따라간다()
        {
            FreezeEnemies();
            var status = Object.FindObjectsByType<StatusHud>(FindObjectsInactive.Exclude).Single();
            status.Show(true);
            rig.weapon.AddRounds(45);
            for (int i = 0; i < 6; i++) { rig.weapon.Fire(); yield return null; }
            rig.health.Apply(new DamageInfo { amount = 36 });
            yield return null; yield return null;
            StringAssert.Contains(">24<", status.RoundsText);
            StringAssert.Contains("/ 45", status.RoundsText);
            Assert.AreEqual("64", status.HealthText);
            rig.weapon.TryReload();
            yield return new WaitForSeconds(2.8f);
            StringAssert.Contains(">30<", status.RoundsText);
            StringAssert.Contains("/ 39", status.RoundsText);
        }

        [UnityTest]
        public IEnumerator 레이더에는_본_적만_나오고_잠시_뒤_사라진다()
        {
            var e = Stage(new Vector3(-20, .05f, 56), new Vector3(-20, 0, 72));
            e.viewDistance = 0f; e.patrolPoints = null; e.enabled = true;   // 눈먼 적을 가만히 세워 둔다
            var status = Object.FindObjectsByType<StatusHud>(FindObjectsInactive.Exclude).Single();
            rig.controller.LookAt(new Vector3(-20, 1.5f, 40));   // 등을 돌린다
            yield return new WaitForSeconds(.4f);
            Assert.IsFalse(status.Knows(e), "보지 않은 적이 레이더에 나옴");
            rig.controller.LookAt(e.eyes.position);
            yield return new WaitForSeconds(.4f);
            Assert.IsTrue(status.Knows(e), "보고 있는 적이 레이더에 없음");
            rig.controller.LookAt(new Vector3(-20, 1.5f, 40));
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(status.Knows(e), "본 적을 너무 빨리 잊음");
            yield return new WaitForSeconds(2.6f);
            Assert.IsFalse(status.Knows(e), "사라져야 할 적이 남아 있음");
            rig.controller.LookAt(e.eyes.position);
            yield return new WaitForSeconds(.4f);
            e.Health.Apply(new DamageInfo { amount = 999, direction = Vector3.forward });
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(status.Knows(e), "쓰러진 적이 레이더에 남음");
        }

        [UnityTest]
        public IEnumerator 키보드와_마우스가_조작에_연결된다()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior; var editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>(); var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                rig.inputs.simulated = false;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift, Key.R));
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = new Vector2(50, 0) }.WithButton(MouseButton.Right));
                bool moved = false, turned = false, held = false;
                for (int i = 0; i < 4; i++)
                {
                    yield return null;
                    var n = rig.inputs;
                    moved |= n.move.y > .9f; turned |= n.look.x > 1f; held |= n.sprint && n.reload && n.aim;
                }
                Assert.IsTrue(moved, "W로 움직이지 않음"); Assert.IsTrue(turned, "마우스로 돌지 않음"); Assert.IsTrue(held, "Shift, R, 오른쪽 버튼이 인식되지 않음");

                // 조준경: 짧게 누르면 켜지고, 한 번 더 누르면 더 크게, 또 누르면 풀린다. 길게 누르면 누르는 동안만
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                IEnumerator Button(bool on, float seconds) { InputSystem.QueueStateEvent(mouse, on ? new MouseState().WithButton(MouseButton.Right) : new MouseState()); for (float until = Time.unscaledTime + seconds; Time.unscaledTime < until;) yield return null; yield return null; }
                IEnumerator Click() { yield return Button(true, .05f); yield return Button(false, .6f); }
                yield return Button(false, .5f); rig.inputs.Unaim(); Assert.IsFalse(rig.inputs.aim); if (!rig.weapon.Armed || rig.weapon.TotalRounds == 0) rig.weapon.Give(30, 30); yield return new WaitForSecondsRealtime(.6f); Assert.IsNotNull(Optic.I, "조준경이 없음");
                yield return Click(); Assert.IsTrue(Optic.I.Scoped, "한 번 눌러도 조준경이 켜지지 않음"); Assert.AreEqual(30f, rig.controller.aimFov, .01f);
                yield return Click(); Assert.IsTrue(Optic.I.Scoped); Assert.AreEqual(15f, rig.controller.aimFov, .01f, "두 번째에 더 커지지 않음");
                yield return Click(); Assert.IsFalse(rig.inputs.aim, "세 번째에 풀리지 않음"); Assert.IsFalse(Optic.I.Scoped); Assert.AreEqual(30f, rig.controller.aimFov, .01f);
                yield return Button(true, .7f); Assert.IsTrue(Optic.I.Scoped, "누르고 있어도 겨누지 않음"); yield return Button(false, .5f); Assert.IsFalse(Optic.I.Scoped, "길게 눌렀다 떼도 풀리지 않음");
            }
            finally
            {
                rig.inputs.simulated = true;
                InputSystem.RemoveDevice(keyboard); InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = editor;
            }
        }

        [UnityTest]
        public IEnumerator 게임패드로도_움직이고_안내가_패드의_단추로_바뀐다()
        {
            var settings = InputSystem.settings;
            var background = settings.backgroundBehavior; var editor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var pad = InputSystem.AddDevice<Gamepad>(); int was = Lang.Now;
            try
            {
                Lang.Show(0); rig.inputs.simulated = false; InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null; yield return null;   // 메뉴를 닫은 클릭을 무시하는 규칙이 풀리게 손을 뗀 상태부터
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0, 1), rightStick = new Vector2(1, 0), rightTrigger = 1f, leftTrigger = 1f }.WithButton(GamepadButton.LeftStick).WithButton(GamepadButton.DpadLeft));
                bool moved = false, turned = false, held = false, called = false; string seen = "";
                for (int i = 0; i < 4; i++)
                {
                    yield return null;
                    var n = rig.inputs;
                    moved |= n.move.y > .9f; turned |= n.look.x > 0f; held |= n.sprint && n.fire && n.aim; called |= n.callDown && n.answer == 0; seen = $"달리기 {n.sprint} 쏘기 {n.fire} 겨누기 {n.aim}";
                }
                Assert.IsTrue(moved, "왼쪽 막대로 움직이지 않음"); Assert.IsTrue(turned, "오른쪽 막대로 돌지 않음"); Assert.IsTrue(held, "방아쇠와 달리기가 인식되지 않음: " + seen); Assert.IsTrue(called, "왼쪽 화살표가 인식되지 않음");
                Assert.IsTrue(Keys.Pad); Assert.AreEqual("[A] 줍기   [RT] 쏘기   [▶] 주무기   [L Stick] 걷기", Lang.T("[E] 줍기   [왼쪽 버튼] 쏘기   [1] [2] [3] 주무기   [W A S D] 걷기"));
                Lang.Show(1); Assert.AreEqual("[RT] Fire", Lang.T("[왼쪽 버튼] 쏘기"));
            }
            finally
            {
                rig.inputs.simulated = true; Lang.Show(was); InputSystem.RemoveDevice(pad); Keys.Hold(false);
                settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = editor;
            }
            Assert.AreEqual("[E] 줍기", Lang.T("[E] 줍기"));
        }

        [UnityTest]
        public IEnumerator 걸을_수_있는_길이_정문과_우회로로_이어진다()
        {
            FreezeEnemies();
            foreach (var via in new[] { new Vector3(0, 0, 91.5f), new Vector3(-28.7f, 0, 91.5f), new Vector3(20, 0, 36) })
            {
                var path = new NavMeshPath();
                NavMesh.SamplePosition(new Vector3(0, 0, 8), out var a, 2, NavMesh.AllAreas);
                NavMesh.SamplePosition(via, out var b, 2, NavMesh.AllAreas);
                Assert.IsTrue(NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path));
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, via.ToString());
            }
            yield return null;
        }

        /// 설정에서 값의 왼쪽 화살표를 마우스로 누르면 줄고, 오른쪽 화살표를 누르면 는다
        [UnityTest]
        public IEnumerator 설정의_화살표는_누른_쪽으로_바뀐다()
        {
            foreach (var align in new[] { TextAnchor.MiddleLeft, TextAnchor.MiddleCenter })
            {
                var panel = Panel.Open("시험", .5f, new Vector2(align == TextAnchor.MiddleLeft ? 0f : .5f, .5f), Vector2.zero, align); int value = 5;
                panel.menu.Set("", new System.Collections.Generic.List<Menu.Item> { new Menu.Item("마우스 감도", () => $"‹  {value}  ›", d => value += d) }); yield return null; yield return null;
                var all = (System.Collections.Generic.List<UnityEngine.UI.Text>)typeof(Menu).GetField("values", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(panel.menu); var t = all[0]; var r = t.rectTransform; float w = t.preferredWidth, left = align == TextAnchor.MiddleLeft ? r.rect.xMin : r.rect.center.x - w * .5f;
                Vector2 At(float x) => RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(new Vector3(x, r.rect.center.y, 0)));
                Assert.Greater(w, 20f); Assert.AreEqual(-1, panel.menu.Side(0, At(left + 4f)), "왼쪽 화살표"); Assert.AreEqual(1, panel.menu.Side(0, At(left + w - 4f)), "오른쪽 화살표"); Assert.AreEqual(1, panel.menu.Side(0, At(left - 200f)), "이름"); panel.Close(); yield return null;
            }
        }
    }
}
#endif
