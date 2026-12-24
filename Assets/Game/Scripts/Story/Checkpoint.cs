using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>마지막 저장 지점. 장면을 다시 불러와도 남는다. 게임을 끄면 사라진다(이어하기는 타이틀 화면과 함께 만든다).</summary>
    [Serializable]
    public class Checkpoint
    {
        [NoAutoStaticsCleanup] public static Checkpoint Last;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Last = null;

        const float LeastHealth = 70f;   // 죽기 직전에 저장돼도 다시 해 볼 수 있게

        public MissionStep step;
        public Vector3 position;
        public float yaw, health, battery, clock;
        public int magazine, reserve, bandages, kills;
        public List<PhoneMessage> messages = new List<PhoneMessage>();
        public List<int> spent = new List<int>();   // 이미 쓴 물건과 쓰러진 적의 번호

        public static Checkpoint Capture(MissionStep step, PlayerRig rig, IReadOnlyList<Component> once)
        {
            var c = new Checkpoint
            {
                step = step, position = rig.transform.position, yaw = rig.transform.eulerAngles.y,
                health = rig.health.Current, battery = rig.phone.Battery, clock = MissionClock.Seconds,
                magazine = rig.weapon.RoundsInMagazine, reserve = rig.weapon.Reserve, bandages = rig.vitals.Bandages, kills = Telemetry.Current.kills
            };
            c.messages.AddRange(rig.phone.Messages);
            for (int i = 0; i < once.Count; i++) if (IsSpent(once[i])) c.spent.Add(i);
            return Last = c;
        }

        public void Restore(PlayerRig rig, IReadOnlyList<Component> once)
        {
            rig.controller.Teleport(position, yaw);
            rig.health.Set(Mathf.Max(health, LeastHealth));
            rig.phone.Restore(battery, messages);
            rig.vitals.SetBandages(bandages);
            // 탄약이 최소량보다 적으면 채워 막히지 않게 한다
            rig.weapon.Give(magazine, Mathf.Max(reserve, rig.weapon.balance.minimumRounds - magazine));
            MissionClock.Seconds = clock;
            Telemetry.Current.kills = kills;
            foreach (int i in spent) if (once[i] != null) Spend(once[i]);
        }

        static bool IsSpent(Component c) => c == null || c is ChargePoint p && p.Used || c is EnemyAI e && e.State == EnemyState.Dead || c is Health { IsDead: true };

        static void Spend(Component c)
        {
            if (c is ChargePoint p) p.Used = true;
            else UnityEngine.Object.Destroy(c.gameObject);
        }
    }

    /// <summary>이야기 속 시각. 18시 40분에 시작해 실제 시간만큼 흐른다.</summary>
    public static class MissionClock
    {
        [NoAutoStaticsCleanup] public static float Seconds;
        public static string Now { get { int m = 18 * 60 + 40 + Mathf.FloorToInt(Seconds / 60f); return $"{m / 60 % 24:00}:{m % 60:00}"; } }
    }
}
