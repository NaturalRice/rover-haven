using System;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>单类怪物的属性定义。</summary>
    [Serializable]
    public class MonsterTypeDef
    {
        public string displayName = "怪物";
        public float hp = 30f;
        public float moveSpeed = 3.6f;
        public float damage = 4f;
        [Tooltip("每次攻击对随机部件造成的耐久损伤")] public float partDamage = 2f;
        public float attackInterval = 1.5f;
        public float attackRange = 3.2f;
        public float detectRange = 30f;
        [Tooltip("击杀掉落钱币下限/上限")] public int coinMin = 8, coinMax = 14;
        [Tooltip("掉落食物的概率")] [Range(0f, 1f)] public float foodLootChance = 0f;
        [Tooltip("掉落食物数量下限/上限")] public int foodLootMin = 1, foodLootMax = 2;
    }

    /// <summary>怪物配置：刷新规律、通用行为、区域规则与三种怪物属性。资产：Resources/Configs/MonsterConfig。</summary>
    [CreateAssetMenu(fileName = "MonsterConfig", menuName = "末日基地车/怪物配置")]
    public class MonsterConfig : ScriptableObject
    {
        [Header("刷新")]
        [Tooltip("刷新尝试间隔（秒）")] public float spawnInterval = 2.5f;
        [Tooltip("夜晚刷新间隔倍率")] public float nightSpawnIntervalMul = 0.5f;
        [Tooltip("丧尸同屏上限")] public int capZombie = 10;
        [Tooltip("野兽同屏上限")] public int capBeast = 8;
        [Tooltip("昆虫同屏上限")] public int capInsect = 6;
        [Tooltip("夜晚数量上限倍率")] public float nightCapMul = 1.6f;
        [Tooltip("距玩家（基地车）最小生成距离")] public float minSpawnDist = 32f;
        [Tooltip("距玩家（基地车）最大生成距离")] public float maxSpawnDist = 75f;
        [Tooltip("超出该距离的怪物自动消亡")] public float despawnDist = 170f;
        [Tooltip("每生存一天，怪物血量/伤害成长比例")] public float difficultyPerDay = 0.08f;
        [Tooltip("生成点距世界边缘最小距离")] public float spawnEdgeMargin = 8f;
        [Tooltip("生成点需高于水面的余量")] public float spawnAboveWater = 0.6f;

        [Header("通用行为")]
        [Tooltip("怪物碰撞半径（米）")] public float monsterRadius = 0.85f;
        public float wanderRadius = 16f;
        public float wanderIntervalMin = 3f;
        public float wanderIntervalMax = 7f;
        [Tooltip("游荡时的移动速度比例")] public float wanderSpeedFraction = 0.45f;
        [Tooltip("群体分离判定半径")] public float separationRadius = 1.4f;
        [Tooltip("群体分离推力系数")] public float separationStrength = 0.8f;
        [Tooltip("不涉入深水的深度余量")] public float deepWaterMargin = 0.4f;

        [Header("怪物跳跃（扑击，通用 MonsterJump 组件）")]
        [Tooltip("开启怪物跳跃")] public bool jumpEnabled = true;
        [Tooltip("跳跃前摇（秒）：起跳前蓄力停顿")] public float jumpWindup = 0.35f;
        [Tooltip("跳跃初速度（米/秒，竖直）")] public float jumpVelocity = 6.5f;
        [Tooltip("最大跳跃高度（米）：限制竖直初速度对应的最高点")] public float jumpMaxHeight = 2.5f;
        [Tooltip("跳跃重力（米/秒²）")] public float jumpGravity = 16f;
        [Tooltip("跳跃冷却（秒）")] public float jumpCooldown = 4f;
        [Tooltip("跳跃冷却随机抖动（秒）：避免所有怪物同步起跳")] public float jumpCooldownRandom = 1.5f;
        [Tooltip("首次跳跃前的随机延迟（秒）：错开各怪物首次起跳时机")] public float jumpStartDelayRandom = 2f;
        [Tooltip("触发跳跃的最小水平距离（米）")] public float jumpMinDist = 4f;
        [Tooltip("触发跳跃的最大水平距离（米）")] public float jumpMaxDist = 12f;
        [Tooltip("目标高度差阈值（米）：目标比怪物高出超过该值不跳（太高）")] public float jumpTargetHeightUp = 1.5f;
        [Tooltip("目标高度差阈值（米）：目标比怪物低出超过该值不跳（太低）")] public float jumpTargetHeightDown = 2f;
        [Tooltip("空中水平扑击速度（米/秒）")] public float jumpHorizontalSpeed = 6f;
        [Tooltip("落地瞬间扑击伤害（对玩家/基地车；0=无扑击伤害）")] public float jumpPounceDamage = 6f;
        [Tooltip("落地扑击判定半径（米）")] public float jumpPounceRadius = 2.2f;

        [Header("区域规则")]
        [Tooltip("丧尸在废墟（钢材节点）周边该距离内出没")] public float zombieNearSteelRadius = 60f;
        [Tooltip("野兽仅在低于该海拔的非沙漠/雪原出没")] public float beastMaxHeight = 42f;
        [Tooltip("昆虫水岸判定探测半径")] public float insectWaterCheckRadius = 12f;

        [Header("怪物类型")]
        public MonsterTypeDef zombie = new MonsterTypeDef
        {
            displayName = "丧尸", hp = 30f, moveSpeed = 3.6f, damage = 4f, partDamage = 2f,
            attackInterval = 1.5f, detectRange = 30f, coinMin = 8, coinMax = 14, foodLootChance = 0f,
        };
        public MonsterTypeDef beast = new MonsterTypeDef
        {
            displayName = "变异野兽", hp = 55f, moveSpeed = 7.5f, damage = 8f, partDamage = 4f,
            attackInterval = 1.6f, detectRange = 34f, coinMin = 18, coinMax = 30,
            foodLootChance = 0.5f, foodLootMin = 1, foodLootMax = 2,
        };
        public MonsterTypeDef insect = new MonsterTypeDef
        {
            displayName = "巨型昆虫", hp = 40f, moveSpeed = 5f, damage = 6f, partDamage = 3f,
            attackInterval = 1.3f, detectRange = 28f, coinMin = 12, coinMax = 22, foodLootChance = 0f,
        };

        public MonsterTypeDef GetDef(MonsterType t)
        {
            switch (t)
            {
                case MonsterType.Zombie: return zombie;
                case MonsterType.Beast: return beast;
                case MonsterType.Insect: return insect;
            }
            return zombie;
        }
    }
}
