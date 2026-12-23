using Unity.Scripting.LifecycleManagement;
using System;
using System.IO;
using UnityEngine;

namespace WayHome
{
    /// <summary>플레이 기록. 밸런스 가정을 확인하는 용도로 이 PC에만 저장하고 전송하지 않는다.</summary>
    [Serializable]
    public class Telemetry
    {
        [NoAutoStaticsCleanup] public static Telemetry Current = new Telemetry();

        public string result = "";
        public string endedAt = "";
        public float minutes;
        public int shots, hits, headshots, kills, enemiesLeft, deaths;
        public float accuracy, bypassedRatio, damageTaken, batteryLeft;
        public int roundsLeft;

        public static void Shot(bool hit, bool head)
        {
            Current.shots++;
            if (hit) Current.hits++;
            if (head) Current.headshots++;
        }

        public static void Kill() => Current.kills++;

        public static string Folder => Path.Combine(Application.persistentDataPath, "playlog");

        public string Finish(string how, PlayerRig rig)
        {
            result = how;
            endedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            enemiesLeft = 0;
            foreach (var e in EnemyAI.All) if (e.State != EnemyState.Dead) enemiesLeft++;
            accuracy = shots == 0 ? 0f : hits / (float)shots;
            bypassedRatio = kills + enemiesLeft == 0 ? 0f : enemiesLeft / (float)(kills + enemiesLeft);
            batteryLeft = rig.phone.Battery;
            roundsLeft = rig.weapon.TotalRounds;
            try
            {
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, $"{DateTime.Now:yyyyMMdd-HHmmss-fff}-{how}.json");
                File.WriteAllText(path, JsonUtility.ToJson(this, true));
                return path;
            }
            catch (IOException e) { Debug.LogWarning($"플레이 기록을 저장하지 못했습니다: {e.Message}"); return null; }
        }
    }
}
