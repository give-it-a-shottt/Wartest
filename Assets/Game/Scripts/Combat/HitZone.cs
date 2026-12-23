using UnityEngine;

namespace WayHome
{
    /// <summary>총알이 맞는 부위. 머리만 배율이 붙는다.</summary>
    public class HitZone : MonoBehaviour
    {
        public Health owner;
        public bool isHead;
    }
}
