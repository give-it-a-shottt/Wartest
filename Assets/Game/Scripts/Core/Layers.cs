namespace WayHome
{
    /// <summary>프로토타입에서 쓰는 물리 레이어 번호.</summary>
    public static class Layers
    {
        public const int Player = 8;
        public const int Enemy = 9;
        /// <summary>총알만 부딪히는 겉모양, 몸과 눈길만 막는 상자. 편집기의 Precise가 만든다</summary>
        public const int Shell = 10, Husk = 11;
        const int IgnoreRaycast = 2;

        /// <summary>벽, 바닥, 엄폐물.</summary>
        public const int WorldMask = ~((1 << Player) | (1 << Enemy) | (1 << IgnoreRaycast) | (1 << Shell));
        /// <summary>총알과 로켓이 부딪히는 것: 상자가 아니라 실제 겉모양</summary>
        public const int ShotMask = (WorldMask | (1 << Shell)) & ~(1 << Husk), PlayerShotMask = ShotMask | (1 << Enemy);
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.BeforeSceneLoad)] static void Apart() { for (int k = 0; k < 32; k++) UnityEngine.Physics.IgnoreLayerCollision(Shell, k); }
    }
}
