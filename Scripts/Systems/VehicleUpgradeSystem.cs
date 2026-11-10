using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 基地车部件升级：消耗背包资源强化五个部件（最高 Lv5），
    /// 效果累积到 VehicleStats 的加成字段，由驾驶/炮台/生存系统实时读取。
    /// </summary>
    public class VehicleUpgradeSystem : MonoBehaviour
    {
        public static VehicleUpgradeSystem Instance { get; private set; }
        public const int MaxLevel = 5;

        // 与 VehicleStats.parts 顺序对应：车体外壳/发动机/悬挂与轮胎/武器挂点/生活舱
        static readonly string[][] CostKeys =
        {
            new[] { "stone", "steel" },
            new[] { "steel", "fuel" },
            new[] { "wood", "steel" },
            new[] { "steel", "stone" },
            new[] { "wood", "medicine" },
        };
        static readonly int[][] CostBase =
        {
            new[] { 8, 3 },
            new[] { 4, 2 },
            new[] { 6, 3 },
            new[] { 5, 4 },
            new[] { 8, 1 },
        };
        static readonly string[] EffectDesc =
        {
            "车体血量上限+40",
            "最高速度+1.2",
            "转向速度+6°/s",
            "炮台伤害+2 射程+1.5",
            "饥渴消耗-8%",
        };

        VehicleStats stats;
        PlayerStats player;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Resolve();
        }

        void Resolve()
        {
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : FindObjectOfType<VehicleController>();
            stats = veh != null ? veh.GetComponent<VehicleStats>() : null;
            player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
        }

        public bool IsMaxLevel(int partIndex)
        {
            if (stats == null) Resolve();
            if (stats == null || partIndex < 0 || partIndex >= stats.parts.Count) return true;
            return stats.parts[partIndex].level >= MaxLevel;
        }

        /// <summary>当前等级下的升级成本（随等级递增）。</summary>
        public int GetCost(int partIndex, int costIndex)
        {
            if (stats == null) Resolve();
            if (stats == null || partIndex < 0 || partIndex >= CostBase.Length) return 0;
            int level = stats.parts[partIndex].level;
            return CostBase[partIndex][costIndex] * Mathf.Max(1, level);
        }

        public bool CanUpgrade(int partIndex)
        {
            if (stats == null) Resolve();
            if (stats == null || player == null) return false;
            if (partIndex < 0 || partIndex >= CostKeys.Length) return false;
            if (IsMaxLevel(partIndex)) return false;

            var keys = CostKeys[partIndex];
            for (int i = 0; i < keys.Length; i++)
            {
                var item = player.FindBackpackItem(keys[i]);
                if (item == null || item.amount < GetCost(partIndex, i)) return false;
            }
            return true;
        }

        public bool TryUpgrade(int partIndex)
        {
            if (!CanUpgrade(partIndex)) return false;

            var part = stats.parts[partIndex];
            var keys = CostKeys[partIndex];
            for (int i = 0; i < keys.Length; i++)
                player.ConsumeResource(keys[i], GetCost(partIndex, i));

            part.level++;
            part.upgradeProgress = 0f;

            switch (partIndex)
            {
                case 0:   // 车体外壳：血量上限
                    stats.hpMax += 40f;
                    stats.hp = Mathf.Min(stats.hpMax, stats.hp + 40f);
                    break;
                case 1:   // 发动机：最高速度
                    stats.bonusSpeed += 1.2f;
                    break;
                case 2:   // 悬挂与轮胎：转向速度
                    stats.bonusTurn += 6f;
                    break;
                case 3:   // 武器挂点：炮台伤害/射程
                    stats.bonusTurretDamage += 2f;
                    stats.bonusTurretRange += 1.5f;
                    break;
                case 4:   // 生活舱：饥渴消耗降低
                    stats.survivalBonusPct = Mathf.Min(0.4f, stats.survivalBonusPct + 0.08f);
                    break;
            }
            return true;
        }

        public string GetCostText(int partIndex)
        {
            if (IsMaxLevel(partIndex)) return "已满级";
            var keys = CostKeys[partIndex];
            string s = "";
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) s += "  ";
                s += CraftingSystem.ResourceDisplayName(keys[i]) + "×" + GetCost(partIndex, i);
            }
            return s;
        }

        public string GetEffectText(int partIndex)
        {
            return partIndex >= 0 && partIndex < EffectDesc.Length ? EffectDesc[partIndex] : "";
        }
    }
}
