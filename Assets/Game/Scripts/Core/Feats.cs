using System;
using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 해낸 일의 기록(도전 과제). 한 번 이루면 저장 파일에 남고, 새 게임을 시작해도 지워지지 않는다.
    /// 스팀에 올릴 때는 Earned에 스팀의 도전 과제를 잇고, id를 그대로 이름으로 쓴다.
    /// </summary>
    public static class Feats
    {
        public sealed class Feat { public string id, name, text; /* 이야기를 미리 알려 주는 것은 이루기 전까지 숨긴다 */ public bool secret; public bool Done => Flow.Chosen("feat_" + id) > 0; }
        static Feat New(string id, string name, string text, bool secret = false) => new Feat { id = id, name = name, text = text, secret = secret };
        public static readonly Feat[] All =
        {
            New("camp", "첫날 밤", "동원훈련장을 빠져나왔다"), New("field", "들판을 건너", "들판의 전투를 마쳤다"), New("pass", "고개를 넘어", "밤의 고갯마루를 지났다"), New("city", "텅 빈 거리", "신도시의 전투를 마쳤다"), New("bridge", "새벽 네 시", "한강 다리를 건넜다"), New("home", "귀가", "집에 도착했다"),
            New("table", "빈자리 없는 밥상", "건우와 세진이 함께 집에 왔다", true), New("boy", "돌아보지 말고", "어린 병사를 집으로 보냈다", true),
            New("hard", "쉬운 길은 없다", "어려움에서 미션 하나를 마쳤다"), New("clean", "한 번도 쓰러지지 않고", "큰 전투 하나를 쓰러지지 않고 마쳤다"),
            New("rocket", "쇠를 멈추는 법", "한 전투에서 바주카포로 전차나 장갑차 셋을 멈췄다"), New("far", "먼 곳", "저격총으로 200미터 밖의 적을 맞혀 쓰러뜨렸다"), New("grenade", "한 번에 넷", "수류탄 하나로 적 넷을 쓰러뜨렸다"), New("drone", "하늘을 보며", "한 전투에서 드론 다섯을 떨어뜨렸다"),
            New("oil", "불붙은 기름", "드럼통 하나로 적 셋을 쓰러뜨렸다"), New("butt", "코앞에서", "한 전투에서 개머리판으로 적 셋을 쓰러뜨렸다"), New("officer", "머리 잃은 부대", "한 전투에서 적 지휘관 셋을 쓰러뜨렸다"), New("daily", "사흘의 싸움", "오늘의 싸움을 서로 다른 날에 세 번 했다"), New("letters", "부치지 못한 편지", "전장에 남은 편지 열두 통을 모두 찾았다"), New("free", "되찾은 땅", "자유 전투에서 이겼다"), New("grounds", "세 싸움터", "세 싸움터의 자유 전투에서 모두 이겼다"), New("tank", "철갑", "전차를 몰고 자유 전투에서 이겼다"), New("steady", "끝까지 서 있다", "자유 전투에서 한 번도 쓰러지지 않고 이겼다"), New("chain", "숨 돌릴 새 없이", "자유 전투나 버티기에서 열 번을 이어서 쓰러뜨렸다"), New("strike", "하늘이 돕는다", "스무 번을 이어서 쓰러뜨려 공습을 불렀다"), New("stand5", "다섯 번 막다", "버티기에서 공격을 다섯 번 막았다"), New("stand10", "열 번 막다", "버티기에서 공격을 열 번 막았다"),
        };
        public static int Count { get { int n = 0; foreach (var f in All) if (f.Done) n++; return n; } }

        /// <summary>처음 이룬 순간에 한 번 불린다.</summary>
        public static Action<Feat> Earned;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() => Earned = null;

        public static void Earn(string id)
        {
            var f = Array.Find(All, x => x.id == id); if (f == null || Flow.AtTitle || !Flow.Record("feat_" + id, 1)) return; Debug.Log($"[기록] {f.name}: {f.text}"); FeatBanner.Show(f); Earned?.Invoke(f); var look = WayHome.Finish.Opened(Count); if (look != null) FeatBanner.Show(new Feat { id = "", name = look.name, text = "새 총 무늬가 열렸다. 설정에서 고른다" });
        }

        /// <summary>이야기의 미션 하나를 마쳤다.</summary>
        public static void Finish(int chapter, int falls)
        {
            Earn(All[chapter].id); if (Flow.Data.level == 2) Earn("hard"); if (chapter is > 0 and < 5 && falls == 0) Earn("clean");
            if (chapter == 2 && Flow.Chosen("soldier") == 1) Earn("boy"); if (chapter == 5 && Flow.Chosen("geonu") == 1 && Flow.Chosen("sejin") == 1) Earn("table");
        }

        /// <summary>자유 전투에서 이겼다.</summary>
        public static void Won(Flow.Fight fight, int falls)
        {
            Earn("free"); if (fight.role == 4) Earn("tank"); if (falls == 0) Earn("steady"); Flow.Record("free_won_" + fight.map, 1);
            bool all = true; for (int k = 0; k < Flow.Grounds.Length; k++) all &= Flow.Chosen("free_won_" + k) > 0; if (all) Earn("grounds");
        }
    }
}
