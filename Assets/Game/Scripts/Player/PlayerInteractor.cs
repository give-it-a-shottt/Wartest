using UnityEngine;

namespace WayHome
{
    public interface IInteractable
    {
        string Prompt { get; }
        /// <returns>화면에 보여 줄 문장. 없으면 null.</returns>
        string Interact(PlayerRig rig);
    }

    public class PlayerInteractor : MonoBehaviour
    {
        public PlayerRig rig;
        public float reach = 2.3f;
        public IInteractable Target { get; private set; }

        readonly RaycastHit[] hits = new RaycastHit[16];

        void Update()
        {
            Target = null;
            if (!rig.CanAct || rig.phone.IsOpen) return;
            Target = Find();
            if (Target != null && rig.inputs.interactDown)
            {
                string message = Target.Interact(rig);
                Guide.Seen(Target); if (!string.IsNullOrEmpty(message)) Hud.Say(message);
            }
        }

        IInteractable Find()
        {
            var cam = rig.controller.cam.transform;
            int n = Physics.SphereCastNonAlloc(cam.position, .25f, cam.forward, hits, reach, Layers.WorldMask, QueryTriggerInteraction.Collide);
            float best = float.MaxValue;
            IInteractable found = null;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance >= best) continue;
                var candidate = hits[i].collider.GetComponentInParent<IInteractable>();
                if (candidate == null || string.IsNullOrEmpty(candidate.Prompt)) continue;
                Vector3 center = hits[i].collider.bounds.center;
                // 벽 너머의 물건은 고르지 않는다
                if (Physics.Linecast(cam.position, center, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore)
                    && wall.collider != hits[i].collider && wall.distance < Vector3.Distance(cam.position, center) - .3f) continue;
                best = hits[i].distance;
                found = candidate;
            }
            return found;
        }
    }
}
