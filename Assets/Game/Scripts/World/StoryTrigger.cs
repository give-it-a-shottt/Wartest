using UnityEngine;

namespace WayHome
{
    /// <summary>플레이어가 들어오면 한 번 실행된다: 메시지, 독백, 도착.</summary>
    public class StoryTrigger : MonoBehaviour
    {
        public bool isGoal;
        public string thought;
        public PhoneMessage message;
        [Tooltip("들어오면 켜지는 것. 적 무리를 넣는다.")] public GameObject activate;
        bool done;

        void OnTriggerEnter(Collider other)
        {
            if (done || other.gameObject.layer != Layers.Player) return;
            var rig = other.GetComponentInParent<PlayerRig>();
            if (rig == null || !rig.CanAct) return;
            done = true;
            if (activate != null && !activate.activeSelf)
            {
                activate.SetActive(true);
                SoundBank.Play2D(SoundId.FarBlast, 1f);
            }
            if (!string.IsNullOrEmpty(thought)) Hud.Say(thought);
            if (!string.IsNullOrEmpty(message.body)) rig.phone.Receive(message);
            if (isGoal) GameSession.Instance.Complete();
        }
    }
}
