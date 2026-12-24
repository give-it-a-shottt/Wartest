using UnityEngine;

namespace WayHome.War
{
    /// <summary>강물에 떨어진 포탄: 흰 물기둥이 솟았다가 비처럼 떨어진다.</summary>
    public static class Splash
    {
        /// <summary>그 자리가 물이면 물 위로 옮기고 참을 돌려준다</summary>
        public static bool Wet(ref Vector3 p) { if (Field.I == null || Field.I.map != Field.Map.River || p.z < River.Shore || p.z > River.South || p.y > River.Water + .2f || River.On(p.x, p.z, 1.4f)) return false; p.y = River.Water; return true; }
        public static void Up(Vector3 p, float size)
        {
            var white = new Color(.66f, .72f, .78f, .62f); for (int i = 0; i < 9; i++) { float t = i / 8f; Fx.Smoke(p + Random.insideUnitSphere * .5f * size, new Vector3(Random.Range(-1f, 1f), Mathf.Lerp(4f, 17f, t), Random.Range(-1f, 1f)) * size, Mathf.Lerp(3.4f, 1.6f, t) * size, Random.Range(1.3f, 2.1f), white); }
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; Fx.Smoke(p + Vector3.up * .3f, new Vector3(Mathf.Cos(a) * 5f, 1.2f, Mathf.Sin(a) * 5f) * size, 2.6f * size, 1.6f, new Color(.60f, .66f, .72f, .34f)); }
        }
    }
}
