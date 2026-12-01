namespace RoverHaven
{
    /// <summary>
    /// 资产画质档位（SPEC_3D资产管线规范 1.3 / 5.5）。
    /// 编译期常量：WebGL（微信小游戏）走低模，其余平台走高模；编辑器内始终高模便于预览。
    /// 玩法数值不分平台，仅资产侧区分高低模。
    /// </summary>
    public static class AssetQuality
    {
        public const bool LowPoly =
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif
    }
}
