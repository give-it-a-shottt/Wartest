using UnityEngine;

namespace WayHome
{
    /// <summary>보유 탄약이 최소량보다 적을 때 최소량까지 채워 주는 상자.</summary>
    public class AmmoCrate : MonoBehaviour, IInteractable
    {
        public string Prompt => "탄약 상자 열기";

        public string Interact(PlayerRig rig)
        {
            int missing = rig.weapon.balance.minimumRounds - rig.weapon.TotalRounds;
            if (missing <= 0) return "지금은 충분하다. 다른 사람 몫은 남겨 두자.";
            rig.weapon.AddRounds(missing);
            SoundBank.Play2D(SoundId.Pickup, .7f);
            return "탄약을 채웠다.";
        }
    }
}
