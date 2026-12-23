using UnityEngine;

namespace WayHome
{
    public class BandagePickup : MonoBehaviour, IInteractable
    {
        public string Prompt => "붕대 챙기기";

        public string Interact(PlayerRig rig)
        {
            rig.vitals.AddBandages(1);
            SoundBank.Play2D(SoundId.Pickup, .6f);
            Destroy(gameObject);
            return "붕대를 챙겼다.";
        }
    }
}
