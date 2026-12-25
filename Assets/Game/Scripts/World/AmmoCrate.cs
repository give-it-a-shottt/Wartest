using UnityEngine;

namespace WayHome
{
    /// <summary>보유 탄약이 최소량보다 적을 때 최소량까지 채워 주는 상자.</summary>
    public class AmmoCrate : MonoBehaviour, IInteractable
    {
        [Tooltip("채워 줄 최소 보유량. 0이면 기본값")] public int fill;
        /// <summary>아직 열 수 없을 때 들려줄 말</summary>
        [System.NonSerialized] public string closed;
        public string Prompt => "탄약 상자 열기";

        public string Interact(PlayerRig rig)
        {
            if (!string.IsNullOrEmpty(closed)) return closed;
            int missing = (fill > 0 ? fill : rig.weapon.balance.minimumRounds) - rig.weapon.TotalRounds;
            if (missing <= 0) return "지금은 충분하다. 다른 사람 몫은 남겨 두자.";
            rig.weapon.AddRounds(missing);
            SoundBank.Play2D(SoundId.Pickup, .7f);
            return "탄약을 채웠다.";
        }
    }
}
