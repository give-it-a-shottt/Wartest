using UnityEngine;
using UnityEngine.UI;

namespace WayHome
{
    /// <summary>
    /// 고른 언어로 보이는 글. 코드는 언제나 한국어 원문을 넣고 꺼내며, 화면에 그릴 때만 옮긴 글을 쓴다.
    /// </summary>
    public class Words : Text
    {
        string source = ""; bool drawing; int basis;

        public override string text
        {
            get => drawing ? m_Text : source;
            set { value ??= ""; if (value == source) return; source = value; base.text = Lang.T(value); }
        }

        /// <summary>설정의 자막 크기를 따르는 글이다.</summary>
        public void Subtitle() { basis = fontSize; Again(); }

        void Again() { base.text = Lang.T(source); if (basis > 0) fontSize = Mathf.RoundToInt(basis * Options.Subtitle); }
        protected override void OnEnable() { base.OnEnable(); Lang.Changed += Again; Again(); }
        protected override void OnDisable() { Lang.Changed -= Again; base.OnDisable(); }
        protected override void OnPopulateMesh(VertexHelper vertices) { drawing = true; try { base.OnPopulateMesh(vertices); } finally { drawing = false; } }
    }
}
