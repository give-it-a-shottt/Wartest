using Unity.Scripting.LifecycleManagement;
using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    /// <summary>동시에 쏘는 적의 수를 제한한다.</summary>
    public static class ShooterLimit
    {
        [NoAutoStaticsCleanup] static readonly HashSet<EnemyAI> shooters = new HashSet<EnemyAI>();
        public static int Count => shooters.Count;

        public static bool TryAcquire(EnemyAI enemy, int limit)
        {
            if (shooters.Contains(enemy)) return true;
            if (shooters.Count >= limit) return false;
            shooters.Add(enemy);
            return true;
        }

        public static void Release(EnemyAI enemy) => shooters.Remove(enemy);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => shooters.Clear();
    }
}
