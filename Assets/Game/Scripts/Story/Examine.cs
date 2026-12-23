using UnityEngine;

namespace WayHome
{
    /// <summary>말을 걸면 한 문장을 들려주는 물건.</summary>
    public class Examine : MonoBehaviour, IInteractable
    {
        public string prompt, line;
        public string Prompt => prompt;
        public string Interact(PlayerRig rig) => line;
    }
}
