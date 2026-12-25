using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using WayHome.EditorTools;
using Random = System.Random;

namespace WayHome.War.EditorTools
{
    /// <summary>들판의 숨을 곳: 부서진 농가와 마당 담, 장독대, 논둑의 돌담, 콘크리트 방어물(용치), 밭 둘레의 나무 줄.</summary>
    static class Farm
    {
        static Random q; static Mesh shelf; static string path; static readonly List<Vector3> homes = new();
        static float F(float a, float b) => a + (b - a) * (float)q.NextDouble(); static Color C(float r, float g, float b) => new(r, g, b, 1f);
        static Vector3 On(float x, float z, float up = 0f) => BattleSceneBuilder.On(x, z, up); static float H(float x, float z) => BattleSceneBuilder.H(x, z);

        public static void Build(System.Func<float, float, float, bool> way)
        {
            q = new Random(77); homes.Clear(); shelf = null; path = $"{BattleSceneBuilder.Baked}/농가.asset"; AssetDatabase.DeleteAsset(path);
            bool Free(float x, float z, float r)
            {
                var p = new Vector2(x, z); return !way(x, z, r + 3f) && Field.Trench(new float2(x, z)) > r + 2.2f && Mathf.Abs(x - Field.Road(z).x) > r + 4.5f && (p - new Vector2(Mission2.Gun.x, Mission2.Gun.z)).magnitude > r + 14f && (p - new Vector2(Field.Yard.x, Field.Yard.y)).magnitude > r + 19f && (p - new Vector2(-8, -146)).magnitude > r + 13f && !BattleSceneBuilder.blocks.Any(b => Vector2.Distance(new Vector2(b.x, b.y), p) < b.z + r);
            }
            // 농가: 적어 둔 자리 가까이에서 가장 평평하고 빈 곳을 찾는다
            int made = 0; foreach (var (x, z, yaw) in new[] { (-46f, -92f, 24f), (38f, -86f, -18f), (-62f, -40f, 74f), (-50f, 22f, 8f), (52f, -8f, -28f), (-74f, 74f, 36f), (62f, 78f, -14f), (-38f, 104f, 12f), (104f, -70f, 60f), (-108f, 8f, -20f) })
            {
                Vector2 best = default; float least = 1e9f; for (float dx = -14f; dx <= 14f; dx += 2f) for (float dz = -12f; dz <= 12f; dz += 2f) { float px = x + dx, pz = z + dz; if (!Free(px, pz, 6.5f)) continue; float lo = 1e9f, hi = -1e9f; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { float y = H(px + a * 5f, pz + b * 5f); lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); } float w = (hi - lo) * 6f + new Vector2(dx, dz).magnitude * .12f; if (hi - lo < 1.7f && w < least) { least = w; best = new(px, pz); } }
                if (least > 1e8f) { Debug.Log($"[전장] 농가 자리 없음 {x},{z}"); continue; } House(best.x, best.y, yaw, made++);
            }
            int teeth = 0; foreach (var (x0, x1, z) in new[] { (-118f, -58f, -14f), (-36f, 22f, -11f), (48f, 116f, -46f), (-112f, -52f, 44f), (56f, 118f, 50f) }) teeth += Teeth(x0, x1, z, Free);
            int walls = 0; for (int i = 0; i < 900 && walls < 34; i++) { float x = F(-122f, 122f), z = F(-112f, 116f); if (i < 260) x = F(-46f, 46f); if (Free(x, z, 4.2f)) { Stones(x, z, F(-24f, 24f) + (q.Next(3) == 0 ? 90f : 0f), F(4.5f, 8f), walls++); } }
            string[] kinds = { "OakA", "OakB", "PineA", "OakA", "PineC" }; int trees = 0; foreach (var (x0, x1, z) in new[] { (-126f, -58f, -74f), (58f, 126f, -90f), (-126f, -76f, 20f), (70f, 126f, 22f), (-120f, -44f, 92f), (56f, 122f, 104f), (-44f, 36f, -112f) })
                for (float x = x0; x < x1; x += F(4.2f, 7.5f)) { float z1 = z + Mathf.Sin(x * .05f) * 4f + F(-1.2f, 1.2f), s = F(.62f, 1.05f); if (q.Next(6) == 0 || !Free(x, z1, .9f)) continue; SceneArt.Tree(kinds[q.Next(kinds.Length)], BattleSceneBuilder.level, On(x, z1, -.05f), F(0, 360), s, true); BattleSceneBuilder.Block(x, z1, .3f * s); trees++; }
            Debug.Log($"[전장] 농가 {made} 용치 {teeth} 돌담 {walls} 나무 줄 {trees}");
        }

