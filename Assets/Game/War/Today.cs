using System;
using UnityEngine;

namespace WayHome.War
{
    /// <summary>
    /// 오늘의 싸움. 날짜만으로 싸움터, 맡을 일, 때, 날씨, 특별한 조건 하나가 정해지므로 같은 날에는 누구에게나 같은 싸움이다.
    /// 인터넷을 쓰지 않는다. 그날의 가장 높은 점수만 이 PC에 남는다.
    /// </summary>
    public static class Today
    {
        public sealed class Rule { public string name, text; public float pay; public Action<Operation> start; }
        const int Ammo = 0, Thin = 1, Sky = 2, Sharp = 3, Chiefs = 4;
        static readonly Rule[] rules =
        {
            new() { name = "모자란 탄", text = "모든 총의 예비 탄이 절반이다", pay = 1.25f, start = m => Roles.I.Tune(r => r.reserve = Mathf.Max(1, r.reserve / 2)) },
            new() { name = "얇은 몸", text = "체력이 100이 아니라 70이다", pay = 1.3f, start = m => m.rig.health.Init(70f) },
            new() { name = "시끄러운 하늘", text = "적의 드론이 두 배로 온다", pay = 1.25f },
            new() { name = "센 총알", text = "내 총알도 적의 총알도 절반만큼 더 아프다", pay = 1.2f, start = m => { m.rig.health.hurt *= Harsh; Roles.I.Tune(r => r.damage *= Harsh); } },
            new() { name = "많은 지휘관", text = "적의 지휘관이 쉬지 않고 나온다", pay = 1.1f },
        };
        /// <summary>2026년 1월 1일이 1이다. 0은 오늘의 싸움이 아니라는 뜻이므로 1보다 작지 않다</summary>
        public static int Number => Math.Max(1, (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays + 1);
        static int Roll(int day, int salt, int n) { unchecked { uint h = (uint)day * 2654435761u + (uint)salt * 40503u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16; return (int)(h % (uint)n); } }
        /// <summary>그날의 조건. 사흘마다 세 싸움터를 한 번씩 돈다</summary>
        public static Flow.Fight Of(int day)
        {
            int map = (Roll(day / 3, 1, 3) + (1 + Roll(day / 3, 7, 2)) * (day % 3)) % 3; bool stand = Roll(day, 2, 2) == 1; int role = Roll(day, 3, map == 0 && !stand ? 5 : 4), sky = Roll(day, 4, 3); var g = Flow.Grounds[map]; return new Flow.Fight { map = map, role = role, night = g.when < 0 ? Roll(day, 5, 2) == 1 : g.when == 1, stand = stand, sky = sky, day = day };
        }
        static int Pick(int day) { int k = Roll(day, 6, rules.Length); return Of(day).role == 4 && k != Sky && k != Chiefs ? k == Ammo ? Sky : Chiefs : k; }
        public static Rule Twist(int day) => rules[Pick(day)];
        /// <summary>지금 하는 싸움이 오늘의 싸움이면 그 조건, 아니면 없음</summary>
        public static Rule Now => On ? Twist(Flow.Free.day) : null; static bool On => Flow.Free != null && Flow.Free.day > 0; static bool Is(int k) => On && Pick(Flow.Free.day) == k;
        /// <summary>점수에 곱하는 값, 받는 피해에 곱하는 값, 드론이 오는 사이에 곱하는 값, 지휘관이 다시 나올 때까지에 곱하는 값</summary>
        public static float Pay => Now?.pay ?? 1f; public static float Harsh => Is(Sharp) ? 1.5f : 1f; public static float Busy => Is(Sky) ? .5f : 1f; public static float Often => Is(Chiefs) ? .2f : 1f;
        public static void Begin(Operation m) { var r = Now; if (r == null) return; r.start?.Invoke(m); UnityEngine.Object.FindAnyObjectByType<BattleHud>()?.Tell($"오늘의 조건      {r.name}      {r.text}", 7f); }
        /// <summary>싸움이 끝났다. 서로 다른 날에 세 번 했으면 해낸 일로 남는다</summary>
        public static void Done() { if (!On) return; int n = 0; foreach (var k in Flow.Data.keys) if (k.StartsWith("free_t") && !k.EndsWith("w") && Flow.Chosen(k) > 0) n++; if (n >= 3) Feats.Earn("daily"); }
        /// <summary>화면에 쓸 이름: 어떤 싸움인가, 어떤 날씨인가</summary>
        public static string Mode => Flow.Free == null ? "" : Flow.Free.day > 0 ? "오늘의 싸움" : Flow.Free.stand ? "버티기" : "자유 전투"; public static string Air => Flow.Free == null || Flow.Free.sky == 0 ? "" : "   " + Weather.Names[Flow.Free.sky];
    }
}
