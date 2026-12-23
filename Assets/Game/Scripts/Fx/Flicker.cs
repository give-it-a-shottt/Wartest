using UnityEngine;

namespace WayHome
{
    /// <summary>불빛의 흔들림.</summary>
    [RequireComponent(typeof(Light))]
    public class Flicker : MonoBehaviour
    {
        public float baseIntensity = 20f, amount = .35f, speed = 7f;
        Light lamp;
        void Awake() => lamp = GetComponent<Light>();
        void Update() => lamp.intensity = baseIntensity * (1f + (Mathf.PerlinNoise(Time.time * speed, transform.position.x) - .5f) * 2f * amount);
    }
}
