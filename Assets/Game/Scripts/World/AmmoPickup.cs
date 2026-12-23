using UnityEngine;

namespace WayHome
{
    /// <summary>적이 떨어뜨린 탄약.</summary>
    public class AmmoPickup : MonoBehaviour, IInteractable
    {
        public int rounds = 5;
        public string Prompt => "탄약 줍기";

        public string Interact(PlayerRig rig)
        {
            int taken = rig.weapon.AddRounds(rounds);
            if (taken == 0) return "더 들 수 없다.";
            SoundBank.Play2D(SoundId.Pickup, .6f);
            rounds -= taken;
            if (rounds <= 0) Destroy(gameObject);
            return "탄약을 조금 주웠다.";
        }

        public static AmmoPickup Drop(Vector3 position, int rounds)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "떨어진 탄약";
            go.transform.SetPositionAndRotation(position + Vector3.up * .06f, Quaternion.Euler(0, Random.Range(0, 360), 0));
            go.transform.localScale = new Vector3(.24f, .12f, .16f);
            go.GetComponent<Renderer>().sharedMaterial = Fx.AmmoMaterial;
            // 작은 물건이라 집기 쉽게 판정을 넓힌다
            var box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3f, 5f, 4f);
            var pickup = go.AddComponent<AmmoPickup>();
            pickup.rounds = rounds;
            return pickup;
        }
    }
}
