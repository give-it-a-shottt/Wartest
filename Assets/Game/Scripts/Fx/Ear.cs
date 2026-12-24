using System;
using System.IO;
using UnityEngine;

namespace WayHome
{
    /// <summary>시험용: 실행 인자 -ear 파일.wav 초 를 주면 귀에 닿는 소리를 그대로 적는다. 소리가 찌그러지는지 숫자로 확인한다.</summary>
    public class Ear : MonoBehaviour
    {
        static string path; static float left; float[] data; int at, ways; bool done;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-ear"); if (i < 0 || path != null) return; path = a[i + 1]; left = float.Parse(a[i + 2]); UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, _) => Put(); Put(); }
        /// <summary>지금부터 몇 초 동안의 소리를 적는다.</summary>
        public static void Take(string file, float seconds) { path = file; left = seconds; Put(); }
        static void Put() { var l = FindAnyObjectByType<AudioListener>(); if (l != null && l.GetComponent<Ear>() == null) l.gameObject.AddComponent<Ear>(); }
        void Awake() => data = new float[(int)(AudioSettings.outputSampleRate * 2 * left)];
        void OnAudioFilterRead(float[] d, int channels) { if (done || data == null) return; ways = channels; int n = Mathf.Min(d.Length, data.Length - at); Array.Copy(d, 0, data, at, n); at += n; if (at >= data.Length) done = true; }
        void Update()
        {
            if (!done || data == null) return; using var w = new BinaryWriter(File.Create(path)); int rate = AudioSettings.outputSampleRate; w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length * 4); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)3); w.Write((short)ways); w.Write(rate); w.Write(rate * ways * 4); w.Write((short)(ways * 4)); w.Write((short)32); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(data.Length * 4); foreach (float f in data) w.Write(f); data = null; Debug.Log("[소리] 적음 " + path); enabled = false;
        }
    }
}
