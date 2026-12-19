using UnityEngine;

namespace RoverHaven
{
    /// <summary>
    /// 生存消耗系统：饥饿/口渴随游戏时间上升，满值后持续扣血；
    /// 支持进食（食物）、饮水（水）、治疗（药品）与为基地车加注（燃料）。
    /// 参数见 Resources/Configs/SurvivalConfig（GameConfig.Survival）。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class SurvivalSystem : MonoBehaviour
    {
        public static SurvivalSystem Instance { get; private set; }

        public float Hunger { get; private set; }
        public float Thirst { get; private set; }

        PlayerStats player;
        VehicleStats vehicleStats;

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            var gm = GameManager.Instance;
            player = gm != null ? gm.Player : FindObjectOfType<PlayerStats>();
            vehicleStats = gm != null && gm.Vehicle != null ? gm.Vehicle.GetComponent<VehicleStats>() : null;
        }

        void Update()
        {
            var clock = TimeSystem.Instance;
            if (clock == null) return;

            var cfg = GameConfig.Survival;
            float gameHours = Time.deltaTime * (TimeSystem.GameMinutesPerRealSecond / 60f) * clock.DebugTimeScale;

            // 生活舱升级：饥渴消耗降低
            float survivalFactor = 1f - Mathf.Clamp01(vehicleStats != null ? vehicleStats.survivalBonusPct : 0f);

            Hunger = Mathf.Min(cfg.hungerThirstMax, Hunger + cfg.hungerPerHour * survivalFactor * gameHours);
            Thirst = Mathf.Min(cfg.hungerThirstMax, Thirst + cfg.thirstPerHour * survivalFactor * gameHours);

            float hpDrain = 0f;
            if (Hunger >= cfg.hungerThirstMax - 0.1f) hpDrain += cfg.starveHpPerHour;
            if (Thirst >= cfg.hungerThirstMax - 0.1f) hpDrain += cfg.dehydrateHpPerHour;
            if (hpDrain > 0f && player != null)
                player.hp = Mathf.Max(0f, player.hp - hpDrain * gameHours);
        }

        // ---- 动作 ----

        /// <summary>是否处于下车步行状态（步行时只能使用背包物品，不能执行基地车相关操作）。</summary>
        static bool OnFoot
        {
            get
            {
                var mode = PlayerModeController.Instance;
                return mode != null && mode.OnFoot;
            }
        }

        /// <summary>消耗 1 个物品：步行时仅扣背包；上车时先扣背包、不足再扣基地库存（统一使用逻辑）。</summary>
        bool Consume(string key, int count)
        {
            if (player == null) return false;
            return OnFoot ? player.ConsumeResource(key, count) : player.ConsumeResourceAnywhere(key, count);
        }

        public bool TryEat()
        {
            var cfg = GameConfig.Survival;
            if (!Consume("food", 1)) return false;
            Hunger = Mathf.Max(0f, Hunger - cfg.eatHungerReduction);
            return true;
        }

        public bool TryDrink()
        {
            var cfg = GameConfig.Survival;
            if (!Consume("water", 1)) return false;
            Thirst = Mathf.Max(0f, Thirst - cfg.drinkThirstReduction);
            return true;
        }

        public bool TryUseMedicine()
        {
            var cfg = GameConfig.Survival;
            if (!Consume("medicine", 1)) return false;
            player.hp = Mathf.Min(player.hpMax, player.hp + cfg.medicineHpRestore);
            return true;
        }

        /// <summary>消耗1份燃料为基地车加注能量（仅上车状态可用；燃料可来自背包或基地库存）。</summary>
        public bool TryRefuelVehicle()
        {
            if (OnFoot) return false;   // 下车不能执行基地车操作
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : null;
            if (veh == null || player == null) return false;

            var stats = veh.GetComponent<VehicleStats>();
            if (stats == null || stats.fuel >= stats.fuelMax - 0.01f) return false;
            if (!Consume("fuel", 1)) return false;

            stats.fuel = Mathf.Min(stats.fuelMax, stats.fuel + GameConfig.Survival.vehicleFuelPerItem);
            return true;
        }

        /// <summary>消耗钢材维修基地车：恢复血量与全部件耐久（仅上车状态可用；钢材可来自背包或基地库存）。</summary>
        public bool TryRepairVehicle()
        {
            if (OnFoot) return false;   // 下车不能执行基地车操作
            var gm = GameManager.Instance;
            var veh = gm != null ? gm.Vehicle : null;
            if (veh == null || player == null) return false;

            var stats = veh.GetComponent<VehicleStats>();
            if (stats == null || stats.hp >= stats.hpMax) return false;
            if (!Consume("steel", GameConfig.Survival.repairSteelCost)) return false;

            var cfg = GameConfig.Survival;
            stats.hp = Mathf.Min(stats.hpMax, stats.hp + cfg.repairHpRestore);
            for (int i = 0; i < stats.parts.Count; i++)
                stats.parts[i].durability = Mathf.Min(stats.parts[i].durabilityMax, stats.parts[i].durability + cfg.repairPartRestore);
            return true;
        }

        // ---- 调试/演示 ----

        public void DebugSet(float hunger, float thirst)
        {
            Set(hunger, thirst);
        }

        /// <summary>读档用：直接设置饥饿/口渴。</summary>
        public void Set(float hunger, float thirst)
        {
            float max = GameConfig.Survival.hungerThirstMax;
            Hunger = Mathf.Clamp(hunger, 0f, max);
            Thirst = Mathf.Clamp(thirst, 0f, max);
        }
    }
}
