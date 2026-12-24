using UnityEngine;

namespace WayHome.War
{
    /// <summary>시가지의 모양을 담는 그릇. 글자가 아니라 이진수로 저장해서 가볍다.</summary>
    [PreferBinarySerialization] public class CityMeshes : ScriptableObject { public int count; }
}
