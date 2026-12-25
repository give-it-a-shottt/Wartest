using System.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome.War
{
    /// <summary>끝: 한 사람씩 그 뒤의 일, 게임 제목, 올라가는 글. [Space]를 길게 누르면 넘어간다.</summary>
    public class Ending : MonoBehaviour
    {
        [NoAutoStaticsCleanup] public static bool Skip, Test; [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Skip = Test = false;
        const string Words = "<size=30>기획 · 이야기 · 프로그램 · 그림</size>\nTHE WAY HOME 만드는 사람들\n\n\n<size=30>3분대</size>\n박도윤    이하람    문태식    한지호\n최건우    오세진    정현우\n\n\n<size=30>만든 도구</size>\nUnity    Blender\n\n\n<size=30>글꼴</size>\n검은고딕    도현    주아    나눔손글씨 펜    Noto Sans KR\n<size=24>SIL Open Font License 1.1</size>\n\n\n<size=30>소리</size>\nOpenGameArt.org의 CC0 녹음\n\n\n이 이야기에 나오는 사람과 부대와 사건은\n모두 지어낸 것입니다.\n\n\n\n\n끝까지 함께 걸어 주셔서 고맙습니다.\n\n\n\n<size=54>밥은 드셨어요?</size>";
        Text roll, title; float at, held; bool over;

        public static IEnumerator Roll(Mission6 mission)
        {
            if (Cinema.I != null) yield return Cinema.I.Show(mission.story.After(), () => Cinema.I?.Stay()); var e = new GameObject("끝").AddComponent<Ending>(); while (!e.over) yield return null;
        }

        void Awake()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 60; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 1f; UiKit.Fill(transform, "바탕", new Color(.02f, .02f, .025f, 1f)); var paper = new Color(.93f, .91f, .85f);
            title = UiKit.Label(transform, "제목", new Vector2(.5f, .5f), Vector2.zero, new Vector2(1500, 400), 38, TextAnchor.MiddleCenter, paper); title.supportRichText = true; title.lineSpacing = 1.3f; title.text = "<size=150>귀가</size>\nTHE WAY HOME"; title.color = Color.clear;
            roll = UiKit.Label(transform, "글", new Vector2(.5f, 0), Vector2.zero, new Vector2(1600, 1900), 38, TextAnchor.UpperCenter, paper); roll.supportRichText = true; roll.lineSpacing = 1.4f; roll.text = Letters.Count == 0 ? Words : Words.Replace("이 이야기에 나오는", $"주머니에 남아 있던 편지 {Letters.Count}통은\n길이 열린 뒤에 모두 부쳤다.\n\n\n이 이야기에 나오는"); roll.rectTransform.pivot = new Vector2(.5f, 1f); roll.rectTransform.anchoredPosition = new Vector2(0, -40);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; at += dt; var input = PlayerRig.Instance.inputs; held = input.skip ? held + dt : 0f; if (held > .9f) over = true; float a = Mathf.Clamp01((at - .8f) / 1.8f) * Mathf.Clamp01((7.5f - at) / 1.6f); title.color = new Color(.93f, .91f, .85f, a); if (at < 7.5f) return;
            float tall = roll.preferredHeight, y = -40f + (at - 7.5f) * 74f, stop = tall + 540f - 60f; roll.rectTransform.anchoredPosition = new Vector2(0, Mathf.Min(y, stop)); if (y > stop + 74f * 5f) over = true;
        }
    }
}
