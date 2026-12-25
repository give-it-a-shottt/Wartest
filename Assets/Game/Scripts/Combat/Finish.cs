using System.Collections.Generic;
using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 총 무늬. 해낸 일이 쌓이면 하나씩 열리고, 고른 무늬는 모든 총에 입힌다.
    /// 겉그림을 실행 중에 한 번 굽기 때문에 그림 파일이 늘지 않는다.
    /// </summary>
    public class Finish : MonoBehaviour
    {
        public sealed class Look { public string name; public int need, kind; public float scale, metal, gloss; public string[] tones; }
        public static readonly Look[] All =
        {
            new Look { name = "공장 그대로" },
            new Look { name = "가을 들판", need = 3, kind = 0, scale = 17f, metal = .05f, gloss = .34f, tones = new[] { "#9C8052", "#5E4A2C", "#6E6B3C", "#2C281B" } },
            new Look { name = "눈 덮인 고개", need = 6, kind = 0, scale = 13f, metal = .05f, gloss = .38f, tones = new[] { "#CFD0CB", "#A6AAAC", "#6A7074", "#3A3F44" } },
            new Look { name = "회색 거리", need = 10, kind = 1, scale = 20f, metal = .08f, gloss = .36f, tones = new[] { "#84888B", "#5A5F63", "#33373B", "#B2B4B4" } },
            new Look { name = "새벽 강", need = 14, kind = 2, scale = 30f, metal = .10f, gloss = .42f, tones = new[] { "#33495A", "#1C2A36", "#56707E", "#8499A0" } },
            new Look { name = "오래된 놋쇠", need = 19, kind = 3, scale = 12f, metal = .92f, gloss = .66f, tones = new[] { "#C39A55", "#8A6434", "#4E5B45", "#000000" } },
        };
        public static bool Open(int k) => Feats.Count >= All[k].need;
        /// <summary>지금 입을 무늬. 아직 열리지 않은 것을 골라 두었으면 공장 그대로다.</summary>
        public static int Now { get { int k = Mathf.Clamp(Flow.Paint, 0, All.Length - 1); return Open(k) ? k : 0; } }
        /// <summary>방금 이룬 기록으로 새로 열린 무늬</summary>
        public static Look Opened(int count) => System.Array.Find(All, a => a.need > 0 && a.need == count);
        /// <summary>메뉴의 한 줄. 잠긴 것은 기록이 몇 개 필요한지 알려 준다.</summary>
        public static Menu.Item Row() => new Menu.Item("총 무늬", () => { int k = Mathf.Clamp(Flow.Paint, 0, All.Length - 1); return $"‹  {All[k].name}  ›" + (Open(k) ? "" : $"  <size=22><color=#A8A499>기록 {All[k].need}개를 이루면 열린다</color></size>"); }, d => Flow.Paint = (Mathf.Clamp(Flow.Paint, 0, All.Length - 1) + d + All.Length) % All.Length);

        // ---------------------------------------------------------------- 입히기
        static readonly HashSet<string> Guns = new HashSet<string> { "Rifle", "Sniper", "MachineGun", "Launcher" };
        readonly List<(Renderer part, int slot, Material plain)> parts = new List<(Renderer, int, Material)>(); readonly Dictionary<Material, Material> worn = new Dictionary<Material, Material>(); readonly List<Object> made = new List<Object>(); int shown;

        void Start()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) { var all = r.sharedMaterials; for (int i = 0; i < all.Length; i++) if (all[i] != null && Guns.Contains(all[i].name)) parts.Add((r, i, all[i])); }
        }
        void Update() { int k = Now; if (k != shown) Wear(k); }
        void OnDestroy() => Clear();
        void Clear() { foreach (var o in made) { if (o is RenderTexture t) t.Release(); Destroy(o); } made.Clear(); worn.Clear(); }

        void Wear(int k)
        {
            shown = k; foreach (var (part, slot, plain) in parts) Put(part, slot, plain); Clear(); if (k == 0) return; var look = All[k]; var shader = Resources.Load<Shader>("GunFinish"); if (shader == null) return;
            var brush = new Material(shader); for (int i = 0; i < 4; i++) { ColorUtility.TryParseHtmlString(look.tones[i], out var c); brush.SetVector("_" + "ABCD"[i], c.linear); } brush.SetFloat("_Kind", look.kind); brush.SetFloat("_Scale", look.scale);
            var coat = new Texture2D(4, 4, TextureFormat.RGBA32, false, true); var fill = new Color[16]; for (int i = 0; i < 16; i++) fill[i] = new Color(look.metal, 1f, 1f, look.gloss); coat.SetPixels(fill); coat.Apply(false, true); made.Add(coat);
            foreach (var (part, slot, plain) in parts)
            {
                if (!worn.TryGetValue(plain, out var m))
                {
                    var from = plain.GetTexture("_BaseMap"); var to = new RenderTexture(2048, 2048, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { useMipMap = true, autoGenerateMips = false, anisoLevel = 8, filterMode = FilterMode.Trilinear, name = $"{plain.name} {look.name}" }; bool was = GL.sRGBWrite; GL.sRGBWrite = true; Graphics.Blit(from, to, brush); GL.sRGBWrite = was; to.GenerateMips(); RenderTexture.active = null;
                    m = new Material(plain) { name = plain.name + " " + look.name }; m.SetTexture("_BaseMap", to); m.SetTexture("_MetallicGlossMap", coat); worn[plain] = m; made.Add(to); made.Add(m);
                }
                Put(part, slot, m);
            }
            Destroy(brush);
        }
        static void Put(Renderer r, int slot, Material m) { if (r == null) return; var all = r.sharedMaterials; all[slot] = m; r.sharedMaterials = all; }
    }
}
