using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 全局配置注册表：从 Resources/Configs 懒加载各领域 ScriptableObject 配置。
    /// 在编辑器中点击 Assets/Resources/Configs 下的 .asset 即可用默认 Inspector 调整数值。
    /// 资产缺失时自动回退到代码默认值（字段初始化器），保证游戏始终可运行。
    /// 注意：玩法数值多为每帧读取，Play 中改配置即时生效；UI 排版在 Awake 构建时读取，
    /// 改排版后需重新进入 Play 模式。
    /// </summary>
    public static class GameConfig
    {
        const string Path = "Configs/";

        static VehicleConfig _vehicle;
        public static VehicleConfig Vehicle => _vehicle != null ? _vehicle : (_vehicle = Load<VehicleConfig>("VehicleConfig"));

        static CombatConfig _combat;
        public static CombatConfig Combat => _combat != null ? _combat : (_combat = Load<CombatConfig>("CombatConfig"));

        static MonsterConfig _monsters;
        public static MonsterConfig Monsters => _monsters != null ? _monsters : (_monsters = Load<MonsterConfig>("MonsterConfig"));

        static SurvivalConfig _survival;
        public static SurvivalConfig Survival => _survival != null ? _survival : (_survival = Load<SurvivalConfig>("SurvivalConfig"));

        static EconomyConfig _economy;
        public static EconomyConfig Economy => _economy != null ? _economy : (_economy = Load<EconomyConfig>("EconomyConfig"));

        static ProgressionConfig _progression;
        public static ProgressionConfig Progression => _progression != null ? _progression : (_progression = Load<ProgressionConfig>("ProgressionConfig"));

        static WorldGenConfig _world;
        public static WorldGenConfig World => _world != null ? _world : (_world = Load<WorldGenConfig>("WorldGenConfig"));

        static UIConfig _ui;
        public static UIConfig UI => _ui != null ? _ui : (_ui = Load<UIConfig>("UIConfig"));

        static SystemConfig _settings;
        public static SystemConfig Settings => _settings != null ? _settings : (_settings = Load<SystemConfig>("SystemConfig"));

        static T Load<T>(string name) where T : ScriptableObject
        {
            var asset = Resources.Load<T>(Path + name);
            if (asset == null)
            {
                Debug.LogWarning("[GameConfig] 缺少配置资产 Resources/Configs/" + name + "，使用代码默认值。请在编辑器 Project 窗口右键 Create → 末日基地车 创建该资产以持久化修改。");
                asset = ScriptableObject.CreateInstance<T>();
            }
            return asset;
        }
    }
}
