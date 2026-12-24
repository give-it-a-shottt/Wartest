using UnityEngine;

namespace WayHome.War
{
    /// <summary>우리 동네의 땅 높이와 자리. 장면을 만드는 쪽과 이야기가 함께 쓴다. +z가 집으로 가는 쪽</summary>
    public static class Hometown
    {
        static float S(float a, float b, float v) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, v));
        public static float Height(float x, float z) => 2.4f * S(246, 272, z) + 1.2f * S(17, 33, -x) * S(262, 272, z) + 2.8f * S(276, 318, z);
        public static Vector3 On(float x, float z, float up = 0f) => new(x, Height(x, z) + up, z);
        public static readonly Vector3 Start = new(0, 0, 24), Street = new(0, 0, 88), Market = new(0, 0, 171), Plaza = new(-14.2f, 0, 243), Alley = new(-14.2f, 0, 252);
        /// 저격수가 엎드린 지붕, 어린 병사(또는 보초)가 선 골목 어귀
        public static readonly Vector3 Roof = new(0, 4.44f, 247.6f), Corner = new(-31.2f, 0, 280f);
        /// 집: 현관 앞 층계참, 집 안 방의 가운데(따로 떨어진 자리)와 들어선 자리
        public const float HomeX = -40.5f, HomeZ = 307f; public static float HomeBase => Height(-35f, HomeZ);
        public static readonly Vector3 Room = new(300f, 6f, 900f); public static Vector3 Inside => Room + new Vector3(-2.1f, .02f, -.75f);
        /// 들키지 않는 길 (건우가 알려 준 뒷골목). 자동 시험이 따라 걷는다
        public static readonly Vector2[] Quiet = { new(0, 24), new(0, 88), new(-5.6f, 98), new(-5.6f, 103.5f), new(-23, 103.5f), new(-23, 206), new(-6.4f, 206) };
    }
}