        static Mesh Keep(Kit k, string name) { var m = k.Bake(name); if (shelf == null) { AssetDatabase.CreateAsset(m, path); shelf = m; } else AssetDatabase.AddObjectToAsset(m, shelf); return m; }
        static void Show(string name, Kit k, Vector3 at, float yaw)
        {
            var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(BattleSceneBuilder.level, false); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0)); var m = Keep(k, name); g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<MeshRenderer>().sharedMaterials = k.Materials.Select(SceneArt.Get).ToArray(); g.AddComponent<MeshCollider>().sharedMesh = m;
        }

        /// 한 줄의 벽. 1 m마다 높이가 다르게 무너졌고, open에 든 칸은 창이나 문이다 (창은 아래 턱이 남는다)
        static void Wall(Kit k, Vector3 a, Vector3 b, float tall, float rough, Color tint, int[] window, int door)
        {
            Vector3 d = b - a; float l = d.magnitude; d /= l; var turn = Quaternion.LookRotation(d); int n = Mathf.Max(1, Mathf.RoundToInt(l / .9f)); float step = l / n, low = F(-1f, 1f);
            for (int i = 0; i < n; i++)
            {
                if (i == door) continue; float bite = Mathf.Clamp01(Mathf.PerlinNoise(i * .37f + low * 9f, tall * 3f + low) * 1.7f - .55f) * rough, top = Mathf.Max(.55f, tall - bite * tall + F(-.07f, .07f)); Vector3 mid = a + d * ((i + .5f) * step); var dirt = Kit.Soot(tint, .12f + bite * .5f + F(0, .1f));
                void Piece(float y0, float y1) { if (y1 - y0 > .05f) k.Box("CityWall", mid + Vector3.up * (y0 + y1) / 2, new Vector3(.24f, y1 - y0, step + .01f), dirt, turn); }
                if (window.Contains(i)) { Piece(-1.4f, .92f); if (top > 2.1f) Piece(2.05f, top); } else Piece(-1.4f, top);
            }
        }

        static void House(float x, float z, float yaw, int n)
        {
            float y = 0f; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) y = Mathf.Max(y, H(x + a * 3.5f, z + b * 2.6f)); y = Mathf.Lerp(H(x, z), y, .7f) + .12f; var at = new Vector3(x, y, z); homes.Add(at);
            Color[] paints = { C(.82f, .79f, .72f), C(.66f, .70f, .68f), C(.78f, .70f, .58f) }, tins = { C(.16f, .28f, .42f), C(.46f, .20f, .13f), C(.24f, .33f, .27f) }; Color wall = paints[n % 3], tin = tins[(n * 2 + 1) % 3], grey = C(.52f, .51f, .48f), wood = C(.26f, .19f, .13f);
            var k = new Kit(); const float W = 4.6f, D = 3.1f, T = 2.75f; bool left = n % 2 == 0;      // 지붕이 남은 쪽
            k.Box("CityConcrete", new Vector3(0, -.72f, 0), new Vector3(W * 2 + .5f, 1.5f, D * 2 + .5f), Kit.Soot(grey, .2f), null, "2");
            Wall(k, new(-W, 0, -D), new(W, 0, -D), T, left ? .55f : .8f, wall, new[] { 1, 2, 7, 8 }, 5); Wall(k, new(W, 0, D), new(-W, 0, D), T, .5f, wall, new[] { 3, 6 }, -1); Wall(k, new(-W, 0, D), new(-W, 0, -D), T, left ? .12f : .9f, wall, new[] { 3 }, -1); Wall(k, new(W, 0, -D), new(W, 0, D), T, left ? .9f : .12f, wall, new[] { 3 }, -1); Wall(k, new(left ? .4f : -.4f, 0, -D + .2f), new(left ? .4f : -.4f, 0, D - .2f), T, .35f, Kit.Shade(wall, .9f), new int[0], 4);
            // 양철 지붕 반쪽과 드러난 서까래
            float s = left ? -1f : 1f, ridge = T + 1.05f; foreach (float e in new[] { -1f, 1f }) { Vector3 lo = new(s * W * .52f, T + .02f, e * (D + .45f)), hi = new(s * W * .52f, ridge, 0); Vector3 mid = (lo + hi) / 2, dir = hi - lo; k.Box("CityMetal", mid, new Vector3(W * .98f + .5f, .05f, dir.magnitude + .06f), Kit.Soot(tin, F(.1f, .35f)), Quaternion.LookRotation(dir)); }
            for (int i = 0; i < 9; i++) { float rx = Mathf.Lerp(-W + .2f, W - .2f, i / 8f); if (i % 4 == 3 && rx * s < 0f) continue; foreach (float e in new[] { -1f, 1f }) k.Beam("CityMetal", new Vector3(rx, T - .02f, e * (D + .3f)), new Vector3(rx, ridge - .05f + (rx * s < -2f ? F(-.7f, 0) : 0f), 0), .08f, .11f, wood); } k.Beam("CityMetal", new Vector3(s * W, ridge - .03f, 0), new Vector3(-s * W * .35f, ridge - .06f, 0), .12f, .16f, wood);
            // 무너진 쪽에 쌓인 벽돌과 양철
            for (int i = 0; i < 34; i++) { float u = F(0f, 1f); k.Box(q.Next(4) == 0 ? "CityConcrete" : "CityWall", new Vector3(-s * F(1f, W + 1.8f), F(.02f, .5f) * (1f - u * .5f), F(-D, D)), new Vector3(F(.2f, .7f), F(.12f, .38f), F(.2f, .6f)), Kit.Soot(Kit.Shade(wall, F(.6f, 1f)), .3f), Quaternion.Euler(F(-30, 30), F(0, 360), F(-30, 30))); } k.Box("CityMetal", new Vector3(-s * (W + .4f), .55f, F(-1f, 1f)), new Vector3(2.4f, .04f, 1.7f), Kit.Soot(tin, .3f), Quaternion.Euler(F(8, 20), F(-40, 40), -s * 32f));
            Show("부서진 농가", k, at, yaw); BattleSceneBuilder.Block(x, z, 4.4f);
            // 마당 담과 장독대
            var turn = Quaternion.Euler(0, yaw, 0); var y0 = new Kit(); void Fence(Vector3 a, Vector3 b)
            {
                float l = (b - a).magnitude; int c = Mathf.RoundToInt(l / 1.5f); for (int i = 0; i < c; i++) { if (q.Next(7) == 0) continue; Vector3 p = Vector3.Lerp(a, b, (i + .5f) / c), w = at + turn * p; if (Field.Trench(new float2(w.x, w.z)) < 1.6f) continue; float g = H(w.x, w.z) - y, top = F(1.02f, 1.32f); y0.Box("CityWall", p + Vector3.up * (g + top / 2 - .3f), new Vector3(.26f, top + .6f, l / c + .02f), Kit.Soot(grey, F(.05f, .35f)), Quaternion.LookRotation(b - a)); y0.Box("CityConcrete", p + Vector3.up * (g + top + .03f), new Vector3(.36f, .07f, l / c + .03f), Kit.Shade(grey, .9f), Quaternion.LookRotation(b - a)); BattleSceneBuilder.Block(w.x, w.z, .78f); }
            }
            Fence(new(-7.4f, 0, -8.6f), new(-1.6f, 0, -8.6f)); Fence(new(1.6f, 0, -8.6f), new(7.4f, 0, -8.6f)); Fence(new(-7.4f, 0, -8.6f), new(-7.4f, 0, 2.8f)); Fence(new(7.4f, 0, 2.8f), new(7.4f, 0, -8.6f));
            for (int i = 0; i < 7; i++) { Vector3 p = new(s * F(4.9f, 6.6f), 0, F(-6.6f, -4f)), w = at + turn * p; float g = H(w.x, w.z) - y, r = F(.20f, .36f), t = r * F(2.0f, 2.5f); var glaze = Kit.Shade(C(.23f, .115f, .06f), F(.7f, 1.2f)); y0.Tube("CityMetal", p + Vector3.up * g, p + Vector3.up * (g + t * .45f), r * .62f, r, glaze, 12); y0.Tube("CityMetal", p + Vector3.up * (g + t * .45f), p + Vector3.up * (g + t), r, r * .66f, glaze, 12, true); y0.Tube("CityMetal", p + Vector3.up * (g + t), p + Vector3.up * (g + t + .07f), r * .74f, r * .5f, Kit.Shade(glaze, .8f), 12, true); }
            Show("마당 담", y0, at, yaw);
        }

        /// 콘크리트 방어물: 위가 좁은 네모기둥이 두 줄로 엇갈려 선다
        static int Teeth(float x0, float x1, float z, System.Func<float, float, float, bool> free)
        {
            var k = new Kit(); int n = 0; Vector3 mid = On((x0 + x1) / 2, z); for (int row = 0; row < 2; row++) for (float x = x0 + row * 1.3f; x < x1; x += 2.6f)
                {
                    float px = x + F(-.12f, .12f), pz = z + row * 2.5f + F(-.15f, .15f) + Mathf.Sin(x * .06f) * 3f; if (q.Next(11) == 0 || !free(px, pz, .75f)) continue; float b = F(.56f, .64f), t = b * .44f, h = F(1.12f, 1.34f), g = H(px, pz) - mid.y; Vector3 o = new(px - mid.x, g, pz - mid.z); var turn = Quaternion.Euler(F(-4, 4), F(-7, 7), F(-4, 4)); var tint = Kit.Soot(Kit.Shade(C(.60f, .585f, .55f), F(.82f, 1.05f)), F(.05f, .4f));
                    Vector3 P(int c, bool up) { float r = up ? t : b; return o + turn * new Vector3(c is 1 or 2 ? r : -r, up ? h : -.45f, c is 2 or 3 ? r : -r); } for (int c = 0; c < 4; c++) { int e = (c + 1) % 4; k.Toward("CityConcrete", P(c, false), P(e, false), P(e, true), P(c, true), P(c, false) + P(e, false) - o * 2f, tint); } k.Toward("CityConcrete", P(0, true), P(1, true), P(2, true), P(3, true), Vector3.up, Kit.Shade(tint, 1.08f)); BattleSceneBuilder.Block(px, pz, .66f); n++;
                }
            if (n > 0) Show("용치", k, mid, 0f); return n;
        }

        /// 논둑의 돌담: 크고 작은 돌을 두세 겹 쌓았다
        static void Stones(float x, float z, float yaw, float l, int n)
        {
            var k = new Kit(); var turn = Quaternion.Euler(0, yaw, 0); Vector3 at = On(x, z); float along = -l / 2; while (along < l / 2)
            {
                float w = F(.34f, .72f); Vector3 p = new(along + w / 2, 0, 0), g = at + turn * p; float y = H(g.x, g.z) - at.y - .15f, top = y + F(.86f, 1.16f) * Mathf.Clamp01(1.25f - Mathf.Pow(Mathf.Abs(along / l * 2f), 5f)); while (y < top) { float h = F(.20f, .36f); k.Box("CityConcrete", p + new Vector3(F(-.04f, .04f), y + h / 2, F(-.05f, .05f)), new Vector3(w * F(.94f, 1.08f), h * 1.04f, F(.46f, .66f)), Kit.Soot(Kit.Shade(C(.44f, .40f, .34f), F(.7f, 1.2f)), F(0, .3f)), Quaternion.Euler(F(-5, 5), F(-9, 9), F(-6, 6))); y += h; } along += w;
            }
            Show("돌담", k, at, yaw); for (float a = -l / 2 + .7f; a < l / 2; a += 1.5f) { Vector3 g = at + turn * new Vector3(a, 0, 0); BattleSceneBuilder.Block(g.x, g.z, .76f); }
        }
    }
}
