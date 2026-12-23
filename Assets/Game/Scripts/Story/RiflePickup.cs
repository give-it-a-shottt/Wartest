using UnityEngine;

namespace WayHome
{
    /// <summary>침대 위에 둔 총. 집으면 손에 든다.</summary>
    public class RiflePickup : MonoBehaviour, IInteractable
    {
        public string Prompt => "총 챙기기";
        public string Interact(PlayerRig rig)
        {
            rig.weapon.Give(0, 0);
            SoundBank.Play2D(SoundId.MagazineIn, .7f);
            gameObject.SetActive(false);
            return null;
        }
    }
}
