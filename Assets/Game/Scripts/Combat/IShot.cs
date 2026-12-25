using UnityEngine;

namespace WayHome
{
    /// <summary>플레이어의 총알에 맞으면 무슨 일이 일어나는 물건.</summary>
    public interface IShot { void Shot(Vector3 way); }
}
