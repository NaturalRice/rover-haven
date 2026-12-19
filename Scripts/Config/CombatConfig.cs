using UnityEngine;

namespace RoverHaven
{
    /// <summary>战斗配置：自动炮台、投射物与车辆碾压怪物。资产：Resources/Configs/CombatConfig。</summary>
    [CreateAssetMenu(fileName = "CombatConfig", menuName = "末日基地车/战斗配置")]
    public class CombatConfig : ScriptableObject
    {
        [Header("炮台")]
        [Tooltip("索敌射程（米）")] public float turretRange = 20f;
        [Tooltip("射击间隔（秒）")] public float turretFireInterval = 0.6f;
        [Tooltip("单发伤害")] public float turretDamage = 10f;
        [Tooltip("投射物速度（米/秒）")] public float projectileSpeed = 90f;
        [Tooltip("炮口与目标夹角小于该值才开火")] public float aimToleranceDeg = 14f;
        [Tooltip("炮塔水平旋转速度（度/秒）")] public float turretYawSpeed = 320f;
        [Tooltip("炮管俯仰速度（度/秒）")] public float turretPitchSpeed = 160f;
        [Tooltip("炮管俯仰下限（度）")] public float turretPitchMin = -12f;
        [Tooltip("炮管俯仰上限（度）")] public float turretPitchMax = 20f;

        [Header("基地部署时的炮台加成")]
        [Tooltip("部署后射程加成")] public float deployedRangeBonus = 8f;
        [Tooltip("部署后伤害倍率")] public float deployedDamageMul = 1.25f;
        [Tooltip("部署后射击间隔倍率")] public float deployedFireIntervalMul = 0.8f;

        [Header("投射物")]
        [Tooltip("投射物存活时间（秒）")] public float projectileLife = 1.4f;
        [Tooltip("命中判定半径（米）")] public float projectileHitRadius = 1.26f;
        [Tooltip("炮口距炮管轴心的距离（米）：枪口火光与投射物出发点")] public float muzzleOffset = 0.65f;

        [Header("车辆碾压怪物")]
        [Tooltip("车速超过该值时撞击怪物造成碾压伤害")] public float crushSpeedThreshold = 6f;
        [Tooltip("碾压伤害 = 车速 × 该系数")] public float crushDamageFactor = 1.6f;
        [Tooltip("碾压判定距离 = 怪物半径 + 该值")] public float crushRadius = 2.6f;

        [Header("战斗光效（可分别开关；仅视觉表现，不影响子弹飞行/伤害/命中判定）")]
        [Tooltip("子弹飞行自发光亮光（拖尾 + 光点，复用 Resources/VFX/BulletGlow 预制体）")] public bool vfxBulletGlow = true;
        [Tooltip("开火枪口闪光（点光源 + 闪光面片，短时自动回收）")] public bool vfxMuzzleFlash = true;
        [Tooltip("命中闪光 + 小爆炸亮光（命中怪物/地面时，短时自动回收）")] public bool vfxHitFlash = true;
        [Tooltip("枪口闪光持续时间（秒）")] public float muzzleFlashDuration = 0.07f;
        [Tooltip("枪口闪光点光源强度")] public float muzzleFlashLightIntensity = 3.5f;
        [Tooltip("枪口闪光点光源范围（米）")] public float muzzleFlashLightRange = 9f;
        [Tooltip("枪口闪光面片起始缩放")] public float muzzleFlashScale = 0.9f;
        [Tooltip("命中闪光持续时间（秒）")] public float hitFlashDuration = 0.2f;
        [Tooltip("命中闪光点光源强度")] public float hitFlashLightIntensity = 4f;
        [Tooltip("命中闪光点光源范围（米）")] public float hitFlashLightRange = 8f;
        [Tooltip("命中闪光面片起始缩放")] public float hitFlashScale = 1.2f;
    }
}
