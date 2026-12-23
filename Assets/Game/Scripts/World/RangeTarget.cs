using UnityEngine;

namespace WayHome
{
    /// <summary>맞으면 넘어갔다가 다시 일어서는 사격 표적.</summary>
    public class RangeTarget : MonoBehaviour
    {
        public Transform plate;
        float down = -1f;
        public bool IsDown => down >= 0f;
        /// <summary>서 있던 표적이 맞아 넘어갈 때.</summary>
        public event System.Action Knocked;

        public void Hit() { if (IsDown) return; down = 0f; Knocked?.Invoke(); }

        void Update()
        {
            if (!IsDown) return;
            down += Time.deltaTime;
            float angle = down < .15f ? down / .15f : down < 2.5f ? 1f : 1f - (down - 2.5f) / .4f;
            plate.localRotation = Quaternion.Euler(88f * Mathf.Clamp01(angle), 0, 0);
            if (down > 2.9f) { down = -1f; plate.localRotation = Quaternion.identity; }
        }
    }
}
