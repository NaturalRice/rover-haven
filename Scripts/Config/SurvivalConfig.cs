using UnityEngine;

namespace RoverHaven
{
    /// <summary>生存配置：饥渴消耗、动作效果、维修与下车步行。资产：Resources/Configs/SurvivalConfig。</summary>
    [CreateAssetMenu(fileName = "SurvivalConfig", menuName = "末日基地车/生存配置")]
    public class SurvivalConfig : ScriptableObject
    {
        [Header("消耗速率（每游戏小时）")]
        [Tooltip("饥饿上升速度")] public float hungerPerHour = 8.5f;
        [Tooltip("口渴上升速度")] public float thirstPerHour = 12f;
        [Tooltip("饥饿满值后扣血速度")] public float starveHpPerHour = 4f;
        [Tooltip("口渴满值后扣血速度")] public float dehydrateHpPerHour = 8f;
        [Tooltip("饥饿/口渴满值")] public float hungerThirstMax = 100f;

        [Header("动作效果")]
        [Tooltip("进食降低的饥饿值")] public float eatHungerReduction = 40f;
        [Tooltip("饮水降低的口渴值")] public float drinkThirstReduction = 40f;
        [Tooltip("用药恢复的生命值")] public float medicineHpRestore = 35f;
        [Tooltip("每份燃料为基地车加注的能量")] public float vehicleFuelPerItem = 10f;

        [Header("维修基地车")]
        [Tooltip("每次维修消耗钢材数量")] public int repairSteelCost = 2;
        [Tooltip("每次维修恢复的车辆血量")] public float repairHpRestore = 40f;
        [Tooltip("每次维修恢复的部件耐久")] public float repairPartRestore = 15f;

        [Header("玩家初始状态")]
        [Tooltip("玩家生命上限")] public float playerHpMax = 100f;
        [Tooltip("新游戏初始钱币")] public int playerStartCoins = 1288;

        [Header("下车步行")]
        [Tooltip("步行移动速度")] public float avatarMoveSpeed = 5f;
        [Tooltip("跑步移动速度（步行时按住 Shift 切换；松开回到步行速度）")] public float avatarRunSpeed = 8.5f;

        [Header("步行跳跃（仅下车步行状态生效）")]
        [Tooltip("跳跃初速度（米/秒）")] public float jumpVelocity = 5.2f;
        [Tooltip("重力加速度（米/秒²）")] public float jumpGravity = 16f;
        [Tooltip("地面检测距离（米）：角色与地面高度差 ≤ 该值视为着地（地面探测判定，不依赖 y 速度）")] public float jumpGroundCheckDistance = 0.12f;
        [Tooltip("距车超过该距离无法上车")] public float enterVehicleRange = 9f;
        [Tooltip("被击倒退回车内后恢复的生命值")] public float deathRestoreHp = 50f;
        [Tooltip("步行时相机距离")] public float footCameraDistance = 15f;
        [Tooltip("驾驶时相机距离")] public float vehicleCameraDistance = 26f;
        [Tooltip("下车点在车侧方的偏移")] public float exitSideOffset = 3.6f;
        [Tooltip("下车点在车前/车后的偏移")] public float exitFrontBackOffset = 4.5f;
        [Tooltip("上下车操作冷却（秒）")] public float modeSwitchCooldown = 0.25f;
        [Tooltip("不涉入深水的深度余量")] public float avatarWadeDepth = 0.3f;
    }
}
