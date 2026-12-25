using System.Linq;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 모래주머니 위에 걸어 둔 기관총. [E]로 잡으면 그 자리에 서서 앞쪽만 돌아보며 쏜다. 탄은 떨어지지 않지만 오래 당기면 총열이 달아올라 잠깐 멎는다.
    /// 막아 내는 고비에서 가까운 모래주머니를 골라 그때 놓는다.
    /// </summary>
    public class Mount : MonoBehaviour
    {
        public static Mount I { get; private set; } public static bool On => I != null && I.held; public const float Swing = 62f;
        /// <summary>총열이 달아오른 정도 (1이면 멎는다)</summary>
        public float Heat { get; private set; } public bool Hot { get; private set; }
        PlayerRig rig; Transform look; Handle grip; Vector3 stand; float yaw, since, quiet; bool held;

        /// <summary>갈 곳 가까이에서 적 쪽을 보는 모래주머니에 총을 건다. 알맞은 곳이 없으면 놓지 않는다</summary>
        public static Mount Ready(Operation m, float reach = 16.5f)
        {
            if (I != null) Destroy(I.gameObject); I = null; if (m.gun == null) return null; Vector3 spot = m.Target; spot.y = 0; Transform best = null; float near = 1e9f; Vector3 face = Vector3.forward;
            foreach (var b in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
            {
                if (b.name != "모래주머니") continue; var t = b.transform; Vector3 f = t.forward.z >= 0f ? t.forward : -t.forward; f.y = 0; f.Normalize(); if (f.z < .8f) continue; Vector3 p = t.position; p.y = 0; if (Mathf.Abs(t.position.y - Field.I.Height(p)) > 1.2f) continue; float d = Vector3.Distance(p, spot) - (p.z - spot.z) * .35f - f.z * 5f; if (Vector3.Distance(p, spot) > reach || d >= near || Physics.Raycast(Field.I.On(p.x, p.z, 1.55f) + f * .6f, f, 22f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 at = Field.I.On(p.x - f.x * .95f, p.z - f.z * .95f, .06f); if (Physics.CheckCapsule(at + Vector3.up * .5f, at + Vector3.up * 1.6f, .3f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue; near = d; best = t; face = f;
            }
            if (best == null) return null; var o = new GameObject("거치 기관총").AddComponent<Mount>(); o.rig = m.rig; o.yaw = Quaternion.LookRotation(face).eulerAngles.y; Vector3 a = best.position - face * .95f; o.stand = Field.I.On(a.x, a.z, .06f); o.transform.SetPositionAndRotation(o.stand + Vector3.up * 1.36f + face * .52f, Quaternion.LookRotation(face));
            o.look = Instantiate(m.gun.gameObject, o.transform).transform; o.look.gameObject.SetActive(true); o.look.localPosition = Vector3.zero; o.look.localRotation = Quaternion.Euler(-3f, 0, 0); foreach (var c in o.look.GetComponentsInChildren<Collider>()) Destroy(c); var box = o.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(.7f, .6f, 1.2f); box.isTrigger = true; o.grip = o.gameObject.AddComponent<Handle>(); o.grip.prompt = "기관총을 잡는다"; o.grip.use = () => { o.Take(); return null; }; I = o; return o;
        }
        /// <summary>총이 있는 자리</summary>
        public Vector3 Place => stand;

        public void Take()
        {
            if (held || !rig.CanAct) return; held = true; since = Time.time; Heat = 0f; Hot = false; grip.Open(false); look.gameObject.SetActive(false); rig.controller.Stance(false, false); rig.controller.Teleport(stand, yaw); rig.controller.Root(yaw, Swing); Roles.I.Mount(true); rig.weapon.Fired += Warm; Hud.Hint("[왼쪽] 쏘기   [C] 숙이기   [E] 놓기      오래 당기면 총열이 달아오른다", 9f);
        }
        public void Leave()
        {
            if (!held) return; held = false; since = Time.time; rig.weapon.Fired -= Warm; rig.weapon.jam = false; rig.controller.Free(); Roles.I.Mount(false); look.gameObject.SetActive(true); rig.inputs.SwallowFire();
        }
        void Warm() { Heat += .0118f; quiet = Time.time + .22f; if (Heat < 1f || Hot) return; Heat = 1f; Hot = true; SoundBank.Play2D(SoundId.DryFire, .8f); }
        void Update()
        {
            if (!held) { if (Time.time - since > .5f && Time.time - since < 1f) grip.Open(true); return; } float dt = Time.deltaTime; if (Time.time > quiet) Heat = Mathf.Max(0f, Heat - dt * (Hot ? .30f : .24f)); if (Hot) { if (Random.value < dt * 14f) Fx.Smoke(rig.weapon.muzzle.position, Vector3.up * .7f, .5f, 1.1f, new Color(.7f, .7f, .7f, .25f)); if (Heat < .25f) Hot = false; } rig.weapon.jam = Hot; rig.weapon.heat = Heat;
            if (rig.health.IsDead || Ride.On || (rig.inputs.interactDown && Time.time - since > .5f && !rig.inputs.simulated)) Leave();
        }
        void OnDestroy() { if (held) Leave(); if (I == this) I = null; }
    }
}
