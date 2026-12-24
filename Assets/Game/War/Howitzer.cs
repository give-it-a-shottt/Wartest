using UnityEngine;

namespace WayHome.War
{
    /// <summary>뒤쪽 능선의 우리 곡사포. 쏠 때 포신이 밀리고 불길과 흙먼지가 인다.</summary>
    public class Howitzer : MonoBehaviour
    {
        public Transform gun, muzzle; public float raise = 34f; float at = -1f, kick; Vector3 home; public Vector3 Muzzle => muzzle.position;
        void Start() { home = gun.localPosition; gun.localRotation = Quaternion.Euler(-raise, 0, 0); }
        public void Fire(float wait) { if (at < 0f || at > Time.time + wait) at = Time.time + wait; }
        void Update()
        {
            if (kick > 0f) { kick = Mathf.Max(0f, kick - Time.deltaTime * .8f); gun.localPosition = home + gun.localRotation * Vector3.back * (.85f * Mathf.SmoothStep(0, 1, kick)); } if (at < 0f || Time.time < at) return; at = -1f; kick = 1f; Vector3 p = muzzle.position, d = muzzle.forward; Fx.Cannon(p, d); for (int i = 0; i < 5; i++) Fx.Smoke(transform.position + Random.insideUnitSphere * 2.4f + Vector3.up * .4f, Vector3.up * .6f, 3.4f, 3.4f, new Color(.44f, .37f, .29f, .26f));
            var b = Battle.I; float ear = Vector3.Distance(p, b.rig.EyePosition); b.Later(ear / 340f, ear < 60f ? SoundId.Cannon : SoundId.FarGun, p, 1f, Random.Range(.82f, .98f), ear < 60f ? 20f : 60f); b.rig.controller.Shake(Mathf.Clamp01(1f - ear / 70f) * .5f);
        }
    }
}
