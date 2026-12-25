using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WayHome
{
    /// <summary>실행 파일이 맨 먼저 여는 작은 장면. 이름을 보여 주고 제목 화면을 불러온다. 자동 시험은 바로 전장으로 간다.</summary>
    public class Boot : MonoBehaviour
    {
        void Start() { var a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "-walk") >= 0) return; /* 자동 시험은 이 PC의 저장 파일을 건드리지 않는다 */ if (Array.Exists(a, x => x is "-bot" or "-perf" or "-war" or "-ear" or "-film")) Flow.NoDisk = true; { int w = Array.IndexOf(a, "-sky"); if (w >= 0 && w + 1 < a.Length && Flow.NoDisk) Flow.Sky = a[w + 1][0] - '0'; } Flow.Robot = Array.IndexOf(a, "-bot") >= 0; if (Flow.NoDisk && Array.IndexOf(a, "-level") is var l && l >= 0) Flow.Data.level = a[l + 1][0] - '0'; if (Array.IndexOf(a, "-free") is var f && f >= 0) Flow.Free = new Flow.Fight { role = a[f + 1][0] - '0', night = a[f + 1][1] == 'n', map = a[f + 1].Length > 2 ? a[f + 1][2] - '0' : 0, stand = a[f + 1].EndsWith("s"), sky = Flow.Sky }; if (Array.Exists(a, x => x is "-bot" or "-perf" or "-war")) { int k = Array.IndexOf(a, "-map"); SceneManager.LoadScene(k >= 0 && k + 1 < a.Length ? a[k + 1] : Flow.Free != null ? Flow.Grounds[Flow.Free.map].scene : "War"); } else Flow.Title(); }
    }
}
