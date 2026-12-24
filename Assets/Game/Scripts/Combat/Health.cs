using System;
using UnityEngine;

namespace WayHome
{
    public struct DamageInfo
    {
        public float amount;
        public bool headshot;
        public Vector3 point;
        public Vector3 direction;
        public Vector3 sourcePosition;
    }

    public class Health : MonoBehaviour
    {
        public float Max { get; private set; } = 100f;
        public float Current { get; private set; } = 100f;
        public bool IsDead => Current <= 0f;
        public float LastDamageTime { get; private set; } = -999f;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;

        public void Init(float max) { Max = max; Current = max; }
        /// <summary>저장 지점에서 되살릴 때 쓴다.</summary>
        public void Set(float value) => Current = Mathf.Clamp(value, 1f, Max);

        /// <summary>받는 피해의 배율. 난이도가 정한다.</summary>
        [System.NonSerialized] public float hurt = 1f;

        public void Apply(DamageInfo info)
        {
            info.amount *= hurt;
            if (IsDead || info.amount <= 0f) return;
            Current = Mathf.Max(0f, Current - info.amount);
            LastDamageTime = Time.time;
            Damaged?.Invoke(info);
            if (IsDead) Died?.Invoke(info);
        }

        /// <param name="cap">이 값을 넘겨 회복하지 않는다. 음수면 최대 체력.</param>
        public void Heal(float amount, float cap = -1f)
        {
            if (IsDead) return;
            float limit = cap < 0f ? Max : Mathf.Min(cap, Max);
            if (Current < limit) Current = Mathf.Min(limit, Current + amount);
        }
    }
}
