using UnityEngine;

namespace WayHome.War
{
    /// <summary>한 종류의 병사: 거리별 모양과, 장면마다 뼈가 놓인 자리를 적은 표. 표는 그래픽 카드가 읽는다.</summary>
    public class CrowdBody : ScriptableObject
    {
        [System.Serializable] public struct Clip { public string name; public int start, count; public float seconds; public bool loop; }

        [Tooltip("가까운 모양부터. 앞의 두 개는 몸과 총이 따로 칠해진다")] public Mesh[] shapes;
        public Material body, gun;
        [Tooltip("장면마다, 뼈마다 세 줄")] public Vector4[] table;
        public int bones;
        public Clip[] clips;
        [Tooltip("몸 기준 총구 자리")] public Vector3 muzzleStand, muzzleKneel, muzzleProne;

        /// <summary>같은 편 안에서 얼굴과 장구가 다른 사람. 동작은 모두 함께 쓴다</summary>
        [System.Serializable] public class Kind { public string name; [Tooltip("몸, 장구, 총으로 나뉜다. 먼 모양은 총이 몸에 붙어 있다")] public Mesh near, mid, far; [Tooltip("그림자만")] public Mesh cast; public Material body, gear, gun; }
        public Kind[] kinds = new Kind[0]; [Tooltip("아주 먼 모양")] public Mesh speck;

        public int Find(string clip) { for (int i = 0; i < clips.Length; i++) if (clips[i].name == clip) return i; throw new System.ArgumentException(clip); }
    }
}
