using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 基地车部件升级：消耗背包资源强化五个部件，
    /// 效果累积到 VehicleStats 的加成字段，由驾驶/炮台/生存系统实时读取。
    /// 成本/效果/满级见 Resources/Configs/ProgressionConfig（GameConfig.Progression）。
    /// 部件索引与 VehicleConfig.parts 顺序一一对应（0外壳/1发动机/2悬挂/3武器/4生活舱）。
    /// </summary>
    public class VehicleUpgradeSystem : MonoBehaviour
    {
        public static VehicleUpgradeSystem Instance { get; private set; }

        public int MaxLevel => GameConfig.Progression.maxLevel;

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
            return stats.parts[partIndex].level >= GameConfig.Progression.maxLevel;
        }

        /// <summary>当前等级下的升级成本（随等级递增：基础×当前等级）。costIndex 0/1 对应成本A/B。</summary>
        public int GetCost(int partIndex, int costIndex)
        {
            if (stats == null) Resolve();
            var cfg = GameConfig.Progression;
            if (stats == null || partIndex < 0 || partIndex >= cfg.parts.Count) return 0;
            var def = cfg.parts[partIndex];
            int baseAmount = costIndex == 0 ? def.costA.amount : def.costB.amount;
            int level = stats.parts[partIndex].level;
            return baseAmount * Mathf.Max(1, level);
        }

        ResourceCost GetCostDef(int partIndex, int costIndex)
        {
            var cfg = GameConfig.Progression;
            if (partIndex < 0 || partIndex >= cfg.parts.Count) return null;
            return costIndex == 0 ? cfg.parts[partIndex].costA : cfg.parts[partIndex].costB;
        }

        public bool CanUpgrade(int partIndex)
        {
            if (stats == null) Resolve();
            if (stats == null || player == null) return false;
            var mode = PlayerModeController.Instance;
            if (mode != null && mode.OnFoot) return false;   // 下车步行不能执行基地车操作
            var cfg = GameConfig.Progression;
            if (partIndex < 0 || partIndex >= cfg.parts.Count) return false;
            if (IsMaxLevel(partIndex)) return false;

            for (int i = 0; i < 2; i++)
            {
                var cost = GetCostDef(partIndex, i);
                if (cost == null || cost.amount <= 0) continue;
                // 费用从背包 + 基地库存合并判断（上车状态统一使用逻辑）
                if (player.TotalResource(EconomyConfig.Key(cost.type)) < GetCost(partIndex, i)) return false;
            }
            return true;
        }

        public bool TryUpgrade(int partIndex)
        {
            if (!CanUpgrade(partIndex)) return false;

            var stats2 = stats;
            var part = stats2.parts[partIndex];
            for (int i = 0; i < 2; i++)
            {
                var cost = GetCostDef(partIndex, i);
                if (cost == null || cost.amount <= 0) continue;
                player.ConsumeResourceAnywhere(EconomyConfig.Key(cost.type), GetCost(partIndex, i));
            }

            part.level++;
            part.upgradeProgress = 0f;

            var cfg = GameConfig.Progression;
            switch (partIndex)
            {
                case 0:   // 车体外壳：血量上限
                    stats2.hpMax += cfg.hullHpPerLevel;
                    stats2.hp = Mathf.Min(stats2.hpMax, stats2.hp + cfg.hullHpPerLevel);
                    break;
                case 1:   // 发动机：最高速度
                    stats2.bonusSpeed += cfg.engineSpeedPerLevel;
                    break;
                case 2:   // 悬挂与轮胎：转向速度
                    stats2.bonusTurn += cfg.suspensionTurnPerLevel;
                    break;
                case 3:   // 武器挂点：炮台伤害/射程
                    stats2.bonusTurretDamage += cfg.weaponDamagePerLevel;
                    stats2.bonusTurretRange += cfg.weaponRangePerLevel;
                    break;
                case 4:   // 生活舱：饥渴消耗降低
                    stats2.survivalBonusPct = Mathf.Min(cfg.cabinSurvivalCap, stats2.survivalBonusPct + cfg.cabinSurvivalPerLevel);
                    break;
                case 5:   // 车灯：照射距离与光照强度
                    stats2.bonusHeadlightRange += cfg.headlightRangePerLevel;
                    stats2.bonusHeadlightIntensity += cfg.headlightIntensityPerLevel;
                    break;
            }
            return true;
        }

        public string GetCostText(int partIndex)
        {
            if (IsMaxLevel(partIndex)) return "已满级";
            string s = "";
            bool first = true;
            for (int i = 0; i < 2; i++)
            {
                var cost = GetCostDef(partIndex, i);
                if (cost == null || cost.amount <= 0) continue;
                if (!first) s += "  ";
                first = false;
                s += EconomyConfig.DisplayName(cost.type) + "×" + GetCost(partIndex, i);
            }
            return s;
        }

        public string GetEffectText(int partIndex)
        {
            var cfg = GameConfig.Progression;
            return partIndex >= 0 && partIndex < cfg.parts.Count ? cfg.parts[partIndex].effectDescription : "";
        }
    }
}
