using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoverHaven
{
    /// <summary>单个部件的升级定义：效果描述与基础成本（实际成本=基础×当前等级）。</summary>
    [Serializable]
    public class PartUpgradeDef
    {
        [Tooltip("升级面板显示的效果说明（自由文本，改数值时记得同步改文字）")]
        public string effectDescription = "";
        public ResourceCost costA = new ResourceCost();
        [Tooltip("第二项成本（数量≤0视为只有一项成本）")]
        public ResourceCost costB = new ResourceCost { type = ResourceType.Stone, amount = 0 };
    }

    /// <summary>成长配置：部件升级（部件顺序与载具配置的部件清单一一对应）。资产：Resources/Configs/ProgressionConfig。</summary>
    [CreateAssetMenu(fileName = "ProgressionConfig", menuName = "末日基地车/成长配置")]
    public class ProgressionConfig : ScriptableObject
    {
        [Header("通用")]
        [Tooltip("部件最高等级")] public int maxLevel = 5;

        [Header("升级效果（按部件索引0-5：外壳/发动机/悬挂/武器/生活舱/车灯）")]
        [Tooltip("车体外壳：每级血量上限提升")] public float hullHpPerLevel = 40f;
        [Tooltip("发动机：每级最高速度加成")] public float engineSpeedPerLevel = 1.2f;
        [Tooltip("悬挂与轮胎：每级转向速度加成（度/秒）")] public float suspensionTurnPerLevel = 6f;
        [Tooltip("武器挂点：每级炮台伤害加成")] public float weaponDamagePerLevel = 2f;
        [Tooltip("武器挂点：每级炮台射程加成")] public float weaponRangePerLevel = 1.5f;
        [Tooltip("生活舱：每级饥渴消耗降低比例")] public float cabinSurvivalPerLevel = 0.08f;
        [Tooltip("生活舱消耗降低的上限比例")] public float cabinSurvivalCap = 0.4f;
        [Tooltip("车灯：每级照射距离加成（米）")] public float headlightRangePerLevel = 4f;
        [Tooltip("车灯：每级光照强度加成")] public float headlightIntensityPerLevel = 0.8f;

        [Header("升级成本（基础值，实际=基础×当前等级）")]
        public List<PartUpgradeDef> parts = new List<PartUpgradeDef>
        {
            new PartUpgradeDef { effectDescription = "车体血量上限+40", costA = new ResourceCost { type = ResourceType.Stone, amount = 8 }, costB = new ResourceCost { type = ResourceType.Steel, amount = 3 } },
            new PartUpgradeDef { effectDescription = "最高速度+1.2", costA = new ResourceCost { type = ResourceType.Steel, amount = 4 }, costB = new ResourceCost { type = ResourceType.Fuel, amount = 2 } },
            new PartUpgradeDef { effectDescription = "转向速度+6°/s", costA = new ResourceCost { type = ResourceType.Wood, amount = 6 }, costB = new ResourceCost { type = ResourceType.Steel, amount = 3 } },
            new PartUpgradeDef { effectDescription = "炮台伤害+2 射程+1.5", costA = new ResourceCost { type = ResourceType.Steel, amount = 5 }, costB = new ResourceCost { type = ResourceType.Stone, amount = 4 } },
            new PartUpgradeDef { effectDescription = "饥渴消耗-8%", costA = new ResourceCost { type = ResourceType.Wood, amount = 8 }, costB = new ResourceCost { type = ResourceType.Medicine, amount = 1 } },
            new PartUpgradeDef { effectDescription = "灯光射程+4 强度+0.8", costA = new ResourceCost { type = ResourceType.Steel, amount = 3 }, costB = new ResourceCost { type = ResourceType.Fuel, amount = 1 } },
        };
    }
}
