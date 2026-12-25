using UnityEngine;

namespace WayHome
{
    /// <summary>두 짝으로 된 문. [E]로 열거나, 지나가는 사람이 연다. 한 번 열면 열린 채로 둔다.</summary>
    public class Door : MonoBehaviour, IInteractable
    {
        public Transform[] leaves = new Transform[0]; [Tooltip("다 열렸을 때 돌아간 각도")] public float[] angles = new float[0];
        public bool Open { get; private set; } float turn;
        public string Prompt => Open ? null : "문 열기";
        public string Interact(PlayerRig rig) { Push(); return null; }
        /// 도는 동안에는 몸을 밀지 않게 판정을 끈다
        public void Push() { if (Open) return; Open = true; foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false; SoundBank.PlayAt(SoundId.Rattle, transform.position + Vector3.up * 1.1f, .35f, .8f); }
        void Update()
        {
            if (!Open || turn >= 1f) return; turn = Mathf.Min(1f, turn + Time.deltaTime / .9f); float k = Mathf.SmoothStep(0f, 1f, turn); for (int i = 0; i < leaves.Length; i++) leaves[i].localRotation = Quaternion.Euler(0, angles[i] * k, 0);
        }
    }
}
