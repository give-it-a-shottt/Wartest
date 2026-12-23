using Unity.Scripting.LifecycleManagement;
using System;
using UnityEngine;

namespace WayHome
{
    /// <summary>적이 들을 수 있는 소리. 발소리와 총성이 여기를 거친다.</summary>
    public static class Noise
    {
        [NoAutoStaticsCleanup] public static event Action<Vector3, float> Emitted;
        public static void Emit(Vector3 position, float radius) => Emitted?.Invoke(position, radius);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Emitted = null;
    }
}
