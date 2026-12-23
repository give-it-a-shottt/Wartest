namespace WayHome
{
    /// <summary>프로토타입에서 쓰는 물리 레이어 번호.</summary>
    public static class Layers
    {
        public const int Player = 8;
        public const int Enemy = 9;
        const int IgnoreRaycast = 2;

        /// <summary>벽, 바닥, 엄폐물.</summary>
        public const int WorldMask = ~((1 << Player) | (1 << Enemy) | (1 << IgnoreRaycast));
        public const int PlayerShotMask = WorldMask | (1 << Enemy);
    }
}
