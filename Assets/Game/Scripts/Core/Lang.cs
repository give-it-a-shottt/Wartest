using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace WayHome
{
    /// <summary>
    /// 화면에 나오는 말의 언어. 게임의 글은 모두 한국어로 쓰고, 다른 언어는 보여 주는 순간에 표(Resources/Text/en.txt)에서 찾는다.
    /// 글은 줄, 꾸밈표, 말하는 사람, 두 칸이 넘는 빈칸으로 나눠 조각마다 찾는다. 숫자나 이름이 들어가는 조각은 {0}, {1}로 적혀 있다.
    /// 표에 없는 말은 한국어로 나오고, 실행 파일에 -misses를 붙이면 그런 말을 파일에 적는다.
    /// </summary>
    public static class Lang
    {
        public static readonly string[] Names = { "한국어", "English" };
        [NoAutoStaticsCleanup] static int now = -1;
        [NoAutoStaticsCleanup] static Dictionary<string, string> table;
        [NoAutoStaticsCleanup] static List<(Regex find, string give)> shapes;
        [NoAutoStaticsCleanup] static readonly Dictionary<string, string> done = new Dictionary<string, string>();
        [NoAutoStaticsCleanup] static readonly HashSet<string> misses = new HashSet<string>();
        [NoAutoStaticsCleanup] static string missFile;
        /// <summary>언어나 키, 자막 크기가 바뀌면 떠 있는 글이 모두 다시 쓴다.</summary>
        [NoAutoStaticsCleanup] public static event Action Changed;

        static readonly Regex tag = new Regex("(<[^<>]+>)"), gap = new Regex("( {2,})"), who = new Regex(@"^([^:.!?…,\[\]{}]{1,10}): (.+)$"), slot = new Regex(@"\\\{\d\}"), lit = new Regex(@"<color=(#[0-9A-Fa-f]+)>(\[[^\[\]]*\])</color>"), sign = new Regex(@"\[[^\[\]]*\]");

        /// <summary>0 한국어, 1 영어. 처음에는 컴퓨터의 언어를 따른다.</summary>
        public static int Now
        {
            get
            {
                if (now >= 0) return now; var a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "-misses") >= 0) missFile = System.IO.Path.Combine(Application.dataPath, $"../misses_{System.Diagnostics.Process.GetCurrentProcess().Id}.txt");
                return now = Array.IndexOf(a, "-en") >= 0 ? 1 : Array.IndexOf(a, "-ko") >= 0 ? 0 : Mathf.Clamp(PlayerPrefs.GetInt("wayhome.lang", Application.systemLanguage == SystemLanguage.Korean ? 0 : 1), 0, 1);
            }
            set { Show((value + Names.Length) % Names.Length); PlayerPrefs.SetInt("wayhome.lang", now); }
        }
        public static bool English => Now == 1;
        /// <summary>기억하지 않고 바꾼다 (시험과 촬영).</summary>
        public static void Show(int language) { now = language; Refresh(); }
        public static void Refresh() { done.Clear(); Changed?.Invoke(); }

        public static string T(string s)
        {
            if (string.IsNullOrEmpty(s) || Now == 0 && !Keys.Moved) return Josa(s); if (done.TryGetValue(s, out var r)) return r;
            r = Now == 0 ? Josa(s) : Whole(s); if (Keys.Moved) r = Keys.Swap(r); if (done.Count > 3000) done.Clear(); return done[s] = r;
        }

        /// 이름 뒤에 붙인 "를"은 받침이 있으면 "을"로 보여 준다 (육교 밑를 → 육교 밑을)
        static string Josa(string s)
        {
            int i = s == null ? -1 : s.IndexOf('를', 0); while (i >= 0) { if (i > 0 && s[i - 1] >= '가' && s[i - 1] <= '힣' && (s[i - 1] - '가') % 28 != 0) s = s.Substring(0, i) + "을" + s.Substring(i + 1); i = s.IndexOf('를', i + 1); }
            return s;
        }

        static bool Korean(string s) { foreach (char c in s) if (c >= '가' && c <= '힣') return true; return false; }

        static string Whole(string s)
        {
            if (!Korean(s)) return s; if (table == null) Load(); if (table.TryGetValue(s, out var r)) return r;
            var key = lit.Match(s); if (key.Success) return sign.Replace(Whole(lit.Replace(s, "$2")), $"<color={key.Groups[1].Value}>$0</color>");   // 색을 입힌 [키] 표시는 떼고 옮긴 뒤 다시 입힌다
            if (s.IndexOf('\n') >= 0) { var lines = s.Split('\n'); for (int i = 0; i < lines.Length; i++) lines[i] = Whole(lines[i]); return string.Join("\n", lines); }
            if (s.IndexOf('<') >= 0) { var b = new StringBuilder(); foreach (string p in tag.Split(s)) b.Append(p.Length > 1 && p[0] == '<' ? p : Part(p)); return b.ToString(); }
            return Part(s);
        }

        /// 앞뒤 빈칸은 그대로 두고 가운데만 옮긴다
        static string Part(string s)
        {
            if (!Korean(s)) return s; string t = s.Trim(); if (t.Length != s.Length) { int i = s.IndexOf(t, StringComparison.Ordinal); return s.Substring(0, i) + Part(t) + s.Substring(i + t.Length); }
            if (table.TryGetValue(t, out var r)) return r; var m = who.Match(t); if (m.Success) return Part(m.Groups[1].Value) + ": " + Part(m.Groups[2].Value);
            if (t.IndexOf("  ", StringComparison.Ordinal) >= 0) { var b = new StringBuilder(); foreach (string p in gap.Split(t)) b.Append(Part(p)); return b.ToString(); }
            foreach (var (find, give) in shapes) { var f = find.Match(t); if (!f.Success) continue; r = give; for (int i = 1; i < f.Groups.Count; i++) r = r.Replace("{" + (i - 1) + "}", Whole(f.Groups[i].Value)); return r.Replace("the The ", "the ").Replace("The The ", "The "); }
            if (misses.Add(t) && missFile != null) System.IO.File.AppendAllText(missFile, t + "\n"); return t;
        }

        static void Load()
        {
            table = new Dictionary<string, string>(); shapes = new List<(Regex, string)>(); var file = Resources.Load<TextAsset>("Text/en"); if (file == null) return; var open = new List<(string key, string give)>();
            foreach (string line in file.text.Split('\n')) { int k = line.IndexOf('\t'); if (k <= 0) continue; string key = line.Substring(0, k).Replace("\\n", "\n"), give = line.Substring(k + 1).TrimEnd('\r').Replace("\\n", "\n"); table[key] = give; if (key.IndexOf('{') >= 0) open.Add((key, give)); }
            open.Sort((a, b) => b.key.Length.CompareTo(a.key.Length)); foreach (var (key, give) in open) shapes.Add((new Regex("^" + slot.Replace(Regex.Escape(key), "(.*?)") + "$"), give));
        }
    }
}
