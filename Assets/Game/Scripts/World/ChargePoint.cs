using UnityEngine;

namespace WayHome
{
    /// <summary>한 번만 쓸 수 있는 충전 지점.</summary>
    public class ChargePoint : MonoBehaviour, IInteractable
    {
        [Range(0, 1)] public float amount = .1f;
        bool used;
        public string Prompt => used ? "방전된 보조 배터리" : "휴대폰 충전하기";

        public string Interact(PlayerRig rig)
        {
            if (used) return "더는 남아 있지 않다.";
            used = true;
            rig.phone.Charge(amount);
            SoundBank.Play2D(SoundId.PhoneTap, .6f);
            return "휴대폰을 조금 충전했다.";
        }
    }
}
