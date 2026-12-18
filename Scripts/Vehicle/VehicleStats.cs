using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    [Serializable]
    public class VehiclePart
    {
        public string displayName;
        public float durability = 100f;
        public float durabilityMax = 100f;
        public int level = 1;
        [Range(0f, 1f)] public float upgradeProgress = 0f;
    }

    /// <summary>基地车状态：血量、燃料与模块化部件清单（怪物攻击会扣血并损坏部件耐久）。
    /// 初始值由 Resources/Configs/VehicleConfig 提供（部件名称为存档匹配键）。
    /// 执行顺序 -15：早于 HUDController(-10) 的 Awake，保证 HUD 构建部件行时清单已按配置生成。</summary>
    [DefaultExecutionOrder(-15)]
    public class VehicleStats : MonoBehaviour
    {
        public float hp;
        public float hpMax;
        public float fuel;
        public float fuelMax;

        [Header("升级加成（由部件升级累积）")]
        public float bonusSpeed = 0f;          // 最高速度加成
        public float bonusTurn = 0f;           // 转向速度加成
        public float bonusTurretDamage = 0f;   // 炮台伤害加成
        public float bonusTurretRange = 0f;    // 炮台射程加成
        public float survivalBonusPct = 0f;    // 饥渴消耗降低比例（0..上限见成长配置）
        public float bonusHeadlightRange = 0f;     // 车灯照射距离加成（米）
        public float bonusHeadlightIntensity = 0f; // 车灯光照强度加成

        public List<VehiclePart> parts = new List<VehiclePart>();

        void Awake()
        {
            // 新游戏初始状态：全部件满耐久、1级；继续游戏时由 SaveSystem 覆盖
            var cfg = GameConfig.Vehicle;
            hpMax = cfg.hpMax;
            hp = hpMax;
            fuelMax = cfg.fuelMax;
            fuel = cfg.initialFuel;

            parts.Clear();
            for (int i = 0; i < cfg.parts.Count; i++)
            {
                parts.Add(new VehiclePart
                {
                    displayName = cfg.parts[i].displayName,
                    durability = cfg.parts[i].durabilityMax,
                    durabilityMax = cfg.parts[i].durabilityMax,
                    level = 1,
                    upgradeProgress = 0f,
                });
            }
        }
    }
}
