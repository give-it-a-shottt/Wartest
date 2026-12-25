using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>손에 든 휴대폰의 화면: 지도, 메시지, 배터리, 신호.</summary>
    public class PhoneView : MonoBehaviour
    {
        public PlayerRig rig;
        public Transform screenAnchor;
        [Tooltip("지도에 담을 땅의 중심과 크기")] public Vector2 mapCenter = new Vector2(0, 48);
        public Vector2 mapSize = new Vector2(66, 132);
        public Transform destination;

        static readonly Vector3 Up = new Vector3(-.03f, -.012f, .195f), Down = new Vector3(-.1f, -.42f, .28f);
        static readonly Color Ink = new Color(.9f, .93f, .92f), Dim = new Color(.55f, .62f, .62f);
        const float W = 360, H = 780;

        RenderTexture mapTexture;
        GameObject mapPage, messagePage;
        CanvasGroup screen;
        RectTransform playerDot, goalDot;
        Text status, messages, footer, clock;
        float raise;
        int shownVersion = -1;

        void Start()
        {
            BuildScreen();
            DrawMap();
            transform.localPosition = Down;
        }

        void BuildScreen()
        {
            var go = new GameObject("화면", typeof(RectTransform));
            go.transform.SetParent(screenAnchor, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            screen = go.AddComponent<CanvasGroup>();
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(W, H);
            rt.localScale = Vector3.one * (.0700f / W);

            UiKit.Fill(rt, "바탕", new Color(.05f, .07f, .08f));
            clock = UiKit.Label(rt, "시각", new Vector2(0, 1), new Vector2(18, -12), new Vector2(120, 30), 24, TextAnchor.MiddleLeft, Ink);
            status = UiKit.Label(rt, "상태", new Vector2(1, 1), new Vector2(-18, -12), new Vector2(260, 30), 24, TextAnchor.MiddleRight, Ink);
            footer = UiKit.Label(rt, "안내", new Vector2(.5f, 0), new Vector2(0, 14), new Vector2(W, 30), 22, TextAnchor.MiddleCenter, Dim);

            mapPage = UiKit.Rect(rt, "지도", new Vector2(.5f, .5f), new Vector2(0, -2), new Vector2(312, 624)).gameObject;
            var raw = mapPage.AddComponent<RawImage>();
            mapTexture = new RenderTexture(312, 624, 16) { name = "휴대폰 지도" };
            raw.texture = mapTexture;
            raw.color = new Color(.75f, .9f, .85f);
            goalDot = UiKit.Box(mapPage.transform, "목적지", new Vector2(.5f, .5f), Vector2.zero, new Vector2(18, 18), new Color(.95f, .75f, .35f)).rectTransform;
            goalDot.localRotation = Quaternion.Euler(0, 0, 45);
            playerDot = UiKit.Box(mapPage.transform, "나", new Vector2(.5f, .5f), Vector2.zero, new Vector2(14, 14), new Color(.35f, .75f, 1f)).rectTransform;
            UiKit.Box(playerDot, "방향", new Vector2(.5f, 0), new Vector2(0, 12), new Vector2(5, 18), new Color(.35f, .75f, 1f));

            messagePage = UiKit.Rect(rt, "메시지", new Vector2(.5f, .5f), new Vector2(0, -2), new Vector2(320, 620)).gameObject;
            messages = UiKit.Label(messagePage.transform, "목록", new Vector2(0, 1), Vector2.zero, new Vector2(286, 620), 29, TextAnchor.UpperLeft, Ink);      // 오른쪽 가장자리는 손가락이 덮는다
            messages.supportRichText = true;
        }

        // 지도는 처음에 찍고, 포격으로 길이 바뀌면 다시 찍는다. 적은 지도에 나오지 않는다.
        public void DrawMap()
        {
            if (mapTexture == null) return;      // 아직 화면을 만들기 전이면 Start가 그린다
            var mapCamera = new GameObject("지도 카메라").AddComponent<Camera>();
            mapCamera.transform.SetPositionAndRotation(new Vector3(mapCenter.x, 60, mapCenter.y), Quaternion.Euler(90, 0, 0));
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = mapSize.y * .5f;
            mapCamera.aspect = mapSize.x / mapSize.y;
            mapCamera.nearClipPlane = 1; mapCamera.farClipPlane = 80;
            mapCamera.cullingMask = Layers.WorldMask;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(.08f, .11f, .11f);
            mapCamera.targetTexture = mapTexture;
            mapCamera.enabled = false;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            mapCamera.Render();
            RenderSettings.fog = fog;
            mapCamera.targetTexture = null;
            Destroy(mapCamera.gameObject);
        }

        void OnDestroy() { if (mapTexture != null) mapTexture.Release(); }

        void LateUpdate()
        {
            var phone = rig.phone;
            raise = Mathf.MoveTowards(raise, phone.IsOpen && rig.CanAct ? 1f : 0f, Time.deltaTime / .22f);
            float k = Mathf.SmoothStep(0, 1, raise);
            transform.localPosition = Vector3.Lerp(Down, Up, k);
            transform.localRotation = Quaternion.Euler(Mathf.Lerp(40, 2, k), Mathf.Lerp(-20, 3, k), 0);
            screenAnchor.gameObject.SetActive(raise > .01f);
            if (raise <= .01f) return;

            bool on = phone.Battery > 0f;
            screen.alpha = on ? 1f : 0f;
            if (!on) return;
            mapPage.SetActive(!phone.ShowingMessages);
            messagePage.SetActive(phone.ShowingMessages);
            clock.text = MissionClock.Now;
            status.text = $"{(phone.LightOn ? "불빛  " : "")}{phone.Signal}  {Mathf.CeilToInt(phone.Battery * 100)}%";
            status.color = phone.Battery < .2f ? new Color(1f, .5f, .4f) : Ink;
            footer.text = phone.ShowingMessages ? "왼쪽 버튼   지도 보기" : phone.Unread > 0 ? $"왼쪽 버튼   새 메시지 {phone.Unread}" : "왼쪽 버튼   메시지 보기";

            Place(playerDot, rig.transform.position);
            playerDot.localRotation = Quaternion.Euler(0, 0, -rig.transform.eulerAngles.y);
            goalDot.gameObject.SetActive(destination != null);
            if (destination != null) Place(goalDot, destination.position);
            if (shownVersion != phone.Version) RefreshMessages();
        }

        void Place(RectTransform dot, Vector3 world)
        {
            float x = Mathf.Clamp((world.x - mapCenter.x) / mapSize.x, -.48f, .48f), y = Mathf.Clamp((world.z - mapCenter.y) / mapSize.y, -.48f, .48f);
            dot.anchoredPosition = new Vector2(x * 312, y * 624);
        }

        void RefreshMessages()
        {
            shownVersion = rig.phone.Version;
            int count = rig.phone.Messages.Count;
            if (count == 0) { messages.text = "\n받은 메시지가 없다."; return; }
            // 화면에 온전히 들어가는 만큼만, 새것부터. 긴 메시지가 휴대폰 밖으로 흘러내리지 않게 한다
            var sb = new StringBuilder(); string fits = null;
            for (int i = count - 1; i >= 0; i--)
            {
                var m = rig.phone.Messages[i];
                sb.Append($"<b>{m.sender}</b>  <size=21><color=#8C9E9E>{m.time}</color></size>\n{m.body}\n\n");
                messages.text = sb.ToString(); if (fits != null && messages.preferredHeight > 612f + 60f) { messages.text = fits; break; } fits = messages.text;
            }
        }
    }
}
