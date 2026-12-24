using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WayHome
{
    /// <summary>실행 파일이 맨 먼저 여는 작은 장면. 이름을 보여 주고 제목 화면을 불러온다. 자동 시험은 바로 전장으로 간다.</summary>
    public class Boot : MonoBehaviour
    {
        void Start() { var a = Environment.GetCommandLineArgs(); if (Array.IndexOf(a, "-walk") >= 0) return; if (Array.Exists(a, x => x is "-bot" or "-perf" or "-war")) { int k = Array.IndexOf(a, "-map"); SceneManager.LoadScene(k >= 0 && k + 1 < a.Length ? a[k + 1] : "War"); } else Flow.Title(); }
    }
}
