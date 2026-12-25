using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 길 안내: 가야 할 곳에 노란 마름모와 거리를 띄우고, 화면 밖이면 가장자리에서 화살표로 가리킨다.
    /// 가까이 있는 줍거나 만질 수 있는 물건에는 작은 표시와 이름을 붙인다. 설정의 "길 안내"로 끈다.
    /// </summary>
    public class Guide : MonoBehaviour
    {
        const int Items = 6; const float Near = 9f, Named = 4.2f;
        static readonly Color Paper = new Color(.93f, .91f, .85f), Amber = new Color(.96f, .70f, .30f);
        /// <summary>길을 따라 모퉁이마다 가리키지 않고 목적지를 곧장 가리킨다 (적 사이를 숨어 지나갈 때).</summary>
        [NoAutoStaticsCleanup] public static bool Straight;
        /// <summary>이미 살펴본 물건. 다시 표시하지 않는다.</summary>
        [NoAutoStaticsCleanup] static readonly HashSet<IInteractable> seen = new HashSet<IInteractable>();
        public static void Seen(IInteractable i) { if (i is Examine) seen.Add(i); }

        PlayerRig rig; PhoneView phone; RectTransform area; CanvasGroup group;
        class Mark { public RectTransform root, arrow; public Image box; public Text text; public CanvasGroup group; public Vector3 at; public IInteractable what; public float alpha; }
        Mark goal; readonly Mark[] items = new Mark[Items]; readonly Collider[] around = new Collider[256]; readonly List<(float d, IInteractable what, Vector3 at)> found = new List<(float, IInteractable, Vector3)>();
        NavMeshPath path; float nextLook, nextPath, walk; Vector3 step; bool routed; Vector3 lastGoal; float fresh;
        /// <summary>시험이 본다: 지금 가리키는 자리와 남은 거리, 표시한 물건의 수</summary>
        public Vector3 Step => step; public float Left => walk; public int Marked => found.Count; public bool Showing => goal.alpha > .5f;

        public static Guide Create(Transform parent, PlayerRig rig)
        {
            var g = UiKit.Fill(parent, "길 안내", Color.clear); var me = g.gameObject.AddComponent<Guide>(); me.rig = rig; me.area = g.rectTransform; me.group = g.gameObject.AddComponent<CanvasGroup>(); me.path = new NavMeshPath(); seen.Clear(); Straight = false;
            me.goal = me.Make("목적지", 19f, 23, Amber); for (int i = 0; i < Items; i++) me.items[i] = me.Make("물건", 9f, 20, Paper); return me;
        }

        Mark Make(string name, float size, int font, Color color)
        {
            var m = new Mark { root = UiKit.Rect(transform, name, Vector2.one * .5f, Vector2.zero, Vector2.one) }; m.group = m.root.gameObject.AddComponent<CanvasGroup>(); m.group.alpha = 0f;
            var rim = UiKit.Box(m.root, "테두리", Vector2.one * .5f, Vector2.zero, Vector2.one * (size + 5f), new Color(0, 0, 0, .75f)); rim.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); m.box = UiKit.Box(rim.transform, "마름모", Vector2.one * .5f, Vector2.zero, Vector2.one * size, color);
            m.arrow = UiKit.Rect(m.root, "화살표", Vector2.one * .5f, Vector2.zero, Vector2.one); for (int s = -1; s <= 1; s += 2) { var back = UiKit.Box(m.arrow, "획 테두리", Vector2.one * .5f, new Vector2(7f * s, 27f), new Vector2(8f, 23f), new Color(0, 0, 0, .75f)); back.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f * s); var line = UiKit.Box(back.transform, "획", Vector2.one * .5f, Vector2.zero, new Vector2(4f, 19f), color); }
            m.arrow.gameObject.SetActive(false); m.text = UiKit.Shadowed(UiKit.Label(m.root, "글", Vector2.one * .5f, new Vector2(0, -size - 13f), new Vector2(360, 30), font, TextAnchor.MiddleCenter, color)); return m;
        }

        void Start() => phone = rig.GetComponentInChildren<PhoneView>(true);

        void LateUpdate()
        {
            bool on = Options.Guide && GameSession.IsPlaying && rig.CanAct && !rig.phone.IsOpen && !Cinema.Playing; group.alpha = Mathf.MoveTowards(group.alpha, on ? Mathf.Lerp(1f, .3f, rig.weapon.Aim01) : 0f, Time.unscaledDeltaTime * 5f); if (!on) return;
            var to = phone != null ? phone.destination : null; if (to != null) { if ((to.position - lastGoal).sqrMagnitude > .5f) { lastGoal = to.position; nextPath = 0f; fresh = Time.time; } if (Time.time >= nextPath) { nextPath = Time.time + .35f; Route(to.position); } if (!routed) { step = to.position; walk = Flat(step - rig.transform.position).magnitude; } }
            bool show = to != null && walk > 1.8f; goal.alpha = Mathf.MoveTowards(goal.alpha, show ? 1f : 0f, Time.deltaTime * 4f); goal.group.alpha = goal.alpha; if (to != null) { goal.at = Vector3.Distance(goal.at, step) > 40f || goal.alpha <= 0f ? step : Vector3.Lerp(goal.at, step, 1f - Mathf.Exp(-9f * Time.deltaTime)); goal.text.text = $"{Mathf.CeilToInt(walk)} m"; float pop = Mathf.Clamp01(1f - (Time.time - fresh) / 1.6f); goal.root.localScale = Vector3.one * (1f + pop * .55f + Mathf.Sin(Time.time * 3f) * .05f); Place(goal, true); }
            if (Time.time >= nextLook) { nextLook = Time.time + .25f; Search(); }
            for (int i = 0; i < Items; i++) { var m = items[i]; bool live = i < found.Count && found[i].what != rig.GetComponent<PlayerInteractor>().Target; if (i < found.Count) { if (m.what != found[i].what) { m.what = found[i].what; m.alpha = 0f; } m.at = found[i].at; } m.alpha = Mathf.MoveTowards(m.alpha, live ? 1f : 0f, Time.deltaTime * 5f); if (m.alpha > 0f) { float d = Vector3.Distance(m.at, rig.EyePosition); bool look = m.what is Examine; m.box.color = look ? new Color(Paper.r, Paper.g, Paper.b, .8f) : Amber; m.text.text = d < Named && m.what != null ? m.what.Prompt : ""; m.group.alpha = m.alpha * Mathf.InverseLerp(Near, Near - 2.5f, d) * (look ? .75f : 1f); Place(m, false); } else m.group.alpha = 0f; }
        }

        /// 목적지까지의 길에서 다음 모퉁이를 찾는다
        void Route(Vector3 to)
        {
            routed = false; if (Straight) return; Vector3 me = rig.transform.position; if (!NavMesh.SamplePosition(me, out var a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var b, 3f, NavMesh.AllAreas) || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) return;
            var c = path.corners; if (c.Length < 2) return; walk = 0f; for (int i = 1; i < c.Length; i++) walk += Flat(c[i] - c[i - 1]).magnitude; int k = 1; while (k < c.Length - 1 && (Flat(c[k] - me).magnitude < 2.6f || Clear(c[k + 1]))) k++; step = k == c.Length - 1 ? to : c[k] + Vector3.up * 1.25f; routed = true;
        }
        bool Clear(Vector3 at) => !Physics.Linecast(rig.EyePosition, at + Vector3.up * 1.1f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        void Search()
        {
            found.Clear(); Vector3 eye = rig.EyePosition; int n = Physics.OverlapSphereNonAlloc(eye, Near, around, Layers.WorldMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var what = around[i].GetComponentInParent<IInteractable>(); if (what == null || seen.Contains(what)) continue; bool have = false; foreach (var f in found) have |= f.what == what; if (have) continue; string say = what.Prompt; if (string.IsNullOrEmpty(say)) continue;
                var box = around[i].bounds; Vector3 at = box.center; if (goal.alpha > .5f && phone.destination != null && Vector3.Distance(at, phone.destination.position) < 1.2f) continue;
                if (Physics.Linecast(eye, at, out var wall, Layers.WorldMask, QueryTriggerInteraction.Ignore) && wall.collider.GetComponentInParent<IInteractable>() != what) continue;
                at.y = Mathf.Min(box.max.y + .12f, eye.y + .1f); found.Add((Vector3.Distance(at, eye), what, at));
            }
            found.Sort((x, y) => x.d.CompareTo(y.d)); if (found.Count > Items) found.RemoveRange(Items, found.Count - Items);
        }

        /// 세상의 자리를 화면에 옮긴다. edge면 화면 밖에 있을 때 가장자리에 붙이고 화살표를 단다
        void Place(Mark m, bool edge)
        {
            var cam = rig.controller.cam; Vector3 v = cam.WorldToViewportPoint(m.at); Vector2 half = area.rect.size * .5f, p = new Vector2((v.x - .5f) * half.x * 2f, (v.y - .5f) * half.y * 2f); bool behind = v.z < .05f; if (behind) p = -p; float w = half.x - 150f, h = half.y - 190f; bool off = behind || Mathf.Abs(p.x) > w || Mathf.Abs(p.y) > h;
            if (off && !edge) { m.group.alpha = 0f; return; }
            if (off) { if (behind && Mathf.Abs(p.y) < h) p.y = -h; if (p.sqrMagnitude < 1f) p = Vector2.down; float k = Mathf.Min(w / Mathf.Max(1f, Mathf.Abs(p.x)), h / Mathf.Max(1f, Mathf.Abs(p.y))); p *= k; p.y = Mathf.Max(p.y, -half.y * .46f); } m.root.anchoredPosition = p; if (m.arrow.gameObject.activeSelf != (edge && off)) m.arrow.gameObject.SetActive(edge && off); if (off) m.arrow.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg - 90f);
        }
    }
}
