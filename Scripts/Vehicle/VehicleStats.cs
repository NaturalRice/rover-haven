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

    /// <summary>基地车状态：血量、燃料与模块化部件清单（怪物攻击会扣血并损坏部件耐久）。</summary>
    public class VehicleStats : MonoBehaviour
    {
        public float hp = 200f;
        public float hpMax = 200f;
        public float fuel = 78f;
        public float fuelMax = 100f;

        [Header("升级加成（由部件升级累积）")]
        public float bonusSpeed = 0f;          // 最高速度加成
        public float bonusTurn = 0f;           // 转向速度加成
        public float bonusTurretDamage = 0f;   // 炮台伤害加成
        public float bonusTurretRange = 0f;    // 炮台射程加成
        public float survivalBonusPct = 0f;    // 饥渴消耗降低比例（0..0.4）

        public List<VehiclePart> parts = new List<VehiclePart>
        {
            new VehiclePart { displayName = "车体外壳" },
            new VehiclePart { displayName = "发动机" },
            new VehiclePart { displayName = "悬挂与轮胎" },
            new VehiclePart { displayName = "武器挂点", durability = 86f },
            new VehiclePart { displayName = "生活舱", upgradeProgress = 0.35f },
        };
    }
}
