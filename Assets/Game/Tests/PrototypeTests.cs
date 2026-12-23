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

        [UnitySetUp]
        public IEnumerator Load()
        {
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
            string log = GameSession.Instance != null ? GameSession.Instance.LogPath : null;
            if (!string.IsNullOrEmpty(log) && File.Exists(log)) File.Delete(log);   // 테스트 기록이 실제 플레이 기록과 섞이지 않게
            yield return null;
        }

        static void WakeEnemies() => Object.FindObjectsByType<StoryTrigger>(FindObjectsInactive.Exclude).First(t => t.activate != null).activate.SetActive(true);
        static void FreezeEnemies() { WakeEnemies(); foreach (var e in EnemyAI.All.ToArray()) e.enabled = false; }

        /// 적 한 명을 시험 위치에 세우고 나머지는 멈춘다.
        EnemyAI Stage(Vector3 player, Vector3 enemy)
        {
            FreezeEnemies();
            var e = Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Exclude).First();
            e.transform.position = enemy;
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
        public IEnumerator 숙이고_서쪽으로_돌면_들키지_않고_도착한다()
        {
            Time.timeScale = 4f;
            foreach (var p in new[] { new Vector3(6.3f, 0, 3), new Vector3(5, 0, 10), new Vector3(4.5f, 0, 24.5f), new Vector3(-10, 0, 24.8f), new Vector3(-15, 0, 26), new Vector3(-28.5f, 0, 31), new Vector3(-28.5f, 0, 92.5f), new Vector3(-28.5f, 0, 107) })
                yield return Walk(p, true, 60f);
            Debug.Log($"[측정] 우회 완료: {GameSession.Instance.Phase}, 교전한 적 {EnemyAI.All.Count(e => e.State == EnemyState.Combat)}명, {Telemetry.Current.minutes:0.0}분");
            Assert.AreEqual(SessionPhase.Complete, GameSession.Instance.Phase);
            Assert.AreEqual(0, EnemyAI.All.Count(e => e.State == EnemyState.Combat));
            Assert.AreEqual(100f, rig.health.Current);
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
                if (Time.time - start > limit) Assert.Fail($"{target}까지 가지 못하고 {rig.transform.position}에서 멈춤");
                rig.controller.LookAt(rig.EyePosition + to);
                rig.inputs.move = Vector2.up;
                foreach (var e in EnemyAI.All)
                    if (e.State != EnemyState.Patrol && noticed.Add(e)) Debug.Log($"[측정] {e.transform.position}의 적이 {rig.transform.position}의 플레이어를 알아챔 ({e.State})");
                yield return null;
            }
            rig.inputs.move = Vector2.zero;
        }

        [UnityTest]
        public IEnumerator 사격장에서_연습하는_동안에는_적이_없다()
        {
            for (int i = 0; i < 5; i++) { rig.weapon.Fire(); yield return new WaitForSeconds(.15f); }
            Assert.AreEqual(0, EnemyAI.All.Count);
            rig.controller.Teleport(new Vector3(6, .05f, 20));
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(8, EnemyAI.All.Count);
        }

        /// 이길 수 있는지, 탄약이 얼마나 드는지 재는 자동 플레이. 사람보다 단순하게 서서 쏜다.
        [UnityTest]
        public IEnumerator 측정용_자동_전투([Values(1, 2, 3)] int seed)
        {
            Random.InitState(seed);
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
            }
            finally
            {
                rig.inputs.simulated = true;
                InputSystem.RemoveDevice(keyboard); InputSystem.RemoveDevice(mouse);
                settings.backgroundBehavior = background; settings.editorInputBehaviorInPlayMode = editor;
            }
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

        [UnityTest]
        public IEnumerator 죽으면_다시_시작하고_사망_횟수가_남는다()
        {
            FreezeEnemies();
            rig.health.Apply(new DamageInfo { amount = 999 });
            Assert.AreEqual(SessionPhase.Dead, GameSession.Instance.Phase);
            string log = GameSession.Instance.LogPath;
            Assert.IsTrue(File.Exists(log)); File.Delete(log);
            var old = rig;
            yield return new WaitForSecondsRealtime(3.6f);
            Assert.IsTrue(old == null, "장면이 다시 시작되지 않음");
            Assert.AreEqual(100f, PlayerRig.Instance.health.Current);
            Assert.GreaterOrEqual(Telemetry.Current.deaths, 1);
        }
    }
}
#endif
