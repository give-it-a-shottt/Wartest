using System;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>[E]로 만지는 것. 무엇을 할지는 미션이 정한다.</summary>
    public class Handle : MonoBehaviour, IInteractable
    {
        public string prompt; public Func<string> use; public string Prompt => prompt; public string Interact(PlayerRig rig) => use?.Invoke();
        /// <summary>만질 수 있게 하거나 막는다</summary>
        public void Open(bool can) { foreach (var c in GetComponents<Collider>()) c.enabled = can; }
    }
}
